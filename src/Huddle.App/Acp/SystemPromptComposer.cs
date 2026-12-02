namespace Agency.Huddle.App.Acp;

using System.Globalization;
using Agency.Huddle.App.FileChanges;
using Agency.Huddle.App.Memory;
using Agency.Huddle.App.Acp.Sessions;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.Teams;

/// <summary>
/// Builds the full system prompt for an Agent's session: a short canned orientation naming
/// <c>mcp__team__get_help</c>, then the Persona's own text, then a fixed block that explains the
/// chat rules and names the application's own tools.
/// </summary>
/// <remarks>
/// <para>
/// Every part of the prompt except the Persona's own <see cref="Persona.Text"/> is a prompt: its text
/// comes from <see cref="IPromptSource"/>, which resolves a configured override or falls back to
/// <see cref="PromptCatalog"/>'s default. The Persona's text has no prompt key — it is structural, not
/// model-facing configuration, so it is spliced in as-is between the orientation and the identity
/// prompt. The composition order itself, and the blank line joining the five parts, are fixed here in
/// code and are not configurable.
/// </para>
/// <para>
/// acp-agent-guide.md §3.6 is binding here: the tools must be named with their full <c>mcp__team__</c>
/// prefix, or a deferred-tool-mode model reports that no such tool exists rather than finding it by a
/// looser name. Getting this wrong cost a previous author four rounds of debugging. That prefix is
/// applied by the caller, in code, from the same tool-server name it hands to <c>AppToolServer</c> —
/// never typed into a prompt's template — so <c>Compose</c> receives both <c>toolNames</c> and
/// <c>helpToolName</c> already prefixed, and only has to join and wrap them. This type holds no
/// <c>"mcp__team__"</c> literal of its own, for either one.
/// </para>
/// <para>
/// The leading block is the progressive-discovery entry point. It says what kind of application this
/// is and points at <see cref="Tools.GetHelpTool"/>, which carries the full detail and is paid for
/// only when a model actually asks. The fixed block below the Persona is deliberately kept as well:
/// it is the same guidance inline, so an Agent that never calls a tool still behaves correctly, and
/// <c>get_help</c> is an amplification rather than a precondition.
/// </para>
/// </remarks>
internal static class SystemPromptComposer
{
    /// <summary>
    /// The column at which <see cref="WrapToolNames"/> wraps the joined tool list. Chosen to reproduce
    /// the hand-wrapped literal this composer replaced; see the type-level remarks.
    /// </summary>
    private const int ToolNameWrapWidth = 80;

    /// <summary>
    /// A Team with at most this many Projects lists its empty Projects with <c>systemPrompt.memoryEmpty</c>;
    /// a Team with more leaves them out to save prompt space (Spec §6.4).
    /// </summary>
    private const int MaxProjectsListedWhenEmpty = 5;

    /// <summary>Composes a Persona's full system prompt from its prompts and its own text.</summary>
    /// <param name="persona">The Persona whose <see cref="Persona.Text"/> and <see cref="Persona.Name"/> are spliced in.</param>
    /// <param name="prompts">Resolves each prompt's current text — a configured override, or the <see cref="PromptCatalog"/> default.</param>
    /// <param name="helpToolName">
    /// <see cref="Tools.GetHelpTool"/>'s own name, already carrying its full <c>mcp__team__</c> prefix
    /// (e.g. <c>"mcp__team__get_help"</c>). Named by the caller from the same tool instance it built,
    /// so this composer never retypes <c>"get_help"</c> or the prefix.
    /// </param>
    /// <param name="toolNames">
    /// Every tool name this session exposes, already carrying its full <c>mcp__team__</c> prefix, in
    /// the order they should be listed.
    /// </param>
    /// <returns>The five parts — orientation, Persona text, identity, chat rules, tools — joined with a blank line.</returns>
    internal static string Compose(Persona persona, IPromptSource prompts, string helpToolName, IReadOnlyList<string> toolNames)
    {
        return Compose(persona, prompts, helpToolName, toolNames, [], string.Empty);
    }

    /// <summary>
    /// Composes a Persona's full system prompt, with a sixth part naming its assigned Skills appended
    /// when it holds any (Spec §6.4). A Persona with no Skills gets output byte-identical to the
    /// four-argument overload, which is exactly this overload called with an empty Skill list.
    /// </summary>
    /// <param name="persona">The Persona whose <see cref="Persona.Text"/> and <see cref="Persona.Name"/> are spliced in.</param>
    /// <param name="prompts">Resolves each prompt's current text — a configured override, or the <see cref="PromptCatalog"/> default.</param>
    /// <param name="helpToolName">
    /// <see cref="Tools.GetHelpTool"/>'s own name, already carrying its full <c>mcp__team__</c> prefix
    /// (e.g. <c>"mcp__team__get_help"</c>). Named by the caller from the same tool instance it built,
    /// so this composer never retypes <c>"get_help"</c> or the prefix.
    /// </param>
    /// <param name="toolNames">
    /// Every tool name this session exposes, already carrying its full <c>mcp__team__</c> prefix, in
    /// the order they should be listed.
    /// </param>
    /// <param name="skills">The Persona's resolved Skills for this session; an empty list omits the block entirely.</param>
    /// <param name="readSkillToolName">
    /// <c>read_skill</c>'s own name, already carrying its full <c>mcp__team__</c> prefix. Only read when
    /// <paramref name="skills"/> is non-empty, so a caller with no Skills may pass an empty string.
    /// </param>
    /// <returns>
    /// The five parts joined with a blank line, plus a sixth Skills block when <paramref name="skills"/> is
    /// non-empty.
    /// </returns>
    internal static string Compose(
        Persona persona,
        IPromptSource prompts,
        string helpToolName,
        IReadOnlyList<string> toolNames,
        IReadOnlyList<Skill> skills,
        string readSkillToolName)
    {
        return Compose(persona, prompts, helpToolName, toolNames, skills, readSkillToolName, memory: null);
    }

    /// <summary>
    /// Composes a Persona's full system prompt, with a seventh part carrying the Memory index
    /// appended after the Skills block (FC §6.15), when <paramref name="memory"/> is non-null. A
    /// <see langword="null"/> <paramref name="memory"/> gets output byte-identical to the six-argument
    /// overload, which is exactly this overload called with <paramref name="memory"/> null.
    /// </summary>
    /// <param name="persona">The Persona whose <see cref="Persona.Text"/> and <see cref="Persona.Name"/> are spliced in.</param>
    /// <param name="prompts">Resolves each prompt's current text — a configured override, or the <see cref="PromptCatalog"/> default.</param>
    /// <param name="helpToolName">
    /// <see cref="Tools.GetHelpTool"/>'s own name, already carrying its full <c>mcp__team__</c> prefix
    /// (e.g. <c>"mcp__team__get_help"</c>). Named by the caller from the same tool instance it built,
    /// so this composer never retypes <c>"get_help"</c> or the prefix.
    /// </param>
    /// <param name="toolNames">
    /// Every tool name this session exposes, already carrying its full <c>mcp__team__</c> prefix, in
    /// the order they should be listed.
    /// </param>
    /// <param name="skills">The Persona's resolved Skills for this session; an empty list omits the block entirely.</param>
    /// <param name="readSkillToolName">
    /// <c>read_skill</c>'s own name, already carrying its full <c>mcp__team__</c> prefix. Only read when
    /// <paramref name="skills"/> is non-empty, so a caller with no Skills may pass an empty string.
    /// </param>
    /// <param name="memory">
    /// The Agent's Memory index, built at session start (FC §6.15), or <see langword="null"/> when the
    /// resolved Adapter cannot read files, or File Changes is disabled for this installation.
    /// </param>
    /// <returns>
    /// The five parts joined with a blank line, plus a sixth Skills block when <paramref name="skills"/>
    /// is non-empty, plus a seventh memory block when <paramref name="memory"/> is non-null.
    /// </returns>
    internal static string Compose(
        Persona persona,
        IPromptSource prompts,
        string helpToolName,
        IReadOnlyList<string> toolNames,
        IReadOnlyList<Skill> skills,
        string readSkillToolName,
        MemorySnapshot? memory)
    {
        return Compose(persona, prompts, helpToolName, toolNames, skills, readSkillToolName, memory, SessionScope.Shared);
    }

