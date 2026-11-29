using System.Diagnostics;
using Agency.Huddle.App.Components.Shared.Dialogs;
using Agency.Huddle.App.Skills.Ui;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.Tests.SkillPacks.RegistryService;

namespace Agency.Huddle.Tests.SkillPacks.Removal;

/// <summary>Pins removing a Source, its catalogs and notes together (Skill Packs spec §6.12.3).</summary>
public sealed class RemoveSourceTests : IDisposable
{
    private readonly RemovalFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>The rows naming the Source and their in-folder files go, then the Source folder; the clone is untouched.</summary>
    [Fact]
    public async Task Remove_RowsFilesThenFolder_CloneUntouched()
    {
        await this.fixture.SeedAsync();
        string file = this.fixture.DocumentsFile;
        string clone = Path.Combine(this.fixture.Host.Clone, "skills", "docx", "SKILL.md");

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.Equal(new RemovalOutcome(true, "local/test removed. Downloaded Skills and Agents' copies stay."), outcome);
        Assert.False(File.Exists(file));
        Assert.False(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local")));
        Assert.True(File.Exists(clone));
        Assert.DoesNotContain("documents.skillcatalog.json", File.ReadAllText(this.fixture.SkillsMd), StringComparison.Ordinal); // contains-ok: the row's text must be gone
    }

    /// <summary>A catalog with no notes folder is still removed, and <c>hidden.json</c> stays as it was.</summary>
    [Fact]
    public async Task CatalogOnly_NoNotesFolder_IsRemoved()
    {
        string row = this.fixture.Host.Catalog("extra", ["alpha", "beta"]);
        this.fixture.Host.SkillsMd(row);
        await this.fixture.Host.ReadAsync();
        this.fixture.Host.Hidden.Hide("alpha");
        string hiddenBefore = File.ReadAllText(this.fixture.Host.Hidden.FilePath);

        SourceRemovalPlan plan = this.fixture.Remover.Plan("local/test");
        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.Null(plan.Folder);
        Assert.True(outcome.Ok);
        Assert.False(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")));
        Assert.DoesNotContain("extra.skillcatalog.json", File.ReadAllText(this.fixture.SkillsMd), StringComparison.Ordinal); // contains-ok: the row's text must be gone
        Assert.Equal(hiddenBefore, File.ReadAllText(this.fixture.Host.Hidden.FilePath));
        Assert.False(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources")));
    }

    /// <summary>Several catalogs of one Source all go in one removal; a downloaded Skill folder stays.</summary>
    [Fact]
    public async Task SeveralCatalogs_AllGo_DownloadsStay()
    {
        string first = this.fixture.Host.Catalog("extra", ["alpha"]);
        string second = this.fixture.Host.Catalog("second", ["beta"]);
        string downloaded = RegistryHost.Write(this.fixture.Host.Dir, "downloads/alpha/SKILL.md", "---\nname: alpha\ndescription: Does alpha things.\n---\nBody.\n");
        await this.fixture.SeedAsync(catalogs: [first, second]);

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.True(outcome.Ok);
        Assert.Empty(Directory.GetFiles(Path.Combine(this.fixture.Host.Dir, "catalogs")));
        Assert.True(File.Exists(downloaded));
        Assert.DoesNotContain(".skillcatalog.json", File.ReadAllText(this.fixture.SkillsMd), StringComparison.Ordinal); // contains-ok: every row's text must be gone
    }

    /// <summary>Nothing outside the Skill Sources folder (and Skills/.staging or .trash) is deleted by a removal.</summary>
    [Fact]
    public async Task Remove_DeletesNothingOutsideTheFolder()
    {
        await this.fixture.SeedAsync();
        IReadOnlySet<string> before = this.fixture.PathsOutsideTheFolder();

        _ = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.Subset(new HashSet<string>(this.fixture.PathsOutsideTheFolder(), StringComparer.OrdinalIgnoreCase), new HashSet<string>(before, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>A file listed in two rows loses both, so no row is left pointing at a deleted file.</summary>
    [Fact]
    public async Task SameFileListedTwice_BothRowsGo()
    {
        string row = this.fixture.Host.Catalog("extra", ["alpha"]);
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(row, row);
        await this.fixture.Host.ReadAsync();

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.True(outcome.Ok);
        Assert.DoesNotContain("extra.skillcatalog.json", File.ReadAllText(this.fixture.SkillsMd), StringComparison.Ordinal); // contains-ok: both rows' text must be gone
    }

    /// <summary>A catalog file outside the Skill Sources folder loses its row and stays on disk; the plan says so.</summary>
    [Fact]
    public async Task OutsideFile_RowGoes_FileStays_PlanSaysSo()
    {
        string outside = RegistryHost.Write(this.fixture.Host.Clone, "far.skillcatalog.json", """{ "schemaVersion": 1, "id": "far", "title": "Far", "source": "local/test", "skills": [] }""");
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(outside);
        await this.fixture.Host.ReadAsync();

        SourceRemovalPlan plan = this.fixture.Remover.Plan("local/test");
        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.False(Assert.Single(plan.Items).Inside);
        Assert.True(outcome.Ok);
        Assert.True(File.Exists(outside));
        Assert.DoesNotContain("far.skillcatalog.json", File.ReadAllText(this.fixture.SkillsMd), StringComparison.Ordinal); // contains-ok: the row's text must be gone
    }

    /// <summary>A Source id that breaks the rule but is named by a row loses that row and file; no folder is touched.</summary>
    [Fact]
    public async Task InvalidIdNamedByARow_RemovesRowAndFile_NoFolder()
    {
        string odd = RegistryHost.Write(this.fixture.Host.Dir, "catalogs/odd.skillcatalog.json", """{ "schemaVersion": 1, "id": "odd", "title": "odd title", "source": "..\\..", "skills": [] }""");
        await this.fixture.SeedAsync(catalogs: [odd]);

        SourceRemovalPlan plan = this.fixture.Remover.Plan("..\\..");
        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("..\\.."));

        Assert.Null(plan.Folder);
        Assert.True(outcome.Ok);
        Assert.False(File.Exists(odd));
        Assert.True(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test")));
        Assert.NotNull(this.fixture.Host.Registry.Current.Resolved.FindCatalog("documents"));
    }

    /// <summary>A file that cannot be deleted is named, with what to do; everything else is still removed.</summary>
    [Fact]
    public async Task FileLocked_NamesIt_RestIsRemoved()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Linux does not mandatory-lock files opened with FileShare.None.");
            return;
        }

        await this.fixture.SeedAsync();
        string file = this.fixture.DocumentsFile;
        RemovalOutcome outcome;
        using (FileStream locked = new(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));
        }

        Assert.Equal(new RemovalOutcome(false, $"local/test was removed from SKILLS.md, but Huddle could not delete {file}. Delete it yourself."), outcome);
        Assert.True(File.Exists(file));
        Assert.False(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local")));
    }

    /// <summary>A reparse point inside the Source folder is unlinked and its target kept.</summary>
    [Fact]
    public async Task RemoveSource_ReparsePointInside_IsUnlinkedTargetKept()
    {
        await this.fixture.SeedAsync();
        string target = Path.Combine(this.fixture.Host.Clone, "keep");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "precious.txt"), "keep me");
        string link = Path.Combine(this.fixture.Host.Dir, "sources", "local", "test", "link");
        CreateLink(link, target);

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.True(outcome.Ok);
        Assert.False(Directory.Exists(link));
        Assert.Equal("keep me", File.ReadAllText(Path.Combine(target, "precious.txt")));
    }

    /// <summary>A notes folder that appears after the confirm was drawn was not listed, so nothing is removed.</summary>
    [Fact]
    public async Task FolderAppearsAfterThePlan_NothingRemoved()
    {
        string row = this.fixture.Host.Catalog("extra", ["alpha"]);
        this.fixture.Host.SkillsMd(row);
        await this.fixture.Host.ReadAsync();
        SourceRemovalPlan confirmed = this.fixture.Remover.Plan("local/test");
        string notes = RegistryHost.Write(this.fixture.Host.Dir, "sources/local/test/NOTES.md", "Kept.");

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(confirmed);

        Assert.Equal(new RemovalOutcome(false, "local/test changed while you were deciding, so nothing was removed. Choose Remove again to see what it deletes now."), outcome);
        Assert.True(File.Exists(notes));
        Assert.True(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")));
    }

    /// <summary>A Source id that resolves outside <c>sources/</c> is refused and nothing is deleted.</summary>
    [Fact]
    public async Task RemoveSource_IdResolvesOutside_Refused()
    {
        await this.fixture.SeedAsync();
        string md = File.ReadAllText(this.fixture.SkillsMd);

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("..\\.."));

        Assert.Equal(new RemovalOutcome(false, SkillSourcesRemover.OutsideSourcesRefusal), outcome);
        Assert.Equal("That Source is not in the Skill Sources folder, so Huddle did not touch it.", outcome.Message);
        Assert.Equal(md, File.ReadAllText(this.fixture.SkillsMd));
        Assert.True(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test")));
    }

    /// <summary>A failure in step 1 (SKILLS.md cannot be written) removes nothing at all.</summary>
    [Fact]
    public async Task StepOneFails_RemovesNothing()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("A read-only file still accepts the write when the process may override it (root on a Linux runner); Windows enforces the attribute.");
            return;
        }

        await this.fixture.SeedAsync();
        File.SetAttributes(this.fixture.SkillsMd, FileAttributes.ReadOnly);
        try
        {
            RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

            Assert.Equal(new RemovalOutcome(false, "SKILLS.md could not be changed, so nothing was removed. Try again."), outcome);
            Assert.True(File.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test", "NOTES.md")));
            Assert.True(File.Exists(this.fixture.DocumentsFile));
        }
        finally
        {
            File.SetAttributes(this.fixture.SkillsMd, FileAttributes.Normal);
        }
    }

    /// <summary>A notes folder that cannot be deleted (a file in it is open) is named, with what to do, after the rows are
    /// gone.</summary>
    [Fact]
    public async Task NotesLocked_NamesTheFolder()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Linux does not mandatory-lock files opened with FileShare.None.");
            return;
        }

        await this.fixture.SeedAsync();
        string notes = Path.Combine(this.fixture.Host.Dir, "sources", "local", "test", "NOTES.md");
        RemovalOutcome outcome;
        using (FileStream locked = new(notes, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));
        }

