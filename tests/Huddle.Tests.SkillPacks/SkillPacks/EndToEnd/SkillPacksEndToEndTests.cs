using Agency.Huddle.App.Components.Layout;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.Skills.Ui;
using Agency.Huddle.App.Teams;
using Agency.Huddle.SkillPacks;
using Agency.Huddle.SkillPacks.Checking;
using Agency.Huddle.SkillPacks.Resolving;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using Agency.Huddle.Tests.Ui;
using MudBlazor;
using Severity = Agency.Huddle.SkillPacks.Checking.Severity;
using TestContext = Xunit.TestContext;

namespace Agency.Huddle.Tests.SkillPacks.EndToEnd;

/// <summary>The end-to-end flow of the Skill Packs spec (§13, task P32): a fake AI tool follows <c>InstallSkillPack.md</c>, and
/// the real watcher, registry, copier and updater react on a real disk.</summary>
public sealed class SkillPacksEndToEndTests
{
    /// <summary>The catalog every test adds.</summary>
    private const string CatalogId = "documents";

    /// <summary>The Agent who holds the Skill.</summary>
    private const string Holder = "Jane";

    /// <summary>The resolved Skill, or a failure while it is not resolved.</summary>
    private static SkillEntry Skill(SkillPacksWorld world, string name) => world.Registry.Current.Resolved.FindSkill(name) ?? throw new InvalidOperationException($"{name} is not resolved");

    /// <summary>The Skill's display state, or null while it is not resolved.</summary>
    private static ItemState? StateOf(SkillPacksWorld world, string name = "docx") => world.Registry.Current.Resolved.FindSkill(name) is { } entry ? world.Registry.DisplayState(entry) : null;

    /// <summary>The AI tool adds the catalog, and the registry has read it as usable.</summary>
    private static async Task<FakeAiTool> AddCatalogAsync(SkillPacksWorld world, params string[] skills)
    {
        FakeAiTool tool = world.AiTool();
        (int exit, string output) = tool.AddCatalog(CatalogId, skills);
        Assert.True(exit == 0, output);
        await world.SettleUntilAsync(() => world.Registry.Current.Checked.StateOf($"catalog:{CatalogId}") == ItemCheckState.Usable, "the catalog is usable");
        return tool;
    }

    /// <summary>Copies the named Skills, waits for the Skill store to see them, then adds an Agent who holds them.</summary>
    private static async Task CopyAndHoldAsync(SkillPacksWorld world, params string[] names)
    {
        CopyResult copied = await world.Copier.CopyAsync([.. names.Select(name => Skill(world, name))], TestContext.Current.CancellationToken);

        Assert.True(copied.Ok);

        // The copy started a rebuild that reads the source. This one waits behind it, so a test that changes the source next meets no reader.
        await world.Registry.ReloadAsync(TestContext.Current.CancellationToken);
        await world.SettleUntilAsync(() => names.All(name => world.Host.Skills.Get(name) is not null), "the copies in the Skill store");
        world.Host.Agent(Holder, names);
    }

    /// <summary>U1: the AI tool reads the install file, writes a catalog where it says and validates with no errors; without a
    /// reload the Skill shows New and one "ready" snackbar names it.</summary>
    [Fact]
    public async Task U1_AiToolAddsCatalog_SkillIsNewAndSnackbarShown()
    {
        await using SkillPacksWorld world = await SkillPacksWorld.StartAsync();
        await using MudBunitContext ctx = world.Ui.NewContext();
        ISnackbar snackbar = ctx.Services.GetRequiredService<ISnackbar>();
        _ = ctx.Render<SkillArrivalWatcher>();
        FakeAiTool tool = world.AiTool();

        (int exit, string output) = tool.AddCatalog(CatalogId, ["docx"]);

        Assert.True(exit == 0, output);
        Assert.Equal(world.Host.Dir, tool.SkillSourcesDir);
        await world.SettleUntilAsync(() => snackbar.ShownSnackbars.Any(), "the ready snackbar");
        Assert.Equal(ItemState.New, StateOf(world));
        Assert.Equal("docx is ready", Assert.Single(snackbar.ShownSnackbars).Message);
    }

