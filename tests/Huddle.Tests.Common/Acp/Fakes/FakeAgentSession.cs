using System.Threading.Channels;
using Agency.Huddle.Acp.Abstractions;

namespace Agency.Huddle.Tests.Acp.Fakes;

/// <summary>
/// A test double for <see cref="IAgentSession"/> that records every prompt, lets a test push
/// arbitrary <see cref="AgentEvent"/>s onto its <see cref="Events"/> channel by queuing "turn plans",
/// and fails loudly (<see cref="OverlapDetected"/>, and by throwing) if two <see cref="PromptAsync"/>
/// calls ever overlap — the assertion behind the one-turn-at-a-time requirement on the Persona Agent host.
/// </summary>
internal sealed class FakeAgentSession : IAgentSession
{
    // Arbitrary: nothing under test reads Size, only the movement of Used.
    private const long ContextWindowSize = 200_000;

    private readonly Channel<AgentEvent> events = Channel.CreateUnbounded<AgentEvent>();
    private readonly Lock gate = new();
    private readonly Queue<TurnPlan> plannedTurns = new();
    private readonly Queue<IReadOnlyList<AgentEvent>> plannedToolEvents = new();
    private readonly List<string> prompts = [];
    private readonly List<AgentPrompt> agentPrompts = [];
    private readonly List<IElicitationScope> boundScopes = [];

    private readonly TimeProvider time;
    private bool promptInFlight;
    private int cancelCallCount;
    private bool cancelObservedPromptInFlight;
    private int deleteCalls;
    private bool disposedAtDelete;
    private CancellationToken lastPromptCancellationToken;

    /// <summary>Initializes a new instance of the <see cref="FakeAgentSession"/> class.</summary>
    /// <param name="completeEventsOnDispose">
    /// Whether <see cref="DisposeAsync"/> completes <see cref="Events"/> (D19 correction 14). A
    /// session a test constructs directly wants the default <see langword="true"/>, matching
    /// <c>DotAcpAgentSession.DisposeAsync</c>. <see langword="false"/> is for the one shared
    /// session <c>FakeAgentHostFactory</c> hands out from every host's first
    /// <see cref="Agency.Huddle.App.Acp.IPersonaHost.OpenAsync"/>: a supervisor restart disposes
    /// one host and starts another, and the second host's first open must still return a session
    /// whose <see cref="Events"/> reader has not already completed.
    /// </param>
    /// <param name="time">
    /// The clock every planned delay (<see cref="EnqueueDelayedReply"/>, <see cref="EnqueueDripFedReply"/>)
    /// waits on. Defaults to <see cref="TimeProvider.System"/>; a test that hands the same
    /// <c>FakeTimeProvider</c> to this session and to the runner under test drives both from one clock.
    /// </param>
    public FakeAgentSession(bool completeEventsOnDispose = true, TimeProvider? time = null)
    {
        this.CompleteEventsOnDispose = completeEventsOnDispose;
        this.time = time ?? TimeProvider.System;
    }

    public string SessionId { get; } = Guid.NewGuid().ToString("N");

    /// <summary>Whether <see cref="DisposeAsync"/> has been called.</summary>
    public bool Disposed { get; private set; }

    /// <summary>See the constructor parameter of the same name.</summary>
    public bool CompleteEventsOnDispose { get; }

    public ChannelReader<AgentEvent> Events => this.events.Reader;

    /// <summary>
    /// The models this fake advertises through <see cref="IAgentSession.Models"/>. Empty by default,
    /// matching the interface's own "empty means unknown" contract; a test proving the Model-not-in-
    /// catalog warning sets this before <see cref="Agency.Huddle.App.Acp.PersonaRunner.StartAsync"/>
    /// reads it.
    /// </summary>
    public IReadOnlyList<AgentModelOption> Models { get; set; } = [];

    public IReadOnlyList<AgentEffortOption> EffortLevels { get; } = [];

    public IReadOnlyList<AgentModeOption> ModeOptions { get; set; } = [];

