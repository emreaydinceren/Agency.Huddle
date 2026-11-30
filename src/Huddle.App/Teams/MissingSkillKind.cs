namespace Agency.Huddle.App.Teams;

/// <summary>Why an Agent does not hold a Skill its role recommends, which decides what the Team page offers.</summary>
public enum MissingSkillKind
{
    /// <summary>The Skill is in <c>Skills/</c> or can be copied there: the Agent can be given it now.</summary>
    Installed,

    /// <summary>The Skill is not on this computer (not downloaded, or in no catalog): the Catalog has it.</summary>
    NotInstalled,

    /// <summary>The Skill is broken or was withdrawn by its Source: it cannot be given, and nothing here fixes it.</summary>
    Unavailable,
}
