using System.Text;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Agents;
using Agency.Huddle.App.Data;
using Agency.Huddle.Seeder.Model;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.Seeder.Writing;

/// <summary>Renders Agent definition files and Skill files. Seeder spec §5, step 6.</summary>
internal static class AgentFileWriter
{
    private const string ChiefOfStaffModel = "opus";

    private const string ChiefOfStaffEffort = "medium";

    /// <summary>Renders <c>Agents/&lt;Name&gt;/&lt;Name&gt;.md</c>.</summary>
    /// <param name="agent">The Agent.</param>
    /// <returns>The file text.</returns>
    internal static string RenderAgent(SeedAgent agent)
    {
        StringBuilder text = new();
        text.Append("---\n");
        text.Append("name: ").Append(Quote(agent.Name)).Append('\n');
        text.Append("title: ").Append(Quote(agent.Title)).Append('\n');
        text.Append("alias: ").Append(Quote(agent.Alias)).Append('\n');
        AppendList(text, "teams", agent.Teams);
        AppendList(text, "skills", agent.Skills);
        text.Append("specialty: ").Append(Quote(agent.Specialty)).Append('\n');
        if (agent.Role is not null)
        {
            text.Append("_role: ").Append(Quote(agent.Role)).Append('\n');
        }

        text.Append("---\n");
        text.Append(agent.Personality.ReplaceLineEndings("\n").Trim()).Append('\n');
        return text.ToString();
    }

    /// <summary>
    /// Renders <c>Agents/&lt;Name&gt;/&lt;Name&gt;.md</c> for the built-in Chief of Staff: Huddle's own default text with only
    /// <c>name</c> and <c>alias</c> replaced, so Huddle adopts it as the current version rather than writing its own.
    /// </summary>
    /// <param name="chief">The Chief of Staff.</param>
    /// <returns>The file text.</returns>
    internal static string RenderChiefOfStaff(SeedChiefOfStaff chief)
    {
        string text = PersonaFrontmatter.WriteScalarField(BuiltinAgent.DefaultText, "name", chief.Name);
        return PersonaFrontmatter.WriteScalarField(text, "alias", chief.Alias);
    }

    /// <summary>Stores the model and effort Huddle gives a Chief of Staff it creates itself (Opus at medium).</summary>
    /// <param name="chief">The Chief of Staff.</param>
    /// <param name="dataDir">The data folder.</param>
    internal static void StoreChiefOfStaffModel(SeedChiefOfStaff chief, string dataDir)
    {
        IOptions<TeamOptions> options = Options.Create(new TeamOptions { DataDir = dataDir });
        try
        {
            new PersonaModelStore(options).Set(chief.Name, ChiefOfStaffModel);
            new PersonaEffortStore(options).Set(chief.Name, ChiefOfStaffEffort);
        }
        finally
        {
            // A pooled connection keeps team.db open, and a rerun's wipe would then fail.
            SqliteConnection.ClearPool(new SqliteConnection($"Data Source={Path.Combine(dataDir, "team.db")}"));
        }
    }

    /// <summary>Renders <c>Skills/&lt;name&gt;/SKILL.md</c>.</summary>
    /// <param name="skill">The Skill.</param>
    /// <returns>The file text.</returns>
    internal static string RenderSkill(SeedSkill skill) =>
        $"---\nname: {skill.Name}\ndescription: {skill.Description}\n---\n{skill.Body.ReplaceLineEndings("\n").Trim()}\n";

    private static void AppendList(StringBuilder text, string key, IReadOnlyList<string> values)
    {
        if (values.Count > 0)
        {
            text.Append(key).Append(": [").Append(string.Join(", ", values.Select(Quote))).Append("]\n");
        }
    }

    private static string Quote(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