    public string? CurrentModeId { get; set; }

    public IReadOnlyList<string> Prompts
    {
        get
        {
            lock (this.gate)
            {
                return [.. this.prompts];
            }
        }
    }

    /// <summary>Every <see cref="AgentPrompt"/> received, in order, with its Prompt blocks; <see cref="Prompts"/> keeps only the text.</summary>
    public IReadOnlyList<AgentPrompt> AgentPrompts
    {
        get
        {
            lock (this.gate)
            {
                return [.. this.agentPrompts];
            }
        }
    }

    /// <summary>Every scope <see cref="BindElicitationScope"/> has been called with, in call order.</summary>
    public IReadOnlyList<IElicitationScope> BoundScopes
    {
        get
        {
            lock (this.gate)
            {
                return [.. this.boundScopes];
            }
        }
    }

    /// <summary>
    /// The token the most recent <see cref="PromptAsync"/> call received, so a test can tell whether the
    /// Turn's own token has been cancelled while a gated reply, which never observes it, is still in flight.
    /// </summary>
    public CancellationToken LastPromptCancellationToken
    {
        get
        {
            lock (this.gate)
            {
                return this.lastPromptCancellationToken;
            }
        }
    }

    public bool OverlapDetected { get; private set; }

    public string DefaultReplyText { get; set; } = "ok";

    /// <summary>How many times <see cref="CancelAsync"/> has been called, for a Stop test to assert against.</summary>
    public int CancelCallCount
    {
        get
        {
            lock (this.gate)
            {
                return this.cancelCallCount;
            }
        }
    }

    /// <summary>
    /// Whether a <see cref="CancelAsync"/> call has ever landed while a prompt was genuinely in
    /// flight. Counting calls to <see cref="CancelAsync"/> alone cannot prove an idle-timeout watchdog
    /// tells the far side BEFORE aborting locally (the obvious-but-wrong order a real
    /// <c>DotAcpAgentSession</c> silently no-ops on) - only observing that a prompt was still running
    /// when the cancel arrived can.
    /// </summary>
    public bool CancelObservedPromptInFlight
    {
        get
        {
            lock (this.gate)
            {
                return this.cancelObservedPromptInFlight;
            }
        }
    }

