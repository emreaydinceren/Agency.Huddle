using Agency.Huddle.App.Services;
using Agency.Huddle.App.Tasks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.App.NeedsYou;

/// <summary>
/// Reports, through <see cref="Changed"/>, that a Task event may have changed which Tasks wait on the Human (Feed spec
/// §13). It holds no list: the Tasks that wait are read from the store by <c>TaskQuery.WaitsOnHuman</c>.
/// </summary>
internal sealed class NeedsYouTaskSource : IDisposable
{
    private readonly TaskEvents events;
    private readonly ILogger<NeedsYouTaskSource> logger;

    /// <summary>Creates the source and subscribes it to the Task events.</summary>
    /// <param name="events">The hub whose Task events raise <see cref="Changed"/>.</param>
    /// <param name="logger">Reports a <see cref="Changed"/> subscriber that threw; defaults to a logger that discards.</param>
    public NeedsYouTaskSource(TaskEvents events, ILogger<NeedsYouTaskSource>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(events);

        this.events = events;
        this.logger = logger ?? NullLogger<NeedsYouTaskSource>.Instance;
        events.TaskChanged += this.OnTaskChanged;
        events.TasksReloaded += this.OnTasksReloaded;
    }

    /// <summary>A Task event happened that could change which Tasks wait on the Human; raised once per event.</summary>
    public event Action? Changed;

    /// <summary>Unsubscribes from the Task events.</summary>
    public void Dispose()
    {
        this.events.TaskChanged -= this.OnTaskChanged;
        this.events.TasksReloaded -= this.OnTasksReloaded;
    }

    /// <summary>Raises <see cref="Changed"/> for one Task change.</summary>
    /// <param name="change">The change; not inspected.</param>
    private void OnTaskChanged(TaskChange change)
    {
        EventRaise.Isolated(this.Changed, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.Changed)));
    }

    /// <summary>Raises <see cref="Changed"/> for one reload.</summary>
    private void OnTasksReloaded()
    {
        EventRaise.Isolated(this.Changed, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.Changed)));
    }
}
