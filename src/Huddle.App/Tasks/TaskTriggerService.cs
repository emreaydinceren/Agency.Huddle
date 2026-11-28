using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Sessions;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Goldfish;
using Agency.Huddle.App.Pipes;
using Agency.Huddle.App.Profile;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Tasks.Wake;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Contracts;
using Microsoft.Extensions.Options;
using System.Globalization;

namespace Agency.Huddle.App.Tasks;

/// <summary>
/// Wakes a Task's assignee when the Task changes (Spec §10, ADR-0026): subscribes to
/// <see cref="TaskEvents.TaskChanged"/> in <see cref="StartAsync"/>, coalesces changes by the same
/// actor to the same Task for <c>Tasks.WakeCoalesceSeconds</c> (Spec §10.3), and when a batch fires
/// posts one Message through <see cref="ChatService"/> that Mentions the latest assignee and lists
/// every batched Change log summary (Spec §10.5). The Message is posted as the actor (D-11): the
/// Human for a Human or outside-Huddle change, the Agent itself for an Agent's change.
/// <para>
/// Fires are started by the coalescing timer (or directly, when the window is zero or less), run as
/// tracked tasks that catch and log everything, and are serialised behind one gate - two batches for
/// the same Task must not interleave their budget and Room decisions (corrections-B3 D9 items 7-9).
/// </para>
/// </summary>
internal sealed partial class TaskTriggerService : IHostedService, IDisposable, IWakePauses
{
    /// <inheritdoc />
    public bool AgentExists(string name) => this.personas.Get(name) is not null;

    /// <inheritdoc />
    public void RestorePaused(TaskId id)
    {
        lock (this.gate)
        {
            _ = this.pausedOpen.Add(id);
        }
    }

    /// <inheritdoc />
    public bool IsHeld(TaskId id)
    {
        lock (this.gate)
        {
            return this.heldWakes.Keys.Any(key => key.TaskId == id);
        }
    }

    /// <inheritdoc />
    public async Task<string?> WakeAsync(TaskId id, string waiting, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(waiting);

        bool open;
        lock (this.gate)
        {
            open = this.pausedOpen.Contains(id) && !this.heldWakes.Keys.Any(key => key.TaskId == id);
        }

        TaskItem? task = open ? this.store.Get(id) : null;
        if (task is null || task.Status == TaskState.Done || task.Location.Closed)
        {
            return null;
        }

        string recipient = string.IsNullOrWhiteSpace(task.Assignee) ? waiting : task.Assignee;
        Dictionary<string, string> values = new(StringComparer.Ordinal)
        {
            ["{{taskId}}"] = id.ToString(),
            ["{{title}}"] = NeutraliseMentions(task.Title),
        };
        string summary = this.prompts.Render(RestartMessageKey, values);
        bool posted = await this.WakeForRequestAsync(task, recipient, TaskActors.Human(this.human), summary, ct).ConfigureAwait(false);
        if (!posted)
        {
            return null;
        }

        this.ForgetHeld(id);
        return recipient;
    }

    /// <summary>The Prompt the Wake button's change line is rendered from (#353).</summary>
    private const string RestartMessageKey = "task.wake.restart";

    /// <summary>The Prompt the wake-up Message is rendered from (Spec §10.5).</summary>
    private const string WakeMessageKey = "task.wake.message";

    /// <summary>The Prompt key of the line added when a Request reaches Done (#350).</summary>
    private const string RequestDoneKey = "task.wake.requestDone";

    /// <summary>More outside-edit changes than this within one coalesce window are logged, not woken (corrections-B3 D9 item 18).</summary>
    private const int MaxOutsideEditsPerWindow = 10;

    /// <summary>An <c>@</c> followed by U+2060 (word joiner): reads as <c>@</c> but no longer starts a Mention (corrections-B3 D9 item 16).</summary>
    private static readonly string NeutralisedAt = "@" + (char)0x2060;

    private readonly TaskEvents events;
    private readonly TaskStore store;
    private readonly TaskActivity activity;
    private readonly TurnActivity turns;
    private readonly ChatService chat;
    private readonly ITeamDirectory directory;
    private readonly PersonaStore personas;
    private readonly IAgentGateway gateway;
    private readonly PersonaHealth health;
    private readonly IPromptSource prompts;
    private readonly TeamOptions teamOptions;
    private readonly TimeProvider clock;
    private readonly ILogger<TaskTriggerService> logger;
    private readonly OwnPosts ownPosts;
    private readonly IHumanIdentity human;
    private readonly ITeamCatalog? teams;

    /// <summary>Guards <see cref="batches"/>, <see cref="inFlight"/>, <see cref="outsideWindow"/>, <see cref="subscribed"/> and <see cref="stopped"/>. Never held across an await.</summary>
    private readonly Lock gate = new();

    /// <summary>Serialises every fire (corrections-B3 D9 item 9).</summary>
    private readonly SemaphoreSlim fireGate = new(1, 1);

    /// <summary>
    /// Cancelled by <see cref="StopAsync"/>; every fire's awaited calls take its token. The host can stop this service on
    /// one thread while it disposes it on another (under <c>WebApplicationFactory</c> the factory's stop releases
    /// <c>Program</c>'s <c>RunAsync</c>, which stops and disposes the host as well), which <see cref="StopSignal"/> survives.
    /// </summary>
    private readonly StopSignal lifetime = new();

    private readonly Dictionary<BatchKey, Batch> batches = [];

    /// <summary>When a Request lifecycle wake last reached a recipient for a Task, keyed by Task and Name; a status-change wake for the same event is then skipped.</summary>
    private readonly Dictionary<string, DateTimeOffset> requestWakes = new(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<Task> inFlight = [];

    /// <summary>The hand-offs refused for a spent budget, delivered when the Human lifts the pause. Keyed by Task and Name, so a repeat merges. In memory, like the budgets that refuse them.</summary>
    private readonly Dictionary<(TaskId TaskId, string Name), HeldWake> heldWakes = [];

    /// <summary>The Tasks with an open <see cref="FeedSourceType.TaskWakesPaused"/> Notification, so a pause posts once.</summary>
    private readonly HashSet<TaskId> pausedOpen = [];
    private readonly RoomEvents? roomEvents;
    private readonly IFeedPublisher? feed;

    /// <summary>Says who on a Team may confirm its Requests, for the line that names them (#350); <see langword="null"/> names nobody.</summary>
    private readonly IRequestConfirmers? confirmers;

    /// <summary>Keys the pause Notification by the Task's Project or Team; <see langword="null"/> keys it <c>global</c>.</summary>
    private readonly FeedScopes? scopes;

    /// <summary>The wake rules, in <see cref="TaskWakeRules.ProductionOrder"/>.</summary>
    private readonly IReadOnlyList<ITaskWakeRule> wakeRules;

    /// <summary>Resolves the Agents a Task comment Mentions (smart wakes spec 3.3).</summary>
    private readonly MentionResolver mentions;
    private OutsideWindow? outsideWindow;
    private bool subscribed;
    private bool stopped;
    private bool disposed;

    /// <summary>Creates the service. Nothing is subscribed until <see cref="StartAsync"/>.</summary>
    /// <param name="events">Raises <see cref="TaskEvents.TaskChanged"/>, subscribed to in <see cref="StartAsync"/>.</param>
    /// <param name="store">Reads a Task's latest state when a coalesced batch fires.</param>
    /// <param name="activity">The per-Task wake budget (Spec §10.6): guard 6, and the count a fired Agent-made wake consumes.</param>
    /// <param name="turns">Reports whether the assignee has a Turn running, for <see cref="Preview(TaskItem?, TaskItem, TaskActor)"/>'s presence.</param>
    /// <param name="chat">Posts the wake-up Message.</param>
    /// <param name="directory">Resolves Users and Rooms: presence, the assignee's user, the sender and the Room.</param>
    /// <param name="personas">Resolves whether the assignee is still a known Persona (guard 5).</param>
    /// <param name="gateway">Reports whether the assignee's pipe connection is live, for <see cref="Preview(TaskItem?, TaskItem, TaskActor)"/>'s presence.</param>
    /// <param name="health">Reports the assignee's latest health, for <see cref="Preview(TaskItem?, TaskItem, TaskActor)"/>'s presence.</param>
    /// <param name="prompts">Renders the <c>task.wake.message</c> Prompt.</param>
    /// <param name="options">Supplies <see cref="TasksOptions"/> (guards 1 and 6, the coalesce window) and the first-run Human Name when <paramref name="human"/> is <see langword="null"/>.</param>
    /// <param name="clock">Creates the coalescing timers.</param>
    /// <param name="logger">Records skipped and failed wakes.</param>
    /// <param name="ownPosts">Records a wake posted as an Agent as that Agent's own post, so its session in the Room gets the catch-up line (corrections-B3 D9 item 17).</param>
    /// <param name="teams">Names a Team's manager, who is woken alongside the assignee (OR-2); <see langword="null"/> wakes the assignee only.</param>
    /// <param name="human">The Human's live identity, whose Name or Alias is never woken (guard 3); <see langword="null"/> fixes it at <see cref="TeamOptions.HumanName"/>.</param>
    /// <param name="roomEvents">Says when a paused Room can take Messages again, which delivers the hand-offs it refused; <see langword="null"/> leaves them waiting for the next change.</param>
    /// <param name="feed">Tells the Human a Task's wake-ups are paused; <see langword="null"/> shows that on the Task only.</param>
    /// <param name="confirmers">Names the Team members who may confirm a Request, for the line a Request's move to Done adds; <see langword="null"/> names nobody.</param>
    /// <param name="scopes">Keys the pause Notification by the Task's Project or Team; <see langword="null"/> keys it <c>global</c>.</param>
    public TaskTriggerService(
        TaskEvents events,
        TaskStore store,
        TaskActivity activity,
        TurnActivity turns,
        ChatService chat,
        ITeamDirectory directory,
        PersonaStore personas,
        IAgentGateway gateway,
        PersonaHealth health,
        IPromptSource prompts,
        IOptions<TeamOptions> options,
        TimeProvider clock,
        ILogger<TaskTriggerService> logger,
        OwnPosts ownPosts,
        ITeamCatalog? teams = null,
        IHumanIdentity? human = null,
        RoomEvents? roomEvents = null,
        IFeedPublisher? feed = null,
        IRequestConfirmers? confirmers = null,
        FeedScopes? scopes = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(turns);
        ArgumentNullException.ThrowIfNull(chat);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(personas);
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(health);
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(ownPosts);

        this.events = events;
        this.store = store;
        this.activity = activity;
        this.turns = turns;
        this.chat = chat;
        this.directory = directory;
        this.personas = personas;
        this.gateway = gateway;
        this.health = health;
        this.prompts = prompts;
        this.teamOptions = options.Value;
        this.clock = clock;
        this.logger = logger;
        this.ownPosts = ownPosts;
        this.teams = teams;
        this.human = human ?? new ConfiguredHumanIdentity(options.Value.HumanName);
        this.roomEvents = roomEvents;
        this.feed = feed;
        this.confirmers = confirmers;
        this.scopes = scopes;
        this.wakeRules =
        [
            new AssigneeWakeRule(),
            new ManagerWakeRule(teams, this.human, personas, this.teamOptions),
            new RequestingManagerWakeRule(teams, this.human, personas, this.teamOptions, logger),
            new MentionWakeRule(this.human, personas, this.teamOptions),
        ];
        this.mentions = new MentionResolver(directory, personas, this.human, this.teamOptions);
    }

    /// <summary>
    /// What saving <paramref name="after"/> would do to its assignee (Spec §10.1-§10.2), applying
    /// every guard without posting anything or touching the wake budget. Pure over its inputs and
    /// this service's injected collaborators.
    /// </summary>
    /// <param name="before">The Task before the change, or <see langword="null"/> for a change that wakes (a Create, the unblock path, the trigger round): then nothing is diffed. When given, a diff of it against <paramref name="after"/> that holds nothing the assignee acts on is <see cref="WakeBlock.NothingWakes"/> (smart wakes spec 5.4). The assignee guards themselves consider only <paramref name="after"/>'s assignee, so a reassignment never tells the previous assignee.</param>
    /// <param name="after">The Task as it would be saved.</param>
    /// <param name="actor">Who made the change.</param>
    /// <returns>The resolved <see cref="WakePreview"/>.</returns>
    public WakePreview Preview(TaskItem? before, TaskItem after, TaskActor actor)
    {
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(actor);

        bool wakes = before is null
            || WakeRelevance.Wakes(TaskDiff.Compare(before, after), actor.Kind, WakeRecipient.Assignee);
        return this.PreviewAssignee(after, actor, wakes);
    }

    /// <summary>
    /// What <paramref name="change"/> would do to its assignee, judged by the same rule the receipt uses (<see cref="WakeRelevance.Wakes(TaskChange, WakeRecipient)"/>),
    /// so a close of an In Progress Task, a Create and a Decision wake and a rank-only edit does not (smart wakes correction 5). The guards that follow are those of
    /// <see cref="Preview(TaskItem?, TaskItem, TaskActor)"/>.
    /// </summary>
    /// <param name="change">The change as saved.</param>
    /// <param name="actor">Who made the change.</param>
    /// <returns>The resolved <see cref="WakePreview"/>.</returns>
    public WakePreview Preview(TaskChange change, TaskActor actor)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(actor);

        return this.PreviewAssignee(change.After, actor, WakeRelevance.Wakes(change, WakeRecipient.Assignee));
    }