    public void EnqueueReply(params string[] chunks)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, TimeSpan.Zero, []));
        }
    }

    public void EnqueueFailure(Exception exception)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan([], exception, TimeSpan.Zero, []));
        }
    }

    /// <summary>
    /// Completes <see cref="Events"/> with an exception, exactly as
    /// <c>DotAcpAgentSession.Fault</c> does when the underlying agent connection dies mid-turn. A
    /// channel completed this way stays completed: once called, no further event this fake writes
    /// (via a still-in-flight <see cref="PromptAsync"/>) will actually reach a reader.
    /// </summary>
    /// <param name="exception">The exception <see cref="Events"/>' reader should observe.</param>
    public void FaultEvents(Exception exception)
    {
        this.events.Writer.TryComplete(exception);
    }

    public void EnqueueDelayedReply(TimeSpan delay, params string[] chunks)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, delay, []));
        }
    }

    /// <summary>
    /// Queues a turn whose reply chunks are published one at a time, waiting <paramref name="gap"/>
    /// before each - unlike <see cref="EnqueueDelayedReply"/>, which delays once before the whole
    /// reply arrives together. Lets a test prove a long streaming Turn survives an idle bound shorter
    /// than the Turn's total duration, because each chunk is itself a sign of life that restarts the
    /// bound before it can fire.
    /// </summary>
    /// <param name="gap">How long to wait before writing each chunk.</param>
    /// <param name="chunks">The reply text, delivered one chunk every <paramref name="gap"/>.</param>
    public void EnqueueDripFedReply(TimeSpan gap, params string[] chunks)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, TimeSpan.Zero, [], DripGap: gap));
        }
    }

    /// <summary>
    /// Queues a turn that publishes exactly <paramref name="events"/>, in order, and then completes. Unlike
    /// <see cref="EnqueueToolActivity"/>, which always runs before the reply text, this lets a test put
    /// text, tool calls and thoughts in any order, as a real Adapter does.
    /// </summary>
    /// <param name="events">The events to publish, in order; <see cref="TurnCompleted"/> follows them.</param>
    public void EnqueueScriptedTurn(params AgentEvent[] events)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan([], null, TimeSpan.Zero, [], Script: events));
        }
    }

    /// <summary>
    /// Queues a turn that publishes <paramref name="chunks"/> at once and then waits until the prompt's
    /// own token is cancelled, so <see cref="PromptAsync"/> throws <see cref="OperationCanceledException"/>
    /// and never returns. Unlike <see cref="EnqueueDripFedReply"/> nothing here depends on a clock: the
    /// Turn stays in flight however long a Stop takes to arrive, and ends only when the Stop does.
    /// </summary>
    /// <param name="chunks">The reply text, published before the wait.</param>
    public void EnqueueReplyThenHang(params string[] chunks)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, TimeSpan.Zero, [], HangUntilCancelled: true));
        }
    }

    /// <summary>
    /// Queues a turn that ends in a <see cref="StopReason"/> other than <see cref="StopReason.EndTurn"/> -
    /// a Refusal or a Cancellation - so a test can prove such a Turn is handled differently even when
    /// text arrived before the stop.
    /// </summary>
    /// <param name="reason">The <see cref="TurnCompleted"/> this turn reports.</param>
    /// <param name="chunks">The reply text, if any, published before the stop.</param>
    public void EnqueueReplyEndingIn(StopReason reason, params string[] chunks)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, TimeSpan.Zero, [], reason));
        }
    }

    /// <summary>
    /// Queues a turn that reports context-window levels before it completes. These are LEVELS, not
    /// increments - the real adapter publishes how full the window is, so a level lower than the one
    /// before it is a compaction and must not be read as tokens spent.
    /// </summary>
    /// <param name="usageLevels">The <c>Used</c> values to publish, in order, before the reply.</param>
    /// <param name="chunks">The reply text.</param>
    public void EnqueueReplyWithUsage(IReadOnlyList<long> usageLevels, params string[] chunks)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, TimeSpan.Zero, usageLevels));
        }
    }

    /// <summary>
    /// Queues a turn that reports context-window levels, each with the running cost the Adapter would
    /// attach to that update (or none), before it completes. Like <see cref="EnqueueReplyWithUsage"/>
    /// the levels are fill levels; the costs are running totals for the session, as ACP defines them.
    /// </summary>
    /// <param name="usageLevels">The <c>Used</c> values to publish, in order, before the reply.</param>
    /// <param name="costs">The cost carried by the update at the same index; an entry or the whole list may be absent.</param>
    /// <param name="chunks">The reply text.</param>
    public void EnqueueReplyWithUsageAndCost(IReadOnlyList<long> usageLevels, IReadOnlyList<UsageCost?> costs, params string[] chunks)
    {
        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, TimeSpan.Zero, usageLevels, UsageCosts: costs));
        }
    }

    /// <summary>
    /// Queues zero or more ACP tool-call events to be published on the next <see cref="PromptAsync"/>
    /// call, before its reply chunks - so a test can prove <see cref="ToolCallStarted"/> and
    /// <see cref="ToolCallUpdated"/> events reach the wire as <c>ToolActivity</c> envelopes.
    /// </summary>
    /// <param name="events">The tool-call events to publish, in order.</param>
    public void EnqueueToolActivity(params AgentEvent[] events)
    {
        lock (this.gate)
        {
            this.plannedToolEvents.Enqueue(events);
        }
    }

    /// <summary>
    /// Queues a turn whose reply chunks are published immediately, but whose <see cref="TurnCompleted"/>
    /// waits for <paramref name="release"/> before it is written - so a test can hold a Turn "in
    /// flight" on purpose (for example to prove two Room Sessions' Turns overlap at
    /// <c>MaxConcurrentTurns</c> 2) and let it finish only when the test says so.
    /// </summary>
    /// <param name="release">Awaited before <see cref="TurnCompleted"/> is published.</param>
    /// <param name="chunks">The reply text, published before the wait.</param>
    public void EnqueueGatedReply(Task release, params string[] chunks)
    {
        ArgumentNullException.ThrowIfNull(release);

        lock (this.gate)
        {
            this.plannedTurns.Enqueue(new TurnPlan(chunks, null, TimeSpan.Zero, [], Gate: release));
        }
    }

    /// <summary>
    /// Runs, if set, the instant a <see cref="PromptAsync"/> call starts, with the prompt text - a
    /// shared recorder a test can set on several <see cref="FakeAgentSession"/> instances (one per
    /// Room Session) to observe cross-Room prompt ordering (findings P-4 and P-5) in one list.
    /// </summary>
    public Action<string>? OnPrompt { get; set; }

    /// <summary>Runs once, at the start of <see cref="DisposeAsync"/> - lets a host track how many sessions it opened are still live.</summary>
    public Action? OnDisposed { get; set; }

    /// <summary>
    /// When set, a hanging prompt that is cancelled leaves the session abandoned, as the real session is once an Agent
    /// has ignored a cancel past its grace.
    /// </summary>
    public bool AbandonsWhenCancelled { get; set; }

    /// <inheritdoc />
    public bool IsAbandoned { get; private set; }

    /// <summary>What <see cref="TryCloseAsync"/> answers: whether the Agent confirmed the close. <see langword="true"/> by default.</summary>
    public bool CloseConfirmed { get; set; } = true;

    /// <inheritdoc />
    public async Task<bool> TryCloseAsync()
    {
        await this.DisposeAsync();
        return this.CloseConfirmed;
    }

    public Task<PromptResult> PromptAsync(AgentPrompt prompt, CancellationToken cancellationToken)
    {
        return this.RunPromptAsync(prompt, cancellationToken);
    }

    /// <summary>Records <paramref name="scope"/> in <see cref="BoundScopes"/>.</summary>
    /// <param name="scope">The scope the session under test bound.</param>
    public void BindElicitationScope(IElicitationScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        lock (this.gate)
        {
            this.boundScopes.Add(scope);
        }
    }

    /// <summary>
    /// How many times <see cref="DeleteAsync"/> has been called. Read under the lock that writes it together with
    /// <see cref="DisposedAtDelete"/>, so a test that waits on this count never reads that flag half-written.
    /// </summary>
    public int DeleteCalls
    {
        get
        {
            lock (this.gate)
            {
                return this.deleteCalls;
            }
        }
    }

    /// <summary>Whether <see cref="Disposed"/> was already true when the last <see cref="DeleteAsync"/> call arrived.</summary>
    public bool DisposedAtDelete
    {
        get
        {
            lock (this.gate)
            {
                return this.disposedAtDelete;
            }
        }
    }

    /// <summary>When set, <see cref="DeleteAsync"/> counts the call and then throws this.</summary>
    public Exception? DeleteFailure { get; set; }

    /// <summary>When set, <see cref="DeleteAsync"/> counts the call and then waits for this to complete, ignoring its token, before it finishes.</summary>
    public TaskCompletionSource? DeleteGate { get; set; }

    /// <summary>Records the call; sends nothing. Waits for <see cref="DeleteGate"/> when set, then throws <see cref="DeleteFailure"/> when set.</summary>
    /// <param name="cancellationToken">Unused.</param>
    /// <returns>A task that completes when the gate (if any) is released.</returns>
    public async Task DeleteAsync(CancellationToken cancellationToken)
    {
        Exception? failure;
        lock (this.gate)
        {
            this.deleteCalls++;
            this.disposedAtDelete = this.Disposed;
            failure = this.DeleteFailure;
        }

        if (this.DeleteGate is { } deleteGate)
        {
            await deleteGate.Task;
        }

        if (failure is not null)
        {
            throw failure;
        }
    }

    public Task CancelAsync(CancellationToken cancellationToken)
    {
        lock (this.gate)
        {
            this.cancelCallCount++;
            if (this.promptInFlight)
            {
                this.cancelObservedPromptInFlight = true;
            }
        }

        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        this.Disposed = true;
        this.OnDisposed?.Invoke();
        if (this.CompleteEventsOnDispose)
        {
            this.events.Writer.TryComplete();
        }

        return ValueTask.CompletedTask;
    }

    private async Task<PromptResult> RunPromptAsync(AgentPrompt prompt, CancellationToken ct)
    {
        string text = prompt.Text;
        lock (this.gate)
        {
            if (this.promptInFlight)
            {
                this.OverlapDetected = true;
                throw new InvalidOperationException("A prompt is already in flight.");
            }

            this.promptInFlight = true;

            // A shared fake stands in for the resumed session too, which is a new, healthy one.
            this.IsAbandoned = false;
            this.lastPromptCancellationToken = ct;
            this.prompts.Add(text);
            this.agentPrompts.Add(prompt);
        }

        this.OnPrompt?.Invoke(text);

        try
        {
            TurnPlan plan;
            lock (this.gate)
            {
                plan = this.plannedTurns.Count > 0
                    ? this.plannedTurns.Dequeue()
                    : new TurnPlan([this.DefaultReplyText], null, TimeSpan.Zero, []);
            }

            if (plan.Delay > TimeSpan.Zero)
            {
                await Task.Delay(plan.Delay, this.time, ct);
            }

            if (plan.Exception is not null)
            {
                throw plan.Exception;
            }

            if (plan.Script is { } script)
            {
                foreach (AgentEvent scripted in script)
                {
                    this.events.Writer.TryWrite(scripted);
                }

                this.events.Writer.TryWrite(new TurnCompleted(this.SessionId, plan.Reason));
                return new PromptResult(plan.Reason);
            }

            IReadOnlyList<AgentEvent> toolEvents;
            lock (this.gate)
            {
                toolEvents = this.plannedToolEvents.Count > 0 ? this.plannedToolEvents.Dequeue() : [];
            }

            foreach (var toolEvent in toolEvents)
            {
                this.events.Writer.TryWrite(toolEvent);
            }

            for (var index = 0; index < plan.UsageLevels.Count; index++)
            {
                UsageCost? cost = plan.UsageCosts is not null && index < plan.UsageCosts.Count ? plan.UsageCosts[index] : null;
                this.events.Writer.TryWrite(new UsageUpdated(this.SessionId, ContextWindowSize, plan.UsageLevels[index], cost));
            }

            if (plan.DripGap is { } dripGap)
            {
                foreach (var chunk in plan.Chunks)
                {
                    await Task.Delay(dripGap, this.time, ct);
                    this.events.Writer.TryWrite(new MessageChunk(this.SessionId, chunk));
                }
            }
            else
            {
                foreach (var chunk in plan.Chunks)
                {
                    this.events.Writer.TryWrite(new MessageChunk(this.SessionId, chunk));
                }
            }

            if (plan.HangUntilCancelled)
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException) when (this.AbandonsWhenCancelled)
                {
                    this.IsAbandoned = true;
                    throw;
                }
            }

            if (plan.Gate is { } releaseGate)
            {
                await releaseGate;
            }

            this.events.Writer.TryWrite(new TurnCompleted(this.SessionId, plan.Reason));

            return new PromptResult(plan.Reason);
        }
        finally
        {
            lock (this.gate)
            {
                this.promptInFlight = false;
            }
        }
    }

    private sealed record TurnPlan(
        IReadOnlyList<string> Chunks,
        Exception? Exception,
        TimeSpan Delay,
        IReadOnlyList<long> UsageLevels,
        StopReason Reason = StopReason.EndTurn,
        TimeSpan? DripGap = null,
        Task? Gate = null,
        IReadOnlyList<UsageCost?>? UsageCosts = null,
        bool HangUntilCancelled = false,
        IReadOnlyList<AgentEvent>? Script = null);
}