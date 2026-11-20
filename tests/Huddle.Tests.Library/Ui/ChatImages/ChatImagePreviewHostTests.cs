using Agency.Huddle.App.Components;
using Agency.Huddle.App.Components.Shared;
using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Agency.Huddle.Tests.Ui.ChatImages;

/// <summary>
/// The Room's preview host (ChatImages spec 6.7): where an open preview is drawn from the measured panel width and the stored choice, how it moves
/// between the pane and the dialog keeping the position, and how a click, a key, the close button and the width change it.
/// </summary>
public sealed class ChatImagePreviewHostTests
{
    private static readonly ChatImage[] Three =
    [
        new("/library-files/docs/a.png", "first"),
        new("/library-files/docs/b.png", "second"),
        new("/library-files/docs/c.png", "third"),
    ];

    private static readonly ChatImage[] Other =
    [
        new("/library-files/docs/x.png", "other"),
    ];

    /// <summary>A host with a dialog provider beside it, started by <c>StartAsync</c> with the panel's measured width (none when null) and the stored choice.</summary>
    private sealed class Rig : IAsyncDisposable
    {
        private Rig(MudBunitContext ctx, IRenderedComponent<ChatImagePreviewHost> host, IRenderedComponent<MudDialogProvider> provider)
        {
            this.Ctx = ctx;
            this.Host = host;
            this.Provider = provider;
        }

        public MudBunitContext Ctx { get; }

        public IRenderedComponent<ChatImagePreviewHost> Host { get; }

        public IRenderedComponent<MudDialogProvider> Provider { get; }

        public static async Task<Rig> StartAsync(double? width, string? stored)
        {
            MudBunitContext ctx = new();
            ctx.Module(JsModule.Storage).Setup<string?>("get", ChatImagePreviewHost.PreferenceKey).SetResult(stored);
            IRenderedComponent<MudDialogProvider> provider = ctx.Render<MudDialogProvider>();
            IRenderedComponent<ChatImagePreviewHost> host = ctx.Render<ChatImagePreviewHost>(parameters => parameters.AddChildContent("<div class=\"chat-column\">chat</div>"));
            Rig rig = new(ctx, host, provider);
            if (width is { } panelWidth)
            {
                await rig.WidthAsync(panelWidth);
            }

            return rig;
        }

        public Task WidthAsync(double width) => this.Host.InvokeAsync(() => this.Host.Instance.OnPanelWidth(width));

        public Task<bool> OpenAsync(IReadOnlyList<ChatImage> images, int index) => this.Host.InvokeAsync(() => this.Host.Instance.OpenAsync(images, index));

        public Task KeyAsync(string key) => this.Host.InvokeAsync(() => this.Host.Instance.OnPaneKey(key));

        public string? PaneSrc() => this.Host.FindAll(".chat-image-pane .chat-image-preview-image") is [var image] ? image.GetAttribute("src") : null;

        public string? DialogSrc() => this.Provider.FindAll(".chat-image-dialog .chat-image-preview-image") is [var image] ? image.GetAttribute("src") : null;

        public async ValueTask DisposeAsync() => await this.Ctx.DisposeAsync();
    }

