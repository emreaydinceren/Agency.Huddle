namespace Agency.Huddle.App.SkillSources;

/// <summary>What removing one Source would do: the confirm lists it and the removal is given it, so nothing unlisted is
/// deleted (Skill Packs spec §6.12.3).</summary>
/// <param name="SourceId">The Source id, as catalog files write it.</param>
/// <param name="Items">The catalogs whose file names the Source.</param>
/// <param name="Folder">The Source's notes folder when it exists under <c>sources/</c>, else null.</param>
internal sealed record SourceRemovalPlan(
    string SourceId,
    IReadOnlyList<SourceRemovalItem> Items,
    string? Folder)
{
    /// <summary>The downloaded Skill folders that lie in <see cref="Folder"/>, or hold it: the removal keeps them and
    /// everything in them.</summary>
    public IReadOnlyList<string> SkillFolders { get; init; } = [];
}
