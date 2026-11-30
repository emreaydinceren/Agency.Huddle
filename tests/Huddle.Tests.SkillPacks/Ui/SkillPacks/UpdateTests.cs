using Agency.Huddle.App.Components.Settings.Skills;
using Agency.Huddle.App.Skills.Ui;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.Teams;
using Agency.Huddle.SkillPacks;
using Agency.Huddle.SkillPacks.Folders;
using Agency.Huddle.SkillPacks.Resolving;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MudBlazor;
using Agency.Huddle.Tests.Waiting;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>A catalog Skill <c>docx</c>, copied and held by Jane, with its files changed at the pointer, for the update
/// card's tests.</summary>
internal sealed class UpdateFixture : IDisposable
{
    /// <summary>The UI fixture.</summary>
    public SkillsUiFixture Ui { get; } = new();

    /// <summary>The registry host.</summary>
    public RegistryHost Host => this.Ui.Host;

    /// <summary>The pointer folder of docx.</summary>
    public string Docx { get; private set; } = string.Empty;

    /// <summary>The <c>SKILL.md</c> of the copy.</summary>
    public string CopyFile => Path.Combine(this.Host.Settings.SkillsDir, "docx", "SKILL.md");

    /// <summary>Builds it: docx copied and held by Jane, then (unless told not to) changed at the pointer.</summary>
    public async Task SeedAsync(bool changeDocx = true)
    {
        this.Host.Source();
        this.Docx = this.Host.CloneSkill("docx");
        this.Host.SkillsMd(this.Host.Catalog("extra", ["docx"], _ => this.Docx));
        await this.Host.ReadAsync();
        SkillCopier copier = new(this.Host.Registry, this.Host.Settings, this.Host.Log, NullLogger<SkillCopier>.Instance, this.Host.Clock);
        Assert.True((await copier.CopyAsync([.. this.Host.Registry.Current.Resolved.Skills], Xunit.TestContext.Current.CancellationToken)).Ok);
        await Eventually.UntilAsync(() => this.Host.Skills.Get("docx") is not null, Xunit.TestContext.Current.CancellationToken, timeout: TestBudgets.Slow, interval: TimeSpan.FromMilliseconds(50));
        this.Host.Agent("Jane", ["docx"]);

        // The copy started a rebuild that reads the source. This one waits behind it, so the writes below meet no reader.
        await this.Host.Registry.ReloadAsync(Xunit.TestContext.Current.CancellationToken);
        if (changeDocx)
        {
            File.WriteAllText(Path.Combine(this.Docx, "extra.md"), "More.");
            File.AppendAllText(Path.Combine(this.Docx, "SKILL.md"), "Changed.\n");
        }

        await this.Host.ReadAsync();
    }

    /// <summary>The plan for docx.</summary>
    public SkillUpdatePlan Plan()
    {
        return SkillUpdatePlanner.Plan("docx", this.Host.Registry, this.Host.Skills, PhysicalFileReader.Instance);
    }

    /// <summary>Disposes it.</summary>
    public void Dispose()
    {
        this.Ui.Dispose();
    }
}

/// <summary>Pins <see cref="SkillUpdatePlanner"/> (Skill Packs spec §6.9.8, §8.4).</summary>
public sealed class SkillUpdatePlannerTests : IDisposable
{
    private readonly UpdateFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>A changed Skill file is in the plan with the Agents it affects, counting the changed and added files.</summary>
    [Fact]
    public async Task Plan_ChangedSkill_CountsFilesAndHolders()
    {
        await this.fixture.SeedAsync();

        SkillUpdatePlan plan = this.fixture.Plan();

        SkillFileChange change = Assert.Single(plan.FileChanges);
        Assert.Equal("docx", change.Name);
        Assert.Equal(2, change.FilesChanged);
        Assert.Equal(["Jane"], change.AffectedAgents);
        Assert.Equal("0123456", change.ToCommit);
    }

    /// <summary>A copy that matches its pointer gives an empty plan.</summary>
    [Fact]
    public async Task Plan_UnchangedSkill_IsEmpty()
    {
        await this.fixture.SeedAsync(changeDocx: false);

        SkillUpdatePlan plan = this.fixture.Plan();

        Assert.True(plan.IsEmpty);
    }

