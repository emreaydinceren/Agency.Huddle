using Agency.Huddle.App.Radar;
using Microsoft.Extensions.Time.Testing;

namespace Agency.Huddle.Tests.Radar;

/// <summary>Pins <see cref="RadarStore"/> on a real <c>team.db</c> (Feed spec §6.15).</summary>
public sealed class RadarStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);

    private static (RadarStore Store, RadarEvents Events, FakeTimeProvider Clock) NewStore(TempDataDir dir)
    {
        FakeTimeProvider clock = new(Now);
        clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        RadarEvents events = new();
        return (new RadarStore(dir.Options(), events, clock), events, clock);
    }

    /// <summary>Open lists the dated items soonest first, then the heads-ups newest first.</summary>
    [Fact]
    public void Open_DatedSoonestFirst_ThenHeadsUpsNewestFirst()
    {
        using TempDataDir dir = new();
        (RadarStore store, _, _) = NewStore(dir);
        RadarItem later = store.Add("global", null, null, "Later", null, new DateOnly(2026, 12, 10), "Keeper");
        RadarItem olderNews = store.Add("global", null, null, "Older news", null, null, "Keeper");
        RadarItem sooner = store.Add("global", null, null, "Sooner", null, new DateOnly(2026, 11, 28), "Keeper");
        RadarItem newerNews = store.Add("global", null, null, "Newer news", null, null, "Keeper");

        Assert.Equal([sooner.Id, later.Id, newerNews.Id, olderNews.Id], store.Open(null).Select(static item => item.Id));
    }

    /// <summary>A dated item shows on its own day and leaves once that day has passed; a heads-up stays.</summary>
    [Fact]
    public void Open_DatedItem_LeavesAfterItsDay()
    {
        using TempDataDir dir = new();
        (RadarStore store, _, FakeTimeProvider clock) = NewStore(dir);
        RadarItem today = store.Add("global", null, null, "Today", null, new DateOnly(2026, 11, 27), "Keeper");
        RadarItem news = store.Add("global", null, null, "News", null, null, "Keeper");

        Assert.Equal([today.Id, news.Id], store.Open(null).Select(static item => item.Id));

        clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal([news.Id], store.Open(null).Select(static item => item.Id));
    }

    /// <summary>Dismiss hides an item; an Agent's update shows it again with the new text; close hides it for good, and a closed item cannot be updated.</summary>
    [Fact]
    public void DismissUpdateClose_ChangeWhatShows()
    {
        using TempDataDir dir = new();
        (RadarStore store, _, _) = NewStore(dir);
        RadarItem item = store.Add("global", null, null, "Exam", null, new DateOnly(2026, 12, 3), "Keeper");

        Assert.True(store.Dismiss(item.Id));
        Assert.Empty(store.Open(null));

        Assert.True(store.Update(item.Id, "Exam moved", "Room 4", new DateOnly(2026, 12, 4), "Scout"));
        RadarItem shown = Assert.Single(store.Open(null));
        Assert.Equal(("Exam moved", "Room 4", new DateOnly(2026, 12, 4), "Scout", (DateTimeOffset?)null), (shown.Title, shown.Detail, shown.On, shown.UpdatedBy, shown.DismissedAt));

        Assert.True(store.Close(item.Id, "Keeper"));
        Assert.Empty(store.Open(null));
        Assert.False(store.Update(item.Id, "Again", null, null, "Keeper"));
        Assert.False(store.Close(item.Id, "Keeper"));
        Assert.NotNull(store.Find(item.Id)?.ClosedAt);
    }

    /// <summary>Open with scopes reads only items stored under them, and an empty list reads none.</summary>
    [Fact]
    public void Open_Scopes_FilterByKey()
    {
        using TempDataDir dir = new();
        (RadarStore store, _, _) = NewStore(dir);
        RadarItem team = store.Add("team:1", "Growth", null, "Team", null, null, "Keeper");
        _ = store.Add("team:2", "Platform", null, "Other", null, null, "Keeper");
        _ = store.Add("global", null, null, "Mine", null, null, "Keeper");

        Assert.Equal([team.Id], store.Open(["team:1"]).Select(static item => item.Id));
        Assert.Empty(store.Open([]));
        Assert.Equal(3, store.Open(null).Count);
    }

    /// <summary>Every write that changes a row raises <see cref="RadarEvents.Changed"/> once; a write that changes nothing raises nothing.</summary>
    [Fact]
    public void Writes_RaiseChanged_OnlyWhenARowChanged()
    {
        using TempDataDir dir = new();
        (RadarStore store, RadarEvents events, _) = NewStore(dir);
        int raised = 0;
        events.Changed += () => raised++;

        RadarItem item = store.Add("global", null, null, "News", null, null, "Keeper");
        _ = store.Dismiss(item.Id);
        _ = store.Dismiss(item.Id);
        _ = store.Close(item.Id, "Keeper");
        _ = store.Close(item.Id, "Keeper");

        Assert.Equal(3, raised);
    }
}
