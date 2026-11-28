namespace Agency.Huddle.Tests.Teams;

using Agency.Huddle.App.Teams;

/// <summary>Tests for the TeamPageTabs logic.</summary>
public sealed class TeamPageTabsTests
{
    private static readonly TeamPageFeatures LibraryOn = new(Library: true);
    private static readonly TeamPageFeatures LibraryOff = new(Library: false);
    private static readonly TeamPageFeatures WithProcess = new(Library: true, Process: true);

    /// <summary>A Team with the Library on opens on its Feed, then Members, Files, the two Playbook tabs and Details: a Team page has no Tasks tab (the sidebar lists its Task Views).</summary>
    [Fact]
    public void Available_Team_LibraryOn_ReturnsFeedMembersFilesPlaybooksAndDetails()
    {
        TeamPageTab[] expected = [TeamPageTab.Feed, TeamPageTab.Members, TeamPageTab.Files, TeamPageTab.ManagerPlaybook, TeamPageTab.AgentPlaybook, TeamPageTab.Details];
        IReadOnlyList<TeamPageTab> actual = TeamPageTabs.Available(isProject: false, LibraryOn);
        Assert.Equal(expected, actual);
    }

    /// <summary>A Team with the Library off has no Files tab.</summary>
    [Fact]
    public void Available_Team_LibraryOff_ReturnsNoFiles()
    {
        TeamPageTab[] expected = [TeamPageTab.Feed, TeamPageTab.Members, TeamPageTab.ManagerPlaybook, TeamPageTab.AgentPlaybook, TeamPageTab.Details];
        IReadOnlyList<TeamPageTab> actual = TeamPageTabs.Available(isProject: false, LibraryOff);
        Assert.Equal(expected, actual);
    }

    /// <summary>A Project has no Library or Tasks tab, whatever the Library says: without a process it has its Feed alone.</summary>
    [Fact]
    public void Available_Project_WithoutProcess_ReturnsFeedOnly()
    {
        Assert.Equal([TeamPageTab.Feed], TeamPageTabs.Available(isProject: true, LibraryOn));
        Assert.Equal([TeamPageTab.Feed], TeamPageTabs.Available(isProject: true, LibraryOff));
    }

    /// <summary>A Project of a Team with a process has its Feed and then the Process tab, with the Library on or off.</summary>
    [Fact]
    public void Available_Project_WithProcess_ReturnsFeedThenProcess()
    {
        Assert.Equal([TeamPageTab.Feed, TeamPageTab.Process], TeamPageTabs.Available(isProject: true, WithProcess));
        Assert.Equal([TeamPageTab.Feed, TeamPageTab.Process], TeamPageTabs.Available(isProject: true, new TeamPageFeatures(Library: false, Process: true)));
    }

    /// <summary>A Team route with no tab, an empty one, an unknown one or one that is not a Team tab resolves to the Feed, the default tab.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bogus")]
    [InlineData("tasks")]
    [InlineData("1")]
    public void Resolve_Team_NoSuchTab_ReturnsFeedTab(string? tab)
    {
        TeamPageTab actual = TeamPageTabs.Resolve(isProject: false, tab, LibraryOn);
        Assert.Equal(TeamPageTab.Feed, actual);
    }

    /// <summary>The "feed" segment names the Feed tab, labelled "Feed", and resolves on a Team page and a Project page, ignoring case.</summary>
    [Fact]
    public void FeedTab_HasItsLabelAndSegment_AndResolvesOnBothPages()
    {
        Assert.Equal("Feed", TeamPageTabs.Label(TeamPageTab.Feed));
        Assert.Equal("feed", TeamPageTabs.Segment(TeamPageTab.Feed));
        Assert.Equal(TeamPageTab.Feed, TeamPageTabs.Resolve(isProject: false, "Feed", LibraryOn));
        Assert.Equal(TeamPageTab.Feed, TeamPageTabs.Resolve(isProject: true, "feed", WithProcess));
    }

    /// <summary>The "members" segment still opens the Agents tab, now that it is no longer the default.</summary>
    [Fact]
    public void Resolve_Team_MembersSegment_ReturnsMembersTab()
    {
        Assert.Equal(TeamPageTab.Members, TeamPageTabs.Resolve(isProject: false, "members", LibraryOn));
    }

    /// <summary>The "files" segment resolves to Files on a Team page, ignoring case.</summary>
    [Theory]
    [InlineData("files")]
    [InlineData("FILES")]
    public void Resolve_Team_FilesTab_ReturnsFilesTab(string tab)
    {
        TeamPageTab actual = TeamPageTabs.Resolve(isProject: false, tab, LibraryOn);
        Assert.Equal(TeamPageTab.Files, actual);
    }

    /// <summary>Team with "files" when Library is off falls back to the Feed.</summary>
    [Fact]
    public void Resolve_Team_FilesTab_WithLibraryOff_ReturnsFeedTab()
    {
        TeamPageTab actual = TeamPageTabs.Resolve(isProject: false, tab: "files", LibraryOff);
        Assert.Equal(TeamPageTab.Feed, actual);
    }

    /// <summary>A Project with a process resolves every segment but "process", the old "files" and "tasks" ones included, to its Feed.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("members")]
    [InlineData("files")]
    [InlineData("tasks")]
    [InlineData("2")]
    public void Resolve_Project_AnySegment_ReturnsFeedTab(string? tab)
    {
        TeamPageTab actual = TeamPageTabs.Resolve(isProject: true, tab, WithProcess);
        Assert.Equal(TeamPageTab.Feed, actual);
    }

