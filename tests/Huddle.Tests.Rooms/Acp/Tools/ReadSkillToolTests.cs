namespace Agency.Huddle.Tests.Acp.Tools;

using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.Skills;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.Tests.SkillPacks.Prompts;
using Agency.Huddle.Tests.SkillPacks.RegistryService;

/// <summary>
/// Pins <c>read_skill</c> against Spec §6.6 and Spec §5.3 Contract B, using a real
/// <see cref="PersonaStore"/> and a real <see cref="SkillStore"/> in a <see cref="TempDataDir"/> rather
/// than fakes - the same shape <c>CreateRoomToolTests</c> uses - so the "held" check runs against the
/// actual frontmatter parser and the actual shipped <c>team-building</c> Skill.
/// </summary>
public sealed class ReadSkillToolTests : IDisposable
{
    /// <summary>An install file path with forward slashes, so a test can tell whether the prompt's path form was applied.</summary>
    private const string InstallFile = "E:/Huddle/App_Data/InstallSkillPack.md";

    private readonly RegistryHost registryHost = new();

    /// <summary>Releases the registry the tools are built over.</summary>
    public void Dispose() => this.registryHost.Dispose();

    /// <summary>The built-in <c>install-skill</c> is served with its three settings filled in, with the values and the path
    /// form that <c>Ask Chief of Staff to Install</c> puts in its Message, and no placeholder left.</summary>
    [Fact]
    public async Task InvokeAsync_BuiltinInstallSkill_FillsTheSettingsTheAskMessageGives()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["install-skill"]);
        var tool = this.CreateTool(skills, personas);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "install-skill" }, ct);

        RecordingPromptSource sent = new();
        _ = new SkillPromptBuilder(sent, new FixedInstallFile(InstallFile))
            .AskChiefInstall([], this.registryHost.Registry.SkillSourcesDir, this.registryHost.Registry.RegistryPath);
        var values = sent.LastValues;
        Assert.Contains($"| Skill folder | {Unquoted(values["{{skillFolder}}"])} |", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
        Assert.Contains($"| Registry file | {Unquoted(values["{{registryPath}}"])} |", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
        Assert.Contains($"| Install file | {Unquoted(values["{{installFile}}"])} |", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
        Assert.Contains(@"| Install file | `E:\Huddle\App_Data\InstallSkillPack.md` |", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
        Assert.Contains($"to `{Path.Combine(this.registryHost.Dir, "downloads")}/<name>/`", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
        Assert.DoesNotContain("<SKILL_FOLDER>", result, StringComparison.Ordinal);
        Assert.DoesNotContain("<SKILLS_MD>", result, StringComparison.Ordinal);
        Assert.DoesNotContain("<INSTALL_FILE>", result, StringComparison.Ordinal);
        Assert.Contains("angle brackets", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
    }

    /// <summary>A Skill Sources folder moved after the tool was built is what the next call gives.</summary>
    [Fact]
    public async Task InvokeAsync_SkillSourcesFolderMoved_NextCallGivesTheNewPaths()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["install-skill"]);
        var tool = this.CreateTool(skills, personas);
        _ = await tool.InvokeAsync(new JsonObject { ["name"] = "install-skill" }, ct);
        var moved = Directory.CreateDirectory(Path.Combine(dir.Path, "Moved")).FullName;
        Assert.True(this.registryHost.Settings.SetDir(moved).Changed);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "install-skill" }, ct);

        Assert.Contains($"| Skill folder | `{Path.Combine(moved, "downloads")}` |", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
        Assert.Contains($"| Registry file | `{Path.Combine(moved, "SKILLS.md")}` |", result, StringComparison.Ordinal); // contains-ok: the result holds the whole Skill; this pins one value in it
    }

    /// <summary>A Human's override with typed values is served as written, also where its text still names a placeholder
    /// whose setting they typed over.</summary>
    [Fact]
    public async Task InvokeAsync_OverrideWithTypedValues_IsServedUnchanged()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        const string body = "| Setting | Value |\n| --- | --- |\n| Skill folder | `D:\\Mine` |\n| Registry file | `D:\\Mine\\SKILLS.md` |\n| Install file | `D:\\Mine\\Install.md` |\n\nCopy to `<SKILL_FOLDER>/<name>/`, list in <SKILLS_MD>, read <INSTALL_FILE>.\n";
        WriteSkill(dir, "install-skill", body);
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["install-skill"]);
        var tool = this.CreateTool(skills, personas);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "install-skill" }, ct);

        Assert.EndsWith(body, result, StringComparison.Ordinal); // contains-ok: the result is the header, then the body
    }

    /// <summary>An override that keeps a placeholder as a setting's value has that one filled, and the typed one kept.</summary>
    [Fact]
    public async Task InvokeAsync_OverrideKeepingOnePlaceholder_FillsOnlyThatOne()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        WriteSkill(dir, "install-skill", "| Skill folder | `D:\\Mine` |\n| Registry file | `<SKILLS_MD>` |\n\nMy own words.\n");
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["install-skill"]);
        var tool = this.CreateTool(skills, personas);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "install-skill" }, ct);

        Assert.EndsWith(
            $"| Skill folder | `D:\\Mine` |\n| Registry file | `{this.registryHost.Registry.RegistryPath}` |\n\nMy own words.\n",
            result,
            StringComparison.Ordinal);
    }

    /// <summary>No other Skill is filled in, even one with the same settings table.</summary>
    [Fact]
    public async Task InvokeAsync_AnotherSkillWithThePlaceholders_IsServedUnchanged()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        const string body = "| Skill folder | `<SKILL_FOLDER>` |\n| Registry file | `<SKILLS_MD>` |\n| Install file | `<INSTALL_FILE>` |\n";
        WriteSkill(dir, "other-skill", body);
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["other-skill"]);
        var tool = this.CreateTool(skills, personas);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "other-skill" }, ct);

        Assert.EndsWith(body, result, StringComparison.Ordinal); // contains-ok: the result is the header, then the body
    }

    /// <summary>Holding the Skill with no <c>file</c> argument returns its <c>SKILL.md</c>, headed and with no leading frontmatter.</summary>
    [Fact]
    public async Task InvokeAsync_HeldNoFile_ReturnsSkillMdWithHeaderAndNoFrontmatter()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["team-building"]);
        var tool = this.CreateTool(skills, personas);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "team-building" }, ct);

        Assert.StartsWith("[Skill: team-building · file: SKILL.md · also: ", result, StringComparison.Ordinal);
        var separatorIndex = result.IndexOf("\n\n", StringComparison.Ordinal);
        Assert.True(separatorIndex >= 0, "Expected the header to be followed by a blank line before the file's body.");
        var body = result[(separatorIndex + 2)..];
        Assert.False(body.TrimStart().StartsWith("---", StringComparison.Ordinal), "The returned SKILL.md body must have its frontmatter stripped.");
    }

    /// <summary>A <c>file</c> argument naming a real supporting file returns exactly that file's resolved text.</summary>
    [Fact]
    public async Task InvokeAsync_HeldWithFile_ReturnsThatFilesResolvedText()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["team-building"]);
        var tool = this.CreateTool(skills, personas);
        var expectedRolesText = skills.ReadFile("team-building", "roles.md");
        Assert.NotNull(expectedRolesText);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "team-building", ["file"] = "roles.md" }, ct);

        Assert.Contains("file: roles.md", result, StringComparison.Ordinal);
        Assert.Contains(expectedRolesText, result, StringComparison.Ordinal);
    }

    /// <summary>A Skill the caller's Persona does not list in its frontmatter is refused, naming the Skills it does hold.</summary>
    [Fact]
    public async Task InvokeAsync_SkillNotHeld_ReturnsRefusalNamingHeldSkills()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["team-building"]);
        var tool = this.CreateTool(skills, personas);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "other-skill" }, ct);

        Assert.Equal("You do not hold the Skill 'other-skill'. Your Skills: team-building.", result);
    }

    /// <summary>A name the Persona's frontmatter lists, but that resolves to no real Skill, is a distinct refusal from "not held".</summary>
    [Fact]
    public async Task InvokeAsync_HeldNameButSkillDoesNotExist_ReturnsDoesNotExistRefusal()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["ghost-skill"]);
        var tool = this.CreateTool(skills, personas);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "ghost-skill" }, ct);

        Assert.Equal("The Skill 'ghost-skill' does not exist.", result);
    }

    /// <summary>An unknown <c>file</c> argument is refused, listing every file the held Skill actually has.</summary>
    [Fact]
    public async Task InvokeAsync_UnknownFile_ListsTheSkillsRealFiles()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["team-building"]);
        var tool = this.CreateTool(skills, personas);
        var teamBuilding = skills.Get("team-building");
        Assert.NotNull(teamBuilding);

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "team-building", ["file"] = "nope.md" }, ct);

        foreach (var file in teamBuilding.Files)
        {
            Assert.Contains(file, result, StringComparison.Ordinal);
        }
    }

    /// <summary>The tool's <c>InputSchema</c> marks <c>name</c> as required.</summary>
    [Fact]
    public void InputSchema_RequiresName()
    {
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        var tool = this.CreateTool(skills, personas);

        var required = tool.InputSchema["required"] as JsonArray;

        Assert.NotNull(required);
        Assert.Contains(required, node => string.Equals((string?)node, "name", StringComparison.Ordinal));
    }

    /// <summary>The tool's name is exactly <c>read_skill</c>, the name Contract B and the Skill Index both name.</summary>
    [Fact]
    public void Name_IsReadSkill()
    {
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        var tool = this.CreateTool(skills, personas);

        Assert.Equal("read_skill", tool.Name);
    }

    /// <summary>
    /// Holding a Skill is checked live: a caller that held <c>team-building</c> when the tool was
    /// constructed, but whose Persona file was then hand-edited to drop it, is refused on the very next
    /// call - proving <see cref="ReadSkillTool"/> re-resolves <see cref="PersonaStore.ResolveByNameOrAlias"/>
    /// per call rather than caching the Skills list it saw at construction. Writes the file directly to
    /// disk, exactly as <c>PersonaStoreTests.ExternalFileChange_IsNoticedThroughPersonasChanged</c> does,
    /// and waits for <see cref="PersonaStore.PersonasChanged"/> before calling, so this proves the live
    /// path end to end rather than merely the in-process <see cref="PersonaStore.Update"/> path.
    /// </summary>
    [Fact]
    public async Task InvokeAsync_SkillRemovedFromPersonaFileAfterConstruction_RefusesOnTheNextCall()
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["team-building"]);
        var tool = this.CreateTool(skills, personas);
        var path = personas.PathFor("Nova");

        var personasChanged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        personas.PersonasChanged += () => personasChanged.TrySetResult();

        await File.WriteAllTextAsync(path, PersonaTextWithNoSkills("Nova", "You are Nova."), ct);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var registration = timeout.Token.Register(() => personasChanged.TrySetCanceled());
        await personasChanged.Task;

        var result = await tool.InvokeAsync(new JsonObject { ["name"] = "team-building" }, ct);

        Assert.StartsWith("You do not hold the Skill 'team-building'.", result, StringComparison.Ordinal);
    }

    /// <summary>The tool for Nova, over the test's registry and a fixed install file path.</summary>
    /// <param name="skills">The Skill store.</param>
    /// <param name="personas">The Persona store.</param>
    private ReadSkillTool CreateTool(SkillStore skills, PersonaStore personas)
    {
        FakePromptSource prompts = new();
        SkillPromptBuilder builder = new(prompts, new FixedInstallFile(InstallFile));
        return new ReadSkillTool(skills, personas, "Nova", prompts, this.registryHost.Registry, builder);
    }

    /// <summary>A chat Message's quoted code span as the Skill's table writes the same value: without the quotes.</summary>
    /// <param name="shown">The value the Message gives.</param>
    private static string Unquoted(string shown) => shown.Replace("\"", string.Empty, StringComparison.Ordinal);

    /// <summary>Writes a Skill folder holding one <c>SKILL.md</c> under the data folder's <c>Skills/</c>.</summary>
    /// <param name="dir">The data folder.</param>
    /// <param name="name">The Skill's name.</param>
    /// <param name="body">The text below the frontmatter.</param>
    private static void WriteSkill(TempDataDir dir, string name, string body)
    {
        var folder = Directory.CreateDirectory(Path.Combine(dir.Path, "Skills", name)).FullName;
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), $"---\nname: {name}\ndescription: Test text.\n---\n{body}");
    }

    /// <summary>A real <see cref="PersonaStore"/> over a fresh <see cref="TempDataDir"/>, matching <c>CreateRoomToolTests</c>'s shape.</summary>
    /// <param name="dir">Supplies the store's <c>DataDir</c>.</param>
    private static PersonaStore CreatePersonaStore(TempDataDir dir)
    {
        return dir.CreatePersonaStore();
    }

    /// <summary>A real <see cref="SkillStore"/> over a fresh <see cref="TempDataDir"/>, resolving the real shipped <c>team-building</c> Skill.</summary>
    /// <param name="dir">Supplies the store's <c>DataDir</c>.</param>
    private static SkillStore CreateSkillStore(TempDataDir dir)
    {
        return new SkillStore(dir.Options(), NullLogger<SkillStore>.Instance);
    }

    /// <summary>Writes <c>Nova.md</c> holding <paramref name="skillNames"/> in its frontmatter, through the real <see cref="PersonaStore.Add"/> composer.</summary>
    /// <param name="personas">The store to add the Persona to.</param>
    /// <param name="skillNames">The Skill names for Nova's frontmatter <c>skills</c> field.</param>
    private static void SeedNova(PersonaStore personas, IReadOnlyList<string> skillNames)
    {
        PersonaIdentity identity = new("Nova", "Nova", "Nova", [], Skills: skillNames);
        personas.Add(identity, "You are Nova.");
    }

    /// <summary>Minimal valid Persona frontmatter for <paramref name="name"/>, with no <c>skills</c> field at all.</summary>
    /// <param name="name">The Persona's Name, Title and Alias.</param>
    /// <param name="body">The Persona's system-prompt body.</param>
    private static string PersonaTextWithNoSkills(string name, string body)
    {
        return $"---\nName: {name}\nTitle: {name}\nAlias: {name}\n---\n{body}";
    }

    /// <summary>An argument that is not JSON text is refused with the <c>'x' must be text.</c> refusal, naming it, rather than throwing an <see cref="InvalidCastException"/>.</summary>
    /// <param name="wrongArgument">The argument sent as a number.</param>
    [Theory]
    [InlineData("name")]
    [InlineData("file")]
    public async Task InvokeAsync_NonStringArgument_RefusesAsText(string wrongArgument)
    {
        var ct = TestContext.Current.CancellationToken;
        using var dir = new TempDataDir();
        using var personas = CreatePersonaStore(dir);
        using var skills = CreateSkillStore(dir);
        SeedNova(personas, ["team-building"]);
        var tool = this.CreateTool(skills, personas);
        var arguments = new JsonObject { ["name"] = "team-building" };
        arguments[wrongArgument] = 42;

        var result = await tool.InvokeAsync(arguments, ct);

        Assert.Equal($"'{wrongArgument}' must be text.", result);
    }
}