    /// <summary>The host draws its content as the chat column and nothing else until a preview opens.</summary>
    [Fact]
    public async Task Idle_DrawsOnlyTheChatColumn()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);

        Assert.Equal("chat", rig.Host.Find(".room-split > .room-chat > .chat-column").TextContent);
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
        Assert.Empty(rig.Provider.FindAll(".chat-image-dialog"));
    }

    /// <summary>A wide panel with no stored choice opens the pane inside the chat panel, with the caption and no dialog.</summary>
    [Fact]
    public async Task Open_WidePanel_NoPreference_DrawsThePane()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);

        _ = rig.OpenAsync(Three, 2);

        rig.Host.WaitForAssertion(() => Assert.Equal("/library-files/docs/c.png", rig.PaneSrc()));
        Assert.Equal("third — 3 of 3", rig.Host.Find(".chat-image-pane .chat-image-caption").TextContent.Trim());
        Assert.NotEmpty(rig.Host.FindAll(".room-split > .chat-image-pane"));
        Assert.Empty(rig.Provider.FindAll(".chat-image-dialog"));
    }

    /// <summary>A panel under 860px wide opens the dialog, not the pane.</summary>
    [Fact]
    public async Task Open_NarrowPanel_DrawsTheDialog()
    {
        await using Rig rig = await Rig.StartAsync(859, null);

        _ = rig.OpenAsync(Three, 1);

        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/b.png", rig.DialogSrc()));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
    }

    /// <summary>A panel exactly 860px wide has room for the pane.</summary>
    [Fact]
    public async Task Open_ExactlyTheMinimumWidth_DrawsThePane()
    {
        await using Rig rig = await Rig.StartAsync(860, null);

        _ = rig.OpenAsync(Three, 0);

        rig.Host.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.PaneSrc()));
    }

    /// <summary>Before the panel is measured the preview opens in front.</summary>
    [Fact]
    public async Task Open_BeforeTheWidthIsKnown_DrawsTheDialog()
    {
        await using Rig rig = await Rig.StartAsync(null, null);

        _ = rig.OpenAsync(Three, 0);

        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.DialogSrc()));
    }

    /// <summary>A wide panel opens the dialog when the Human's stored choice is Front.</summary>
    [Fact]
    public async Task Open_WidePanel_StoredFront_DrawsTheDialog()
    {
        await using Rig rig = await Rig.StartAsync(1500, "front");

        _ = rig.OpenAsync(Three, 0);

        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.DialogSrc()));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
    }

    /// <summary>A click on another picture while the pane is open moves the pane to it: one pane, and the first open's task stays pending.</summary>
    [Fact]
    public async Task Open_WhilePaneOpen_UpdatesTheOneImage_NeverStacks()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);
        Task<bool> first = rig.OpenAsync(Three, 0);
        rig.Host.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.PaneSrc()));

        bool second = await rig.OpenAsync(Other, 0);

        Assert.False(second);
        Assert.Equal("/library-files/docs/x.png", rig.PaneSrc());
        Assert.Single(rig.Host.FindAll(".chat-image-pane"));
        Assert.Empty(rig.Host.FindAll(".chat-image-next"));
        Assert.False(first.IsCompleted);
    }

    /// <summary>A click on a picture the preview refuses (address "#") opens nothing and returns at once.</summary>
    [Fact]
    public async Task Open_RefusedPicture_OpensNothing()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);

        bool opened = await rig.OpenAsync([new ChatImage("#", "x")], 0);

        Assert.False(opened);
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
    }

    /// <summary>The pane's close button closes it, the open's task completes with true (so focus goes back to the tile), and the pane is gone.</summary>
    [Fact]
    public async Task CloseButton_ClosesThePane_AndCompletesTheOpen()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);
        Task<bool> open = rig.OpenAsync(Three, 0);
        rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));

        await rig.Host.Find(".chat-image-pane-close").ClickAsync();

        Assert.True(await open.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
    }

    /// <summary>Escape from the script closes the pane the same way.</summary>
    [Fact]
    public async Task EscapeKey_ClosesThePane()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);
        Task<bool> open = rig.OpenAsync(Three, 0);
        rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));

        await rig.KeyAsync("Escape");

        Assert.True(await open.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
    }

    /// <summary>Left and Right step the pane's picture and stop at the ends; another key does nothing.</summary>
    [Fact]
    public async Task ArrowKeys_StepThePane_AndStopAtTheEnds()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);
        _ = rig.OpenAsync(Three, 0);
        rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));

        await rig.KeyAsync("ArrowLeft");
        Assert.Equal("/library-files/docs/a.png", rig.PaneSrc());
        await rig.KeyAsync("ArrowRight");
        await rig.KeyAsync("ArrowRight");
        await rig.KeyAsync("ArrowRight");
        await rig.KeyAsync("Enter");

        rig.Host.WaitForAssertion(() => Assert.Equal("/library-files/docs/c.png", rig.PaneSrc()));
    }

    /// <summary>A key sent when no pane is open (the dialog has its own handler) does nothing.</summary>
    [Fact]
    public async Task Keys_WhenTheDialogIsOpen_AreIgnored()
    {
        await using Rig rig = await Rig.StartAsync(500, null);
        Task<bool> open = rig.OpenAsync(Three, 1);
        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/b.png", rig.DialogSrc()));

        await rig.KeyAsync("Escape");
        await rig.KeyAsync("ArrowRight");

        Assert.Equal("/library-files/docs/b.png", rig.DialogSrc());
        Assert.False(open.IsCompleted);
    }

    /// <summary>The pane's toggle moves the same picture and position to the dialog, and remembers Front in the browser.</summary>
    [Fact]
    public async Task ToggleInThePane_OpensTheDialogOnTheSameImage_AndStoresFront()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);
        _ = rig.OpenAsync(Three, 0);
        rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));
        await rig.KeyAsync("ArrowRight");
        await rig.KeyAsync("ArrowRight");

        await rig.Host.Find(".chat-image-pane .chat-image-toggle").ClickAsync();

        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/c.png", rig.DialogSrc()));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
        Assert.Equal("third — 3 of 3", rig.Provider.Find(".chat-image-dialog .chat-image-caption").TextContent.Trim());
        JSRuntimeInvocation stored = Assert.Single(rig.Ctx.Module(JsModule.Storage).Invocations["set"]);
        Assert.Equal([ChatImagePreviewHost.PreferenceKey, "front"], stored.Arguments);
    }

    /// <summary>The dialog's toggle moves the same picture and position to the pane, closes the dialog, and remembers Side.</summary>
    [Fact]
    public async Task ToggleInTheDialog_OpensThePaneOnTheSameImage_AndStoresSide()
    {
        await using Rig rig = await Rig.StartAsync(1500, "front");
        Task<bool> open = rig.OpenAsync(Three, 1);
        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/b.png", rig.DialogSrc()));
        await rig.Provider.InvokeAsync(() => rig.Provider.FindComponent<ChatImagePreviewDialog>().Instance.Step(1));

        await rig.Provider.Find(".chat-image-dialog .chat-image-toggle").ClickAsync();

        rig.Host.WaitForAssertion(() => Assert.Equal("/library-files/docs/c.png", rig.PaneSrc()));
        rig.Provider.WaitForAssertion(() => Assert.Empty(rig.Provider.FindAll(".chat-image-dialog")));
        Assert.False(open.IsCompleted);
        JSRuntimeInvocation stored = Assert.Single(rig.Ctx.Module(JsModule.Storage).Invocations["set"]);
        Assert.Equal([ChatImagePreviewHost.PreferenceKey, "side"], stored.Arguments);
    }

    /// <summary>The dialog's toggle is named "Show beside the chat", and disabled when the panel is too narrow, so there is nothing to press.</summary>
    [Fact]
    public async Task DialogToggle_IsDisabled_WhenThePanelIsTooNarrow()
    {
        await using Rig rig = await Rig.StartAsync(700, null);
        _ = rig.OpenAsync(Three, 0);
        rig.Provider.WaitForAssertion(() => Assert.NotEmpty(rig.Provider.FindAll(".chat-image-dialog .chat-image-toggle")));

        AngleSharp.Dom.IElement toggle = rig.Provider.Find(".chat-image-dialog .chat-image-toggle");

        Assert.Equal("Show beside the chat", toggle.GetAttribute("aria-label"));
        Assert.True(toggle.HasAttribute("disabled"));
    }

    /// <summary>
    /// A pane that is open when the panel narrows closes quietly (owner decision, spec I18): no dialog pops over the Human, the open's task
    /// completes with false so no focus is moved, and a later click opens normally.
    /// </summary>
    [Fact]
    public async Task Shrinking_ClosesThePaneQuietly_NoDialog()
    {
        await using Rig rig = await Rig.StartAsync(1500, null);
        Task<bool> open = rig.OpenAsync(Three, 0);
        rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));

        await rig.WidthAsync(700);

        Assert.False(await open.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
        Assert.Empty(rig.Provider.FindAll(".chat-image-dialog"));
        _ = rig.OpenAsync(Three, 1);
        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/b.png", rig.DialogSrc()));
    }

    /// <summary>Widening never reopens or moves anything by itself: a dialog that is open stays the dialog, whatever the stored choice.</summary>
    [Fact]
    public async Task Widening_LeavesAnOpenDialogWhereItIs()
    {
        await using Rig rig = await Rig.StartAsync(700, null);
        Task<bool> open = rig.OpenAsync(Three, 0);
        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.DialogSrc()));
        await rig.Provider.InvokeAsync(() => rig.Provider.FindComponent<ChatImagePreviewDialog>().Instance.Step(1));

        await rig.WidthAsync(1500);
        await rig.WidthAsync(700);

        Assert.Equal("/library-files/docs/b.png", rig.DialogSrc());
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
        Assert.False(open.IsCompleted);
    }

    /// <summary>The dialog's toggle follows the panel's width while the dialog stays open: enabled when it fits, disabled when it does not.</summary>
    [Fact]
    public async Task DialogToggle_FollowsTheWidth_WhileOpen()
    {
        await using Rig rig = await Rig.StartAsync(700, "front");
        _ = rig.OpenAsync(Three, 0);
        rig.Provider.WaitForAssertion(() => Assert.True(rig.Provider.Find(".chat-image-dialog .chat-image-toggle").HasAttribute("disabled")));

        await rig.WidthAsync(1500);
        rig.Provider.WaitForAssertion(() => Assert.False(rig.Provider.Find(".chat-image-dialog .chat-image-toggle").HasAttribute("disabled")));

        await rig.WidthAsync(700);
        rig.Provider.WaitForAssertion(() => Assert.True(rig.Provider.Find(".chat-image-dialog .chat-image-toggle").HasAttribute("disabled")));
    }

    /// <summary>A width change between the open and the dialog's first render still ends with exactly one presentation: the dialog.</summary>
    [Fact]
    public async Task WidthChange_BeforeTheDialogRenders_EndsWithOneDialog()
    {
        await using Rig rig = await Rig.StartAsync(700, null);

        Task<bool> open = rig.Host.InvokeAsync(async () =>
        {
            Task<bool> started = rig.Host.Instance.OpenAsync(Three, 0);
            await rig.Host.Instance.OnPanelWidth(1500);
            return await started;
        });

        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.DialogSrc()));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
        Assert.Single(rig.Provider.FindAll(".chat-image-dialog"));
        Assert.False(open.IsCompleted);
    }

    /// <summary>Toggling pane, dialog, pane, dialog quickly never leaves two dialogs, and the last dialog's toggle still works (no late continuation orphans it).</summary>
    [Fact]
    public async Task ToggleBackAndForth_NeverStacksOrOrphansADialog()
    {
        await using Rig rig = await Rig.StartAsync(1500, "front");
        _ = rig.OpenAsync(Three, 0);
        rig.Provider.WaitForAssertion(() => Assert.NotEmpty(rig.Provider.FindAll(".chat-image-dialog .chat-image-toggle")));

        for (int round = 0; round < 3; round++)
        {
            await rig.Provider.Find(".chat-image-dialog .chat-image-toggle").ClickAsync();
            rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));
            await rig.Host.Find(".chat-image-pane .chat-image-toggle").ClickAsync();
            rig.Provider.WaitForAssertion(() => Assert.Single(rig.Provider.FindAll(".chat-image-dialog")));
        }

        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
        await rig.Provider.Find(".chat-image-dialog .chat-image-toggle").ClickAsync();
        rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));
        rig.Provider.WaitForAssertion(() => Assert.Empty(rig.Provider.FindAll(".chat-image-dialog")));
    }

    /// <summary>A step in the dialog, a toggle both ways and a step in the pane never re-render the chat column (the Transcript and the Composer).</summary>
    [Fact]
    public async Task StepsAndToggles_DoNotRerenderTheChatColumn()
    {
        await using MudBunitContext ctx = new();
        ctx.Module(JsModule.Storage).Setup<string?>("get", ChatImagePreviewHost.PreferenceKey).SetResult("front");
        IRenderedComponent<MudDialogProvider> provider = ctx.Render<MudDialogProvider>();
        RenderCounter counter = new();
        List<int> marker = [];
        IRenderedComponent<ChatImagePreviewHost> host = ctx.Render<ChatImagePreviewHost>(parameters => parameters.AddChildContent<RenderProbe>(probe => probe
            .Add(p => p.Marker, marker)
            .Add(p => p.Counter, counter)));
        await host.InvokeAsync(() => host.Instance.OnPanelWidth(1500));
        _ = host.InvokeAsync(() => host.Instance.OpenAsync(Three, 0));
        provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".chat-image-dialog .chat-image-toggle")));
        int before = counter.Renders;

        await provider.InvokeAsync(() => provider.Find(".chat-image-next").ClickAsync());
        await provider.InvokeAsync(() => provider.FindComponent<ChatImagePreviewDialog>().Instance.Step(1));
        await provider.Find(".chat-image-dialog .chat-image-toggle").ClickAsync();
        host.WaitForAssertion(() => Assert.NotEmpty(host.FindAll(".chat-image-pane")));
        await host.Find(".chat-image-pane .chat-image-previous").ClickAsync();
        await host.InvokeAsync(() => host.Instance.OnPaneKey("ArrowLeft"));
        await host.Find(".chat-image-pane .chat-image-toggle").ClickAsync();
        provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".chat-image-dialog")));

        Assert.Equal(before, counter.Renders);
    }

    /// <summary>Switching the Room (a new RoomId) closes the open preview without remounting the chat column.</summary>
    [Fact]
    public async Task RoomChange_ClosesThePreview_KeepingTheChildrenMounted()
    {
        await using MudBunitContext ctx = new();
        IRenderedComponent<MudDialogProvider> provider = ctx.Render<MudDialogProvider>();
        RenderCounter counter = new();
        IRenderedComponent<ChatImagePreviewHost> host = ctx.Render<ChatImagePreviewHost>(parameters => parameters
            .Add(p => p.RoomId, "room-a")
            .AddChildContent<RenderProbe>(probe => probe.Add(p => p.Marker, []).Add(p => p.Counter, counter)));
        await host.InvokeAsync(() => host.Instance.OnPanelWidth(1500));
        Task<bool> open = host.InvokeAsync(() => host.Instance.OpenAsync(Three, 0));
        host.WaitForAssertion(() => Assert.NotEmpty(host.FindAll(".chat-image-pane")));

        host.Render(parameters => parameters
            .Add(p => p.RoomId, "room-b")
            .AddChildContent<RenderProbe>(probe => probe.Add(p => p.Marker, []).Add(p => p.Counter, counter)));

        Assert.False(await open.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(host.FindAll(".chat-image-pane"));
        Assert.Empty(provider.FindAll(".chat-image-dialog"));
        Assert.Equal(1, counter.Mounts);
    }

    /// <summary>Counts how often a probe was mounted and rendered.</summary>
    private sealed class RenderCounter
    {
        public int Renders { get; set; }

        public int Mounts { get; set; }
    }

    /// <summary>A stand-in for the Transcript: a reference-typed parameter forces a re-render whenever the host re-renders its content, so the counter shows it.</summary>
    private sealed class RenderProbe : ComponentBase
    {
        [Parameter]
        public List<int> Marker { get; set; } = [];

        [Parameter]
        public RenderCounter Counter { get; set; } = new();

        protected override void OnInitialized() => this.Counter.Mounts++;

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            this.Counter.Renders++;
            builder.AddContent(0, "probe");
        }
    }

    /// <summary>With the stored choice Front, widening leaves the dialog where it is.</summary>
    [Fact]
    public async Task Widening_StaysInFront_WithPreferenceFront()
    {
        await using Rig rig = await Rig.StartAsync(700, "front");
        _ = rig.OpenAsync(Three, 0);
        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.DialogSrc()));

        await rig.WidthAsync(1500);

        Assert.Equal("/library-files/docs/a.png", rig.DialogSrc());
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
    }

    /// <summary>Closing the dialog by its own close button ends the preview and completes the open with true.</summary>
    [Fact]
    public async Task ClosingTheDialog_EndsThePreview()
    {
        await using Rig rig = await Rig.StartAsync(700, null);
        Task<bool> open = rig.OpenAsync(Three, 0);
        rig.Provider.WaitForAssertion(() => Assert.Equal("/library-files/docs/a.png", rig.DialogSrc()));

        await rig.Provider.Find(".chat-image-dialog .mud-button-close").ClickAsync();

        Assert.True(await open.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(rig.Host.FindAll(".chat-image-pane"));
    }

    /// <summary>The host reports the stored choice's key on first render and watches the panel through the script, and unwatches it on disposal.</summary>
    [Fact]
    public async Task Host_WatchesThePanel_AndUnwatchesOnDisposal()
    {
        Rig rig = await Rig.StartAsync(null, null);
        rig.Ctx.Module(JsModule.ChatImagePreview).VerifyInvoke("watch");

        await rig.Host.InvokeAsync(() => rig.Host.Instance.DisposeAsync().AsTask());

        rig.Ctx.Module(JsModule.ChatImagePreview).VerifyInvoke("unwatch");
        await rig.DisposeAsync();
    }

    /// <summary>Leaving the Room (the host is disposed) with a pane open completes the open with false, so nothing tries to focus a tile that is gone.</summary>
    [Fact]
    public async Task Disposal_WithAPaneOpen_CompletesTheOpenWithFalse()
    {
        Rig rig = await Rig.StartAsync(1500, null);
        Task<bool> open = rig.OpenAsync(Three, 0);
        rig.Host.WaitForAssertion(() => Assert.NotEmpty(rig.Host.FindAll(".chat-image-pane")));

        await rig.Host.InvokeAsync(() => rig.Host.Instance.DisposeAsync().AsTask());

        Assert.False(await open.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        await rig.DisposeAsync();
    }
}
