using Agency.Huddle.App.Prompts;
using Agency.Huddle.SkillPacks.Checking;
using Agency.Huddle.SkillPacks.Resolving;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Agency.Huddle.App.SkillSources;

/// <summary>Builds every prompt the Human copies into their AI tool (§6.8), through <see cref="IPromptSource"/> so Settings ›
/// Prompts can reword each one. Typed text becomes one capped line; findings become an indented block. It returns text and
/// talks to nothing.</summary>
internal sealed partial class SkillPromptBuilder(IPromptSource prompts, IInstallFileLocation installFile)
{
    /// <summary>The folder under the Skill Sources folder that the Chief of Staff downloads Skills into (ADR-0110).</summary>
    public const string DownloadsFolderName = "downloads";

    /// <summary>The built-in Skill whose settings <see cref="FillInstallSkill"/> fills in.</summary>
    public const string InstallSkillName = "install-skill";

    private const int MaxWhere = 500;
    private const int MaxPurpose = 300;
    private const int MaxProblems = 20;
    private const int MaxProblemLine = 300;
    private const string Indent = "    ";

    /// <summary>The install file's path as every prompt gives it, unquoted.</summary>
    private string InstallPath => FullPaths.Windows(installFile.InstallFilePath);

    /// <summary><b>Copy prompt</b> on a moved Source: add Skills from where it moved to.</summary>
    public string Add(string where, string? purpose)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(where);
        return this.Render("skillPrompt.add", new()
        {
            ["{{where}}"] = OneLine(where, MaxWhere),
            ["{{purposeLine}}"] = PurposeLine("What they are for: ", purpose),
        });
    }

    /// <summary><b>Copy fix prompt</b> on a Broken or Not downloaded row.</summary>
    public string Fix(string table, string localPath, string state, IReadOnlyList<Finding> findings)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(localPath);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(findings);
        return this.Render("skillPrompt.fix", new()
        {
            ["{{table}}"] = OneLine(table, MaxPurpose),
            ["{{localPath}}"] = OneLine(localPath, MaxWhere),
            ["{{state}}"] = OneLine(state, MaxPurpose),
            ["{{problems}}"] = Problems(findings),
        });
    }

    /// <summary><b>Copy prompt</b> beside a Not downloaded Skill.</summary>
    public string FetchSkill(string skillName, string catalogId, string? catalogPath, string? origin)
    {
        ArgumentNullException.ThrowIfNull(skillName);
        ArgumentNullException.ThrowIfNull(catalogId);
        return this.Render("skillPrompt.fetchSkill", new()
        {
            ["{{skillName}}"] = OneLine(skillName, MaxPurpose),
            ["{{catalogId}}"] = OneLine(catalogId, MaxPurpose),
            ["{{catalogPath}}"] = string.IsNullOrWhiteSpace(catalogPath) ? "(no path on this computer)" : OneLine(catalogPath, MaxWhere),
            ["{{origin}}"] = string.IsNullOrWhiteSpace(origin) ? "(unknown)" : OneLine(origin, MaxWhere),
        });
    }

    /// <summary><b>Ask Chief of Staff to Install</b>: the Message posted for the Chief, listing the ticked Skills, with the two
    /// settings the install-skill Skill asks for (ADR-0110). Downloads go in <c>downloads</c> under the Skill Sources folder.
    /// Each Skill is a nested list, and the Message is drawn as Markdown in the Room, so each path is filled in as
    /// <see cref="ShownPath"/> writes it.</summary>
    public string AskChiefInstall(IReadOnlyList<ChiefInstallSkill> skills, string skillSourcesDir, string registryPath)
    {
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentException.ThrowIfNullOrWhiteSpace(skillSourcesDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(registryPath);
        (string skillFolder, string registryFile, string installPath) = this.InstallSettings(skillSourcesDir, registryPath);
        return this.Render("skillPrompt.askChiefInstall", new()
        {
            ["{{requestedSkills}}"] = string.Join('\n', skills.Select(InstallLines)),
            ["{{skillFolder}}"] = ShownPath(skillFolder),
            ["{{registryPath}}"] = ShownPath(registryFile),
            ["{{installFile}}"] = ShownPath(installPath),
        });
    }

    /// <summary>The <c>install-skill</c> Skill's text with <c>&lt;SKILL_FOLDER&gt;</c>, <c>&lt;SKILLS_MD&gt;</c> and
    /// <c>&lt;INSTALL_FILE&gt;</c> replaced by the values <see cref="AskChiefInstall"/> gives, without the quotes a chat
    /// Message needs. A placeholder is filled only while a table cell still holds it: a Human's override that typed a value
    /// there is left as written, other mentions of that placeholder included.</summary>
    /// <param name="text">The Skill's <c>SKILL.md</c>.</param>
    /// <param name="skillSourcesDir">The Skill Sources folder.</param>
    /// <param name="registryPath">SKILLS.md.</param>
    public string FillInstallSkill(string text, string skillSourcesDir, string registryPath)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(skillSourcesDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(registryPath);
        (string skillFolder, string registryFile, string installPath) = this.InstallSettings(skillSourcesDir, registryPath);
        HashSet<string> cells = new(
            text.Split('\n')
                .Where(static line => line.StartsWith('|'))
                .SelectMany(static line => line.Split('|'))
                .Select(static cell => cell.Trim().Trim('`')),
            StringComparer.Ordinal);
        (string Placeholder, string Value)[] settings =
            [("<SKILL_FOLDER>", skillFolder), ("<SKILLS_MD>", registryFile), ("<INSTALL_FILE>", installPath)];
        return settings
            .Where(setting => cells.Contains(setting.Placeholder))
            .Aggregate(text, static (filled, setting) => filled.Replace(setting.Placeholder, setting.Value, StringComparison.Ordinal));
    }

    /// <summary>The three settings the install-skill Skill asks for: the downloads folder, the registry file and the install
    /// file.</summary>
    private (string SkillFolder, string RegistryFile, string InstallFile) InstallSettings(string skillSourcesDir, string registryPath) =>
        (Path.Combine(skillSourcesDir, DownloadsFolderName), registryPath, this.InstallPath);

    /// <summary>One Skill of the install request: its name, then its catalog, catalog file and origin.</summary>
    private static string InstallLines(ChiefInstallSkill skill)
    {
        return string.Join('\n',
            $"- {OneLine(skill.Name, MaxPurpose)}",
            $"  - Catalog: {OneLine(skill.CatalogId, MaxPurpose)}",
            $"  - Catalog file: {ShownPath(OneLine(skill.CatalogPath, MaxWhere))}",
            $"  - Origin: {ShownOrigin(skill.Origin)}");
    }

    /// <summary><b>Ask Chief of Staff to check for updates</b>: the Message posted for the Chief with one Source's downloaded
    /// Skills (ADR-0110). Each Skill is a nested list, and paths are filled in as <see cref="ShownPath"/> writes them.</summary>
    public string AskChiefUpdate(string sourceId, IReadOnlyList<ChiefUpdateSkill> skills, string registryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentException.ThrowIfNullOrWhiteSpace(registryPath);
        return this.Render("skillPrompt.askChiefUpdate", new()
        {
            ["{{sourceId}}"] = ShownSourceId(sourceId),
            ["{{downloadedSkills}}"] = string.Join('\n', skills.Select(UpdateLines)),
            ["{{registryPath}}"] = ShownPath(registryPath),
            ["{{installFile}}"] = ShownPath(this.InstallPath),
        });
    }

    /// <summary>One Skill of the update check: its name, then its catalog file, origin, folder and <c>sha256</c>.</summary>
    private static string UpdateLines(ChiefUpdateSkill skill)
    {
        return string.Join('\n',
            $"- {OneLine(skill.Name, MaxPurpose)}",
            $"  - Catalog file: {ShownPath(OneLine(skill.CatalogPath, MaxWhere))}",
            $"  - Origin: {ShownOrigin(skill.Origin)}",
            $"  - Folder: {ShownPath(OneLine(skill.Folder, MaxWhere))}",
            $"  - sha256: {ShownSha256(skill.Sha256)}");
    }

    /// <summary>The <c>sha256</c> line's value: the entry's own in a code span, or that the entry has none, so the Chief of
    /// Staff does not have to find it in the catalog file.</summary>
    private static string ShownSha256(string? sha256) =>
        sha256 is null ? "none (the catalog entry has no \"sha256\")" : CodeSpan(OneLine(sha256, MaxWhere));

    /// <summary>A path for a chat Message: quoted, inside a code span. The chat renderer shows a bare path, or a code span
    /// holding exactly a path, as a link with only the file's name; the quotes keep the whole path on screen as text, and
    /// the code span keeps Markdown from eating its backslashes.</summary>
    private static string ShownPath(string path) => CodeSpan($"\"{path}\"");

    /// <summary>Text in a code span it cannot close: the fence is one backtick longer than the longest run in the text, with
    /// the space Markdown drops again when the text starts or ends with one.</summary>
    private static string CodeSpan(string text)
    {
        int longest = 0;
        int run = 0;
        foreach (char c in text)
        {
            run = c == '`' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        string fence = new('`', longest + 1);
        string pad = text.StartsWith('`') || text.EndsWith('`') ? " " : string.Empty;
        return $"{fence}{pad}{text}{pad}{fence}";
    }

    /// <summary>A Source id as it is when it follows the rule; any other text a catalog gave as its Source is encoded.</summary>
    private static string ShownSourceId(string sourceId)
    {
        string line = OneLine(sourceId, MaxPurpose);
        return SourceId.IsValid(line) ? line : Encoded(line);
    }

    /// <summary>The <c>origin</c> line's value: a web address with every character that Markdown or a mention would read, or
    /// that a reader could not see, percent-encoded (the Message is posted as the Human); a folder as
    /// <see cref="ShownPath"/>.</summary>
    private static string ShownOrigin(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin))
        {
            return "(unknown)";
        }

        string line = OneLine(origin, MaxWhere);
        return line.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || line.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? Encoded(line)
            : ShownPath(line);
    }

    /// <summary>A web address with only the characters an ordinary address needs left as they are. Markdown still reads
    /// three of those (<c>&amp;#64;</c> is drawn as <c>@</c>, <c>_a_</c> and <c>~~a~~</c> as formatting), and encoding
    /// <c>&amp;</c> would change which address it is, so a text holding one of the three goes in a code span.</summary>
    private static string Encoded(string address)
    {
        StringBuilder shown = new(address.Length);
        foreach (Rune rune in address.EnumerateRunes())
        {
            // The ellipsis is the cut OneLine makes.
            bool keep = rune.IsAscii
                ? Rune.IsLetterOrDigit(rune) || "-._~:/?#=&%+,;!$'".Contains((char)rune.Value)
                : rune.Value == '…';
            _ = shown.Append(keep ? rune.ToString() : Uri.EscapeDataString(rune.ToString()));
        }

        string result = shown.ToString();
        return result.AsSpan().IndexOfAny('&', '~', '_') < 0 ? result : CodeSpan(result);
    }

    /// <summary><b>Add another</b>: the Message posted for the Chief of Staff, asking it to list the Skills of the repository a
    /// link means in a catalog, installing none (ADR-0110). The link is encoded as a web origin is, and never cut.</summary>
    /// <param name="link">The link, as <see cref="SkillLink"/> read it.</param>
    /// <param name="skillSourcesDir">The Skill Sources folder.</param>
    /// <param name="registryPath">SKILLS.md.</param>
    public string AskChiefAddCatalog(string link, string skillSourcesDir, string registryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(link);
        ArgumentException.ThrowIfNullOrWhiteSpace(skillSourcesDir);
        ArgumentException.ThrowIfNullOrWhiteSpace(registryPath);
        return this.Render("skillPrompt.askChiefAddCatalog", new()
        {
            ["{{link}}"] = Encoded(link),
            ["{{skillSourcesDir}}"] = ShownPath(skillSourcesDir),
            ["{{registryPath}}"] = ShownPath(registryPath),
            ["{{installFile}}"] = ShownPath(this.InstallPath),
        });
    }

    /// <summary><b>Copy prompt</b> on a Needs setup draft in Build a team.</summary>
    public string NeedsSetup(string roleId, string roleTitle, IReadOnlyList<MissingItem> missing)
    {
        ArgumentNullException.ThrowIfNull(roleId);
        ArgumentNullException.ThrowIfNull(roleTitle);
        ArgumentNullException.ThrowIfNull(missing);
        string lines = string.Join('\n', missing.Select(MissingLine));
        return this.Render("skillPrompt.needsSetup", new()
        {
            ["{{roleId}}"] = OneLine(roleId, MaxPurpose),
            ["{{roleTitle}}"] = OneLine(roleTitle, MaxPurpose),
            ["{{missing}}"] = lines,
        });
    }

    /// <summary>One <c>{{missing}}</c> line: <c>Skill "name" (catalog id)</c> or <c>Skill "name" (not in any catalog)</c>.</summary>
    private static string MissingLine(MissingItem item)
    {
        return item.CatalogId is { } catalog ? $"Skill \"{item.Name}\" (catalog {catalog})" : $"Skill \"{item.Name}\" (not in any catalog)";
    }

    /// <summary>Text the Human typed as one line: control characters dropped, white space runs one space, trimmed, cut at
    /// <paramref name="max"/> with an ellipsis.</summary>
    internal static string OneLine(string text, int max)
    {
        string flat = WhiteSpace().Replace(new string([.. text.Where(static c => !char.IsControl(c) || char.IsWhiteSpace(c))]), " ").Trim();
        return flat.Length <= max ? flat : flat[..(max - 1)].TrimEnd() + "…";
    }

    /// <summary>The <c>{{purposeLine}}</c>: the prefix and the purpose with one final full stop; empty when blank.</summary>
    private static string PurposeLine(string prefix, string? purpose)
    {
        if (string.IsNullOrWhiteSpace(purpose))
        {
            return string.Empty;
        }

        string text = OneLine(purpose, MaxPurpose).TrimEnd('.');
        return $"{prefix}{text}.";
    }

    /// <summary>The <c>{{problems}}</c> block: errors first, at most 20, each on one indented line.</summary>
    private static string Problems(IReadOnlyList<Finding> findings)
    {
        if (findings.Count == 0)
        {
            return Indent + "(none recorded)";
        }

        List<Finding> ordered = [.. findings.OrderByDescending(static finding => finding.Severity)];
        StringBuilder text = new();
        foreach (Finding finding in ordered.Take(MaxProblems))
        {
            string severity = finding.Severity == Severity.Error ? "ERROR" : "WARN";
            string line = OneLine($"{severity} {finding.Code} {finding.File}: {finding.Message}", MaxProblemLine);
            text.Append(Indent).Append(line).Append('\n');
        }

        if (ordered.Count > MaxProblems)
        {
            text.Append(Indent).Append(string.Create(CultureInfo.InvariantCulture, $"… and {ordered.Count - MaxProblems} more; run validate on the row's path."));
        }

        return text.ToString().TrimEnd('\n');
    }

    /// <summary>Renders a key with the install file filled in, unless <paramref name="values"/> already holds it, then tidies
    /// the result.</summary>
    private string Render(string key, Dictionary<string, string> values)
    {
        string path = this.InstallPath;
        _ = values.TryAdd("{{installFile}}", path.Any(char.IsWhiteSpace) ? $"\"{path}\"" : path);
        return Tidy(prompts.Render(key, values));
    }

    /// <summary>Trailing spaces trimmed from each line, three or more line breaks made two, the end trimmed.</summary>
    internal static string Tidy(string text)
    {
        string lines = string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Select(static line => line.TrimEnd()));
        return ManyBreaks().Replace(lines, "\n\n").TrimEnd();
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex WhiteSpace();

    [GeneratedRegex(@"\n{3,}", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ManyBreaks();
}
