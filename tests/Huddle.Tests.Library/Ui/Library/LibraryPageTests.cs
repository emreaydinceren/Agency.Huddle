using Agency.Huddle.Tests.Factories;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MudBlazor;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Components.Library;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Library;
using Agency.Huddle.Tests.Tasks;
using Agency.Huddle.Tests.Teams;
using LibraryPage = Agency.Huddle.App.Components.Pages.Library;
using static Agency.Huddle.Tests.Ui.Library.LibraryDocumentTestSupport;

namespace Agency.Huddle.Tests.Ui.Library;

/// <summary>
/// Pins the `/library` page (Task 13.3): query parameter binding, rendering the
/// <see cref="LibraryExplorer"/> at full width with SideBySide layout, scope and file opening,
/// and the Library.Enabled gate.
/// </summary>
public sealed class LibraryPageTests : IDisposable
{
    private readonly ExplorerFixture fixture = ExplorerFixture.Build();

    /// <summary>Disposes the underlying temp <c>DataDir</c> and stores.</summary>
    public void Dispose() => this.fixture.Dispose();

    /// <summary>
    /// The page renders only the document half of the <c>LibraryExplorer</c> (<c>Part</c> DocumentOnly, <c>StateKey</c> "page"):
    /// the tree is the Sidebar's Library view, so the page has no divider and no tree of its own.
    /// </summary>
    [Fact]
    public async Task Page_RendersOnlyTheDocumentHalf()
    {
        this.fixture.LibraryFixture.CreatePinnedRoot("Notes");

        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderPage(ctx, root: null, path: null, scopeRoot: null, scopePath: null);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-explorer")));
        Assert.Empty(cut.FindComponents<MudSplitPanel>());
        Assert.Empty(cut.FindAll(".library-tree"));
    }

    /// <summary>The page draws no <c>h1</c> of its own: the shell breadcrumb (<c>S1a</c>) names it, as on the Tasks page.</summary>
    [Fact]
    public async Task Page_HasNoH1OfItsOwn()
    {
        this.fixture.LibraryFixture.CreatePinnedRoot("Notes");

        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderPage(ctx, root: null, path: null, scopeRoot: null, scopePath: null);

        Assert.NotEmpty(cut.FindAll(".library-explorer"));
        Assert.Empty(cut.FindAll("h1"));
    }

    /// <summary><c>?root=…&amp;path=…</c> query parameters open that file on the page.</summary>
    [Fact]
    public async Task Page_RootAndPathQuery_OpensFile()
    {
        string root = this.fixture.LibraryFixture.CreatePinnedRoot("Notes");
        File.WriteAllText(Path.Combine(root, "Test.md"), "test body");
        LibraryPath filePath = this.fixture.LibraryFixture.Resolve(root, "Test.md");

        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderPage(
            ctx, root: filePath.Root.Id, path: filePath.RelativePath, scopeRoot: null, scopePath: null);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-rendered")));
    }

    /// <summary><c>?mode=split</c> opens the file in Split, the editor beside its preview; without it the file opens in Read.</summary>
    /// <param name="mode">The mode in the address.</param>
    /// <param name="editors">How many editors show.</param>
    [Theory]
    [InlineData("split", 1)]
    [InlineData(null, 0)]
    public async Task Page_ModeQuery_OpensTheFileInThatMode(string? mode, int editors)
    {
        string root = this.fixture.LibraryFixture.CreatePinnedRoot("Notes");
        File.WriteAllText(Path.Combine(root, "Test.md"), "test body");
        LibraryPath filePath = this.fixture.LibraryFixture.Resolve(root, "Test.md");

        await using MudBunitContext ctx = this.fixture.NewContext();
        SetupEditorModule(ctx, "test body");
        IRenderedComponent<ContainerFragment> cut = RenderPage(
            ctx, root: filePath.Root.Id, path: filePath.RelativePath, scopeRoot: null, scopePath: null, mode: mode);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-rendered")));
        Assert.Equal(editors, cut.FindComponents<LibraryEditor>().Count);
        Assert.Equal(editors, cut.FindAll(".library-document-split").Count);
    }

