using Agency.Huddle.App.Components.Feed;
using Agency.Huddle.App.Feed;
using Agency.Huddle.Tests.Feed;

namespace Agency.Huddle.Tests.Ui;

/// <summary>The pager's scope set decides which live items belong in the list (Feed scopes WP-1).</summary>
public sealed class FeedPagerScopeTests
{
    /// <summary>With a scope set, an item stored under a scope outside it does not match, and one inside it does.</summary>
    [Fact]
    public void Matches_ScopeOutsideSet_IsFalse()
    {
        using TempDataDir dir = new();
        FeedStore store = new(dir.Options());
        FeedPager pager = new(store, 10) { Scopes = new HashSet<string>(["team:a"], StringComparer.Ordinal) };
        FeedItem inside = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("A-1") with { Scope = "team:a" });
        FeedItem outside = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("B-1") with { Scope = "team:b" });

        Assert.True(pager.Matches(inside));
        Assert.False(pager.Matches(outside));
    }

    /// <summary>With a scope set the payload Team check is skipped, so a Team filter does not hide an item of the set.</summary>
    [Fact]
    public void Matches_ScopeSetAndTeam_SkipsPayloadTeamCheck()
    {
        using TempDataDir dir = new();
        FeedStore store = new(dir.Options());
        FeedPager pager = new(store, 10) { Team = "Sales", Scopes = new HashSet<string>(["team:a"], StringComparer.Ordinal) };
        FeedItem item = FeedTestSupport.Post(store, FeedTestSupport.TaskCreated("A-1", "Growth") with { Scope = "team:a" });

        Assert.True(pager.Matches(item));
    }
}
