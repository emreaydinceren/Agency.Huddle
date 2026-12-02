namespace Agency.Huddle.App.Acp.Tools;

using System.Text;
using System.Text.Json.Nodes;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Contracts;

/// <summary>
/// Lists every Agent in one list: each Persona, then any registered Agent that has no Persona. Online
/// state is left out on purpose: a caller needs who exists and what each is for, not who is connected. Each entry carries
/// its job description composed from its Persona's frontmatter (see <see cref="PersonaFrontmatter"/>),
/// which includes the job title (its role) and the Teams it is enlisted in. An optional <c>team</c>
/// argument narrows the list to that Team's members.
/// </summary>
internal sealed class ListAgentsTool(ITeamDirectory teamDirectory, PersonaStore personaStore, ITeamCatalog teams, IPromptSource prompts) : IAppTool
{
    public string Name => "list_agents";

    public string Description => prompts.Render("tool.listAgents.description");

    public JsonObject InputSchema => new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["team"] = new JsonObject { ["type"] = "string" },
        },
        ["required"] = new JsonArray(),
    };

    public async Task<string> InvokeAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        string? team = ReadTeam(arguments);
        if (team is not null && teams.Find(team) is null)
        {
            return $"No Team called '{team}'. Call list_agents with no team to see every Agent and the Teams each one is in.";
        }

        var users = await teamDirectory.GetUsersAsync(cancellationToken).ConfigureAwait(false);
        List<User> registered = users.Where(u => u.Kind == UserKind.Agent).ToList();
        List<string> names = personaStore.ListNames().Where(name => this.IsInScope(name, team)).ToList();
        if (team is null)
        {
            // A registered Agent whose Persona file is gone still exists to the chat, so it stays listed, without a description.
            names.AddRange(registered.Select(user => user.Name).Where(name => this.FindEntry(name) is null));
        }

        StringBuilder builder = new("Agents:");
        if (names.Count == 0)
        {
            builder.Append(" none");
        }

        foreach (string name in names)
        {
            builder.Append("\n- ").Append(name);
            this.AppendJobDescription(builder, name);
        }

        return builder.ToString();
    }

    /// <summary>Reads the optional <c>team</c> argument.</summary>
    /// <param name="arguments">The tool arguments.</param>
    /// <returns>The trimmed Team name, or <see langword="null"/> when the argument is absent, not text or blank.</returns>
    private static string? ReadTeam(JsonObject arguments)
    {
        if (arguments["team"] is not JsonValue value || !value.TryGetValue(out string? text) || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Trim();
    }

    /// <summary>Finds a Persona's index entry by name, ignoring case.</summary>
    /// <param name="personaName">The Persona's name.</param>
    /// <returns>The entry, or <see langword="null"/> when no Persona has that name.</returns>
    private PersonaEntry? FindEntry(string personaName) =>
        personaStore.Entries.FirstOrDefault(entry => string.Equals(entry.Name, personaName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether the named Persona is listed: always without a Team filter, otherwise only when it carries that Team's label.</summary>
    /// <param name="personaName">The Persona's name.</param>
    /// <param name="team">The Team filter, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the Persona belongs in the listing.</returns>
    private bool IsInScope(string personaName, string? team) =>
        team is null || (this.FindEntry(personaName)?.Teams.Contains(team, StringComparer.OrdinalIgnoreCase) ?? false);

    /// <summary>Appends a Persona's composed job description, indented under its bullet, if it has one.</summary>
    private void AppendJobDescription(StringBuilder builder, string personaName)
    {
        var persona = personaStore.Get(personaName);
        if (persona is null)
        {
            return;
        }

        var jobDescription = PersonaFrontmatter.ComposeJobDescription(persona.Text);
        if (jobDescription.Length == 0)
        {
            return;
        }

        foreach (var line in jobDescription.Split('\n'))
        {
            builder.Append('\n').Append("  ").Append(line);
        }
    }
}