    /// <summary>U2: copying a Skill records its provenance, and an Agent who lists it is counted as a holder.</summary>
    [Fact]
    public async Task U2_CopySkill_RecordsProvenanceAndCountsHolder()
    {
        await using SkillPacksWorld world = await SkillPacksWorld.StartAsync();
        _ = await AddCatalogAsync(world, "docx", "pdf");

        await CopyAndHoldAsync(world, "docx", "pdf");

        foreach (string name in new[] { "docx", "pdf" })
        {
            Assert.True(SkillProvenance.TryRead(Path.Combine(world.Host.Settings.SkillsDir, name), out SkillProvenance? provenance));
            Assert.Equal("local/test", provenance?.Source);
        }

        await world.SettleUntilAsync(() => world.Registry.HolderNames(Skill(world, "docx")).Count == 1, "the holder count");
        Assert.Equal([Holder], world.Registry.HolderNames(Skill(world, "docx")));
    }

    /// <summary>U3: a Skill file that changes in the clone marks the Skill Update available and changes nothing else: the copy
    /// and the Agent's file stay as they were.</summary>
    [Fact]
    public async Task U3_PointerChanges_ShowsUpdateAvailable_NothingElseChanges()
    {
        await using SkillPacksWorld world = await SkillPacksWorld.StartAsync();
        FakeAiTool tool = await AddCatalogAsync(world, "docx");
        await CopyAndHoldAsync(world, "docx");
        string copy = Path.Combine(world.Host.Settings.SkillsDir, "docx", "SKILL.md");
        string copyBefore = File.ReadAllText(copy);
        string agentBefore = File.ReadAllText(world.Host.Personas.PathFor(Holder));

        tool.ChangeSkill("docx", "A new paragraph.");

        await world.SettleUntilAsync(() => StateOf(world) == ItemState.UpdateAvailable, "Update available");
        Assert.Equal(copyBefore, File.ReadAllText(copy));
        Assert.Equal(agentBefore, File.ReadAllText(world.Host.Personas.PathFor(Holder)));
    }

    /// <summary>U4: Update copies the changed files, leaves the holder's file alone, and the Skill is back in use.</summary>
    [Fact]
    public async Task U4_ApplyUpdate_CopiesFilesAndLeavesTheAgent()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SkillPacksWorld world = await SkillPacksWorld.StartAsync();
        FakeAiTool tool = await AddCatalogAsync(world, "docx");
        await CopyAndHoldAsync(world, "docx");
        string agentBefore = File.ReadAllText(world.Host.Personas.PathFor(Holder));
        tool.ChangeSkill("docx", "A new paragraph.");
        await world.SettleUntilAsync(() => StateOf(world) == ItemState.UpdateAvailable, "Update available");
        SkillUpdatePlan plan = SkillUpdatePlanner.Plan("docx", world.Registry, world.Host.Skills, PhysicalFileReader.Instance);

        RemovalOutcome outcome = await world.Updater.ApplyAsync(plan, ct);

