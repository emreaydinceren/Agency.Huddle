namespace Agency.Huddle.App.Acp.Tools;

using System.Text.Json.Nodes;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.Teams;

/// <summary>Returns a held Skill's body, or one of its supporting files, to the calling Agent (Spec §6.6). The
/// <c>install-skill</c> body has this Huddle's paths filled in on each call (ADR-0110).</summary>
internal sealed class ReadSkillTool(
    SkillStore skills,
    PersonaStore personas,
    string callerPersonaName,
    IPromptSource prompts,
    SkillRegistry registry,
    SkillPromptBuilder skillPrompts,
    BuiltinRoleSkills? roleSkills = null) : IAppTool
{
    private const string SkillMdFileName = "SKILL.md";

    public string Name => "read_skill";

    public string Description => prompts.Render("tool.readSkill.description");

    public JsonObject InputSchema => new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["name"] = new JsonObject { ["type"] = "string" },
            ["file"] = new JsonObject { ["type"] = "string" },
        },
        ["required"] = new JsonArray { "name" },
    };

    public Task<string> InvokeAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        if (!TaskToolText.TryGetString(arguments, "name", out string? name, out string nameRefusal))
        {
            return Task.FromResult(nameRefusal);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return Task.FromResult("The 'name' argument is required and must be the Skill's name.");
        }

        // Holding a Skill is checked live, against the CURRENT Persona entry, never a list captured
        // at construction: a Skill removed from a Persona's frontmatter is refused on the very next
        // call, even before the restart that follows lands (Spec §6.6 Implementation notes).
        var entry = personas.ResolveByNameOrAlias(callerPersonaName);
        // A built-in Skill of the Agent's role is held without being in its file (ADR-0115).
        IReadOnlyList<string> heldSkills = roleSkills is not null && entry is not null
            ? roleSkills.Effective(entry.Role, entry.Teams, entry.Skills)
            : entry?.Skills ?? [];
        if (!heldSkills.Contains(name, StringComparer.Ordinal))
        {
            return Task.FromResult(heldSkills.Count == 0
                ? $"You do not hold the Skill '{name}'. You hold no Skills."
                : $"You do not hold the Skill '{name}'. Your Skills: {string.Join(", ", heldSkills)}.");
        }

        var skill = skills.Get(name);
        if (skill is null)
        {
            return Task.FromResult($"The Skill '{name}' does not exist.");
        }

        if (!TaskToolText.TryGetString(arguments, "file", out string? file, out string fileRefusal))
        {
            return Task.FromResult(fileRefusal);
        }

        if (string.IsNullOrWhiteSpace(file))
        {
            file = SkillMdFileName;
        }

        var text = skills.ReadFile(name, file);
        if (text is null)
        {
            return Task.FromResult($"The Skill '{name}' has no file '{file}'. Its files: {string.Join(", ", skill.Files)}.");
        }

        if (string.Equals(file, SkillMdFileName, StringComparison.Ordinal))
        {
            text = this.SkillMdBody(name, text);
        }

        var others = skill.Files.Where(other => !string.Equals(other, file, StringComparison.Ordinal)).ToList();
        var also = others.Count > 0 ? $" · also: {string.Join(", ", others)}" : string.Empty;

        return Task.FromResult($"[Skill: {name} · file: {file}{also}]\n\n{text}");
    }

    /// <summary><c>SKILL.md</c> as served. The frontmatter is stripped: the model already has the Skill's name and
    /// description (from the Skill Index, or from list_agents' job description). The <c>install-skill</c> settings are
    /// read on each call, so a moved Skill Sources folder is followed without a restart.</summary>
    private string SkillMdBody(string name, string text)
    {
        var (_, body) = PersonaFrontmatter.Parse(text);
        return string.Equals(name, SkillPromptBuilder.InstallSkillName, StringComparison.Ordinal)
            ? skillPrompts.FillInstallSkill(body, registry.SkillSourcesDir, registry.RegistryPath)
            : body;
    }
}
