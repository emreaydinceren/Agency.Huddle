using Agency.Huddle.App.SkillSources;
using Agency.Huddle.SkillPacks;
using Agency.Huddle.SkillPacks.Checking;
using Agency.Huddle.SkillPacks.Resolving;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.SkillPacks.RegistryService;

/// <summary>Pins what <c>skillPrompt.askChiefAddCatalog</c> tells the Chief of Staff to write (ADR-0110): those files, in
/// that shape, pass <c>validate --strict</c> and appear in a running Huddle without a restart.</summary>
public sealed class AddedCatalogTests
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";
    private const string Row = "| catalogs/acme-skills.skillcatalog.json | https://github.com/Acme/Skills | 2026-10-17 | Added by Margot |\n";

    /// <summary>The Source record, notes, a catalog with no downloaded Skill and its row pass strict checks with no finding
    /// at all.</summary>
    [Fact]
    public async Task WrittenAsAsked_PassesStrictChecksWithNoFinding()
    {
        using RegistryHost host = new();
        WriteFiles(host);
        WriteSkillsMd(host, Row);
        await host.ReadAsync();

        CheckResult result = Agency.Huddle.SkillPacks.Checking.Checks.Run(host.Registry.Current.Resolved, host.Registry.BuildCheckContext(), new CheckOptions(Strict: true), new PhysicalFileReader(), Xunit.TestContext.Current.CancellationToken);

        // R008 is about the Packs the shipped roles suggest, which an empty Packs table never provides.
        Assert.DoesNotContain(result.Findings, static finding => finding.Code != "R008");
        ResolvedCatalog catalog = Assert.Single(host.Registry.Current.Resolved.Catalogs);
        Assert.Equal("github.com/acme/skills", catalog.Source);
        Assert.Equal(["docx"], catalog.File?.Skills.Select(static skill => skill.Name));
    }

    /// <summary>With the app running, writing the files and adding the row is enough: the watcher re-reads and publishes the
    /// catalog.</summary>
    [Fact]
    public async Task WrittenWhileRunning_AppearsWithoutARestart()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        using RegistryHost host = new();
        WriteSkillsMd(host, string.Empty);
        using RegistryWatcher watcher = new(host.Registry, new NoSkillSourcesMove(), host.Settings, NullLogger<RegistryWatcher>.Instance, host.Clock);
        await watcher.StartAsync(ct);
        Assert.Empty(host.Registry.Current.Resolved.Catalogs);

        WriteFiles(host);
        WriteSkillsMd(host, Row);

        // The file system reports in its own time and the debounce runs on the fake clock, so the clock is moved until the
        // read it starts has published.
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        while (host.Registry.Current.Resolved.Catalogs is not [{ File: not null }])
        {
            host.Clock.Advance(RegistryWatcher.Debounce);
            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
        }

        Assert.Equal("acme-skills", Assert.Single(host.Registry.Current.Resolved.Catalogs).Id);
    }

    /// <summary>The Source record, its notes and the catalog, with the fields the request names.</summary>
    private static void WriteFiles(RegistryHost host)
    {
        _ = RegistryHost.Write(host.Dir, "sources/github.com/acme/skills/source.json", $$"""
            { "schemaVersion": 1, "kind": "github", "url": "https://github.com/Acme/Skills", "ref": "main", "commit": "{{Commit}}",
              "fetchedBy": "Margot","signIn": "none", "status": "active" }
            """);
        _ = RegistryHost.Write(host.Dir, "sources/github.com/acme/skills/NOTES.md", "---\nlayout: skills-folder\n---\nSkills are under skills/.\n");
        _ = RegistryHost.Write(host.Dir, "catalogs/acme-skills.skillcatalog.json", $$"""
            { "schemaVersion": 1, "id": "acme-skills", "title": "Acme/Skills", "source": "github.com/acme/skills",
              "skills": [{ "name": "docx", "description": "Makes Word files.", "publisher": "Acme", "license": "MIT",
                           "origin": "https://github.com/Acme/Skills/tree/{{Commit}}/skills/docx",
                           "category": "Documents", "subCategory": "Word", "requires": [], "path": "" }] }
            """);
    }

    /// <summary>SKILLS.md with both tables and the given Catalogs rows.</summary>
    private static void WriteSkillsMd(RegistryHost host, string rows)
    {
        const string Header = "| Local path | Origin URL | Last updated | Notes |\n| --- | --- | --- | --- |\n";
        _ = RegistryHost.Write(host.Dir, "SKILLS.md", $"# Skills registry\n\n## Packs\n\n{Header}\n## Catalogs\n\n{Header}{rows}");
    }
}
