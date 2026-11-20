namespace Agency.Huddle.App.Components.Shared;

/// <summary>
/// Decides whether the chat image preview is drawn beside the chat or in front of it (ChatImages spec 6.7, D-14, D-15). Pure: it takes the
/// measured width of the chat panel and the Human's stored choice and nothing else, so every rule is a plain unit test.
/// </summary>
internal static class ChatImagePreviewPlacement
{
    /// <summary>The width the Messages and the Composer keep when the pane is open.</summary>
    internal const double MinMessagesWidth = 480;

    /// <summary>The width the pane needs to be worth opening.</summary>
    internal const double MinPaneWidth = 380;

    /// <summary>The panel width from which Side fits: the Messages' minimum plus the pane's.</summary>
    internal const double MinPanelWidth = MinMessagesWidth + MinPaneWidth;

    /// <summary>Whether a panel <paramref name="panelWidth"/> wide has room for the pane beside the Messages.</summary>
    /// <param name="panelWidth">The measured width of the chat panel in CSS pixels, or <see langword="null"/> before it was measured.</param>
    /// <returns><see langword="true"/> when the panel is at least <see cref="MinPanelWidth"/> wide.</returns>
    internal static bool SideFits(double? panelWidth) => panelWidth is { } width && width >= MinPanelWidth;

    /// <summary>
    /// Chooses the presentation. A panel that is too narrow, or not measured yet, is always Front; otherwise the Human's stored choice
    /// wins, and with none the default is Side. The stored choice is never changed by a narrow panel, so a wide one returns to it.
    /// </summary>
    /// <param name="panelWidth">The measured width of the chat panel in CSS pixels, or <see langword="null"/> before it was measured.</param>
    /// <param name="preference">The Human's last toggle in this browser, or <see langword="null"/> when they never chose.</param>
    /// <returns>Where the preview is drawn now.</returns>
    internal static ChatImagePreviewMode Decide(double? panelWidth, ChatImagePreviewMode? preference)
    {
        if (!ChatImagePreviewPlacement.SideFits(panelWidth))
        {
            return ChatImagePreviewMode.Front;
        }

        return preference ?? ChatImagePreviewMode.Side;
    }

    /// <summary>Reads a stored choice back.</summary>
    /// <param name="stored">The text <see cref="Format"/> wrote, or <see langword="null"/> when nothing is stored.</param>
    /// <returns>The choice, or <see langword="null"/> for nothing stored or text that is not one of the two.</returns>
    internal static ChatImagePreviewMode? ParsePreference(string? stored) => stored switch
    {
        "side" => ChatImagePreviewMode.Side,
        "front" => ChatImagePreviewMode.Front,
        _ => null,
    };

    /// <summary>Writes a choice for storage.</summary>
    /// <param name="mode">The choice.</param>
    /// <returns><c>side</c> or <c>front</c>.</returns>
    internal static string Format(ChatImagePreviewMode mode) => mode == ChatImagePreviewMode.Side ? "side" : "front";
}
