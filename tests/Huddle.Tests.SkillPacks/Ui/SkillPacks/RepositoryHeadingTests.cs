using Agency.Huddle.App.Components.Settings.Skills;
using Agency.Huddle.App.Library;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Agency.Huddle.App.Components.Shared;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins what the removed Sources tab left on Get more (Skill Packs spec §6.9.14): a heading for every repository
/// with its ⋯ menu (notes, fetched line, Remove), the deprecated, withdrawn and moved warnings, and
/// Change… and Use default beside Skill Sources stored at.</summary>
public sealed class RepositoryHeadingTests : IDisposable
{
    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>The menu holds the fetched line, Show notes and one Remove. The line's date is when <c>source.json</c>
    /// was last written.</summary>
    [Fact]
    public async Task Menu_HoldsFetchedLineNotesAndOneRemove()
    {
        await this.fixture.SeedAsync("alpha");
        File.SetLastWriteTimeUtc(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test", "source.json"), new DateTime(2026, 10, 5, 12, 0, 0, DateTimeKind.Utc));
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<string> items = await OpenMenuAsync(cut, "local/test");

        Assert.Equal(["Show notes", "Remove"], items);
        Assert.Equal("fetched Mon, Oct 5, 2026 by Test", cut.Find(".source-row-fetched").TextContent.Trim());
        Assert.Equal("Actions for local/test", cut.Find(".source-row-menu button").GetAttribute("aria-label"));
    }

    /// <summary>Show notes opens the Source's NOTES.md in the Library.</summary>
    [Fact]
    public async Task ShowNotes_OpensTheLibrary()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        _ = await OpenMenuAsync(cut, "local/test");

        await cut.InvokeAsync(() => cut.Find(".source-row-menu-show-notes").ClickAsync());

        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        string expected = LibraryLinkQuery.BuildPageUri(LibraryRootStore.SkillSourcesRootId, "sources/local/test/NOTES.md");
        cut.WaitForAssertion(() => Assert.Equal(navigation.BaseUri + expected.TrimStart('/'), navigation.Uri));
    }

    /// <summary>Remove asks, listing what goes, then deletes the rows, their files and the notes; the heading goes.</summary>
    [Fact]
    public async Task Remove_ConfirmsThenRemovesCatalogsAndNotesTogether()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        _ = await OpenMenuAsync(cut, "local/test");

        Task removing = cut.InvokeAsync(() => cut.Find(".source-row-menu-remove").ClickAsync());
        cut.WaitForAssertion(() => Assert.Equal("Remove \"local/test\"?", cut.Find(".mud-dialog-title").TextContent.Trim()));
        string body = cut.Find(".mud-dialog-content").TextContent;
        Assert.Contains($"catalog \"extra title\" ({Path.Combine("catalogs", "extra.skillcatalog.json")})", body, StringComparison.Ordinal); // contains-ok: the whole text is pinned by SourcePoints tests
        Assert.Contains(Path.Combine("sources", "local", "test"), body, StringComparison.Ordinal); // contains-ok: as above
        Assert.Equal("Remove", cut.FindAll(".mud-dialog-actions button")[^1].TextContent.Trim());
        await cut.InvokeAsync(() => cut.FindAll(".mud-dialog-actions button")[^1].ClickAsync());
        await removing;

