using Agency.Huddle.App.Skills;
using Agency.Huddle.App.TeamTypes;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Agency.Huddle.App.HiringPool;

/// <summary>
/// Reads <c>{DataDir}/HiringPool/rolemapping.json</c>, which gives roles the hiring pool already has their Skills: the pool itself
/// names none (ADR-0114). It never replaces, removes or creates a role. The user's file is written on the word of a repository's
/// content, so it can never add a built-in Skill; the one Huddle ships can. Every Skill added is marked
/// <see cref="SkillRef.Mapped"/> for <see cref="Teams.UsableSkills"/> to judge at each hire.
/// </summary>
internal static partial class RoleMappingFile
{
    /// <summary>The file's name in the user hiring pool folder.</summary>
    public const string FileName = "rolemapping.json";

    /// <summary>The <see cref="SkillRef.Source"/> of a built-in Skill, which only the shipped mapping may name.</summary>
    public const string BuiltinSource = "builtin";

    /// <summary>The source a problem in the shipped mapping names.</summary>
    public const string ShippedSource = "builtin:" + FileName;

    /// <summary>Adds the file's Skills to the roles they name.</summary>
    /// <param name="path">The file; nothing happens when it does not exist.</param>
    /// <param name="jobs">The merged jobs by id; a job that gains a Skill is replaced.</param>
    /// <param name="problems">Receives one problem per rejected entry; loading never throws for bad content.</param>
    /// <returns>False when the file could not be opened, most often because its writer still holds it, so it is worth reading
    /// again; true otherwise.</returns>
    public static bool Apply(string path, Dictionary<string, PoolJob> jobs, List<HiringPoolProblem> problems)
    {
        ApplyRoles(Read(path, problems, out bool opened), path, jobs, problems);
        return opened;
    }

    /// <summary>Adds the Skills of the mapping Huddle ships, under the same rules as the user's file. It names Skills of the
    /// Sources listed in Get more, and Huddle ships none of their content, so each one is mapped: a hire gets it only once it is
    /// installed.</summary>
    /// <param name="text">The shipped file's text, or null when there is none.</param>
    /// <param name="jobs">The merged jobs by id; a job that gains a Skill is replaced.</param>
    /// <param name="problems">Receives one problem per rejected entry.</param>
    public static void ApplyShipped(string? text, Dictionary<string, PoolJob> jobs, List<HiringPoolProblem> problems)
    {
        if (text is null)
        {
            return;
        }

        IReadOnlyList<Role?> roles = Parse(text, out string? why);
        if (why is not null)
        {
            problems.Add(new HiringPoolProblem(FileName, ShippedSource, why));
            return;
        }

        ApplyRoles(roles, ShippedSource, jobs, problems);
    }

    /// <summary>Adds each entry's Skills to the role it names.</summary>
    /// <param name="roles">The entries.</param>
    /// <param name="source">The file, as a problem's source.</param>
    /// <param name="jobs">The merged jobs by id.</param>
    /// <param name="problems">Receives one problem per rejected entry.</param>
    private static void ApplyRoles(IReadOnlyList<Role?> roles, string source, Dictionary<string, PoolJob> jobs, List<HiringPoolProblem> problems)
    {
        foreach (Role? role in roles)
        {
            if (role?.Id is not { } id)
            {
                problems.Add(new HiringPoolProblem(FileName, source, "An entry does not say which role it is for (it has no \"id\"), so it is ignored."));
            }
            else if (jobs.TryGetValue(id, out PoolJob? job))
            {
                jobs[id] = job with { SkillRefs = Add(job, role.SkillRefs ?? [], source, problems) };
            }
            else
            {
                problems.Add(new HiringPoolProblem(id, source, $"The hiring pool has no role with the id '{id}', so the Skills listed for it are ignored. No new hire gets them."));
            }
        }
    }