    /// <summary>Segment(Members) returns "members".</summary>
    [Fact]
    public void Segment_Members_ReturnsMembers()
    {
        string actual = TeamPageTabs.Segment(TeamPageTab.Members);
        Assert.Equal("members", actual);
    }

    /// <summary>Segment(Files) returns "files".</summary>
    [Fact]
    public void Segment_Files_ReturnsFiles()
    {
        string actual = TeamPageTabs.Segment(TeamPageTab.Files);
        Assert.Equal("files", actual);
    }

    /// <summary>Segment(Process) returns "process".</summary>
    [Fact]
    public void Segment_Process_ReturnsProcess()
    {
        string actual = TeamPageTabs.Segment(TeamPageTab.Process);
        Assert.Equal("process", actual);
    }

    /// <summary>A Team with a process file gets the Process tab, just before the Playbooks; without one it does not.</summary>
    [Fact]
    public void Available_Team_WithProcess_AddsProcess()
    {
        TeamPageFeatures onlyProcess = new(Library: false, Process: true);

        Assert.Equal([TeamPageTab.Feed, TeamPageTab.Members, TeamPageTab.Files, TeamPageTab.Process, TeamPageTab.ManagerPlaybook, TeamPageTab.AgentPlaybook, TeamPageTab.Details], TeamPageTabs.Available(isProject: false, WithProcess));
        Assert.Equal([TeamPageTab.Feed, TeamPageTab.Members, TeamPageTab.Process, TeamPageTab.ManagerPlaybook, TeamPageTab.AgentPlaybook, TeamPageTab.Details], TeamPageTabs.Available(isProject: false, onlyProcess));
        Assert.DoesNotContain(TeamPageTab.Process, TeamPageTabs.Available(isProject: false, LibraryOn));
    }

    /// <summary>The Manager Playbook tab and then the Agent Playbook tab sit between Process and Details on a Team page (Team Playbooks spec §7.1).</summary>
    [Fact]
    public void Available_Team_PutsThePlaybookTabsBetweenProcessAndDetails()
    {
        List<TeamPageTab> tabs = [.. TeamPageTabs.Available(isProject: false, WithProcess)];

        Assert.Equal(tabs.IndexOf(TeamPageTab.Process) + 1, tabs.IndexOf(TeamPageTab.ManagerPlaybook));
        Assert.Equal(tabs.IndexOf(TeamPageTab.ManagerPlaybook) + 1, tabs.IndexOf(TeamPageTab.AgentPlaybook));
        Assert.Equal(tabs.IndexOf(TeamPageTab.AgentPlaybook) + 1, tabs.IndexOf(TeamPageTab.Details));
    }

    /// <summary>A Project page has no Playbook tabs, whatever features are on.</summary>
    [Fact]
    public void Available_Project_HasNoPlaybookTabs()
    {
        IReadOnlyList<TeamPageTab> withEverything = TeamPageTabs.Available(isProject: true, WithProcess);

        Assert.DoesNotContain(TeamPageTab.ManagerPlaybook, withEverything);
        Assert.DoesNotContain(TeamPageTab.AgentPlaybook, withEverything);
    }

    /// <summary>The Playbook tabs are labelled "Manager playbook" and "Agent playbook", their segments are "manager-playbook" and "agent-playbook", and the segments resolve on a Team page only.</summary>
    [Fact]
    public void PlaybookTabs_HaveTheirLabelsAndSegments_AndResolveOnATeamPageOnly()
    {
        Assert.Equal("Manager playbook", TeamPageTabs.Label(TeamPageTab.ManagerPlaybook));
        Assert.Equal("Agent playbook", TeamPageTabs.Label(TeamPageTab.AgentPlaybook));
        Assert.Equal("manager-playbook", TeamPageTabs.Segment(TeamPageTab.ManagerPlaybook));
        Assert.Equal("agent-playbook", TeamPageTabs.Segment(TeamPageTab.AgentPlaybook));
        Assert.Equal(TeamPageTab.ManagerPlaybook, TeamPageTabs.Resolve(isProject: false, "Manager-Playbook", LibraryOff));
        Assert.Equal(TeamPageTab.AgentPlaybook, TeamPageTabs.Resolve(isProject: false, "agent-playbook", LibraryOff));
        Assert.Equal(TeamPageTab.Feed, TeamPageTabs.Resolve(isProject: true, "agent-playbook", WithProcess));
    }

    /// <summary>The "details" segment resolves to the Details tab on a Team page, and a Project page has none.</summary>
    [Fact]
    public void Resolve_DetailsSegment_IsATeamTabOnly()
    {
        Assert.Equal("details", TeamPageTabs.Segment(TeamPageTab.Details));
        Assert.Equal(TeamPageTab.Details, TeamPageTabs.Resolve(isProject: false, "Details", LibraryOff));
        Assert.DoesNotContain(TeamPageTab.Details, TeamPageTabs.Available(isProject: true, WithProcess));
    }

    /// <summary>The "process" segment resolves to the Process tab when it exists and falls back to the Feed when it does not.</summary>
    [Fact]
    public void Resolve_Team_ProcessSegment_DependsOnTheFeature()
    {
        Assert.Equal(TeamPageTab.Process, TeamPageTabs.Resolve(isProject: false, "Process", WithProcess));
        Assert.Equal(TeamPageTab.Feed, TeamPageTabs.Resolve(isProject: false, "process", LibraryOn));
    }
}