        cut.WaitForAssertion(() => Assert.False(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test"))));
        Assert.False(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".recommended-source")));
    }

    /// <summary>A catalog that arrives while the confirm is open was not listed there, so confirming removes nothing and
    /// says why.</summary>
    [Fact]
    public async Task Remove_CatalogArrivesWhileTheConfirmIsOpen_DeletesNothingAndSaysWhy()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        _ = await OpenMenuAsync(cut, "local/test");
        Task removing = cut.InvokeAsync(() => cut.Find(".source-row-menu-remove").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-dialog-actions button")));

        string late = this.fixture.Host.Catalog("late", ["beta"]);
        this.fixture.Host.SkillsMd("catalogs/documents.skillcatalog.json", "catalogs/extra.skillcatalog.json", late);
        await this.fixture.Host.ReadAsync();
        await cut.InvokeAsync(() => cut.FindAll(".mud-dialog-actions button")[^1].ClickAsync());
        await removing;

        Assert.True(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "late.skillcatalog.json")));
        Assert.True(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")));
        Assert.True(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test")));
        Snackbar shown = Assert.Single(ctx.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
        Assert.Equal("local/test changed while you were deciding, so nothing was removed. Choose Remove again to see what it deletes now.", shown.Message);
        Assert.Equal(Severity.Error, shown.Severity);
    }

    /// <summary>Cancel removes nothing.</summary>
    [Fact]
    public async Task Remove_Cancelled_RemovesNothing()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        _ = await OpenMenuAsync(cut, "local/test");

        Task removing = cut.InvokeAsync(() => cut.Find(".source-row-menu-remove").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-dialog-actions button")));
        await cut.InvokeAsync(() => cut.FindAll(".mud-dialog-actions button")[0].ClickAsync());
        await removing;

        Assert.True(File.Exists(Path.Combine(this.fixture.Host.Dir, "catalogs", "extra.skillcatalog.json")));
        Assert.True(Directory.Exists(Path.Combine(this.fixture.Host.Dir, "sources", "local", "test")));
    }

    /// <summary>A catalog with no Skills and a second catalog with the same id draw one panel or none, and the one Remove
    /// takes both.</summary>
    [Fact]
    public async Task EmptyAndDuplicateCatalogs_OneRemoveTakesBoth()
    {
        this.fixture.Host.Source();
        string first = this.fixture.Host.Catalog("extra", []);
        RegistryHost.Write(this.fixture.Host.Dir, "more/extra.skillcatalog.json", """{ "schemaVersion": 1, "id": "extra", "title": "second title", "source": "local/test", "skills": [] }""");
        this.fixture.Host.SkillsMd(first, "more/extra.skillcatalog.json");
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<string> items = await OpenMenuAsync(cut, "local/test");

        Assert.Single(cut.FindAll(".recommended-catalog"));
        Assert.Equal(["Show notes", "Remove"], items);
        IReadOnlyList<string> removed = [.. this.fixture.Host.Registry.Current.Resolved.CatalogsOfSource("local/test").Select(static catalog => catalog.Title)];
        Assert.Equal(["extra title", "second title"], removed);
        Assert.Equal(2, this.fixture.Host.Remover.Plan("local/test").Items.Count);
    }

    /// <summary>A catalog whose Source id breaks the rule still has a heading with Remove.</summary>
    [Fact]
    public async Task InvalidSourceId_StillRemovable()
    {
        RegistryHost.Write(this.fixture.Host.Dir, "catalogs/odd.skillcatalog.json", """{ "schemaVersion": 1, "id": "odd", "title": "odd title", "source": "Not A Source", "skills": [] }""");
        this.fixture.Host.SkillsMd("catalogs/odd.skillcatalog.json");
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(["Remove"], await OpenMenuAsync(cut, "Not A Source"));
    }

    /// <summary>With no source.json the menu says Huddle does not know where the repository came from.</summary>
    [Fact]
    public async Task NoSourceFile_MenuSaysSo()
    {
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("documents", ["docx"], _ => this.fixture.Host.CloneSkill("docx")));
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        _ = await OpenMenuAsync(cut, "local/test");

        Assert.Equal("No source.json, so Huddle does not know where it came from.", cut.Find(".source-row-fetched").TextContent.Trim());
    }

    /// <summary>An active repository carries no chip and no warning line.</summary>
    [Fact]
    public async Task ActiveRepository_HasNoWarning()
    {
        await this.fixture.SeedAsync("alpha");
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Empty(cut.FindAll(".source-row-status"));
        Assert.Empty(cut.FindAll(".source-row-reason"));
        Assert.Empty(cut.FindAll(".source-row-moved"));
    }

    /// <summary>A deprecated or withdrawn repository shows a chip and its reason, in words, on the heading.</summary>
    [Theory]
    [InlineData("deprecated", "Deprecated")]
    [InlineData("withdrawn", "Withdrawn")]
    public async Task DeprecatedOrWithdrawn_ChipAndReasonOnTheHeading(string status, string word)
    {
        this.fixture.Host.Source(status);
        this.fixture.Host.SkillsMd(this.fixture.Host.Catalog("extra", ["alpha"]));
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(word, cut.Find(".recommended-source .source-row-status").TextContent.Trim());
        Assert.Equal($"{word}: Because.", cut.Find(".recommended-source .source-row-reason").TextContent.Trim());
    }

    /// <summary>A moved repository says where it went and offers Copy prompt, which copies a prompt naming the new
    /// place.</summary>
    [Fact]
    public async Task MovedRepository_ShowsTheLineAndCopyPrompt()
    {
        await this.fixture.SeedAsync();
        RegistryHost.Write(this.fixture.Host.Dir, "sources/local/test/source.json", """{ "schemaVersion": 1, "kind": "local", "fetchedBy": "Test","signIn": "none", "status": "moved", "movedTo": "openai/plugins" }""");
        await this.fixture.Host.ReadAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("Moved", cut.Find(".source-row-status").TextContent.Trim());
        Assert.Equal("This Source moved to openai/plugins.", cut.Find(".source-row-moved").TextContent.Trim());
        await cut.InvokeAsync(() => cut.Find(".source-row-copy-prompt").ClickAsync());

        string copied = Assert.IsType<string>(Assert.Single(ctx.Module(JsModule.Clipboard).Invocations["copy"]).Arguments[0]);
        Assert.Contains("openai/plugins", copied, StringComparison.Ordinal); // contains-ok: the prompt text is pinned by SkillPromptBuilderTests
    }

    /// <summary>The folder line names what its Change… moves: the Skill Sources folder, not only the downloads in
    /// it.</summary>
    [Fact]
    public async Task FolderLine_NamesTheSkillSourcesFolder()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        string line = cut.Find(".recommended-folder").TextContent;
        Assert.Contains("Skill Sources stored at", line, StringComparison.Ordinal); // contains-ok: the line also holds the path and its buttons
        Assert.Contains(this.fixture.Host.Settings.Dir, line, StringComparison.Ordinal); // contains-ok: the line also holds the label and its buttons
        Assert.DoesNotContain(Path.Combine(this.fixture.Host.Settings.Dir, "downloads"), line, StringComparison.Ordinal);
    }

    /// <summary>Change… beside Skill Sources stored at refuses a folder that does not exist, with the reason, and the folder
    /// stays.</summary>
    [Fact]
    public async Task Change_MissingFolder_Refused()
    {
        await this.fixture.SeedAsync();
        string before = this.fixture.Host.Settings.Dir;
        string missing = Path.Combine(this.fixture.Host.DataDir, "Nowhere");
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Assert.Empty(cut.FindAll(".sources-folder-default"));

        await cut.InvokeAsync(() => cut.Find(".recommended-folder .sources-folder-change").ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".skill-sources-folder-input input")));
        await cut.InvokeAsync(() => cut.Find(".skill-sources-folder-input input").InputAsync(new ChangeEventArgs { Value = missing }));
        await cut.InvokeAsync(() => cut.Find(".skill-sources-folder-save").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal($"{missing} does not exist. Create it first, or choose another folder.", cut.Find(".skill-sources-folder-input .mud-input-helper-text").TextContent.Trim()));
        Assert.Equal(before, this.fixture.Host.Settings.Dir);
    }

    /// <summary>Use default shows once a folder was chosen, and goes back to the configured one.</summary>
    [Fact]
    public async Task UseDefault_ShowsForAChosenFolder_AndGoesBack()
    {
        await this.fixture.SeedAsync();
        string configured = this.fixture.Host.Settings.Dir;
        string other = Path.Combine(this.fixture.Host.DataDir, "Other");
        Directory.CreateDirectory(other);
        Assert.Null(this.fixture.Host.Settings.SetDir(other).Problem);
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find(".recommended-folder .sources-folder-default").ClickAsync());

        Assert.Equal(configured, this.fixture.Host.Settings.Dir);
    }

    /// <summary>Renders Get more with its popovers and dialogs.</summary>
    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx)
    {
        return ctx.RenderWithPopovers(static builder =>
        {
            builder.OpenComponent<RecommendedTab>(0);
            builder.AddAttribute(1, nameof(RecommendedTab.Revision), 1L);
            builder.CloseComponent();
        });
    }

    /// <summary>Opens a repository's ⋯ menu and returns its items' words.</summary>
    private static async Task<IReadOnlyList<string>> OpenMenuAsync(IRenderedComponent<ContainerFragment> cut, string source)
    {
        IElement button = cut.Find($".recommended-source[data-source='{source}'] .source-row-menu button");
        await cut.InvokeAsync(() => button.ClickAsync());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-menu-item")));
        return [.. cut.FindAll(".mud-menu-item").Select(static item => item.TextContent.Trim())];
    }
}