    /// <summary>
    /// Composes a Persona's full system prompt, choosing D28's per-mode truthful text (RS §6.9) from
    /// <paramref name="scope"/> instead of always appending <c>systemPrompt.sharedSession</c>.
    /// <see cref="SessionScope.Shared"/> reproduces the seven-argument overload's output
    /// byte-for-byte, which is exactly this overload called with <see cref="SessionScope.Shared"/>.
    /// </summary>
    /// <param name="persona">The Persona whose <see cref="Persona.Text"/> and <see cref="Persona.Name"/> are spliced in.</param>
    /// <param name="prompts">Resolves each prompt's current text — a configured override, or the <see cref="PromptCatalog"/> default.</param>
    /// <param name="helpToolName">
    /// <see cref="Tools.GetHelpTool"/>'s own name, already carrying its full <c>mcp__team__</c> prefix
    /// (e.g. <c>"mcp__team__get_help"</c>). Named by the caller from the same tool instance it built,
    /// so this composer never retypes <c>"get_help"</c> or the prefix.
    /// </param>
    /// <param name="toolNames">
    /// Every tool name this session exposes, already carrying its full <c>mcp__team__</c> prefix, in
    /// the order they should be listed.
    /// </param>
    /// <param name="skills">The Persona's resolved Skills for this session; an empty list omits the block entirely.</param>
    /// <param name="readSkillToolName">
    /// <c>read_skill</c>'s own name, already carrying its full <c>mcp__team__</c> prefix. Only read when
    /// <paramref name="skills"/> is non-empty, so a caller with no Skills may pass an empty string.
    /// </param>
    /// <param name="memory">
    /// The Agent's Memory index, built at session start (FC §6.15), or <see langword="null"/> when the
    /// resolved Adapter cannot read files, or File Changes is disabled for this installation. Also
    /// gates <c>systemPrompt.roomSessionsCarry</c> in <see cref="SessionScope.PerRoom"/> (RS §6.9: the
    /// carry line only applies when the two routes it names - memory, File Changes - exist).
    /// </param>
    /// <param name="scope">
    /// Which of RS §6.9's two truthful texts this session gets, resolved by the caller from the
    /// Adapter Profile's <see cref="AdapterProfile.SessionPerRoom"/>.
    /// </param>
    /// <param name="teamMemory">
    /// The Persona's Team Memory snapshot, or <see langword="null"/> for none. A snapshot with no Groups
    /// adds nothing, so <see langword="null"/> and an empty snapshot give byte-identical output.
    /// </param>
    /// <param name="askHumanToolName">
    /// <c>ask_human</c>'s own name, already carrying its full prefix, or <see langword="null"/> when the
    /// session does not offer it. When set, <c>systemPrompt.askHuman</c> follows the tools paragraph.
    /// </param>
    /// <param name="roleBlock">
    /// The hired member's role block (Task 29, MS-7), or <see langword="null"/> for a Persona with no
    /// <c>_role</c>; <see langword="null"/> leaves the output byte-identical to a call without it. When
    /// set, <c>systemPrompt.roleBlock</c> follows the tools paragraph and any asking-the-Human paragraph.
    /// </param>
    /// <param name="agentsMd">
    /// The Human's AGENTS.md files (Spec §8.1), or <see langword="null"/> or an empty snapshot for none; either
    /// leaves the output byte-identical to a call without it. When it holds a section, <c>systemPrompt.agentsMdLevels</c>
    /// and then one headed part per section follow the Persona's text and precede the identity part.
    /// </param>
    /// <param name="memoryChangesListed">
    /// Whether a memory file's change reaches the Agent as a File Change at the start of its next Turn, which
    /// needs File Changes on and an Adapter that reads files. When <see langword="false"/> the Memory block leaves
    /// out <c>systemPrompt.memoryChanges</c> and the per-Room closing leaves out <c>systemPrompt.roomSessionsCarry</c>,
    /// since both name File Changes (Memory spec §6.1). Defaults to <see langword="true"/>.
    /// </param>
    /// <param name="warnings">
    /// Warns, once per override text, about a <c>systemPrompt.teamMemory</c> override that still uses the old frame; <see langword="null"/> warns of nothing.
    /// </param>
    /// <param name="huddleMemory">
    /// The Huddle-wide Memory index (<c>Teams/memory/</c>), or <see langword="null"/> or an empty one for none; either leaves the output
    /// byte-identical to a call without it. Otherwise <c>systemPrompt.huddleMemory</c> follows the Memory block and precedes Team Memory.
    /// </param>
    /// <param name="outputs">
    /// The outputs index of the Persona's Teams, or <see langword="null"/> or an empty one for none; either leaves the output byte-identical to a
    /// call without it. Otherwise <c>systemPrompt.outputsIndex</c> follows Team Memory and precedes the closing part.
    /// </param>
    /// <param name="workspaces">
    /// The <c>(team, path)</c> of each Team with a readable workspace, in the Persona's <c>teams</c> order, or <see langword="null"/> for none;
    /// each adds one <c>systemPrompt.secondBrainWorkspace</c> part after the Second Brain summary.
    /// </param>
    /// <param name="needsYou">
    /// The <c>(scope, level)</c> of each of the Persona's Teams and Projects, or <see langword="null"/> or empty for none; either leaves the output
    /// byte-identical to a call without it. Otherwise <c>systemPrompt.needsYou</c> follows the outputs index and precedes the closing part.
    /// </param>
    /// <param name="browser">
    /// Whether the session passes the browser server to the Agent. <see langword="false"/> leaves the output byte-identical to a call without it;
    /// <see langword="true"/> adds <c>systemPrompt.browser</c> after the other tool paragraphs.
    /// </param>
    /// <param name="reportedDays">How many days the memory tool keeps a line of <c>reported.md</c>; filled into <c>{{reportedDays}}</c> of the Memory block.</param>
    /// <param name="memoryTidy">Whether the Memory Tidy Helper is on as the session starts; it fills <c>{{memoryTidy}}</c> of the Memory block.</param>
    /// <param name="playbooks">The Team Playbooks, or <see langword="null"/> or an empty one for none; they add the Playbook parts after the AGENTS.md block.</param>
    /// <returns>
    /// The five parts joined with a blank line, plus a sixth Skills block when <paramref name="skills"/>
    /// is non-empty, plus a seventh memory block when <paramref name="memory"/> is non-null, plus a
    /// Team Memory block right after it when <paramref name="teamMemory"/> holds a Group, plus a
    /// closing part chosen by <paramref name="scope"/>: <c>systemPrompt.sharedSession</c> for
    /// <see cref="SessionScope.Shared"/>, or <c>systemPrompt.roomSessions</c> — with
    /// <c>systemPrompt.roomSessionsCarry</c> as its own trailing part when <paramref name="memory"/>
    /// is non-null — for <see cref="SessionScope.PerRoom"/>.
    /// </returns>
    internal static string Compose(
        Persona persona,
        IPromptSource prompts,
        string helpToolName,
        IReadOnlyList<string> toolNames,
        IReadOnlyList<Skill> skills,
        string readSkillToolName,
        MemorySnapshot? memory,
        SessionScope scope,
        TeamMemorySnapshot? teamMemory = null,
        string? askHumanToolName = null,
        RoleBlockInput? roleBlock = null,
        AgentsMdSnapshot? agentsMd = null,
        bool memoryChangesListed = true,
        MemoryWarnings? warnings = null,
        MemorySnapshot? huddleMemory = null,
        OutputsSnapshot? outputs = null,
        IReadOnlyList<(string Team, string Path)>? workspaces = null,
        IReadOnlyList<(string Scope, string Level)>? needsYou = null,
        bool browser = false,
        int reportedDays = MemoryReportedOptions.DefaultKeepDays,
        bool memoryTidy = false,
        PlaybookSnapshot? playbooks = null)
    {
        IReadOnlyList<PromptPart> parts = ComposeParts(
            persona, prompts, helpToolName, toolNames, skills, readSkillToolName, memory, scope, teamMemory, askHumanToolName, roleBlock, agentsMd, memoryChangesListed, warnings, huddleMemory, outputs, workspaces, needsYou, browser, reportedDays, memoryTidy, playbooks);

        return string.Join("\n\n", parts.Select(static part => part.Text));
    }

