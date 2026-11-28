using Agency.Huddle.App.Library;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// Where the Teams root is and which Team and Project a path under it belongs to: the one place that knows the folder
/// layout <c>Teams/&lt;Team&gt;/&lt;Project&gt;/...</c>, shared by <c>FileChangeTracker</c> and the Feed's document items.
/// </summary>
internal static class TeamFolderPath
{
    /// <summary>
    /// The Teams root, resolved the same way as <see cref="Agency.Huddle.App.Tasks.TaskStore"/>'s own
    /// <c>tasksRoot</c> (<c>TaskStore.cs:86</c>): <see cref="TeamOptions.DataDir"/> combined with
    /// <see cref="TeamsOptions.Dir"/>, normalised to a full path.
    /// </summary>
    /// <param name="options">The Team options.</param>
    /// <returns>The full path of the Teams root.</returns>
    internal static string ResolveRoot(TeamOptions options) =>
        Path.GetFullPath(Path.Combine(options.DataDir, options.Teams.Dir));

    /// <summary>
    /// True when <paramref name="fullPath"/> is the Teams root itself or lies inside it, compared
    /// with <see cref="PathContainment"/>.
    /// </summary>
    /// <param name="fullPath">The path to test.</param>
    /// <param name="teamsRoot">The Teams root.</param>
    /// <returns>Whether the path is the root or inside it.</returns>
    internal static bool IsUnderRoot(string fullPath, string teamsRoot) =>
        PathContainment.IsInside(fullPath, teamsRoot, includeRoot: true, PathContainment.Comparison);

    /// <summary>
    /// The segments of <paramref name="folderFullPath"/> below <paramref name="teamsRoot"/>, split on both <c>/</c> and
    /// <c>\</c> (a path stored by Windows may be read on Linux): empty for the Teams root itself, and a sentinel of two
    /// empty segments when the folder is not inside it (so callers that only care about depth 0 or 1 treat it as unrelated).
    /// </summary>
    /// <param name="folderFullPath">The path to split.</param>
    /// <param name="teamsRoot">The Teams root.</param>
    /// <returns>The segments below the root.</returns>
    internal static string[] SegmentsBelowRoot(string folderFullPath, string teamsRoot)
    {
        return PathContainment.Below(folderFullPath, teamsRoot, PathContainment.Comparison) switch
        {
            null => ["", ""],
            { Length: 0 } => [],
            { } below => below.Split(['/', '\\']),
        };
    }

    /// <summary>
    /// The Team and Project a path belongs to. Segment 0 below the root is the Team; segment 1 is a Project only when it
    /// names one of that Team's Projects, otherwise the path belongs to the Team.
    /// </summary>
    /// <param name="fullPath">The path of a file or folder.</param>
    /// <param name="teamsRoot">The Teams root.</param>
    /// <param name="projectExists">Whether the Team (first argument) has a Project of that name (second argument).</param>
    /// <returns>The Team's folder name and the Project's folder name or <see langword="null"/>; <see langword="null"/> when the path is outside the root or is the root.</returns>
    internal static (string Team, string? Project)? Locate(string fullPath, string teamsRoot, Func<string, string, bool> projectExists)
    {
        ArgumentNullException.ThrowIfNull(projectExists);

        string[] segments = TeamFolderPath.SegmentsBelowRoot(fullPath, teamsRoot);
        if (segments.Length == 0 || segments[0].Length == 0)
        {
            return null;
        }

        string team = segments[0];
        bool inProject = segments.Length > 1 && projectExists(team, segments[1]);
        return (team, inProject ? segments[1] : null);
    }
}
