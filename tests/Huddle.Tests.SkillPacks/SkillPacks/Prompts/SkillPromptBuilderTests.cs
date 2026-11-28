using System.Text.Json;
using System.Text.RegularExpressions;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.SkillPacks.Checking;
using Agency.Huddle.SkillPacks.Resolving;
using Agency.Huddle.Tests.Library;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace Agency.Huddle.Tests.SkillPacks.Prompts;

/// <summary>Pins <see cref="SkillPromptBuilder"/> (§6.8): every placeholder filled, typed text one capped line and never
/// expanded, the purpose, sources, problems and missing rules, and a quoted install path with spaces.</summary>
public sealed partial class SkillPromptBuilderTests
{
    private const string InstallFile = @"E:\Huddle\App_Data\InstallSkillPack.md";

    /// <summary>A builder over the defaults.</summary>
    private static SkillPromptBuilder Builder(string path = InstallFile)
    {
        return new SkillPromptBuilder(new RecordingPromptSource(), new FixedInstallFile(path));
    }

    /// <summary>Add fills where and the purpose line, and starts by telling the tool to read the install file.</summary>
    [Fact]
    public void Add_FillsWhereAndPurpose()
    {
        string prompt = Builder().Add("https://github.com/anthropics/skills", "Word and Excel files.");

        Assert.StartsWith($"Read the file at {InstallFile} first", prompt, StringComparison.Ordinal);
        Assert.Contains("Task: add Packs or Skills from https://github.com/anthropics/skills (section 9, \"Add\").", prompt, StringComparison.Ordinal);
        Assert.Contains("What they are for: Word and Excel files.\n", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", prompt, StringComparison.Ordinal);
    }

    /// <summary>A blank purpose leaves no gap of three line breaks; a blank where throws.</summary>
    [Fact]
    public void Add_BlankPurpose_NoGap_BlankWhereThrows()
    {
        string prompt = Builder().Add("E:\\Clones\\x", " ");

        Assert.DoesNotContain("\n\n\n", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("What they are for", prompt, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Builder().Add("  ", null));
    }

    /// <summary>Typed text is one line, capped at 500 characters, and a <c>{{token}}</c> inside it is never expanded.</summary>
    [Fact]
    public void TypedText_OneLineCappedNeverExpanded()
    {
        string where = "line one\nline two {{installFile}} " + new string('x', 600);

        string prompt = Builder().Add(where, null);

        string line = prompt.Split('\n').Single(static line => line.StartsWith("Task:", StringComparison.Ordinal));
        Assert.Contains("line one line two {{installFile}} ", line, StringComparison.Ordinal);
        Assert.Contains("…", line, StringComparison.Ordinal);
    }

    /// <summary>An install path with a space is quoted in the prompt but not by Copy path.</summary>
    [Fact]
    public void InstallFile_WithSpace_QuotedInPromptOnly()
    {
        SkillPromptBuilder builder = Builder(@"E:\My Files\InstallSkillPack.md");

        Assert.StartsWith("Read the file at \"E:\\My Files\\InstallSkillPack.md\" first", builder.Add("x", null), StringComparison.Ordinal);
        Assert.Equal(@"E:\My Files\InstallSkillPack.md", builder.InstallFilePath(PathFormat.Windows));
    }

    /// <summary>Find for a role fills the id and title and doubles no final full stop.</summary>
    [Fact]
    public void FindForRole_FillsRoleAndPurpose()
    {
        string prompt = Builder().FindForRole("developer", "Developer", "reviews.");

        Assert.Contains("find Packs for the Developer role (id: developer)", prompt, StringComparison.Ordinal);
        Assert.Contains("It should get better at: reviews.\n", prompt, StringComparison.Ordinal);
        Assert.Contains("with developer in appliesTo", prompt, StringComparison.Ordinal);
    }

    /// <summary>No Source ids means every Source; ids become one line each.</summary>
    [Fact]
    public void Update_SourcesRule()
    {
        Assert.Contains("all the Sources in SKILLS.md", Builder().Update([]), StringComparison.Ordinal);
        Assert.Contains("- github.com/a/b\n- local/c\n", Builder().Update(["github.com/a/b", "local/c"]), StringComparison.Ordinal);
    }

    /// <summary>Problems are errors first, indented, at most 20 with a count of the rest; none says so.</summary>
    [Fact]
    public void Fix_ProblemsRule()
    {
        List<Finding> findings = [Finding.Warning("S008", @"E:\c\docx", "scripts/ is never read")];
        findings.AddRange(Enumerable.Range(1, 21).Select(static i => Finding.Error("P005", @"E:\p\a.skillpack.json", $"problem {i}")));

        string prompt = Builder().Fix("Packs", "packs/a.skillpack.json", "Broken", findings);
        string none = Builder().Fix("Packs", "packs/a.skillpack.json", "Broken", []);

        string[] lines = prompt.Split('\n');
        Assert.StartsWith("    ERROR P005", lines.First(static line => line.StartsWith("    ", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Contains("    … and 2 more; run validate on the row's path.", prompt, StringComparison.Ordinal);
        Assert.Equal(20, lines.Count(static line => line.StartsWith("    ERROR", StringComparison.Ordinal) || line.StartsWith("    WARN", StringComparison.Ordinal)));
        Assert.Contains("    (none recorded)", none, StringComparison.Ordinal);
    }

    /// <summary>Fetch one Skill fills the fall-backs for a missing catalog path and origin.</summary>
    [Fact]
    public void FetchSkill_Fallbacks()
    {
        string prompt = Builder().FetchSkill("docx", "anthropics-skills", null, null);

        Assert.Contains("Catalog: anthropics-skills, at (no path on this computer)", prompt, StringComparison.Ordinal);
        Assert.Contains("Origin: (unknown)", prompt, StringComparison.Ordinal);
    }

    /// <summary>The request to the Chief of Staff names the Skill, its catalog and origin, and gives both settings the
    /// install-skill Skill asks for: the downloads folder under Skill Sources, and the registry file (ADR-0110).</summary>
    [Fact]
    public void AskChiefInstall_NamesTheSkillAndGivesBothSettings()
    {
        string sources = Path.Combine(AppContext.BaseDirectory, "SkillSources");
        string registry = Path.Combine(sources, "SKILLS.md");
        string catalog = Path.Combine(sources, "catalogs", "anthropics-skills.skillcatalog.json");

        string prompt = Builder().AskChiefInstall("docx", "anthropics-skills", catalog, "https://github.com/anthropics/skills/tree/abc/skills/docx", sources, registry);

        Assert.Equal(
            [
                "Check this Skill with your install-skill Skill. Don't download anything yet.",
                string.Empty,
                "- Skill: docx",
                $"- Catalog: anthropics-skills, at `\"{catalog}\"`",
                "- Origin: https://github.com/anthropics/skills/tree/abc/skills/docx",
                $"- Skill folder: `\"{Path.Combine(sources, "downloads")}\"`",
                $"- Registry file: `\"{registry}\"`",
                $"- InstallSkillPack.md: `\"{InstallFile}\"`",
                string.Empty,
                "Before downloading anything, tell me the commit, the Skill's size and its licence, then wait for my yes. "
                    + "Only after my yes, fetch exactly the commit in the origin and set this Skill's \"path\" in that catalog file.",
            ],
            prompt.Split('\n'));
    }

    /// <summary>Drawn as chat draws it, with a Library that would link every path, the request is a list with one field an
    /// item, and every Windows path is on screen in full, backslashes and spaces kept, with no link (ADR-0110).</summary>
    [Fact]
    public void AskChiefInstall_RenderedAsChat_ListsTheFieldsWithFullPaths()
    {
        const string Sources = @"C:\Huddle Data\.huddle\_x\SkillSources";
        const string Catalog = Sources + @"\catalogs\anthropics-skills.skillcatalog.json";
        const string Registry = Sources + @"\SKILLS.md";
        const string Origin = "https://github.com/anthropics/skills/tree/abc/skills/docx";
        FakeLibraryNoteResolver library = new(resolvePath: static path => new LibraryReference("skill-sources", "x.md", Exists: true));
        string prompt = Builder().AskChiefInstall("docx", "anthropics-skills", Catalog, Origin, Sources, Registry);

        string html = MarkdownRenderer.ToHtml(prompt, tasks: null, library: (ILibraryReferenceResolver)library);

        using IHtmlDocument document = new HtmlParser().ParseDocument(html);
        Assert.Equal(
            [
                "Skill: docx",
                $"Catalog: anthropics-skills, at \"{Catalog}\"",
                $"Origin: {Origin}",
                $"Skill folder: \"{Path.Combine(Sources, "downloads")}\"",
                $"Registry file: \"{Registry}\"",
                $"InstallSkillPack.md: \"{InstallFile}\"",
            ],
            document.QuerySelectorAll("li").Select(static item => item.TextContent.Trim()));
        Assert.Empty(document.QuerySelectorAll("a.library-ref"));
    }

    /// <summary>A catalog entry with no origin says so in the request instead of leaving the line empty.</summary>
    [Fact]
    public void AskChiefInstall_NoOrigin_SaysUnknown()
    {
        string prompt = Builder().AskChiefInstall("docx", "c", "p", null, AppContext.BaseDirectory, "r");

        Assert.Contains("- Origin: (unknown)", prompt.Split('\n'));
    }

    /// <summary>An origin that is a folder, not a web address, is shown in full like the other paths.</summary>
    [Fact]
    public void AskChiefInstall_FolderOrigin_IsShownAsAPath()
    {
        string prompt = Builder().AskChiefInstall("docx", "c", "p", @"E:\Clones\docx", AppContext.BaseDirectory, "r");

        Assert.Contains($"- Origin: `\"{@"E:\Clones\docx"}\"`", prompt.Split('\n'));
    }

    /// <summary>The update request names the Source and each downloaded Skill with its catalog file, pinned origin, folder
    /// and the entry's <c>sha256</c> or that it has none, says to compare and wait for a yes, and says how to get the new
    /// <c>sha256</c> (ADR-0110).</summary>
    [Fact]
    public void AskChiefUpdate_ListsEachSkillAndSaysHowToPinAgain()
    {
        string sources = Path.Combine(AppContext.BaseDirectory, "SkillSources");
        string registry = Path.Combine(sources, "SKILLS.md");
        string catalog = Path.Combine(sources, "catalogs", "extra.skillcatalog.json");
        string alpha = Path.Combine(sources, "downloads", "alpha");
        const string Origin = "https://github.com/o/r/tree/abc/skills/alpha";

        string pin = new('a', 64);

        string prompt = Builder().AskChiefUpdate("github.com/o/r", [new("alpha", catalog, Origin, alpha, pin), new("beta", catalog, @"E:\Clones\beta", alpha, null)], registry);

        Assert.Equal(
            [
                "Check these downloaded Skills for updates with your install-skill Skill. Don't change or download anything yet.",
                string.Empty,
                "- Source: github.com/o/r",
                $"- Registry file: `\"{registry}\"`",
                $"- InstallSkillPack.md: `\"{InstallFile}\"`",
                string.Empty,
                "Downloaded Skills, each with the \"sha256\" its catalog entry has now:",
                string.Empty,
                "- alpha",
                $"  - Catalog file: `\"{catalog}\"`",
                $"  - Origin: {Origin}",
                $"  - Folder: `\"{alpha}\"`",
                $"  - sha256: `{pin}`",
                "- beta",
                $"  - Catalog file: `\"{catalog}\"`",
                $"  - Origin: `\"{@"E:\Clones\beta"}\"`",
                $"  - Folder: `\"{alpha}\"`",
                "  - sha256: none (the catalog entry has no \"sha256\")",
                string.Empty,
                "For each Skill, compare the commit in its origin with the latest commit in the Source: has that Skill's folder changed? "
                    + "If none has, say so and stop. If some have, tell me which Skills, the new commit and any licence change, then wait for my yes.",
                string.Empty,
                "Only after my yes, for each changed Skill:",
                string.Empty,
                "1. Replace its folder with the one from git at the new commit, byte for byte, keeping no old file.",
                "2. In each catalog file that lists it, set its \"origin\" to the new commit, and its \"license\" if that changed. A Pack that gives this Skill its own origin gets the new commit and a new version.",
                "3. Run the validate command from InstallSkillPack.md on the catalog file. For an entry with a \"sha256\", it now prints ERROR S010 with \"its content hash is\" and a value: that is expected. "
                    + "Set \"sha256\" to that value and validate again until that error is gone. A WARN S010 line is a different check. An entry with no \"sha256\" gets none.",
                string.Empty,
                "Then set the new commit and fetchedAt in the Source's source.json. Leave the \"origin\" and \"sha256\" of every other entry as they are, downloaded or not: the two only ever change together.",
            ],
            prompt.Split('\n'));
    }

    /// <summary>Drawn as chat draws it, each Skill of the update request keeps its own fields, with full paths and no link.</summary>
    [Fact]
    public void AskChiefUpdate_RenderedAsChat_NestsEachSkillsFieldsWithFullPaths()
    {
        const string Sources = @"C:\Huddle Data\.huddle\_x\SkillSources";
        const string Catalog = Sources + @"\catalogs\extra.skillcatalog.json";
        const string Folder = Sources + @"\downloads\alpha";
        FakeLibraryNoteResolver library = new(resolvePath: static path => new LibraryReference("skill-sources", "x.md", Exists: true));
        string pin = new('a', 64);
        string prompt = Builder().AskChiefUpdate("local/test", [new("alpha", Catalog, "https://github.com/o/r/tree/abc/skills/alpha", Folder, pin)], Sources + @"\SKILLS.md");

        string html = MarkdownRenderer.ToHtml(prompt, tasks: null, library: (ILibraryReferenceResolver)library);

        using IHtmlDocument document = new HtmlParser().ParseDocument(html);
        Assert.Equal(
            [$"Catalog file: \"{Catalog}\"", "Origin: https://github.com/o/r/tree/abc/skills/alpha", $"Folder: \"{Folder}\"", $"sha256: {pin}"],
            document.QuerySelectorAll("li li").Select(static item => item.TextContent.Trim()));
        Assert.Empty(document.QuerySelectorAll("a.library-ref"));
    }

    /// <summary>Needs setup writes one line per missing Pack or Skill.</summary>
    [Fact]
    public void NeedsSetup_MissingRule()
    {
        MissingItem[] missing =
        [
            new("msbuild-authoring", true, ItemState.NotDownloaded, "r", "MSBuild Authoring", null),
            new("code-review-and-quality", false, ItemState.NotDownloaded, "r", "code-review-and-quality", "addyosmani-agent-skills"),
            new("orphan", false, ItemState.Broken, "r", "orphan", null),
        ];

        string prompt = Builder().NeedsSetup("reviewer", "Reviewer", missing);

        Assert.Contains("Pack \"MSBuild Authoring\" (msbuild-authoring)\nSkill \"code-review-and-quality\" (catalog addyosmani-agent-skills)\nSkill \"orphan\" (not in any catalog)", prompt, StringComparison.Ordinal);
    }

    /// <summary>Every default starts by telling the tool to read the install file, is 5 to 15 lines, and leaves no
    /// placeholder once a builder method has rendered it.</summary>
    [Fact]
    public void Defaults_StartWithInstallFileAndAreShort()
    {
        SkillPromptBuilder builder = Builder();
        string[] prompts =
        [
            builder.Add("x", "y"),
            builder.FindForRole("dev", "Developer", "z"),
            builder.Update([]),
            builder.Fix("Packs", "p", "Broken", []),
            builder.FetchSkill("docx", "c", "p", "o"),
            builder.NeedsSetup("dev", "Developer", [new MissingItem("a", true, ItemState.NotDownloaded, "r", "A", null)]),
        ];

        Assert.All(prompts, static prompt =>
        {
            Assert.StartsWith("Read the file at ", prompt, StringComparison.Ordinal);
            Assert.InRange(prompt.Split('\n').Length, 5, 15);
            Assert.DoesNotMatch(Placeholder(), prompt);
        });
    }

    /// <summary>The eight keys are in prompts.default.json and sit in the two new Settings groups.</summary>
    [Fact]
    public void Defaults_InDefaultsFileAndGrouped()
    {
        string[] keys = ["installSkillPack.body", "skillPrompt.add", "skillPrompt.findForRole", "skillPrompt.update", "skillPrompt.fix", "skillPrompt.fetchSkill", "skillPrompt.needsSetup", "skillPrompt.askChiefInstall", "skillPrompt.askChiefUpdate"];
        string file = Path.Combine(AppContext.BaseDirectory, "prompts.default.json");
        using JsonDocument defaults = JsonDocument.Parse(File.ReadAllText(file));

        Assert.All(keys, key =>
        {
            Assert.True(defaults.RootElement.TryGetProperty(key, out _), key);
            PromptDefinition definition = PromptCatalog.All.Single(item => item.Key == key);
            Assert.All(definition.Placeholders, static placeholder => Assert.Matches(Placeholder(), placeholder));
            Assert.Subset(definition.Placeholders.ToHashSet(StringComparer.Ordinal), definition.RequiredPlaceholders.ToHashSet(StringComparer.Ordinal));
        });
    }

    [GeneratedRegex(@"\{\{[a-zA-Z]+\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();
}

/// <summary>Pins <see cref="PathFormats"/> (§6.8, "Copy path formats"): the three formats and every edge case.</summary>
public sealed class PathFormatsTests
{
    /// <summary>The table of §6.8, one row per input and format.</summary>
    [Theory]
    [InlineData(@"E:\Huddle\App_Data\InstallSkillPack.md", PathFormat.Windows, @"E:\Huddle\App_Data\InstallSkillPack.md")]
    [InlineData(@"E:\Huddle\App_Data\InstallSkillPack.md", PathFormat.ForwardSlashes, "E:/Huddle/App_Data/InstallSkillPack.md")]
    [InlineData(@"E:\Huddle\App_Data\InstallSkillPack.md", PathFormat.Wsl, "/mnt/e/Huddle/App_Data/InstallSkillPack.md")]
    [InlineData(@"\\?\C:\x\f.md", PathFormat.Windows, @"C:\x\f.md")]
    [InlineData(@"\\?\C:\x\f.md", PathFormat.ForwardSlashes, "C:/x/f.md")]
    [InlineData(@"\\?\C:\x\f.md", PathFormat.Wsl, "/mnt/c/x/f.md")]
    [InlineData(@"\\server\share\f.md", PathFormat.Windows, @"\\server\share\f.md")]
    [InlineData(@"\\server\share\f.md", PathFormat.ForwardSlashes, "//server/share/f.md")]
    [InlineData(@"\\server\share\f.md", PathFormat.Wsl, "//server/share/f.md")]
    [InlineData(@"\\wsl$\Ubuntu\home\emre\f.md", PathFormat.Wsl, "/home/emre/f.md")]
    [InlineData(@"\\wsl.localhost\Ubuntu\home\emre\f.md", PathFormat.Wsl, "/home/emre/f.md")]
    [InlineData(@"\\wsl$\Ubuntu\home\emre\f.md", PathFormat.ForwardSlashes, "//wsl$/Ubuntu/home/emre/f.md")]
    [InlineData(@"C:\", PathFormat.Windows, @"C:\")]
    [InlineData(@"C:\", PathFormat.ForwardSlashes, "C:/")]
    [InlineData(@"C:\", PathFormat.Wsl, "/mnt/c/")]
    [InlineData("/home/me/f.md", PathFormat.Windows, "/home/me/f.md")]
    [InlineData("/home/me/f.md", PathFormat.Wsl, "/home/me/f.md")]
    [InlineData(@"E:\My Files\f.md", PathFormat.Wsl, "/mnt/e/My Files/f.md")]
    public void Convert_Table(string input, PathFormat format, string expected)
    {
        Assert.Equal(expected, PathFormats.Convert(input, format));
    }

    /// <summary>A path with no drive and no leading slash throws.</summary>
    [Fact]
    public void Convert_RelativePath_Throws()
    {
        Assert.Throws<ArgumentException>(() => PathFormats.Convert(@"relative\f.md", PathFormat.Windows));
    }
}
