namespace Agency.Huddle.App.SkillSources;

/// <summary>One catalog that removing a Source takes out of SKILLS.md (Skill Packs spec §6.12.3).</summary>
/// <param name="Title">Its title.</param>
/// <param name="File">The full path of its file.</param>
/// <param name="Inside">Whether the file is in the Skill Sources folder, so it is deleted; a file outside stays.</param>
internal sealed record SourceRemovalItem(string Title, string File, bool Inside);
