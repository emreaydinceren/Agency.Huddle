using Agency.Huddle.App.Components.Feed;
using Agency.Huddle.App.Feed;

namespace Agency.Huddle.Tests.Ui;

/// <summary>A dismissed item leaves every list but the Feed Tab's Needs you, where a dismissed ask keeps waiting until it is settled (Feed spec 6.9).</summary>
public sealed class FeedPagerDismissTests
{
    private static FeedPager Pager(FeedPanelHost host, FeedCategory category, bool hideDismissed = false)
    {
        FeedPager pager = new(host.Store, 10, hideDismissed) { Category = category };
        pager.Load();
        return pager;
    }

    /// <summary>A dismissed Activity item drawn in All is removed in place, and a fresh load leaves it out while its neighbour stays.</summary>
    [Fact]
    public void All_DismissedActivity_IsRemovedInPlace_AndLeftOutOfALoad()
    {
        using FeedPanelHost host = new();
        FeedItem kept = host.PostTaskCreated(2);
        FeedItem gone = host.PostTaskCreated(1);
        FeedPager pager = Pager(host, FeedCategory.All);
        host.Dismiss(gone);

        FeedRefresh refresh = pager.RefreshInPlace();
        FeedPager fresh = Pager(host, FeedCategory.All);

        Assert.Equal([gone.Id], refresh.Removed);
        Assert.Equal([kept.Id], pager.Items.Select(static item => item.Id));
        Assert.Equal([kept.Id], fresh.Items.Select(static item => item.Id));
    }

    /// <summary>A dismissed ask leaves All but stays in the Tab's Needs you, and both counts say so.</summary>
    [Fact]
    public void DismissedAsk_LeavesAll_StaysInTheTabsNeedsYou()
    {
        using FeedPanelHost host = new();
        FeedItem ask = host.PostNeedsYou(1);
        host.Dismiss(ask);

        FeedPager all = Pager(host, FeedCategory.All);
        FeedPager needsYou = Pager(host, FeedCategory.NeedsYou);
        FeedCounts counts = host.Store.Counts(null, null);

        Assert.Empty(all.Items);
        Assert.Equal([ask.Id], needsYou.Items.Select(static item => item.Id));
        Assert.Equal(0, counts.All);
        Assert.Equal(1, counts.NeedsYou);
    }

    /// <summary>A category segment leaves a dismissed item out of its list and its count too, as All does.</summary>
    [Fact]
    public void Category_DismissedItem_LeftOutOfListAndCount()
    {
        using FeedPanelHost host = new();
        FeedItem kept = host.PostTaskCreated(2);
        FeedItem gone = host.PostTaskCreated(1);
        host.Dismiss(gone);

        FeedPager tasks = Pager(host, FeedCategory.Tasks);

        Assert.Equal([kept.Id], tasks.Items.Select(static item => item.Id));
        Assert.Equal(1, host.Store.Counts(null, null).Tasks);
    }
}
