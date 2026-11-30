namespace Agency.Huddle.App.Skills;

/// <summary>Whether giving a hired Agent a Skill restarts it, and why (ADR-0114).</summary>
public enum SkillRestart
{
    /// <summary>The Agent keeps working and is told about the Skill on its next Turn.</summary>
    None,

    /// <summary>The Agent holds no Skill, so its host was started without <c>read_skill</c>.</summary>
    NoSkillYet,

    /// <summary>The Skill grants App Tools, which a host fixes when it starts.</summary>
    NewTools,
}
