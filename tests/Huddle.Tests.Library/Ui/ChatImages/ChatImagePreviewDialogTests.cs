using Agency.Huddle.App.Components;
using Agency.Huddle.App.Components.Shared;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Agency.Huddle.Tests.Ui.ChatImages;

/// <summary>The chat image preview dialog (ChatImages spec 6.4): the picture, the caption, and the step buttons that only a Message with several pictures gets.</summary>
public sealed class ChatImagePreviewDialogTests
{
    private static readonly ChatImage[] Three =
    [
        new("/library-files/docs/a.png", "first"),
        new("/library-files/docs/b.png", "second"),
        new("/library-files/docs/c.png", "third"),
    ];

    /// <summary>Shows the dialog on <paramref name="images"/> at <paramref name="index"/> and waits until it is on screen.</summary>
    private static async Task<IRenderedComponent<MudDialogProvider>> ShowAsync(MudBunitContext ctx, IReadOnlyList<ChatImage> images, int index)
    {
        IRenderedComponent<MudDialogProvider> provider = ctx.Render<MudDialogProvider>();
        IDialogService dialogs = ctx.Services.GetRequiredService<IDialogService>();
        DialogParameters<ChatImagePreviewDialog> parameters = new()
        {
            { dialog => dialog.Images, images },
            { dialog => dialog.Index, index },
        };
        _ = await provider.InvokeAsync(() => dialogs.ShowAsync<ChatImagePreviewDialog>("Image", parameters, ChatImagePreviewDialog.Options));
        provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".chat-image-preview-image")));
        return provider;
    }

    /// <summary>The dialog shows the clicked picture's address and alt text, and the caption names its place among the Message's pictures.</summary>
    [Fact]
    public async Task Opens_OnTheClickedImage_WithItsCaption()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<MudDialogProvider> provider = await ShowAsync(ctx, Three, 1);

        AngleSharp.Dom.IElement image = provider.Find(".chat-image-preview-image");
        Assert.Equal("/library-files/docs/b.png", image.GetAttribute("src"));
        Assert.Equal("second", image.GetAttribute("alt"));
        Assert.Equal("second — 2 of 3", provider.Find(".chat-image-caption").TextContent.Trim());
    }

    /// <summary>A Message with one picture gets no previous or next button.</summary>
    [Fact]
    public async Task SingleImage_HasNoStepButtons()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<MudDialogProvider> provider = await ShowAsync(ctx, [Three[0]], 0);

        Assert.Empty(provider.FindAll(".chat-image-previous"));
        Assert.Empty(provider.FindAll(".chat-image-next"));
        Assert.Equal("first", provider.Find(".chat-image-caption").TextContent.Trim());
    }

    /// <summary>At the first picture Previous is disabled and Next is not; at the last it is the reverse (D-5, no wrap).</summary>
    [Fact]
    public async Task StepButtons_AreDisabledAtTheEnds()
    {
        await using MudBunitContext ctx = new();
        IRenderedComponent<MudDialogProvider> provider = await ShowAsync(ctx, Three, 0);

        Assert.True(provider.Find(".chat-image-previous").HasAttribute("disabled"));
        Assert.False(provider.Find(".chat-image-next").HasAttribute("disabled"));

        await provider.InvokeAsync(() => provider.Find(".chat-image-next").ClickAsync());
        await provider.InvokeAsync(() => provider.Find(".chat-image-next").ClickAsync());

        Assert.Equal("/library-files/docs/c.png", provider.Find(".chat-image-preview-image").GetAttribute("src"));
        Assert.False(provider.Find(".chat-image-previous").HasAttribute("disabled"));
        Assert.True(provider.Find(".chat-image-next").HasAttribute("disabled"));
    }

    /// <summary>Pressing Next shows the next picture and moves the caption to it.</summary>
    [Fact]
    public async Task Next_ShowsTheFollowingImage()
    {
        await using MudBunitContext ctx = new();
        IRenderedComponent<MudDialogProvider> provider = await ShowAsync(ctx, Three, 0);

        await provider.InvokeAsync(() => provider.Find(".chat-image-next").ClickAsync());

        Assert.Equal("/library-files/docs/b.png", provider.Find(".chat-image-preview-image").GetAttribute("src"));
        Assert.Equal("second — 2 of 3", provider.Find(".chat-image-caption").TextContent.Trim());
    }

    /// <summary>The script's arrow-key callback steps (1 on, -1 back), and a step past an end or an unknown direction changes nothing.</summary>
    [Fact]
    public async Task Step_FromTheArrowKeys_MovesThroughTheImages_AndStopsAtTheEnds()
    {
        await using MudBunitContext ctx = new();
        IRenderedComponent<MudDialogProvider> provider = await ShowAsync(ctx, Three, 0);
        ChatImagePreviewDialog dialog = provider.FindComponent<ChatImagePreviewDialog>().Instance;

        await provider.InvokeAsync(() => dialog.Step(-1));
        Assert.Equal("first — 1 of 3", provider.Find(".chat-image-caption").TextContent.Trim());

        await provider.InvokeAsync(() => dialog.Step(1));
        await provider.InvokeAsync(() => dialog.Step(1));
        await provider.InvokeAsync(() => dialog.Step(1));
        await provider.InvokeAsync(() => dialog.Step(7));

        Assert.Equal("third — 3 of 3", provider.Find(".chat-image-caption").TextContent.Trim());
    }

    /// <summary>The dialog attaches the arrow-key listener once it has rendered, and removes it when it closes.</summary>
    [Fact]
    public async Task ArrowKeyListener_IsAttachedWhileOpen_AndRemovedOnClose()
    {
        await using MudBunitContext ctx = new();
        ctx.Module(JsModule.ChatImagePreview).SetupVoid("attach", _ => true);
        ctx.Module(JsModule.ChatImagePreview).SetupVoid("detach", _ => true);
        IRenderedComponent<MudDialogProvider> provider = ctx.Render<MudDialogProvider>();
        IDialogService dialogs = ctx.Services.GetRequiredService<IDialogService>();
        DialogParameters<ChatImagePreviewDialog> parameters = new()
        {
            { dialog => dialog.Images, Three },
            { dialog => dialog.Index, 0 },
        };
        IDialogReference reference = await provider.InvokeAsync(() => dialogs.ShowAsync<ChatImagePreviewDialog>("Image", parameters, ChatImagePreviewDialog.Options));
        provider.WaitForAssertion(() => Assert.Single(ctx.Module(JsModule.ChatImagePreview).Invocations["attach"]));

        await provider.InvokeAsync(() => reference.Close());

        provider.WaitForAssertion(() => Assert.Single(ctx.Module(JsModule.ChatImagePreview).Invocations["detach"]));
        // The dialog detaches with the token it attached with, so a late detach cannot remove a newer dialog's handler (F9).
        string attachToken = Assert.IsType<string>(Assert.Single(ctx.Module(JsModule.ChatImagePreview).Invocations["attach"]).Arguments[1]);
        Assert.Equal(attachToken, Assert.Single(ctx.Module(JsModule.ChatImagePreview).Invocations["detach"]).Arguments[0]);
    }

    /// <summary>Shows the dialog with the host's callbacks wired, as <c>ChatImagePreviewHost</c> does.</summary>
    private static async Task<IRenderedComponent<MudDialogProvider>> ShowWithToggleAsync(MudBunitContext ctx, Func<bool>? canShowBeside, List<string> raised)
    {
        IRenderedComponent<MudDialogProvider> provider = ctx.Render<MudDialogProvider>();
        IDialogService dialogs = ctx.Services.GetRequiredService<IDialogService>();
        DialogParameters<ChatImagePreviewDialog> parameters = new()
        {
            { dialog => dialog.Images, Three },
            { dialog => dialog.Index, 0 },
            { dialog => dialog.OnToggle, EventCallback.Factory.Create(ctx, () => raised.Add("toggle")) },
            { dialog => dialog.OnStepped, EventCallback.Factory.Create<int>(ctx, index => raised.Add($"step:{index}")) },
            { dialog => dialog.CanShowBesideNow, canShowBeside },
        };
        _ = await provider.InvokeAsync(() => dialogs.ShowAsync<ChatImagePreviewDialog>("Image", parameters, ChatImagePreviewDialog.Options));
        provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".chat-image-preview-image")));
        return provider;
    }

    /// <summary>A dialog opened with no toggle callback (outside a host) draws no toggle button.</summary>
    [Fact]
    public async Task WithoutAToggleCallback_HasNoToggle()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<MudDialogProvider> provider = await ShowAsync(ctx, Three, 0);

        Assert.Empty(provider.FindAll(".chat-image-toggle"));
    }

    /// <summary>The toggle is named "Show beside the chat", enabled when the panel has room, and raises the callback when pressed.</summary>
    [Fact]
    public async Task Toggle_WhenThereIsRoom_IsEnabled_AndRaisesOnToggle()
    {
        await using MudBunitContext ctx = new();
        List<string> raised = [];
        IRenderedComponent<MudDialogProvider> provider = await ShowWithToggleAsync(ctx, () => true, raised);

        AngleSharp.Dom.IElement toggle = provider.Find(".chat-image-toggle");
        Assert.Equal("Show beside the chat", toggle.GetAttribute("aria-label"));
        Assert.False(toggle.HasAttribute("disabled"));
        await toggle.ClickAsync();

        Assert.Equal(["toggle"], raised);
    }

    /// <summary>With no room beside the chat, or no answer from the host, the toggle is disabled rather than hidden.</summary>
    [Fact]
    public async Task Toggle_WhenThereIsNoRoom_IsDisabled()
    {
        await using MudBunitContext ctx = new();
        IRenderedComponent<MudDialogProvider> noRoom = await ShowWithToggleAsync(ctx, () => false, []);
        Assert.True(noRoom.Find(".chat-image-toggle").HasAttribute("disabled"));

        await using MudBunitContext other = new();
        IRenderedComponent<MudDialogProvider> unknown = await ShowWithToggleAsync(other, null, []);
        Assert.True(unknown.Find(".chat-image-toggle").HasAttribute("disabled"));
    }

    /// <summary>Every step, by button or by key, tells the host the new position so it can carry it to the pane.</summary>
    [Fact]
    public async Task Steps_RaiseOnStepped_WithTheNewIndex()
    {
        await using MudBunitContext ctx = new();
        List<string> raised = [];
        IRenderedComponent<MudDialogProvider> provider = await ShowWithToggleAsync(ctx, () => true, raised);

        await provider.InvokeAsync(() => provider.Find(".chat-image-next").ClickAsync());
        await provider.InvokeAsync(() => provider.FindComponent<ChatImagePreviewDialog>().Instance.Step(1));

        Assert.Equal(["step:1", "step:2"], raised);
    }

    /// <summary>A lone picture with no alt text has no caption to draw, and the dialog is still named by its title.</summary>
    [Fact]
    public async Task LoneImageWithoutAlt_HasNoCaption_AndKeepsItsTitle()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<MudDialogProvider> provider = await ShowAsync(ctx, [new ChatImage("/library-files/docs/a.png", string.Empty)], 0);

        Assert.Empty(provider.FindAll(".chat-image-caption"));
        Assert.Equal("Image", provider.Find(".mud-dialog-title").TextContent.Trim());
    }
}
