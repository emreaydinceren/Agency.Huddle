using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.DocHistory;
using Agency.Huddle.App.FileChanges;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Goldfish;
using Agency.Huddle.App.Helpers;
using Agency.Huddle.App.Jobs;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.References;
using Agency.Huddle.App.Search;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Tasks;

namespace Agency.Huddle.App;

public sealed class TeamOptions
{
    public const string SectionName = "Team";

    public string DataDir { get; set; } = "App_Data";

    public string PipeName { get; set; } = "team";

    /// <summary>The Name the Human has until they set one in Settings: what <see cref="HumanName"/> starts as.</summary>
    public const string DefaultHumanName = "You";

    public string HumanName { get; set; } = DefaultHumanName;

    // The per-Room Budget: how many agent-authored Messages one Room may take before a Human speaks
    // there again. Any Human Message in the Room resets it, so this caps one unattended run rather
    // than the Room, and the Human can extend it a Budget at a time from the Room view.
    //
    // Counted in Messages rather than Turns because one Turn can post several times through
    // mcp__team__post_message. It lives here rather than under Acp: ChatService enforces it, and it
    // applies to every agent-authored Message - a demo agent's and a third-party pipe client's
    // included - not only to a Persona running when Team:Acp:Enabled is true.
    //
    // Zero or less disables the cap, which is the only way back to the behaviour ADR-0004 recorded
    // as "deliberately no runaway-loop guard". In memory and per Room, so a restart un-pauses
    // everything - see docs/engineering/known-limits.md.
    public int AgentMessageBudget { get; set; } = 40;

    public DemoAgentOptions DemoAgent { get; set; } = new();

    public AcpOptions Acp { get; set; } = new();

    public FileChangesOptions FileChanges { get; set; } = new();

    /// <summary>Size limits on the AGENTS.md files, bound from <c>Team:AgentsMd</c> per Spec §7.4.</summary>
    public AgentsMdOptions AgentsMd { get; set; } = new();

    /// <summary>Size limits on the Team Playbooks, bound from <c>Team:Playbooks</c> per Team Playbooks spec §5.3.</summary>
    public PlaybookOptions Playbooks { get; set; } = new();

    /// <summary>Configuration for the Outputs index,bound from <c>Team:Outputs</c> per Spec §7.4.</summary>
    public OutputsOptions Outputs { get; set; } = new();

    /// <summary>Configuration for the Second Brain check, bound from <c>Team:SecondBrain</c> per Spec §7.4.</summary>
    public SecondBrainOptions SecondBrain { get; set; } = new();

    /// <summary>Configuration for the memory tool, bound from <c>Team:Memory</c> per Instructions and Memory §5.7.</summary>
    public MemoryOptions Memory { get; set; } = new();

    /// <summary>Configuration for the Library feature, per Spec §7: file explorer, document viewer, wikilinks, pinned roots.</summary>
    public LibraryOptions Library { get; set; } = new();

    /// <summary>Configuration for a Library document's History, bound from <c>Team:DocHistory</c> per DocHistory spec §6.9.</summary>
    public DocHistoryOptions DocHistory { get; set; } = new();

    /// <summary>Configuration for the Feed, bound from <c>Team:Feed</c> per Feed spec §6.11.</summary>
    public FeedOptions Feed { get; set; } = new();

    /// <summary>Configuration for team and agent folder names, per Spec §7. Shared with the Tasks feature.</summary>
    public TeamsOptions Teams { get; set; } = new();

    /// <summary>The global Needs You level and its spend cap, bound from <c>Team:NeedsYouLevel</c> (ADR-0088).</summary>
    public NeedsYouOptions NeedsYouLevel { get; set; } = new();

    /// <summary>Configuration for the Tasks feature.</summary>
    public TasksOptions Tasks { get; set; } = new();

    /// <summary>Configuration for the Agents' browser, bound from <c>Team:Browser</c>.</summary>
    public BrowserOptions Browser { get; set; } = new();

    /// <summary>Configuration for scheduled Jobs.</summary>
    public JobsOptions Jobs { get; set; } = new();

    /// <summary>Configuration for the Turn Queue, bound from <c>Team:TurnQueue</c>.</summary>
    public TurnQueueOptions TurnQueue { get; set; } = new();

    /// <summary>Configuration for goldfish mode, bound from <c>Team:Goldfish</c>.</summary>
    public GoldfishOptions Goldfish { get; set; } = new();

    /// <summary>Configuration for the Avatar Library, per Spec §6.1. Unset means no library.</summary>
    public AvatarLibraryOptions AvatarLibrary { get; set; } = new();

    /// <summary>Configuration for Global Search, bound from <c>Team:Search</c> per spec §10. Search reads nothing from <c>Team:Library:MaxIndexedFiles</c>.</summary>
    public SearchOptions Search { get; set; } = new();

    /// <summary>Configuration for the Referenced items header of an Agent's Turn, bound from <c>Team:References</c> per spec §10.</summary>
    public ReferencesOptions References { get; set; } = new();

    /// <summary>Per-Helper defaults, keyed by Helper id (<c>Team:Helpers:NeedsHuman</c>); see Helpers Spec §6.6.</summary>
    public Dictionary<string, HelperOptions> Helpers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How many Helper runs may happen at once, across all Helpers. Defaults to 2. It sits outside <c>Team:Helpers</c> because the configuration binder cannot mix a dictionary's entries with ordinary properties on one section.</summary>
    public int HelperConcurrency { get; set; } = 2;

    /// <summary>The Skill Sources folder (Skill Packs spec §8.7); empty means <c>{DataDir}/SkillSources</c>. A folder set on
    /// Settings › Skills › Sources (<c>skill-sources.json</c>) wins over this key.</summary>
    public string SkillSourcesDir { get; set; } = string.Empty;

    /// <summary>The name per-computer paths are matched against; empty means <see cref="Environment.MachineName"/>.</summary>
    public string ComputerName { get; set; } = string.Empty;

    /// <summary>Where this computer's copy of the skills repository is. Read once, by the move; empty means the move adds
    /// no rows for the two Packs Huddle used to ship.</summary>
    public string SkillsRepositoryDir { get; set; } = string.Empty;

    /// <summary>The <c>huddle-packs</c> program <c>InstallSkillPack.md</c> gives for validating; empty means
    /// <c>huddle-packs.exe</c> beside the app, else <c>dotnet huddle-packs.dll</c>.</summary>
    public string HuddlePacksPath { get; set; } = string.Empty;
}