    /// <summary>
    /// Composes the same prompt as <see cref="Compose(Persona, IPromptSource, string, IReadOnlyList{string}, IReadOnlyList{Skill}, string, MemorySnapshot?, SessionScope, TeamMemorySnapshot?, string?, RoleBlockInput?, AgentsMdSnapshot?, bool, MemoryWarnings?, MemorySnapshot?, OutputsSnapshot?, IReadOnlyList{ValueTuple{string, string}}?, IReadOnlyList{ValueTuple{string, string}}?, bool, int, bool, PlaybookSnapshot?)"/>
    /// but as labelled parts (Spec §6.4, §8.1): joined with a blank line, their text is the composed prompt. No part is empty.
    /// </summary>
    /// <param name="persona">The Persona whose text and name are spliced in.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="helpToolName"><c>get_help</c>'s own prefixed name.</param>
    /// <param name="toolNames">Every tool name this session exposes, prefixed, in listing order.</param>
    /// <param name="skills">The Persona's resolved Skills; an empty list omits the block.</param>
    /// <param name="readSkillToolName"><c>read_skill</c>'s prefixed name; read only when <paramref name="skills"/> is non-empty.</param>
    /// <param name="memory">The Agent's Memory index, or <see langword="null"/> for none.</param>
    /// <param name="scope">Which truthful closing text this session gets.</param>
    /// <param name="teamMemory">The Persona's Team Memory snapshot, or <see langword="null"/> for none.</param>
    /// <param name="askHumanToolName"><c>ask_human</c>'s prefixed name, or <see langword="null"/> when not offered.</param>
    /// <param name="roleBlock">The hired member's role block, or <see langword="null"/>.</param>
    /// <param name="agentsMd">The Human's AGENTS.md files, or <see langword="null"/>.</param>
    /// <param name="memoryChangesListed">Whether a memory file's change reaches the Agent as a File Change.</param>
    /// <param name="warnings">Warns once about an old-style Team Memory override; <see langword="null"/> warns of nothing.</param>
    /// <param name="huddleMemory">The Huddle-wide Memory index (<c>Teams/memory/</c>), or <see langword="null"/> or an empty one for none; it adds <c>systemPrompt.huddleMemory</c> between Memory and Team Memory.</param>
    /// <param name="outputs">The outputs index of the Persona's Teams, or <see langword="null"/> or an empty one for none; it adds <c>systemPrompt.outputsIndex</c> after Team Memory.</param>
    /// <param name="workspaces">The <c>(team, path)</c> of each Team with a readable workspace, in the Persona's <c>teams</c> order, or <see langword="null"/> for none; each adds one <c>systemPrompt.secondBrainWorkspace</c> part after the Second Brain summary.</param>
    /// <param name="needsYou">The <c>(scope, level)</c> of each of the Persona's Teams and Projects, or <see langword="null"/> or empty for none; it adds <c>systemPrompt.needsYou</c> after the outputs index.</param>
    /// <param name="browser">Whether the session passes the browser server; it adds <c>systemPrompt.browser</c> after the other tool paragraphs.</param>
    /// <param name="reportedDays">How many days the memory tool keeps a line of <c>reported.md</c>; filled into <c>{{reportedDays}}</c> of the Memory block.</param>
    /// <param name="memoryTidy">Whether the Memory Tidy Helper is on as the session starts; it fills <c>{{memoryTidy}}</c> of the Memory block.</param>
    /// <param name="playbooks">The Team Playbooks, or <see langword="null"/> or an empty one for none; they add the Playbook parts after the AGENTS.md block.</param>
    /// <returns>The labelled parts in prompt order.</returns>
    internal static IReadOnlyList<PromptPart> ComposeParts(
        Persona persona,
        IPromptSource prompts,
        string helpToolName,
        IReadOnlyList<string> toolNames,
        IReadOnlyList<Skill> skills,
        string readSkillToolName,
        MemorySnapshot? memory,
        SessionScope scope,
        TeamMemorySnapshot? teamMemory = null,
        string? askHumanToolName = null,
        RoleBlockInput? roleBlock = null,
        AgentsMdSnapshot? agentsMd = null,
        bool memoryChangesListed = true,
        MemoryWarnings? warnings = null,
        MemorySnapshot? huddleMemory = null,
        OutputsSnapshot? outputs = null,
        IReadOnlyList<(string Team, string Path)>? workspaces = null,
        IReadOnlyList<(string Scope, string Level)>? needsYou = null,
        bool browser = false,
        int reportedDays = MemoryReportedOptions.DefaultKeepDays,
        bool memoryTidy = false,
        PlaybookSnapshot? playbooks = null)
    {
        ArgumentNullException.ThrowIfNull(persona);
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentException.ThrowIfNullOrWhiteSpace(helpToolName);
        ArgumentNullException.ThrowIfNull(toolNames);
        ArgumentNullException.ThrowIfNull(skills);

        List<PromptPart> parts =
        [
            PromptOf(
                prompts,
                "Orientation",
                "systemPrompt.orientation",
                prompts.Render("systemPrompt.orientation", new Dictionary<string, string> { ["{{helpTool}}"] = helpToolName })),
            new("Persona text", new PromptPartSource.Persona(persona.Name), persona.Text),
        ];
        AddAgentsMdPart(parts, prompts, agentsMd);
        AddPlaybookParts(parts, prompts, playbooks, toolNames);
        AddIdentityParts(parts, prompts, persona, toolNames);

        AddToolParagraphs(parts, prompts, toolNames, askHumanToolName, browser);

        AddSecondBrainPart(parts, prompts, toolNames);
        AddWorkspaceParts(parts, prompts, workspaces);

        if (roleBlock is not null)
        {
            AddRoleParts(parts, prompts, roleBlock);
        }

        AddSkillsPart(parts, prompts, skills, readSkillToolName);

        AddMemoryParts(parts, prompts, memory, teamMemory, toolNames, memoryChangesListed, warnings, huddleMemory, reportedDays, memoryTidy);
        AddOutputsPart(parts, prompts, outputs);
        AddNeedsYouPart(parts, prompts, needsYou);

        AddClosingParts(parts, prompts, scope, memory is not null && memoryChangesListed);

        return parts;
    }

    /// <summary>The bare name of the tool that ends goldfish mode.</summary>
    private const string GoldfishDoneToolName = "goldfish_done";

