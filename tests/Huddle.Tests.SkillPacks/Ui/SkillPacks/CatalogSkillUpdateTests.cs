using Agency.Huddle.App.Components.Settings.Skills;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.SkillPacks;
using Agency.Huddle.SkillPacks.Folders;
using Agency.Huddle.SkillPacks.Resolving;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins what Huddle shows after the Chief of Staff updates a downloaded catalog Skill that is in no Pack: new files,
/// the new commit in <c>origin</c> and the new <c>sha256</c> (Skill Packs spec §6.9.14, ADR-0110).</summary>
public sealed class CatalogSkillUpdateTests : IDisposable
{
    private const string Name = "alpha";
    private const string OldCommit = "0123456789abcdef0123456789abcdef01234567";
    private const string NewCommit = "1111111111111111111111111111111111111111";

    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>An Agent holding the old copy: the Skill shows Update available, its row menu offers Review update, and
    /// applying it replaces the copy.</summary>
    [Fact]
    public async Task CatalogOnlySkill_UpdatedAtTheSource_OffersReviewUpdateAndApplies()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        RegistryHost host = this.fixture.Host;
        host.Source();
        string folder = host.CloneSkill(Name);
        this.WriteCatalog(folder, OldCommit);
        host.SkillsMd([], ["catalogs/extra.skillcatalog.json"]);
        await host.ReadAsync();
        SkillCopier copier = new(host.Registry, host.Settings, host.Log, NullLogger<SkillCopier>.Instance, host.Clock);
        CopyResult copied = await copier.CopyAsync([Entry(host)], ct);
        Assert.True(copied.Ok);

        // The Skill store learns of the copy from its own file-system watcher.
        for (int attempt = 0; attempt < 200 && host.Skills.Get(Name)?.Provenance is null; attempt++)
        {
            await Task.Delay(50, ct);
        }

        Assert.NotNull(host.Skills.Get(Name)?.Provenance);
        host.Agent("Jane", [Name], []);
        await host.ReadAsync();
        Assert.Equal(ItemState.InUse, host.Registry.DisplayState(Entry(host)));

        File.AppendAllText(Path.Combine(folder, "SKILL.md"), "A new step.\n");
        this.WriteCatalog(folder, NewCommit);
        await host.ReadAsync();

        Assert.Equal(ItemState.UpdateAvailable, host.Registry.DisplayState(Entry(host)));
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(static builder =>
        {
            builder.OpenComponent<SkillsTab>(0);
            builder.AddAttribute(1, nameof(SkillsTab.Revision), 1L);
            builder.CloseComponent();
        });
        await cut.InvokeAsync(() => cut.Find($"tr:has([data-skill='{Name}']) .skills-row-menu button").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".skills-menu-review-update")));
        await cut.InvokeAsync(() => cut.Find(".skills-menu-review-update").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".update-dialog-apply")));
        Assert.Equal(Name, cut.Find(".update-dialog-file").GetAttribute("data-skill"));
        Assert.Equal("~ alpha 0123456 → 1111111 1 file changed", string.Join(' ', cut.Find(".update-dialog-file-line").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

        await cut.InvokeAsync(() => cut.Find(".update-dialog-apply").ClickAsync());

        cut.WaitForAssertion(() => Assert.False(Entry(host).HasUpdate));
        Assert.Equal(File.ReadAllText(Path.Combine(folder, "SKILL.md")), File.ReadAllText(Path.Combine(host.Settings.SkillsDir, Name, "SKILL.md")));
    }

    /// <summary>The resolved Skill.</summary>
    private static SkillEntry Entry(RegistryHost host)
    {
        return host.Registry.Current.Resolved.FindSkill(Name) ?? throw new InvalidOperationException($"{Name} is not resolved");
    }

    /// <summary>Writes a one-Skill catalog at <paramref name="commit"/>, pinned to the folder's content as it is now.</summary>
    private void WriteCatalog(string folder, string commit)
    {
        string pin = SkillFolderHash.ComputeCatalogFolder(PhysicalFileReader.Instance, folder);
        string path = folder.Replace("\\", "\\\\", StringComparison.Ordinal);
        RegistryHost.Write(this.fixture.Host.Dir, "catalogs/extra.skillcatalog.json", $$"""
            { "schemaVersion": 1, "id": "extra", "title": "Extra", "source": "local/test", "skills": [
              { "name": "{{Name}}", "description": "Does alpha things.", "origin": "https://github.com/o/r/tree/{{commit}}/skills/{{Name}}", "publisher": "Pub", "license": "MIT", "sha256": "{{pin}}", "path": "{{path}}" } ] }
            """);
    }
}
