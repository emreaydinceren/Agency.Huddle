using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.DocHistory;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Feed;
using Agency.Huddle.Tests.Teams;
using static Agency.Huddle.Tests.DocHistory.DocHistoryTestPaths;

namespace Agency.Huddle.Tests.DocHistory;

/// <summary>What <see cref="DocHistoryStore"/> tells the Feed when an entry is appended (Feed spec §6.5.4).</summary>
public sealed class DocHistoryStoreFeedTests
{
    /// <summary>An Agent entry posts document-changed with the file path as target, the entry's kind and its summary.</summary>
    [Fact]
    public void Append_AgentEntry_PostsDocumentChanged()
    {
        using TempDataDir dataDir = new();
        RecordingFeedPublisher feed = new();
        DocHistoryStore store = new(dataDir.Options(), NullLogger<DocHistoryStore>.Instance, feed);
        App.Library.LibraryPath file = Document("Research/findings.md");

        store.Append(file, At(9, 12, "Miriam", DocChangeKind.Reviewed, "Checked the citations"));

        FeedMessage post = Assert.Single(feed.Posts);
        Assert.Equal(FeedSourceType.DocumentChanged, post.SourceType);
        Assert.False(post.Notify);
        Assert.Equal(file.FullPath, post.TargetKey);
        Assert.Equal(new FeedActor(FeedActorKind.Agent, "Miriam"), post.Actor);
        DocumentChangedPayload payload = Assert.IsType<DocumentChangedPayload>(post.Payload);
        Assert.Equal(("reviewed", "Checked the citations", "Research/findings.md"), (payload.Kind, payload.Summary, payload.RelativePath));
    }

    /// <summary>Posts one Agent entry for a document at <paramref name="relativeToData"/> and returns the scope of the item.</summary>
    private static (string Actual, string Expected) ScopeOfPost(string relativeToData, Func<FeedScopes, string> expected)
    {
        using TempDataDir dataDir = new();
        IOptions<TeamOptions> options = dataDir.Options();
        FeedScopes scopes = new(new ScopeIdStore(options));
        FakeTeamCatalog catalog = new() { Teams = [new TeamSummary("Alpha", ["Launch"], [], true)] };
        RecordingFeedPublisher feed = new();
        DocHistoryStore store = new(options, NullLogger<DocHistoryStore>.Instance, feed, scopes, catalog);
        string full = Path.Combine(dataDir.Path, relativeToData.Replace('/', Path.DirectorySeparatorChar));
        App.Library.LibraryPath file = new(Vault, relativeToData, full, App.Library.LibraryNodeRole.File);

        store.Append(file, At(9, 12, "Miriam", DocChangeKind.Edited, "Changed"));

        return (Assert.Single(feed.Posts).Scope, expected(scopes));
    }

    /// <summary>A note in a Project's folder goes to that Project's scope.</summary>
    [Fact]
    public void Append_NoteInProjectFolder_PostsProjectScope()
    {
        (string actual, string expected) = ScopeOfPost("Teams/Alpha/Launch/plan.md", s => s.KeyOf("Alpha", "Launch"));

        Assert.Equal(expected, actual);
    }

    /// <summary>A note in a Team's folder goes to the Team's scope.</summary>
    [Fact]
    public void Append_NoteInTeamFolder_PostsTeamScope()
    {
        (string actual, string expected) = ScopeOfPost("Teams/Alpha/plan.md", s => s.KeyOf("Alpha", null));

        Assert.Equal(expected, actual);
    }

    /// <summary>A subfolder that is not one of the Team's Projects leaves the note with the Team.</summary>
    [Fact]
    public void Append_SubfolderThatIsNotAProject_PostsTeamScope()
    {
        (string actual, string expected) = ScopeOfPost("Teams/Alpha/Notes/plan.md", s => s.KeyOf("Alpha", null));

        Assert.Equal(expected, actual);
    }

    /// <summary>A note outside the Teams folder is global.</summary>
    [Fact]
    public void Append_NoteOutsideTeams_PostsGlobal()
    {
        (string actual, _) = ScopeOfPost("Vault/plan.md", _ => NeedsYouCaps.GlobalKey);

        Assert.Equal(NeedsYouCaps.GlobalKey, actual);
    }

    /// <summary>A file directly in the Teams folder is not a Team's, so it is global and mints no Team.</summary>
    [Fact]
    public void Append_FileAtTeamsRoot_PostsGlobal()
    {
        (string actual, _) = ScopeOfPost("Teams/README.md", _ => NeedsYouCaps.GlobalKey);

        Assert.Equal(NeedsYouCaps.GlobalKey, actual);
    }

    /// <summary>A folder under the Teams folder that is not a Team leaves the note global.</summary>
    [Fact]
    public void Append_FolderThatIsNotATeam_PostsGlobal()
    {
        (string actual, _) = ScopeOfPost("Teams/Stray/plan.md", _ => NeedsYouCaps.GlobalKey);

        Assert.Equal(NeedsYouCaps.GlobalKey, actual);
    }

    /// <summary>The Human's own entries are not posted: one editing session would be dozens of items.</summary>
    [Fact]
    public void Append_HumanEntry_PostsNothing()
    {
        using TempDataDir dataDir = new();
        RecordingFeedPublisher feed = new();
        DocHistoryStore store = new(dataDir.Options(), NullLogger<DocHistoryStore>.Instance, feed);

        store.Append(Document("findings.md"), At(11, 2, "Emre", DocChangeKind.Edited, actorKind: DocActorKind.Human));

        Assert.Empty(feed.Posts);
    }
}