    /// <summary>
    /// Composes the system prompt of a clean (goldfish) session: the orientation, the Persona text, the identity
    /// parts without Promised work, the tool paragraphs, the Skills block and <c>systemPrompt.goldfish</c>. It
    /// carries no Memory, AGENTS.md, outputs, Needs You, workspace, role or browser block, and no Room closing;
    /// the brief arrives as the first Turn.
    /// </summary>
    /// <param name="persona">The Persona whose text and name are spliced in.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="helpToolName"><c>get_help</c>'s own prefixed name.</param>
    /// <param name="toolNames">Every tool name this session exposes, prefixed, in listing order.</param>
    /// <param name="skills">The Persona's resolved Skills; an empty list omits the block.</param>
    /// <param name="readSkillToolName"><c>read_skill</c>'s prefixed name; read only when <paramref name="skills"/> is non-empty.</param>
    /// <param name="askHumanToolName"><c>ask_human</c>'s prefixed name, or <see langword="null"/> when not offered.</param>
    /// <returns>The parts joined with a blank line.</returns>
    internal static string ComposeClean(
        Persona persona,
        IPromptSource prompts,
        string helpToolName,
        IReadOnlyList<string> toolNames,
        IReadOnlyList<Skill> skills,
        string readSkillToolName,
        string? askHumanToolName)
    {
        ArgumentNullException.ThrowIfNull(persona);
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentException.ThrowIfNullOrWhiteSpace(helpToolName);
        ArgumentNullException.ThrowIfNull(toolNames);
        ArgumentNullException.ThrowIfNull(skills);

        List<PromptPart> parts =
        [
            PromptOf(
                prompts,
                "Orientation",
                "systemPrompt.orientation",
                prompts.Render("systemPrompt.orientation", new Dictionary<string, string> { ["{{helpTool}}"] = helpToolName })),
            new("Persona text", new PromptPartSource.Persona(persona.Name), persona.Text),
        ];
        AddIdentityParts(parts, prompts, persona, toolNames, includePromisedWork: false);
        AddToolParagraphs(parts, prompts, toolNames, askHumanToolName, browser: false);
        AddSkillsPart(parts, prompts, skills, readSkillToolName);
        parts.Add(PromptOf(
            prompts,
            "Closing",
            "systemPrompt.goldfish",
            prompts.Render("systemPrompt.goldfish", new Dictionary<string, string> { ["{{goldfishDoneTool}}"] = FindGoldfishDoneTool(toolNames) })));

        return string.Join("\n\n", parts.Select(static part => part.Text));
    }

    /// <summary>A part rendered from a catalog prompt, recording whether the Human has overridden it.</summary>
    /// <param name="prompts">Says whether the prompt is overridden.</param>
    /// <param name="label">The part's label.</param>
    /// <param name="key">The prompt's key.</param>
    /// <param name="text">The rendered text.</param>
    private static PromptPart PromptOf(IPromptSource prompts, string label, string key, string text) =>
        new(label, new PromptPartSource.Prompt(key, prompts.IsOverridden(key)), text);

    /// <summary>Adds the identity, chat rules and tools parts (slot 4).</summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="persona">The Persona being named.</param>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <param name="includePromisedWork">Whether the Promised work paragraph is added; a clean session leaves it out.</param>
    private static void AddIdentityParts(List<PromptPart> parts, IPromptSource prompts, Persona persona, IReadOnlyList<string> toolNames, bool includePromisedWork = true)
    {
        parts.Add(PromptOf(
            prompts,
            "Identity",
            "systemPrompt.identity",
            prompts.Render("systemPrompt.identity", new Dictionary<string, string> { ["{{personaName}}"] = persona.Name })));
        parts.Add(PromptOf(
            prompts,
            "Chat rules",
            "systemPrompt.chatRules",
            prompts.Render("systemPrompt.chatRules", new Dictionary<string, string>())));
        if (includePromisedWork)
        {
            parts.Add(PromptOf(
                prompts,
                "Promised work",
                "systemPrompt.promisedWork",
                prompts.Render("systemPrompt.promisedWork", new Dictionary<string, string>())));
        }

        parts.Add(PromptOf(
            prompts,
            "Silent replies",
            "systemPrompt.silentReply",
            prompts.Render("systemPrompt.silentReply", new Dictionary<string, string> { ["{{silentToken}}"] = SilentReply.Token })));
        parts.Add(new PromptPart(
            "Tools",
            new PromptPartSource.Tools(toolNames.Count),
            prompts.Render("systemPrompt.tools", new Dictionary<string, string> { ["{{toolNames}}"] = WrapToolNames(toolNames) })));
    }

    /// <summary>The offered <c>memory</c> tool's prefixed name, or the bare name when the session does not list it.</summary>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <returns>The name as offered; <c>memory</c> when it is not in the list.</returns>
    internal static string FindMemoryTool(IReadOnlyList<string> toolNames)
    {
        ArgumentNullException.ThrowIfNull(toolNames);
        return toolNames.FirstOrDefault(MemoryTool.IsToolName) ?? MemoryTool.ToolName;
    }

    /// <summary>The offered <c>propose_team_memory</c> tool's prefixed name, or the bare name when the session does not list it.</summary>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <returns>The name as offered; <c>propose_team_memory</c> when it is not in the list.</returns>
    internal static string FindProposeTool(IReadOnlyList<string> toolNames)
    {
        ArgumentNullException.ThrowIfNull(toolNames);
        return toolNames.FirstOrDefault(ProposeTeamMemoryTool.IsToolName) ?? ProposeTeamMemoryTool.ToolName;
    }

