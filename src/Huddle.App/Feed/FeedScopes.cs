using Agency.Huddle.App.Data;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Feed;

/// <summary>
/// The scope keys the Feed stores and filters by. A producer asks <see cref="KeyOf"/>, which mints a Team's or Project's id when it has none;
/// a reader asks <see cref="ForTeam"/> or <see cref="ForProject"/>, which never mint. Names a rename moved are followed to today's name, as
/// <c>NeedsYouLevels</c> does, and the id behind a renamed name never changes, so no stored scope moves.
/// </summary>
/// <param name="ids">The Team and Project ids.</param>
/// <param name="renames">The rename journal; <see langword="null"/> follows no renames.</param>
internal sealed class FeedScopes(ScopeIdStore ids, ITeamRenames? renames = null)
{
    /// <summary>The key a new item is stored under.</summary>
    /// <param name="team">The Team's name, or blank for the global scope.</param>
    /// <param name="project">The Project's name, or blank for the Team's own scope.</param>
    /// <returns><c>global</c> for a blank Team, otherwise the Project's key, or the Team's when the Project is blank.</returns>
    public string KeyOf(string? team, string? project)
    {
        if (string.IsNullOrWhiteSpace(team))
        {
            return NeedsYouCaps.GlobalKey;
        }

        string teamName = renames?.Resolve(team) ?? team;
        if (string.IsNullOrWhiteSpace(project))
        {
            return NeedsYouCaps.TeamKey(ids.TeamId(teamName));
        }

        string projectName = renames?.ResolveProject(teamName, project) ?? project;
        return NeedsYouCaps.ProjectKey(ids.ProjectId(teamName, projectName));
    }

    /// <summary>The key a Team's own Feed view marks seen under, as <see cref="KeyOf"/> would give it but without minting.</summary>
    /// <param name="team">The Team's name, possibly an earlier one.</param>
    /// <returns>The Team's key, or <see langword="null"/> when nothing has keyed by the Team.</returns>
    public string? TeamKeyOf(string team)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(team);

        string teamName = renames?.Resolve(team) ?? team;
        return ids.FindTeamId(teamName) is { } teamId ? NeedsYouCaps.TeamKey(teamId) : null;
    }

    /// <summary>The key a Project's own Feed view marks seen under, as <see cref="KeyOf"/> would give it but without minting.</summary>
    /// <param name="team">The Team's name, possibly an earlier one.</param>
    /// <param name="project">The Project's name, possibly an earlier one.</param>
    /// <returns>The Project's key, or <see langword="null"/> when nothing has keyed by the Project.</returns>
    public string? ProjectKeyOf(string team, string project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(team);
        ArgumentException.ThrowIfNullOrWhiteSpace(project);

        string teamName = renames?.Resolve(team) ?? team;
        string projectName = renames?.ResolveProject(teamName, project) ?? project;
        return ids.FindProjectId(teamName, projectName) is { } projectId ? NeedsYouCaps.ProjectKey(projectId) : null;
    }

    /// <summary>The keys a Team's Feed reads: its own and each of its Projects'.</summary>
    /// <param name="team">The Team's name, possibly an earlier one.</param>
    /// <returns>The keys, the Team's first; empty when nothing has keyed by the Team, and nothing is minted.</returns>
    public IReadOnlyList<string> ForTeam(string team)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(team);

        string teamName = renames?.Resolve(team) ?? team;
        if (ids.FindTeamId(teamName) is not { } teamId)
        {
            return [];
        }

        return [NeedsYouCaps.TeamKey(teamId), .. ids.ProjectIdsOf(teamId).Select(NeedsYouCaps.ProjectKey)];
    }

    /// <summary>The key a Project's Feed reads.</summary>
    /// <param name="team">The Team's name, possibly an earlier one.</param>
    /// <param name="project">The Project's name, possibly an earlier one.</param>
    /// <returns>One key, or an empty list when nothing has keyed by the Project; nothing is minted.</returns>
    public IReadOnlyList<string> ForProject(string team, string project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(team);
        ArgumentException.ThrowIfNullOrWhiteSpace(project);

        string teamName = renames?.Resolve(team) ?? team;
        string projectName = renames?.ResolveProject(teamName, project) ?? project;
        return ids.FindProjectId(teamName, projectName) is { } projectId ? [NeedsYouCaps.ProjectKey(projectId)] : [];
    }
}