        Assert.True(outcome.Ok, outcome.Message);
        Assert.Equal(["docx"], plan.FileChanges.Select(static change => change.Name));
        Assert.Equal(File.ReadAllText(Path.Combine(world.Host.Clone, "skills", "docx", "SKILL.md")), File.ReadAllText(Path.Combine(world.Host.Settings.SkillsDir, "docx", "SKILL.md")));
        Assert.Equal(agentBefore, File.ReadAllText(world.Host.Personas.PathFor(Holder)));
        await world.SettleUntilAsync(() => StateOf(world) == ItemState.InUse, "In use after the update");
    }

    /// <summary>U5: on a first start the move writes seventeen catalogs holding 654 Skills before the first read; nothing it
    /// wrote shows New.</summary>
    [Fact]
    public async Task U5_FirstStart_MoveWritesSeventeenCatalogs654Skills_NothingNew()
    {
        await using SkillPacksWorld world = await SkillPacksWorld.StartAsync(runMove: true);

        ResolvedRegistry resolved = world.Registry.Current.Resolved;
        Assert.Equal(17, resolved.Catalogs.Count);
        Assert.Equal(654, resolved.Catalogs.Sum(static catalog => catalog.SkillNames.Count));
        Assert.Empty(world.Registry.Current.NewKeys);
        Assert.True(File.Exists(Path.Combine(world.Host.Dir, "SKILLS.md")));
    }

    /// <summary>U9: a catalog file caught half-written is not reported Broken while it is inside its grace; once the AI tool
    /// finishes it, the catalog is usable, and no published picture ever showed it Broken.</summary>
    [Fact]
    public async Task U9_HalfWrittenCatalogFile_NoBrokenFlash()
    {
        await using SkillPacksWorld world = await SkillPacksWorld.StartAsync(quietFiles: false);
        FakeAiTool tool = world.AiTool();
        // Changed is raised from the registry's own thread, which may still publish while the asserts enumerate: a List throws "Collection was modified" there.
        System.Collections.Concurrent.ConcurrentQueue<RegistrySnapshot> published = [];
        world.Registry.Changed += change => published.Enqueue(change.Snapshot);
        _ = world.Host.CloneSkill("docx");
        string catalogFile = RegistryHost.Write(tool.SkillSourcesDir, $"catalogs/{CatalogId}.skillcatalog.json", "{ \"schemaVersion\": 1, \"id\": \"documents\", \"tit");
        File.WriteAllText(tool.RegistryPath, FakeAiTool.SkillsMdText([$"catalogs/{CatalogId}.skillcatalog.json"]));
        long start = world.Registry.Current.Version;
        await world.SettleUntilAsync(() => world.Registry.Current.Version > start, "a read of the half-written file");

        (int exit, string output) = tool.AddCatalog(CatalogId, ["docx"]);

        Assert.True(exit == 0, output);
        await world.SettleUntilAsync(() => world.Registry.Current.Checked.StateOf($"catalog:{CatalogId}") == ItemCheckState.Usable, "the finished catalog");
        Assert.DoesNotContain(published, snapshot => snapshot.Checked.States.Values.Contains(ItemCheckState.Broken));
        Assert.DoesNotContain(published, snapshot => snapshot.Checked.Findings.Any(finding => finding.Severity == Severity.Error && string.Equals(finding.File, catalogFile, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>U13: a withdrawn Source makes a Skill not yet copied Withdrawn, so a new hire is left without it, while the Agent who
    /// holds a copied Skill keeps the copy and their file.</summary>
    [Fact]
    public async Task U13_WithdrawnSource_LeavesSkillOffNewHire_HoldersKeepWorking()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using SkillPacksWorld world = await SkillPacksWorld.StartAsync();
        FakeAiTool tool = await AddCatalogAsync(world, "docx", "pdf");
        await CopyAndHoldAsync(world, "docx");
        string agentBefore = File.ReadAllText(world.Host.Personas.PathFor(Holder));

        tool.Withdraw("Licence changed.");

        await world.SettleUntilAsync(() => StateOf(world, "pdf") == ItemState.Withdrawn, "Withdrawn");
        Assert.Null(world.Registry.SetupItem("docx"));
        SkillSetupItem blocked = Assert.IsType<SkillSetupItem>(world.Registry.SetupItem("pdf"));
        Assert.Equal("pdf", blocked.Name);
        Assert.Equal(SkillAvailability.Withdrawn, blocked.Problem);
        Assert.Equal("Licence changed.", blocked.Detail);
        Assert.Empty(await world.Copier.EnsureAvailableAsync(["docx"], ct));
        Assert.True(File.Exists(Path.Combine(world.Host.Settings.SkillsDir, "docx", "SKILL.md")));
        Assert.Equal(agentBefore, File.ReadAllText(world.Host.Personas.PathFor(Holder)));
    }
}
