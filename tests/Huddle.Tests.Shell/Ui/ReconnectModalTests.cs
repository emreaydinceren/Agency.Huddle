using Bunit;
using Agency.Huddle.App.Components.Layout;

namespace Agency.Huddle.Tests.Ui;

/// <summary>
/// Renders <see cref="ReconnectModal"/>, the dialog the browser shows when the circuit drops, and pins the words of the state a
/// person sees when the server cannot be reached at all (the stylesheet tests pin which paragraph shows in which state).
/// </summary>
public sealed class ReconnectModalTests
{
    private static string Words(AngleSharp.Dom.IElement element) =>
        string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>When the server is gone and cannot be reached, the dialog says Huddle is not running and where to start it, not the framework's "Failed to rejoin".</summary>
    [Fact]
    public async Task FailedState_TellsThePersonHuddleIsNotRunning_AndHowToStartIt()
    {
        await using BunitContext ctx = new();

        IRenderedComponent<ReconnectModal> cut = ctx.Render<ReconnectModal>();

        AngleSharp.Dom.IElement paragraph = cut.Find("p.components-reconnect-failed-visible");
        string failed = Words(paragraph);
        Assert.Equal("Huddle isn't running", Words(paragraph.QuerySelector("strong") ?? paragraph));
        Assert.Equal(
            "Open Agency Huddle from the Start menu (Windows) or the Applications folder (Mac), then reload this page.",
            string.Join(' ', (paragraph.LastChild?.TextContent ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        Assert.DoesNotContain("Failed to rejoin", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("please", failed, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The Retry button stays in the failed state, with the id Blazor's own script binds it by.</summary>
    [Fact]
    public async Task FailedState_KeepsTheRetryButton_BoundByItsId()
    {
        await using BunitContext ctx = new();

        IRenderedComponent<ReconnectModal> cut = ctx.Render<ReconnectModal>();

        AngleSharp.Dom.IElement retry = cut.Find("button#components-reconnect-button.components-reconnect-failed-visible");
        Assert.Equal("Retry", retry.TextContent.Trim());
    }
}
