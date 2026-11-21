using Agency.Huddle.App.Components.Shared;

namespace Agency.Huddle.Tests.Ui.ChatImages;

/// <summary>Where the chat image preview is drawn, from the chat panel's measured width and the Human's stored choice (ChatImages spec 6.7, D-14, D-15).</summary>
public sealed class ChatImagePreviewPlacementTests
{
    /// <summary>A wide panel with no stored choice defaults to the pane beside the chat.</summary>
    [Fact]
    public void Decide_WidePanel_NoPreference_IsSide()
    {
        Assert.Equal(ChatImagePreviewMode.Side, ChatImagePreviewPlacement.Decide(1500, null));
    }

    /// <summary>A wide panel keeps the dialog when the Human chose it.</summary>
    [Fact]
    public void Decide_WidePanel_PreferenceFront_IsFront()
    {
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(1500, ChatImagePreviewMode.Front));
    }

    /// <summary>A panel too narrow for the pane falls back to the dialog even when the Human chose the pane.</summary>
    [Fact]
    public void Decide_NarrowPanel_PreferenceSide_IsFront()
    {
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(700, ChatImagePreviewMode.Side));
    }

    /// <summary>A narrow panel with no stored choice is the dialog.</summary>
    [Fact]
    public void Decide_NarrowPanel_NoPreference_IsFront()
    {
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(700, null));
    }

    /// <summary>The same stored choice returns the pane once the panel widens again: a narrow moment never changes it.</summary>
    [Fact]
    public void Decide_WideningAgain_ReturnsToSide_OnlyWithPreferenceSide()
    {
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(700, ChatImagePreviewMode.Side));
        Assert.Equal(ChatImagePreviewMode.Side, ChatImagePreviewPlacement.Decide(1300, ChatImagePreviewMode.Side));
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(700, ChatImagePreviewMode.Front));
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(1300, ChatImagePreviewMode.Front));
    }

    /// <summary>Before the panel has been measured there is no room to assume: the dialog.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("side")]
    [InlineData("front")]
    public void Decide_NotMeasured_IsFront(string? stored)
    {
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(null, ChatImagePreviewPlacement.ParsePreference(stored)));
    }

    /// <summary>The boundary is the Messages' 480 plus the pane's 380: 860 fits and one pixel less does not.</summary>
    [Theory]
    [InlineData(860, true)]
    [InlineData(860.5, true)]
    [InlineData(859.9, false)]
    [InlineData(859, false)]
    [InlineData(0, false)]
    public void SideFits_ExactBoundary(double width, bool expected)
    {
        Assert.Equal(expected, ChatImagePreviewPlacement.SideFits(width));
        Assert.Equal(expected ? ChatImagePreviewMode.Side : ChatImagePreviewMode.Front, ChatImagePreviewPlacement.Decide(width, null));
    }

    /// <summary>The thresholds are the ones the spec names.</summary>
    [Fact]
    public void Thresholds_AreTheSpecifiedOnes()
    {
        Assert.Equal(480, ChatImagePreviewPlacement.MinMessagesWidth);
        Assert.Equal(380, ChatImagePreviewPlacement.MinPaneWidth);
        Assert.Equal(860, ChatImagePreviewPlacement.MinPanelWidth);
    }

    /// <summary>A stored choice reads back as it was written, and anything else reads as no choice.</summary>
    [Theory]
    [InlineData("side", "Side")]
    [InlineData("front", "Front")]
    [InlineData("", null)]
    [InlineData("Side", null)]
    [InlineData("pane", null)]
    [InlineData(null, null)]
    public void ParsePreference_ReadsOnlyWhatFormatWrites(string? stored, string? expected)
    {
        Assert.Equal(expected, ChatImagePreviewPlacement.ParsePreference(stored)?.ToString());
    }

    /// <summary>Format and ParsePreference are inverses.</summary>
    [Fact]
    public void Format_RoundTrips()
    {
        Assert.Equal(ChatImagePreviewMode.Side, ChatImagePreviewPlacement.ParsePreference(ChatImagePreviewPlacement.Format(ChatImagePreviewMode.Side)));
        Assert.Equal(ChatImagePreviewMode.Front, ChatImagePreviewPlacement.ParsePreference(ChatImagePreviewPlacement.Format(ChatImagePreviewMode.Front)));
    }
}