    /// <summary>Whether the file is there and an I/O error still stops it being opened.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True when it is worth waiting before reading it again.</returns>
    public static bool CannotOpen(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            return false;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    /// <summary>The role entries of the file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="problems">Receives the problem when the whole file is rejected.</param>
    /// <param name="opened">False when an I/O error stopped the file being opened.</param>
    /// <returns>The entries; empty when there is no usable file.</returns>
    private static IReadOnlyList<Role?> Read(string path, List<HiringPoolProblem> problems, out bool opened)
    {
        opened = true;
        if (!File.Exists(path))
        {
            return [];
        }

        string? why;
        IReadOnlyList<Role?> roles = [];
        try
        {
            roles = Parse(File.ReadAllText(path), out why);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            opened = ex is not IOException;
            why = "The file could not be opened. New hires don't get any Skill from it.";
        }

        if (why is null)
        {
            return roles;
        }

        problems.Add(new HiringPoolProblem(FileName, path, why));
        return [];
    }

    /// <summary>The role entries of a mapping's text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="why">Why the whole text is rejected, or null when it is usable.</param>
    /// <returns>The entries; empty when the text is rejected.</returns>
    private static IReadOnlyList<Role?> Parse(string text, out string? why)
    {
        why = null;
        try
        {
            Document? document = JsonSerializer.Deserialize<Document>(text, TeamTypeJson.Options);
            if (document is { SchemaVersion: 1 })
            {
                return document.Roles ?? [];
            }

            why = "The file needs \"schemaVersion\": 1. Until it has that, new hires don't get any Skill from it.";
        }
        catch (JsonException)
        {
            why = "The file is not written correctly, so Huddle cannot read it. New hires don't get any Skill from it.";
        }

        return [];
    }

    /// <summary>A job's Skills with the sound new ones after them; a name the job already has is ignored.</summary>
    /// <param name="job">The job being added to.</param>
    /// <param name="added">The Skills the file names for it.</param>
    /// <param name="path">The file, as a problem's source.</param>
    /// <param name="problems">Receives one problem per refused Skill.</param>
    /// <returns>The job's Skills.</returns>
    private static List<SkillRef> Add(PoolJob job, IReadOnlyList<SkillRef?> added, string path, List<HiringPoolProblem> problems)
    {
        bool shipped = string.Equals(path, ShippedSource, StringComparison.Ordinal);
        List<SkillRef> skills = [.. job.SkillRefs];
        foreach (SkillRef? skill in added)
        {
            if (skill is null || string.IsNullOrWhiteSpace(skill.Name) || string.IsNullOrWhiteSpace(skill.Source))
            {
                problems.Add(new HiringPoolProblem(job.Id, path, "A Skill entry has no name or no source, so it is ignored. New hires don't get it."));
            }
            else if (string.Equals(skill.Source, BuiltinSource, StringComparison.Ordinal) != SkillCatalog.All.ContainsKey(skill.Name))
            {
                problems.Add(new HiringPoolProblem(job.Id, path, $"'{skill.Name}' has the source '{skill.Source}', which does not fit: the source \"{BuiltinSource}\" is for Huddle's built-in Skills only. New hires don't get it."));
            }
            else if (SkillCatalog.All.ContainsKey(skill.Name) && !shipped)
            {
                problems.Add(new HiringPoolProblem(job.Id, path, $"'{skill.Name}' is one of Huddle's built-in Skills, which this file cannot add. New hires don't get it from this file."));
            }
            else if (!SkillName().IsMatch(skill.Name))
            {
                problems.Add(new HiringPoolProblem(job.Id, path, $"'{skill.Name}' is not a Skill name: only lower-case letters, digits and hyphens are allowed. New hires don't get it."));
            }
            else if (!skills.Exists(existing => string.Equals(existing.Name, skill.Name, StringComparison.Ordinal)))
            {
                skills.Add(skill with { Mapped = true, Shipped = shipped });
            }
        }

        return skills;
    }

    /// <summary>Matches a plain Skill name; anchored to the very end, so a trailing newline does not pass.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex SkillName();

    /// <summary>The parsed file.</summary>
    /// <param name="SchemaVersion">The file format version.</param>
    /// <param name="Roles">The entries, or null when omitted.</param>
    private sealed record Document(int SchemaVersion, IReadOnlyList<Role?>? Roles);

    /// <summary>One role's added Skills.</summary>
    /// <param name="Id">The role id.</param>
    /// <param name="SkillRefs">The Skills to add, or null when omitted.</param>
    private sealed record Role(string? Id, IReadOnlyList<SkillRef?>? SkillRefs);
}
