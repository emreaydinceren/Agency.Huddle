using Agency.Huddle.App.SkillSources;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Agency.Huddle.Tests.SkillPacks.RegistryService;

/// <summary>Pins the retry timer of <see cref="SkillRegistry"/>: it is armed from a rebuild and from its own callback, so
/// <see cref="SkillRegistry.Dispose"/> may run beside either, and must leave no live timer behind.</summary>
public sealed class SkillRegistryRetryTests
{
    /// <summary>A Dispose that arrives while the retry callback is arming the next timer still disposes that timer. The
    /// clock starts the Dispose from inside <c>CreateTimer</c> and goes on only once that thread has finished or is
    /// blocked, so the interleaving is forced rather than hoped for.</summary>
    [Fact]
    public async Task Dispose_WhileTheRetryArmsTheNextTimer_LeavesNoTimerAlive()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = HostWithCatalog(out string catalog);
        HookedClock clock = new();
        using SkillRegistry registry = Registry(host, clock);
        using FileStream held = new(catalog, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        await registry.ReloadAsync(ct);
        TimerProbe armed = Assert.Single(clock.Timers);
        Thread disposing = new(registry.Dispose) { IsBackground = true };
        clock.CreatingTimer = () =>
        {
            clock.CreatingTimer = null;
            disposing.Start();
            Assert.True(SpinWait.SpinUntil(() => !disposing.IsAlive || (disposing.ThreadState & ThreadState.WaitSleepJoin) != 0, TimeSpan.FromSeconds(30)));
        };

        armed.Fire();

        Assert.True(disposing.Join(TimeSpan.FromSeconds(30)));
        Assert.Equal([true, true], clock.Timers.Select(static timer => timer.Disposed));
    }

    /// <summary>A retry callback that was already queued when the registry was disposed arms no new timer.</summary>
    [Fact]
    public async Task RetryCallback_AfterDispose_ArmsNoTimer()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using RegistryHost host = HostWithCatalog(out string catalog);
        HookedClock clock = new();
        using SkillRegistry registry = Registry(host, clock);
        using FileStream held = new(catalog, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        await registry.ReloadAsync(ct);
        TimerProbe armed = Assert.Single(clock.Timers);
        registry.Dispose();

        armed.Fire();

        Assert.Single(clock.Timers);
    }

    /// <summary>A host whose registry files list one downloaded Skill through one catalog.</summary>
    private static RegistryHost HostWithCatalog(out string catalog)
    {
        RegistryHost host = new();
        host.Source();
        string folder = host.CloneSkill("docx");
        host.SkillsMd(host.Catalog("tools", ["docx"], _ => folder));
        catalog = Path.Combine(host.Dir, "catalogs", "tools.skillcatalog.json");
        return host;
    }

    /// <summary>A registry over the host's stores on <paramref name="clock"/>.</summary>
    private static SkillRegistry Registry(RegistryHost host, TimeProvider clock)
    {
        return new SkillRegistry(host.Settings, host.Skills, host.Personas, host.Hidden, host.Roles, NullLogger<SkillRegistry>.Instance, clock);
    }

    /// <summary>A fake clock that records the timers made on it and can act just before one is made.</summary>
    private sealed class HookedClock : FakeTimeProvider
    {
        /// <summary>Starts far enough ahead that every file just written is quiet.</summary>
        public HookedClock()
            : base(DateTimeOffset.UtcNow.AddHours(1))
        {
        }

        /// <summary>Runs before a timer is made.</summary>
        public Action? CreatingTimer { get; set; }

        /// <summary>Every timer made, in order.</summary>
        public List<TimerProbe> Timers { get; } = [];

        /// <inheritdoc/>
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            this.CreatingTimer?.Invoke();
            TimerProbe timer = new(callback, state);
            this.Timers.Add(timer);
            return timer;
        }
    }

    /// <summary>A timer that fires only when the test says so, even after it was disposed, as a callback already queued
    /// on the thread pool does.</summary>
    private sealed class TimerProbe(TimerCallback callback, object? state) : ITimer
    {
        /// <summary>Whether the timer was disposed.</summary>
        public bool Disposed { get; private set; }

        /// <summary>Runs the callback on this thread.</summary>
        public void Fire() => callback(state);

        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period) => !this.Disposed;

        /// <inheritdoc/>
        public void Dispose() => this.Disposed = true;

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            this.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
