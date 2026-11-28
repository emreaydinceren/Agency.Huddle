using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Radar;

/// <summary>
/// The <c>radar</c> tool (Feed spec §6.15): an Agent adds, lists, updates and closes the things on the Human's radar. One tool with a
/// <c>command</c>, like <c>jobs</c>. The caller's name is bound at construction, so the actor is never an argument. Never throws for an
/// expected failure; every refusal is one line the Agent can act on.
/// </summary>
/// <param name="store">The radar's table.</param>
/// <param name="scopes">Turns a Team and Project into the scope key an item is stored under.</param>
/// <param name="catalog">Checks that a named Team and Project exist.</param>
/// <param name="prompts">Supplies the description.</param>
/// <param name="agentName">The calling Agent's name.</param>
internal sealed class RadarTool(RadarStore store, FeedScopes scopes, ITeamCatalog catalog, IPromptSource prompts, string agentName) : IAppTool
{
    /// <summary>The longest title, in characters.</summary>
    internal const int MaxTitleLength = 120;

    /// <summary>The longest detail, in characters.</summary>
    internal const int MaxDetailLength = 500;

    private const string DateFormat = "yyyy-MM-dd";

    /// <inheritdoc />
    public string Name => "radar";

    /// <inheritdoc />
    public string Description => prompts.Render("tool.radar.description");