    /// <summary>A line-ending difference is not a changed file; content and files on one side only are.</summary>
    [Fact]
    public void FileHashes_IgnoreLineEndings_CountOneSidedFiles()
    {
        Agency.Huddle.Tests.SkillPacks.InMemoryFileReader files = new Agency.Huddle.Tests.SkillPacks.InMemoryFileReader()
            .Add(Agency.Huddle.Tests.SkillPacks.InMemoryFileReader.At("a", "SKILL.md"), "one\r\ntwo\r\n")
            .Add(Agency.Huddle.Tests.SkillPacks.InMemoryFileReader.At("a", "old.md"), "gone")
            .Add(Agency.Huddle.Tests.SkillPacks.InMemoryFileReader.At("a", ".source.json"), "{}")
            .Add(Agency.Huddle.Tests.SkillPacks.InMemoryFileReader.At("b", "SKILL.md"), "one\ntwo\n")
            .Add(Agency.Huddle.Tests.SkillPacks.InMemoryFileReader.At("b", "new.md"), "new");

        int changed = SkillFolderHash.ChangedFiles(
            SkillFolderHash.FileHashes(files, Agency.Huddle.Tests.SkillPacks.InMemoryFileReader.At("a")),
            SkillFolderHash.FileHashes(files, Agency.Huddle.Tests.SkillPacks.InMemoryFileReader.At("b")));

        Assert.Equal(2, changed);
    }
}

/// <summary>Pins <see cref="UpdateDialog"/> (Skill Packs spec §6.9.8): the affected Agents, the button's words, Not now, and
/// that Update copies without writing any Agent file.</summary>
public sealed class UpdateDialogTests : IDisposable
{
    private readonly UpdateFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>The dialog names who is affected, offers no checkbox, and the button reads Update.</summary>
    [Fact]
    public async Task ShowsAffectedAgents_WithNoCheckbox()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.Ui.NewContext();

        IRenderedComponent<ContainerFragment> cut = await OpenAsync(ctx);

