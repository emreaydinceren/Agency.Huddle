using System.Text.Json.Serialization;

namespace Agency.Huddle.App.TeamTypes;

/// <summary>A skill a role carries.</summary>
/// <param name="Name">The skill name.</param>
/// <param name="Source">Either <c>builtin</c> or <c>owner/repo</c>.</param>
/// <param name="Path">The path inside the source, or null for the default location.</param>
internal sealed record SkillRef(string Name, string Source, string? Path)
{
    /// <summary>Whether the role mapping file added it (ADR-0113). Such a Skill is dropped from a hire, never waited for,
    /// when it is not ready or grants an App Tool. No file can set this.</summary>
    [JsonIgnore]
    public bool Mapped { get; init; }
}
