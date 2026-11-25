using System.Globalization;
using System.Text.Json.Nodes;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Memory;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Acp.Tools;

/// <summary>
/// Creates a Project in a Team, with no Human approval (ADR-0106). Offered to every Persona; the check inside is the gate: only the
/// Team's manager and the Chief of Staff may call it. The folder is made by <see cref="ITeamFolders.EnsureProjectIn"/>, the path the
/// "New Project" button uses, so both apply the same name rules. Archiving and renaming a Project have no tool.
/// </summary>
internal sealed class CreateProjectTool(
    TeamMemoryAccess access,
    ITeamFolders folders,
    TaskStore store,
    ITeamDirectory directory,
    string callerAgentId,
    IPromptSource prompts) : IAppTool
{
    /// <inheritdoc />
    public string Name => "create_project";

    /// <inheritdoc />
    public string Description => prompts.Render("tool.createProject.description");

    /// <inheritdoc />
    public JsonObject InputSchema => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["team"] = new JsonObject { ["type"] = "string" },
            ["project"] = new JsonObject { ["type"] = "string" },
        },
        ["required"] = new JsonArray { "team", "project" },
    };

    /// <inheritdoc />
    public async Task<string> InvokeAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        (TaskActor? actor, string actorRefusal) = await TaskToolText.ResolveActorAsync(directory, callerAgentId, cancellationToken).ConfigureAwait(false);
        if (actor is null)
        {
            return actorRefusal;
        }

        if (!TaskToolText.TryGetString(arguments, "team", out string? teamText, out string argumentRefusal)
            || !TaskToolText.TryGetString(arguments, "project", out string? projectText, out argumentRefusal))
        {
            return argumentRefusal;
        }

        if (string.IsNullOrWhiteSpace(teamText))
        {
            return "'team' is a required argument.";
        }

        if (string.IsNullOrWhiteSpace(projectText))
        {
            return "'project' is a required argument.";
        }

        return this.Create(actor.Name, teamText.Trim(), projectText.Trim());
    }

    /// <summary>The refusal for a caller who is neither the Team's manager nor the Chief of Staff, naming who is.</summary>
    /// <param name="team">The Team.</param>
    /// <returns>The refusal.</returns>
    private static string NotAllowed(TeamSummary team) => team.Manager is { Length: > 0 } manager
        ? string.Create(CultureInfo.InvariantCulture, $"Only {team.Name}'s manager ({manager}) or the Chief of Staff can create a Project in {team.Name}.")
        : string.Create(CultureInfo.InvariantCulture, $"Only the Chief of Staff can create a Project in {team.Name}: it has no manager.");

    /// <summary>Checks the caller's role and creates the Project, with the Task store rescanned on both sides.</summary>
    /// <param name="caller">The caller's Name.</param>
    /// <param name="team">The Team as the caller wrote it.</param>
    /// <param name="project">The Project's name.</param>
    /// <returns>The outcome, or the refusal.</returns>
    private string Create(string caller, string team, string project)
    {
        // The catalog lags the disk by the Task store's debounce. Rescanning first keeps a folder made a moment ago from being
        // reported as created here, because making an existing folder succeeds silently.
        store.RebuildFromWatcher();

        TeamSummary? summary = access.Find(team);
        if (summary is null)
        {
            return string.Create(CultureInfo.InvariantCulture, $"There is no Team named \"{team}\". Only a Team's manager or the Chief of Staff can create a Project.");
        }

        if (!access.CanWrite(caller, summary))
        {
            return NotAllowed(summary);
        }

        LibraryResult<LibraryPath> created = folders.EnsureProjectIn(summary.Name, project);
        if (created.Value is null)
        {
            return created.Error ?? string.Empty;
        }

        // So a create_task naming the Project straight after this call finds it.
        store.RebuildFromWatcher();

        return string.Create(CultureInfo.InvariantCulture, $"Created the Project {project} in {summary.Name}. File its Tasks with create_task, naming project \"{project}\".");
    }
}
