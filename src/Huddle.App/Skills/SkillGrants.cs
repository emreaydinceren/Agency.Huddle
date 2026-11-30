using System.Collections.Frozen;
using Agency.Huddle.Acp.Abstractions;

namespace Agency.Huddle.App.Skills;

/// <summary>
/// Computes which App Tools one session should be offered, from the full tool catalog and the
/// Persona's resolved Skills (Spec §6.5). Assigning a Skill is the only way a Persona gains one of
/// <see cref="Grantable"/>; gating is defined here, in code, never by a Skill file, so a Skill can
/// only ever add one of these two tools and can never take away, or add, anything else.
/// </summary>
internal static class SkillGrants
{
    /// <summary>The name of the tool that reads a Skill's body or a supporting file (Spec §6.6).</summary>
    private const string ReadSkillToolName = "read_skill";

    /// <summary>The name of the tool that checks a Candidate roster against Spec §8.3.</summary>
    private const string ValidateAgentToolName = "validate_agent";

    /// <summary>The name of the tool that proposes new Agents to the Human (Spec §6.8).</summary>
    private const string ProposeAgentsToolName = "propose_agents";

    /// <summary>The name of the tool that proposes a Sprint to the Human (Task 62).</summary>
    private const string ProposeSprintToolName = "propose_sprint";

    /// <summary>The name of the tool that lists every Team's card and open Request count (Task 68).</summary>
    private const string ListTeamsToolName = "list_teams";

    /// <summary>The name of the tool that files a Request into another Team's backlog (Task 68).</summary>
    private const string FileRequestToolName = "file_request";

    /// <summary>The name of the tool that triages a Request in the receiving Team (Task 68).</summary>
    private const string TriageRequestToolName = "triage_request";

    /// <summary>The name of the tool that confirms a Done Request before it closes (Task 68).</summary>
    private const string ConfirmRequestToolName = "confirm_request";

    /// <summary>The name of the tool that reads the Team's retro evidence bundle (Task 68).</summary>
    private const string ReadRecordsToolName = "read_records";

    /// <summary>The name of the tool that proposes retro changes to the Human (Task 76).</summary>
    private const string ProposeRetroChangesToolName = "propose_retro_changes";

    /// <summary>The name of the tool that closes a Done retro register row at the next retro (Task 78).</summary>
    private const string MarkRetroRowToolName = "mark_retro_row";

    /// <summary>The name of the tool that gives a hired Agent Skills of its role (ADR-0114).</summary>
    private const string GiveSkillsToolName = "give_skills";

    /// <summary>Tools that exist only for Personas holding a Skill that lists them (Spec §6.5).</summary>
    internal static readonly FrozenSet<string> Grantable =
        FrozenSet.ToFrozenSet(
            [
                ValidateAgentToolName,
                ProposeAgentsToolName,
                ProposeSprintToolName,
                ListTeamsToolName,
                FileRequestToolName,
                TriageRequestToolName,
                ConfirmRequestToolName,
                ReadRecordsToolName,
                ProposeRetroChangesToolName,
                MarkRetroRowToolName,
                GiveSkillsToolName,
            ],
            StringComparer.Ordinal);

    /// <summary>
    /// Filters <paramref name="all"/> down to the tools this session should be offered:
    /// <see cref="ReadSkillToolName"/> only when <paramref name="skills"/> is non-empty, each
    /// <see cref="Grantable"/> tool only when some held Skill lists it, and every other tool always -
    /// all in <paramref name="all"/>'s original order, so <c>GetHelpTool</c> built from the result and
    /// <c>tools/list</c> agree.
    /// </summary>
    /// <param name="all">The full tool catalog for this session, before Skill gating.</param>
    /// <param name="skills">The Persona's resolved Skills for this session.</param>
    /// <returns>The tools to register with the Agent, in <paramref name="all"/>'s order.</returns>
    internal static IReadOnlyList<IAppTool> Offer(IReadOnlyList<IAppTool> all, IReadOnlyList<Skill> skills)
    {
        HashSet<string> granted = new(StringComparer.Ordinal);
        foreach (var skill in skills)
        {
            foreach (var tool in skill.Tools)
            {
                granted.Add(tool);
            }
        }

        List<IAppTool> offered = [];
        foreach (var tool in all)
        {
            bool include = tool.Name switch
            {
                ReadSkillToolName => skills.Count > 0,
                _ when Grantable.Contains(tool.Name) => granted.Contains(tool.Name),
                _ => true,
            };

            if (include)
            {
                offered.Add(tool);
            }
        }

        return offered;
    }
}
