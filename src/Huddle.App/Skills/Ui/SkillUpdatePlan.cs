namespace Agency.Huddle.App.Skills.Ui;

/// <summary>Everything the update card (Skill Packs spec G7) draws.</summary>
/// <param name="Name">The Skill name.</param>
/// <param name="FileChanges">The Skill's file change, or none when the copy already matches.</param>
internal sealed record SkillUpdatePlan(string Name, IReadOnlyList<SkillFileChange> FileChanges)
{
    /// <summary>Whether nothing would change.</summary>
    public bool IsEmpty => this.FileChanges.Count == 0;
}