    /// <summary>The Pop out URL built by <see cref="LibraryLinkQuery"/>, parsed back into query parameters and fed
    /// to the page, opens the same file (Spec §6.9 "Pop out").</summary>
    [Fact]
    public async Task Page_PopOutUrl_RoundTrips()
    {
        string root = this.fixture.LibraryFixture.CreatePinnedRoot("Notes");
        Directory.CreateDirectory(Path.Combine(root, "My Folder"));
        File.WriteAllText(Path.Combine(root, "My Folder", "Test.md"), "test body");
        LibraryPath filePath = this.fixture.LibraryFixture.Resolve(root, "My Folder/Test.md");

        string popOutUri = LibraryLinkQuery.BuildPageUri(filePath);
        string rawQuery = popOutUri[popOutUri.IndexOf('?', StringComparison.Ordinal)..];
        Dictionary<string, Microsoft.Extensions.Primitives.StringValues> query =
            Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(rawQuery);
        Assert.Equal(filePath.Root.Id, query["root"].ToString());
        Assert.Equal(filePath.RelativePath, query["path"].ToString());

        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderPage(
            ctx, root: query["root"].ToString(), path: query["path"].ToString(), scopeRoot: null, scopePath: null);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-rendered")));
        Assert.Equal(LibraryPathDisplay.Shorten($"{filePath.Root.DisplayName}/{filePath.RelativePath}"), cut.Find(".library-document-path").TextContent.Trim());
    }

    /// <summary>The open file is named by the shell breadcrumb (<c>S1a</c>), not by the page: the trail is
    /// <c>Library › root › folders › file</c>, and only <c>Library</c> is a link.</summary>
    [Fact]
    public async Task Page_OpenFile_SetsTheShellTrail()
    {
        string root = this.fixture.LibraryFixture.CreatePinnedRoot("Notes");
        Directory.CreateDirectory(Path.Combine(root, "My Folder"));
        File.WriteAllText(Path.Combine(root, "My Folder", "Test.md"), "test body");
        LibraryPath filePath = this.fixture.LibraryFixture.Resolve(root, "My Folder/Test.md");

        await using MudBunitContext ctx = this.fixture.NewContext();
        TabService tabs = ctx.Services.GetRequiredService<TabService>();
        Tab tab = tabs.Open("/library");
        IRenderedComponent<ContainerFragment> cut = RenderPage(
            ctx, root: filePath.Root.Id, path: filePath.RelativePath, scopeRoot: null, scopePath: null);

        cut.WaitForAssertion(() => Assert.Equal(
            ["Library", filePath.Root.DisplayName, "My Folder", "Test.md"],
            tabs.Trail(tab).Select(static crumb => crumb.Text)));
        Assert.Equal("/library", tabs.Trail(tab)[0].Href);
        Assert.All(tabs.Trail(tab).Skip(1), static crumb => Assert.Null(crumb.Href));
    }

    /// <summary>An unknown root in the query shows the explorer with no file open, and no exception.</summary>
    [Fact]
    public async Task Page_BadRootQuery_ShowsExplorerWithoutFile()
    {
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderPage(
            ctx, root: "does-not-exist", path: "some/path", scopeRoot: null, scopePath: null);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-explorer")));
        Assert.Empty(cut.FindAll(".library-rendered"));
    }

    /// <summary>
    /// <c>?scopeRoot=teams&amp;scopePath=Marketing</c> keeps the scope for the document's boundary and, since the page
    /// passes <c>ShowScopeRoot=false</c>, shows no title above it; the tree is the Sidebar's, so none renders here.
    /// </summary>
    [Fact]
    public async Task Page_ScopeQuery_ShowsNoTitleAndNoTree()
    {
        Directory.CreateDirectory(Path.Combine(this.fixture.LibraryFixture.DataDir, "Teams", "Marketing", "Campaigns"));

        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderPage(
            ctx, root: null, path: null, scopeRoot: "teams", scopePath: "Marketing");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-explorer")));
        Assert.Empty(cut.FindAll(".library-explorer-title"));
        Assert.Empty(cut.FindAll(".library-explorer-root-path"));
        Assert.Empty(cut.FindAll(".library-tree"));
    }

    /// <summary>An unresolvable scope shows the explorer's unavailable alert.</summary>
    [Fact]
    public async Task Page_ScopeQuery_Unresolvable_ShowsUnavailableAlert()
    {
        await using MudBunitContext ctx = this.fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderPage(
            ctx, root: null, path: null, scopeRoot: "does-not-exist", scopePath: "NoSuchPath");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-explorer-unavailable")));
        AngleSharp.Dom.IElement alert = cut.Find(".library-explorer-unavailable");
        Assert.Equal("This folder isn't available in the Library.", alert.TextContent.Trim());
    }

