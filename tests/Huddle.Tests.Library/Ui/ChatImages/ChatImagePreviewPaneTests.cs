using Agency.Huddle.App.Components;
using Agency.Huddle.App.Components.Shared;
using Bunit;

namespace Agency.Huddle.Tests.Ui.ChatImages;

/// <summary>The preview pane beside the chat (ChatImages spec 6.7): the picture, the caption, the step buttons, the toggle and the close button.</summary>
public sealed class ChatImagePreviewPaneTests
{
    private static readonly ChatImage[] Three =
    [
        new("/library-files/docs/a.png", "first"),
        new("/library-files/docs/b.png", "second"),
        new("/library-files/docs/c.png", "third"),
    ];

    /// <summary>Renders the pane on <paramref name="images"/> at <paramref name="index"/> and records what it raises.</summary>
    private static Task<IRenderedComponent<ChatImagePreviewPane>> Render(MudBunitContext ctx, IReadOnlyList<ChatImage> images, int index, List<string> raised) =>
        Task.FromResult(ctx.Render<ChatImagePreviewPane>(parameters => parameters
            .Add(pane => pane.Images, images)
            .Add(pane => pane.Index, index)
            .Add(pane => pane.OnIndexChanged, newIndex => raised.Add($"index:{newIndex}"))
            .Add(pane => pane.OnToggle, () => raised.Add("toggle"))
            .Add(pane => pane.OnClose, () => raised.Add("close"))));

    /// <summary>The pane shows the picture with its alt text and "alt - n of N" under it.</summary>
    [Fact]
    public async Task Renders_ThePicture_WithItsCaption()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, Three, 1, []);

        AngleSharp.Dom.IElement image = cut.Find(".chat-image-preview-image");
        Assert.Equal("/library-files/docs/b.png", image.GetAttribute("src"));
        Assert.Equal("second", image.GetAttribute("alt"));
        Assert.Equal("second — 2 of 3", cut.Find(".chat-image-caption").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll("aside.chat-image-pane"));
    }

    /// <summary>A lone picture gets no step buttons and a caption of its alt text only.</summary>
    [Fact]
    public async Task SinglePicture_HasNoStepButtons()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, [Three[0]], 0, []);

        Assert.Empty(cut.FindAll(".chat-image-previous"));
        Assert.Empty(cut.FindAll(".chat-image-next"));
        Assert.Equal("first", cut.Find(".chat-image-caption").TextContent.Trim());
    }

    /// <summary>Previous is disabled at the first picture and Next at the last (D-5, no wrap).</summary>
    [Fact]
    public async Task StepButtons_AreDisabledAtTheEnds()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<ChatImagePreviewPane> first = await ChatImagePreviewPaneTests.Render(ctx, Three, 0, []);
        Assert.True(first.Find(".chat-image-previous").HasAttribute("disabled"));
        Assert.False(first.Find(".chat-image-next").HasAttribute("disabled"));

        IRenderedComponent<ChatImagePreviewPane> last = await ChatImagePreviewPaneTests.Render(ctx, Three, 2, []);
        Assert.False(last.Find(".chat-image-previous").HasAttribute("disabled"));
        Assert.True(last.Find(".chat-image-next").HasAttribute("disabled"));
    }

    /// <summary>Pressing Next raises the new position and Previous the one before; the pane keeps no position of its own.</summary>
    [Fact]
    public async Task StepButtons_RaiseTheNewIndex()
    {
        await using MudBunitContext ctx = new();
        List<string> raised = [];
        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, Three, 1, raised);

        await cut.Find(".chat-image-next").ClickAsync();
        await cut.Find(".chat-image-previous").ClickAsync();

        Assert.Equal(["index:2", "index:0"], raised);
        Assert.Equal("second — 2 of 3", cut.Find(".chat-image-caption").TextContent.Trim());
    }

    /// <summary>The toggle is named for where it takes the preview, and raises the toggle callback.</summary>
    [Fact]
    public async Task Toggle_SaysShowInFront_AndRaisesOnToggle()
    {
        await using MudBunitContext ctx = new();
        List<string> raised = [];
        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, Three, 1, raised);

        AngleSharp.Dom.IElement toggle = cut.Find(".chat-image-toggle");
        Assert.Equal("Show in front", toggle.GetAttribute("aria-label"));
        await toggle.ClickAsync();

        Assert.Equal(["toggle"], raised);
    }

    /// <summary>The close button is named, and raises the close callback.</summary>
    [Fact]
    public async Task Close_RaisesOnClose()
    {
        await using MudBunitContext ctx = new();
        List<string> raised = [];
        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, Three, 0, raised);

        AngleSharp.Dom.IElement close = cut.Find(".chat-image-pane-close");
        Assert.Equal("Close image preview", close.GetAttribute("aria-label"));
        await close.ClickAsync();

        Assert.Equal(["close"], raised);
    }

    /// <summary>A picture that fails to load is replaced by its alt text in the muted missing style.</summary>
    [Fact]
    public async Task FailedPicture_ShowsTheAltTextPlaceholder()
    {
        await using MudBunitContext ctx = new();
        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, Three, 1, []);

        cut.Find(".chat-image-preview-image").TriggerEvent("onerror", new Microsoft.AspNetCore.Components.Web.ErrorEventArgs());

        Assert.Empty(cut.FindAll(".chat-image-preview-image"));
        Assert.Equal("second", cut.Find(".chat-image-missing").TextContent.Trim());
    }

    /// <summary>A picture that failed stays replaced by its placeholder when the Human steps away and back, so the broken address is not requested again.</summary>
    [Fact]
    public async Task FailedPicture_StaysFailed_AfterSteppingAwayAndBack()
    {
        await using MudBunitContext ctx = new();
        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, Three, 0, []);
        cut.Find(".chat-image-preview-image").TriggerEvent("onerror", new Microsoft.AspNetCore.Components.Web.ErrorEventArgs());

        cut.Render(parameters => parameters.Add(pane => pane.Images, Three).Add(pane => pane.Index, 1));
        cut.Find(".chat-image-preview-image").TriggerEvent("onerror", new Microsoft.AspNetCore.Components.Web.ErrorEventArgs());
        cut.Render(parameters => parameters.Add(pane => pane.Images, Three).Add(pane => pane.Index, 2));
        cut.Render(parameters => parameters.Add(pane => pane.Images, Three).Add(pane => pane.Index, 0));

        Assert.Empty(cut.FindAll(".chat-image-preview-image"));
        Assert.Equal("first", cut.Find(".chat-image-missing").TextContent.Trim());
    }

    /// <summary>The pane is a landmark named "Image preview" that can take focus, so a step to an end can park focus on it.</summary>
    [Fact]
    public async Task Pane_IsANamedFocusableLandmark()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<ChatImagePreviewPane> cut = await ChatImagePreviewPaneTests.Render(ctx, Three, 0, []);

        AngleSharp.Dom.IElement pane = cut.Find("aside.chat-image-pane");
        Assert.Equal("Image preview", pane.GetAttribute("aria-label"));
        Assert.Equal("-1", pane.GetAttribute("tabindex"));
    }
}
