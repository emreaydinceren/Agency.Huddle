using Agency.Huddle.App.Components;
using Agency.Huddle.App.Components.Shared;

namespace Agency.Huddle.Tests.Ui.ChatImages;

/// <summary>What the chat image preview shows and where it can step (ChatImages spec 6.4, D-5): the model, and the filter that decides which thumbnails reach it.</summary>
public sealed class ChatImagePreviewModelTests
{
    private static readonly ChatImage[] Three =
    [
        new("/library-files/docs/a.png", "first"),
        new("/library-files/docs/b.png", "second"),
        new("/library-files/docs/c.png", "third"),
    ];

    /// <summary>The caption is the alt text, a dash and "n of N", counting from one.</summary>
    [Fact]
    public void Caption_SeveralImages_IsAltThenPosition()
    {
        ChatImagePreviewModel model = new(Three, 1);

        Assert.Equal("second — 2 of 3", model.Caption);
    }

    /// <summary>An empty alt text is dropped from the caption rather than leaving a dash with nothing before it.</summary>
    [Fact]
    public void Caption_SeveralImagesEmptyAlt_IsPositionOnly()
    {
        ChatImagePreviewModel model = new([new ChatImage("/library-files/docs/a.png", string.Empty), new ChatImage("/library-files/docs/b.png", "  ")], 0);

        Assert.Equal("1 of 2", model.Caption);
    }

    /// <summary>A lone picture has no position to report: its caption is its alt text, and empty when it has none.</summary>
    [Fact]
    public void Caption_SingleImage_IsAltOnly()
    {
        Assert.Equal("shot", new ChatImagePreviewModel([new ChatImage("/library-files/docs/a.png", "shot")], 0).Caption);
        Assert.Equal(string.Empty, new ChatImagePreviewModel([new ChatImage("/library-files/docs/a.png", string.Empty)], 0).Caption);
    }

    /// <summary>The step buttons are for two or more pictures only.</summary>
    [Fact]
    public void HasSeveral_IsTrueOnlyForTwoOrMore()
    {
        Assert.False(new ChatImagePreviewModel([Three[0]], 0).HasSeveral);
        Assert.True(new ChatImagePreviewModel([Three[0], Three[1]], 0).HasSeveral);
    }

    /// <summary>At the first picture there is a next but no previous; at the last it is the reverse; in the middle there are both.</summary>
    [Fact]
    public void CanPreviousAndCanNext_FollowThePosition()
    {
        ChatImagePreviewModel first = new(Three, 0);
        ChatImagePreviewModel middle = new(Three, 1);
        ChatImagePreviewModel last = new(Three, 2);

        Assert.Equal([false, true], [first.CanPrevious, first.CanNext]);
        Assert.Equal([true, true], [middle.CanPrevious, middle.CanNext]);
        Assert.Equal([true, false], [last.CanPrevious, last.CanNext]);
    }

    /// <summary>Next moves one picture on, and at the last picture stays there rather than wrapping to the first (D-5).</summary>
    [Fact]
    public void Next_StopsAtTheLastImage()
    {
        ChatImagePreviewModel model = new(Three, 1);

        ChatImagePreviewModel last = model.Next();
        ChatImagePreviewModel stillLast = last.Next();

        Assert.Equal(2, last.Index);
        Assert.Equal(2, stillLast.Index);
        Assert.Equal("third", stillLast.Current.Alt);
    }

    /// <summary>Previous moves one picture back, and at the first picture stays there rather than wrapping to the last (D-5).</summary>
    [Fact]
    public void Previous_StopsAtTheFirstImage()
    {
        ChatImagePreviewModel model = new(Three, 1);

        ChatImagePreviewModel first = model.Previous();
        ChatImagePreviewModel stillFirst = first.Previous();

        Assert.Equal(0, first.Index);
        Assert.Equal(0, stillFirst.Index);
        Assert.Equal("first", stillFirst.Current.Alt);
    }

    /// <summary>A position outside the list is held at the nearest end, so a stale index cannot throw.</summary>
    [Fact]
    public void Constructor_IndexOutsideTheList_IsClamped()
    {
        Assert.Equal(2, new ChatImagePreviewModel(Three, 9).Index);
        Assert.Equal(0, new ChatImagePreviewModel(Three, -4).Index);
    }

    /// <summary>A model with nothing to show is refused.</summary>
    [Fact]
    public void Constructor_NoImages_Throws()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ChatImagePreviewModel([], 0));
    }

    /// <summary>The thumbnails' own addresses pass, and the clicked picture keeps its place among them.</summary>
    [Fact]
    public void Prepare_KeepsLibraryAndRemoteAddresses_AndTheClickedIndex()
    {
        ChatImage[] images =
        [
            new("/library-files/docs/a.png", "a"),
            new("https://example.test/b.png", "b"),
            new("http://example.test/c.png", "c"),
        ];

        (IReadOnlyList<ChatImage> kept, int index) = ChatImagePreview.Prepare(images, 1);

        Assert.Equal(images, kept);
        Assert.Equal(1, index);
    }

    /// <summary>A refused thumbnail (<c>#</c>) and an address on any other scheme or host-relative form is dropped, and the index follows the clicked picture.</summary>
    [Fact]
    public void Prepare_DropsUnshowableAddresses_AndMovesTheIndex()
    {
        ChatImage[] images =
        [
            new("#", "refused"),
            new("javascript:alert(1)", "script"),
            new("//evil.test/x.png", "protocol-relative"),
            new("data:image/png;base64,AAAA", "data"),
            new("/library-files/docs/a.png", "kept one"),
            new("/library-files/docs/b.png", "kept two"),
        ];

        (IReadOnlyList<ChatImage> kept, int index) = ChatImagePreview.Prepare(images, 5);

        Assert.Equal(["kept one", "kept two"], kept.Select(image => image.Alt));
        Assert.Equal(1, index);
    }

    /// <summary>An address carrying a tab, line feed or other control character is dropped: a browser strips them, so <c>/&lt;tab&gt;/host</c> would become protocol-relative (F9).</summary>
    /// <param name="src">The thumbnail's address.</param>
    [Theory]
    [InlineData("/\t/evil.test/x.png")]
    [InlineData("/\n/evil.test/x.png")]
    [InlineData("/\r/evil.test/x.png")]
    [InlineData("/library-files/docs/a\u0000.png")]
    [InlineData("https://example.test/\ta.png")]
    public void Prepare_ControlCharacterInAddress_IsDropped(string src)
    {
        (IReadOnlyList<ChatImage> kept, _) = ChatImagePreview.Prepare([new(src, "x")], 0);

        Assert.Empty(kept);
    }

    /// <summary>A click on a thumbnail that is itself refused opens nothing.</summary>
    [Fact]
    public void Prepare_ClickedImageRefused_ReturnsNoImages()
    {
        ChatImage[] images = [new("#", "refused"), new("/library-files/docs/a.png", "a")];

        (IReadOnlyList<ChatImage> kept, _) = ChatImagePreview.Prepare(images, 0);

        Assert.Empty(kept);
    }
}
