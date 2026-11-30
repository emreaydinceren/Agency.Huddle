using Agency.Huddle.App.HiringPool;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.Tests.Waiting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Agency.Huddle.Tests.TeamTypes;

/// <summary>Tests for <see cref="HiringPoolCatalog"/>: loading the built-in pool, rejecting bad jobs, merging a user pool by id, and reading a persona.</summary>
public sealed class HiringPoolCatalogTests
{
    private const string Persona = """
        ---
        title: 'Bookkeeper'
        consult_when: 'A receipt arrives'
        ---
        You keep the books.
        """;

    private const string Pool = """
        { "schemaVersion": 1,
          "teamTypes": [ { "id": "alpha", "name": "Alpha Team", "description": "Does alpha work." } ],
          "jobs": [
            { "id": "bookkeeper", "title": "Bookkeeper", "description": "Keeps the books.", "tags": [ "accounting", "finance" ],
              "skills": [ "budget-modeling" ], "teamTypes": [ "alpha" ], "model": { "tier": "fast" }, "requires": [ "email:read" ],
              "suggestedNames": [ "Ann" ] },
            { "id": "ghost", "title": "Ghost", "persona": "personas/missing.md" }
          ] }
        """;

    private static Dictionary<string, string> Builtins() => new(StringComparer.Ordinal)
    {
        ["hiringpool.json"] = Pool,
        ["personas/bookkeeper.md"] = Persona,
    };

