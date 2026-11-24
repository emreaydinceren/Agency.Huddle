using System.Text;
using System.Text.RegularExpressions;
using Agency.Huddle.App.Skills;
using Agency.Huddle.SkillPacks.Folders;

namespace Agency.Huddle.Tests.Skills;

/// <summary>
/// Pins the built-in <c>huddle-guide</c> Skill: its pages are the User Guide in <c>docs/</c>, embedded
/// from there, so the Chief of Staff answers questions about Huddle from the same text a Human reads.
/// </summary>
public sealed partial class HuddleGuideSkillTests
{
    private const string SkillName = "huddle-guide";

    private const string IndexPage = "Huddle.UserGuide.md";

    /// <summary>The guide's pages in the repository, by file name: the index page and every page under <c>docs/UserGuide/</c>, with line endings as <c>\n</c>.</summary>
    /// <returns>File name to text.</returns>
    private static Dictionary<string, string> RepoPages()
    {
        string root = RepoRoot();
        Dictionary<string, string> pages = new(StringComparer.Ordinal)
        {
            [IndexPage] = Normalise(File.ReadAllText(Path.Combine(root, "docs", IndexPage))),
        };

        foreach (string path in Directory.GetFiles(Path.Combine(root, "docs", "UserGuide"), "*.md"))
        {
            pages[Path.GetFileName(path)] = Normalise(File.ReadAllText(path));
        }

        return pages;
    }

    /// <summary>Walks up from the test binary to the directory holding <c>Huddle.slnx</c>.</summary>
    /// <returns>The repository root.</returns>
    private static string RepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Huddle.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find Huddle.slnx above '{AppContext.BaseDirectory}'.");
    }

    /// <summary>Line endings to <c>\n</c>, the way the catalog reads a file.</summary>
    /// <param name="text">The file text.</param>
    /// <returns>The text with <c>\r\n</c> replaced.</returns>
    private static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>The page names the SKILL.md table lists: the first back-ticked <c>.md</c> name of each table row.</summary>
    /// <param name="skillText">The text of <c>SKILL.md</c>.</param>
    /// <returns>The page names.</returns>
    private static HashSet<string> TableRows(string skillText)
    {
        HashSet<string> rows = new(StringComparer.Ordinal);
        foreach (Match match in TableRow().Matches(skillText))
        {
            rows.Add(match.Groups["page"].Value);
        }

        return rows;
    }

    [GeneratedRegex(@"^\|\s*`(?<page>[^`]+\.md)`\s*\|", RegexOptions.Multiline | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex TableRow();

    /// <summary>The catalog holds <c>huddle-guide</c> with <c>SKILL.md</c> and every guide page in the repository, each equal to its source text.</summary>
    [Fact]
    public void All_HuddleGuide_HoldsEveryGuidePageEqualToTheRepositoryFile()
    {
        Assert.Contains(SkillName, SkillCatalog.All.Keys);
        IReadOnlyDictionary<string, string> files = SkillCatalog.All[SkillName];
        Dictionary<string, string> pages = RepoPages();

        HashSet<string> expected = new(pages.Keys, StringComparer.Ordinal) { "SKILL.md" };
        Assert.Equal(expected.Order(StringComparer.Ordinal), files.Keys.Order(StringComparer.Ordinal));
        foreach ((string name, string text) in pages)
        {
            Assert.Equal(text, files[name]);
        }
    }

    /// <summary>Every embedded guide page has a row in the SKILL.md table and every row names an embedded page, so a new page without a row fails.</summary>
    [Fact]
    public void SkillMd_TableRows_MatchTheEmbeddedPagesExactly()
    {
        IReadOnlyDictionary<string, string> files = SkillCatalog.All[SkillName];

        HashSet<string> rows = TableRows(files["SKILL.md"]);
        HashSet<string> pages = files.Keys.Where(static name => !string.Equals(name, "SKILL.md", StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(pages.Except(rows, StringComparer.Ordinal));
        Assert.Empty(rows.Except(pages, StringComparer.Ordinal));
    }

    /// <summary>The <c>huddle-guide</c> Skill passes <see cref="SkillValidator"/> with no issue, grants no tools, and every file is within the size limit.</summary>
    [Fact]
    public void HuddleGuide_IsValid_GrantsNoTools_AndEveryFileFitsTheLimit()
    {
        IReadOnlyDictionary<string, string> files = SkillCatalog.All[SkillName];

        SkillValidation validation = SkillValidator.Validate(SkillName, files);

        Assert.Empty(validation.Issues);
        Assert.Empty(validation.Tools);
        Assert.StartsWith("Use when the Human asks", validation.Description, StringComparison.Ordinal); // contains-ok: the opening words of the description are what an Agent matches on
        foreach ((string name, string text) in files)
        {
            int bytes = Encoding.UTF8.GetByteCount(text);
            Assert.True(bytes <= SkillFolderValidator.MaxFileSizeBytes, $"'{name}' is {bytes} bytes; the limit is {SkillFolderValidator.MaxFileSizeBytes}.");
        }
    }
}
