namespace Agency.Huddle.Tests.Acp;

using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Sessions;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.FileChanges;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Memory;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Teams;
using Agency.Huddle.App.Questions;
using Agency.Huddle.App.Agents;
using Agency.Huddle.Contracts;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Acp.Sessions;
using Agency.Huddle.Tests.Acp.Tools;
using Agency.Huddle.Tests.Factories;

/// <summary>
/// Golden-output safety net for task T1.1. Every model-facing string produced by
/// <see cref="SystemPromptComposer"/>, <see cref="GetHelpTool"/>, the six real chat tools, and
/// <see cref="TurnPromptFramer.BuildPrompt(WorkItem, Agency.Huddle.App.Prompts.IPromptSource)"/> is captured here as committed text
/// under <c>Acp/Golden</c>, so the later move of these strings into a JSON config file can prove it
/// changed no behaviour, byte-for-byte.
/// </summary>
/// <remarks>
/// <para>
/// These tests, and the golden files beside them, are permanent: a byte-level regression net on every
/// model-facing string this application composes, sitting above the per-prompt checks in
/// <c>Prompts/PromptCatalogTests.cs</c> and <c>Prompts/PromptValidatorTests.cs</c> and the shipped-default
/// checks in <c>Prompts/PromptDefaultsTests.cs</c>. Those other suites can each pass while a change to how
/// several prompts are joined, wrapped or spaced still alters what a model actually reads; only a full
/// composed-output diff catches that. (Task T1.11 originally scheduled these for deletion once
/// equivalent assertions existed elsewhere; that decision was reversed — the per-prompt and
/// per-default checks turned out to complement this byte-level net rather than replace it.)
/// </para>
/// <para>
/// A test whose golden file is missing writes it and fails with a message explaining that, so the
/// first run of a freshly added golden test seeds its own file for inspection before it is committed.
/// </para>
/// <para>
/// <b>Regenerating a golden file on purpose.</b> A red test here after a prompt's <see cref="Agency.Huddle.App.Prompts.PromptDefinition.Default"/>
/// changes is not automatically a bug — it may simply mean the composed output was meant to change.
/// To accept a deliberate wording change: delete the affected file(s) under
/// <c>tests/Huddle.Tests/Acp/Golden</c>, re-run the test project so each now-missing golden file is
/// reseeded from the current (deliberately changed) output, inspect every reseeded file by hand to
/// confirm it reads the way you intended, and commit the updated <c>.txt</c> files alongside the
/// production change that caused them to move. Never hand-edit a golden file directly — always let a
/// test reseed it, so what is committed is provably what the code actually produces today.
/// </para>
/// </remarks>
public sealed class PromptGoldenTests
{
    /// <summary>
    /// The seven real chat tools' names, each carrying its full <c>mcp__team__</c> prefix, in the same
    /// order <see cref="DotAcpAgentHostFactory"/> builds them in.
    /// </summary>
    private static readonly IReadOnlyList<string> ToolNames =
    [
        "mcp__team__get_help",
        "mcp__team__list_agents",
        "mcp__team__create_room",
        "mcp__team__invite_agent",
        "mcp__team__post_message",
        "mcp__team__follow_room",
        "mcp__team__unfollow_room",
        "mcp__team__ask_human",
        "mcp__team__memory",
        "mcp__team__create_task",
        "mcp__team__get_task",
        "mcp__team__list_tasks",
        "mcp__team__next_task",
        "mcp__team__update_task",
        "mcp__team__close_task",
        "mcp__team__reopen_task",
    ];

    /// <summary>
    /// The same seven tool names as <see cref="ToolNames"/>, bare, for an Adapter profile whose
    /// <see cref="AdapterProfile.UsesToolNamePrefix"/> is <see langword="false"/> (Spec §6.4).
    /// </summary>
    private static readonly IReadOnlyList<string> UnprefixedToolNames =
    [
        "get_help",
        "list_agents",
        "create_room",
        "invite_agent",
        "post_message",
        "follow_room",
        "unfollow_room",
        "ask_human",
        "memory",
        "create_task",
        "get_task",
        "list_tasks",
        "next_task",
        "update_task",
        "close_task",
        "reopen_task",
    ];

    /// <summary>Pins <see cref="SystemPromptComposer.Compose(Persona, IPromptSource, string, IReadOnlyList{string})"/>'s output for a plain Persona.</summary>
    [Fact]
    public void SystemPrompt_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(persona, new FakePromptSource(), "mcp__team__get_help", ToolNames);