    private static HiringPoolCatalog Create(TempDataDir dir, Dictionary<string, string>? builtins = null) =>
        new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, builtins ?? Builtins());

    private static void WriteUser(TempDataDir dir, string relativePath, string text)
    {
        string path = Path.Combine(dir.Path, "HiringPool", relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? dir.Path);
        File.WriteAllText(path, text);
    }

    /// <summary>A sound job loads with its tags, skills, model tier, connectors and names, and a persona path that defaults from its id.</summary>
    [Fact]
    public void Jobs_ValidJob_LoadsWithItsFieldsAndDefaultPersonaPath()
    {
        using TempDataDir dir = new();

        HiringPoolCatalog catalog = Create(dir);

        PoolJob job = Assert.IsType<PoolJob>(catalog.FindJob("bookkeeper"));
        Assert.Equal("Bookkeeper", job.Title);
        Assert.Equal(["accounting", "finance"], job.Tags);
        Assert.Equal(["budget-modeling"], job.Skills);
        Assert.Equal(["alpha"], job.TeamTypes);
        Assert.Equal(ModelTier.Fast, job.Model.Tier);
        Assert.Equal(["email:read"], job.Requires);
        Assert.Equal(["Ann"], job.SuggestedNames);
        Assert.Equal("personas/bookkeeper.md", job.Persona);
    }

    /// <summary>A job whose persona file is missing is left out and named in the problems, and the other jobs still load.</summary>
    [Fact]
    public void Jobs_MissingPersona_ExcludesTheJobAndReportsIt()
    {
        using TempDataDir dir = new();

        HiringPoolCatalog catalog = Create(dir);

        Assert.Null(catalog.FindJob("ghost"));
        Assert.Equal(["bookkeeper"], catalog.Jobs.Select(static job => job.Id));
        HiringPoolProblem problem = Assert.Single(catalog.Problems);
        Assert.Equal("ghost", problem.Id);
        Assert.Equal("The job has no persona file at 'personas/missing.md'.", problem.Message);
    }

    /// <summary>A job id with capitals or spaces is rejected with the rule, so it never becomes a role id.</summary>
    [Fact]
    public void Jobs_InvalidId_IsRejectedWithTheRule()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["hiringpool.json"] = """{ "schemaVersion": 1, "jobs": [ { "id": "Bad Id", "title": "Bad" } ] }""";

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Empty(catalog.Jobs);
        Assert.Equal("The job id must be lower-case letters, digits and hyphens, and start with a letter or digit.", Assert.Single(catalog.Problems).Message);
    }

    /// <summary>A job with a blank title is rejected with the reason.</summary>
    [Fact]
    public void Jobs_BlankTitle_IsRejectedWithTheReason()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["hiringpool.json"] = """{ "schemaVersion": 1, "jobs": [ { "id": "nameless", "title": "  " } ] }""";

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Empty(catalog.Jobs);
        Assert.Equal("The job has no title.", Assert.Single(catalog.Problems).Message);
    }

    /// <summary>A persona with no stance after its frontmatter is rejected, and the parser's own words are in the problem.</summary>
    [Fact]
    public void Jobs_PersonaWithoutStance_IsRejectedWithTheParserReason()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["personas/bookkeeper.md"] = "---\ntitle: 'Bookkeeper'\n---\n";

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Null(catalog.FindJob("bookkeeper"));
        Assert.Contains(catalog.Problems, static problem => problem.Id == "bookkeeper"
            && problem.Message == "The persona does not parse: The candidate has no stance: the text after the frontmatter is empty.");
    }

    /// <summary>A user pool file that cannot be read is reported and the shipped pool still loads.</summary>
    [Fact]
    public void Jobs_UserPoolFileLocked_ReportsItAndKeepsTheBuiltInPool()
    {
        using TempDataDir dir = new();
        WriteUser(dir, "hiringpool.json", """{ "schemaVersion": 1, "jobs": [] }""");
        string path = Path.Combine(dir.Path, "HiringPool", "hiringpool.json");
        using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.None);

        HiringPoolCatalog catalog = Create(dir);

        Assert.NotNull(catalog.FindJob("bookkeeper"));
        HiringPoolProblem problem = Assert.Single(catalog.Problems, static candidate => candidate.Message == "The user pool file could not be read.");
        Assert.Equal(path, problem.Source);
    }

    /// <summary>A persona path that climbs out of the pool folder is never resolved, so the job is rejected.</summary>
    [Fact]
    public void Jobs_PersonaPathWithParentSegment_IsRejected()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["hiringpool.json"] = """
            { "schemaVersion": 1, "jobs": [ { "id": "escape", "title": "Escape", "persona": "../secret.md" } ] }
            """;
        builtins["../secret.md"] = Persona;

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Empty(catalog.Jobs);
        Assert.Equal("The job has no persona file at '../secret.md'.", Assert.Single(catalog.Problems, static problem => problem.Id == "escape").Message);
    }

    /// <summary>A pool file that is not JSON loads nothing and reports one problem instead of throwing.</summary>
    [Fact]
    public void Jobs_PoolFileIsNotJson_LoadsNothingAndReportsAProblem()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["hiringpool.json"] = "{ not json";

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Empty(catalog.Jobs);
        Assert.Equal("The file is not valid hiring pool JSON.", Assert.Single(catalog.Problems).Message);
    }

    /// <summary>A pool file with another schema version is refused.</summary>
    [Fact]
    public void Jobs_UnsupportedSchemaVersion_IsRefused()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["hiringpool.json"] = """{ "schemaVersion": 2, "jobs": [] }""";

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Empty(catalog.Jobs);
        Assert.Equal("The hiring pool file needs schemaVersion 1.", Assert.Single(catalog.Problems).Message);
    }

    /// <summary>The pool names a team type with its display name and description.</summary>
    [Fact]
    public void FindTeamType_KnownId_ReturnsNameAndDescription()
    {
        using TempDataDir dir = new();

        HiringPoolCatalog catalog = Create(dir);

        PoolTeamType type = Assert.IsType<PoolTeamType>(catalog.FindTeamType("alpha"));
        Assert.Equal("Alpha Team", type.Name);
        Assert.Equal("Does alpha work.", type.Description);
        Assert.Null(catalog.FindTeamType("beta"));
    }

    /// <summary>A job's persona parses into the title and stance, and an unknown job has none.</summary>
    [Fact]
    public void ReadPersona_KnownJob_ReturnsTheParsedTemplate()
    {
        using TempDataDir dir = new();

        HiringPoolCatalog catalog = Create(dir);

        CandidateTemplate persona = Assert.IsType<CandidateTemplate>(catalog.ReadPersona("bookkeeper"));
        Assert.Equal("Bookkeeper", persona.Title);
        Assert.Equal("You keep the books.", persona.Stance);
        Assert.Null(catalog.ReadPersona("nobody"));
    }

    /// <summary>A user pool adds its jobs and replaces a shipped job of the same id, without hiding the rest of the shipped pool.</summary>
    [Fact]
    public void Jobs_UserPool_MergesByIdOnTopOfTheBuiltInPool()
    {
        using TempDataDir dir = new();
        WriteUser(dir, "hiringpool.json", """
            { "schemaVersion": 1, "jobs": [
              { "id": "bookkeeper", "title": "Senior Bookkeeper", "persona": "personas/bookkeeper.md" },
              { "id": "tutor", "title": "Tutor" } ] }
            """);
        WriteUser(dir, "personas/tutor.md", Persona.Replace("Bookkeeper", "Tutor", StringComparison.Ordinal));

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal("Senior Bookkeeper", catalog.FindJob("bookkeeper")?.Title);
        Assert.Equal("Tutor", catalog.FindJob("tutor")?.Title);
        Assert.Equal("Tutor", catalog.ReadPersona("tutor")?.Title);
        Assert.NotNull(catalog.FindTeamType("alpha"));
    }

    /// <summary>Reloading rereads the user pool and raises <c>Changed</c>.</summary>
    [Fact]
    public void Reload_AfterUserPoolAppears_ShowsItsJobsAndRaisesChanged()
    {
        using TempDataDir dir = new();
        HiringPoolCatalog catalog = Create(dir);
        int raised = 0;
        catalog.Changed += () => raised++;
        WriteUser(dir, "hiringpool.json", """{ "schemaVersion": 1, "jobs": [ { "id": "tutor", "title": "Tutor" } ] }""");
        WriteUser(dir, "personas/tutor.md", Persona);

        catalog.Reload();

        Assert.NotNull(catalog.FindJob("tutor"));
        Assert.Equal(1, raised);
    }

    /// <summary>Entries with no id, a null job and a team type with no id are reported and skipped, and the app still starts: loading never throws for bad content.</summary>
    [Fact]
    public void Jobs_EntriesWithoutAnId_AreReportedAndSkippedWithoutThrowing()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["hiringpool.json"] = """
            { "schemaVersion": 1, "teamTypes": [ { "name": "No id" } ],
              "jobs": [ null, { "title": "No id" }, { "id": "bookkeeper", "title": "Bookkeeper" } ] }
            """;

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Equal(["bookkeeper"], catalog.Jobs.Select(static job => job.Id));
        Assert.Empty(catalog.TeamTypes);
        Assert.Equal(
            ["A team type entry has no id.", "A job entry has no id.", "A job entry has no id."],
            catalog.Problems.Select(static problem => problem.Message));
    }

    /// <summary>A user job that is rejected leaves the shipped job of the same id in place, so a typo cannot take a shipped job away.</summary>
    [Fact]
    public void Jobs_UserOverrideRejected_KeepsTheShippedJob()
    {
        using TempDataDir dir = new();
        WriteUser(dir, "hiringpool.json", """
            { "schemaVersion": 1, "jobs": [ { "id": "bookkeeper", "title": "Broken", "persona": "personas/gone.md" } ] }
            """);

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal("Bookkeeper", catalog.FindJob("bookkeeper")?.Title);
        Assert.Contains(catalog.Problems, static problem => problem.Id == "bookkeeper" && problem.Message == "The job has no persona file at 'personas/gone.md'.");
    }

    /// <summary>A user persona file replaces the shipped persona of the same path.</summary>
    [Fact]
    public void ReadPersona_UserFileExists_ReplacesTheShippedPersona()
    {
        using TempDataDir dir = new();
        WriteUser(dir, "personas/bookkeeper.md", "---\ntitle: 'My Bookkeeper'\n---\nYou keep my books.");

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal("My Bookkeeper", catalog.ReadPersona("bookkeeper")?.Title);
        Assert.DoesNotContain(catalog.Problems, static problem => problem.Id == "bookkeeper");
    }

    /// <summary>A user persona that does not parse falls back to the shipped persona, and the job stays valid.</summary>
    [Fact]
    public void ReadPersona_UserFileDoesNotParse_FallsBackToTheShippedPersona()
    {
        using TempDataDir dir = new();
        WriteUser(dir, "personas/bookkeeper.md", "---\ntitle: 'My Bookkeeper'\n---\n");

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal("Bookkeeper", catalog.ReadPersona("bookkeeper")?.Title);
        Assert.NotNull(catalog.FindJob("bookkeeper"));
    }

    /// <summary>A junction in the user personas folder that points outside the pool folder is not followed; the shipped persona is used.</summary>
    [Fact]
    public void ReadPersona_UserFolderIsJunctionToOutside_IgnoredAndShippedUsed()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.True(OperatingSystem.IsLinux() || OperatingSystem.IsMacOS());
            return;
        }

        using TempDataDir dir = new();
        using TempDataDir outside = new();
        File.WriteAllText(Path.Combine(outside.Path, "bookkeeper.md"), "---\ntitle: 'Outside'\n---\nYou are outside.");
        string poolDir = Path.Combine(dir.Path, "HiringPool");
        Directory.CreateDirectory(poolDir);
        string link = Path.Combine(poolDir, "personas");
        System.Diagnostics.ProcessStartInfo start = new("cmd.exe", $"/c mklink /J \"{link}\" \"{outside.Path}\"")
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        using (System.Diagnostics.Process? mk = System.Diagnostics.Process.Start(start))
        {
            Assert.NotNull(mk);
            mk.WaitForExit();
            Assert.Equal(0, mk.ExitCode);
        }

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal("Bookkeeper", catalog.ReadPersona("bookkeeper")?.Title);
        Directory.Delete(link);
    }

    /// <summary>The role mapping gives a role of the merged pool its Skills; the pool itself names none.</summary>
    [Fact]
    public void RoleMapping_KnownRole_GivesItsSkillsToTheMergedPool()
    {
        using TempDataDir dir = new();
        WriteMapping(dir, """
            { "schemaVersion": 1, "roles": [ { "id": "bookkeeper",
              "skillRefs": [ { "name": "docx", "source": "github.com/anthropics/skills", "path": "skills/docx" } ] } ] }
            """);

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal(
            [new SkillRef("docx", "github.com/anthropics/skills", "skills/docx") { Mapped = true }],
            catalog.FindJob("bookkeeper")?.SkillRefs);
        Assert.Equal(["docx"], Assert.Single(catalog.Jobs).SkillRefs.Select(static skill => skill.Name));
    }

    /// <summary>A Skill the file names twice for a role is added once, the first source winning, whether the repeat is in one entry or in a second entry for the role.</summary>
    [Fact]
    public void RoleMapping_NameNamedTwice_IsAddedOnce()
    {
        using TempDataDir dir = new();
        WriteMapping(dir, """
            { "schemaVersion": 1, "roles": [
              { "id": "bookkeeper", "skillRefs": [ { "name": "ledger", "source": "local/mine" }, { "name": "ledger", "source": "local/other" }, { "name": "docx", "source": "local/a" } ] },
              { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "local/b" } ] } ] }
            """);

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal(
            [new SkillRef("ledger", "local/mine", null) { Mapped = true }, new SkillRef("docx", "local/a", null) { Mapped = true }],
            catalog.FindJob("bookkeeper")?.SkillRefs);
        Assert.DoesNotContain(catalog.Problems, static problem => problem.Id != "ghost");
    }

    /// <summary>A hiring pool file names no Skills (ADR-0115): whatever <c>skillRefs</c> a job carries, built-in or not, is reported once
    /// for the job and ignored, in the shipped pool and in the user's alike, while the job itself is still offered.</summary>
    /// <param name="skills">The <c>skillRefs</c> value the job carries.</param>
    [Theory]
    [InlineData("""[ { "name": "docx", "source": "anthropics/skills", "path": "skills/docx" } ]""")]
    [InlineData("""[ { "name": "team-management", "source": "builtin", "path": "team-management" } ]""")]
    public void PoolFile_SkillRefs_AreReportedAndIgnored(string skills)
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["hiringpool.json"] = Pool.Replace("\"suggestedNames\": [ \"Ann\" ] }", $"\"suggestedNames\": [ \"Ann\" ], \"skillRefs\": {skills} }}", StringComparison.Ordinal);
        WriteUser(dir, "hiringpool.json", $$"""{ "schemaVersion": 1, "jobs": [ { "id": "bookkeeper", "title": "Bookkeeper", "skillRefs": {{skills}} }, { "id": "second", "title": "Second", "persona": "personas/bookkeeper.md", "skillRefs": {{skills}} } ] }""");

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Empty(Assert.IsType<PoolJob>(catalog.FindJob("bookkeeper")).SkillRefs);
        Assert.Empty(Assert.IsType<PoolJob>(catalog.FindJob("second")).SkillRefs);
        Assert.Equal(
            [
                "bookkeeper: Skills for a role belong in rolemapping.json; a hiring pool names none, so the 1 listed for this job are ignored. No new hire gets them from here.",
                "bookkeeper: Skills for a role belong in rolemapping.json; a hiring pool names none, so the 1 listed for this job are ignored. No new hire gets them from here.",
                "second: Skills for a role belong in rolemapping.json; a hiring pool names none, so the 1 listed for this job are ignored. No new hire gets them from here.",
            ],
            catalog.Problems.Where(static problem => problem.Id != "ghost").Select(static problem => $"{problem.Id}: {problem.Message}").Order(StringComparer.Ordinal));
    }

    /// <summary>A role mapping's source must fit its Skill: the source <c>builtin</c> on a Skill Huddle does not ship, and another
    /// source on one it does, are both refused (ADR-0115).</summary>
    /// <param name="name">The Skill's name.</param>
    /// <param name="source">The source the entry gives.</param>
    [Theory]
    [InlineData("docx", "builtin")]
    [InlineData("install-skill", "anthropics/skills")]
    public void RoleMapping_SourceThatDoesNotFitTheSkill_IsRefused(string name, string source)
    {
        using TempDataDir dir = new();
        WriteMapping(dir, $$"""{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "{{name}}", "source": "{{source}}" } ] } ] }""");

        HiringPoolCatalog catalog = Create(dir);

        Assert.Empty(Assert.IsType<PoolJob>(catalog.FindJob("bookkeeper")).SkillRefs);
        Assert.Equal(
            $"'{name}' has the source '{source}', which does not fit: the source \"builtin\" is for Huddle's built-in Skills only. New hires don't get it.",
            Assert.Single(catalog.Problems, static problem => problem.Id == "bookkeeper").Message);
    }

    /// <summary>A mapping for a role the pool does not have is reported and creates no role.</summary>
    [Fact]
    public void RoleMapping_UnknownRole_IsReportedAndCreatesNothing()
    {
        using TempDataDir dir = new();
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [ { "id": "ghost-writer", "skillRefs": [ { "name": "docx", "source": "local/a" } ] } ] }""");

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal(["bookkeeper"], catalog.Jobs.Select(static job => job.Id));
        HiringPoolProblem problem = Assert.Single(catalog.Problems, static candidate => candidate.Id == "ghost-writer");
        Assert.Equal("The hiring pool has no role with the id 'ghost-writer', so the Skills listed for it are ignored. No new hire gets them.", problem.Message);
        Assert.Equal(catalog.RoleMappingPath, problem.Source);
        Assert.Equal(Path.Combine(dir.Path, "HiringPool", "rolemapping.json"), catalog.RoleMappingPath);
    }

    /// <summary>The user's file may name one of Huddle's built-in Skills, with the source <c>builtin</c>, as the shipped file does
    /// (ADR-0115); it is added as a mapped Skill and not as a shipped one, and nothing is reported.</summary>
    /// <param name="name">A Skill Huddle ships.</param>
    [Theory]
    [InlineData("install-skill")]
    [InlineData("request-confirmation")]
    [InlineData("brain-check")]
    public void RoleMapping_BuiltInSkillName_IsAddedFromTheUsersFile(string name)
    {
        using TempDataDir dir = new();
        WriteMapping(dir, $$"""{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "{{name}}", "source": "builtin" } ] } ] }""");

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal([new SkillRef(name, "builtin", null) { Mapped = true }], catalog.FindJob("bookkeeper")?.SkillRefs);
        Assert.DoesNotContain(catalog.Problems, static problem => problem.Id != "ghost");
    }

    /// <summary>The user's file only adds: an empty list, or a list without a Skill the shipped mapping gave the role, never
    /// takes that Skill off it.</summary>
    [Fact]
    public void RoleMapping_UsersFile_NeverRemovesAShippedSkill()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["rolemapping.json"] = """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "anthropics/skills", "path": "skills/docx" } ] } ] }""";
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [] }, { "id": "bookkeeper", "skillRefs": [ { "name": "xlsx", "source": "local/a" } ] } ] }""");

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Equal(["docx", "xlsx"], NamesOf(catalog, "bookkeeper"));
    }

    /// <summary>A name that is not a plain Skill name is refused, so a trailing newline or a capital cannot slip past the built-in check.</summary>
    /// <param name="json">The name as written in the JSON string.</param>
    [Theory]
    [InlineData("install-skill\\n")]
    [InlineData(" install-skill")]
    [InlineData("Install-Skill-2")]
    [InlineData("../docx")]
    public void RoleMapping_NameThatIsNotASkillName_IsRefused(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        string name = json.Replace("\\n", "\n", StringComparison.Ordinal);
        using TempDataDir dir = new();
        WriteMapping(dir, $$"""{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "{{json}}", "source": "local/a" } ] } ] }""");

        HiringPoolCatalog catalog = Create(dir);

        Assert.Empty(Assert.IsType<PoolJob>(catalog.FindJob("bookkeeper")).SkillRefs);
        Assert.Equal(
            $"'{name}' is not a Skill name: only lower-case letters, digits and hyphens are allowed. New hires don't get it.",
            Assert.Single(catalog.Problems, static problem => problem.Id == "bookkeeper").Message);
    }

    /// <summary>A bad entry is reported and skipped, and the sound entries beside it still apply.</summary>
    [Fact]
    public void RoleMapping_BadEntries_AreReportedAndTheRestApply()
    {
        using TempDataDir dir = new();
        WriteMapping(dir, """
            { "schemaVersion": 1, "roles": [ null, { "skillRefs": [] }, { "id": "bookkeeper" },
              { "id": "bookkeeper", "skillRefs": [ null, { "source": "local/a" }, { "name": "xlsx" }, { "name": "docx", "source": "local/a" } ] } ] }
            """);

        HiringPoolCatalog catalog = Create(dir);

        Assert.Equal([new SkillRef("docx", "local/a", null) { Mapped = true }], catalog.FindJob("bookkeeper")?.SkillRefs);
        Assert.Equal(
            [
                "An entry does not say which role it is for (it has no \"id\"), so it is ignored.",
                "An entry does not say which role it is for (it has no \"id\"), so it is ignored.",
                "A Skill entry has no name or no source, so it is ignored. New hires don't get it.",
                "A Skill entry has no name or no source, so it is ignored. New hires don't get it.",
                "A Skill entry has no name or no source, so it is ignored. New hires don't get it.",
            ],
            catalog.Problems.Where(static problem => problem.Id != "ghost").Select(static problem => problem.Message));
    }

    /// <summary>A mapping file that is not usable is reported, and the pool still loads.</summary>
    /// <param name="text">The file text.</param>
    /// <param name="message">The reason shown.</param>
    [Theory]
    [InlineData("{ not json", "The file is not written correctly, so Huddle cannot read it. New hires don't get any Skill from it.")]
    [InlineData("""{ "schemaVersion": 2, "roles": [] }""", "The file needs \"schemaVersion\": 1. Until it has that, new hires don't get any Skill from it.")]
    [InlineData("null", "The file needs \"schemaVersion\": 1. Until it has that, new hires don't get any Skill from it.")]
    public void RoleMapping_UnusableFile_IsReportedAndThePoolLoads(string text, string message)
    {
        using TempDataDir dir = new();
        WriteMapping(dir, text);

        HiringPoolCatalog catalog = Create(dir);

        Assert.NotNull(catalog.FindJob("bookkeeper"));
        HiringPoolProblem problem = Assert.Single(catalog.Problems, static candidate => candidate.Id != "ghost");
        Assert.Equal("rolemapping.json", problem.Id);
        Assert.Equal(message, problem.Message);
    }

    /// <summary>A mapping file another program holds open is reported, not thrown.</summary>
    [Fact]
    public void RoleMapping_FileLocked_IsReportedAndThePoolLoads()
    {
        using TempDataDir dir = new();
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [] }""");
        using FileStream locked = new(Path.Combine(dir.Path, "HiringPool", "rolemapping.json"), FileMode.Open, FileAccess.Read, FileShare.None);

        HiringPoolCatalog catalog = Create(dir);

        Assert.NotNull(catalog.FindJob("bookkeeper"));
        Assert.Equal("The file could not be opened. New hires don't get any Skill from it.", Assert.Single(catalog.Problems, static candidate => candidate.Id != "ghost").Message);
    }

    /// <summary>A mapping file its writer holds open is read again after a delay, with no file system event, because Windows
    /// raises none when a flushed file is closed.</summary>
    [Fact]
    public void RoleMapping_FileHeldOpenByItsWriter_IsReadAgainWithoutAnEvent()
    {
        using TempDataDir dir = new();
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "local/a" } ] } ] }""");
        FakeTimeProvider clock = new();
        using HiringPoolCatalog catalog = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, Builtins(), clock);
        using (new FileStream(catalog.RoleMappingPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            catalog.Reload();
        }

        Assert.DoesNotContain(Assert.IsType<PoolJob>(catalog.FindJob("bookkeeper")).SkillRefs, static skill => skill.Mapped);

        clock.Advance(HiringPoolCatalog.ReadAgainDelay);

        Assert.Equal(["docx"], catalog.FindJob("bookkeeper")?.SkillRefs.Where(static skill => skill.Mapped).Select(static skill => skill.Name));
    }

    /// <summary>While the writer keeps holding the mapping, trying again changes nothing and raises nothing; once it lets go
    /// the mapping is read.</summary>
    [Fact]
    public void RoleMapping_FileStaysHeld_TryingAgainRaisesNothingAndStillRecovers()
    {
        using TempDataDir dir = new();
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "local/a" } ] } ] }""");
        FakeTimeProvider clock = new();
        using HiringPoolCatalog catalog = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance, Builtins(), clock);
        int raised = 0;
        using (new FileStream(catalog.RoleMappingPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            catalog.Reload();
            catalog.Changed += () => raised++;

            clock.Advance(HiringPoolCatalog.ReadAgainDelay);
            clock.Advance(HiringPoolCatalog.ReadAgainDelay);

            Assert.Equal(0, raised);
        }

        clock.Advance(HiringPoolCatalog.ReadAgainDelay);

        Assert.Equal(1, raised);
        Assert.Contains(Assert.IsType<PoolJob>(catalog.FindJob("bookkeeper")).SkillRefs, static skill => skill.Mapped);
    }

    /// <summary>A watching catalog picks up a mapping written after it started, even when the pool folder did not exist yet.</summary>
    [Fact]
    public async Task StartWatching_MappingWritten_ReloadsAndRaisesChanged()
    {
        using TempDataDir dir = new();
        using HiringPoolCatalog catalog = Create(dir);
        TaskCompletionSource reloaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        catalog.Changed += () =>
        {
            if (catalog.FindJob("bookkeeper") is { SkillRefs.Count: 1 })
            {
                reloaded.TrySetResult();
            }
        };

        catalog.StartWatching();
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "local/a" } ] } ] }""");

        await reloaded.Task.WaitAsync(TestBudgets.Slow, TestContext.Current.CancellationToken);
        Assert.Equal([new SkillRef("docx", "local/a", null) { Mapped = true }], catalog.FindJob("bookkeeper")?.SkillRefs);
    }

    /// <summary>A mapping written between the first load and the start of watching is not missed.</summary>
    [Fact]
    public void StartWatching_MappingWrittenSinceTheFirstLoad_IsLoaded()
    {
        using TempDataDir dir = new();
        using HiringPoolCatalog catalog = Create(dir);
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "local/a" } ] } ] }""");

        catalog.StartWatching();

        Assert.Equal(["docx"], catalog.FindJob("bookkeeper")?.SkillRefs.Select(static skill => skill.Name));
    }

    /// <summary>A pool folder that cannot be created costs the watching, not the catalog.</summary>
    [Fact]
    public void StartWatching_FolderCannotBeCreated_DoesNotThrow()
    {
        using TempDataDir dir = new();
        File.WriteAllText(Path.Combine(dir.Path, "HiringPool"), "A file where the folder should be.");
        using HiringPoolCatalog catalog = Create(dir);

        Exception? thrown = Record.Exception(catalog.StartWatching);

        Assert.Null(thrown);
        Assert.NotNull(catalog.FindJob("bookkeeper"));
    }

    /// <summary>A disposed catalog ignores a change that was already on its way, so nothing reloads during shutdown.</summary>
    [Fact]
    public void OnMappingSettled_AfterDispose_DoesNotReload()
    {
        using TempDataDir dir = new();
        HiringPoolCatalog catalog = Create(dir);
        catalog.StartWatching();
        int raised = 0;
        catalog.Changed += () => raised++;

        catalog.OnMappingSettled();
        catalog.Dispose();
        catalog.OnMappingSettled();

        Assert.Equal(1, raised);
    }

    /// <summary>The shipped mapping adds its Skills, marked mapped and shipped, before the user's file; the user's file still
    /// adds a new name, and a name the shipped mapping already gave is ignored.</summary>
    [Fact]
    public void ShippedMapping_AddsItsSkillsBeforeTheUsersFile()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["rolemapping.json"] = """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "anthropics/skills", "path": "skills/docx" } ] } ] }""";
        WriteMapping(dir, """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "docx", "source": "local/a" }, { "name": "xlsx", "source": "local/a" } ] } ] }""");

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Equal(
            [new SkillRef("docx", "anthropics/skills", "skills/docx") { Mapped = true, Shipped = true }, new SkillRef("xlsx", "local/a", null) { Mapped = true }],
            catalog.FindJob("bookkeeper")?.SkillRefs);
        Assert.DoesNotContain(catalog.Problems, static problem => problem.Id != "ghost");
    }

    /// <summary>A problem in the shipped mapping names the shipped file, not the user's.</summary>
    [Fact]
    public void ShippedMapping_UnknownRole_IsReportedAgainstTheShippedFile()
    {
        using TempDataDir dir = new();
        Dictionary<string, string> builtins = Builtins();
        builtins["rolemapping.json"] = """{ "schemaVersion": 1, "roles": [ { "id": "ghost-writer", "skillRefs": [ { "name": "docx", "source": "local/a" } ] } ] }""";

        HiringPoolCatalog catalog = Create(dir, builtins);

        Assert.Equal(RoleMappingFile.ShippedSource, Assert.Single(catalog.Problems, static problem => problem.Id == "ghost-writer").Source);
    }

    /// <summary>The mapping Huddle ships loads against the real pool with no problem, and the real pool names no Skill itself. Each
    /// Skill it adds is either one of Huddle's built-in Skills, with the source <c>builtin</c>, or one that Get more lists, and
    /// the Source and path it gives are those of the first catalog row of that name, the row that keeps the name when two
    /// Sources list one (D003). So a name never resolves to a Source the mapping did not mean.</summary>
    [Fact]
    public void ShippedMapping_RealFile_EveryNameResolvesToTheSourceItNames()
    {
        using TempDataDir dir = new();
        using HiringPoolCatalog catalog = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance);
        Dictionary<string, List<(string Repo, string Path)>> listed = GetMoreRows();

        List<SkillRef> shipped = [.. catalog.Jobs.SelectMany(static job => job.SkillRefs)];

        Assert.Empty(catalog.Problems);
        Assert.NotEmpty(shipped);
        Assert.All(shipped, skill =>
        {
            Assert.True(skill.Mapped, skill.Name);
            Assert.True(skill.Shipped, skill.Name);
            if (Agency.Huddle.App.Skills.SkillCatalog.All.ContainsKey(skill.Name))
            {
                Assert.Equal("builtin", skill.Source);
                Assert.False(listed.ContainsKey(skill.Name), $"{skill.Name} is built in and must not also be a catalog row.");
            }
            else
            {
                Assert.True(listed.TryGetValue(skill.Name, out List<(string Repo, string Path)>? rows), skill.Name);
                Assert.Equal((skill.Source, skill.Path ?? string.Empty), rows[0]);
            }
        });
    }

    /// <summary>The Development Team's developer gets test-driven-development from the Source whose row wins the name.</summary>
    [Fact]
    public void ShippedMapping_RealFile_DeveloperGetsTestDrivenDevelopmentFromTheWinningSource()
    {
        using TempDataDir dir = new();
        using HiringPoolCatalog catalog = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance);

        SkillRef tdd = Assert.IsType<PoolJob>(catalog.FindJob("developer")).SkillRefs.Single(static skill => skill.Name == "test-driven-development");

        Assert.Equal("addyosmani/agent-skills", tdd.Source);
        Assert.Equal(("addyosmani/agent-skills", "skills/test-driven-development"), GetMoreRows()["test-driven-development"][0]);
    }

    /// <summary>The mapping Huddle ships gives the Development Team's roles the Skills named for them, whichever Source lists each.</summary>
    [Fact]
    public void ShippedMapping_RealFile_GivesTheDevelopmentRolesTheirSkills()
    {
        using TempDataDir dir = new();
        using HiringPoolCatalog catalog = new(dir.Options(), NullLogger<HiringPoolCatalog>.Instance);

        Assert.Equal(["team-management", "browser-check", "planning-and-task-breakdown", "standup"], NamesOf(catalog, "development-manager"));
        Assert.Equal(["test-driven-development", "incremental-implementation", "systematic-debugging", "verification-before-completion", "git-workflow-and-versioning"], NamesOf(catalog, "developer"));
        Assert.Equal(["browser-check", "testing-strategy", "webapp-testing", "browser-testing-with-devtools"], NamesOf(catalog, "qa-engineer"));
        Assert.Equal(["security-and-hardening"], NamesOf(catalog, "security-engineer"));
        Assert.Equal(["retrospective"], NamesOf(catalog, "retro-agent"));
    }

    /// <summary>The Skill names a pool job carries, in order.</summary>
    private static string[] NamesOf(HiringPoolCatalog catalog, string jobId) =>
        [.. Assert.IsType<PoolJob>(catalog.FindJob(jobId)).SkillRefs.Select(static skill => skill.Name)];

    /// <summary>Each Skill name the shipped <c>SkillsCatalog.json</c> lists, to the <c>owner/repo</c> and path of every row that lists
    /// it, in file order; the first is the row that keeps the name.</summary>
    private static Dictionary<string, List<(string Repo, string Path)>> GetMoreRows()
    {
        using Stream stream = typeof(HiringPoolCatalog).Assembly.GetManifestResourceStream("Skills/SkillsCatalog.json") ?? throw new InvalidOperationException("SkillsCatalog.json is not embedded.");
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(stream);
        Dictionary<string, List<(string Repo, string Path)>> rows = new(StringComparer.Ordinal);
        foreach (System.Text.Json.JsonElement entry in document.RootElement.EnumerateArray())
        {
            string repo = (entry.GetProperty("repo").GetString() ?? string.Empty).Replace("https://github.com/", string.Empty, StringComparison.Ordinal);
            string name = entry.GetProperty("name").GetString() ?? string.Empty;
            if (!rows.TryGetValue(name, out List<(string Repo, string Path)>? named))
            {
                named = [];
                rows[name] = named;
            }

            named.Add((repo, entry.GetProperty("path").GetString() ?? string.Empty));
        }

        return rows;
    }

    private static void WriteMapping(TempDataDir dir, string text) => WriteUser(dir, "rolemapping.json", text);
}