    /// <inheritdoc />
    public JsonObject InputSchema => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["command"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray { "add", "list", "update", "close" } },
            ["id"] = new JsonObject { ["type"] = "integer" },
            ["title"] = new JsonObject { ["type"] = "string", ["maxLength"] = MaxTitleLength },
            ["detail"] = new JsonObject { ["type"] = "string", ["maxLength"] = MaxDetailLength },
            ["date"] = new JsonObject { ["type"] = "string" },
            ["team"] = new JsonObject { ["type"] = "string" },
            ["project"] = new JsonObject { ["type"] = "string" },
        },
        ["required"] = new JsonArray { "command" },
    };

    /// <inheritdoc />
    public Task<string> InvokeAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (!TaskToolText.TryGetRequiredString(arguments, "command", out string? command, out string refusal))
        {
            return Task.FromResult(refusal);
        }

        string result = command.Trim() switch
        {
            "add" => this.Add(arguments),
            "list" => this.List(arguments),
            "update" => this.Update(arguments),
            "close" => this.Close(arguments),
            _ => "'command' must be add, list, update or close.",
        };
        return Task.FromResult(result);
    }

    private string Add(JsonObject arguments)
    {
        if (!TaskToolText.TryGetRequiredString(arguments, "title", out string? title, out string refusal)
            || !TryText(arguments, "detail", MaxDetailLength, out string? detail, out refusal)
            || !TryDate(arguments, out DateOnly? on, out _, out refusal)
            || !this.TryScope(arguments, out string? team, out string? project, out refusal))
        {
            return refusal;
        }

        string line = OneLine(title);
        if (line.Length > MaxTitleLength)
        {
            return string.Create(CultureInfo.InvariantCulture, $"'title' is longer than {MaxTitleLength} characters.");
        }

        if (on is { } day && day < store.Today)
        {
            return "'date' is in the past. A dated item shows until its day has passed.";
        }

        RadarItem item = store.Add(scopes.KeyOf(team, project), team, project, line, detail, on, agentName);
        return string.Create(CultureInfo.InvariantCulture, $"Added radar item {item.Id}: {Describe(item)}");
    }

    private string List(JsonObject arguments)
    {
        if (!this.TryScope(arguments, out string? team, out string? project, out string refusal))
        {
            return refusal;
        }

        IReadOnlyList<RadarItem> items = store.Open(this.KeysOf(team, project));
        if (items.Count == 0)
        {
            return "Nothing is on the radar.";
        }

        StringBuilder text = new();
        foreach (RadarItem item in items)
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"{item.Id}: {Describe(item)}").Append('\n');
            if (item.Detail is { } detail)
            {
                _ = text.Append("   ").Append(detail.ReplaceLineEndings(" ")).Append('\n');
            }
        }

        return text.ToString().TrimEnd('\n');
    }

    private string Update(JsonObject arguments)
    {
        if (!this.TryFind(arguments, out RadarItem? item, out string refusal)
            || !TaskToolText.TryGetString(arguments, "title", out string? title, out refusal)
            || !TryText(arguments, "detail", MaxDetailLength, out string? detail, out refusal)
            || !TryDate(arguments, out DateOnly? on, out bool dateGiven, out refusal))
        {
            return refusal;
        }

        string line = string.IsNullOrWhiteSpace(title) ? item.Title : OneLine(title);
        if (line.Length > MaxTitleLength)
        {
            return string.Create(CultureInfo.InvariantCulture, $"'title' is longer than {MaxTitleLength} characters.");
        }

        string? newDetail = arguments["detail"] is null ? item.Detail : detail;
        DateOnly? newOn = dateGiven ? on : item.On;
        if (dateGiven && on is { } day && day < store.Today)
        {
            return "'date' is in the past. Close the item instead, or give a day from today on.";
        }

        if (!store.Update(item.Id, line, newDetail, newOn, agentName))
        {
            return string.Create(CultureInfo.InvariantCulture, $"Radar item {item.Id} is closed.");
        }

        RadarItem updated = item with { Title = line, Detail = newDetail, On = newOn };
        return string.Create(CultureInfo.InvariantCulture, $"Updated radar item {item.Id}: {Describe(updated)}");
    }

    private string Close(JsonObject arguments)
    {
        if (!this.TryFind(arguments, out RadarItem? item, out string refusal))
        {
            return refusal;
        }

        return store.Close(item.Id, agentName)
            ? string.Create(CultureInfo.InvariantCulture, $"Closed radar item {item.Id}.")
            : string.Create(CultureInfo.InvariantCulture, $"Radar item {item.Id} was already closed.");
    }

    private bool TryFind(JsonObject arguments, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out RadarItem? item, out string refusal)
    {
        item = null;
        if (!TaskToolText.TryGetInt(arguments, "id", null, out int id, out refusal))
        {
            return false;
        }

        item = store.Find(id);
        if (item is null)
        {
            refusal = string.Create(CultureInfo.InvariantCulture, $"There is no radar item {id}.");
            return false;
        }

        return true;
    }

    /// <summary>Reads <c>team</c> and <c>project</c>, giving back the catalog's spelling; both absent is the global scope.</summary>
    private bool TryScope(JsonObject arguments, out string? team, out string? project, out string refusal)
    {
        team = null;
        project = null;
        if (!TaskToolText.TryGetString(arguments, "team", out string? teamText, out refusal)
            || !TaskToolText.TryGetString(arguments, "project", out string? projectText, out refusal))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(teamText))
        {
            if (!string.IsNullOrWhiteSpace(projectText))
            {
                refusal = "'project' needs 'team'.";
                return false;
            }

            return true;
        }

        if (catalog.Find(teamText.Trim()) is not { } summary)
        {
            refusal = $"There is no Team named '{teamText.Trim()}'.";
            return false;
        }

        team = summary.Name;
        if (string.IsNullOrWhiteSpace(projectText))
        {
            return true;
        }

        string? match = summary.Projects.FirstOrDefault(name => string.Equals(name, projectText.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            refusal = $"Team '{team}' has no Project named '{projectText.Trim()}'.";
            return false;
        }

        project = match;
        return true;
    }

    /// <summary>Reads an optional text argument, trimmed, with a blank one read as none.</summary>
    private static bool TryText(JsonObject arguments, string name, int max, out string? value, out string refusal)
    {
        if (!TaskToolText.TryGetString(arguments, name, out string? text, out refusal))
        {
            value = null;
            return false;
        }

        value = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (value is { Length: var length } && length > max)
        {
            refusal = string.Create(CultureInfo.InvariantCulture, $"'{name}' is longer than {max} characters.");
            value = null;
            return false;
        }

        return true;
    }

    /// <summary>Reads <c>date</c>: absent, a blank (no day: a heads-up), or <c>YYYY-MM-DD</c>.</summary>
    private static bool TryDate(JsonObject arguments, out DateOnly? on, out bool given, out string refusal)
    {
        on = null;
        given = arguments["date"] is not null;
        if (!TaskToolText.TryGetString(arguments, "date", out string? text, out refusal))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!DateOnly.TryParseExact(text.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day))
        {
            refusal = "'date' must be YYYY-MM-DD, or empty for a heads-up with no day.";
            return false;
        }

        on = day;
        return true;
    }

    /// <summary>The scope keys a list reads: every scope when no Team is named, otherwise the Team's or the Project's.</summary>
    private IReadOnlyList<string>? KeysOf(string? team, string? project)
    {
        if (team is null)
        {
            return null;
        }

        return project is null ? scopes.ForTeam(team) : scopes.ForProject(team, project);
    }

    private static string OneLine(string text) => text.ReplaceLineEndings(" ").Trim();

    private static string Describe(RadarItem item)
    {
        string when = item.On is { } day ? day.ToString(DateFormat, CultureInfo.InvariantCulture) : "heads-up";
        return $"[{when}] [{WhereOf(item)}] {item.Title}";
    }

    private static string WhereOf(RadarItem item)
    {
        if (item.Team is null)
        {
            return "global";
        }

        return item.Project is null ? item.Team : item.Team + " / " + item.Project;
    }
}