        string folder = Path.Combine(this.fixture.Host.Dir, "sources", "local", "test");
        Assert.Equal(new RemovalOutcome(false, $"local/test was removed from SKILLS.md, but Huddle could not delete {folder}. Delete it yourself."), outcome);
        Assert.DoesNotContain("documents.skillcatalog.json", File.ReadAllText(this.fixture.SkillsMd), StringComparison.Ordinal); // contains-ok: the row's text must be gone
    }

    /// <summary>The confirm lists every row and file deleted, the notes folder, and the files that stay and why.</summary>
    [Fact]
    public void SourcePoints_NameEverythingDeletedAndKept()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ss");
        string far = Path.Combine(Path.GetTempPath(), "far.skillcatalog.json");
        SourceRemovalPlan plan = new(
            "local/x",
            [
                new SourceRemovalItem("Document skills", Path.Combine(dir, "catalogs", "d.skillcatalog.json"), true),
                new SourceRemovalItem("Extra", Path.Combine(dir, "catalogs", "e.skillcatalog.json"), true),
                new SourceRemovalItem("Far", far, false),
            ],
            Path.Combine(dir, "sources", "local", "x"));

        IReadOnlyList<ConfirmPoint> points = RemovalText.SourcePoints(plan, dir, "E:\\Clones\\x");

        Assert.Equal("Remove \"local/x\"?", RemovalText.SourceTitle("local/x"));
        Assert.Equal(
            [
                new ConfirmPoint("Rows and files deleted:", $" catalog \"Document skills\" ({Path.Combine("catalogs", "d.skillcatalog.json")}) and catalog \"Extra\" ({Path.Combine("catalogs", "e.skillcatalog.json")})."),
                new ConfirmPoint("Folder deleted:", $" {Path.Combine("sources", "local", "x")}, with your AI tool's notes and everything else in it."),
                new ConfirmPoint("Only the row removed:", $" catalog \"Far\". Its file {far} is outside the Skill Sources folder, so it stays."),
                new ConfirmPoint("Stays:", " downloaded Skills and Agents' copies. Your AI tool's clone at E:\\Clones\\x is not touched."),
                new ConfirmPoint("Shared folder:", " another Huddle that uses it loses these too."),
            ],
            points);
    }

    /// <summary>With no notes folder, outside file or clone, the confirm leaves those points out.</summary>
    [Fact]
    public void SourcePoints_LeaveOutWhatDoesNotApply()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ss");
        SourceRemovalPlan plan = new("local/x", [new SourceRemovalItem("Extra", Path.Combine(dir, "e.skillcatalog.json"), true)], null);

        IReadOnlyList<ConfirmPoint> points = RemovalText.SourcePoints(plan, dir, null);

        Assert.Equal(["Rows and files deleted:", "Stays:", "Shared folder:"], points.Select(static point => point.Lead));
        Assert.Equal(" downloaded Skills and Agents' copies.", points[1].Text);
    }

    /// <summary>A clone that lies inside the deleted folder is said to go with it, not to stay.</summary>
    [Fact]
    public void SourcePoints_CloneInsideTheFolder_IsSaidToGo()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ss");
        string folder = Path.Combine(dir, "sources", "local", "x");
        string clone = Path.Combine(folder, "repo");
        SourceRemovalPlan plan = new("local/x", [], folder);

        IReadOnlyList<ConfirmPoint> points = RemovalText.SourcePoints(plan, dir, clone);

        Assert.Equal($" {Path.Combine("sources", "local", "x")}, with your AI tool's notes and everything else in it. That includes its clone at {clone}.", points[0].Text);
        Assert.Equal(" downloaded Skills and Agents' copies.", points[1].Text);
    }

    /// <summary>A downloaded Skill folder that lies inside the Source folder stays, with every file in it, while the notes
    /// and the rest of the folder go.</summary>
    [Fact]
    public async Task SkillFolderInTheSourceFolder_Stays_TheRestGoes()
    {
        string skill = this.SkillFolder("sources/local/test/downloads/alpha");
        string other = RegistryHost.Write(this.fixture.Host.Dir, "sources/local/test/downloads/old.zip", "zip");
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"], _ => skill));
        await this.fixture.Host.ReadAsync();

        SourceRemovalPlan plan = this.fixture.Remover.Plan("local/test");
        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(plan);

        Assert.Equal([skill], plan.SkillFolders);
        Assert.True(outcome.Ok);
        Assert.True(File.Exists(Path.Combine(skill, "SKILL.md")));
        Assert.True(File.Exists(Path.Combine(skill, "scripts", "run.ps1")));
        Assert.False(File.Exists(other));
        Assert.False(File.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test", "NOTES.md")));
        Assert.False(File.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test", "source.json")));
    }

    /// <summary>A Skill folder inside the Source folder stays when another Source's catalog lists it.</summary>
    [Fact]
    public async Task SkillFolderListedByAnotherSource_Stays()
    {
        string alpha = this.SkillFolder("sources/local/test/alpha");
        this.fixture.Host.Source();
        string theirs = RegistryHost.Write(this.fixture.Host.Dir, "catalogs/theirs.skillcatalog.json", """
            { "schemaVersion": 1, "id": "theirs", "title": "Theirs", "source": "local/other", "skills": [{ "name": "alpha", "description": "d", "origin": "https://github.com/o/r/tree/0123456789abcdef0123456789abcdef01234567/skills/alpha", "path": "../sources/local/test/alpha" }] }
            """);
        string mine = this.fixture.Host.Catalog("extra", ["gamma"]);
        this.fixture.Host.SkillsMd(theirs, mine);
        await this.fixture.Host.ReadAsync();

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.True(outcome.Ok);
        Assert.True(File.Exists(Path.Combine(alpha, "SKILL.md")));
        Assert.False(File.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test", "NOTES.md")));
    }

    /// <summary>A Source folder that is itself a downloaded Skill folder stays whole; the rows still go.</summary>
    [Fact]
    public async Task SourceFolderThatIsASkillFolder_StaysWhole()
    {
        string folder = this.SkillFolder("sources/local/test");
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"], _ => folder));
        await this.fixture.Host.ReadAsync();

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(this.fixture.Remover.Plan("local/test"));

        Assert.True(outcome.Ok);
        Assert.True(File.Exists(Path.Combine(folder, "SKILL.md")));
        Assert.True(File.Exists(Path.Combine(folder, "NOTES.md")));
        Assert.False(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")));
    }

    /// <summary>A folder the confirm said would stay is no longer listed as a Skill folder by the time of the removal, so
    /// removing now would delete it: nothing is removed.</summary>
    [Fact]
    public async Task KeptFolderNoLongerListedAfterThePlan_NothingRemoved()
    {
        string skill = this.SkillFolder("sources/local/test/alpha");
        this.fixture.Host.Source();
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"], _ => skill));
        await this.fixture.Host.ReadAsync();
        SourceRemovalPlan confirmed = this.fixture.Remover.Plan("local/test");
        _ = this.fixture.Host.Catalog("extra", ["alpha"]);
        await this.fixture.Host.ReadAsync();

        RemovalOutcome outcome = this.fixture.Remover.RemoveSource(confirmed);

        Assert.False(outcome.Ok);
        Assert.True(File.Exists(Path.Combine(skill, "SKILL.md")));
        Assert.True(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")));
    }

    /// <summary>The confirm names the downloaded Skill folders that stay, and does not say a clone goes when a Skill
    /// folder keeps it.</summary>
    [Fact]
    public void SourcePoints_NameTheSkillFoldersThatStay()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ss");
        string folder = Path.Combine(dir, "sources", "local", "x");
        string clone = Path.Combine(folder, "repo");
        SourceRemovalPlan plan = new("local/x", [], folder) { SkillFolders = [clone, Path.Combine(folder, "alpha")] };

        IReadOnlyList<ConfirmPoint> points = RemovalText.SourcePoints(plan, dir, clone);

        Assert.Equal(
            new ConfirmPoint("Folder deleted:", $" {Path.Combine("sources", "local", "x")}, with your AI tool's notes and everything else in it. Except the downloaded Skill folders in it, which stay: {Path.Combine("sources", "local", "x", "repo")} and {Path.Combine("sources", "local", "x", "alpha")}."),
            points[0]);
        Assert.Equal($" downloaded Skills and Agents' copies. Your AI tool's clone at {clone} is not touched.", points[1].Text);
    }

    /// <summary>When the Source folder is itself a downloaded Skill folder, the confirm says it is kept, not
    /// deleted.</summary>
    [Fact]
    public void SourcePoints_SourceFolderIsASkillFolder_SaysItStays()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ss");
        string folder = Path.Combine(dir, "sources", "local", "x");
        SourceRemovalPlan plan = new("local/x", [], folder) { SkillFolders = [folder] };

        IReadOnlyList<ConfirmPoint> points = RemovalText.SourcePoints(plan, dir, null);

        Assert.Equal(new ConfirmPoint("Folder kept:", $" {Path.Combine("sources", "local", "x")} is itself a downloaded Skill folder, so it stays with everything in it."), points[0]);
        Assert.DoesNotContain("Folder deleted:", points.Select(static point => point.Lead));
    }

    /// <summary>A Skill folder below the Skill Sources folder with a <c>SKILL.md</c> and a script; returns its full
    /// path.</summary>
    private string SkillFolder(string relative)
    {
        string folder = Path.GetFullPath(Path.Combine(this.fixture.Host.Dir, relative));
        _ = RegistryHost.Write(folder, "SKILL.md", "---\nname: alpha\ndescription: Does alpha things.\n---\nBody.\n");
        _ = RegistryHost.Write(folder, "scripts/run.ps1", "exit 0");
        return folder;
    }

    /// <summary>A junction on Windows, a symbolic link elsewhere.</summary>
    private static void CreateLink(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            ProcessStartInfo startInfo = new("cmd") { ArgumentList = { "/c", "mklink", "/J", link, target }, UseShellExecute = false, CreateNoWindow = true };
            using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("mklink did not start.");
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }
    }
}
