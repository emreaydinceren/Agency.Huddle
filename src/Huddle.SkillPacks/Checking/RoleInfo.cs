namespace Agency.Huddle.SkillPacks.Checking;

/// <summary>A role in this Huddle, as <c>huddle-packs roles</c> lists it.</summary>
/// <param name="Id">The role id.</param>
/// <param name="Title">The role's title.</param>
/// <param name="Description">One line on what the role does.</param>
public sealed record RoleInfo(string Id, string Title, string Description);
