using System.Text.Json.Serialization;

namespace Agency.Huddle.App.TeamTypes;

/// <summary>A skill a role carries.</summary>
/// <param name="Name">The skill name.</param>
/// <param name="Source">Either <c>builtin</c> or <c>owner/repo</c>.</param>
/// <param name="Path">The path inside the source, or null for the default location.</param>
internal sealed record SkillRef(string Name, string Source, string? Path)
{
    /// <summary>Whether the role mapping file added it (ADR-0113). Such a Skill is dropped from a hire, never waited for,
    /// when it is not ready, or when it is not built-in and grants an App Tool. No file can set this.</summary>
    [JsonIgnore]
    public bool Mapped { get; init; }

    /// <summary>Whether the mapping Huddle ships added it, rather than the user's file. Such a Skill names a Source listed in
    /// the Catalog, so not having it installed is the normal state and is not listed as a problem. No file can set this.</summary>
    [JsonIgnore]
    public bool Shipped { get; init; }
}