    /// <summary>When <c>Library.Enabled</c> is <see langword="false"/>, the page shows the settled disabled text.</summary>
    [Fact]
    public async Task Page_LibraryDisabled_ShowsText()
    {
        await using MudBunitContext ctx = this.fixture.NewContext(libraryEnabled: false);
        IRenderedComponent<ContainerFragment> cut = RenderPage(ctx, root: null, path: null, scopeRoot: null, scopePath: null);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".library-disabled-alert")));
        AngleSharp.Dom.IElement alert = cut.Find(".library-disabled-alert");
        Assert.Equal("The Library is turned off.", alert.TextContent.Trim());
        Assert.Empty(cut.FindAll(".library-explorer"));
    }

    /// <summary>Renders the Library page with the given query parameters.</summary>
    private static IRenderedComponent<ContainerFragment> RenderPage(
        MudBunitContext ctx,
        string? root,
        string? path,
        string? scopeRoot,
        string? scopePath,
        string? mode = null)
    {
        return ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<LibraryPage>(0);
            builder.AddAttribute(1, nameof(LibraryPage.Root), root);
            builder.AddAttribute(2, nameof(LibraryPage.Path), path);
            builder.AddAttribute(3, nameof(LibraryPage.ScopeRoot), scopeRoot);
            builder.AddAttribute(4, nameof(LibraryPage.ScopePath), scopePath);
            builder.AddAttribute(5, nameof(LibraryPage.Mode), mode);
            builder.CloseComponent();
        });
    }

    /// <summary>Fixture providing a Library stack with temp DataDir and stores.</summary>
    private sealed class ExplorerFixture : IDisposable
    {
        private readonly TempDataDir dir;
        private readonly PersonaStore personas;
        private readonly TaskStore tasks;

        private ExplorerFixture(TempDataDir dir, LibraryFileServiceFixture libraryFixture, PersonaStore personas, TaskStore tasks)
        {
            this.dir = dir;
            this.LibraryFixture = libraryFixture;
            this.personas = personas;
            this.tasks = tasks;
        }

        /// <summary>The real Library stack (resolver, root store, file service, wikilink index) over this
        /// fixture's temp <c>DataDir</c>.</summary>
        public LibraryFileServiceFixture LibraryFixture { get; }

        /// <summary>Builds a fixture with the standard Teams/Agents layout.</summary>
        public static ExplorerFixture Build()
        {
            TempDataDir dir = new();
            LibraryFileServiceFixture libraryFixture = LibraryFileServiceFixture.Attach(dir.Path);
            PersonaStore personas = dir.CreatePersonaStore();
            TaskStore tasks = TestTaskStore.CreateTaskStore(dir, personas);
            return new ExplorerFixture(dir, libraryFixture, personas, tasks);
        }

        /// <summary>A <see cref="MudBunitContext"/> with the whole Library stack registered and Library.Enabled
        /// set as specified, ready to host the Library page and its parts.</summary>
        public MudBunitContext NewContext(bool libraryEnabled = true)
        {
            MudBunitContext ctx = new();
            ctx.Services.AddSingleton<TabService>();
            ctx.Services.AddSingleton(this.LibraryFixture.Resolver);
            ctx.Services.AddSingleton(this.LibraryFixture.RootStore);
            ctx.Services.AddSingleton(this.LibraryFixture.CreateService());
            ctx.Services.AddSingleton(this.LibraryFixture.Index);
            ctx.Services.AddSingleton<ILibraryNoteResolver>(new FakeLibraryNoteResolver());
            ctx.Services.AddDocHistoryServices();
            ctx.Services.AddSingleton<ITaskReferenceResolver>(new FakeTaskReferenceResolver());
            ctx.Services.AddSingleton(this.tasks);
            ctx.Services.AddSingleton(new TeamFolderProvisioner(
                this.personas, this.LibraryFixture.RootStore, this.LibraryFixture.Resolver, NullLogger<TeamFolderProvisioner>.Instance, catalog: new FakeTeamCatalog()));
            ctx.Services.AddSingleton(TestOptions.Create(opts => opts.Library = new LibraryOptions { Enabled = libraryEnabled }));

            return ctx;
        }

        /// <summary>Disposes the underlying stores and temp <c>DataDir</c>.</summary>
        public void Dispose()
        {
            this.tasks.Dispose();
            this.personas.Dispose();
            this.LibraryFixture.Dispose();
            this.dir.Dispose();
        }
    }
}