    /// <summary>The guards of Spec §10.2 in order: Disabled, then <see cref="WakeBlock.NothingWakes"/> when <paramref name="wakes"/> is <see langword="false"/>, then the assignee checks.</summary>
    /// <param name="after">The Task as saved.</param>
    /// <param name="actor">Who made the change.</param>
    /// <param name="wakes">Whether the change holds something the assignee acts on.</param>
    private WakePreview PreviewAssignee(TaskItem after, TaskActor actor, bool wakes)
    {
        string? assignee = after.Assignee;

        if (!this.teamOptions.Tasks.Enabled || !this.teamOptions.Tasks.WakeEnabled)
        {
            return new WakePreview(assignee, null, WakeBlock.Disabled);
        }

        if (!wakes)
        {
            return new WakePreview(assignee, null, WakeBlock.NothingWakes);
        }

        if (string.IsNullOrEmpty(assignee))
        {
            return new WakePreview(assignee, null, WakeBlock.NoAssignee);
        }

        if (this.human.Matches(assignee))
        {
            return new WakePreview(assignee, null, WakeBlock.AssigneeIsHuman);
        }

        if (string.Equals(assignee, GoldfishStamp.AgentName(actor.Name),StringComparison.OrdinalIgnoreCase))
        {
            return new WakePreview(assignee, null, WakeBlock.AssigneeIsActor);
        }

        if (this.personas.Get(assignee) is null)
        {
            return new WakePreview(assignee, null, WakeBlock.NoAssignee);
        }

        if (actor.Kind == TaskActorKind.Agent && this.activity.Budget(after.Id).Exhausted)
        {
            return new WakePreview(assignee, null, WakeBlock.BudgetPaused);
        }

        PresenceState? presence = TaskPresence.For(assignee, this.directory, this.gateway, this.health, this.turns);
        return new WakePreview(assignee, presence, WakeBlock.None);
    }

