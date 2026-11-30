using Agency.Huddle.Tests.SkillPacks.RegistryService;
using Bunit;
using Agency.Huddle.App.Components.Shared;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>A <see cref="RegistryHost"/> behind a bUnit context, for the Settings › Skills components: every service they
/// inject, and the clipboard helper answering with <see cref="ClipboardAccepts"/>.</summary>
internal sealed class SkillsUiFixture : IDisposable
{
    /// <summary>The registry and its files.</summary>
    public RegistryHost Host { get; } = new();

    /// <summary>What the clipboard helper answers.</summary>
    public bool ClipboardAccepts { get; set; } = true;

    /// <summary>A context with the Skills services registered and the clipboard stubbed.</summary>
    public MudBunitContext NewContext()
    {
        MudBunitContext ctx = new();
        SkillsTestServices.AddFromHost(ctx.Services, this.Host);
        ctx.Module(JsModule.Clipboard).Setup<bool>("copy", _ => true).SetResult(this.ClipboardAccepts);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    /// <summary>A Source, a catalog <c>documents</c> whose Skill <c>docx</c> is downloaded, and a catalog <c>extra</c>
    /// listing <paramref name="notDownloaded"/> with no folder here; then a read.</summary>
    public async Task SeedAsync(params string[] notDownloaded)
    {
        this.Host.Source();
        string docx = this.Host.CloneSkill("docx");
        this.Host.SkillsMd(this.Host.Catalog("documents", ["docx"], _ => docx), this.Host.Catalog("extra", notDownloaded));
        await this.Host.ReadAsync();
    }

    /// <summary>As <see cref="SeedAsync"/>, but each catalog Skill's folder is on this computer.</summary>
    public async Task SeedDownloadedAsync(params string[] downloaded)
    {
        this.Host.Source();
        string docx = this.Host.CloneSkill("docx");
        this.Host.SkillsMd(this.Host.Catalog("documents", ["docx"], _ => docx), this.Host.Catalog("extra", downloaded, name => this.Host.CloneSkill(name)));
        await this.Host.ReadAsync();
    }

    /// <summary>Disposes the host.</summary>
    public void Dispose()
    {
        this.Host.Dispose();
    }
}
