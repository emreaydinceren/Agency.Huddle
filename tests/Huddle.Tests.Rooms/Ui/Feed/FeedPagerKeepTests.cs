using Agency.Huddle.App.Components.Feed;
using Agency.Huddle.App.Feed;

namespace Agency.Huddle.Tests.Ui;

/// <summary>The pager keeps a row the Human decided in the Needs you list, and still drops every other row that leaves the query (Feed spec 6.9).</summary>
public sealed class FeedPagerKeepTests
{
    private static FeedPager NeedsYouPager(FeedPanelHost host)
    {
        FeedPager pager = new(host.Store, 10) { Category = FeedCategory.NeedsYou };
        pager.Load();
        return pager;
    }

    /// <summary>A kept row that resolved is reported as changed, stays in the items, and is reported exactly once.</summary>
    [Fact]
    public void RefreshInPlace_KeptRowResolved_IsChangedOnce_AndStays()
    {
        using FeedPanelHost host = new();
        FeedItem ask = host.PostNeedsYou(1);
        _ = host.PostNeedsYou(0);
        FeedPager pager = NeedsYouPager(host);
        pager.Keep(ask.Id);
        host.Resolve(ask);

        FeedRefresh first = pager.RefreshInPlace();
        FeedRefresh second = pager.RefreshInPlace();

        FeedItem changed = Assert.Single(first.Changed);
        Assert.Equal(ask.Id, changed.Id);
        Assert.NotNull(changed.ResolvedAt);
        Assert.Empty(first.Removed);
        Assert.Same(FeedRefresh.None, second);
        Assert.Contains(pager.Items, item => item.Id == ask.Id && item.ResolvedAt is not null);
        Assert.Equal(2, pager.Items.Count);
    }

    /// <summary>A row resolved elsewhere still leaves, even while another row of the list is kept.</summary>
    [Fact]
    public void RefreshInPlace_RowResolvedElsewhere_LeavesWhileAnotherIsKept()
    {
        using FeedPanelHost host = new();
        FeedItem decided = host.PostNeedsYou(2);
        FeedItem elsewhere = host.PostNeedsYou(1);
        FeedPager pager = NeedsYouPager(host);
        pager.Keep(decided.Id);
        host.Resolve(decided);
        host.Resolve(elsewhere);

        FeedRefresh refresh = pager.RefreshInPlace();

        Assert.Equal([elsewhere.Id], refresh.Removed);
        Assert.Equal([decided.Id], refresh.Changed.Select(static item => item.Id));
        Assert.Equal([decided.Id], pager.Items.Select(static item => item.Id));
    }

    /// <summary>A kept row whose stored row is deleted leaves the list like any other.</summary>
    [Fact]
    public void RefreshInPlace_KeptRowDeleted_Leaves()
    {
        using FeedPanelHost host = new();
        FeedItem ask = host.PostNeedsYou(1);
        FeedPager pager = NeedsYouPager(host);
        pager.Keep(ask.Id);
        host.Resolve(ask);
        host.Dismiss(ask);
        _ = pager.RefreshInPlace();
        Assert.Single(pager.Items);

        Assert.Equal(1, host.Store.DeleteExpired(FeedTestData.Now.AddDays(1), null));
        FeedRefresh refresh = pager.RefreshInPlace();

        Assert.Equal([ask.Id], refresh.Removed);
        Assert.Empty(pager.Items);
    }

    /// <summary>A fresh load forgets what was kept, so a row kept before the load leaves when it resolves afterwards, as any other row does.</summary>
    [Fact]
    public void Load_ForgetsKeptRows()
    {
        using FeedPanelHost host = new();
        FeedItem ask = host.PostNeedsYou(1);
        _ = host.PostNeedsYou(0);
        FeedPager pager = NeedsYouPager(host);
        pager.Keep(ask.Id);
        pager.Load();
        host.Resolve(ask);

        FeedRefresh refresh = pager.RefreshInPlace();

        Assert.Equal([ask.Id], refresh.Removed);
        Assert.DoesNotContain(pager.Items, item => item.Id == ask.Id);
        Assert.Single(pager.Items);
    }

    /// <summary>A row that was resolved and kept is not shown again by a fresh load.</summary>
    [Fact]
    public void Load_AfterAKeptRowResolved_DropsIt()
    {
        using FeedPanelHost host = new();
        FeedItem ask = host.PostNeedsYou(1);
        _ = host.PostNeedsYou(0);
        FeedPager pager = NeedsYouPager(host);
        pager.Keep(ask.Id);
        host.Resolve(ask);
        _ = pager.RefreshInPlace();
        pager.Load();

        Assert.DoesNotContain(pager.Items, item => item.Id == ask.Id);
        Assert.Single(pager.Items);
    }

    /// <summary>A row that was never kept leaves when it resolves, as before.</summary>
    [Fact]
    public void RefreshInPlace_RowNotKept_LeavesWhenResolved()
    {
        using FeedPanelHost host = new();
        FeedItem ask = host.PostNeedsYou(1);
        FeedPager pager = NeedsYouPager(host);
        host.Resolve(ask);

        FeedRefresh refresh = pager.RefreshInPlace();

        Assert.Equal([ask.Id], refresh.Removed);
        Assert.Empty(refresh.Changed);
        Assert.Empty(pager.Items);
    }
}
