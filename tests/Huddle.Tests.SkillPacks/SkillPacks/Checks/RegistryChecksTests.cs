using Agency.Huddle.SkillPacks.Checking;
using Agency.Huddle.SkillPacks.Resolving;

namespace Agency.Huddle.Tests.SkillPacks.Checks;

/// <summary>Pins the registry, row, catalog and Source checks of §6.3: each code raised once and not raised once.</summary>
public sealed class RegistryChecksTests
{
    internal const string Pinned = "https://github.com/o/r/tree/0123456789abcdef0123456789abcdef01234567/skills/";

    /// <summary>A healthy registry: one catalog with one downloaded Skill, a valid Source with notes.</summary>
    internal static RegistryFixture Healthy()
    {
        RegistryFixture fixture = new();
        string folder = fixture.CloneSkill("docx");
        fixture.SkillFolder(folder).Source()
            .Catalog("documents", $$"""[{ "name": "docx", "description": "d", "path": "{{Json(folder)}}", "origin": "{{Pinned}}docx" }]""");
        return fixture;
    }
    /// <summary>A JSON string for a path.</summary>
    internal static string Json(string path)
    {
        return path.Replace("\\", "\\\\", StringComparison.Ordinal);
    }

    /// <summary>The codes in a result.</summary>
    internal static string[] Codes(CheckResult result)
    {
        return [.. result.Findings.Select(static finding => finding.Code)];
    }

    /// <summary>A healthy registry raises nothing and every item is usable.</summary>
    [Fact]
    public void Healthy_RaisesNothing()
    {
        CheckResult result = Healthy().Check();

        Assert.Empty(result.Findings);
        Assert.Equal(ItemCheckState.Usable, result.StateOf("catalog:documents"));
        Assert.Equal(ItemCheckState.Usable, result.StateOf("skill:docx"));
        Assert.Equal(new CheckSummary(1, 1, 0, 0), result.Summary);
    }

    /// <summary>An empty Local path is R003 and the row is Broken.</summary>
    [Fact]
    public void R003_EmptyPath_Raised()
    {
        RegistryFixture fixture = Healthy();
        fixture.CatalogRow(" ");

        CheckResult result = fixture.Check();

        Assert.Contains("R003", Codes(result));
        Assert.Equal(ItemCheckState.Broken, result.StateOf("row:catalog:1"));
    }

    /// <summary>A row whose file is on a drive that is not there is R003 and Broken.</summary>
    [Fact]
    public void R003_FileOnMissingDrive_Broken()
    {
        RegistryFixture fixture = Healthy();
        fixture.CatalogRow(InMemoryFileReader.At("Unplugged", "x.skillcatalog.json"));

        CheckResult result = fixture.Check();

        Finding finding = Assert.Single(result.Findings);
        Assert.Equal("R003", finding.Code);
        Assert.Contains("Unplugged", finding.Message, StringComparison.Ordinal);
        Assert.Equal(ItemCheckState.Broken, result.StateOf("row:catalog:1"));
    }

    /// <summary>Two rows pointing at one file: the later is R004 and Broken; the first keeps working.</summary>
    [Fact]
    public void R004_TwoRowsOneFile_LaterBroken()
    {
        RegistryFixture fixture = Healthy();
        fixture.CatalogRow("catalogs/documents.skillcatalog.json");

        CheckResult result = fixture.Check();

        Assert.Contains("R004", Codes(result)); // contains-ok: membership; other findings may occur
        Assert.Equal(ItemCheckState.Usable, result.StateOf("catalog:documents"));
        Assert.Equal(ItemCheckState.Broken, result.Rows[1].State);
    }

    /// <summary>A row pointing at a file that is not a catalog file, such as one left from an older registry, is R005.</summary>
    [Fact]
    public void R005_WrongKindOfFile_Raised()
    {
        RegistryFixture fixture = Healthy();
        fixture.Files.Add(Path.Combine(fixture.Dir, "packs", "old.skillpack.json"), """{ "schemaVersion": 1, "id": "old", "skills": [] }""");
        fixture.CatalogRow("packs/old.skillpack.json");

        Assert.Contains("R005", Codes(fixture.Check())); // contains-ok: membership; other findings may occur
    }

    /// <summary>A row with only another computer's entry is R009 and Not downloaded here.</summary>
    [Fact]
    public void R009_NoEntryForThisComputer_NotDownloaded()
    {
        RegistryFixture fixture = Healthy();
        fixture.CatalogRow("LAPTOP: C:/src/x.skillcatalog.json");

        CheckResult result = fixture.Check();

        Finding finding = Assert.Single(result.Findings);
        Assert.Equal("R009", finding.Code);
        Assert.Equal(Severity.Warning, finding.Severity);
        Assert.Equal(ItemCheckState.NotDownloaded, result.StateOf("row:catalog:1"));
    }

    /// <summary>Two entries for one computer are R010 and Broken.</summary>
    [Fact]
    public void R010_DuplicateComputer_Broken()
    {
        RegistryFixture fixture = Healthy();
        fixture.CatalogRow("DESK-01: a.skillcatalog.json<br>desk-01: b.skillcatalog.json");

        CheckResult result = fixture.Check();

        Assert.Contains("R010", Codes(result));
        Assert.Equal(ItemCheckState.Broken, result.StateOf("row:catalog:1"));
    }

