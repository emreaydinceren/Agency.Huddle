using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO.Pipes;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Acp.Sessions;
using Agency.Huddle.App.Acp.Sessions.TurnHooks;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Memory;
using Agency.Huddle.App.Pipes;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.Agents;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.App.Acp;

/// <summary>
/// Runs one Persona: it brings the Persona online as an Agent and keeps it there. A
/// <see cref="PersonaRunner"/> is simultaneously a pipe client — it dials the application's own named
/// pipe as an ordinary protocol client and registers an Agent, exactly as
/// <see cref="Agency.Huddle.App.Demo.DemoAgentHost"/> does, deliberately with no privileged access to the Team
/// Directory — and an ACP client, owning one <see cref="IPersonaHost"/> and, in shared mode (RS §6.1),
/// one <see cref="RoomSession"/> serving every Room the Agent is in. This runner keeps the pipe, the
/// handshake, the read loop (Reply Gate, Catch-up buffers, known Room names, Stop routing), the
/// Persona-wide token counter and failure streak, and the Greeting; the Turn machinery itself —
/// queue, consumer, session, event reader and Turns — lives in <see cref="RoomSession"/>
/// (<see cref="IRoomSessionOwner"/> is what a Room Session calls back into this runner through).
/// </summary>
/// <remarks>
/// Deliberately not a <see cref="Microsoft.Extensions.Hosting.BackgroundService"/>: hosted services are
/// fixed at build time, and instances of this class are created per Persona at runtime.
/// <see cref="PersonaSupervisor"/> owns the lifetime of each instance, one per Persona.
/// </remarks>
internal sealed class PersonaRunner : IAsyncDisposable, IRoomSessionOwner
{
    private const int MaxDescriptionLength = 200;

    private readonly Persona persona;
    private readonly TeamOptions options;
    private readonly IAgentHostFactory factory;
    private readonly IPromptSource prompts;
    private readonly RoomFollows roomFollows;
    private readonly RoomListeners listeners;
    private readonly ILogger<PersonaRunner> logger;
    private readonly MemoryPaths? memoryPaths;

    // The handles this Persona answers to: its Name and, when the frontmatter declares one, its Alias.
    // AdapterCommandInvocation matches a leading Mention against exactly these, never by pattern.
    private readonly IReadOnlyList<string> ownHandles;
    private readonly CancellationTokenSource runCts = new();

    // Per-Room catch-up buffers for Messages the Agent received but was not Mentioned in (ADR-0004).
    // In memory only, per instance, keyed by Room id: a restart loses them, and an Agent that was
    // offline when a Message was delivered never had it to buffer in the first place. Guarded by
    // catchUpLock because, although only the read loop touches these buffers today, nothing about
    // this field's contract promises that will always stay true.
    private readonly Dictionary<string, List<CaughtUpMessage>> catchUpBuffers = [];
    private readonly Lock catchUpLock = new();

    // Pending Transcript reads (RS §6.5, D24): keyed by the ReadTranscript.RequestId this runner
    // minted, completed either by the matching TranscriptTail or by a ProtocolError naming that
    // RequestId as its RelatedMessageId - both arrive on the read loop, the same thread that started
    // the wait never blocks it, so a ConcurrentDictionary (rather than catchUpLock) is what lets
    // several Room Sessions' own consumer threads each await their own pending read concurrently.
    private readonly ConcurrentDictionary<string, TaskCompletionSource<TranscriptTail?>> pendingTranscriptReads = new(StringComparer.Ordinal);

    // D23 correction 17 / D24 correction 23: the Model-not-in-catalog warning fires at most once per
    // runner, from whichever Room Session opens first - 0 means not yet reported, 1 means reported;
    // Interlocked because more than one Room Session can open concurrently in per-Room mode.
    private int modelWarningReported;

    // What stays true for this runner's whole life: the start warnings (a missing Skill, an unknown Adapter) and, once a Room
    // Session has opened, a Model the Adapter does not offer. Nothing a Turn does repairs any of them, so every Online this
    // runner would report is reported as Degraded with these instead. Only a restart clears them. One of them changes its
    // words while the runner lives: a Skill that was missing at the start and exists now says to Restart (ComposeStanding).
    private readonly IReadOnlyList<string> startWarnings;
    private readonly IReadOnlyList<string> missingSkills;
    private readonly SkillStore? skills;

    // Volatile: written by the one Room Session that reports the models, read wherever the standing reason is composed.
    private volatile string? modelWarning;

    // Orders the status reports: SkillsChanged arrives on the watcher thread or a copier's thread, beside the read loop and
    // the Room Sessions, so composing a status and raising it happen as one step. Guards the two fields below it.
    private readonly Lock statusLock = new();

    // The standing reason the last report showed; null when it showed something else (a failed Turn, a lost loop), which a
    // Skill appearing must not overwrite. Starts as the start warnings, which the supervisor itself reports.
    private string? shownStanding;
    private bool skillReportsStopped;

    // The third layer of the cap (roadmap item 2). tokensConsumed is written by RoomSession's event
    // reader (through AddTokens below) and read on both the read loop and RoomSession's own consumer,
    // so every access goes through Interlocked: a plain long is not guaranteed to be read whole
    // across threads, and warnings-as-errors will not catch that.
    private long tokensConsumed;

    // The Stop mechanism (roadmap item 5). sequenceCounter is assigned to every enqueued WorkItem,
    // written on the read loop only but read by both the read loop and RoomSession's consumer, so it
    // goes through Interlocked for the same cross-thread reason tokensConsumed does. The per-Room
    // Stop marks that used to live beside it moved into RoomSession with D22 (finding P-6): this
    // runner still mints the one Persona-wide sequence a Stop is marked against, but no longer knows
    // which items that mark drops.
    private long sequenceCounter;

    // Health reporting (T4.3). D26: this streak is Persona-wide (RS §6.8: "failures in any Room
    // Session feed one consecutive-failure streak"), and at MaxConcurrentTurns >= 2 more than one
    // RoomSession's own consumer can call IRoomSessionOwner.ReportTurnFailure at once, so - unlike
    // when this was a single Room's own business - it now needs Interlocked, the same cross-thread
    // reason tokensConsumed above already has.
    private int consecutiveTurnFailures;

    private readonly TimeProvider timeProvider;

    private readonly RoomSessionStore? roomSessions;
    private readonly OwnPosts? ownPosts;
    private readonly TurnActivity? turnActivity;
    private readonly ContextFill? contextFill;
    private readonly ISessionSettings? sessionSettings;
    private readonly LastCatchUpStore? lastCatchUp;
    private readonly TurnHookPipeline? hooks;
    private readonly TurnEnricherPipeline? enrichers;

    // Shows the Human the questions this Persona's agent asks (elicitation bridge); handed to every
    // Room Session through the pool. Null answers every question as cancelled.
    private readonly IElicitationBridge? elicitationBridge;

    private RoomSessionPool? pool;
    private JsonLineStream? stream;
    // The display-only Spend table, or null where there is none (a runner built without a container).
    // Written to, never read on the Turn path: a cost cannot spend a Budget.
    private readonly PersonaSpend? spend;
    // The Adapter commands this Persona currently offers, or null where there is none (a runner built
    // without a container). Written from the Adapter's advertisements, read on the read loop.
    private readonly PersonaCommands? commands;

    private IPersonaHost? host;
    private Task? readLoopTask;
    private string? agentId;
    private bool disposed;

    // Guards the Greeting (Spec §6.14) against being queued twice on this instance - at most once
    // per runner lifetime, even if a later re-Welcome ever reaches StartAsync's caller again. Touched
    // only from StartAsync, which runs once to completion before the read loop that could otherwise
    // race it starts, so this needs no Interlocked.
    private bool greetingQueued;

