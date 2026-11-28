using Agency.Huddle.App.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.App.Radar;

/// <summary>A plain hub, like <c>FeedEvents</c>: <see cref="RadarStore"/> raises <see cref="Changed"/> after a write commits, and the Worth knowing lists re-read.</summary>
/// <param name="logger">Reports a subscriber that threw; defaults to a logger that discards.</param>
internal sealed class RadarEvents(ILogger<RadarEvents>? logger = null)
{
    private readonly ILogger<RadarEvents> logger = logger ?? NullLogger<RadarEvents>.Instance;

    /// <summary>Raised once after any radar write that changed a row.</summary>
    public event Action? Changed;

    /// <summary>Invokes every <see cref="Changed"/> subscriber in turn.</summary>
    internal void RaiseChanged() =>
        EventRaise.Isolated(this.Changed, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.Changed)));
}
