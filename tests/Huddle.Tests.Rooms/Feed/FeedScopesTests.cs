using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.Tests.Feed;

/// <summary>Pins <see cref="FeedScopes"/>: the scope keys a Team or Project filter reads, and the one key a producer posts under.</summary>
public sealed class FeedScopesTests
{
    /// <summary>A Team's keys are its own and one per Project.</summary>
    [Fact]
    public void ForTeam_IncludesItsProjects()
    {
        using TempDataDir dir = new();
        ScopeIdStore ids = new(dir.Options());
        FeedScopes scopes = new(ids);
        string teamKey = scopes.KeyOf("Growth", null);
        string alpha = scopes.KeyOf("Growth", "Alpha");
        string beta = scopes.KeyOf("Growth", "Beta");
        _ = scopes.KeyOf("Sales", "Other");

        IReadOnlyList<string> keys = scopes.ForTeam("growth");

        Assert.Equal(teamKey, keys[0]);
        Assert.Equal(new[] { teamKey, alpha, beta }.Order(StringComparer.Ordinal), keys.Order(StringComparer.Ordinal));
        Assert.Equal([alpha], scopes.ForProject("Growth", "Alpha"));
    }

    /// <summary>A Team nothing has keyed by yields no keys, and asking mints nothing.</summary>
    [Fact]
    public void ForTeam_UnknownTeam_IsEmptyAndMintsNothing()
    {
        using TempDataDir dir = new();
        ScopeIdStore ids = new(dir.Options());
        FeedScopes scopes = new(ids);

        Assert.Empty(scopes.ForTeam("Nowhere"));
        Assert.Empty(scopes.ForProject("Nowhere", "Nothing"));
        Assert.Null(ids.FindTeamId("Nowhere"));
    }

    /// <summary>A Team renamed after its keys were minted keeps them, asked by the old or the new name.</summary>
    [Fact]
    public void ForTeam_RenamedTeam_KeepsKeys()
    {
        using TempDataDir dir = new();
        ScopeIdStore ids = new(dir.Options());
        TeamRenameStore journal = new(dir.Options());
        FeedScopes scopes = new(ids, journal);
        _ = scopes.KeyOf("Marketing", "Launch");
        IReadOnlyList<string> before = scopes.ForTeam("Marketing");
        journal.Complete(journal.Begin(TeamRenameKind.Team, "Marketing", "Marketing", "Growth"));
        ids.RenameTeam("Marketing", "Growth");

        Assert.Equal(2, before.Count);
        Assert.Equal(before, scopes.ForTeam("Marketing"));
        Assert.Equal(before, scopes.ForTeam("Growth"));
    }

    /// <summary>A Project renamed after its key was minted keeps the key: the old name resolves to it for KeyOf and ForProject.</summary>
    [Fact]
    public void KeyOf_RenamedProject_ResolvesOldNameToSameKey()
    {
        using TempDataDir dir = new();
        ScopeIdStore ids = new(dir.Options());
        TeamRenameStore journal = new(dir.Options());
        FeedScopes scopes = new(ids, journal);
        string key = scopes.KeyOf("Growth", "Launch");
        journal.Complete(journal.Begin(TeamRenameKind.Project, "Growth", "Launch", "Relaunch"));
        ids.RenameProject("Growth", "Launch", "Relaunch");

        Assert.Equal(key, scopes.KeyOf("Growth", "Launch"));
        Assert.Equal(key, scopes.KeyOf("Growth", "Relaunch"));
        Assert.Equal([key], scopes.ForProject("Growth", "Launch"));
        Assert.Equal([key], scopes.ForProject("Growth", "Relaunch"));
    }

    /// <summary>A view's own key is the Team's or Project's key once it has one, the same key KeyOf minted, and null (nothing minted) before.</summary>
    [Fact]
    public void TeamKeyOf_ProjectKeyOf_ReturnMintedKeysAndNeverMint()
    {
        using TempDataDir dir = new();
        ScopeIdStore ids = new(dir.Options());
        FeedScopes scopes = new(ids);

        Assert.Null(scopes.TeamKeyOf("Growth"));
        Assert.Null(scopes.ProjectKeyOf("Growth", "Launch"));
        Assert.Null(ids.FindTeamId("Growth"));
        string projectKey = scopes.KeyOf("Growth", "Launch");
        string teamKey = scopes.KeyOf("Growth", null);

        Assert.Equal(teamKey, scopes.TeamKeyOf("Growth"));
        Assert.Equal(projectKey, scopes.ProjectKeyOf("Growth", "Launch"));
        Assert.Null(scopes.ProjectKeyOf("Growth", "Other"));
    }

    /// <summary>A blank Team is the global scope, whatever the Project.</summary>
    [Fact]
    public void KeyOf_BlankTeam_IsGlobal()
    {
        using TempDataDir dir = new();
        FeedScopes scopes = new(new ScopeIdStore(dir.Options()));

        Assert.Equal("global", scopes.KeyOf(null, "Alpha"));
        Assert.Equal("global", scopes.KeyOf("  ", null));
    }
}