        AssertMatchesGolden("systemPrompt.txt", actual);
    }

    /// <summary>
    /// Pins <see cref="SystemPromptComposer.Compose(Persona, IPromptSource, string, IReadOnlyList{string})"/>'s output for an Adapter profile whose
    /// <see cref="AdapterProfile.UsesToolNamePrefix"/> is <see langword="false"/>: every tool name,
    /// including the help tool, is bare. Spec §4 (P6) requires <see cref="SystemPrompt_MatchesGolden"/>'s
    /// golden to stay byte-identical alongside this one.
    /// </summary>
    [Fact]
    public void SystemPrompt_Unprefixed_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(persona, new FakePromptSource(), "get_help", UnprefixedToolNames);

        AssertMatchesGolden("systemPrompt.unprefixed.txt", actual);
        Assert.DoesNotContain("mcp__", actual, StringComparison.Ordinal);
    }

    /// <summary>The composed system prompt of an Agent that may share a group Room tells it to Mention the asker when it answers another Agent, and to fold an answer in rather than answer back.</summary>
    [Fact]
    public void SystemPrompt_TellsAnAnsweringAgentToMentionTheAsker()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(persona, new FakePromptSource(), "mcp__team__get_help", ToolNames);

        // contains-ok: prompt-text pin; this sentence is what wakes the asker in a group Room (issue 844).
        Assert.Contains("@-mention that agent in your answer so it is woken to use it", actual, StringComparison.Ordinal);
        // contains-ok: prompt-text pin; the loop guard that stops two Agents answering each other back and forth.
        Assert.Contains("so the two of you do not answer each other back and forth", actual, StringComparison.Ordinal);
        // contains-ok: prompt-text pin; the asker treats a reply as an answer, so an acknowledgement Mention cannot wake the answerer again.
        Assert.Contains("its reply is an answer, not a new request", actual, StringComparison.Ordinal);
        // contains-ok: prompt-text pin; the guard clause that forbids a thank-you or confirmation Mention.
        Assert.Contains("without @-mentioning the other agent to thank, acknowledge or confirm", actual, StringComparison.Ordinal);
    }

    /// <summary>
    /// Team Playbooks (spec §6.1): pins the prompt of a plain member of one Team on the default Playbook, with the Huddle rules filled with the
    /// prefixed tool names.
    /// </summary>
    [Fact]
    public void SystemPrompt_MemberPlaybook_MatchesGolden()
    {
        string actual = ComposeWithPlaybooks("Bea", "mcp__team__", "mcp__team__get_help");

        AssertMatchesGolden("systemPrompt.memberPlaybook.txt", actual);
        Assert.Contains("A note goes on the Task with mcp__team__add_comment.", actual, StringComparison.Ordinal); // contains-ok: proves the rules were rendered into the golden, which pins the whole prompt
        Assert.DoesNotContain("## Huddle rules for managers", actual, StringComparison.Ordinal);
    }

    /// <summary>Team Playbooks (spec §6.1): the same member prompt for an Adapter whose tool names carry no prefix.</summary>
    [Fact]
    public void SystemPrompt_MemberPlaybook_Unprefixed_MatchesGolden()
    {
        string actual = ComposeWithPlaybooks("Bea", string.Empty, "get_help");

        AssertMatchesGolden("systemPrompt.memberPlaybook.unprefixed.txt", actual);
        Assert.DoesNotContain("mcp__", actual, StringComparison.Ordinal);
    }

    /// <summary>Team Playbooks (spec §6.1): pins the prompt of the manager of the Team: the Member parts, then the Manager rules and the default Manager Playbook.</summary>
    [Fact]
    public void SystemPrompt_ManagerPlaybook_MatchesGolden()
    {
        string actual = ComposeWithPlaybooks("Nova", "mcp__team__", "mcp__team__get_help");

        AssertMatchesGolden("systemPrompt.managerPlaybook.txt", actual);
        Assert.Contains("Triage one in your Backlog with mcp__team__triage_request:", actual, StringComparison.Ordinal); // contains-ok: proves the rules were rendered into the golden, which pins the whole prompt
    }

    /// <summary>Team Playbooks (spec §6.1): the same manager prompt for an Adapter whose tool names carry no prefix.</summary>
    [Fact]
    public void SystemPrompt_ManagerPlaybook_Unprefixed_MatchesGolden()
    {
        string actual = ComposeWithPlaybooks("Nova", string.Empty, "get_help");

        AssertMatchesGolden("systemPrompt.managerPlaybook.unprefixed.txt", actual);
        Assert.DoesNotContain("mcp__", actual, StringComparison.Ordinal);
    }

    /// <summary>Composes the prompt of <paramref name="agent"/>, a member of Team Ops that Nova manages, on the default Playbooks (no Team file exists).</summary>
    /// <param name="agent">The Persona's name; <c>Nova</c> is the manager.</param>
    /// <param name="prefix">The tool name prefix of the Adapter, or empty.</param>
    /// <param name="helpToolName">The help tool's name, with the same prefix.</param>
    /// <returns>The composed system prompt.</returns>
    private static string ComposeWithPlaybooks(string agent, string prefix, string helpToolName)
    {
        string[] playbookTools = ["add_comment", "add_evidence", "log_change", "triage_request", "create_project"];
        IReadOnlyList<string> toolNames =
        [
            .. (prefix.Length == 0 ? UnprefixedToolNames : ToolNames),
            .. playbookTools.Select(tool => prefix + tool),
        ];
        IReadOnlyList<TeamSummary> catalog = [new TeamSummary("Ops", [], ["Nova", "Bea"], true) { Manager = "Nova" }];
        FakePromptSource prompts = new();
        PlaybookSnapshot playbooks = PlaybookSnapshotBuilder.Build(
            prompts,
            catalog,
            agent,
            ["Ops"],
            Path.Combine(Path.GetTempPath(), "huddle-golden-no-teams"),
            new PlaybookOptions(),
            filesReadable: true,
            NullLogger.Instance);

        return SystemPromptComposer.Compose(
            new Persona(agent, "You are " + agent + "."),
            prompts,
            helpToolName,
            toolNames,
            [],
            string.Empty,
            memory: null,
            SessionScope.Shared,
            playbooks: playbooks);
    }

    /// <summary>
    /// 5.5.t (SB-R06, correction C5): pins the AGENTS.md block for an Agent in Teams A and B, with a
    /// Huddle-wide, a Team A, a Project A/Alpha and a Team B file. The golden is seeded by the first green run.
    /// </summary>
    [Fact]
    public void AgentsMd_TwoTeamsWithProjects()
    {
        AgentsMdSnapshot agentsMd = new(
            [
                new AgentsMdSection(AgentsMdLevel.HuddleWide, null, null, "Teams/AGENTS.md", "Be brief everywhere.", false),
                new AgentsMdSection(AgentsMdLevel.Team, "A", null, "Teams/A/AGENTS.md", "Team A writes in British English.", false),
                new AgentsMdSection(AgentsMdLevel.Project, "A", "Alpha", "Teams/A/Alpha/AGENTS.md", "Alpha ships on Fridays.", false),
                new AgentsMdSection(AgentsMdLevel.Team, "B", null, "Teams/B/AGENTS.md", "Team B reviews every change.", false),
            ],
            []);
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.Shared, agentsMd: agentsMd);

        AssertMatchesGolden("systemPrompt.agentsMd.txt", actual);
    }

    /// <summary>
    /// 11.1.t (SB-R11, Spec §8.1 slot 11): pins the Huddle-wide Memory block between the Agent's own Memory and the closing part, for two
    /// topics and two more not listed. The golden is seeded by the first green run.
    /// </summary>
    [Fact]
    public void HuddleMemory_Index()
    {
        MemorySnapshot memory = new(@"E:\Huddle\App_Data\work\Nova\memory", [new MemoryEntry("The Human prefers C# for all code.", @"E:\Huddle\App_Data\work\Nova\memory\code-language.md")], NotListed: 0);
        MemorySnapshot huddleMemory = new(
            @"E:\Huddle\App_Data\Teams\memory",
            [
                new MemoryEntry("Always cite sources.", @"E:\Huddle\App_Data\Teams\memory\cite-sources.md"),
                new MemoryEntry("Reports are written in British English.", @"E:\Huddle\App_Data\Teams\memory\spelling.md"),
            ],
            NotListed: 2);
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory, SessionScope.Shared, huddleMemory: huddleMemory);

        AssertMatchesGolden("systemPrompt.huddleMemory.txt", actual);
    }

    /// <summary>
    /// 11.3.t (SB-R12, Spec §8.1 slot 13): pins the outputs index block between the Agent's own Memory and the closing part: one document with a
    /// description, one without, and one more left out of <c>B/outputs</c>. The golden is seeded by the first green run.
    /// </summary>
    [Fact]
    public void Outputs_Index()
    {
        MemorySnapshot memory = new(@"E:\Huddle\App_Data\work\Nova\memory", [new MemoryEntry("The Human prefers C# for all code.", @"E:\Huddle\App_Data\work\Nova\memory\code-language.md")], NotListed: 0);
        OutputsSnapshot outputs = new(
            [
                new OutputsEntry("A/outputs/report.md", "Read when judging how the Q3 launch went."),
                new OutputsEntry("A/outputs/sub/notes.md", null),
            ],
            1,
            [new OutputsOverflow("B/outputs", 1)]);
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory, SessionScope.Shared, outputs: outputs);

        AssertMatchesGolden("systemPrompt.outputsIndex.txt", actual);
    }

    /// <summary>
    /// Pins <see cref="SystemPromptComposer.Compose(Persona, IPromptSource, string, IReadOnlyList{string}, IReadOnlyList{Skill}, string)"/>'s Skills overload for a Persona holding one real
    /// shipped Skill (Spec §6.4). The Skill's description is read from <see cref="SkillCatalog.All"/>
    /// via <see cref="SkillValidator.Validate"/> rather than pasted in, so this test does not pin
    /// <c>team-building</c>'s wording — only the seeded golden file does, and only that file needs
    /// updating if the shipped description ever changes.
    /// </summary>
    [Fact]
    public void SystemPrompt_WithSkills_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");
        var skill = TeamBuildingSkill();

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [skill], "mcp__team__read_skill");

        AssertMatchesGolden("systemPrompt.skills.txt", actual);
    }

    /// <summary>Pins the composed prompt of one hired Agent: the role block with its colleagues and skills (Task 29, MS-7).</summary>
    [Fact]
    public void SystemPrompt_HiredMember_MatchesGolden()
    {
        var persona = new Persona("Ada", "You are Ada.");
        var roleBlock = new RoleBlockInput(
            "Ada",
            "Developer",
            "Apollo",
            [new ConsultLine("Grace", "Lead", "Ask about scope and priorities."), new ConsultLine("Linus", "Reviewer", "Ask for a review before you hand work back.")],
            [new SkillLine("team-building", "Use when you are asked to propose or change a Team.")]);

        var actual = SystemPromptComposer.Compose(
            persona,
            new FakePromptSource(),
            "mcp__team__get_help",
            ToolNames,
            [],
            string.Empty,
            null,
            SessionScope.Shared,
            roleBlock: roleBlock);

        AssertMatchesGolden("systemPrompt.hiredMember.txt", actual);
    }

    /// <summary>
    /// Pins that <see cref="SystemPromptComposer.Compose(Persona, IPromptSource, string, IReadOnlyList{string}, IReadOnlyList{Skill}, string)"/>'s Skills overload, called with an empty
    /// Skill list, produces exactly today's <c>systemPrompt.txt</c> golden (Spec §6.4: the skills block
    /// is omitted entirely for a Persona with no resolved Skills).
    /// </summary>
    [Fact]
    public void SystemPrompt_NoSkills_UnchangedFromExistingGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], "mcp__team__read_skill");

        AssertMatchesGolden("systemPrompt.txt", actual);
    }

    /// <summary>
    /// Pins the memory block (FC §6.15) appended after the Skills block, via the seven-argument
    /// <see cref="SystemPromptComposer.Compose(Persona, IPromptSource, string, IReadOnlyList{string}, IReadOnlyList{Skill}, string, MemorySnapshot?)"/>
    /// overload: the golden is today's <c>systemPrompt.skills.txt</c> content, plus a blank line, plus
    /// the rendered memory block for two entries (D12).
    /// </summary>
    [Fact]
    public void SystemPrompt_WithMemory_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");
        var skill = TeamBuildingSkill();
        MemorySnapshot memory = new(
            @"E:\Huddle\App_Data\work\Nova\memory",
            [
                new MemoryEntry("The Human prefers C# for all code.", @"E:\Huddle\App_Data\work\Nova\memory\code-language.md"),
                new MemoryEntry("Launch is targeted for 2026-11-01.", @"E:\Huddle\App_Data\work\Nova\memory\launch-date.md"),
            ],
            NotListed: 0);

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [skill], "mcp__team__read_skill", memory);

        AssertMatchesGolden("systemPrompt.memory.txt", actual);
    }

    /// <summary>With no memory files, the index renders <c>systemPrompt.memoryEmpty</c>'s "Nothing yet." text.</summary>
    [Fact]
    public void SystemPrompt_MemoryEmpty_ReadsNothingYet()
    {
        var persona = new Persona("Nova", "You are Nova.");
        MemorySnapshot memory = new(@"E:\Huddle\App_Data\work\Nova\memory", [], NotListed: 0);

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory);

        Assert.Contains("Nothing yet.", actual, StringComparison.Ordinal);
    }

    /// <summary>
    /// With more memory files than were listed, the memory block ends with
    /// <c>systemPrompt.memoryMore</c>'s "…and N more" line. Since D16 P0-1 the memory block is no
    /// longer the last part of the composed prompt — <c>systemPrompt.sharedSession</c> is appended
    /// after it — so this checks the memory block's own ending rather than the whole prompt's.
    /// </summary>
    [Fact]
    public void SystemPrompt_MemoryOverMax_EndsWithMoreLine()
    {
        var persona = new Persona("Nova", "You are Nova.");
        MemorySnapshot memory = new(
            @"E:\Huddle\App_Data\work\Nova\memory",
            [new MemoryEntry("The Human prefers C# for all code.", @"E:\Huddle\App_Data\work\Nova\memory\code-language.md")],
            NotListed: 12);

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory);

        Assert.Contains(
            "…and 12 more in E:\\Huddle\\App_Data\\work\\Nova\\memory.",
            actual,
            StringComparison.Ordinal);
    }

    /// <summary>A <see langword="null"/> <see cref="MemorySnapshot"/> leaves every existing golden byte-identical (D12).</summary>
    [Fact]
    public void SystemPrompt_NoMemory_ByteIdenticalToExistingGoldens()
    {
        var persona = new Persona("Nova", "You are Nova.");
        var skill = TeamBuildingSkill();

        var plain = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory: null);
        AssertMatchesGolden("systemPrompt.txt", plain);

        var unprefixed = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "get_help", UnprefixedToolNames, [], string.Empty, memory: null);
        AssertMatchesGolden("systemPrompt.unprefixed.txt", unprefixed);

        var withSkills = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [skill], "mcp__team__read_skill", memory: null);
        AssertMatchesGolden("systemPrompt.skills.txt", withSkills);
    }

    /// <summary>
    /// Questions spec D-11: with <c>ask_human</c>'s prefixed name given, the composed prompt gains one
    /// paragraph straight after the tools paragraph, naming the tool by substitution. Pins the whole
    /// text, so rewording it is a visible, reviewed change.
    /// </summary>
    [Fact]
    public void SystemPrompt_WithAskHuman_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.Shared, askHumanToolName: "mcp__team__ask_human");

        AssertMatchesGolden("systemPrompt.askHuman.txt", actual);
    }

    /// <summary>
    /// Issue 551: a session that passes the browser gets the <c>systemPrompt.browser</c> paragraph after the tools paragraphs, written with the
    /// browser server's own <c>mcp__playwright__</c> prefix. Pins the whole text, so rewording the rules is a visible, reviewed change.
    /// </summary>
    [Fact]
    public void SystemPrompt_WithBrowser_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.Shared, askHumanToolName: "mcp__team__ask_human", browser: true);

        AssertMatchesGolden("systemPrompt.browser.txt", actual);
    }

    /// <summary>
    /// Task 87 (SB-R14, Spec 8.1 slot 6): a session offering every tool the summary names carries the
    /// <c>systemPrompt.secondBrain</c> paragraph after the tool paragraphs, each placeholder filled with
    /// the prefixed tool name. Pins the whole text.
    /// </summary>
    [Fact]
    public void SecondBrain_Summary_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");
        IReadOnlyList<string> offered = [.. ToolNames, "mcp__team__propose_team_memory", "mcp__team__jobs", "mcp__team__log_change"];

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", offered, [], string.Empty, memory: null, SessionScope.Shared, askHumanToolName: "mcp__team__ask_human");

        AssertMatchesGolden("systemPrompt.secondBrain.txt", actual);
    }

    /// <summary>
    /// Feed spec §6.15: a session offering <c>radar</c> (every Agent's, through the radar Feature Module) carries the
    /// <c>systemPrompt.radar</c> paragraph straight after the Following items paragraph, with the prefixed tool name. Pins the whole text.
    /// </summary>
    [Fact]
    public void Radar_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");
        IReadOnlyList<string> offered = [.. ToolNames, "mcp__team__log_change", "mcp__team__radar"];

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", offered, [], string.Empty, memory: null, SessionScope.Shared, askHumanToolName: "mcp__team__ask_human");

        AssertMatchesGolden("systemPrompt.radar.txt", actual);
    }

    /// <summary>
    /// Task 130 (SB-R15, Spec 8.1 slot 7): a member of one Team whose workspace is a readable repository gets the
    /// <c>systemPrompt.secondBrainWorkspace</c> paragraph straight after the Second Brain summary. Pins the whole text.
    /// The golden is seeded by the first green run.
    /// </summary>
    [Fact]
    public void Workspace_Repository()
    {
        var persona = new Persona("Nova", "You are Nova.");
        IReadOnlyList<string> offered = [.. ToolNames, "mcp__team__propose_team_memory", "mcp__team__jobs", "mcp__team__log_change"];

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", offered, [], string.Empty, memory: null, SessionScope.Shared, askHumanToolName: "mcp__team__ask_human",
            workspaces: [("Alpha", "/work/alpha")]);

        AssertMatchesGolden("systemPrompt.workspace.txt", actual);
    }

    /// <summary>
    /// A Team whose <c>workspace:</c> is its own Team folder (what Build a team fills in by default) is told nothing about a workspace: the
    /// catalog drops it, so the prompt built from the real folder on disk is the existing Second Brain golden, byte for byte, while a workspace
    /// elsewhere on the same disk still adds the workspace paragraph.
    /// </summary>
    [Fact]
    public void Workspace_TeamsOwnFolder_PromptIsTheNoWorkspaceGolden()
    {
        using TempDataDir dir = new();
        string teamsRoot = Path.Combine(dir.Path, "Teams");
        string own = Path.Combine(teamsRoot, "Alpha");
        string elsewhere = Path.Combine(dir.Path, "repo");
        Directory.CreateDirectory(own);
        Directory.CreateDirectory(elsewhere);
        IReadOnlyList<string> offered = [.. ToolNames, "mcp__team__propose_team_memory", "mcp__team__jobs", "mcp__team__log_change"];

        string Prompt(string workspace)
        {
            Dictionary<string, TeamFile> cards = new(StringComparer.Ordinal) { ["Alpha"] = new TeamFile(new VersionedRef("household", "1"), null, workspace, null, string.Empty) };
            IReadOnlyList<TeamSummary> teams = TeamCatalog.Build([], [], [new TeamFolder("Alpha", [], false)], cards, teamsRoot);
            AgentsMdReader reader = new(new FakePromptSource(), new AgentsMdOptions(), NullLogger<AgentsMdReader>.Instance);
            SessionPromptSnapshot snapshot = SessionPromptInputs.Build(
                reader, new MemoryWarnings(NullLogger<MemoryWarnings>.Instance), teams, "nova", Path.Combine(dir.Path, "memory"), 50, ["Alpha"], teamsRoot, 50, 30, 40);
            return SystemPromptComposer.Compose(
                new Persona("Nova", "You are Nova."), new FakePromptSource(), "mcp__team__get_help", offered, [], string.Empty, memory: null, SessionScope.Shared,
                askHumanToolName: "mcp__team__ask_human", workspaces: snapshot.Workspaces);
        }

        AssertMatchesGolden("systemPrompt.secondBrain.txt", Prompt(own));
        Assert.NotEqual(Prompt(own), Prompt(elsewhere));
    }

    /// <summary>Without an <c>ask_human</c> name the composed prompt is the existing golden, byte for byte: an Adapter session that does not offer the tool says nothing about it.</summary>
    [Fact]
    public void SystemPrompt_WithoutAskHumanName_UnchangedFromExistingGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.Shared, askHumanToolName: null);

        AssertMatchesGolden("systemPrompt.txt", actual);
    }

    /// <summary>
    /// D16 P0-1 (RS §8.1): every <see cref="SystemPromptComposer.Compose(Persona, IPromptSource, string, IReadOnlyList{string})"/>
    /// overload ends its composed prompt with the <c>systemPrompt.sharedSession</c> text, shipped to
    /// every Persona in Phase 0 regardless of Skills or Memory.
    /// </summary>
    [Fact]
    public void SystemPrompt_EndsWithSharedSessionLine()
    {
        var persona = new Persona("Nova", "You are Nova.");
        var prompts = new FakePromptSource();
        var expected = prompts.Render("systemPrompt.sharedSession", new Dictionary<string, string>());

        var plain = SystemPromptComposer.Compose(persona, prompts, "mcp__team__get_help", ToolNames);
        Assert.EndsWith(expected, plain, StringComparison.Ordinal);

        var skill = TeamBuildingSkill();
        var withSkills = SystemPromptComposer.Compose(
            persona, prompts, "mcp__team__get_help", ToolNames, [skill], "mcp__team__read_skill");
        Assert.EndsWith(expected, withSkills, StringComparison.Ordinal);

        MemorySnapshot memory = new(@"E:\Huddle\App_Data\work\Nova\memory", [], NotListed: 0);
        var withMemory = SystemPromptComposer.Compose(
            persona, prompts, "mcp__team__get_help", ToolNames, [skill], "mcp__team__read_skill", memory);
        Assert.EndsWith(expected, withMemory, StringComparison.Ordinal);
    }

    /// <summary>
    /// RS §6.9: "Room identity stays out of the system prompt." The shared-session line names no
    /// Room, so it must never carry this Persona's Room name or id.
    /// </summary>
    [Fact]
    public void SystemPrompt_SharedSessionLine_HasNoRoomNameOrId()
    {
        var prompt = PromptCatalog.Get("systemPrompt.sharedSession");

        Assert.DoesNotContain("{{roomName}}", prompt.Default, StringComparison.Ordinal);
        Assert.DoesNotContain("{{roomId}}", prompt.Default, StringComparison.Ordinal);
        Assert.Empty(prompt.Placeholders);
    }

    /// <summary>
    /// D28, RS §6.9: with <see cref="SessionScope.PerRoom"/>, the composed prompt ends with
    /// <c>systemPrompt.roomSessions</c> instead of <c>systemPrompt.sharedSession</c> - every earlier
    /// part unchanged from <c>systemPrompt.txt</c>.
    /// </summary>
    [Fact]
    public void SystemPrompt_PerRoom_MatchesGolden()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.PerRoom);

        AssertMatchesGolden("systemPrompt.roomSessions.txt", actual);
    }

    /// <summary>Goldfish: pins the clean session's whole prompt, prefixed, for a Persona with one Skill and the ask_human tool. The golden is seeded by the first green run.</summary>
    [Fact]
    public void SystemPrompt_Clean_MatchesGolden()
    {
        Persona persona = new("Nova", "You are Nova.");
        IReadOnlyList<string> tools = [.. ToolNames, "mcp__team__goldfish_done"];

        string actual = SystemPromptComposer.ComposeClean(
            persona, new FakePromptSource(), "mcp__team__get_help", tools, [TeamBuildingSkill()], "mcp__team__read_skill", "mcp__team__ask_human");

        AssertMatchesGolden("systemPrompt.goldfish.txt", actual);
        Assert.Contains("mcp__team__goldfish_done", actual, StringComparison.Ordinal); // contains-ok: the Goldfish prompt names the offered, prefixed tool
    }

    /// <summary>Goldfish: pins the clean session's whole prompt for an Adapter that does not prefix tool names: every name is bare. The golden is seeded by the first green run.</summary>
    [Fact]
    public void SystemPrompt_Clean_Unprefixed_MatchesGolden()
    {
        Persona persona = new("Nova", "You are Nova.");
        IReadOnlyList<string> tools = [.. UnprefixedToolNames, "goldfish_done"];

        string actual = SystemPromptComposer.ComposeClean(
            persona, new FakePromptSource(), "get_help", tools, [TeamBuildingSkill()], "read_skill", "ask_human");

        AssertMatchesGolden("systemPrompt.goldfish.unprefixed.txt", actual);
        Assert.DoesNotContain("mcp__", actual, StringComparison.Ordinal);
    }

    /// <summary>Goldfish: a session that does not list the done tool still gets the bare name, never an unfilled placeholder.</summary>
    [Fact]
    public void SystemPrompt_Clean_NoDoneToolListed_FallsBackToBareName()
    {
        Persona persona = new("Nova", "You are Nova.");

        string actual = SystemPromptComposer.ComposeClean(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, null);

        Assert.DoesNotContain("{{goldfishDoneTool}}", actual, StringComparison.Ordinal);
        Assert.Contains("goldfish_done", actual, StringComparison.Ordinal); // contains-ok: the fallback is the bare tool name inside prose
    }

    /// <summary>Goldfish: the clean prompt leaves out every block that carries Room history, Memory or standing work, and the Promised work paragraph.</summary>
    /// <param name="forbidden">Text that belongs only to a block a clean session must not read.</param>
    [Theory]
    [InlineData("memory/")]
    [InlineData("AGENTS.md")]
    [InlineData("Second Brain")]
    [InlineData("Room Sessions")]
    [InlineData("Needs You")]
    [InlineData("outputs")]
    public void SystemPrompt_Clean_LeavesOutTheOrdinaryBlocks(string forbidden)
    {
        Persona persona = new("Nova", "You are Nova.");
        IReadOnlyList<string> tools = [.. ToolNames, "mcp__team__goldfish_done"];

        string actual = SystemPromptComposer.ComposeClean(
            persona, new FakePromptSource(), "mcp__team__get_help", tools, [TeamBuildingSkill()], "mcp__team__read_skill", "mcp__team__ask_human");

        Assert.DoesNotContain(forbidden, actual, StringComparison.Ordinal);
    }

    /// <summary>Goldfish: the clean prompt does not carry the Promised work paragraph, which the ordinary prompt does.</summary>
    [Fact]
    public void SystemPrompt_Clean_LeavesOutPromisedWork()
    {
        Persona persona = new("Nova", "You are Nova.");
        string promisedWork = PromptCatalog.Get("systemPrompt.promisedWork").Default;
        IReadOnlyList<string> tools = [.. ToolNames, "mcp__team__goldfish_done"];

        string clean = SystemPromptComposer.ComposeClean(
            persona, new FakePromptSource(), "mcp__team__get_help", tools, [], string.Empty, null);
        string ordinary = SystemPromptComposer.Compose(persona, new FakePromptSource(), "mcp__team__get_help", tools);

        Assert.DoesNotContain(promisedWork, clean, StringComparison.Ordinal);
        Assert.Contains(promisedWork, ordinary, StringComparison.Ordinal); // contains-ok: the control proves the text is searched for correctly
    }

    /// <summary>
    /// D28, RS §6.9: with <see cref="SessionScope.PerRoom"/> and a non-null Memory index, the
    /// composed prompt appends <c>systemPrompt.roomSessionsCarry</c> as its own trailing part, after
    /// <c>systemPrompt.roomSessions</c> - the two routes (memory, File Changes) it names only exist
    /// when a Memory index is present.
    /// </summary>
    [Fact]
    public void SystemPrompt_PerRoomWithMemory_AppendsCarry()
    {
        var persona = new Persona("Nova", "You are Nova.");
        var skill = TeamBuildingSkill();
        MemorySnapshot memory = new(
            @"E:\Huddle\App_Data\work\Nova\memory",
            [
                new MemoryEntry("The Human prefers C# for all code.", @"E:\Huddle\App_Data\work\Nova\memory\code-language.md"),
                new MemoryEntry("Launch is targeted for 2026-11-01.", @"E:\Huddle\App_Data\work\Nova\memory\launch-date.md"),
            ],
            NotListed: 0);

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [skill], "mcp__team__read_skill", memory, SessionScope.PerRoom);

        AssertMatchesGolden("systemPrompt.roomSessions.memory.txt", actual);
    }

    /// <summary>D28: with <see cref="SessionScope.PerRoom"/> and no Memory index, no <c>systemPrompt.roomSessionsCarry</c> part is appended.</summary>
    [Fact]
    public void SystemPrompt_PerRoomNoMemory_NoCarry()
    {
        var persona = new Persona("Nova", "You are Nova.");
        var prompts = new FakePromptSource();

        var actual = SystemPromptComposer.Compose(
            persona, prompts, "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.PerRoom);

        var carry = prompts.Render("systemPrompt.roomSessionsCarry", new Dictionary<string, string>());
        Assert.DoesNotContain(carry, actual, StringComparison.Ordinal);
    }

    /// <summary>D28: with <see cref="SessionScope.Shared"/>, the composed prompt is unchanged from the pre-D28 golden.</summary>
    [Fact]
    public void SystemPrompt_SharedMode_Unchanged()
    {
        var persona = new Persona("Nova", "You are Nova.");

        var actual = SystemPromptComposer.Compose(
            persona, new FakePromptSource(), "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.Shared);

        AssertMatchesGolden("systemPrompt.txt", actual);
    }

    /// <summary>RS §9 E-8: a configured override for <c>systemPrompt.sharedSession</c> is used only in <see cref="SessionScope.Shared"/>, never rendered for <see cref="SessionScope.PerRoom"/>.</summary>
    [Fact]
    public void SharedSessionOverride_UsedOnlyInSharedMode()
    {
        var persona = new Persona("Nova", "You are Nova.");
        var prompts = new FakePromptSource();
        prompts.SetOverride("systemPrompt.sharedSession", "OVERRIDDEN SHARED TEXT");

        var shared = SystemPromptComposer.Compose(
            persona, prompts, "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.Shared);
        Assert.Contains("OVERRIDDEN SHARED TEXT", shared, StringComparison.Ordinal);

        var perRoom = SystemPromptComposer.Compose(
            persona, prompts, "mcp__team__get_help", ToolNames, [], string.Empty, memory: null, SessionScope.PerRoom);
        Assert.DoesNotContain("OVERRIDDEN SHARED TEXT", perRoom, StringComparison.Ordinal);
    }

    /// <summary>
    /// Pins <see cref="GetHelpTool"/>'s rendered body when constructed with the six real chat tools,
    /// exactly as <c>GetHelpToolTests</c> constructs them.
    /// </summary>
    [Fact]
    public async Task GetHelp_MatchesGolden()
    {
        var ct = TestContext.Current.CancellationToken;
        using TempDataDir rawDir = new();
        Agency.Huddle.App.Data.RawBaselineStore baselines = new(rawDir.Options());
        string rawFile = Path.Combine(rawDir.Path, "Teams", "Nova", "raw", "brief.txt");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(rawFile)!);
        await File.WriteAllTextAsync(rawFile, "filed text", ct);
        // The baseline says one byte more than the file holds, so brief.txt is the one changed raw file listed.
        baselines.Record("Teams/Nova/raw/brief.txt", new FileInfo(rawFile).Length + 1, File.GetLastWriteTimeUtc(rawFile));
        var (tool, _) = await BuildToolsAsync(ct, ["Nova", "Ops"], baselines, rawDir.Options().Value);

        var actual = await tool.InvokeAsync(new JsonObject(), ct);

        AssertMatchesGolden("getHelp.txt", actual);
    }

    /// <summary>Issue 551: pins <see cref="GetHelpTool"/>'s rendered body for a session that passes the browser, so the BROWSER topic and its place are visible in review.</summary>
    [Fact]
    public async Task GetHelp_WithBrowser_MatchesGolden()
    {
        var ct = TestContext.Current.CancellationToken;
        var (tool, _) = await BuildToolsAsync(ct, browser: true);

        var actual = await tool.InvokeAsync(new JsonObject(), ct);

        AssertMatchesGolden("getHelp.browser.txt", actual);
    }

    /// <summary>Pins every <see cref="IAppTool.Description"/> across get_help and the six chat tools.</summary>
    [Fact]
    public async Task ToolDescriptions_MatchGolden()
    {
        var ct = TestContext.Current.CancellationToken;
        var (getHelp, others) = await BuildToolsAsync(ct);

        var lines = new List<string> { $"{getHelp.Name}: {getHelp.Description}" };
        lines.AddRange(others.Select(tool => $"{tool.Name}: {tool.Description}"));
        var actual = string.Join('\n', lines);

        AssertMatchesGolden("toolDescriptions.txt", actual);
    }

    /// <summary>Pins <see cref="TurnPromptFramer.BuildPrompt"/> for a turn with no catch-up messages.</summary>
    [Fact]
    public void BuildPrompt_NoCatchUp_MatchesGolden()
    {
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []);

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptPlain.txt", actual);
    }

    /// <summary>Pins <see cref="TurnPromptFramer.BuildPrompt"/> for a turn carrying two catch-up messages.</summary>
    [Fact]
    public void BuildPrompt_WithCatchUp_MatchesGolden()
    {
        CaughtUpMessage[] missed =
        [
            new("Alice", "did anyone see the release notes?"),
            new("Bob", "I have not, checking now"),
        ];
        var item = new WorkItem("room-2", "Nova & Friends", "Bob", "@Nova are you there?", missed);

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptCatchUp.txt", actual);
    }

    /// <summary>
    /// Pins <see cref="TurnPromptFramer.BuildPrompt"/> for a Greeting Turn (Spec §6.14): no triggering
    /// Message and no catch-up context, built through the same path the runner uses to queue one.
    /// </summary>
    [Fact]
    public void TurnPromptGreeting_MatchesGolden()
    {
        var item = new WorkItem(
            "room-3", "Chief of Staff", string.Empty, string.Empty, [], WorkItemKind.Greeting);

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptGreeting.txt", actual);
    }

    /// <summary>
    /// Pins <see cref="TurnPromptFramer.BuildPrompt"/> for a Turn carrying a non-empty File Changes
    /// report together with Catch-up context, per FC §6.8: the File Changes block goes first, ahead
    /// of Catch-up, then exactly what today's Catch-up path already writes. The golden file was
    /// written by hand from FC §6.8's sample, not seeded from this test's own output.
    /// </summary>
    [Fact]
    public void BuildPrompt_WithFileChangesAndCatchUp_MatchesGolden()
    {
        FileChangesReport report = new(
            [
                new FileChange(FileChangeKind.Changed, @"E:\Huddle\App_Data\work\Nova\memory\launch-date.md"),
                new FileChange(FileChangeKind.Added, @"E:\Huddle\App_Data\Shared\pricing\2026.md"),
                new FileChange(FileChangeKind.Deleted, @"E:\Huddle\App_Data\work\Nova\notes\old.md"),
            ],
            NotListed: 12,
            Unchecked: [@"E:\Huddle\App_Data\Shared\big-folder"],
            MaxFilesPerFolder: 5000);
        CaughtUpMessage[] missed =
        [
            new("Alice", "did anyone see the release notes?"),
            new("Bob", "I have not, checking now"),
        ];
        var item = new WorkItem("room-2", "Nova & Friends", "Bob", "@Nova are you there?", missed) with { HookBlocks = FileChangesTestBlocks.Of(report, new FakePromptSource()) };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptFileChanges.txt", actual);
    }

    /// <summary>
    /// Pins <see cref="TurnPromptFramer.BuildPrompt"/>'s <c>by you</c> suffix (FC §6.15, D13): a change
    /// carrying <see cref="FileChange.ByYouRoomName"/> gets <c>turn.fileByYouSuffix</c> appended to
    /// its line.
    /// </summary>
    [Fact]
    public void BuildPrompt_ByYouLine_MatchesGolden()
    {
        FileChangesReport report = new(
            [new FileChange(FileChangeKind.Added, @"E:\Huddle\App_Data\work\Nova\memory\code-language.md", "Alpha")],
            NotListed: 0,
            Unchecked: []);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { HookBlocks = FileChangesTestBlocks.Of(report, new FakePromptSource()) };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptFileChangesByYou.txt", actual);
    }

    /// <summary>
    /// Pins the Team Rename notices (Team Rename Spec §6.2, tr8): a Team notice and a Project notice, as the hook adds them, lead the
    /// Turn's text as hook blocks.
    /// </summary>
    [Fact]
    public void BuildPrompt_TeamRenamedBlocks_MatchesGolden()
    {
        var prompts = new FakePromptSource();
        string team = prompts.Say("turn.teamRenamed", ("oldName", "Marketing"), ("newName", "Growth"));
        string project = prompts.Say("turn.projectRenamed", ("team", "Growth"), ("oldProject", "Launch"), ("newProject", "Launch-2027"));
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { HookBlocks = [team, project] };

        var actual = TurnPromptFramer.BuildPrompt(item, prompts);

        AssertMatchesGolden("turnPromptTeamRenamed.txt", actual);
    }

    /// <summary>
    /// An empty (or absent) File Changes report leaves <c>turnPromptPlain.txt</c> and
    /// <c>turnPromptCatchUp.txt</c> byte-identical to today's output: "absent means unchanged".
    /// </summary>
    [Fact]
    public void BuildPrompt_EmptyReport_ByteIdenticalToExistingGoldens()
    {
        var plainWithEmpty = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { HookBlocks = FileChangesTestBlocks.Of(FileChangesReport.Empty, new FakePromptSource()) };
        AssertMatchesGolden("turnPromptPlain.txt", TurnPromptFramer.BuildPrompt(plainWithEmpty, new FakePromptSource()));

        var plainWithNull = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { HookBlocks = FileChangesTestBlocks.Of(null, new FakePromptSource()) };
        AssertMatchesGolden("turnPromptPlain.txt", TurnPromptFramer.BuildPrompt(plainWithNull, new FakePromptSource()));

        CaughtUpMessage[] missed =
        [
            new("Alice", "did anyone see the release notes?"),
            new("Bob", "I have not, checking now"),
        ];
        var catchUpWithEmpty = new WorkItem("room-2", "Nova & Friends", "Bob", "@Nova are you there?", missed) with { HookBlocks = FileChangesTestBlocks.Of(FileChangesReport.Empty, new FakePromptSource()) };
        AssertMatchesGolden("turnPromptCatchUp.txt", TurnPromptFramer.BuildPrompt(catchUpWithEmpty, new FakePromptSource()));

        var catchUpWithNull = new WorkItem("room-2", "Nova & Friends", "Bob", "@Nova are you there?", missed) with { HookBlocks = FileChangesTestBlocks.Of(null, new FakePromptSource()) };
        AssertMatchesGolden("turnPromptCatchUp.txt", TurnPromptFramer.BuildPrompt(catchUpWithNull, new FakePromptSource()));
    }

    /// <summary>A Greeting Turn never carries a File Changes block, even with a non-empty report.</summary>
    [Fact]
    public void BuildPrompt_Greeting_HasNoFileChangesBlock()
    {
        FileChangesReport report = new(
            [new FileChange(FileChangeKind.Changed, @"E:\Huddle\App_Data\work\Nova\memory\launch-date.md")],
            NotListed: 0,
            Unchecked: []);
        var item = new WorkItem(
            "room-3", "Chief of Staff", string.Empty, string.Empty, [], WorkItemKind.Greeting) with { HookBlocks = FileChangesTestBlocks.Of(report, new FakePromptSource()) };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptGreeting.txt", actual);
    }

    /// <summary>
    /// Pins <see cref="TurnPromptFramer.BuildPrompt"/> for a fresh Room Session's first Turn (RS §6.5):
    /// the Transcript header, the omitted-count line, two Transcript lines, a blank line, then the
    /// triggering Message line. The golden file was written by hand from RS §6.5's sample, not
    /// seeded from this test's own output. It also guards LR-R2: at the catch-up defaults
    /// (<c>OmittedOwn</c> zero) the golden is unchanged, so a later change that alters it fails here.
    /// </summary>
    [Fact]
    public void BuildPrompt_FreshTranscript_MatchesGolden()
    {
        TranscriptCatchUp transcript = new(
            Resumed: false,
            Messages:
            [
                new ChatMessage("m1", DateTimeOffset.UtcNow, "hu-1", "Human", "Three options for the Porto weekend, please."),
                new ChatMessage("m2", DateTimeOffset.UtcNow, "nova-1", "Nova", "1. Ribeira riverside hotel … 2. Foz beach apartment … 3. Boavista flat …"),
            ],
            Omitted: 12);
        var item = new WorkItem("01J8PORTO", "Porto trip", "Human", "go with option 2", []) with { Transcript = transcript };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptTranscript.txt", actual);
    }

    /// <summary>
    /// Pins <see cref="TurnPromptFramer.BuildPrompt"/> for a resumed Room Session's first Turn (RS §6.5):
    /// the resumed header, no omitted-count line (<c>Omitted</c> is zero), the Messages posted while
    /// closed, then the triggering Message line. It also guards LR-R2: at the catch-up defaults the
    /// golden is unchanged, so a later change that alters it fails here.
    /// </summary>
    [Fact]
    public void BuildPrompt_ResumedTranscript_MatchesGolden()
    {
        TranscriptCatchUp transcript = new(
            Resumed: true,
            Messages: [new ChatMessage("m3", DateTimeOffset.UtcNow, "hu-1", "Human", "any update?")],
            Omitted: 0);
        var item = new WorkItem("01J8PORTO", "Porto trip", "Human", "go with option 2", []) with { Transcript = transcript };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptTranscriptResumed.txt", actual);
    }

    /// <summary>An item carrying both <see cref="WorkItem.MissedMessages"/> and a non-empty <see cref="WorkItem.Transcript"/> renders only the Transcript (RS §6.5: "it replaces the buffer on that Turn only").</summary>
    [Fact]
    public void BuildPrompt_TranscriptReplacesBuffer()
    {
        TranscriptCatchUp transcript = new(
            Resumed: false,
            Messages: [new ChatMessage("m1", DateTimeOffset.UtcNow, "hu-1", "Human", "from the transcript")],
            Omitted: 0);
        CaughtUpMessage[] missed = [new("Alice", "from the buffer, must not appear")];
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", missed) with { Transcript = transcript };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        Assert.DoesNotContain("from the buffer, must not appear", actual, StringComparison.Ordinal);
        Assert.Contains("from the transcript", actual, StringComparison.Ordinal);
    }

    /// <summary>RS §8.2: the File Changes block, then the Transcript block, then the triggering Message.</summary>
    [Fact]
    public void BuildPrompt_FileChangesThenTranscriptThenMessage()
    {
        FileChangesReport report = new(
            [new FileChange(FileChangeKind.Changed, @"E:\Huddle\App_Data\work\Nova\memory\launch-date.md")],
            NotListed: 0,
            Unchecked: []);
        TranscriptCatchUp transcript = new(
            Resumed: false,
            Messages: [new ChatMessage("m1", DateTimeOffset.UtcNow, "hu-1", "Human", "earlier text")],
            Omitted: 0);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { HookBlocks = FileChangesTestBlocks.Of(report, new FakePromptSource()), Transcript = transcript };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        var fileChangesIndex = actual.IndexOf("Since your last Turn", StringComparison.Ordinal);
        var transcriptIndex = actual.IndexOf("This is a new session", StringComparison.Ordinal);
        var messageIndex = actual.IndexOf("hello there", StringComparison.Ordinal);
        Assert.True(fileChangesIndex >= 0 && transcriptIndex > fileChangesIndex && messageIndex > transcriptIndex);
    }

    /// <summary>An empty (or absent) <see cref="WorkItem.Transcript"/> leaves <c>turnPromptPlain.txt</c> byte-identical to today's output.</summary>
    [Fact]
    public void BuildPrompt_EmptyTranscript_ByteIdenticalToToday()
    {
        var emptyTranscript = new TranscriptCatchUp(Resumed: false, Messages: [], Omitted: 0);
        var withEmpty = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { Transcript = emptyTranscript };
        AssertMatchesGolden("turnPromptPlain.txt", TurnPromptFramer.BuildPrompt(withEmpty, new FakePromptSource()));

        var withNull = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { Transcript = null };
        AssertMatchesGolden("turnPromptPlain.txt", TurnPromptFramer.BuildPrompt(withNull, new FakePromptSource()));
    }

    /// <summary>Pins <see cref="TurnPromptFramer.BuildPrompt"/>'s Library documents block (Spec §6.14) for two documents with no inlined text, matching the Spec's own sample.</summary>
    [Fact]
    public void BuildPrompt_LibraryDocuments_MatchesGolden()
    {
        LibraryDocumentsReport report = new(
            [
                new LibraryDocumentItem(@"E:\Data\Teams\Marketing\Launch Q4\plan.md", "Team Marketing, Project Launch Q4", "3 KB", null, false, 3072, false),
                new LibraryDocumentItem(@"E:\Repos\Huddle\docs\Huddle.Library-Specifications.md", "pinned root \"Huddle docs\"", "41 KB", null, false, 41984, false),
            ],
            NotListed: 0,
            MaxInlineBytes: 16384);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = report };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptLibraryDocs.txt", actual);
    }

    /// <summary>Pins <see cref="TurnPromptFramer.BuildPrompt"/>'s Library documents block when a document's text is inlined (Spec §6.14): one document with its full text fenced, one truncated with the cut note appended.</summary>
    [Fact]
    public void BuildPrompt_LibraryDocumentsInlined_MatchesGolden()
    {
        LibraryDocumentsReport report = new(
            [
                new LibraryDocumentItem(@"E:\Data\Teams\Marketing\Launch Q4\notes.md", "Team Marketing, Project Launch Q4", "120 B", "Meeting notes: ship by Friday.", false, 120, false),
                new LibraryDocumentItem(@"E:\Repos\Huddle\docs\Huddle.Library-Specifications.md", "pinned root \"Huddle docs\"", "41 KB", "# Spec begins here.", true, 41984, false),
            ],
            NotListed: 0,
            MaxInlineBytes: 20);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = report };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        AssertMatchesGolden("turnPromptLibraryDocsInline.txt", actual);
    }

    /// <summary>RS §8.2 extended by Spec §6.14: the File Changes block, then the Library documents block, then the Catch-up (Transcript) block, then the triggering Message, each ascending in the built text.</summary>
    [Fact]
    public void BuildPrompt_FileChangesThenLibraryThenCatchUp()
    {
        FileChangesReport fileChanges = new(
            [new FileChange(FileChangeKind.Changed, @"E:\Huddle\App_Data\work\Nova\memory\launch-date.md")],
            NotListed: 0,
            Unchecked: []);
        LibraryDocumentsReport library = new(
            [new LibraryDocumentItem(@"E:\Data\Teams\Marketing\Launch Q4\plan.md", "Team Marketing, Project Launch Q4", "3 KB", null, false, 3072, false)],
            NotListed: 0,
            MaxInlineBytes: 16384);
        TranscriptCatchUp transcript = new(
            Resumed: false,
            Messages: [new ChatMessage("m1", DateTimeOffset.UtcNow, "hu-1", "Human", "earlier text")],
            Omitted: 0);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", [])
            with
        { HookBlocks = FileChangesTestBlocks.Of(fileChanges, new FakePromptSource()), LibraryDocuments = library, Transcript = transcript };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        var fileChangesIndex = actual.IndexOf("Since your last Turn", StringComparison.Ordinal);
        var libraryIndex = actual.IndexOf("Library documents mentioned", StringComparison.Ordinal);
        var transcriptIndex = actual.IndexOf("This is a new session", StringComparison.Ordinal);
        var messageIndex = actual.IndexOf("hello there", StringComparison.Ordinal);
        Assert.True(fileChangesIndex >= 0 && libraryIndex > fileChangesIndex && transcriptIndex > libraryIndex && messageIndex > transcriptIndex);
    }

    /// <summary>An empty (or absent) <see cref="WorkItem.LibraryDocuments"/> leaves <c>turnPromptPlain.txt</c> byte-identical to today's output: "absent means unchanged" (Spec §6.14, mirroring FC §6.8).</summary>
    [Fact]
    public void BuildPrompt_EmptyLibraryReport_NoBlock()
    {
        LibraryDocumentsReport empty = new([], 0, 16384);
        var withEmpty = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = empty };
        AssertMatchesGolden("turnPromptPlain.txt", TurnPromptFramer.BuildPrompt(withEmpty, new FakePromptSource()));

        var withNull = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = null };
        AssertMatchesGolden("turnPromptPlain.txt", TurnPromptFramer.BuildPrompt(withNull, new FakePromptSource()));
    }

    /// <summary>When more documents were mentioned than the cap kept, the closing line reuses <c>turn.libraryDocsMore</c> (corrections-B6 item 1), not <c>turn.fileChangesMore</c>.</summary>
    [Fact]
    public void BuildPrompt_MoreThanCap_ShowsCount()
    {
        LibraryDocumentsReport report = new(
            [new LibraryDocumentItem(@"E:\Data\Teams\Marketing\Launch Q4\plan.md", "Team Marketing, Project Launch Q4", "3 KB", null, false, 3072, false)],
            NotListed: 5,
            MaxInlineBytes: 16384);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = report };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        Assert.Contains("\u2026and 5 more documents.", actual, StringComparison.Ordinal); // contains-ok: prompt text, not markup
    }

    /// <summary>Spec §6.14 + corrections-B5 item 32: the inline fence is the longest run of backticks already in the text, plus one, so a document containing a fenced triple-backtick sample cannot close the block early.</summary>
    [Fact]
    public void BuildPrompt_LibraryDocumentInline_TextWithTripleBackticks_UsesLongerFence()
    {
        const string text = "line one\n```\nline two\n```\nline three";
        LibraryDocumentsReport report = new(
            [new LibraryDocumentItem(@"E:\Data\Teams\Marketing\Launch Q4\notes.md", "Team Marketing, Project Launch Q4", "40 B", text, false, 40, false)],
            NotListed: 0,
            MaxInlineBytes: 16384);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = report };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        Assert.Contains("````\nline one\n```\nline two\n```\nline three\n````", actual, StringComparison.Ordinal); // contains-ok: prompt text, not markup
    }

    /// <summary>Corrections-B6 item 3: a document over <c>Library:MaxEditableBytes</c> renders <c>turn.libraryDocTooLarge</c> instead of being inlined, with the item's Location as the label, its path, and its Length in KB rounded up.</summary>
    [Fact]
    public void BuildPrompt_LibraryDocumentTooLarge_UsesTooLargeLine()
    {
        LibraryDocumentsReport report = new(
            [new LibraryDocumentItem(@"E:\Data\Teams\Marketing\Launch Q4\huge.zip", "Team Marketing, Project Launch Q4", "1465 KB", null, false, 1_500_000, true)],
            NotListed: 0,
            MaxInlineBytes: 16384);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = report };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        // contains-ok: prompt text, not markup
        Assert.Contains(
            @"- Team Marketing, Project Launch Q4: E:\Data\Teams\Marketing\Launch Q4\huge.zip (too large to include: 1465 KB; open it with your file tools)",
            actual,
            StringComparison.Ordinal);
    }

    /// <summary>A document's inlined text is written verbatim: placeholder-looking syntax inside it is never expanded by <see cref="TurnPromptFramer.BuildPrompt"/>'s own rendering.</summary>
    [Fact]
    public void BuildPrompt_LibraryDocumentText_WithPlaceholderSyntax_IsNotExpanded()
    {
        const string text = "See {{path}} for details.";
        LibraryDocumentsReport report = new(
            [new LibraryDocumentItem(@"E:\Data\Teams\Marketing\Launch Q4\notes.md", "Team Marketing, Project Launch Q4", "30 B", text, false, 30, false)],
            NotListed: 0,
            MaxInlineBytes: 16384);
        var item = new WorkItem("room-1", "Nova & You", "You", "hello there", []) with { LibraryDocuments = report };

        var actual = TurnPromptFramer.BuildPrompt(item, new FakePromptSource());

        Assert.Contains("See {{path}} for details.", actual, StringComparison.Ordinal); // contains-ok: prompt text, not markup
    }

    /// <summary>
    /// Builds <see cref="GetHelpTool"/> together with the six real chat tools it reports, using the
    /// same narrow construction <c>GetHelpToolTests</c> uses: each tool's <see cref="IAppTool.Description"/>
    /// is a plain property, so nothing here needs to actually invoke a tool, only resolve its
    /// constructor dependencies.
    /// </summary>
    /// <param name="ct">Cancels directory initialisation.</param>
    /// <param name="teamNames">The Agent's Team names for the Second Brain map; <see langword="null"/> leaves the section out.</param>
    /// <param name="baselines">The raw baselines behind the changed-raw list, or <see langword="null"/>.</param>
    /// <param name="teamOptions">Locates the Teams folder for the changed-raw scan, or <see langword="null"/>.</param>
    /// <param name="browser">Whether the session passes the browser, so get_help lists its topic.</param>
    /// <returns>The get_help tool, and the six tools it was built from, in the order it reports them.</returns>
    private static async Task<(GetHelpTool GetHelp, IReadOnlyList<IAppTool> Others)> BuildToolsAsync(
        CancellationToken ct,
        IReadOnlyList<string>? teamNames = null,
        Agency.Huddle.App.Data.RawBaselineStore? baselines = null,
        Agency.Huddle.App.TeamOptions? teamOptions = null,
        bool browser = false)
    {
        using var dir = new TempDataDir();
        var directory = await dir.CreateDirectoryAsync(ct);
        using var personaStore = dir.CreatePersonaStore();
        var store = dir.CreateChatStore();
        var events = new RoomEvents(NullLogger<RoomEvents>.Instance);
        var aliasSource = new FakeMentionAliasSource();
        var proposals = new ProposalStore(events);
        var options = TestOptions.Create();
        var chat = new ChatService(directory, store, events, aliasSource, options, proposals, new QuestionStore(events), NullLogger<ChatService>.Instance);

        var gateway = new FakeAgentGateway();
        var checker = new CandidateChecker(personaStore, directory, gateway);
        var follows = new RoomFollows();
        using TaskToolHarness taskHarness = new();
        using MemoryFolderGate memoryGate = new();
        IAppTool[] others =
        [
            new ListAgentsTool(directory, personaStore, new FakeTeamCatalog(), new FakePromptSource()),
            new CreateRoomTool(chat, directory, "caller-id", aliasSource, new FakePromptSource()),
            new InviteAgentTool(chat, directory, aliasSource, new FakePromptSource()),
            new PostMessageTool(chat, "caller-id", new FakePromptSource(), new OwnPosts(options)),
            new FollowRoomTool(follows, directory, "caller-id", new FakePromptSource()),
            new UnfollowRoomTool(follows, directory, "caller-id", new FakePromptSource()),
            new AskHumanTool(new QuestionStore(events), chat, directory, TimeProvider.System, "caller-id", new FakePromptSource()),
            new MemoryTool(
                "Nova",
                new AgentPaths(options),
                new TeamMemoryAccess(new Agency.Huddle.Tests.Teams.FakeTeamCatalog(), static _ => false),
                memoryGate,
                new NotAvailableRecycleBin(),
                new FakePromptSource(),
                options,
                new MemoryWarnings(NullLogger<MemoryWarnings>.Instance),
                NullLogger<MemoryTool>.Instance),
            new ValidateAgentTool(checker, new FakePromptSource()),
            new ProposeAgentsTool(proposals, checker, directory, new HireLimitGuard(new Agency.Huddle.Tests.Teams.FakeTeamCatalog(), options, static () => 0), TimeProvider.System, "test-agent", new FakePromptSource()),
            new CreateTaskTool(taskHarness.Service, taskHarness.Triggers, taskHarness.Directory, taskHarness.Sprints, new FakePromptSource(), "caller-id"),
            new GetTaskTool(taskHarness.Store, taskHarness.Sprints, new FakePromptSource()),
            new ListTasksTool(taskHarness.Store, taskHarness.Directory, taskHarness.Personas, taskHarness.Sprints, new FakePromptSource(), "caller-id"),
            new NextTaskTool(taskHarness.Store, taskHarness.Directory, new FakePromptSource(), "caller-id"),
            new UpdateTaskTool(taskHarness.Service, taskHarness.Store, taskHarness.Triggers, taskHarness.Directory, taskHarness.Sprints, new FakePromptSource(), "caller-id"),
            new CloseTaskTool(taskHarness.Service, taskHarness.Store, taskHarness.Triggers, taskHarness.Directory, new FakePromptSource(), "caller-id"),
            new ReopenTaskTool(taskHarness.Service, taskHarness.Store, taskHarness.Triggers, taskHarness.Directory, new FakePromptSource(), "caller-id"),
        ];

        // GetHelpTool lists only the ungated tools (those not in SkillGrants.Grantable).
        // Skill-gated tools (validate_agent, propose_agents) are only offered to a Persona holding a Skill that lists them.
        // A Persona with no Skills should not see them in get_help.
        var ungatedTools = others.Where(tool => !SkillGrants.Grantable.Contains(tool.Name, StringComparer.Ordinal)).ToList();
        var getHelp = new GetHelpTool(ungatedTools, new FakePromptSource(), "mcp__team__", teamNames, baselines, teamOptions, browser);

        return (getHelp, others);
    }

    /// <summary>
    /// Resolves the real shipped <c>team-building</c> Skill's Name, Description and Tools from
    /// <see cref="SkillCatalog.All"/> through <see cref="SkillValidator.Validate"/> - the same path
    /// <see cref="SkillStore"/> uses at run time - rather than pasting its description into this test,
    /// so <c>Golden/systemPrompt.skills.txt</c> is the only place that wording is frozen.
    /// </summary>
    /// <returns>The resolved <c>team-building</c> Skill, with no on-disk override.</returns>
    private static Skill TeamBuildingSkill()
    {
        SkillValidation validation = SkillValidator.Validate("team-building", SkillCatalog.All["team-building"]);
        Assert.NotNull(validation.Description);

        return new Skill("team-building", validation.Description, validation.Tools, validation.Files, SkillSource.Default, null);
    }

    /// <summary>
    /// Compares <paramref name="actual"/>, byte-for-byte after line-ending normalisation, against the
    /// committed golden file named <paramref name="fileName"/> under <c>Acp/Golden</c>. A missing
    /// golden file is seeded from <paramref name="actual"/> and the test fails, so a first run
    /// produces something to inspect before it is committed.
    /// </summary>
    /// <param name="fileName">The golden file's name, under <c>tests/Huddle.Tests/Acp/Golden</c>.</param>
    /// <param name="actual">The freshly produced text to compare.</param>
    private static void AssertMatchesGolden(string fileName, string actual)
    {
        var normalizedActual = actual.Replace("\r\n", "\n", StringComparison.Ordinal);
        var path = GoldenFilePath(fileName);

        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, normalizedActual);
            Assert.Fail($"Golden file '{fileName}' did not exist and has been seeded at '{path}'. Inspect it, then re-run.");
        }

        var expected = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);

        Assert.Equal(expected, normalizedActual);
    }

    /// <summary>
    /// Locates a golden file under the repository's <c>tests/Huddle.Tests/Acp/Golden</c> directory by
    /// walking up from the test binary's own directory until <c>Huddle.slnx</c> is found, the same
    /// approach <c>TeamWebApplicationFactory.FindAppContentRoot</c> uses to locate <c>src/Huddle.App</c>.
    /// </summary>
    /// <param name="fileName">The golden file's name.</param>
    /// <returns>The golden file's full path, whether or not it exists yet.</returns>
    private static string GoldenFilePath(string fileName)
    {
        return RepoPaths.Data(Path.Combine("Golden", fileName));
    }
}
