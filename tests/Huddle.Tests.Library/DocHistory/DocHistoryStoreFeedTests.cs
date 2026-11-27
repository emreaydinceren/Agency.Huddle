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

    private const string Followed = "---\nfeed: true\n---\nBody\n";

    /// <summary>Writes <paramref name="text"/> to <paramref name="relativeToData"/> (when not null), appends <paramref name="entry"/> and returns what was posted.</summary>
    private static (IReadOnlyList<FeedMessage> Posts, string ProjectScope) AppendTo(string relativeToData, string? text, DocHistoryEntry entry)
    {
        using TempDataDir dataDir = new();
        IOptions<TeamOptions> options = dataDir.Options();
        FeedScopes scopes = new(new ScopeIdStore(options));
        FakeTeamCatalog catalog = new() { Teams = [new TeamSummary("Alpha", ["Launch"], [], true)] };
        RecordingFeedPublisher feed = new();
        DocHistoryStore store = new(options, NullLogger<DocHistoryStore>.Instance, feed, scopes, catalog);
        string full = Path.Combine(dataDir.Path, relativeToData.Replace('/', Path.DirectorySeparatorChar));
        if (text is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(full) ?? dataDir.Path);
            File.WriteAllText(full, text);
        }

        store.Append(new App.Library.LibraryPath(Vault, relativeToData, full, App.Library.LibraryNodeRole.File), entry);

        return ([.. feed.Posts], scopes.KeyOf("Alpha", "Launch"));
    }

    /// <summary>An Agent's change to a note whose front matter says feed: true posts note-changed, in the note's Project scope, and no document-changed.</summary>
    [Fact]
    public void Append_FollowedNote_PostsNoteChangedNotDocumentChanged()
    {
        (IReadOnlyList<FeedMessage> posts, string projectScope) = AppendTo("Teams/Alpha/Launch/plan.md", Followed, At(9, 12, "Nova", DocChangeKind.Edited, "Time confirmed"));

        FeedMessage post = Assert.Single(posts);
        Assert.Equal(FeedSourceType.NoteChanged, post.SourceType);
        Assert.False(post.Notify);
        Assert.Equal(new FeedActor(FeedActorKind.Agent, "Nova"), post.Actor);
        Assert.NotEqual(NeedsYouCaps.GlobalKey, post.Scope);
        Assert.Equal(projectScope, post.Scope);
        NoteChangedPayload payload = Assert.IsType<NoteChangedPayload>(post.Payload);
        Assert.Equal(("edited", "Time confirmed", "Teams/Alpha/Launch/plan.md"), (payload.Kind, payload.Summary, payload.RelativePath));
    }

    /// <summary>The Human's change to a followed note posts nothing.</summary>
    [Fact]
    public void Append_FollowedNoteByHuman_PostsNothing()
    {
        (IReadOnlyList<FeedMessage> posts, _) = AppendTo("plan.md", Followed, At(9, 12, "Emre", DocChangeKind.Edited, actorKind: DocActorKind.Human));

        Assert.Empty(posts);
    }

    /// <summary>A Helper's write to a followed note posts as Huddle under the Helper's name, like a document change.</summary>
    [Fact]
    public void Append_FollowedNoteByHelper_PostsAsHuddle()
    {
        (IReadOnlyList<FeedMessage> posts, _) = AppendTo("plan.md", Followed, At(9, 12, "Team Memory", DocChangeKind.Edited, actorKind: DocActorKind.Helper));

        FeedMessage post = Assert.Single(posts);
        Assert.Equal(FeedSourceType.NoteChanged, post.SourceType);
        Assert.Equal(new FeedActor(FeedActorKind.Huddle, "Team Memory"), post.Actor);
    }

    /// <summary>A note with feed: false is an ordinary document change.</summary>
    [Fact]
    public void Append_FeedFalse_PostsDocumentChanged()
    {
        (IReadOnlyList<FeedMessage> posts, _) = AppendTo("plan.md", "---\nfeed: false\n---\nBody\n", At(9, 12, "Nova", DocChangeKind.Edited, "x"));

        Assert.Equal(FeedSourceType.DocumentChanged, Assert.Single(posts).SourceType);
    }

    /// <summary>A note with no front matter, or no file at all, is an ordinary document change.</summary>
    [Theory]
    [InlineData("Just text\n")]
    [InlineData(null)]
    public void Append_NoFrontMatter_PostsDocumentChanged(string? text)
    {
        (IReadOnlyList<FeedMessage> posts, _) = AppendTo("plan.md", text, At(9, 12, "Nova", DocChangeKind.Edited, "x"));

        Assert.Equal(FeedSourceType.DocumentChanged, Assert.Single(posts).SourceType);
    }

    /// <summary>A followed note that is not Markdown stays a document change.</summary>
    [Fact]
    public void Append_FollowedNonMarkdown_PostsDocumentChanged()
    {
        (IReadOnlyList<FeedMessage> posts, _) = AppendTo("plan.txt", Followed, At(9, 12, "Nova", DocChangeKind.Edited, "x"));

        Assert.Equal(FeedSourceType.DocumentChanged, Assert.Single(posts).SourceType);
    }

    /// <summary>The entry's sources go on the item, at most five, and only the ones safe to link.</summary>
    [Fact]
    public void Append_FollowedNote_CarriesSources()
    {
        DocHistoryEntry entry = At(9, 12, "Nova", DocChangeKind.Edited, "Time confirmed") with
        {
            Sources =
            [
                new DocHistorySource("teacher's email", "https://example.com/mail/1"),
                new DocHistorySource("bad", "javascript:alert(1)"),
                new DocHistorySource("two", "https://example.com/2"),
                new DocHistorySource("three", "https://example.com/3"),
                new DocHistorySource("four", "https://example.com/4"),
                new DocHistorySource("five", "https://example.com/5"),
                new DocHistorySource("six", "https://example.com/6"),
            ],
        };

        (IReadOnlyList<FeedMessage> posts, _) = AppendTo("plan.md", Followed, entry);

        NoteChangedPayload payload = Assert.IsType<NoteChangedPayload>(Assert.Single(posts).Payload);
        Assert.Equal(["teacher's email", "two", "three", "four", "five"], payload.Sources.Select(source => source.Label));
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
