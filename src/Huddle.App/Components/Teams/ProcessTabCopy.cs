using Agency.Huddle.App.Teams;

namespace Agency.Huddle.App.Components.Teams;

/// <summary>The plain words under each switch of a Team's Process tab: what the rule does, and what having it on or off means for the Human.</summary>
internal static class ProcessTabCopy
{
    /// <summary>What "One Task at a time in each Project" does (ADR-0103).</summary>
    public const string OneInProgressWhat =
        "Lets each Project of this Team have only one Task In Progress, no matter who works on it. Tasks with no Project share one limit. "
        + "A Project can choose differently on its own Process tab.";

    /// <summary>What having "One Task at a time in each Project" on means.</summary>
    public const string OneInProgressOn =
        "the next Task of a Project can't start until the current one is done, is waiting for you in Needs You, or is put back. "
        + "Work goes one step at a time, but Agents may have to wait for each other. Tasks already In Progress keep going.";

    /// <summary>What having "One Task at a time in each Project" off means.</summary>
    public const string OneInProgressOff = "several Tasks of a Project can be In Progress at once. That can be faster, but the work can clash.";

    /// <summary>The lead above the gate switches: what they share, how the Human goes past one, and that a switched-off rule leaves the tab.</summary>
    public const string GatesLead =
        "Huddle refuses a change that breaks one of these rules. You can still move a Task with Move anyway in its Task panel, unless the Task requires your acceptance. Agents can't do that. "
        + "If you switch a rule off, it leaves this page. To bring it back, add it to the gates line of the Team's _team.md file.";

    /// <summary>The lead above the Team's <c>AGENTS.md</c>: what the text is, who reads it, and that the switches leave it alone.</summary>
    public const string DocumentLead =
        "This is the Team's AGENTS.md. Every Agent in the Team reads it at the start of each session. The switches above don't change it.";

    /// <summary>What a gate does, in words for someone who has never read the process.</summary>
    /// <param name="gate">A gate the tab draws a switch for.</param>
    /// <returns>The sentences, or <see langword="null"/> for a gate with no switch.</returns>
    public static string? What(GateId gate) => gate switch
    {
        GateId.QaEvidenceBeforeDone =>
            "Asks for proof that a Task was checked: Evidence from a member whose job includes verifying work, or a child Task tagged verify that is Done.",
        GateId.ChecksBeforeMerge =>
            "Looks at the latest recorded run of the Team's check command, such as its tests, when an Agent runs git merge or git push. A Team with no check command isn't held back. "
            + "Checks before merge only works in work modes where the adapter asks before running shell commands.",
        GateId.SpecApprovedBeforeBuild =>
            "For a Task with a parent Task, asks for that parent, the spec, to be approved first. A Task with no parent isn't held back.",
        GateId.FailingTestBeforeFix =>
            "For a bug Task, asks for Evidence of a test that failed first and passed later.",
        GateId.BlockersDoneBeforeStart =>
            "A Task can name other Tasks that must be finished before it, called its blockers. Finished means Done, Cancelled, Duplicate or Rejected. "
            + "A blocker waiting for you in Needs You isn't finished yet.",
        GateId.OneInProgressPerAssignee =>
            "Lets each Agent, and you, have only one Task In Progress at a time, counting Tasks in every Team. "
            + "It limits people, not Projects: two Agents can still work on the same Project at once.",
        _ => null,
    };

    /// <summary>What having a gate on means, following the word On.</summary>
    /// <param name="gate">A gate the tab draws a switch for.</param>
    /// <returns>The sentences, or <see langword="null"/> for a gate with no switch.</returns>
    public static string? WhenOn(GateId gate) => gate switch
    {
        GateId.QaEvidenceBeforeDone => "a Task can't move to Done until that proof is on it, which adds a step to each Task.",
        GateId.ChecksBeforeMerge => "the merge or push is refused until that run has passed.",
        GateId.SpecApprovedBeforeBuild => "the Task can't move to In Progress until the spec is approved.",
        GateId.FailingTestBeforeFix => "the bug can't move to Needs You or Done without that test, so there is proof the fix works.",
        GateId.BlockersDoneBeforeStart =>
            "a Task can't move to In Progress, Needs You or Done until all its blockers are finished, so one stuck Task can hold up others. "
            + "Only you or the Team's manager can remove a blocker.",
        GateId.OneInProgressPerAssignee =>
            "to start another Task, an Agent first finishes its current one, hands it to you in Needs You, or puts it back. "
            + "In Progress then shows what each Agent is working on now.",
        _ => null,
    };

    /// <summary>What switching a gate off means, following the word Off.</summary>
    /// <param name="gate">A gate the tab draws a switch for.</param>
    /// <returns>The sentences, or <see langword="null"/> for a gate with no switch.</returns>
    public static string? WhenOff(GateId gate) => gate switch
    {
        GateId.QaEvidenceBeforeDone => "a Task can be marked Done with no check on record.",
        GateId.ChecksBeforeMerge => "an Agent can merge or push code without a passing check.",
        GateId.SpecApprovedBeforeBuild => "Agents can start building before the spec is approved, and that work may have to be redone.",
        GateId.FailingTestBeforeFix => "a bug can be called fixed with no test to prove it.",
        GateId.BlockersDoneBeforeStart => "an Agent can start or finish a Task before the work it depends on is ready, and any Agent can remove a blocker.",
        GateId.OneInProgressPerAssignee => "an Agent can start several of this Team's Tasks at once, and may leave some half done.",
        _ => null,
    };
}