        Assert.Empty(cut.FindAll(".update-dialog input[type=checkbox]"));
        Assert.Equal("Used by Jane. Their copy changes as soon as you update; they do not restart.", cut.Find(".update-dialog-affected").TextContent.Trim());
        Assert.Equal("Update", cut.Find(".update-dialog-apply").TextContent.Trim());
    }

    /// <summary>A copy edited on this computer shows the warning, and the button reads Update and replace my edits.</summary>
    [Fact]
    public async Task ModifiedLocally_WarnsAndRenamesTheButton()
    {
        await this.fixture.SeedAsync();
        File.AppendAllText(this.fixture.CopyFile, "My edit.\n");
        await Eventually.UntilAsync(() => this.fixture.Host.Skills.Get("docx")?.ModifiedLocally == true, Xunit.TestContext.Current.CancellationToken, timeout: TestBudgets.Slow, interval: TimeSpan.FromMilliseconds(50));
        await using MudBunitContext ctx = this.fixture.Ui.NewContext();

        IRenderedComponent<ContainerFragment> cut = await OpenAsync(ctx);

        Assert.Equal("You edited docx on this computer. Updating replaces your edits.", cut.Find(".update-dialog-modified").TextContent.Trim());
        Assert.Equal("Update and replace my edits", cut.Find(".update-dialog-apply").TextContent.Trim());
    }

    /// <summary>An empty plan disables the button.</summary>
    [Fact]
    public async Task EmptyPlan_Disabled()
    {
        await this.fixture.SeedAsync(changeDocx: false);
        await using MudBunitContext ctx = this.fixture.Ui.NewContext();

        IRenderedComponent<ContainerFragment> cut = await OpenAsync(ctx);

        Assert.Equal("Nothing to update.", cut.Find(".update-dialog-empty").TextContent.Trim());
        Assert.True(cut.Find(".update-dialog-apply").HasAttribute("disabled"));
    }

    /// <summary>Not now writes nothing: the file of Jane and the copy are as they were.</summary>
    [Fact]
    public async Task NotNow_WritesNothing()
    {
        await this.fixture.SeedAsync();
        string jane = this.fixture.Host.Personas.Get("Jane")?.Text ?? string.Empty;
        string copy = File.ReadAllText(this.fixture.CopyFile);
        await using MudBunitContext ctx = this.fixture.Ui.NewContext();
        IRenderedComponent<ContainerFragment> cut = await OpenAsync(ctx);

        await cut.InvokeAsync(() => cut.Find(".update-dialog-not-now").ClickAsync());

        Assert.Equal(jane, this.fixture.Host.Personas.Get("Jane")?.Text);
        Assert.Equal(copy, File.ReadAllText(this.fixture.CopyFile));
    }

    /// <summary>Update copies the changed files, says so, and leaves the file of the holder as it was.</summary>
    [Fact]
    public async Task Update_CopiesFiles_LeavesAgents()
    {
        await this.fixture.SeedAsync();
        string jane = this.fixture.Host.Personas.Get("Jane")?.Text ?? string.Empty;
        await using MudBunitContext ctx = this.fixture.Ui.NewContext();
        IRenderedComponent<ContainerFragment> cut = await OpenAsync(ctx);

        await cut.InvokeAsync(() => cut.Find(".update-dialog-apply").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal("docx updated.", ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars.Last().Message));
        Assert.True(File.Exists(Path.Combine(this.fixture.Host.Settings.SkillsDir, "docx", "extra.md")));
        Assert.Equal(jane, this.fixture.Host.Personas.Get("Jane")?.Text);
    }

    /// <summary>A copy failure is reported with the Skill and the reason.</summary>
    [Fact]
    public async Task Update_CopyFails_SaysWhy()
    {
        await this.fixture.SeedAsync();
        SkillUpdater updater = new(this.fixture.Host.Registry, new FailingCopier(), this.fixture.Host.Log);

        RemovalOutcome outcome = await updater.ApplyAsync(this.fixture.Plan(), Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new RemovalOutcome(false, "docx could not be copied: The disk is full."), outcome);
    }

    /// <summary>A Skill that left the registry between the plan and Update is reported, not called updated.</summary>
    [Fact]
    public async Task Update_SkillGoneSinceThePlan_SaysNothingWasUpdated()
    {
        await this.fixture.SeedAsync();
        SkillUpdatePlan plan = this.fixture.Plan();
        this.fixture.Host.SkillsMd();
        await this.fixture.Host.ReadAsync();

        RemovalOutcome outcome = await this.Updater().ApplyAsync(plan, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new RemovalOutcome(false, "docx is no longer available, so nothing was updated."), outcome);
    }

    /// <summary>When only part of the plan could be copied, nothing is copied and the missing Skill is named.</summary>
    [Fact]
    public async Task Update_PartOfThePlanGone_CopiesNothingAndNamesIt()
    {
        await this.fixture.SeedAsync();
        SkillUpdatePlan docx = this.fixture.Plan();
        SkillUpdatePlan plan = docx with { FileChanges = [.. docx.FileChanges, docx.FileChanges[0] with { Name = "ghost" }] };

        RemovalOutcome outcome = await this.Updater().ApplyAsync(plan, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new RemovalOutcome(false, "ghost is no longer available, so nothing was updated."), outcome);
        Assert.False(File.Exists(Path.Combine(this.fixture.Host.Settings.SkillsDir, "docx", "extra.md")));
    }

    /// <summary>An updater over the host with the real copier.</summary>
    private SkillUpdater Updater()
    {
        RegistryHost host = this.fixture.Host;
        return new SkillUpdater(host.Registry, new SkillCopier(host.Registry, host.Settings, host.Log, NullLogger<SkillCopier>.Instance, host.Clock), host.Log);
    }

    /// <summary>Opens the update card for docx.</summary>
    private static async Task<IRenderedComponent<ContainerFragment>> OpenAsync(MudBunitContext ctx)
    {
        IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(static _ => { });
        IDialogService dialogs = ctx.Services.GetRequiredService<IDialogService>();
        await cut.InvokeAsync(() => SkillDialogs.OpenUpdateAsync(dialogs, "docx"));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".update-dialog-apply")));
        return cut;
    }

    /// <summary>A copier whose every copy fails.</summary>
    private sealed class FailingCopier : ISkillCopier
    {
        /// <inheritdoc/>
        public Task<CopyResult> CopyAsync(IReadOnlyList<SkillEntry> skills, CancellationToken ct)
        {
            return Task.FromResult(new CopyResult([], [.. skills.Select(static skill => new CopyFailure(skill.Name, CopyFailureKind.Io, "The disk is full."))]));
        }

        /// <inheritdoc/>
        public Task<IReadOnlyList<SkillSetupItem>> EnsureAvailableAsync(IReadOnlyList<string> skillNames, CancellationToken ct)
        {
            return Task.FromResult<IReadOnlyList<SkillSetupItem>>([]);
        }
    }
}
