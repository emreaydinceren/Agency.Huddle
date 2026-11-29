using Agency.Huddle.App.SkillSources;
using Agency.Huddle.Tests.SkillPacks.RegistryService;

namespace Agency.Huddle.Tests.SkillPacks.Removal;

/// <summary>A registry for the remove and hide flows (Skill Packs spec §6.12): a Source and catalogs inside and outside the
/// folder.</summary>
internal sealed class RemovalFixture : IDisposable
{
    /// <summary>The registry and its files.</summary>
    public RegistryHost Host { get; } = new();

    /// <summary>The flows under test.</summary>
    public SkillSourcesRemover Remover => this.Host.Remover;

    /// <summary>SKILLS.md's path.</summary>
    public string SkillsMd => Path.Combine(this.Host.Dir, "SKILLS.md");

    /// <summary>The file of the catalog <c>documents</c>.</summary>
    public string DocumentsFile => Path.Combine(this.Host.Dir, "catalogs", "documents.skillcatalog.json");

    /// <summary>Writes the Source (unless told not to), the catalog <c>documents</c> (docx, downloaded in the clone), and
    /// reads.</summary>
    public async Task SeedAsync(bool source = true, string[]? catalogs = null)
    {
        if (source)
        {
            this.Host.Source();
        }

        string docx = this.Host.CloneSkill("docx");
        this.Host.SkillsMd([this.Host.Catalog("documents", ["docx"], _ => docx), .. catalogs ?? []]);
        await this.Host.ReadAsync();
    }

    /// <summary>Every file path under the data folder outside the Skill Sources folder and Skills/.staging or .trash.</summary>
    public IReadOnlySet<string> PathsOutsideTheFolder()
    {
        string folder = Path.GetFullPath(this.Host.Dir) + Path.DirectorySeparatorChar;
        return new HashSet<string>(
            Directory.EnumerateFiles(this.Host.DataDir, "*", SearchOption.AllDirectories)
                .Where(file => !file.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
                    && !file.Contains($"{Path.DirectorySeparatorChar}.staging{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    && !file.Contains($"{Path.DirectorySeparatorChar}.trash{Path.DirectorySeparatorChar}", StringComparison.Ordinal)),
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Disposes the host.</summary>
    public void Dispose()
    {
        this.Host.Dispose();
    }
}