    /// <summary>Subscribes to <see cref="TaskEvents.TaskChanged"/> (Spec §10.1; corrections-B3 D9 item 7: here, never in the constructor).</summary>
    /// <param name="cancellationToken">Unused: subscribing does not wait.</param>
    /// <returns>A completed task.</returns>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        lock (this.gate)
        {
            ObjectDisposedException.ThrowIf(this.disposed, this);
            if (!this.subscribed)
            {
                this.events.TaskChanged += this.OnTaskChanged;
                this.activity.WakesGranted += this.OnWakesGranted;
                if (this.roomEvents is { } rooms)
                {
                    rooms.MessagePosted += this.OnRoomMessage;
                    rooms.MessageRedelivered += this.OnRoomMessage;
                }

                this.subscribed = true;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Unsubscribes, drops every pending batch and its timer (so nothing still inside its window is
    /// posted), cancels the service lifetime, and awaits every fire already in flight.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for in-flight fires when the host gives up.</param>
    /// <returns>A task that completes once no fire is in flight.</returns>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        this.Halt();
        await this.WhenIdleAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Unsubscribes, drops every pending batch and its timer, and releases the gate and lifetime. A fire still in flight ends on its cancelled token.</summary>
    public void Dispose()
    {
        lock (this.gate)
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
        }

        this.Halt();

        // Halt returns early when a concurrent StopAsync has already marked the service stopped but not yet cancelled;
        // Dispose cancels before it disposes, so the token is never left uncancelled.
        this.lifetime.Dispose();
        this.fireGate.Dispose();
    }

    /// <summary>Awaits every fire in flight, including any started while waiting (corrections-B3 D9 item 8). Fires never throw, so neither does this.</summary>
    /// <returns>A task that completes once no fire is in flight.</returns>
    internal async Task WhenIdleAsync()
    {
        while (true)
        {
            Task[] pending;
            lock (this.gate)
            {
                this.inFlight.RemoveWhere(static fire => fire.IsCompleted);
                pending = [.. this.inFlight];
            }

            if (pending.Length == 0)
            {
                return;
            }

            await Task.WhenAll(pending).ConfigureAwait(false);
        }
    }

    /// <summary>Replaces every <c>@</c> with <c>@</c> + U+2060 (word joiner), so Task text can't Mention an Agent (corrections-B3 D9 item 16).</summary>
    /// <param name="text">Task-authored text: a title or a Change log summary.</param>
    /// <returns>The text with every Mention neutralised.</returns>
    private static string NeutraliseMentions(string text) =>
        text.Replace("@", NeutralisedAt, StringComparison.Ordinal);

    /// <summary>Unsubscribes, marks the service stopped, disposes every pending timer and cancels the lifetime. Idempotent.</summary>
    private void Halt()
    {
        List<ITimer> timers = [];
        lock (this.gate)
        {
            if (this.subscribed)
            {
                this.events.TaskChanged -= this.OnTaskChanged;
                this.activity.WakesGranted -= this.OnWakesGranted;
                if (this.roomEvents is { } rooms)
                {
                    rooms.MessagePosted -= this.OnRoomMessage;
                    rooms.MessageRedelivered -= this.OnRoomMessage;
                }

                this.subscribed = false;
            }

            if (this.stopped)
            {
                return;
            }

            this.stopped = true;
            foreach (Batch batch in this.batches.Values)
            {
                if (batch.Timer is { } timer)
                {
                    timers.Add(timer);
                }
            }

            this.batches.Clear();
        }

        foreach (ITimer timer in timers)
        {
            timer.Dispose();
        }

        this.lifetime.Stop();
    }

    /// <summary>
    /// Adds <paramref name="change"/> to its <c>(TaskId, actor Name)</c> batch (Spec §10.3), starting
    /// the batch's timer on its first change only - later changes never restart it - or firing at once
    /// when <c>WakeCoalesceSeconds &lt;= 0</c>. Also counts outside-edit changes per window (item 18).
    /// </summary>
    /// <param name="change">The change <see cref="TaskEvents.TaskChanged"/> published.</param>
    private void OnTaskChanged(TaskChange change)
    {
        if (TaskActors.IsReadyMove(change))
        {
            // #349: Huddle's own move to Needs You hands the Task to the Human. Agents have nothing to do until the Human decides,
            // so it joins no batch: no assignee, manager or requesting manager wake, and no wake budget spent.
            return;
        }

        if (change.After.Status.IsTerminal() && !FinishedBefore(change))
        {
            // Before the silent drop: a blocker reaching a finished status wakes the Tasks it blocked, even when the move
            // itself wakes no one (Backlog to Cancelled; smart wakes correction 1).
            this.StartUnblock(change);
        }

        if (IsSilent(change))
        {
            // Smart wakes spec 5.3: a change that wakes neither recipient (and is not a comment or a Request's C-5 move) is saved and
            // logged, then dropped here. It joins no batch, resets no wake budget, forgets no held wake, holds nothing and counts
            // toward no outside-edit flood window (corrections 1 and 2).
            return;
        }

        if (change.Actor.Kind == TaskActorKind.Human)
        {
            // Corrections-B3 D9 item 15: on receipt, before any guard - a kept Human change resets the Task's
            // wake budget even when it wakes nobody. An OutsideHuddle actor never resets it (item 18).
            this.activity.ResetForHuman(change.After.Id);

            // The Human's own change wakes whoever it concerns, so what was waiting is covered, and a pause it ended is over.
            this.ForgetHeld(change.After.Id);
        }

        BatchKey key = new(change.After.Id, change.Actor.Name);
        int seconds = this.teamOptions.Tasks.WakeCoalesceSeconds;
        bool fireNow = seconds <= 0;

        if (!this.TryAddToBatch(change, key, seconds, fireNow, out bool flooded))
        {
            return;
        }

        if (flooded)
        {
            LogOutsideEditFlood(this.logger, MaxOutsideEditsPerWindow);
        }

        if (fireNow)
        {
            this.StartFire(key);
        }
    }

    /// <summary>
    /// Whether <paramref name="change"/> is dropped on receipt (smart wakes spec 5.3): a comment is kept only when its text holds an <c>@</c> (the
    /// Mention rule decides later whom it wakes); any other change is kept when it wakes the assignee or the manager or is a Request's C-5 status move.
    /// </summary>
    /// <param name="change">The change.</param>
    private static bool IsSilent(TaskChange change) =>
        change.Kind == TaskChangeKind.Comment
            ? change.Comment?.Contains('@', StringComparison.Ordinal) != true
            : !WakeRelevance.Wakes(change, WakeRecipient.Assignee)
                && !WakeRelevance.Wakes(change, WakeRecipient.Manager)
                && !WakeRelevance.RequestStatusWakes(change);

    /// <summary>
    /// Whether the Task was already finished (Done, Cancelled, Duplicate or Rejected) before <paramref name="change"/>. A status field decides from its
    /// old value (correction 4), since a change may carry the same Task as <c>Before</c> and <c>After</c>; with no status field it is <c>Before</c>'s status.
    /// </summary>
    /// <param name="change">The change.</param>
    private static bool FinishedBefore(TaskChange change)
    {
        foreach (FieldChange field in change.Changes)
        {
            if (field.Field == TaskField.Status && TaskStates.TryParse(field.Old, out TaskState old))
            {
                return old.IsTerminal();
            }
        }

        return change.Before?.Status.IsTerminal() ?? false;
    }

    /// <summary>
    /// Under the gate, adds <paramref name="change"/> to its batch, creating the batch and its timer on the first change,
    /// and counts an outside edit against the current window.
    /// </summary>
    /// <param name="change">The change to add.</param>
    /// <param name="key">The batch's key.</param>
    /// <param name="seconds">The coalescing window in seconds.</param>
    /// <param name="fireNow">Whether the batch fires at once, so needs no timer.</param>
    /// <param name="flooded">Whether this change is the one that tipped the outside-edit window over its limit.</param>
    /// <returns><see langword="false"/> when the service has stopped and the change was dropped.</returns>
    private bool TryAddToBatch(TaskChange change, BatchKey key, int seconds, bool fireNow, out bool flooded)
    {
        flooded = false;
        lock (this.gate)
        {
            if (this.stopped)
            {
                return false;
            }

            if (!this.batches.TryGetValue(key, out Batch? batch))
            {
                batch = new Batch(key) { FirstChangeAt = this.clock.GetUtcNow() };
                if (!fireNow)
                {
#pragma warning disable HAA0601 // The framework API takes the state as object, so the box cannot be avoided.
                    batch.Timer = this.clock.CreateTimer(this.OnTimerFired, key, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
#pragma warning restore HAA0601
                }

                this.batches[key] = batch;
            }

            batch.Actor = change.Actor;
            batch.Add(change.Entry, change.Comment);
            if (change.Decision is { } decision)
            {
                batch.Decision = decision;
                batch.Note = change.Note;
            }

            batch.WakesAssignee |= WakeRelevance.Wakes(change, WakeRecipient.Assignee);
            batch.WakesManager |= WakeRelevance.Wakes(change, WakeRecipient.Manager);
            batch.RequestStatusWakes |= WakeRelevance.RequestStatusWakes(change);
            if (change.Changes.Any(static field => field.Field == TaskField.Status))
            {
                // The last status change decides: a Request moved into Done and straight out again is not waiting to be confirmed.
                batch.MovedToDone = change.After.Status == TaskState.Done && change.Before?.Status != TaskState.Done;
            }

            if (change.Actor.Kind == TaskActorKind.OutsideHuddle)
            {
                DateTimeOffset now = this.clock.GetUtcNow();
                if (this.outsideWindow is null || now - this.outsideWindow.Start >= TimeSpan.FromSeconds(Math.Max(seconds, 0)))
                {
                    this.outsideWindow = new OutsideWindow(now);
                }

                this.outsideWindow.Count++;
                flooded = this.outsideWindow.Count == MaxOutsideEditsPerWindow + 1;
                batch.OutsideWindow = this.outsideWindow;
            }
        }

        return true;
    }

    /// <summary>A batch's coalescing timer elapsed.</summary>
    /// <param name="state">The batch's <see cref="BatchKey"/>.</param>
    private void OnTimerFired(object? state)
    {
        if (state is BatchKey key)
        {
            this.StartFire(key);
        }
    }

    /// <summary>Starts a fire for <paramref name="key"/> and tracks it for <see cref="WhenIdleAsync"/>.</summary>
    /// <param name="key">The batch to fire.</param>
    private void StartFire(BatchKey key)
    {
        Task fire = this.FireAsync(key);
        lock (this.gate)
        {
            this.inFlight.RemoveWhere(static done => done.IsCompleted);
            this.inFlight.Add(fire);
        }
    }

    /// <summary>Starts the unblock pass for a Task that finished (Done, Cancelled, Duplicate or Rejected) and tracks it for <see cref="WhenIdleAsync"/>.</summary>
    /// <param name="change">The change that finished the Task.</param>
    private void StartUnblock(TaskChange change)
    {
        lock (this.gate)
        {
            if (this.stopped)
            {
                return;
            }
        }

        Task pass = this.UnblockAsync(change);
        lock (this.gate)
        {
            this.inFlight.RemoveWhere(static done => done.IsCompleted);
            this.inFlight.Add(pass);
        }
    }

    /// <summary>Runs one unblock pass behind the fire gate. Catches and logs everything, like <see cref="FireAsync"/>.</summary>
    /// <param name="change">The change that finished the Task.</param>
    /// <returns>A task that completes when the pass is done; it never faults.</returns>
    private async Task UnblockAsync(TaskChange change)
    {
        TaskId id = change.After.Id;
        try
        {
            CancellationToken ct;
            lock (this.gate)
            {
                if (this.stopped)
                {
                    return;
                }

                ct = this.lifetime.Token;
            }

            await this.fireGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await this.WakeUnblockedAsync(change, ct).ConfigureAwait(false);
            }
            finally
            {
                this.fireGate.Release();
            }
        }
        catch (OperationCanceledException ex) when (this.stopped)
        {
            LogFireCancelled(this.logger, id, ex);
        }
        catch (Exception ex)
        {
            // Detached like a fire: log, so the next Done event still gets its pass (corrections-B3 D9 item 7).
            LogFireFailed(this.logger, id, ex);
        }
    }

    /// <summary>
    /// RQ-6: for every Task (in any Team) whose <c>blocked_by</c> lists the Task that just finished
    /// (Done, Cancelled, Duplicate or Rejected), that is not finished itself, and whose blockers are now all
    /// finished (or gone), wakes its assignee - or the Team's manager when it has none. Each unblocking is
    /// recorded as an entry in the blocked Task's own change log, keyed by when the blocker last finished, so a
    /// duplicate event wakes nobody again while a reopen followed by a new finish does.
    /// </summary>
    /// <param name="change">The change that finished the Task.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>A task that completes when every unblocked Task was handled.</returns>
    private async Task WakeUnblockedAsync(TaskChange change, CancellationToken ct)
    {
        if (!this.teamOptions.Tasks.Enabled || !this.teamOptions.Tasks.WakeEnabled)
        {
            return;
        }

        TaskItem finished = change.After;
        IReadOnlyList<TaskItem> candidates = this.store.BlockedOn(finished.Id);
        foreach (TaskItem blocked in candidates)
        {
            bool open = !blocked.Status.IsTerminal();
            bool allFinished = blocked.BlockedBy.All(blocker => blocker == finished.Id || this.store.Get(blocker) is not { } other || other.Status.IsTerminal());
            if (!open || !allFinished)
            {
                continue;
            }

            // One marker per blocked Task and blocker set, stamped with the latest finish among the blockers: two
            // blockers finishing together produce the same marker, a reopen followed by a new finish a new one.
            DateTimeOffset latestFinish = blocked.BlockedBy
                .Select(blocker => FinishedAt(blocker == finished.Id ? finished : this.store.Get(blocker), change.Entry.At))
                .Max();
            string blockers = string.Join(',', blocked.BlockedBy.Select(static blocker => blocker.ToString()).Order(StringComparer.Ordinal));
            string marker = string.Create(CultureInfo.InvariantCulture, $"Unblocked: {blocked.Id} by {blockers} at {latestFinish:O}");
            if (!blocked.ChangeLog.Any(entry => string.Equals(entry.Summary, marker, StringComparison.Ordinal)))
            {
                await this.WakeUnblockedTaskAsync(blocked, change.Actor, marker, ct).ConfigureAwait(false);
            }
        }
    }

    /// <summary>When the Task last finished (reached Done, Cancelled, Duplicate or Rejected), read from the <c>status: … → Done</c> style summaries <see cref="TaskDiff"/> writes.</summary>
    /// <param name="task">The blocker, or <see langword="null"/> when it no longer exists.</param>
    /// <param name="fallback">Used when the change log holds no such entry.</param>
    /// <returns>The time of the last such entry, or <paramref name="fallback"/>.</returns>
    private static DateTimeOffset FinishedAt(TaskItem? task, DateTimeOffset fallback)
    {
        DateTimeOffset finishedAt = fallback;
        foreach (ChangeLogEntry entry in task?.ChangeLog ?? [])
        {
            if (entry.Summary.StartsWith("status:", StringComparison.Ordinal) && MovesIntoTerminal(entry.Summary))
            {
                finishedAt = entry.At;
            }
        }

        return finishedAt;
    }

    /// <summary>Whether a <c>status:</c> summary moves the Task into Done, Cancelled, Duplicate or Rejected.</summary>
    /// <param name="summary">The Change log summary.</param>
    private static bool MovesIntoTerminal(string summary) =>
        summary.Contains(string.Concat("→ ", TaskState.Done.ToWire()), StringComparison.Ordinal)
        || summary.Contains(string.Concat("→ ", TaskState.Cancelled.ToWire()), StringComparison.Ordinal)
        || summary.Contains(string.Concat("→ ", TaskState.Duplicate.ToWire()), StringComparison.Ordinal)
        || summary.Contains(string.Concat("→ ", TaskState.Rejected.ToWire()), StringComparison.Ordinal);

    /// <summary>Picks the recipient for one unblocked Task, records the unblocking in its change log and delivers the wake.</summary>
    /// <param name="blocked">The Task that is no longer blocked.</param>
    /// <param name="actor">Who finished the last blocker.</param>
    /// <param name="marker">The change-log summary that records this unblocking.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>A task that completes when the wake was posted or skipped.</returns>
    private async Task WakeUnblockedTaskAsync(TaskItem blocked, TaskActor actor, string marker, CancellationToken ct)
    {
        string? recipient;
        if (string.IsNullOrEmpty(blocked.Assignee))
        {
            string? manager = this.teams?.Find(blocked.Location.Team)?.Manager;
            bool usable = !string.IsNullOrEmpty(manager)
                && !string.Equals(manager, GoldfishStamp.AgentName(actor.Name),StringComparison.OrdinalIgnoreCase)
                && !this.human.Matches(manager)
                && this.personas.Get(manager) is not null;
            recipient = usable ? manager : null;
        }
        else
        {
            WakePreview preview = this.Preview(null, blocked, actor);
            recipient = preview.Block == WakeBlock.None ? preview.AssigneeName : null;
        }

        if (recipient is null)
        {
            LogBlocked(this.logger, blocked.Id, WakeBlock.NoAssignee);
            return;
        }

        ChangeLogEntry unblocked = new(this.clock.GetUtcNow(), actor.Name, marker);
        Batch batch = new(new BatchKey(blocked.Id, actor.Name)) { Actor = actor };
        batch.Add(unblocked, null);
        if (!await this.DeliverAsync(batch, blocked, recipient, ct).ConfigureAwait(false))
        {
            return;
        }

        // The marker is written only after a delivered wake, so a failed delivery can be retried by the next Done event.
        if (this.store.Get(blocked.Id) is not { } current || this.store.AppendEntry(blocked.Id, current.Version, unblocked) is null)
        {
            LogTaskGone(this.logger, blocked.Id);
        }
    }

    /// <summary>
    /// Fires one batch: removes it at once (a change arriving from here on opens a new batch), then,
    /// behind the fire gate, sends its wake. Catches and logs everything - a fire runs detached from
    /// any caller, so an escaping exception would go unobserved.
    /// </summary>
    /// <param name="key">The batch to fire.</param>
    /// <returns>A task that completes when the fire is done; it never faults.</returns>
    private async Task FireAsync(BatchKey key)
    {
        try
        {
            Batch? batch;
            bool flooded;
            CancellationToken ct;
            lock (this.gate)
            {
                if (this.stopped || !this.batches.Remove(key, out batch))
                {
                    return;
                }

                flooded = batch.OutsideWindow is { Count: > MaxOutsideEditsPerWindow };
                ct = this.lifetime.Token;
            }

            batch.Timer?.Dispose();
            if (flooded)
            {
                LogOutsideEditSkipped(this.logger, key.TaskId);
                return;
            }

            await this.fireGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await this.WakeAsync(batch, ct).ConfigureAwait(false);
            }
            finally
            {
                this.fireGate.Release();
            }
        }
        catch (OperationCanceledException ex) when (this.stopped)
        {
            LogFireCancelled(this.logger, key.TaskId, ex);
        }
        catch (Exception ex)
        {
            // Nothing awaits a fire but WhenIdleAsync, so an exception here would go unobserved: log it
            // and let the next change wake the assignee as usual (corrections-B3 D9 item 7).
            LogFireFailed(this.logger, key.TaskId, ex);
        }
    }

    /// <summary>
    /// Sends one batch's wake: reads the latest Task, applies the guards, resolves the assignee, the
    /// sender and the Room, consumes the Agent wake budget, posts, and refunds the budget unless the
    /// Message was posted (the outcome is Woken or Offline, the only two that count - item 9). Every
    /// outcome of Spec §10.5 is recorded in <see cref="TaskActivity"/>: Woken or Offline by the
    /// assignee's presence after posting, BudgetSpent for a Room Budget refusal, WakePaused for a spent
    /// Task wake budget, and Failed for any other <see cref="ChatException"/> or an Agent actor with no
    /// user - the last two with no Room.
    /// </summary>
    /// <param name="batch">The batch, already removed from <see cref="batches"/>.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>A task that completes when the wake was posted or skipped.</returns>
    private async Task WakeAsync(Batch batch, CancellationToken ct)
    {
        TaskId id = batch.Key.TaskId;
        TaskItem? latest = this.store.Get(id);
        if (latest is null)
        {
            LogTaskGone(this.logger, id);
            return;
        }

        IReadOnlyList<string> mentioned = await this.ResolveMentionedAsync(batch, latest, ct).ConfigureAwait(false);
        TaskWakeRound round = new(latest, batch.Actor, batch.RequestStatusWakes, this.Preview(null, latest, batch.Actor), batch.WakesAssignee, batch.WakesManager, mentioned);

        // Every name a rule chose this round (woken, held, or its delivery did not post), so an Agent gets one Message per batch.
        HashSet<string> chosen = new(StringComparer.OrdinalIgnoreCase);
        foreach (ITaskWakeRule rule in this.wakeRules)
        {
            try
            {
                TaskWakeChoice choice = rule.Choose(round);
                await this.ActOnAsync(choice, batch, latest, chosen, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // One failing rule (or its delivery) must not stop the rules after it (S-B2).
                LogWakeRuleFailed(this.logger, rule.Name, id, ex);
            }
        }
    }

    /// <summary>The Agents the batch's comments Mention: the union over its comment texts, in first-mention order, each once (ignoring case).</summary>
    /// <param name="batch">The batch about to be woken for.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>The canonical Persona names; empty when the batch holds no comment.</returns>
    private async Task<IReadOnlyList<string>> ResolveMentionedAsync(Batch batch, TaskItem latest, CancellationToken ct)
    {
        List<string> names = [];
        foreach (string? text in batch.CommentTexts)
        {
            if (text is null)
            {
                continue;
            }

            foreach (string name in await this.ResolveCommentMentionsAsync(latest, text, batch.Actor, ct).ConfigureAwait(false))
            {
                if (!names.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    /// <summary>Whether Tasks and wake-ups are both on right now, read live from the same options <see cref="ResolveCommentMentionsAsync"/> reads.</summary>
    internal bool WakesEnabled => this.teamOptions.Tasks.Enabled && this.teamOptions.Tasks.WakeEnabled;

    /// <summary>
    /// The Agents a comment on <paramref name="task"/> would wake after the guards (smart wakes spec 3.3): the registered Personas it Mentions by Name or Alias,
    /// without the author or the Human, and without the <c>@all</c> expansion. Empty while Tasks or wake-ups are off. The Task's wake budget is a delivery
    /// matter and is not applied. The batch fire and <c>add_comment</c>'s reply both ask this.
    /// </summary>
    /// <param name="task">The Task commented on.</param>
    /// <param name="comment">The whole comment text.</param>
    /// <param name="author">Who wrote the comment.</param>
    /// <param name="ct">Cancels the directory read.</param>
    /// <returns>The canonical Persona names in first-mention order.</returns>
    internal async Task<IReadOnlyList<string>> ResolveCommentMentionsAsync(TaskItem task, string comment, TaskActor author, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(comment);
        ArgumentNullException.ThrowIfNull(author);

        IReadOnlyList<string> names = await this.mentions.ResolveAsync(comment, author, ct).ConfigureAwait(false);
        LogMentionsResolved(this.logger, task.Id, names.Count);
        return names;
    }

    /// <summary>Carries out one rule's choice: delivers a wake, holds one for the Task's wake budget, or logs the guard that stopped it.</summary>
    /// <param name="choice">What the rule chose.</param>
    /// <param name="batch">The batch, already removed from <see cref="batches"/>.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="chosen">The names already chosen this round, which this adds to.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>A task that completes when the choice was carried out.</returns>
    private async Task ActOnAsync(TaskWakeChoice choice, Batch batch, TaskItem latest, HashSet<string> chosen, CancellationToken ct)
    {
        switch (choice)
        {
            case TaskWakeChoice.Wake wake:
                _ = chosen.Add(wake.Name);
                _ = await this.DeliverAsync(batch, latest, wake.Name, ct).ConfigureAwait(false);
                break;
            case TaskWakeChoice.WakeEach each:
                await this.WakeEachAsync(each, batch, latest, chosen, ct).ConfigureAwait(false);
                break;
            case TaskWakeChoice.HoldForBudget hold:
                _ = chosen.Add(hold.Name);
                LogBlocked(this.logger, latest.Id, WakeBlock.BudgetPaused);
                this.RecordOutcome(latest.Id, hold.Name, null, WakeOutcome.WakePaused);
                this.HoldForWakeBudget(batch, latest, hold.Name);
                break;
            case TaskWakeChoice.Skip { Block: { } block }:
                LogBlocked(this.logger, latest.Id, block);
                break;
            case TaskWakeChoice.Skip:
                break;
            default:
                throw new InvalidOperationException($"Unhandled wake choice {choice.GetType().Name}.");
        }
    }

    /// <summary>Wakes each Mentioned Agent through <see cref="DeliverAsync"/>, skipping a name already chosen this round; one failing delivery does not stop the rest.</summary>
    /// <param name="each">The names the Mention rule chose.</param>
    /// <param name="batch">The batch, already removed from <see cref="batches"/>.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="chosen">The names already chosen this round, which this adds to.</param>
    /// <param name="ct">The service lifetime.</param>
    private async Task WakeEachAsync(TaskWakeChoice.WakeEach each, Batch batch, TaskItem latest, HashSet<string> chosen, CancellationToken ct)
    {
        foreach (string name in each.Names)
        {
            if (!chosen.Add(name))
            {
                continue;
            }

            try
            {
                _ = await this.DeliverAsync(batch, latest, name, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // One Mentioned Agent's failed delivery must not keep the others from being woken (S-B2).
                LogWakeRuleFailed(this.logger, "Mention", latest.Id, ex);
            }
        }
    }

    /// <summary>
    /// Wakes <paramref name="recipient"/> about a Request lifecycle event (RQ-7), through the same delivery
    /// and per-Task wake budget as a Task change. Nobody is woken when wake-ups are off, the recipient made
    /// the change, is the Human, or is no known Persona.
    /// </summary>
    /// <param name="request">The Request Task the event happened to.</param>
    /// <param name="recipient">The Persona to wake.</param>
    /// <param name="actor">Who caused the event.</param>
    /// <param name="summary">The line the wake message lists as the change.</param>
    /// <param name="ct">Cancels the wake.</param>
    /// <returns><see langword="true"/> when the wake was posted; <see langword="false"/> when it was skipped or failed.</returns>
    internal async Task<bool> WakeForRequestAsync(TaskItem request, string recipient, TaskActor actor, string summary, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(recipient);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(summary);

        if (!this.teamOptions.Tasks.Enabled
            || !this.teamOptions.Tasks.WakeEnabled
            || string.Equals(recipient, GoldfishStamp.AgentName(actor.Name),StringComparison.OrdinalIgnoreCase)
            || this.human.Matches(recipient)
            || this.personas.Get(recipient) is null)
        {
            return false;
        }

        Batch batch = new(new BatchKey(request.Id, actor.Name)) { Actor = actor };
        batch.Add(new ChangeLogEntry(this.clock.GetUtcNow(), actor.Name, summary), null);
        await this.fireGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            bool posted = await this.DeliverAsync(batch, request, recipient, ct, viaRequest: true).ConfigureAwait(false);
            if (posted)
            {
                lock (this.gate)
                {
                    this.requestWakes[RequestWakeKey(request.Id, recipient)] = this.clock.GetUtcNow();
                }
            }

            return posted;
        }
        finally
        {
            this.fireGate.Release();
        }
    }

    /// <summary>The key of <see cref="requestWakes"/>.</summary>
    /// <param name="id">The Task.</param>
    /// <param name="name">The recipient's Name.</param>
    private static string RequestWakeKey(TaskId id, string name) => string.Concat(id.ToString(), "|", name);

    /// <summary>
    /// Whether a Request lifecycle wake already reached <paramref name="name"/> for this Task since the batch's first change, so the
    /// status-change wake for the same event is not a second one.
    /// </summary>
    /// <param name="id">The Task.</param>
    /// <param name="name">The recipient's Name.</param>
    /// <param name="batch">The batch about to wake the recipient.</param>
    private bool WokenForRequest(TaskId id, string name, Batch batch)
    {
        if (batch.Entries.Count == 0)
        {
            return false;
        }

        DateTimeOffset batchStart = batch.FirstChangeAt;
        lock (this.gate)
        {
            return this.requestWakes.TryGetValue(RequestWakeKey(id, name), out DateTimeOffset woken) && woken >= batchStart;
        }
    }

    /// <summary>Resolves the recipient, the sender and the Room, consumes the Agent wake budget, posts the wake and records its outcome.</summary>
    /// <param name="batch">The batch, already removed from <see cref="batches"/>.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="assigneeName">The Name to wake: the assignee, or the Team's manager.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <param name="viaRequest">Whether this is a Request lifecycle wake, which is never skipped for an earlier one.</param>
    /// <returns><see langword="true"/> when the wake was posted; <see langword="false"/> when it was skipped or failed.</returns>
    private async Task<bool> DeliverAsync(Batch batch, TaskItem latest, string assigneeName, CancellationToken ct, bool viaRequest = false)
    {
        TaskId id = latest.Id;
        if (!viaRequest && this.WokenForRequest(id, assigneeName, batch))
        {
            return false;
        }

        TaskActor actor = batch.Actor;
        User? assignee = await this.directory.FindUserByNameAsync(assigneeName, ct).ConfigureAwait(false);
        if (assignee is null)
        {
            LogAssigneeNeverRegistered(this.logger, id, assigneeName);
            return false;
        }

        string? senderId = await this.ResolveSenderIdAsync(actor, ct).ConfigureAwait(false);
        if (senderId is null)
        {
            LogNoSender(this.logger, id, actor.Name);
            this.RecordOutcome(id, assigneeName, null, WakeOutcome.Failed);
            return false;
        }

        Room room;
        try
        {
            room = await this.ChooseRoomAsync(latest, senderId, assignee, ct).ConfigureAwait(false);
        }
        catch (ChatException ex)
        {
            LogRoomRefused(this.logger, id, ex.Code, ex);
            this.RecordOutcome(id, assigneeName, null, WakeOutcome.Failed);
            return false;
        }

        bool isAgent = actor.Kind == TaskActorKind.Agent;
        if (isAgent && !this.activity.TryConsumeAgentWake(id))
        {
            LogBlocked(this.logger, id, WakeBlock.BudgetPaused);
            this.RecordOutcome(id, assigneeName, null, WakeOutcome.WakePaused);
            this.HoldForWakeBudget(batch, latest, assigneeName);
            return false;
        }

        WakeOutcome outcome = await this.PostWakeNotingTaskAsync(batch, latest, assignee, assigneeName, senderId, room, ct).ConfigureAwait(false);
        this.RecordOutcome(id, assigneeName, room, outcome);
        if (outcome == WakeOutcome.BudgetSpent)
        {
            // The Room's Budget card asks the Human to Continue, but only for the Room's last Message; this Notification says a hand-off waits too.
            this.Hold(batch, latest, assigneeName, room.Id);
            this.NotifyPaused(latest, assigneeName, room.Id);
        }

        return outcome is WakeOutcome.Woken or WakeOutcome.Offline;
    }

    /// <summary>Keeps a hand-off refused by the Task's spent wake budget and tells the Human, once per pause.</summary>
    /// <param name="batch">The batch that was refused.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="name">The Agent the hand-off is for.</param>
    private void HoldForWakeBudget(Batch batch, TaskItem latest, string name)
    {
        this.Hold(batch, latest, name, null);
        this.NotifyPaused(latest, name, null);
    }

    /// <summary>Tells the Human a hand-off waits, once per Task while a pause Notification is open.</summary>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="name">The Agent the hand-off is for.</param>
    /// <param name="roomId">The paused Room that refused it, or <see langword="null"/> when the Task's wake budget did.</param>
    private void NotifyPaused(TaskItem latest, string name, string? roomId)
    {
        // The key is computed before any state changes, so a throw leaves nothing half done.
        string scope = this.scopes?.KeyOf(latest.Location.Team, latest.Location.Project) ?? NeedsYouCaps.GlobalKey;
        bool first;
        lock (this.gate)
        {
            first = this.pausedOpen.Add(latest.Id);
        }

        if (first)
        {
            string id = latest.Id.ToString();
            this.feed?.Post(new FeedMessage(FeedSourceType.TaskWakesPaused, id, FeedActor.Huddle, true, new TaskWakesPausedPayload(id, latest.Title, latest.Location.Team, name, roomId), scope));
        }
    }

    /// <summary>Keeps a refused hand-off until the pause is lifted, merged with any earlier one for the same Task and Name so nothing it reports is lost.</summary>
    /// <param name="batch">The batch that was refused.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="name">The Agent the hand-off is for.</param>
    /// <param name="roomId">The paused Room that refused it, or <see langword="null"/> when the Task's wake budget did.</param>
    private void Hold(Batch batch, TaskItem latest, string name, string? roomId)
    {
        (TaskId, string) key = (latest.Id, name);
        Batch held = new(batch.Key)
        {
            Actor = batch.Actor,
            FirstChangeAt = batch.FirstChangeAt,
            Decision = batch.Decision,
            Note = batch.Note,
            WakesAssignee = batch.WakesAssignee,
            WakesManager = batch.WakesManager,
            RequestStatusWakes = batch.RequestStatusWakes,
            MovedToDone = batch.MovedToDone,
        };
        held.AddRange(batch);
        bool forAssignee = string.Equals(name, latest.Assignee, StringComparison.OrdinalIgnoreCase);
        lock (this.gate)
        {
            if (this.stopped)
            {
                return;
            }

            if (this.heldWakes.Remove(key, out HeldWake? earlier))
            {
                held.InsertBefore(earlier.Batch);
                held.Decision ??= earlier.Batch.Decision;
                held.Note ??= earlier.Batch.Note;
                held.WakesAssignee |= earlier.Batch.WakesAssignee;
                held.WakesManager |= earlier.Batch.WakesManager;
                held.RequestStatusWakes |= earlier.Batch.RequestStatusWakes;
            }

            this.heldWakes[key] = new HeldWake(latest.Id, name, roomId, forAssignee, held);
        }
    }

    /// <summary>A Human changed the Task: drops what was waiting on it and closes its pause Notification.</summary>
    /// <param name="id">The Task.</param>
    private void ForgetHeld(TaskId id)
    {
        bool wasPaused;
        lock (this.gate)
        {
            foreach ((TaskId TaskId, string Name) key in this.heldWakes.Keys.Where(key => key.TaskId == id).ToList())
            {
                _ = this.heldWakes.Remove(key);
            }

            wasPaused = this.pausedOpen.Remove(id);
        }

        if (wasPaused)
        {
            this.feed?.Resolve(id.ToString(), FeedSourceType.TaskWakesPaused);
        }
    }

    /// <summary>The Human allowed more wakes on a Task: closes its Notification and delivers what its budget refused.</summary>
    /// <param name="id">The Task.</param>
    private void OnWakesGranted(TaskId id)
    {
        bool wasPaused;
        lock (this.gate)
        {
            wasPaused = this.pausedOpen.Remove(id);
        }

        if (wasPaused)
        {
            this.feed?.Resolve(id.ToString(), FeedSourceType.TaskWakesPaused);
        }

        this.ReleaseHeld(held => held.RoomId is null && held.TaskId == id);
    }

    /// <summary>A Message reached a Room or was re-delivered by Continue: a Room with Budget again takes what it refused.</summary>
    /// <param name="posted">The Message and the Room's Budget after it.</param>
    private void OnRoomMessage(MessagePostedEvent posted)
    {
        if (!posted.Budget.Exhausted)
        {
            this.ReleaseHeld(held => string.Equals(held.RoomId, posted.Room.Id, StringComparison.Ordinal));
        }
    }

    /// <summary>Takes the hand-offs <paramref name="due"/> selects and delivers them behind the fire gate, tracked for <see cref="WhenIdleAsync"/>.</summary>
    /// <param name="due">Selects the hand-offs whose pause was lifted.</param>
    private void ReleaseHeld(Func<HeldWake, bool> due)
    {
        List<HeldWake> released;
        List<TaskId> closed = [];
        lock (this.gate)
        {
            if (this.stopped || this.heldWakes.Count == 0)
            {
                return;
            }

            released = [.. this.heldWakes.Values.Where(due)];
            foreach (HeldWake held in released)
            {
                _ = this.heldWakes.Remove((held.TaskId, held.Name));
            }

            // A pause Notification closes once nothing for its Task is still held, so Continue closes the one a paused Room posted.
            foreach (HeldWake held in released)
            {
                if (!this.heldWakes.Keys.Any(key => key.TaskId == held.TaskId) && this.pausedOpen.Remove(held.TaskId))
                {
                    closed.Add(held.TaskId);
                }
            }
        }

        foreach (TaskId id in closed)
        {
            this.feed?.Resolve(id.ToString(), FeedSourceType.TaskWakesPaused);
        }

        if (released.Count == 0)
        {
            return;
        }

        Task delivery = this.DeliverHeldAsync(released);
        lock (this.gate)
        {
            this.inFlight.RemoveWhere(static done => done.IsCompleted);
            this.inFlight.Add(delivery);
        }
    }

    /// <summary>Delivers released hand-offs, skipping one whose Task is gone or was reassigned since. Catches and logs everything, like <see cref="FireAsync"/>.</summary>
    /// <param name="released">The hand-offs.</param>
    /// <returns>A task that completes when they are delivered; it never faults.</returns>
    private async Task DeliverHeldAsync(List<HeldWake> released)
    {
        TaskId first = released[0].TaskId;
        try
        {
            // The events that release these are raised by the post and Grant paths, which must not wait for this delivery.
            await Task.Yield();
            CancellationToken ct;
            lock (this.gate)
            {
                if (this.stopped)
                {
                    return;
                }

                ct = this.lifetime.Token;
            }

            await this.fireGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                foreach (HeldWake held in released)
                {
                    TaskItem? latest = this.store.Get(held.TaskId);
                    if (latest is null)
                    {
                        LogTaskGone(this.logger, held.TaskId);
                    }
                    else if (!held.ForAssignee || string.Equals(held.Name, latest.Assignee, StringComparison.OrdinalIgnoreCase))
                    {
                        _ = await this.DeliverAsync(held.Batch, latest, held.Name, ct).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                this.fireGate.Release();
            }
        }
        catch (OperationCanceledException ex) when (this.stopped)
        {
            LogFireCancelled(this.logger, first, ex);
        }
        catch (Exception ex)
        {
            // Nothing awaits this but WhenIdleAsync, so an exception here would go unobserved: log it, as a fire does.
            LogFireFailed(this.logger, first, ex);
        }
    }

    /// <summary>
    /// <see cref="PostWakeAsync"/>, noting in <see cref="TurnActivity"/> which Task the woken Agent's Turn is for. The note is made before
    /// the post, because the post can start the Turn before it returns, and withdrawn when the wake was not posted.
    /// </summary>
    /// <param name="batch">The batch being delivered.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="assignee">The user being woken.</param>
    /// <param name="assigneeName">The Name being woken.</param>
    /// <param name="senderId">The sender's user id.</param>
    /// <param name="room">The Room to post in.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>What the wake did.</returns>
    private async Task<WakeOutcome> PostWakeNotingTaskAsync(Batch batch, TaskItem latest, User assignee, string assigneeName, string senderId, Room room, CancellationToken ct)
    {
        bool noted = assignee.Kind == UserKind.Agent;
        if (noted)
        {
            this.turns.RecordWake(assignee.Id, room.Id, latest.Id);
        }

        WakeOutcome outcome = WakeOutcome.Failed;
        try
        {
            outcome = await this.PostWakeAsync(batch, latest, assigneeName, senderId, room, ct).ConfigureAwait(false);
            return outcome;
        }
        finally
        {
            if (noted && outcome is not (WakeOutcome.Woken or WakeOutcome.Offline))
            {
                this.turns.ForgetWake(assignee.Id, room.Id, latest.Id);
            }
        }
    }

    /// <summary>Posts the wake text in <paramref name="room"/>; an Agent's wake budget is refunded unless the post went through.</summary>
    /// <param name="batch">The batch being delivered.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="assigneeName">The Name being woken.</param>
    /// <param name="senderId">The sender's user id.</param>
    /// <param name="room">The Room to post in.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>What the wake did.</returns>
    private async Task<WakeOutcome> PostWakeAsync(Batch batch, TaskItem latest, string assigneeName, string senderId, Room room, CancellationToken ct)
    {
        TaskId id = latest.Id;
        TaskActor actor = batch.Actor;
        bool isAgent = actor.Kind == TaskActorKind.Agent;
        WakeOutcome outcome;
        bool counted = false;
        try
        {
            string text = this.WakeText(batch, latest, assigneeName);

            if (string.Equals(senderId, KnownIds.Huddle, StringComparison.Ordinal))
            {
                // A Huddle post is exempt from the Room's Budget, but the assignee's reply is not: into a spent Room the wake would read
                // Woken while the reply is refused, so it is recorded as an Agent's refused wake is and not posted.
                if (this.chat.GetBudget(room.Id).Exhausted)
                {
                    LogBlocked(this.logger, id, WakeBlock.RoomBudgetSpent);
                    return WakeOutcome.BudgetSpent;
                }

                _ = await this.chat.PostAsHuddleAsync(room.Id, text, ct).ConfigureAwait(false);
            }
            else
            {
                await this.chat.PostAsync(room.Id, senderId, text, ct: ct).ConfigureAwait(false);
            }

            if (isAgent)
            {
                this.ownPosts.Record(senderId, room.Id, text);
            }

            PresenceState? presence = TaskPresence.For(assigneeName, this.directory, this.gateway, this.health, this.turns);
            outcome = presence is PresenceState.Awake or PresenceState.Asleep ? WakeOutcome.Woken : WakeOutcome.Offline;
            counted = true;
        }
        catch (ChatException ex) when (string.Equals(ex.Code, ErrorCodes.BudgetExhausted, StringComparison.Ordinal))
        {
            LogPostRefused(this.logger, id, room.Id, ex.Code, ex);
            outcome = WakeOutcome.BudgetSpent;
        }
        catch (ChatException ex)
        {
            LogPostRefused(this.logger, id, room.Id, ex.Code, ex);
            outcome = WakeOutcome.Failed;
        }
        finally
        {
            if (isAgent && !counted)
            {
                this.activity.RefundAgentWake(id);
            }
        }

        return outcome;
    }

    /// <summary>Records one wake outcome in <see cref="TaskActivity"/> (Spec §10.5, §10.7), stamped with the clock at fire time.</summary>
    /// <param name="id">The Task.</param>
    /// <param name="assigneeName">The assignee the wake targeted.</param>
    /// <param name="room">The Room posted in, or <see langword="null"/> when none was chosen.</param>
    /// <param name="outcome">What the wake did.</param>
    private void RecordOutcome(TaskId id, string assigneeName, Room? room, WakeOutcome outcome) =>
        this.activity.Record(new WakeRecord(id, assigneeName, room?.Id, room?.Name, outcome, this.clock.GetUtcNow()));

    /// <summary>
    /// The sender of the wake (Spec §10.4): Huddle for a Helper's change (ADR-0065), since a Helper is not the Human and a Message from
    /// the Human would answer the Human's own Mentions; the Human for a Human or outside-Huddle change; the Agent's own user otherwise.
    /// </summary>
    /// <param name="actor">Who made the change.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>The sender's user id, or <see langword="null"/> when an Agent actor has no user row.</returns>
    private async Task<string?> ResolveSenderIdAsync(TaskActor actor, CancellationToken ct)
    {
        if (actor.Kind == TaskActorKind.Helper)
        {
            return KnownIds.Huddle;
        }

        if (actor.Kind != TaskActorKind.Agent)
        {
            return KnownIds.Human;
        }

        if (actor.UserId is { } userId)
        {
            return userId;
        }

        User? user = await this.directory.FindUserByNameAsync(GoldfishStamp.AgentName(actor.Name), ct).ConfigureAwait(false);
        return user?.Id;
    }

    /// <summary>
    /// Chooses the Room the wake is posted in, by Spec §10.4 steps 1-4 in order:
    /// <list type="number">
    /// <item><description>The Task's origin Room, when it exists (Archived is allowed, D-12) and both the sender and the assignee are Members.</description></item>
    /// <item><description>The creator Room: S = {Human, creator, assignee}, or {Human, assignee} when the creator is the Human or has no user row (corrections-B3 D9 item 13). Used only when the sender is in S, via <see cref="ITeamDirectory.FindRoomWithExactMemberSetAsync(IReadOnlyCollection{string}, CancellationToken)"/> (which skips Archived Rooms).</description></item>
    /// <item><description>Otherwise - a third Agent made the change (D-13) - the actor Room: S = {Human, sender, assignee}, looked up the same way.</description></item>
    /// <item><description>No Room found: <see cref="ChatService.CreateRoomForAsync(IReadOnlyList{string}, CancellationToken)"/> creates one for the last step's S without the Human (it adds the Human itself, and one Agent gives the direct Room).</description></item>
    /// </list>
    /// Steps 2-4 run in the Task's Team Scope (found and created scoped to <see cref="TaskLocation.Team"/>); a Team the
    /// catalog does not know stays at the root. A Task in a Project the Team still lists is woken in that Project, in the catalog's
    /// spelling, so the Turn it starts and the Tasks that Turn files are in the Project too; a Room of the same members at the Team
    /// level is not reused for it, nor is a Project's Room for a Team-level Task. A Project the catalog does not list (archived or gone)
    /// gives a Team-level Room. Every set tried contains the sender (Huddle, which takes no seat, aside), so <see cref="ChatService.PostAsync"/>'s membership check
    /// passes. Runs inside the fire gate, which is what keeps two racing fires from creating two Rooms.
    /// </summary>
    /// <param name="task">The latest Task.</param>
    /// <param name="senderId">The sender's user id.</param>
    /// <param name="assignee">The assignee's user.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>The Room to post in.</returns>
    private async Task<Room> ChooseRoomAsync(TaskItem task, string senderId, User assignee, CancellationToken ct)
    {
        if (await this.FindUsableOriginAsync(task, senderId, assignee, ct).ConfigureAwait(false) is { } origin)
        {
            return origin;
        }

        List<string> memberSet = [KnownIds.Human];
        User? creator = await this.directory.FindUserByNameAsync(task.Creator, ct).ConfigureAwait(false);
        if (creator is { Kind: UserKind.Agent })
        {
            memberSet.Add(creator.Id);
        }

        AddOnce(memberSet, assignee.Id);

        // Huddle takes no seat in any Room (ADR-0065), so there is no set it must belong to; every other sender must.
        if (!string.Equals(senderId, KnownIds.Huddle, StringComparison.Ordinal) && !memberSet.Contains(senderId, StringComparer.Ordinal))
        {
            memberSet = [KnownIds.Human, senderId];
            AddOnce(memberSet, assignee.Id);
        }

        // The fallback Room lives in the Task's Team Scope (Team chats D-15); a Team the catalog does not know stays at the root.
        TeamSummary? team = this.teams?.Find(task.Location.Team);
        string? scope = team?.Name;
        string? project = ListedProject(team, task.Location.Project);
        Room? existing = await this.directory.FindRoomWithExactMemberSetAsync(memberSet, scope, project, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        List<string> agentIds = [.. memberSet.Where(static id => !string.Equals(id, KnownIds.Human, StringComparison.Ordinal))];
        return await this.chat.CreateRoomForAsync(agentIds, scope, project, FeedActor.Huddle, ct).ConfigureAwait(false);
    }

    /// <summary>The Project as <paramref name="team"/> lists it (ignoring case), or <see langword="null"/> when the Task has none or the Team no longer lists it.</summary>
    /// <param name="team">The Task's Team in the catalog, or <see langword="null"/> when the catalog does not know it.</param>
    /// <param name="project">The Task's Project.</param>
    private static string? ListedProject(TeamSummary? team, string? project) =>
        team is null || string.IsNullOrWhiteSpace(project)
            ? null
            : team.Projects.FirstOrDefault(name => string.Equals(name, project, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds <paramref name="id"/> to <paramref name="ids"/> unless it is already there (ordinal).</summary>
    /// <param name="ids">The member set being built.</param>
    /// <param name="id">The id to add.</param>
    private static void AddOnce(List<string> ids, string id)
    {
        if (!ids.Contains(id, StringComparer.Ordinal))
        {
            ids.Add(id);
        }
    }

    /// <summary>Spec §10.4 step 1: the Task's origin Room, if it exists (Archived is allowed) and both the sender and the assignee are Members.</summary>
    /// <param name="task">The latest Task.</param>
    /// <param name="senderId">The sender's user id.</param>
    /// <param name="assignee">The assignee's user.</param>
    /// <param name="ct">The service lifetime.</param>
    /// <returns>The origin Room, or <see langword="null"/> when step 1 doesn't apply.</returns>
    private async Task<Room?> FindUsableOriginAsync(TaskItem task, string senderId, User assignee, CancellationToken ct)
    {
        if (task.OriginRoomId is not { } originId)
        {
            return null;
        }

        Room? origin = await this.directory.GetRoomAsync(originId, ct).ConfigureAwait(false);
        if (origin is null)
        {
            return null;
        }

        IReadOnlyList<User> members = await this.directory.GetRoomMembersAsync(originId, ct).ConfigureAwait(false);
        bool senderIsMember = string.Equals(senderId, KnownIds.Huddle, StringComparison.Ordinal)
            || members.Any(m => string.Equals(m.Id, senderId, StringComparison.Ordinal));
        bool assigneeIsMember = members.Any(m => string.Equals(m.Id, assignee.Id, StringComparison.Ordinal));
        return senderIsMember && assigneeIsMember ? origin : null;
    }

    /// <summary>The sentence that quotes the Human's decision (Human gate Spec §6.6), appended as the Message's last line.</summary>
    /// <param name="task">The latest Task, whose Action an Accept names.</param>
    /// <param name="decision">The batch's decision, if any.</param>
    /// <param name="note">The note given with it.</param>
    /// <returns>The sentence, or <see langword="null"/> when there is nothing to quote.</returns>
    /// <param name="toManager">Whether the recipient is the Team's manager: the assignee may be someone who can't do the Action, so the manager is told to hand it to whoever can.</param>
    private static string? DecisionSentence(TaskItem task, Agency.Huddle.App.Tasks.HumanGate.TaskDecision? decision, string? note, bool toManager = false) => decision switch
    {
        Agency.Huddle.App.Tasks.HumanGate.TaskDecision.Accept when task.Action is { } action && toManager =>
            $"Accepted: {NeutraliseMentions(action)}. If you or the assignee can't do it, reassign {task.Id} to whoever can. Do not ask the Human; they have accepted it.",
        Agency.Huddle.App.Tasks.HumanGate.TaskDecision.Accept when task.Action is { } action =>
            $"Accepted: go ahead and {NeutraliseMentions(action)}, then move {task.Id} to Done.",
        Agency.Huddle.App.Tasks.HumanGate.TaskDecision.RequestChanges when note is not null =>
            $"Changes requested: \"{NeutraliseMentions(note)}\"",
        Agency.Huddle.App.Tasks.HumanGate.TaskDecision.Decline when note is not null =>
            $"Declined: \"{NeutraliseMentions(note)}\"",
        _ => null,
    };

    /// <summary>Posts the Human's <paramref name="text"/> to <paramref name="owner"/> of a Proof item, in the Room <see cref="ChooseRoomAsync"/> picks with the owner as a Member.</summary>
    /// <param name="task">The Task the item belongs to.</param>
    /// <param name="owner">The item's owner, by Name.</param>
    /// <param name="text">The text to post, exactly as given.</param>
    /// <param name="ct">Cancels the post.</param>
    /// <returns>The Room's display name, or a failure when the owner is unknown or the post is refused.</returns>
    internal async Task<AskOutcome> AskAsync(TaskItem task, string owner, string text, CancellationToken ct)
    {
        User? ownerUser = await this.directory.FindUserByNameAsync(owner, ct).ConfigureAwait(false);
        if (ownerUser is null)
        {
            return AskOutcome.Failure;
        }

        try
        {
            Room room = await this.ChooseRoomAsync(task, KnownIds.Human, ownerUser, ct).ConfigureAwait(false);
            await this.chat.PostAsync(room.Id, KnownIds.Human, text, ct: ct).ConfigureAwait(false);
            return new AskOutcome(true, room.Name);
        }
        catch (ChatException ex)
        {
            LogRoomRefused(this.logger, task.Id, ex.Code, ex);
            return AskOutcome.Failure;
        }
    }

    /// <summary>Renders the wake text for one recipient: the Task wake, then the Human's decision sentence and the Request confirm line when they apply.</summary>
    /// <param name="batch">The batch being delivered.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="assigneeName">The Name being woken.</param>
    /// <returns>The Message text.</returns>
    private string WakeText(Batch batch, TaskItem latest, string assigneeName)
    {
        string text = this.Render(latest, batch.Actor, assigneeName, batch);
        bool toManager = this.teams?.Find(latest.Location.Team)?.Manager is { Length: > 0 } manager
            && string.Equals(manager, assigneeName, StringComparison.OrdinalIgnoreCase);
        if (DecisionSentence(latest, batch.Decision, batch.Note, toManager) is { } sentence)
        {
            text = text + "\n" + sentence;
        }

        string? releasedScope = batch.Entries.Select(static entry => NeedsYouRelease.ScopeWordOf(entry.Summary)).LastOrDefault(static word => word is not null);
        if (releasedScope is not null)
        {
            text = text + "\n" + ReleaseSentence(latest, releasedScope);
        }

        if (this.ConfirmLine(batch, latest, assigneeName) is { } confirmLine)
        {
            text = text + "\n" + confirmLine;
        }

        // A review Task's assignee is told where the outcome goes (D-9); it is the last line, after any decision, release or confirm line.
        bool outcomeWake = string.Equals(latest.Assignee, assigneeName, StringComparison.OrdinalIgnoreCase) && ReviewTags.IsReviewTask(latest.Tags);
        return outcomeWake ? text + "\n" + ReviewSentence : text;
    }

    /// <summary>The line a review or verify Task's assignee gets on every wake: the outcome is recorded on the Task, not in chat (D-9).</summary>
    private const string ReviewSentence = "Review the work, then record the outcome on this Task: approve by moving it to Done, or leave it open with your findings as a comment; a reply in chat alone does not move it. A comment wakes you only when it Mentions you: when the owner comments that the work is ready again and Mentions you, review it again on this Task.";

    /// <summary>The line a release (ADR-0088) adds to the wake: the merge needs no Accept, a push still does.</summary>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="scope">The scope word the release names: <c>global</c>, <c>Team</c> or <c>project</c>.</param>
    private static string ReleaseSentence(TaskItem latest, string scope) => string.Create(
        CultureInfo.InvariantCulture,
        $"Task {latest.Id}'s Proof is complete and its {scope} level is Run inside the Team, so its merge needs no Accept. Merge its branch into the local main now, then move the Task to Done. The branch must be named after the Task id, for example feat/{latest.Id}-login; if yours is not, rename it first with git branch -m. A push still needs the Human's Accept, whatever runs it: put a push in the Task's Action.");

    /// <summary>
    /// #350: the line that tells the requesting Team's manager a Request has reached Done and waits for their Team to confirm it.
    /// It goes to that manager whichever wake reaches them (the requesting-manager wake, or the assignee or manager wake when
    /// they are also that person), and only when this batch moved the Request into Done.
    /// </summary>
    /// <param name="batch">The batch being delivered.</param>
    /// <param name="latest">The Task's latest state.</param>
    /// <param name="recipient">The Name being woken.</param>
    /// <returns>The rendered line, or <see langword="null"/> for any other wake.</returns>
    private string? ConfirmLine(Batch batch, TaskItem latest, string recipient)
    {
        if (!batch.MovedToDone)
        {
            return null;
        }

        Dictionary<string, string> frontmatter = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> field in latest.UnknownFields)
        {
            frontmatter[field.Key] = field.Value;
        }

        if (!RequestFields.TryRead(frontmatter, out RequestFields? request) || request is null)
        {
            return null;
        }

        string? manager = this.teams?.Find(request.FromTeam)?.Manager;
        if (string.IsNullOrEmpty(manager) || !string.Equals(manager, recipient, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return this.prompts.Render(
            RequestDoneKey,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["{{taskId}}"] = latest.Id.ToString(),
                ["{{verifiers}}"] = this.VerifierNames(request.FromTeam),
            });
    }

    /// <summary>Names the members of a Team who may confirm its Requests, so a manager who is not one can pass the Request on.</summary>
    /// <param name="team">The requesting Team.</param>
    /// <returns>The names joined with commas, or a sentence fragment saying nobody can when the Team has no verifier.</returns>
    private string VerifierNames(string team)
    {
        IReadOnlyList<string> members = this.teams?.Find(team)?.Members ?? [];
        string[] verifiers = this.confirmers is null ? [] : [.. members.Where(member => this.confirmers.IsVerifierOf(team, member))];
        return verifiers.Length == 0 ? "nobody yet, so the Human closes it" : string.Join(", ", verifiers);
    }

    /// <summary>Renders <c>task.wake.message</c> (Spec §10.5) for the latest Task and the batch's summaries, neutralising Mentions in the title and the changes.</summary>
    /// <param name="task">The latest Task.</param>
    /// <param name="actor">Who made the changes.</param>
    /// <param name="assigneeName">The latest assignee's Name.</param>
    /// <param name="batch">The batch: its Change log entries in arrival order, and the comment text of each entry that is a comment.</param>
    /// <returns>The Message text.</returns>
    private string Render(TaskItem task, TaskActor actor, string assigneeName, Batch batch)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal)
        {
            ["{{assignee}}"] = assigneeName,
            ["{{taskId}}"] = task.Id.ToString(),
            ["{{title}}"] = NeutraliseMentions(task.Title),
            ["{{status}}"] = task.Status.ToWire(),
            ["{{team}}"] = task.Location.Team,
            ["{{actor}}"] = actor.Name,
            ["{{changes}}"] = string.Join('\n', batch.Entries.Select((entry, index) => ChangeBullet(entry, batch.CommentTexts, index))),
        };

        return this.prompts.Render(WakeMessageKey, values);
    }

    /// <summary>The bullet of one batched change: a comment's author and text (cut, then neutralised), otherwise the Change log summary, neutralised.</summary>
    /// <param name="entry">The Change log entry.</param>
    /// <param name="commentTexts">The batch's comment texts, aligned with its entries.</param>
    /// <param name="index">The entry's position.</param>
    private static string ChangeBullet(ChangeLogEntry entry, List<string?> commentTexts, int index) =>
        index < commentTexts.Count && commentTexts[index] is { } text
            ? CommentExcerpt.Bullet(entry.Actor, text, NeutraliseMentions)
            : "- " + NeutraliseMentions(entry.Summary);

    /// <summary>Logs the Agents a Task comment resolved to.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="count">How many Agents the comment's Mentions resolved to.</param>
    [LoggerMessage(Level = LogLevel.Debug, Message = "A comment on Task {TaskId} Mentions {Count} Agent(s) that can be woken.")]
    private static partial void LogMentionsResolved(ILogger logger, TaskId taskId, int count);

    /// <summary>Logs that more outside-edit changes than the limit arrived within one coalesce window.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="limit">The per-window limit.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "More than {Limit} Task changes made outside Huddle arrived within one coalesce window; they are logged and nobody is woken.")]
    private static partial void LogOutsideEditFlood(ILogger logger, int limit);

    /// <summary>Logs that one Task's outside-edit wake was skipped as part of a flood.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Not waking the assignee of Task {TaskId}: it changed outside Huddle as part of a bulk edit.")]
    private static partial void LogOutsideEditSkipped(ILogger logger, TaskId taskId);

    /// <summary>Logs that a Task was gone by the time its batch fired.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Not waking anyone for Task {TaskId}: it no longer exists.")]
    private static partial void LogTaskGone(ILogger logger, TaskId taskId);

    /// <summary>Logs that a guard stopped a wake.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="block">The guard.</param>
    [LoggerMessage(Level = LogLevel.Debug, Message = "Not waking the assignee of Task {TaskId}: {Block}.")]
    private static partial void LogBlocked(ILogger logger, TaskId taskId, WakeBlock block);

    /// <summary>Logs that the assignee has never registered as a user.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="assignee">The assignee's Name.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Not waking '{Assignee}' for Task {TaskId}: that Persona has never registered.")]
    private static partial void LogAssigneeNeverRegistered(ILogger logger, TaskId taskId, string assignee);

    /// <summary>Logs that the Agent actor has no user to post as.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="actor">The actor's Name.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Not waking the assignee of Task {TaskId}: the actor '{Actor}' has no user to post as.")]
    private static partial void LogNoSender(ILogger logger, TaskId taskId, string actor);

    /// <summary>Logs that a wake rule threw and was skipped.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="ruleName">The rule.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="exception">The failure.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Wake rule {RuleName} failed for Task {TaskId} and was skipped.")]
    private static partial void LogWakeRuleFailed(ILogger logger, string ruleName, TaskId taskId, Exception exception);

    /// <summary>Logs that the Room refused the wake-up Message.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="roomId">The Room.</param>
    /// <param name="code">The refusal's error code.</param>
    /// <param name="exception">The refusal.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not wake the assignee of Task {TaskId} in Room {RoomId}: {Code}.")]
    private static partial void LogPostRefused(ILogger logger, TaskId taskId, string roomId, string code, Exception exception);

    /// <summary>Logs that choosing or creating the Room was refused.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="code">The refusal's error code.</param>
    /// <param name="exception">The refusal.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not wake the assignee of Task {TaskId}: no Room could be chosen ({Code}).")]
    private static partial void LogRoomRefused(ILogger logger, TaskId taskId, string code, Exception exception);

    /// <summary>Logs that a fire was cancelled by shutdown.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="exception">The cancellation.</param>
    [LoggerMessage(Level = LogLevel.Debug, Message = "Wake-up for Task {TaskId} cancelled by shutdown.")]
    private static partial void LogFireCancelled(ILogger logger, TaskId taskId, Exception exception);

    /// <summary>Logs that a fire failed unexpectedly.</summary>
    /// <param name="logger">The logger to write to.</param>
    /// <param name="taskId">The Task.</param>
    /// <param name="exception">The failure.</param>
    [LoggerMessage(Level = LogLevel.Error, Message = "Wake-up for Task {TaskId} failed.")]
    private static partial void LogFireFailed(ILogger logger, TaskId taskId, Exception exception);

    /// <summary>Identifies a batch: changes by one actor (by Name) to one Task (Spec §10.3).</summary>
    /// <param name="TaskId">The Task.</param>
    /// <param name="ActorName">The actor's Name.</param>
    private readonly record struct BatchKey(TaskId TaskId, string ActorName);

    /// <summary>A hand-off refused for a spent budget, waiting for the Human to lift the pause.</summary>
    /// <param name="TaskId">The Task.</param>
    /// <param name="Name">The Agent it is for.</param>
    /// <param name="RoomId">The paused Room that refused it, or <see langword="null"/> when the Task's wake budget did.</param>
    /// <param name="ForAssignee">Whether it was for the assignee at the time; a reassignment since makes it stale.</param>
    /// <param name="Batch">The changes to report.</param>
    private sealed record HeldWake(TaskId TaskId, string Name, string? RoomId, bool ForAssignee, Batch Batch);

    /// <summary>One coalescing batch. Mutated only under <see cref="gate"/> until its fire removes it.</summary>
    /// <param name="key">The batch's key.</param>
    private sealed class Batch(BatchKey key)
    {
        /// <summary>The batch's key.</summary>
        public BatchKey Key { get; } = key;

        /// <summary>The actor of the latest change: the Message is posted as them.</summary>
        public TaskActor Actor { get; set; } = new(TaskActorKind.Human, key.ActorName, null);

        /// <summary>
        /// When the batch's first change arrived, at full clock precision. Change log entries are cut to whole seconds, so a
        /// Request wake posted in the same second as a later, unrelated change would otherwise look as if it covered that change.
        /// </summary>
        public DateTimeOffset FirstChangeAt { get; init; }

        /// <summary>Every batched change's Change log entry, in arrival order.</summary>
        public List<ChangeLogEntry> Entries { get; } = [];

        /// <summary>The comment text of each entry in <see cref="Entries"/>, aligned with it by index: <see langword="null"/> for a change that is no comment.</summary>
        public List<string?> CommentTexts { get; } = [];

        /// <summary>Adds an entry with its comment text, keeping <see cref="CommentTexts"/> aligned.</summary>
        /// <param name="entry">The Change log entry.</param>
        /// <param name="comment">The comment text, or <see langword="null"/> when the change is no comment.</param>
        public void Add(ChangeLogEntry entry, string? comment)
        {
            this.Entries.Add(entry);
            this.CommentTexts.Add(comment);
        }

        /// <summary>Appends every entry of <paramref name="other"/>, with its comment text, after this batch's own.</summary>
        /// <param name="other">The batch to copy from.</param>
        public void AddRange(Batch other)
        {
            this.Entries.AddRange(other.Entries);
            this.CommentTexts.AddRange(other.CommentTexts);
        }

        /// <summary>Puts every entry of <paramref name="earlier"/>, with its comment text, before this batch's own.</summary>
        /// <param name="earlier">The batch whose entries came first.</param>
        public void InsertBefore(Batch earlier)
        {
            this.Entries.InsertRange(0, earlier.Entries);
            this.CommentTexts.InsertRange(0, earlier.CommentTexts);
        }

        /// <summary>The Human's latest decision in this batch, or <see langword="null"/> when none was made.</summary>
        public Agency.Huddle.App.Tasks.HumanGate.TaskDecision? Decision { get; set; }

        /// <summary>The note given with <see cref="Decision"/>.</summary>
        public string? Note { get; set; }

        /// <summary>The coalescing timer, or <see langword="null"/> when the batch fires directly.</summary>
        public ITimer? Timer { get; set; }

        /// <summary>Whether any batched change wakes the assignee (<see cref="WakeRelevance"/>). A batch built for a Request lifecycle event sets none: it is delivered, not run through the rules.</summary>
        public bool WakesAssignee { get; set; }

        /// <summary>Whether any batched change wakes the Team's manager.</summary>
        public bool WakesManager { get; set; }

        /// <summary>Whether any batched change is a status move that wakes a Request's requesting manager (RQ-4, narrowed by C-5).</summary>
        public bool RequestStatusWakes { get; set; }

        /// <summary>Whether any batched change moved the Task into Done (#350: a Request that gets there waits for its requesting Team to confirm it).</summary>
        public bool MovedToDone { get; set; }

        /// <summary>The outside-edit window of this batch's latest outside-Huddle change, if any.</summary>
        public OutsideWindow? OutsideWindow { get; set; }
    }

    /// <summary>A coalesce window of outside-edit changes, counted to spot a bulk edit (corrections-B3 D9 item 18).</summary>
    /// <param name="start">When the window's first outside-edit change arrived.</param>
    private sealed class OutsideWindow(DateTimeOffset start)
    {
        /// <summary>When the window's first outside-edit change arrived.</summary>
        public DateTimeOffset Start { get; } = start;

        /// <summary>How many outside-edit changes arrived in this window.</summary>
        public int Count { get; set; }
    }
}