    /// <summary>A second catalog with an id already used is D005; the first keeps it.</summary>
    [Fact]
    public void D005_SecondCatalogSameId_FirstWins()
    {
        RegistryFixture fixture = Healthy();
        fixture.Files.Add(Path.Combine(fixture.Clone, "documents.skillcatalog.json"), """{ "schemaVersion": 1, "id": "documents", "source": "local/test", "skills": [] }""");
        fixture.CatalogRow(Path.Combine(fixture.Clone, "documents.skillcatalog.json"));

        CheckResult result = fixture.Check();

        Assert.Equal(["D005"], Codes(result));
        Assert.Equal([ItemCheckState.Usable, ItemCheckState.Broken], result.Rows.Select(static row => row.State));
    }

    /// <summary>An origin that names a branch is D004.</summary>
    [Fact]
    public void D004_BranchOrigin_Warns()
    {
        RegistryFixture fixture = new();
        fixture.Source().Catalog("c", """[{ "name": "docx", "description": "d", "origin": "https://github.com/o/r/tree/main/skills/docx" }]""");

        Finding finding = Assert.Single(fixture.Check().Findings);

        Assert.Equal("D004", finding.Code);
        Assert.Equal(Severity.Warning, finding.Severity);
    }

    /// <summary>A Source with no source.json is O001 and its catalog is Broken.</summary>
    [Fact]
    public void O001_MissingSourceJson_Raised()
    {
        RegistryFixture fixture = new();
        fixture.Catalog("documents", """[{ "name": "docx", "description": "d", "origin": "local/nowhere/docx" }]""", source: "local/nowhere");

        CheckResult result = fixture.Check();

        Assert.Contains("O001", Codes(result));
        Assert.Equal(ItemCheckState.Broken, result.StateOf("catalog:documents"));
    }

    /// <summary>A github Source without a commit is O002 only when one of its entries fails D004.</summary>
    [Fact]
    public void O002_SourceWithoutCommit_RaisedOnlyWhenAnEntryFailsD004()
    {
        const string github = ", \"url\": \"https://github.com/o/r\"";
        RegistryFixture pinned = new();
        pinned.Source("github.com/o/r", extra: github).Catalog("c", $$"""[{ "name": "docx", "description": "d", "origin": "{{Pinned}}docx" }]""", source: "github.com/o/r");
        RegistryFixture branch = new();
        branch.Source("github.com/o/r", extra: github).Catalog("c", """[{ "name": "docx", "description": "d", "origin": "https://github.com/o/r/tree/main/docx" }]""", source: "github.com/o/r");
        foreach (RegistryFixture fixture in new[] { pinned, branch })
        {
            string path = Path.Combine(SourceId.FolderOf(fixture.Dir, "github.com/o/r"), "source.json");
            fixture.Files.Add(path, fixture.Files.ReadAllText(path).Replace("\"kind\": \"local\"", "\"kind\": \"github\"", StringComparison.Ordinal));
        }

        Assert.DoesNotContain("O002", Codes(pinned.Check()));
        Assert.Contains("O002", Codes(branch.Check()));
    }

    /// <summary>A withdrawn Source without a reason is O003 and Broken.</summary>
    [Fact]
    public void O003_WithdrawnWithoutReason_Raised()
    {
        RegistryFixture fixture = Healthy();
        fixture.Source(status: "withdrawn");

        CheckResult result = fixture.Check();

        Assert.Equal(["O003"], Codes(result));
        Assert.Equal(ItemCheckState.Broken, result.StateOf("catalog:documents"));
    }

    /// <summary>A Source without NOTES.md is O004; notes without a layout are O005.</summary>
    [Fact]
    public void O004_O005_Notes_Raised()
    {
        RegistryFixture noNotes = Healthy();
        noNotes.Files.Remove(Path.Combine(SourceId.FolderOf(noNotes.Dir, "local/test"), "NOTES.md"));
        RegistryFixture noLayout = Healthy();
        noLayout.Files.Add(Path.Combine(SourceId.FolderOf(noLayout.Dir, "local/test"), "NOTES.md"), "Just notes.");

        Assert.Equal(["O004"], Codes(noNotes.Check()));
        Assert.Equal(["O005"], Codes(noLayout.Check()));
    }

    /// <summary>A file the checks cannot read gives a finding, not an exception.</summary>
    [Fact]
    public void Run_FileCannotBeRead_FindingNotThrow()
    {
        RegistryFixture fixture = Healthy();
        fixture.Files.MakeUnreadable(Path.Combine(fixture.Dir, "catalogs", "documents.skillcatalog.json"));

        CheckResult result = fixture.Check();

        Finding finding = Assert.Single(result.Findings);
        Assert.Equal("D001", finding.Code);
        Assert.StartsWith("cannot read:", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A cancelled token throws and returns nothing.</summary>
    [Fact]
    public void Run_Cancelled_Throws()
    {
        RegistryFixture fixture = Healthy();
        ResolvedRegistry resolved = fixture.Resolve();
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();

        Assert.Throws<OperationCanceledException>(() => { _ = Agency.Huddle.SkillPacks.Checking.Checks.Run(resolved, fixture.Context(), new CheckOptions(), fixture.Files, cancelled.Token); });
    }
}
