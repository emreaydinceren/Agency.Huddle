using Agency.Huddle.App.Teams;

namespace Agency.Huddle.Tests.FileChanges;

/// <summary>Pins <see cref="TeamFolderPath"/>: which Team and Project a path under the Teams root belongs to.</summary>
public sealed class TeamFolderPathTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "tfp-teams"));

    private static bool IsProject(string team, string project) =>
        string.Equals(team, "Alpha", StringComparison.OrdinalIgnoreCase) && string.Equals(project, "Launch", StringComparison.OrdinalIgnoreCase);

    /// <summary>A path outside the Teams root belongs to no Team.</summary>
    [Fact]
    public void Locate_OutsideRoot_ReturnsNull()
    {
        string outside = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "elsewhere", "Alpha", "a.md"));

        Assert.Null(TeamFolderPath.Locate(outside, Root, IsProject));
    }

    /// <summary>A file directly in a Team folder belongs to the Team, with no Project.</summary>
    [Fact]
    public void Locate_FileInTeamFolder_ReturnsTeamOnly()
    {
        (string Team, string? Project)? found = TeamFolderPath.Locate(Path.Combine(Root, "Alpha", "a.md"), Root, IsProject);

        Assert.Equal(("Alpha", (string?)null), found);
    }

    /// <summary>A folder named like one of the Team's Projects is that Project, whatever the case.</summary>
    [Fact]
    public void Locate_InsideProjectFolder_ReturnsProject()
    {
        (string Team, string? Project)? found = TeamFolderPath.Locate(Path.Combine(Root, "Alpha", "launch", "deep", "a.md"), Root, IsProject);

        Assert.Equal(("Alpha", (string?)"launch"), found);
    }

    /// <summary>A subfolder that is not a Project of the Team leaves the item with the Team.</summary>
    [Fact]
    public void Locate_SubfolderThatIsNotAProject_ReturnsTeamOnly()
    {
        (string Team, string? Project)? found = TeamFolderPath.Locate(Path.Combine(Root, "Alpha", "Notes", "a.md"), Root, IsProject);

        Assert.Equal(("Alpha", (string?)null), found);
    }

    /// <summary>A path stored with backslashes below the root is split on them too.</summary>
    [Fact]
    public void Locate_BackslashSeparators_AreSplit()
    {
        string stored = Path.Combine(Root, "Alpha") + "\\Launch\\a.md";

        (string Team, string? Project)? found = TeamFolderPath.Locate(stored, Root, IsProject);

        Assert.Equal(("Alpha", (string?)"Launch"), found);
    }

    /// <summary>A sibling that merely shares the root's name as a prefix is not inside it.</summary>
    [Fact]
    public void Locate_SiblingSharingPrefix_ReturnsNull()
    {
        Assert.Null(TeamFolderPath.Locate(Root + "-other" + Path.DirectorySeparatorChar + "Alpha" + Path.DirectorySeparatorChar + "a.md", Root, IsProject));
    }

    /// <summary>The Teams root itself has no Team.</summary>
    [Fact]
    public void Locate_TheRootItself_ReturnsNull()
    {
        Assert.Null(TeamFolderPath.Locate(Root, Root, IsProject));
    }
}