    /// <summary>
    /// The offered <c>list_agents</c> tool's prefixed name, or <see cref="ToolUnavailable"/> when the session does not list it, so the
    /// member paragraph never names a tool the Agent cannot call.
    /// </summary>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <returns>The name as offered, or the not-available note.</returns>
    internal static string FindListAgentsTool(IReadOnlyList<string> toolNames)
    {
        ArgumentNullException.ThrowIfNull(toolNames);
        return toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, ListAgentsToolName)) ?? ToolUnavailable;
    }

    /// <summary>The <c>list_agents</c> tool's bare name, which the member paragraph points at to see a Team's members.</summary>
    private const string ListAgentsToolName = "list_agents";

    /// <summary>What the Second Brain summary says in place of a tool the session does not offer.</summary>
    private const string ToolUnavailable = "(not available here; tell the Human)";

    /// <summary>The offered <c>create_task</c> tool's prefixed name, or <see langword="null"/> when the session does not list it.</summary>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <returns>The name as offered.</returns>
    internal static string? FindCreateTaskTool(IReadOnlyList<string> toolNames)
    {
        ArgumentNullException.ThrowIfNull(toolNames);
        return toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "create_task"));
    }

    /// <summary>The offered <c>jobs</c> tool's prefixed name, or <see langword="null"/> when the session does not list it.</summary>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <returns>The name as offered.</returns>
    internal static string? FindJobsTool(IReadOnlyList<string> toolNames)
    {
        ArgumentNullException.ThrowIfNull(toolNames);
        return toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "jobs"));
    }

    /// <summary>
    /// Adds the Second Brain summary (slot 6, Spec 8.1): present in every session, so a tool the session does not
    /// offer reads <see cref="ToolUnavailable"/> rather than a name the model might try to call.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    private static void AddSecondBrainPart(List<PromptPart> parts, IPromptSource prompts, IReadOnlyList<string> toolNames) =>
        parts.Add(PromptOf(
            prompts,
            "Second Brain",
            "systemPrompt.secondBrain",
            prompts.Render(
                "systemPrompt.secondBrain",
                new Dictionary<string, string>
                {
                    ["{{memoryTool}}"] = toolNames.FirstOrDefault(MemoryTool.IsToolName) ?? ToolUnavailable,
                    ["{{proposeTool}}"] = toolNames.FirstOrDefault(ProposeTeamMemoryTool.IsToolName) ?? ToolUnavailable,
                    ["{{createTaskTool}}"] = FindCreateTaskTool(toolNames) ?? ToolUnavailable,
                    ["{{jobsTool}}"] = FindJobsTool(toolNames) ?? ToolUnavailable,
                    ["{{logChangeTool}}"] = FindLogChangeTool(toolNames) ?? ToolUnavailable,
                    ["{{retroTool}}"] = toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "propose_retro_changes")) ?? ToolUnavailable,
                    ["{{listTasksTool}}"] = toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "list_tasks")) ?? ToolUnavailable,
                    ["{{searchTool}}"] = toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "search")) ?? ToolUnavailable,
                })));

    /// <summary>Adds the Needs You level part (ADR-0088) when the Persona's session start found a scope that runs inside the Team; one line per scope.</summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="needsYou">The <c>(scope, level)</c> pairs, or <see langword="null"/> or empty for none.</param>
    private static void AddNeedsYouPart(List<PromptPart> parts, IPromptSource prompts, IReadOnlyList<(string Scope, string Level)>? needsYou)
    {
        if (needsYou is null || needsYou.Count == 0)
        {
            return;
        }

        string lines = string.Join('\n', needsYou.Select(static line => $"- {line.Scope}: {line.Level}"));
        parts.Add(PromptOf(
            prompts,
            "Needs You level",
            "systemPrompt.needsYou",
            prompts.Render("systemPrompt.needsYou", new Dictionary<string, string> { ["{{levels}}"] = lines })));
    }

    /// <summary>Adds one workspace part per Team with a readable workspace (slot 7, Spec 8.1), in the order given.</summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="workspaces">The <c>(team, path)</c> pairs, or <see langword="null"/> for none.</param>
    private static void AddWorkspaceParts(List<PromptPart> parts, IPromptSource prompts, IReadOnlyList<(string Team, string Path)>? workspaces)
    {
        foreach ((string team, string path) in workspaces ?? [])
        {
            parts.Add(PromptOf(
                prompts,
                $"Workspace ({team})",
                "systemPrompt.secondBrainWorkspace",
                prompts.Render(
                    "systemPrompt.secondBrainWorkspace",
                    new Dictionary<string, string> { ["{{team}}"] = team, ["{{workspacePath}}"] = path })));
        }
    }

    /// <summary>Adds the Memory block, then the Team Memory block, when their snapshots exist.</summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="memory">The Agent's Memory index, or <see langword="null"/> for none.</param>
    /// <param name="teamMemory">The Persona's Team Memory snapshot, or <see langword="null"/> for none.</param>
    /// <param name="toolNames">The offered tools' names, already prefixed: the memory and proposal tools are named from them.</param>
    /// <param name="memoryChangesListed">Whether a memory file's change reaches the Agent as a File Change at its next Turn.</param>
    /// <param name="warnings">Warns once about an old-style Team Memory override; <see langword="null"/> warns of nothing.</param>
    /// <param name="huddleMemory">The Huddle-wide Memory index, added between the two; <see langword="null"/> for none.</param>
    /// <param name="reportedDays">How many days a line of <c>reported.md</c> is kept; filled into the Memory block.</param>
    /// <param name="memoryTidy">Whether the Memory Tidy Helper is on, so the Memory block carries its sentence.</param>
    private static void AddMemoryParts(
        List<PromptPart> parts,
        IPromptSource prompts,
        MemorySnapshot? memory,
        TeamMemorySnapshot? teamMemory,
        IReadOnlyList<string> toolNames,
        bool memoryChangesListed,
        MemoryWarnings? warnings,
        MemorySnapshot? huddleMemory,
        int reportedDays,
        bool memoryTidy)
    {
        string memoryToolName = FindMemoryTool(toolNames);
        if (memory is not null)
        {
            parts.Add(new PromptPart(
                "Memory",
                new PromptPartSource.Index("memory", memory.Entries.Count),
                BuildMemoryBlock(prompts, memory, memoryToolName, memoryChangesListed, reportedDays, memoryTidy)));
        }

        AddHuddleMemoryPart(parts, prompts, huddleMemory);

        if (teamMemory is not null && teamMemory.Groups.Count > 0)
        {
            parts.Add(new PromptPart(
                "Team Memory",
                new PromptPartSource.Index("teamMemory", teamMemory.Groups.Count),
                BuildTeamMemoryBlock(prompts, teamMemory, new TeamMemoryTools(memoryToolName, FindProposeTool(toolNames), FindListAgentsTool(toolNames)), warnings)));
        }
    }

    /// <summary>
    /// Adds the Huddle-wide Memory block (slot 11, Spec §8.1) when <c>Teams/memory/</c> has topics. Every Agent gets it, in no Team or many.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="huddleMemory">The Huddle-wide Memory index, or <see langword="null"/> for none.</param>
    private static void AddHuddleMemoryPart(List<PromptPart> parts, IPromptSource prompts, MemorySnapshot? huddleMemory)
    {
        if (huddleMemory is null || (huddleMemory.Entries.Count == 0 && huddleMemory.NotListed == 0))
        {
            return;
        }

        parts.Add(new PromptPart(
            "Huddle-wide Memory",
            new PromptPartSource.Index("huddleMemory", huddleMemory.Entries.Count),
            prompts.Render(
                "systemPrompt.huddleMemory",
                new Dictionary<string, string> { ["{{memoryIndex}}"] = RenderMemoryIndex(prompts, huddleMemory) })));
    }

    /// <summary>
    /// Adds the outputs index (slot 13, Spec §8.1) after Team Memory when a member Team has documents: one line per entry, the bare path
    /// when it has no description, then one "…and N more in {folder}." line per folder the cap left documents out of.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="outputs">The outputs index, or <see langword="null"/> for none.</param>
    private static void AddOutputsPart(List<PromptPart> parts, IPromptSource prompts, OutputsSnapshot? outputs)
    {
        if (outputs is null || (outputs.Entries.Count == 0 && outputs.NotListed == 0))
        {
            return;
        }

        List<string> lines =
        [
            .. outputs.Entries.Select(entry => entry.Description is null
                ? $"- {entry.RelativePath}"
                : prompts.Render(
                    "systemPrompt.memoryEntry",
                    new Dictionary<string, string> { ["{{file}}"] = entry.RelativePath, ["{{summary}}"] = entry.Description })),
            .. outputs.Overflows.Select(overflow => prompts.Render(
                "systemPrompt.memoryMore",
                new Dictionary<string, string>
                {
                    ["{{count}}"] = overflow.Count.ToString(CultureInfo.InvariantCulture),
                    ["{{memoryPath}}"] = overflow.Folder,
                })),
        ];

        parts.Add(new PromptPart(
            "Outputs index",
            new PromptPartSource.Index("outputs", outputs.Entries.Count),
            prompts.Render("systemPrompt.outputsIndex", new Dictionary<string, string> { ["{{outputsIndex}}"] = string.Join('\n', lines) })));
    }

    /// <summary>
    /// Adds the AGENTS.md block when the snapshot holds a section: the levels sentence, then each section under a
    /// heading naming its level and path. The text is appended as a value, so text containing <c>{{x}}</c> stays literal.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="agentsMd">The AGENTS.md snapshot, or <see langword="null"/>.</param>
    private static void AddAgentsMdPart(List<PromptPart> parts, IPromptSource prompts, AgentsMdSnapshot? agentsMd)
    {
        if (agentsMd is null || agentsMd.Sections.Count == 0)
        {
            return;
        }

        parts.Add(PromptOf(
            prompts,
            "AGENTS.md block",
            "systemPrompt.agentsMdLevels",
            prompts.Render("systemPrompt.agentsMdLevels", new Dictionary<string, string>())));
        foreach (AgentsMdSection section in agentsMd.Sections)
        {
            string name = section.Level switch
            {
                AgentsMdLevel.Team => $"Team {section.Team}",
                AgentsMdLevel.Project => $"Project {section.Team}/{section.Project}",
                _ => "Huddle-wide",
            };
            parts.Add(new PromptPart("AGENTS.md block", new PromptPartSource.File(section.Path), $"## {name} ({section.Path})\n{section.Text}"));
        }
    }

    /// <summary>
    /// Adds the Playbook parts right after the AGENTS.md block (Team Playbooks spec §6.1): the frame, the Huddle rules and the Playbooks.
    /// A <see langword="null"/> or empty snapshot adds nothing, so the prompt stays byte-identical.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="playbooks">The Playbook snapshot, or <see langword="null"/>.</param>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    private static void AddPlaybookParts(List<PromptPart> parts, IPromptSource prompts, PlaybookSnapshot? playbooks, IReadOnlyList<string> toolNames) =>
        PlaybookParts.Add(parts, prompts, playbooks, toolNames);

    /// <summary>The offered <c>log_change</c> tool's prefixed name, or <see langword="null"/> when the session does not offer it.</summary>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <returns>The name as offered.</returns>
    internal static string? FindLogChangeTool(IReadOnlyList<string> toolNames)
    {
        ArgumentNullException.ThrowIfNull(toolNames);
        return toolNames.FirstOrDefault(static name => name.EndsWith("log_change", StringComparison.Ordinal));
    }

    /// <summary>
    /// Adds the paragraphs for the tools whose own description an Adapter may never show the model. Each is sent only
    /// when its tool is offered, so a session without the tool reads what it read before.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <param name="askHumanToolName"><c>ask_human</c>'s own prefixed name, or <see langword="null"/> when it is not offered.</param>
    /// <param name="browser">Whether the session passes the browser; only then does <c>systemPrompt.browser</c> follow the other paragraphs.</param>
    private static void AddToolParagraphs(List<PromptPart> parts, IPromptSource prompts, IReadOnlyList<string> toolNames, string? askHumanToolName, bool browser)
    {
        // An Adapter can defer a tool's own description, so the model may see only the name of
        // ask_human; this paragraph is the one place its "when to ask" is always read. The name
        // arrives prefixed and is substituted, never typed (rules.md: App Tool names). Omitted when
        // the session offers no such tool, so a caller that does not pass it gets the old output.
        if (!string.IsNullOrWhiteSpace(askHumanToolName))
        {
            parts.Add(PromptOf(
                prompts,
                "Tool paragraphs",
                "systemPrompt.askHuman",
                prompts.Render(
                    "systemPrompt.askHuman",
                    new Dictionary<string, string> { ["{{askHumanTool}}"] = askHumanToolName })));
        }

        // Same reason as ask_human above: the tool's description may never reach the model, and without this
        // paragraph real models finished the task without logging it (DocHistory spec section 10). The name
        // comes from the offered list, already prefixed, so the paragraph exists only when the tool does.
        string? logChangeToolName = FindLogChangeTool(toolNames);
        if (logChangeToolName is not null)
        {
            parts.Add(PromptOf(
                prompts,
                "Tool paragraphs",
                "systemPrompt.docHistory",
                prompts.Render(
                    "systemPrompt.docHistory",
                    new Dictionary<string, string> { ["{{logChangeTool}}"] = logChangeToolName })));
        }

        // Following items (Feed scopes): the same reason again, since the tool descriptions may never reach the model.
        // Sent when either tool that changes a followed item is offered; a tool that is not offered reads as unavailable.
        string? updateTaskToolName = toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "update_task"));
        if (logChangeToolName is not null || updateTaskToolName is not null)
        {
            parts.Add(PromptOf(
                prompts,
                "Tool paragraphs",
                "systemPrompt.worthKnowing",
                prompts.Render(
                    "systemPrompt.worthKnowing",
                    new Dictionary<string, string>
                    {
                        ["{{createTaskTool}}"] = FindCreateTaskTool(toolNames) ?? ToolUnavailable,
                        ["{{updateTaskTool}}"] = updateTaskToolName ?? ToolUnavailable,
                        ["{{logChangeTool}}"] = logChangeToolName ?? ToolUnavailable,
                        ["{{addCommentTool}}"] = toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "add_comment")) ?? ToolUnavailable,
                    })));
        }

        AddRadarParagraph(parts, prompts, toolNames);

        // The browser rules are in the system prompt, not a Skill: an Agent may never load a Skill, and the
        // rules about credentials and page text must be in context on every Turn. Sent only when the
        // session passes the browser server, so a session without one reads what it read before.
        if (browser)
        {
            parts.Add(PromptOf(prompts, "Tool paragraphs", "systemPrompt.browser", prompts.Render("systemPrompt.browser")));
        }
    }

    /// <summary>
    /// Adds the radar paragraph (Feed spec §6.15) when the session offers <c>radar</c>. Same reason as the paragraphs above: a real
    /// Agent given school mail with only the tool's description to go on made a Task and a note and never called the tool.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    private static void AddRadarParagraph(List<PromptPart> parts, IPromptSource prompts, IReadOnlyList<string> toolNames)
    {
        if (toolNames.FirstOrDefault(static name => AppToolNames.Matches(name, "radar")) is { } radarToolName)
        {
            parts.Add(PromptOf(
                prompts,
                "Tool paragraphs",
                "systemPrompt.radar",
                prompts.Render("systemPrompt.radar", new Dictionary<string, string> { ["{{radarTool}}"] = radarToolName })));
        }
    }

    /// <summary>Adds the role block; the Team's process reaches the member through the AGENTS.md block (C5, D-47).</summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="roleBlock">The member's role, Team, colleagues and skills.</param>
    private static void AddRoleParts(List<PromptPart> parts, IPromptSource prompts, RoleBlockInput roleBlock) =>
        parts.Add(PromptOf(prompts, "Role block", "systemPrompt.roleBlock", BuildRoleBlock(prompts, roleBlock)));

    /// <summary>Adds the Skills block when the Persona has Skills; an empty list adds nothing.</summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="skills">The Persona's resolved Skills.</param>
    /// <param name="readSkillToolName"><c>read_skill</c>'s own name; only read, and then required, when <paramref name="skills"/> is non-empty.</param>
    private static void AddSkillsPart(List<PromptPart> parts, IPromptSource prompts, IReadOnlyList<Skill> skills, string readSkillToolName)
    {
        if (skills.Count == 0)
        {
            return;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(readSkillToolName);

        var skillsBlock = prompts.Render(
            "systemPrompt.skills",
            new Dictionary<string, string>
            {
                ["{{skillIndex}}"] = BuildSkillIndex(skills),
                ["{{readSkillTool}}"] = readSkillToolName,
            });

        parts.Add(PromptOf(prompts, "Skills", "systemPrompt.skills", skillsBlock));
    }

    /// <summary>
    /// Adds the truthful closing part(s). D16 P0-1 / D28 (RS §6.9, §8.1): the closing part is appended in the
    /// last overload of the Compose chain, once, after everything else including a Skills or Memory block when
    /// either is present. Every other overload delegates into that one, so appending it anywhere else would double it.
    /// </summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="scope">Which of RS §6.9's two truthful texts this session gets.</param>
    /// <param name="carryLine">Whether to add the carry line in <see cref="SessionScope.PerRoom"/>: it names memory and File Changes, so it needs both.</param>
    private static void AddClosingParts(List<PromptPart> parts, IPromptSource prompts, SessionScope scope, bool carryLine)
    {
        if (scope == SessionScope.PerRoom)
        {
            AddClosing(parts, prompts, "systemPrompt.roomSessions");
            if (carryLine)
            {
                AddClosing(parts, prompts, "systemPrompt.roomSessionsCarry");
            }
        }
        else
        {
            AddClosing(parts, prompts, "systemPrompt.sharedSession");
        }
    }

    /// <summary>Adds one closing part: a prompt with no placeholders.</summary>
    /// <param name="parts">The prompt parts so far.</param>
    /// <param name="prompts">Resolves the prompt's current text.</param>
    /// <param name="key">The closing prompt's key.</param>
    private static void AddClosing(List<PromptPart> parts, IPromptSource prompts, string key) =>
        parts.Add(PromptOf(prompts, "Closing", key, prompts.Render(key, new Dictionary<string, string>())));

    /// <summary>The offered <c>goldfish_done</c> tool's prefixed name, or the bare name when the session does not list it.</summary>
    /// <param name="toolNames">The offered tools' names, already prefixed.</param>
    /// <returns>The name as offered; <c>goldfish_done</c> when it is not in the list.</returns>
    internal static string FindGoldfishDoneTool(IReadOnlyList<string> toolNames)
    {
        ArgumentNullException.ThrowIfNull(toolNames);
        return toolNames.FirstOrDefault(static name => name.EndsWith(GoldfishDoneToolName, StringComparison.Ordinal)) ?? GoldfishDoneToolName;
    }

    /// <summary>
    /// Renders the <c>systemPrompt.roleBlock</c> block. The colleague and skill lists are built first and
    /// handed over as values, so a name containing <c>{{x}}</c> stays literal; an empty list renders
    /// <c>- (none)</c> so the heading above it is never left dangling.
    /// </summary>
    /// <param name="prompts">Resolves the role block prompt's current text.</param>
    /// <param name="roleBlock">The member's role, Team, colleagues and skills.</param>
    private static string BuildRoleBlock(IPromptSource prompts, RoleBlockInput roleBlock)
    {
        string consult = roleBlock.Consult.Count == 0
            ? "- (none)"
            : string.Join(
                '\n',
                roleBlock.Consult.Select(static line => string.IsNullOrWhiteSpace(line.ConsultWhen)
                    ? $"- {line.Name} ({line.Role})"
                    : $"- {line.Name} ({line.Role}): {line.ConsultWhen}"));

        string skillLines = roleBlock.Skills.Count == 0
            ? "- (none)"
            : string.Join('\n', roleBlock.Skills.Select(static skill => $"- {skill.Name}: {skill.Description}"));

        return prompts.Render(
            "systemPrompt.roleBlock",
            new Dictionary<string, string>
            {
                ["{{name}}"] = roleBlock.Name,
                ["{{role}}"] = roleBlock.Role,
                ["{{team}}"] = roleBlock.Team,
                ["{{consult}}"] = consult,
                ["{{skills}}"] = skillLines,
            });
    }

    /// <summary>
    /// Renders the <c>systemPrompt.memory</c> block, with its index built from <paramref name="memory"/>'s entries. The
    /// tool's name and the sentence about changes are handed over as values, so a name or a path containing <c>{{x}}</c> stays literal.
    /// </summary>
    /// <param name="prompts">Resolves each memory prompt's current text.</param>
    /// <param name="memory">The Agent's Memory index for this session.</param>
    /// <param name="memoryToolName">The memory tool's name, already carrying the Adapter's prefix.</param>
    /// <param name="memoryChangesListed">Whether to add <c>systemPrompt.memoryChanges</c>; it names File Changes, which only some Adapters get.</param>
    /// <param name="reportedDays">How many days a line of <c>reported.md</c> is kept; filled into <c>{{reportedDays}}</c>.</param>
    /// <param name="memoryTidy">Whether to add <c>systemPrompt.memoryTidy</c>: the Memory Tidy Helper is on as the session starts.</param>
    private static string BuildMemoryBlock(IPromptSource prompts, MemorySnapshot memory, string memoryToolName, bool memoryChangesListed, int reportedDays, bool memoryTidy)
    {
        return prompts.Render(
            "systemPrompt.memory",
            new Dictionary<string, string>
            {
                ["{{memoryPath}}"] = memory.MemoryPath,
                ["{{memoryIndex}}"] = RenderMemoryIndex(prompts, memory),
                ["{{memoryTool}}"] = memoryToolName,
                ["{{memoryChanges}}"] = memoryChangesListed ? prompts.Render("systemPrompt.memoryChanges", new Dictionary<string, string>()) : string.Empty,
                ["{{reportedDays}}"] = reportedDays.ToString(CultureInfo.InvariantCulture),
                ["{{memoryTidy}}"] = memoryTidy ? prompts.Render("systemPrompt.memoryTidy", new Dictionary<string, string>()) : string.Empty,
            });
    }

    /// <summary>
    /// Renders the index lines of <paramref name="memory"/>: one per entry, "Nothing yet." when there are none, and the "…and N more" line when
    /// files were left out. The Memory block and the Huddle-wide Memory block share it, so both read the same.
    /// </summary>
    /// <param name="prompts">Resolves the entry, empty and more prompts' current text.</param>
    /// <param name="memory">The Memory index to render.</param>
    private static string RenderMemoryIndex(IPromptSource prompts, MemorySnapshot memory)
    {
        var index = memory.Entries.Count == 0
            ? prompts.Render("systemPrompt.memoryEmpty", new Dictionary<string, string>())
            : string.Join('\n', memory.Entries.Select(entry => RenderEntry(prompts, entry)));

        if (memory.NotListed > 0)
        {
            var more = prompts.Render(
                "systemPrompt.memoryMore",
                new Dictionary<string, string>
                {
                    ["{{count}}"] = memory.NotListed.ToString(CultureInfo.InvariantCulture),
                    ["{{memoryPath}}"] = memory.MemoryPath,
                });

            index = memory.Entries.Count == 0 ? more : string.Join('\n', index, more);
        }

        return index;
    }

    /// <summary>Renders one index line: the file's name, its description and its full path.</summary>
    /// <param name="prompts">Resolves the entry prompt's current text.</param>
    /// <param name="entry">The memory file's entry.</param>
    private static string RenderEntry(IPromptSource prompts, MemoryEntry entry)
    {
        return prompts.Render(
            "systemPrompt.memoryEntry",
            new Dictionary<string, string>
            {
                ["{{file}}"] = entry.FileName,
                ["{{summary}}"] = entry.Summary,
                ["{{path}}"] = entry.FullPath,
            });
    }

    /// <summary>
    /// Renders the <c>systemPrompt.teamMemory</c> block (Memory spec §6.2): one frame with one heading, holding a
    /// paragraph for the Teams the Persona manages and one for the Teams it only belongs to, then the index. Each part is rendered
    /// first and only then handed to the frame as a value: the renderer is one pass and never re-scans a value, so a Team or
    /// Project name containing <c>{{x}}</c> stays literal.
    /// </summary>
    /// <param name="prompts">Resolves each Team Memory prompt's current text.</param>
    /// <param name="teamMemory">The Persona's Team Memory snapshot; it holds at least one Group.</param>
    /// <param name="tools">The memory and proposal tools' names, already carrying the Adapter's prefix.</param>
    /// <param name="warnings">Warns, once per override text, when a Human's override still uses the old frame; <see langword="null"/> warns of nothing.</param>
    private static string BuildTeamMemoryBlock(IPromptSource prompts, TeamMemorySnapshot teamMemory, TeamMemoryTools tools, MemoryWarnings? warnings)
    {
        List<string> lines = [];
        foreach (var group in teamMemory.Groups)
        {
            AddScope(prompts, lines, group.Team, group.Team, group.TeamWide, isProject: false, listWhenEmpty: true);

            var listEmptyProjects = group.Projects.Count <= MaxProjectsListedWhenEmpty;
            foreach (var (project, memory) in group.Projects)
            {
                AddScope(prompts, lines, $"{group.Team} › {project}", $"{group.Team}/{project}", memory, isProject: true, listWhenEmpty: listEmptyProjects);
            }
        }

        if (teamMemory.NotListed > 0)
        {
            lines.Add(prompts.Render(
                "systemPrompt.teamMemoryMore",
                new Dictionary<string, string> { ["{{count}}"] = teamMemory.NotListed.ToString(CultureInfo.InvariantCulture) }));
        }

        string index = string.Join('\n', lines);

        // A Human's override of the pre-roles frame names {{teamMemoryPaths}} and no {{teamMemoryRoles}}. It keeps
        // working, rendered the old way with every Team's paths, and the Warning says what changed, so the custom text
        // is never dropped silently.
        string frame = prompts.Raw("systemPrompt.teamMemory");
        if (frame.Contains("{{teamMemoryPaths}}", StringComparison.Ordinal) && !frame.Contains("{{teamMemoryRoles}}", StringComparison.Ordinal))
        {
            warnings?.OldTeamMemoryFrame(frame, "{{teamMemoryPaths}}", "{{teamMemoryRoles}}");

            return prompts.Render(
                "systemPrompt.teamMemory",
                new Dictionary<string, string>
                {
                    ["{{teamMemoryPaths}}"] = RenderPaths(prompts, teamMemory.Groups),
                    ["{{teamMemoryIndex}}"] = index,
                });
        }

        return prompts.Render(
            "systemPrompt.teamMemory",
            new Dictionary<string, string>
            {
                ["{{teamMemoryRoles}}"] = RenderRoles(prompts, teamMemory.Groups, tools),
                ["{{teamMemoryIndex}}"] = index,
            });
    }

    /// <summary>
    /// Renders the role paragraphs: the Teams the Persona manages first, then the Teams it belongs to. A paragraph is included
    /// only when the Persona has at least one Team in that role.
    /// </summary>
    /// <param name="prompts">Resolves each paragraph's current text.</param>
    /// <param name="groups">The Persona's Team Memory groups.</param>
    /// <param name="tools">The memory and proposal tools' names, already carrying the Adapter's prefix.</param>
    private static string RenderRoles(IPromptSource prompts, IReadOnlyList<TeamMemoryGroup> groups, TeamMemoryTools tools)
    {
        List<TeamMemoryGroup> managed = [.. groups.Where(static group => group.IsManager)];
        List<TeamMemoryGroup> member = [.. groups.Where(static group => !group.IsManager)];

        List<string> paragraphs = [];
        if (managed.Count > 0)
        {
            paragraphs.Add(prompts.Render(
                "systemPrompt.teamMemoryManager",
                new Dictionary<string, string>
                {
                    ["{{managedTeams}}"] = JoinNames(managed),
                    ["{{managedPaths}}"] = RenderPaths(prompts, managed),
                    ["{{memoryTool}}"] = tools.Memory,
                    ["{{proposeTool}}"] = tools.Propose,
                }));
        }

        if (member.Count > 0)
        {
            paragraphs.Add(prompts.Render(
                "systemPrompt.teamMemoryMember",
                new Dictionary<string, string>
                {
                    ["{{memberTeams}}"] = JoinNames(member),
                    ["{{memberPaths}}"] = RenderPaths(prompts, member),
                    ["{{memoryTool}}"] = tools.Memory,
                    ["{{proposeTool}}"] = tools.Propose,
                    ["{{listAgentsTool}}"] = tools.ListAgents,
                }));
        }

        return string.Join("\n\n", paragraphs);
    }

    /// <summary>Renders the two folder lines of each group: one for the whole Team and one pattern for a single Project.</summary>
    /// <param name="prompts">Resolves the paths prompt's current text.</param>
    /// <param name="groups">The groups to render.</param>
    private static string RenderPaths(IPromptSource prompts, IReadOnlyList<TeamMemoryGroup> groups)
    {
        string separator = Path.DirectorySeparatorChar.ToString();

        return string.Join(
            '\n',
            groups.Select(group =>
            {
                string teamMemoryPath = Path.TrimEndingDirectorySeparator(group.TeamMemoryPath);
                string teamFolder = Path.GetDirectoryName(teamMemoryPath) ?? string.Empty;

                return prompts.Render(
                    "systemPrompt.teamMemoryPaths",
                    new Dictionary<string, string>
                    {
                        ["{{team}}"] = group.Team,
                        ["{{teamMemoryPath}}"] = teamMemoryPath + separator,
                        ["{{projectMemoryPattern}}"] = Path.Combine(teamFolder, "<Project>", "memory") + separator,
                    });
            }));
    }

    /// <summary>Joins Team names as a sentence would: <c>A</c>, <c>A and B</c>, <c>A, B and C</c>.</summary>
    /// <param name="groups">The groups whose Teams are named.</param>
    private static string JoinNames(IReadOnlyList<TeamMemoryGroup> groups)
    {
        List<string> names = [.. groups.Select(static group => group.Team)];
        if (names.Count <= 1)
        {
            return string.Concat(names);
        }

        string head = string.Join(", ", names[..^1]);
        return $"{head} and {names[^1]}";
    }

    /// <summary>
    /// Adds one scope's heading and entries to <paramref name="lines"/>. A scope with entries is always
    /// listed. A scope with none reads <c>systemPrompt.memoryEmpty</c> only when it holds no unlisted
    /// files either, and only when <paramref name="listWhenEmpty"/> allows it; a scope that holds only
    /// unlisted files gets its heading and nothing under it if it is the Team-wide scope, and is left out
    /// if it is a Project (its files still count in the closing "more" line).
    /// </summary>
    /// <param name="prompts">Resolves each prompt's current text.</param>
    /// <param name="lines">The index lines built so far.</param>
    /// <param name="scope">The heading's scope: the Team, or <c>Team › Project</c>.</param>
    /// <param name="folder">The <c>folder</c> value that reaches the scope with the memory tool: the Team, or <c>Team/Project</c>.</param>
    /// <param name="memory">The scope's Memory snapshot.</param>
    /// <param name="isProject">Whether the scope is a Project rather than the Team-wide Memory.</param>
    /// <param name="listWhenEmpty">Whether a scope with neither entries nor unlisted files is listed.</param>
    private static void AddScope(
        IPromptSource prompts,
        List<string> lines,
        string scope,
        string folder,
        MemorySnapshot memory,
        bool isProject,
        bool listWhenEmpty)
    {
        var hasEntries = memory.Entries.Count > 0;
        var isEmpty = !hasEntries && memory.NotListed == 0;

        if (!hasEntries && ((isProject && memory.NotListed > 0) || (isEmpty && !listWhenEmpty)))
        {
            return;
        }

        lines.Add(prompts.Render(
            "systemPrompt.teamMemoryHeading",
            new Dictionary<string, string> { ["{{scope}}"] = scope, ["{{folder}}"] = folder }));

        if (isEmpty)
        {
            lines.Add(prompts.Render("systemPrompt.memoryEmpty", new Dictionary<string, string>()));
        }

        foreach (var entry in memory.Entries)
        {
            lines.Add(RenderEntry(prompts, entry));
        }
    }

    /// <summary>Renders the Skill Index: one <c>- {name}: {description}</c> line per Skill, in the given order.</summary>
    /// <param name="skills">The Persona's resolved Skills, in the order they should be listed.</param>
    /// <returns>The Skill Index text, ready to substitute for <c>{{skillIndex}}</c>.</returns>
    private static string BuildSkillIndex(IReadOnlyList<Skill> skills)
    {
        return string.Join('\n', skills.Select(skill => $"- {skill.Name}: {skill.Description}"));
    }

    /// <summary>
    /// Joins <paramref name="toolNames"/> with <c>", "</c> and word-wraps the result at
    /// <see cref="ToolNameWrapWidth"/> columns, breaking only between names, never inside one. The
    /// list is dynamic, so this is a general wrapping rule rather than a hand-copied line break — it
    /// happens to reproduce the original hand-wrapped literal's break today, and keeps working
    /// whichever names, or however many, arrive here in future.
    /// </summary>
    /// <param name="toolNames">Each tool's full, prefixed name, in the order they should be listed.</param>
    /// <returns>
    /// <paramref name="toolNames"/> joined with <c>", "</c> and split across as many lines as needed so
    /// that no line exceeds <see cref="ToolNameWrapWidth"/> columns. Every line but the last carries the
    /// trailing comma from the join; the caller's template supplies the closing period.
    /// </returns>
    private static string WrapToolNames(IReadOnlyList<string> toolNames)
    {
        var lines = new List<string>();
        var current = string.Empty;

        foreach (var name in toolNames)
        {
            var candidate = current.Length == 0 ? name : $"{current}, {name}";

            if (candidate.Length > ToolNameWrapWidth && current.Length > 0)
            {
                lines.Add($"{current},");
                current = name;
            }
            else
            {
                current = candidate;
            }
        }

        lines.Add(current);

        return string.Join('\n', lines);
    }
}
