using Agency.Huddle.App.References;
using Agency.Huddle.App.Sidebar;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Agents;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.Tests.References;

/// <summary>#748: a Library file reference is stored relative to the data folder, so a copied or moved data folder keeps it; an older absolute key still reads.</summary>
public sealed class LibraryReferenceKeysTests
{
    private static string Data => Path.GetFullPath(Path.Combine(Path.GetTempPath(), "huddle-keys-data"));

    private static string WriteFile(string dataDir, params string[] segments)
    {
        string path = Path.Combine([dataDir, .. segments]);
        Directory.CreateDirectory(Path.Combine([dataDir, .. segments[..^1]]));
        File.WriteAllText(path, "x");
        return path;
    }

    /// <summary>A file inside the data folder is stored below it with <c>/</c> separators.</summary>
    [Fact]
    public void ToStoredKey_InsideDataFolder_IsRelativeWithSlashes()
    {
        string path = Path.Combine(Data, "Teams", "Platform", "Architecture.md");

        Assert.Equal("Teams/Platform/Architecture.md", LibraryReferenceKeys.ToStoredKey(path, Data));
    }

    /// <summary>A file outside the data folder, or only sharing its name as a prefix, keeps its absolute path.</summary>
    [Fact]
    public void ToStoredKey_OutsideDataFolder_StaysAbsolute()
    {
        string outside = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "elsewhere", "notes.md"));
        string sibling = Data + "-copy" + Path.DirectorySeparatorChar + "notes.md";

        Assert.Equal(outside, LibraryReferenceKeys.ToStoredKey(outside, Data));
        Assert.Equal(sibling, LibraryReferenceKeys.ToStoredKey(sibling, Data));
    }

    /// <summary>A stored key turns back into the absolute path under the data folder it is read with.</summary>
    [Fact]
    public void ToAbsolutePath_RelativeKey_CombinesWithTheGivenDataFolder()
    {
        string path = Path.Combine(Data, "Teams", "Platform", "Architecture.md");
        string key = LibraryReferenceKeys.ToStoredKey(path, Data);

        Assert.Equal(path, LibraryReferenceKeys.ToAbsolutePath(key, Data));
        Assert.Equal(Path.Combine(Path.GetTempPath(), "other-root", "Teams", "Platform", "Architecture.md"), LibraryReferenceKeys.ToAbsolutePath(key, Path.Combine(Path.GetTempPath(), "other-root")));
    }

    /// <summary>An absolute key (the older form, or a file outside the data folder) is returned as it is.</summary>
    [Fact]
    public void ToAbsolutePath_AbsoluteKey_IsUnchanged()
    {
        string outside = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "elsewhere", "notes.md"));

        Assert.Equal(outside, LibraryReferenceKeys.ToAbsolutePath(outside, Data));
        Assert.Equal(@"C:\Docs\a.md", LibraryReferenceKeys.ToAbsolutePath(@"C:\Docs\a.md", Data));
    }

    /// <summary>The snapshot stores a Library file inside the data folder in its relative form.</summary>
    [Fact]
    public async Task Snapshot_LibraryFileInsideDataFolder_StoresRelativeKey()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using ReferenceFixture fixture = await ReferenceFixture.BuildAsync(ct);
        string path = WriteFile(fixture.DataDir, "Teams", "Platform", "plan.md");

        IReadOnlyList<MessageReference>? stored = await fixture.Snapshotter().SnapshotAsync($"see `{path}`", ct);

        MessageReference reference = Assert.Single(stored ?? []);
        Assert.Equal(ReferenceKind.LibraryFile, reference.Kind);
        Assert.Equal("Teams/Platform/plan.md", reference.Key);
        Assert.Equal("plan.md", reference.Label);
    }

    /// <summary>The move scenario: a key written under one data folder still resolves, to the file's absolute path, when the folder was copied elsewhere.</summary>
    [Fact]
    public async Task Resolve_RelativeKeyAfterDataFolderMoved_ResolvesInTheNewFolder()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using ReferenceFixture before = await ReferenceFixture.BuildAsync(ct);
        using ReferenceFixture after = await ReferenceFixture.BuildAsync(ct);
        string written = WriteFile(before.DataDir, "Teams", "Platform", "plan.md");
        string moved = WriteFile(after.DataDir, "Teams", "Platform", "plan.md");
        IReadOnlyList<MessageReference>? stored = await before.Snapshotter().SnapshotAsync($"see `{written}`", ct);
        MessageReference reference = Assert.Single(stored ?? []);

        IReadOnlyList<ResolvedReference> result = await after.Resolver().ResolveAsync([new ReferenceCandidate(reference.Kind, reference.Key, 0)], ct);

        Assert.Equal([new ResolvedLibraryFile(moved, "plan.md")], result);
    }

    /// <summary>A reference stored in the older absolute form still resolves while the data folder has not moved.</summary>
    [Fact]
    public async Task Resolve_OldAbsoluteKey_StillResolves()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using ReferenceFixture fixture = await ReferenceFixture.BuildAsync(ct);
        string path = WriteFile(fixture.DataDir, "Teams", "Platform", "plan.md");

        IReadOnlyList<ResolvedReference> result = await fixture.Resolver().ResolveAsync([new ReferenceCandidate(ReferenceKind.LibraryFile, path, 0)], ct);

        Assert.Equal([new ResolvedLibraryFile(path, "plan.md")], result);
    }

    /// <summary>A relative key under a renamed Team's old folder still follows the rename.</summary>
    [Fact]
    public async Task Resolve_RelativeKeyUnderRenamedTeam_FollowsTheRename()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using ReferenceFixture fixture = await ReferenceFixture.BuildAsync(ct);
        using TempDataDir typesDir = new();
        string present = WriteFile(fixture.DataDir, "Teams", "Growth", "plan.md");
        TeamRenameStore journal = new(fixture.Options);
        journal.Complete(journal.Begin(TeamRenameKind.Team, "Marketing", "Marketing", "Growth"));
        ReferenceResolver resolver = new(fixture.Tasks, fixture.Prefixes, fixture.Directory, fixture.Catalog, RoleFixtures.Types(typesDir), fixture.LibraryResolver, fixture.Options, journal);

        IReadOnlyList<ResolvedReference> result = await resolver.ResolveAsync([new ReferenceCandidate(ReferenceKind.LibraryFile, "Teams/Marketing/plan.md", 0)], ct);

        Assert.Equal([new ResolvedLibraryFile(present, "plan.md")], result);
    }

    /// <summary>"Documents in this Room" merges the old and new forms of one file and keys it by its absolute path, so the panel resolves it.</summary>
    [Fact]
    public void RoomMentions_OldAndNewForm_MergeIntoOneAbsoluteMention()
    {
        string absolute = Path.Combine(Data, "Teams", "Platform", "plan.md");
        MessageReference oldForm = new(ReferenceKind.LibraryFile, absolute, "plan.md");
        MessageReference newForm = new(ReferenceKind.LibraryFile, "Teams/Platform/plan.md", "plan.md");
        ChatMessage first = new("m1", DateTimeOffset.UnixEpoch, "u", "U", "a") { References = [oldForm] };
        ChatMessage second = new("m2", DateTimeOffset.UnixEpoch, "u", "U", "b") { References = [newForm] };

        IReadOnlyList<RoomMention> mentions = RoomMentions.Collect([first, second], ReferenceKind.LibraryFile, Data);

        RoomMention mention = Assert.Single(mentions);
        Assert.Equal(absolute, mention.Key);
        Assert.Equal(2, mention.Count);
    }
}