    // D16 P0-3: every Room id this runner currently knows of, mapped to that Room's current name -
    // RoomLabels.Distinguish's input. Filled from Welcome.Rooms in StartAsync, before the read loop
    // (and the Greeting, which is queued from StartAsync too) can touch it, and kept current by every
    // MessagePosted the read loop sees afterward. Only ever touched by StartAsync, before its own
    // loops start, and by the single-threaded read loop after that - never concurrently with itself -
    // so, unlike catchUpBuffers, this needs no lock of its own.
    private readonly Dictionary<string, string> knownRoomNames = new(StringComparer.Ordinal);

    public PersonaRunner(
        Persona persona,
        IOptions<TeamOptions> options,
        IAgentHostFactory factory,
        IPromptSource prompts,
        RoomFollows roomFollows,
        ILogger<PersonaRunner> logger,
        TimeProvider? timeProvider = null,
        RoomSessionStore? roomSessions = null,
        OwnPosts? ownPosts = null,
        TurnActivity? turnActivity = null,
        TurnEnricherPipeline? enrichers = null,
        PersonaSpend? spend = null,
        PersonaCommands? commands = null,
        IElicitationBridge? elicitationBridge = null,
        ContextFill? contextFill = null,
        ISessionSettings? sessionSettings = null,
        LastCatchUpStore? lastCatchUp = null,
        TurnHookPipeline? hooks = null,
        MemoryPaths? memoryPaths = null,
        IReadOnlyList<string>? startWarnings = null,
        SkillStore? skills = null,
        IReadOnlyList<string>? missingSkills = null,
        RoomListeners? listeners = null)
    {
        ArgumentNullException.ThrowIfNull(persona);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentNullException.ThrowIfNull(roomFollows);
        ArgumentNullException.ThrowIfNull(logger);

        this.persona = persona;
        this.options = options.Value;
        this.factory = factory;
        this.prompts = prompts;
        this.roomFollows = roomFollows;
        this.listeners = listeners ?? new RoomListeners(roomFollows);
        this.logger = logger;
        this.memoryPaths = memoryPaths;
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.roomSessions = roomSessions;
        this.ownPosts = ownPosts;
        this.turnActivity = turnActivity;
        this.contextFill = contextFill;
        this.sessionSettings = sessionSettings;
        this.lastCatchUp = lastCatchUp;
        this.hooks = hooks;
        this.enrichers = enrichers;
        this.spend = spend;
        this.commands = commands;
        this.elicitationBridge = elicitationBridge;
        this.startWarnings = startWarnings ?? [];
        this.skills = skills;
        this.missingSkills = missingSkills ?? [];
        this.shownStanding = this.startWarnings.Count > 0 ? string.Join(' ', this.startWarnings) : null;
        if (PersonaFrontmatter.TryReadIdentity(persona.Text, out var identity, out _))
        {
            this.ownHandles = [persona.Name, identity.Alias];
        }
        else
        {
            this.ownHandles = [persona.Name];
        }
    }

    /// <summary>
    /// Raised whenever this runner observes something worth reporting about its own Agent's session
    /// or Turns — everything it knows arrives in an Envelope or an <see cref="AgentEvent"/>, so this is
    /// the only channel it has. Deliberately not backed by a <see cref="PersonaHealth"/> reference:
    /// this class has no privileged in-process access and stays testable with no DI container.
    /// <see cref="PersonaSupervisor"/> subscribes when it constructs a runner and forwards every raised
    /// <see cref="PersonaStatus"/> into <see cref="PersonaHealth.Report"/>, which alone decides whether
    /// anything actually changed.
    /// </summary>
    public event Action<PersonaStatus>? StatusChanged;

    /// <summary>
    /// Raised when one of this runner's sessions needs the Adapter process restarted. A handler must not await the
    /// restart on the raising thread: disposing this runner waits for the very loop that raised it.
    /// </summary>
    public event Action? AdapterRestartRequested;

    /// <inheritdoc />
    string IRoomSessionOwner.PersonaName => this.persona.Name;

    /// <inheritdoc />
    void IRoomSessionOwner.RequestAdapterRestart()
    {
        if (this.AdapterRestartRequested is { } handlers)
        {
            EventRaise.Isolated(handlers, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.AdapterRestartRequested)));
        }
    }

    /// <inheritdoc />
    Task IRoomSessionOwner.WriteAsync(ProtocolMessage message, CancellationToken cancellationToken)
    {
        if (this.stream is not { } activeStream)
        {
            throw new InvalidOperationException($"Persona '{this.persona.Name}' has no pipe connection to write on.");
        }

        return activeStream.WriteAsync(message, cancellationToken);
    }

    /// <inheritdoc />
    bool IRoomSessionOwner.TokenBudgetSpent
    {
        get
        {
            var tokenBudget = this.options.Acp.TokenBudget;
            return tokenBudget > 0 && Interlocked.Read(ref this.tokensConsumed) >= tokenBudget;
        }
    }

    /// <inheritdoc />
    void IRoomSessionOwner.AddTokens(long delta) => Interlocked.Add(ref this.tokensConsumed, delta);

    /// <inheritdoc />
    void IRoomSessionOwner.AddSpend(string sessionId, decimal runningTotal, string currency, string? roomId, string? taskId) =>
        this.spend?.Add(this.persona.Name, sessionId, runningTotal, currency, taskId, roomId);

    /// <inheritdoc />
    void IRoomSessionOwner.SetCommands(string sessionId, IReadOnlyList<AvailableCommandInfo> advertised)
    {
        if (this.commands is null)
        {
            return;
        }

        // Filtered here, at ingest, so the full advertised list (which holds the Human's own skills
        // when isolation is off) is never stored. The profile's allowlist is the gate (Commands spec,
        // section 6.2); an absent one offers nothing.
        IReadOnlyList<string>? allowed = this.host?.Profile.Commands;
        List<AdapterCommand> offered = [];
        if (allowed is { Count: > 0 })
        {
            foreach (AvailableCommandInfo command in advertised)
            {
                if (allowed.Contains(command.Name, StringComparer.OrdinalIgnoreCase))
                {
                    offered.Add(new AdapterCommand(command.Name, command.Description, command.InputHint));
                }
            }
        }

        this.commands.Set(this.persona.Name, offered);
    }

    /// <inheritdoc />
    void IRoomSessionOwner.ReportTokenBudgetSpent()
    {
        var tokenBudget = this.options.Acp.TokenBudget;
#pragma warning disable HAA0601 // Boxing a value-type log argument is the cost of ILogger params object[]; accepted together with HAA0101.
        this.logger.LogWarning(
            "Persona '{PersonaName}' has spent its token budget of {TokenBudget} and is taking no more turns until a human speaks to it.",
            this.persona.Name,
            tokenBudget);
#pragma warning restore HAA0601
        this.RaiseStatusChanged(
            PersonaState.Degraded,
            string.Create(
                CultureInfo.InvariantCulture,
                $"The per-Persona token Budget of {tokenBudget} is spent; no more Turns until a Human speaks."));
    }

    /// <inheritdoc />
    void IRoomSessionOwner.ReportTurnCompleted()
    {
        Interlocked.Exchange(ref this.consecutiveTurnFailures, 0);
        this.RaiseStatusChanged(PersonaState.Online, null);
    }

    /// <inheritdoc />
    void IRoomSessionOwner.ReportIncompleteStop(StopReason reason)
    {
        Interlocked.Exchange(ref this.consecutiveTurnFailures, 0);
        this.RaiseStatusChanged(
            PersonaState.Degraded,
            $"The last Turn ended without a reply — {DescribeIncompleteStop(reason)}.");
    }

    /// <inheritdoc />
    void IRoomSessionOwner.ReportTurnFailure(string roomName, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roomName);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        // D26, RS §6.8: the reason always names the Room the failed Turn belonged to - a same-named
        // Room already carries D16's " #xxxxxx" disambiguating suffix in roomName, which is what
        // actually tells the Human which one failed.
        var count = Interlocked.Increment(ref this.consecutiveTurnFailures);
        string message;
        if (string.Equals(reason, PersonaSupervisor.SignInAgainReason, StringComparison.Ordinal))
        {
            // Spec §4: the sign-in instruction is the whole reason; the Room prefix and the
            // repeated-failure wording would bury the one thing the Human has to do.
            message = reason;
        }
        else if (count >= 3)
        {
            message = string.Create(
                CultureInfo.InvariantCulture,
                $"{count} consecutive Turns have failed; this is unlikely to be transient — the last, in Room '{roomName}': {reason}");
        }
        else
        {
            message = $"A Turn in Room '{roomName}' failed — {reason}";
        }

        this.RaiseStatusChanged(PersonaState.Degraded, message);
    }

    /// <inheritdoc />
    void IRoomSessionOwner.ReportOffline(string reason) => this.RaiseStatusChanged(PersonaState.Offline, reason);

    /// <inheritdoc />
    void IRoomSessionOwner.ReportLoopEnded(string loopName, Exception? exception) =>
        this.ReportLoopEndedUnlessShuttingDown(loopName, exception, CancellationToken.None);

    /// <inheritdoc />
    async Task<TranscriptTail?> IRoomSessionOwner.ReadTranscriptAsync(
        string roomId, string? afterMessageId, string beforeMessageId, int max, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roomId);
        ArgumentException.ThrowIfNullOrWhiteSpace(beforeMessageId);

        // Guid.CreateVersion7, exactly as ProcessWorkItemAsync mints a Message id: a 32-character
        // lowercase-hex string NameRules.IsValidId accepts, unique enough that the read loop's
        // pendingTranscriptReads lookup below never collides with another Turn's in-flight read.
        var requestId = Guid.CreateVersion7().ToString("N");
        var pending = new TaskCompletionSource<TranscriptTail?>(TaskCreationOptions.RunContinuationsAsynchronously);
        this.pendingTranscriptReads[requestId] = pending;

        try
        {
            await ((IRoomSessionOwner)this).WriteAsync(new ReadTranscript(requestId, roomId, afterMessageId, beforeMessageId, max), cancellationToken).ConfigureAwait(false);
            return await pending.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or ObjectDisposedException)
        {
            // RS §9 E-3: a refused or timed-out Transcript read is a Warning, never a Turn failure -
            // the Turn goes ahead without the block, exactly as if this Room had never seen one.
            this.logger.LogWarning(
                ex, "Persona '{PersonaName}' Transcript read for room {RoomId} was not answered in time.", this.persona.Name, roomId);
            return null;
        }
        finally
        {
            this.pendingTranscriptReads.TryRemove(requestId, out _);
        }
    }

    /// <inheritdoc />
    void IRoomSessionOwner.ReportModels(IReadOnlyList<AgentModelOption> models)
    {
        // IAgentSession.Models' own doc comment: an EMPTY list means unknown, never "no models are
        // available", so it must never produce a Degraded report. Only a genuinely non-empty catalog
        // that omits the stored Model is worth a warning - and only a warning: the session still
        // started on the Adapter's own default, and the Persona still answers (rules.md: "A Model the
        // agent does not advertise is a warning, never a failure"). Reported at most once per runner
        // (D23 correction 17 / D24 correction 23), from whichever Room Session opens first.
        if (this.persona.Model is not { Length: > 0 } storedModel || models.Count == 0
            || models.Any(model => string.Equals(model.Id, storedModel, StringComparison.Ordinal)))
        {
            return;
        }

        if (Interlocked.CompareExchange(ref this.modelWarningReported, 1, 0) != 0)
        {
            return;
        }

        this.modelWarning = $"The Model '{storedModel}' is not in the Adapter's catalog; running on its default.";

        // Reported as Online, which a runner with a standing warning turns into Degraded with every one of them.
        this.RaiseStatusChanged(PersonaState.Online, null);
    }

    /// <summary>Brings the Persona online. A Skill missing at the start is watched for until the runner stops or the start fails.</summary>
    /// <param name="cancellationToken">Cancels the start.</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        this.WatchForMissingSkills();
        try
        {
            await this.ConnectAndOpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // The caller reports this runner Offline next; a Skill appearing must not report over that.
            this.StopWatchingForSkills();
            throw;
        }
    }

    /// <summary>Subscribes to <see cref="SkillStore.SkillsChanged"/> when a Skill was missing at the start.</summary>
    private void WatchForMissingSkills()
    {
        if (this.skills is null || this.missingSkills.Count == 0)
        {
            return;
        }

        this.skills.SkillsChanged += this.OnSkillsChanged;

        // A Skill that appeared between the start's own check and this subscription raised nothing this runner heard.
        this.OnSkillsChanged();
    }

    /// <summary>Unsubscribes; once this returns, no Skill change reports anything for this runner.</summary>
    private void StopWatchingForSkills()
    {
        if (this.skills is not null)
        {
            this.skills.SkillsChanged -= this.OnSkillsChanged;
        }

        // Waits out a handler already in flight, and refuses one that was captured before the unsubscribe.
        lock (this.statusLock)
        {
            this.skillReportsStopped = true;
        }
    }

    /// <summary>
    /// Reports the standing reason again when a Skill appearing or disappearing changed its words and it is what the Human
    /// is being shown. Only the words change: the session keeps the Skills it started with, so nothing restarts here.
    /// </summary>
    private void OnSkillsChanged()
    {
        lock (this.statusLock)
        {
            if (this.skillReportsStopped
                || this.shownStanding is not { } shown
                || string.Equals(shown, this.ComposeStanding(), StringComparison.Ordinal))
            {
                return;
            }

            this.RaiseStatusChanged(PersonaState.Online, null);
        }
    }

    /// <summary>
    /// The standing reason as it reads now: the start warnings in their own order, each missing Skill that exists by now
    /// saying to Restart, then the Model warning.
    /// </summary>
    /// <returns>The reason, or <see langword="null"/> when there is nothing to warn about.</returns>
    private string? ComposeStanding()
    {
        List<string> warnings = [.. this.startWarnings];
        if (this.skills is not null)
        {
            foreach (Skill found in this.skills.Resolve(this.missingSkills).Skills)
            {
                int at = warnings.IndexOf(SkillStore.MissingWarning(found.Name));
                if (at >= 0)
                {
                    warnings[at] = $"Skill '{found.Name}' now exists. Click Restart on the Agent's card to use it.";
                }
            }
        }

        if (this.modelWarning is { } model)
        {
            warnings.Add(model);
        }

        return warnings.Count > 0 ? string.Join(' ', warnings) : null;
    }

    /// <summary>Connects to the pipe, registers the Agent, starts its host and begins reading.</summary>
    /// <param name="cancellationToken">Cancels the start.</param>
    private async Task ConnectAndOpenAsync(CancellationToken cancellationToken)
    {
        var client = await this.ConnectAsync(cancellationToken).ConfigureAwait(false);
        var jsonLineStream = new JsonLineStream(client);
        this.stream = jsonLineStream;

        var welcome = await this.RegisterAsync(jsonLineStream, cancellationToken).ConfigureAwait(false);

        this.agentId = welcome.AgentId;
        this.ResetAgentStateAndSeedRoomNames(welcome);

        // Only now, with Registration complete, does the Agent id exist, so only now can the host
        // be started with the tools bound to it by construction (docs/engineering/acp-agent-guide.md §3.6).
        // this.host is assigned BEFORE the session opens, so a failed first open is still disposed
        // with the runner - StopAsync's this.host-is-not-null disposal covers it.
        var startedHost = await this.factory.StartAsync(this.persona, welcome.AgentId, cancellationToken).ConfigureAwait(false);
        this.host = startedHost;

        this.SyncRoomSessionStore(startedHost, welcome);

        var roomPool = this.CreatePool(startedHost);
        this.pool = roomPool;

        // Per-Room mode opens the Room with exactly two Members, one of them the Human - the same
        // predicate as the Greeting's below, without IsEmpty: unlike the Greeting, this open must
        // happen whether or not that Room already has Messages. Shared mode ignores this id and opens
        // its one shared session instead. Opened here, exactly where this runner opened its one
        // session before, so the start-up failure modes are unchanged; it goes through the same
        // resume path as any later lazy open (D24 correction 18), and the Model-not-in-catalog
        // warning this open may trigger now arrives through IRoomSessionOwner.ReportModels (D24
        // correction 23) rather than a one-time check here.
        var humanRoom = welcome.Rooms.FirstOrDefault(room =>
            room.Team is null && room.Members.Count == 2 && room.Members.Any(member => member.Kind == UserKind.Human));
        await roomPool.OpenAtStartAsync(humanRoom?.Id, cancellationToken).ConfigureAwait(false);

        this.QueueGreetingIfDue(roomPool, welcome);

        this.readLoopTask = this.RunReadLoopAsync(this.runCts.Token);
    }

    /// <summary>Sends the Hello and returns the server's Welcome, or throws when the handshake is refused.</summary>
    /// <param name="jsonLineStream">The connected stream.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The Welcome envelope.</returns>
    private async Task<Welcome> RegisterAsync(JsonLineStream jsonLineStream, CancellationToken cancellationToken)
    {
        var description = BuildDescription(this.persona.Text);
        await jsonLineStream.WriteAsync(new Hello(this.persona.Name, description, DurableQueue: true), cancellationToken).ConfigureAwait(false);

        var welcomeMessage = await jsonLineStream.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (welcomeMessage is not Welcome welcome)
        {
            // A ProtocolError carries the one useful fact in this failure - which of invalidName or
            // nameReserved the server refused the handshake for (AgentConnection lines 62-73) - so it
            // is spelled out rather than discarded behind its type name.
            var received = welcomeMessage switch
            {
                null => "end of stream.",
                ProtocolError error => $"a ProtocolError ({error.Code}: {error.Message}).",
                _ => $"{welcomeMessage.GetType().Name}.",
            };

            throw new InvalidOperationException(
                $"Expected a Welcome envelope for Persona '{this.persona.Name}' but received {received}");
        }

        return welcome;
    }

    /// <summary>Forgets any per-Agent state left from an earlier connection and seeds the known Room names from the Welcome.</summary>
    /// <param name="welcome">The server's Welcome.</param>
    private void ResetAgentStateAndSeedRoomNames(Welcome welcome)
    {
        // Self-heal for roadmap item 8: ADR-0005 says a forgotten mcp__team__unfollow_room self-heals
        // on restart. With the follow set living in the RoomFollows singleton rather than a field on
        // this instance, that no longer comes free from object lifetime - a singleton outlives any one
        // runner - so it must be done explicitly, here, before the read loop below ever calls
        // IsFollowing for this Agent id. Doing it up front also covers an Agent that reconnects on the
        // same pipe without this PersonaRunner ever being recreated.
        this.roomFollows.ClearAgent(welcome.AgentId);
        this.ownPosts?.ClearAgent(welcome.AgentId);
        this.turnActivity?.ClearAgent(welcome.AgentId);
        this.contextFill?.ClearAgent(welcome.AgentId);

        // D16 P0-3: seeded before the Greeting block below (which also labels its Room) and before
        // the read loop starts, so RoomLabels.Distinguish always has this runner's full set of known
        // Rooms to compare against, from the very first Turn.
        foreach (var room in welcome.Rooms)
        {
            this.knownRoomNames[room.Id] = room.Name;
        }
    }

    /// <summary>Prunes the stored Room Session entries against the Welcome's Rooms (per-Room mode), or forgets them all (shared mode).</summary>
    /// <param name="startedHost">The started host, whose profile decides per-Room versus shared mode.</param>
    /// <param name="welcome">The server's Welcome.</param>
    private void SyncRoomSessionStore(IPersonaHost startedHost, Welcome welcome)
    {
        // RS §6.6: pruned at start against Welcome.Rooms - nothing else tells this runner a Room was
        // deleted while it was offline. Per-Room mode only (finding P-15: shared mode never touches
        // the store); a null roomSessions (P-13's "absent means off" for a caller that predates D24)
        // is likewise a no-op.
        if (this.roomSessions is not null && startedHost.Profile.SessionPerRoom)
        {
            this.roomSessions.Prune(this.persona.Name, welcome.Rooms.Select(room => room.Id).ToList());
            this.SeedContextFill(startedHost, welcome);
        }
        else if (this.roomSessions is not null)
        {
            // E-12: shared mode never resumes (finding P-15), so any stored entries here are stale -
            // most likely left behind by a switch away from per-Room. Forgetting them on every shared
            // start is what makes a later switch back to per-Room start fresh rather than resuming
            // against a session, Model, Effort or Work Mode that no longer matches.
            this.roomSessions.ForgetAll(this.persona.Name);
        }
    }

    /// <summary>
    /// Shows each Room's last stored context reading again after a restart. Only an entry the Persona would
    /// still resume qualifies, because a fresh open starts an empty context; a resume that then fails opens
    /// fresh, and that open forgets the seeded reading.
    /// </summary>
    /// <param name="startedHost">The started host, whose profile id the stored entries must match.</param>
    /// <param name="welcome">The server's Welcome.</param>
    private void SeedContextFill(IPersonaHost startedHost, Welcome welcome)
    {
        if (this.contextFill is null || this.roomSessions is null)
        {
            return;
        }

        foreach (var room in welcome.Rooms)
        {
            RoomSessionEntry? entry = this.roomSessions.Get(this.persona.Name, room.Id);
            if (entry is { ContextUsed: { } used } && startedHost.CanResume && entry.Matches(startedHost.Profile.Id, this.persona))
            {
                this.contextFill.Report(welcome.AgentId, room.Id, used, entry.ContextSize);
            }
        }
    }

    /// <summary>Creates the Room Session pool for the started host.</summary>
    /// <param name="startedHost">The started host.</param>
    /// <returns>The pool.</returns>
    private RoomSessionPool CreatePool(IPersonaHost startedHost)
    {
        // RS §6.2: the pool owns lazy per-Room opens, eviction and Stop routing; in shared mode (RS
        // principle 6: "SessionPerRoom: false is today plus Phase 0") it holds one RoomSession,
        // RoomId null, serving every Room this Agent is in. Persona and roomSessions (D24) let every
        // Room Session it creates resume by id when the Adapter, Model, Effort and Work Mode all still match.
        return new RoomSessionPool(
            startedHost,
            this,
            this.persona,
            this.prompts,
            this.options.Acp,
            this.timeProvider,
            this.logger,
            this.runCts.Token,
            this.roomSessions,
            this.ownPosts,
            this.agentId,
            this.turnActivity,
            this.enrichers,
            this.elicitationBridge,
            this.contextFill,
            this.sessionSettings,
            this.lastCatchUp,
            this.hooks,
            this.memoryPaths);
    }

    /// <summary>Queues the Greeting for a Chief of Staff with an empty Human Room, at most once per runner lifetime.</summary>
    /// <param name="roomPool">The pool the Greeting is queued on.</param>
    /// <param name="welcome">The server's Welcome.</param>
    private void QueueGreetingIfDue(RoomSessionPool roomPool, Welcome welcome)
    {
        // The Greeting (Spec §6.14): queued here, only now that the session opened successfully, so a
        // failed start never leaves a queued Turn with no session. At most once per runner lifetime
        // (greetingQueued), only for the built-in Chief of Staff (_builtin: chief-of-staff in the
        // Persona's own text - the runner never reads the database, only what arrived in this
        // Welcome), and only for a Room with exactly two Members, one of them the Human, that has
        // taken no Messages yet.
        if (!this.greetingQueued &&
            PersonaFrontmatter.TryReadIdentity(this.persona.Text, out var identity, out _) &&
            string.Equals(identity.Builtin, BuiltinAgent.ChiefOfStaffMarker, StringComparison.Ordinal))
        {
            var emptyHumanRoom = welcome.Rooms.FirstOrDefault(room =>
                room.Team is null && room.Members.Count == 2 && room.Members.Any(member => member.Kind == UserKind.Human) && room.IsEmpty);
            if (emptyHumanRoom is not null)
            {
                this.greetingQueued = true;
                var greetingSequence = Interlocked.Increment(ref this.sequenceCounter);
                var greetingRoomName = RoomLabels.Distinguish(emptyHumanRoom.Id, emptyHumanRoom.Name, this.knownRoomNames);
                roomPool.Enqueue(new QueuedWork(
                    greetingSequence,
                    new WorkItem(emptyHumanRoom.Id, greetingRoomName, string.Empty, string.Empty, [], WorkItemKind.Greeting, Team: emptyHumanRoom.Team)));
            }
        }
    }

    /// <summary>
    /// Delegates to the pool's idle sweep (RS §6.2). The production caller is the pool's own 30-second
    /// timer; this is the test seam that lets a test drive the sweep directly against a settable
    /// clock rather than waiting out real minutes.
    /// </summary>
    internal Task SweepIdleSessionsAsync() => this.pool?.SweepIdleAsync() ?? Task.CompletedTask;

    public async Task StopAsync()
    {
        if (this.runCts.IsCancellationRequested)
        {
            return;
        }

        await this.runCts.CancelAsync().ConfigureAwait(false);
        this.StopWatchingForSkills();

        await SafeAwaitAsync(this.readLoopTask).ConfigureAwait(false);

        // RoomSessionPool.DisposeAsync disposes every Room Session it holds, then the host (RS §6.2
        // "Disposal"). this.host is assigned BEFORE the pool is constructed, so a host that started
        // but never got as far as the pool (unreachable in practice, but not provably impossible) is
        // still disposed here rather than leaked.
        // try/finally: a host that throws while stopping must still let the stream close and the
        // command list be forgotten - the exception then reaches the caller, which decides what to do.
        try
        {
            if (this.pool is not null)
            {
                await this.pool.DisposeAsync().ConfigureAwait(false);
            }
            else if (this.host is not null)
            {
                await this.host.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            if (this.stream is not null)
            {
                await this.stream.DisposeAsync().ConfigureAwait(false);
            }

            // A stopped Agent offers nothing; the next runner relearns the list from its Adapter.
            this.commands?.Forget(this.persona.Name);

            // A stopped Agent has no context. After the pool is disposed, so a last usage update
            // cannot bring an entry back.
            if (this.agentId is { } stoppedAgentId)
            {
                this.contextFill?.ClearAgent(stoppedAgentId);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;
        await this.StopAsync().ConfigureAwait(false);
        this.runCts.Dispose();
    }

    private async Task RunReadLoopAsync(CancellationToken ct)
    {
        Exception? terminatingException = null;
        try
        {
            while (true)
            {
                var message = await this.stream!.ReadAsync(ct).ConfigureAwait(false);
                if (message is null)
                {
                    return;
                }

                if (message is MessagePosted posted)
                {
                    this.OnMessagePosted(posted);
                }
                else if (message is TranscriptTail tail)
                {
                    this.OnTranscriptTail(tail);
                }
                else if (message is ProtocolError error)
                {
                    this.OnProtocolError(error);
                }
                else if (message is StartAfresh afresh)
                {
                    if (this.pool is not null)
                    {
                        await this.pool.StartAfreshAsync(afresh.RoomId, ct).ConfigureAwait(false);
                    }
                }
                else if (message is GoldfishBegin or GoldfishEnd)
                {
                    await this.OnGoldfishMessageAsync(message, ct).ConfigureAwait(false);
                }
                else if (message is StopTurn stop)
                {
                    // The mark is the runner's sequence counter right now (D22 correction 2); what it drops is RoomSession's business (P-6).
                    var mark = Interlocked.Read(ref this.sequenceCounter);
                    if (this.pool is not null)
                    {
                        await this.pool.StopAsync(stop.RoomId, mark, ct).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            terminatingException = ex;
            this.logger.LogWarning(ex, "Persona '{PersonaName}' read loop stopped unexpectedly.", this.persona.Name);
        }
        finally
        {
            this.ReportLoopEndedUnlessShuttingDown("read loop", terminatingException, ct);
        }
    }

    /// <summary>Handles the server's goldfish messages: a Begin opens the slot, an End closes it when it is held.</summary>
    /// <param name="message">A <see cref="GoldfishBegin"/> or a <see cref="GoldfishEnd"/>.</param>
    /// <param name="ct">The run's own cancellation token.</param>
    private async Task OnGoldfishMessageAsync(ProtocolMessage message, CancellationToken ct)
    {
        if (message is GoldfishBegin begin)
        {
            await this.OnGoldfishBeginAsync(begin, ct).ConfigureAwait(false);
        }
        else if (message is GoldfishEnd end && this.pool is { } endPool && string.Equals(endPool.GoldfishPossessionId, end.PossessionId, StringComparison.Ordinal))
        {
            // Only the open slot's own possession closes it: an End for a Begin this runner refused must leave the slot alone.
            await endPool.CloseGoldfishAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Opens the goldfish slot for a possession, queues its brief and reports Opened. A slot that cannot be opened (the host has one session
    /// for every Room, or the slot is taken) reports Failed and leaves the slot as it was; a failure after this Begin's own open reports Failed
    /// and closes the slot it opened.
    /// </summary>
    /// <param name="begin">The server's request.</param>
    /// <param name="ct">The run's own cancellation token.</param>
    private async Task OnGoldfishBeginAsync(GoldfishBegin begin, CancellationToken ct)
    {
        RoomSessionPool? goldfishPool = this.pool;
        if (goldfishPool is null)
        {
            await this.WriteGoldfishReportAsync(new GoldfishReport(begin.PossessionId, GoldfishReportKind.Failed, Detail: "The runner has no session pool yet."), ct).ConfigureAwait(false);
            return;
        }

        try
        {
            goldfishPool.OpenGoldfish(begin.RoomId, new CleanSessionSpec(begin.PossessionId, begin.RoomId, begin.TaskId));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            // Nothing of this Begin was opened: a slot already held by another possession is left undisturbed.
            await this.WriteGoldfishReportAsync(new GoldfishReport(begin.PossessionId, GoldfishReportKind.Failed, Detail: ex.Message), ct).ConfigureAwait(false);
            return;
        }

        try
        {
            string roomName = this.knownRoomNames.TryGetValue(begin.RoomId, out string? known) ? known : begin.RoomId;
            WorkItem brief = new(
                begin.RoomId, RoomLabels.Distinguish(begin.RoomId, roomName, this.knownRoomNames), "Huddle", begin.Brief, [], WorkItemKind.GoldfishBrief);
            goldfishPool.EnqueueGoldfish(new QueuedWork(Interlocked.Increment(ref this.sequenceCounter), brief));
            await this.WriteGoldfishReportAsync(new GoldfishReport(begin.PossessionId, GoldfishReportKind.Opened), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            await this.WriteGoldfishReportAsync(new GoldfishReport(begin.PossessionId, GoldfishReportKind.Failed, Detail: ex.Message), ct).ConfigureAwait(false);
            await goldfishPool.CloseGoldfishAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Writes one goldfish report, swallowing a write the pipe cannot take: the server learns of a lost runner another way.</summary>
    /// <param name="report">The report.</param>
    /// <param name="ct">The run's own cancellation token.</param>
    private async Task WriteGoldfishReportAsync(GoldfishReport report, CancellationToken ct)
    {
        try
        {
            await ((IRoomSessionOwner)this).WriteAsync(report, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug(ex, "Persona '{PersonaName}' could not send a goldfish report for possession {PossessionId}.", this.persona.Name, report.PossessionId);
            }
        }
    }

    /// <summary>Whether a Message is owed to this Agent in a Room where it is possessed: it Mentions the Agent, or the Room is one-to-one.</summary>
    /// <param name="posted">The delivered Message.</param>
    /// <returns><see langword="true"/> when the goldfish owes it a reply.</returns>
    private static bool OwedToGoldfish(MessagePosted posted) => posted.Mentioned || posted.Members.Count == 2;

    /// <summary>
    /// Sends a Message owed to this Agent in the possession Room to the goldfish: the Message joins the warm Catch-up, so the warm Agent reads
    /// it when it returns, and the goldfish gets it alone. Nothing is taken from the Catch-up or the own posts, and a Command is an ordinary
    /// Message here.
    /// </summary>
    /// <param name="posted">The delivered Message.</param>
    /// <returns><see langword="true"/> when the goldfish took it; <see langword="false"/> when it is not owed to this Agent, there is no
    /// possession in its Room, or the slot closed meanwhile.</returns>
    private bool TryRouteToGoldfish(MessagePosted posted)
    {
        if (this.pool is not { } goldfishPool
            || !string.Equals(goldfishPool.GoldfishRoomId, posted.RoomId, StringComparison.Ordinal)
            || !OwedToGoldfish(posted))
        {
            return false;
        }

        WorkItem item = new(
            posted.RoomId,
            RoomLabels.Distinguish(posted.RoomId, posted.RoomName, this.knownRoomNames),
            posted.Message.SenderName,
            posted.Message.Text,
            [],
            WorkItemKind.GoldfishMessage,
            TriggerMessageId: posted.Message.Id,
            Team: posted.Team,
            Redelivery: posted.Redelivery);
        try
        {
            goldfishPool.EnqueueGoldfish(new QueuedWork(Interlocked.Increment(ref this.sequenceCounter), item));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            // The possession ended between the check and the queue: the warm path takes the Message instead.
            return false;
        }

        // Added only once the goldfish has the Message, so the warm path never reads it twice.
        this.AppendCatchUp(posted.RoomId, posted.Message.SenderName, posted.Message.Text);
        return true;
    }

    /// <summary>Routes one posted Message by the <see cref="ReplyGate"/>'s decision: reply, read as context only, or decline.</summary>
    /// <param name="posted">The delivered Message.</param>
    private void OnMessagePosted(MessagePosted posted)
    {
        // D16 P0-3: kept current before anything below reads it, including the
        // catch-up-only branch, so a rename is picked up from the very next delivery in
        // that Room regardless of which ReplyDecision it gets (RS §9 E-7).
        this.knownRoomNames[posted.RoomId] = posted.RoomName;

        // A new Human Message ends the unattended run, so the per-Persona token Budget starts over (a re-sent one does not).
        if (SenderIsHuman(posted) && posted.Redelivery is null)
        {
            this.ResetTokenBudget();
        }

        if (this.TryRouteRedelivery(posted))
        {
            return;
        }
        var following = this.agentId is not null && this.listeners.IsListening(this.agentId, posted.RoomId);
        switch (ReplyGate.Decide(
            posted.Mentioned, posted.Members.Count, posted.AgentMessagesSinceHuman, posted.Budget, following, string.Equals(posted.Message.SenderId, KnownIds.Huddle, StringComparison.Ordinal)))
        {
            case ReplyDecision.Reply:
                this.EnqueueReply(posted);
                break;

            case ReplyDecision.CatchUp:
                // Nothing is submitted to the agent until it is Mentioned (the repo owner's
                // absolute rule), but the Message is not thrown away: it rides along, as
                // context only, the next time this Agent is Mentioned in that Room.
                if (this.logger.IsEnabled(LogLevel.Information))
                {
#pragma warning disable HAA0601 // Boxing a value-type log argument is the cost of ILogger params object[]; accepted together with HAA0101.
                    this.logger.LogInformation(
                        "Persona '{PersonaName}' read a message in room {RoomId} as context only: it was not mentioned and the room has {MemberCount} members.",
                        this.persona.Name,
                        posted.RoomId,
                        posted.Members.Count);
#pragma warning restore HAA0601
                }

                this.AppendCatchUp(posted.RoomId, posted.Message.SenderName, posted.Message.Text);
                this.ReportDeclined(posted);
                break;

            case ReplyDecision.BudgetExhausted:
                // Deliberately NOT buffered as Catch-up. A Catch-up Message was missed; this
                // one is being held, and if the Human extends the Room's Budget this exact
                // Message is delivered again - at which point a buffered copy would reach the
                // model twice in one prompt.
#pragma warning disable HAA0601 // Boxing a value-type log argument is the cost of ILogger params object[]; accepted together with HAA0101.
                this.logger.LogWarning(
                    "Persona '{PersonaName}' declined a turn in room {RoomId}: the room has spent its budget of {Budget} agent messages.",
                    this.persona.Name,
                    posted.RoomId,
                    posted.Budget);
#pragma warning restore HAA0601
                this.ReportDeclined(posted);
                break;
        }
    }

    /// <summary>
    /// Tells the server the Reply Gate declined a delivery, so a row it queued for it closes as declined (Turn Queue spec,
    /// section 5.5). Sent for every declined delivery: the server ignores an id it holds no row for. Nothing is sent once
    /// the run token is cancelled, and a write that fails is logged and dropped; it never reaches the read loop.
    /// </summary>
    /// <param name="posted">The declined delivery.</param>
    private void ReportDeclined(MessagePosted posted)
    {
        CancellationToken runToken = this.runCts.Token;
        if (runToken.IsCancellationRequested)
        {
            return;
        }

        QueueAck ack = new(posted.RoomId, [posted.Message.Id], QueueAckKind.Finished, Outcome: QueueOutcome.Declined);
        _ = this.WriteDeclinedAckAsync(ack, runToken);
    }

    /// <summary>Starts the per-Persona token Budget over after a Human Message, and clears the Degraded state a spent one reported (T4.3).</summary>
    private void ResetTokenBudget()
    {
        Interlocked.Exchange(ref this.tokensConsumed, 0);
        this.RaiseStatusChanged(PersonaState.Online, null);
    }

    /// <summary>
    /// Routes a Message the server sends again. It was owed a Turn when it was first sent, so Mention, Member count and following are not
    /// asked again (a rename or a new Member would wrongly drop it); only a spent Budget holds it (Turn Queue spec, section 5.8).
    /// </summary>
    /// <param name="posted">The delivery.</param>
    /// <returns><see langword="true"/> when it was a re-sent one and has been routed; <see langword="false"/> for an ordinary delivery.</returns>
    private bool TryRouteRedelivery(MessagePosted posted)
    {
        if (posted.Redelivery is null)
        {
            return false;
        }

        // A Message already queued or running here sends nothing: its own Turn acks it (spec 5.8), and a Held would park its row.
        if (this.pool?.SessionFor(posted.RoomId)?.HasMessage(posted.Message.Id, posted.Redelivery is not null) == true
            || this.pool?.GoldfishHasMessage(posted.RoomId, posted.Message.Id, resent: true) == true)
        {
            return true;
        }

        if (ReplyGate.BudgetSpent(posted.AgentMessagesSinceHuman, posted.Budget))
        {
            this.ReportHeld(posted);
        }
        else
        {
            this.EnqueueReply(posted);
        }

        return true;
    }

    /// <summary>Tells the server a re-sent delivery is held because the Room's Budget is spent: its row stays waiting (spec 5.8).</summary>
    /// <param name="posted">The held delivery.</param>
    private void ReportHeld(MessagePosted posted)
    {
        CancellationToken runToken = this.runCts.Token;
        if (!runToken.IsCancellationRequested)
        {
            _ = this.WriteDeclinedAckAsync(new QueueAck(posted.RoomId, [posted.Message.Id], QueueAckKind.Held), runToken);
        }
    }

    /// <summary>Writes one decline ack, swallowing a failed write with a debug log.</summary>
    /// <param name="ack">The ack to write.</param>
    /// <param name="runToken">The runner's own run token.</param>
    private async Task WriteDeclinedAckAsync(QueueAck ack, CancellationToken runToken)
    {
        try
        {
            await ((IRoomSessionOwner)this).WriteAsync(ack, runToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException or OperationCanceledException)
        {
            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug(ex, "Persona '{PersonaName}' could not report a declined delivery in room {RoomId}.", this.persona.Name, ack.RoomId);
            }
        }
    }

    /// <summary>
    /// Whether an ordinary Message may be answered together with the Messages queued behind it (Turn Queue spec, section 6.2): two Members,
    /// the Human the sender, and <c>Team:Acp:FoldOneToOne</c> on. A Command never reaches this: its item is built before.
    /// </summary>
    /// <param name="posted">The delivered Message.</param>
    /// <param name="foldOneToOne">The <c>Team:Acp:FoldOneToOne</c> switch.</param>
    /// <returns><see langword="true"/> for the Human's Message in a one-to-one Room with folding on.</returns>
    internal static bool IsFoldable(MessagePosted posted, bool foldOneToOne) =>
        foldOneToOne && posted.Members.Count == 2 && SenderIsHuman(posted);

    /// <summary>Queues the Turn for a Message the Persona decided to reply to, or its command prompt.</summary>
    /// <param name="posted">The delivered Message.</param>
    private void EnqueueReply(MessagePosted posted)
    {
        // Decided BEFORE anything is drained: building an ordinary item takes the
        // Catch-up buffer and own-post lines as a side effect, and a bare command
        // prompt has nowhere to put them, so a command item must leave both queued
        // for the next ordinary Turn (Commands spec, section 6.5). A possessed Agent's Messages go to the goldfish first: a Command there
        // is an ordinary Message.
        if (this.TryRouteToGoldfish(posted))
        {
            return;
        }

        // A Message that is not owed to the goldfish (a followed Room's, say) starts no warm Turn while the Agent is possessed there:
        // it is read as context and waits in the Catch-up for the Agent's return.
        if (string.Equals(this.pool?.GoldfishRoomId, posted.RoomId, StringComparison.Ordinal) && !OwedToGoldfish(posted))
        {
            this.AppendCatchUp(posted.RoomId, posted.Message.SenderName, posted.Message.Text);
            this.ReportDeclined(posted);
            return;
        }

        if (this.TryBuildCommandItem(posted, out var commandItem))
        {
            this.pool?.Enqueue(new QueuedWork(Interlocked.Increment(ref this.sequenceCounter), commandItem));
            return;
        }

        // A Message already queued or running here is ignored before anything is drained, so the ignored
        // duplicate takes no Catch-up or own-post lines with it (RoomSession.Enqueue is the backstop).
        if (this.pool?.SessionFor(posted.RoomId)?.HasMessage(posted.Message.Id, posted.Redelivery is not null) == true)
        {
            return;
        }

        var missed = this.TakeCatchUp(posted.RoomId);

        // D27, RS §6.7, finding P-22: drained here, in the read loop, beside
        // TakeCatchUp - not by the pool at Turn start - so a post made into this
        // Room after this item was already queued is not missed (RS principle 4).
        IReadOnlyList<string> ownPostLines = this.agentId is { } takeAgentId && this.ownPosts is { } ownPostsTake
            ? ownPostsTake.Take(takeAgentId, posted.RoomId)
            : [];
        var labelledRoomName = RoomLabels.Distinguish(posted.RoomId, posted.RoomName, this.knownRoomNames);
        var item = new WorkItem(
            posted.RoomId, labelledRoomName, posted.Message.SenderName, posted.Message.Text, missed,
            TriggerMessageId: posted.Message.Id,
            OwnPostLines: ownPostLines.Count > 0 ? ownPostLines : null,
            Team: posted.Team,
            Redelivery: posted.Redelivery,
            Foldable: IsFoldable(posted, this.options.Acp.FoldOneToOne),
            JoinedIn: this.IsJoinedIn(posted));
        var sequence = Interlocked.Increment(ref this.sequenceCounter);

        // Never call the agent from the read loop: hand the item to the pool,
        // which routes it to the shared session or that Room's own one.
        this.pool?.Enqueue(new QueuedWork(sequence, item));
    }

    /// <summary>
    /// Whether this Turn exists although nobody Mentioned the Agent, in a group Room that lets Agents join in (ADR-0116), so
    /// its prompt must say that passing is fine. A Room of two answers every Message anyway.
    /// </summary>
    /// <param name="posted">The delivery being queued.</param>
    /// <returns><see langword="true"/> when the prompt carries the join-in line.</returns>
    private bool IsJoinedIn(MessagePosted posted) =>
        !posted.Mentioned && posted.Members.Count > 2 && this.listeners.IsJoinIn(posted.RoomId);

    /// <summary>Completes the matching pending Transcript read with the answer.</summary>
    /// <param name="tail">The Transcript answer.</param>
    private void OnTranscriptTail(TranscriptTail tail)
    {
        // Completes the matching ReadTranscriptAsync wait, if one is still pending; an
        // answer to a read this runner already gave up on (its own 10-second wait
        // elapsed) finds nothing to complete and is simply dropped.
        if (this.pendingTranscriptReads.TryRemove(tail.RequestId, out var pendingTranscript))
        {
            pendingTranscript.TrySetResult(tail);
        }
    }

    /// <summary>Handles a ProtocolError: a refused Transcript read completes its wait; any other refusal is logged and may degrade the Persona.</summary>
    /// <param name="error">The error the server sent.</param>
    private void OnProtocolError(ProtocolError error)
    {
        // D24 correction 21: a refused ReadTranscript answers with a ProtocolError whose
        // RelatedMessageId is the pending RequestId, and that match is checked BEFORE the
        // NotMember/UnknownRoom/BadMessage arm below - a Transcript refusal is a Warning
        // only (RS §9 E-3), never the Degraded "a post was refused" report that arm makes.
        if (error.RelatedMessageId is not null
            && this.pendingTranscriptReads.TryRemove(error.RelatedMessageId, out var pendingTranscript))
        {
            pendingTranscript.TrySetResult(null);
            this.logger.LogWarning(
                "Persona '{PersonaName}' had a Transcript read refused: {Code} - {Reason}",
                this.persona.Name,
                error.Code,
                error.Message);
        }
        else
        {
            // Dropped silently until now, which made a refused post - a spent Budget, a Room
            // this Agent is not a Member of - invisible outside the server's own log. The
            // Room can now be named: ProcessWorkItemAsync mints a messageId for every post,
            // so error.RelatedMessageId correlates back to the Turn that sent it. Wiring
            // that correlation into this log line is a later task.
            this.logger.LogWarning(
                "Persona '{PersonaName}' had a message refused: {Code} - {Reason}",
                this.persona.Name,
                error.Code,
                error.Message);

            // notMember/unknownRoom/badMessage are a real misconfiguration the Human should
            // see. budgetExhausted is deliberately excluded: ADR-0006 already owns that
            // surface (the Room view asks the Human, with Continue), and a Degraded badge
            // there would mark an Agent that is working exactly as designed.
            if (error.Code is ErrorCodes.NotMember or ErrorCodes.UnknownRoom or ErrorCodes.BadMessage)
            {
                this.RaiseStatusChanged(PersonaState.Degraded, $"A post was refused — {error.Message}");
            }
        }
    }

    private async Task<NamedPipeClientStream> ConnectAsync(CancellationToken ct)
    {
        NamedPipeClientStream? client = await PipeClientConnector.TryConnectAsync(this.options.PipeName, ct).ConfigureAwait(false);
        if (client is not null)
        {
            return client;
        }


        throw new InvalidOperationException(
            $"Persona '{this.persona.Name}' failed to connect to pipe '{this.options.PipeName}' after {PipeClientConnector.Attempts} attempts.");
    }

    /// <summary>
    /// Raises <see cref="StatusChanged"/>. This runner never decides whether anything actually
    /// changed - <see cref="PersonaHealth.Report"/>, reached through <see cref="PersonaSupervisor"/>'s
    /// subscription, is the sole judge of that, so every call here is unconditional.
    /// </summary>
    /// <remarks>An <see cref="PersonaState.Online"/> is reported as <see cref="PersonaState.Degraded"/> while this runner has a
    /// standing warning: a completed Turn says the session works, not that it has what its Persona names.</remarks>
    /// <param name="state">What is now known about this Persona's Agent.</param>
    /// <param name="reason">Why, when known; otherwise <see langword="null"/>.</param>
    private void RaiseStatusChanged(PersonaState state, string? reason)
    {
        // An Adapter that has gone offers nothing, even though this runner has not stopped: its list
        // goes now, so a card and the command routing stop offering what cannot run. The next
        // advertisement from a reconnected Adapter refills it.
        if (state == PersonaState.Offline)
        {
            this.commands?.Forget(this.persona.Name);
        }

        lock (this.statusLock)
        {
            var standing = state == PersonaState.Online ? this.ComposeStanding() : null;
            this.shownStanding = standing;
            if (this.StatusChanged is not { } handlers)
            {
                return;
            }

            var status = new PersonaStatus(standing is null ? state : PersonaState.Degraded, standing ?? reason, this.timeProvider.GetUtcNow());
            // Reporting health must never be able to kill the Agent it is reporting on. Every
            // one of this runner's loops raises this, some of them from a finally, so an
            // unguarded subscriber could both end the loop and mask the exception that ended it
            // - turning a diagnostic into the outage it exists to describe. Same reasoning, and
            // the same shape, as RoomEvents.Publish.
            EventRaise.Isolated(handlers, status, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.StatusChanged)));
        }
    }

    /// <summary>
    /// Reports <see cref="PersonaState.Offline"/> when one of this runner's long-lived loops has
    /// ended for any reason other than the run itself being cancelled. A dead loop otherwise leaves
    /// the pipe open with nothing left reading or writing it, and <c>AgentGateway.IsOnline</c> alone
    /// cannot tell a deaf Agent from a healthy one - see <see cref="PersonaStatusResolver"/>.
    /// </summary>
    /// <param name="loopName">Which loop ended, named in the reported reason.</param>
    /// <param name="exception">The exception that ended the loop, if any reached its catch clause.</param>
    /// <param name="ct">The run token; cancelled means this is ordinary shutdown, not a failure.</param>
    private void ReportLoopEndedUnlessShuttingDown(string loopName, Exception? exception, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || this.runCts.IsCancellationRequested)
        {
            // Normal shutdown: nothing to report.
            return;
        }

        var reason = exception switch
        {
            null => $"Its {loopName} ended unexpectedly.",
            IOException => $"The pipe '{this.options.PipeName}' broke: {exception.Message}",
            _ => $"Its {loopName} ended unexpectedly: {exception.Message}",
        };

        this.RaiseStatusChanged(PersonaState.Offline, reason);
    }

    /// <summary>Names, in words fit for the Human, why a Turn ended without producing a reply.</summary>
    /// <param name="reason">One of <see cref="StopReason.MaxTokens"/>, <see cref="StopReason.MaxTurnRequests"/> or <see cref="StopReason.Refusal"/>.</param>
    /// <returns>A short clause completing "The last Turn ended without a reply — ...".</returns>
    private static string DescribeIncompleteStop(StopReason reason) => reason switch
    {
        StopReason.MaxTokens => "it ran out of tokens",
        StopReason.MaxTurnRequests => "it made too many requests",
        StopReason.Refusal => "the Model refused to answer",
#pragma warning disable HAA0601 // Exception path only: the boxed value lives just long enough to build the exception.
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not an incomplete-stop reason."),
#pragma warning restore HAA0601
    };

    /// <summary>
    /// Whether a delivery was authored by the Human. A sender who has left the Room since posting
    /// resolves to no Member at all, and that counts as not-Human on purpose: an unattributable
    /// Message must fail toward the cap rather than reset it.
    /// </summary>
    /// <param name="posted">The delivery to attribute.</param>
    /// <returns><see langword="true"/> only if the sender is still a Member and is the Human.</returns>
    private static bool SenderIsHuman(MessagePosted posted) =>
        posted.Members.FirstOrDefault(m => m.Id == posted.Message.SenderId)?.Kind == UserKind.Human;

    /// <summary>
    /// Reads <paramref name="posted"/> as an Adapter command for this Persona: a Human's Message that
    /// opens with this Persona's Mention and a slash name this Persona currently offers. Takes nothing
    /// from the Catch-up buffer or the own-post memory.
    /// </summary>
    /// <param name="posted">The delivery the Reply Gate said to answer.</param>
    /// <param name="item">The Command work item, when this returns <see langword="true"/>.</param>
    /// <returns><see langword="false"/> for every Message that is not a command, which is then an ordinary Turn.</returns>
    private bool TryBuildCommandItem(MessagePosted posted, [NotNullWhen(true)] out WorkItem? item)
    {
        item = null;
        if (this.commands is null
            || !SenderIsHuman(posted)
            || !AdapterCommandInvocation.TryParse(posted.Message.Text, this.ownHandles, out AdapterCommandCall? call))
        {
            return false;
        }

        AdapterCommand? offered = this.commands.Find(this.persona.Name, call.Name);
        if (offered is null)
        {
            // Not an error: the Adapter may not advertise it (yet, or any more), or the profile may not
            // allow it. The Message goes through as ordinary text, which the framed prompt keeps the
            // Adapter from reading as a command.
            if (this.logger.IsEnabled(LogLevel.Information))
            {
                this.logger.LogInformation(
                    "Persona '{PersonaName}' read '/{CommandName}' in room {RoomId} as an ordinary message: the command is not offered to it.",
                    this.persona.Name,
                    call.Name,
                    posted.RoomId);
            }

            return false;
        }

        item = new WorkItem(
            posted.RoomId,
            RoomLabels.Distinguish(posted.RoomId, posted.RoomName, this.knownRoomNames),
            posted.Message.SenderName,
            posted.Message.Text,
            [],
            WorkItemKind.Command,
            TriggerMessageId: posted.Message.Id,
            Command: new AdapterCommandCall(offered.Name, call.Arguments),
            Team: posted.Team);
        return true;
    }

    private void AppendCatchUp(string roomId, string senderName, string text)
    {
        lock (this.catchUpLock)
        {
            if (!this.catchUpBuffers.TryGetValue(roomId, out var buffer))
            {
                buffer = [];
                this.catchUpBuffers[roomId] = buffer;
            }

            buffer.Add(new CaughtUpMessage(senderName, text));

            var max = this.options.Acp.CatchUpMessages;
            while (buffer.Count > max)
            {
                buffer.RemoveAt(0);
            }
        }
    }

    private CaughtUpMessage[] TakeCatchUp(string roomId)
    {
        lock (this.catchUpLock)
        {
            if (!this.catchUpBuffers.TryGetValue(roomId, out var buffer) || buffer.Count == 0)
            {
                return [];
            }

            var taken = buffer.ToArray();
            buffer.Clear();
            return taken;
        }
    }

    private static string BuildDescription(string personaText)
    {
        // The body, not the raw text: personaText may open with a YAML frontmatter block, whose
        // first line is always "---", not something fit to use as a description.
        var (_, body) = PersonaFrontmatter.Parse(personaText);

        foreach (var rawLine in body.Split('\n'))
        {
            var line = rawLine.Trim().TrimStart('#').Trim();
            if (line.Length == 0)
            {
                continue;
            }

            return line.Length > MaxDescriptionLength ? line[..MaxDescriptionLength] : line;
        }

        return string.Empty;
    }

    private static async Task SafeAwaitAsync(Task? task)
    {
        if (task is null)
        {
            return;
        }

        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Teardown must not throw regardless of how the task ended.
        }
    }
}
