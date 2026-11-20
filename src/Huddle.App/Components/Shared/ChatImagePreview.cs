using MudBlazor;

namespace Agency.Huddle.App.Components.Shared;

/// <summary>
/// Opens <see cref="ChatImagePreviewDialog"/> for the pictures of one Message (ChatImages spec 6.4). The script that catches the click
/// hands over the thumbnails' own <c>src</c> values, so this only keeps the ones that could be an image address the renderer writes: a
/// path on this server, or an http or https address. It never builds an address from Message text.
/// </summary>
internal static class ChatImagePreview
{
    /// <summary>
    /// Keeps the pictures the preview may show and finds the clicked one among them. A thumbnail whose <c>src</c> is <c>#</c> (an image the
    /// renderer refused), empty, protocol-relative or on another scheme is dropped.
    /// </summary>
    /// <param name="images">The Message's thumbnails, in order.</param>
    /// <param name="index">The position of the clicked thumbnail in <paramref name="images"/>.</param>
    /// <returns>The pictures to show and the clicked one's position among them; an empty list when the clicked thumbnail is not one of them.</returns>
    internal static (IReadOnlyList<ChatImage> Images, int Index) Prepare(IReadOnlyList<ChatImage> images, int index)
    {
        ArgumentNullException.ThrowIfNull(images);

        List<ChatImage> kept = [];
        int keptIndex = -1;
        for (int position = 0; position < images.Count; position++)
        {
            if (!ChatImagePreview.IsShowable(images[position].Src))
            {
                continue;
            }

            if (position == index)
            {
                keptIndex = kept.Count;
            }

            kept.Add(images[position]);
        }

        return keptIndex < 0 ? ([], 0) : (kept, keptIndex);
    }

    /// <summary>Opens the preview on one picture and returns when it closes.</summary>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="images">The Message's thumbnails, in order.</param>
    /// <param name="index">The position of the clicked thumbnail.</param>
    /// <returns><see langword="true"/> when a preview was shown; <see langword="false"/> when no picture could be shown.</returns>
    internal static async Task<bool> OpenAsync(IDialogService dialogs, IReadOnlyList<ChatImage> images, int index)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        (IReadOnlyList<ChatImage> showable, int showableIndex) = ChatImagePreview.Prepare(images, index);
        if (showable.Count == 0)
        {
            return false;
        }

        DialogParameters<ChatImagePreviewDialog> parameters = new()
        {
            { dialog => dialog.Images, showable },
            { dialog => dialog.Index, showableIndex },
        };
        IDialogReference reference = await dialogs.ShowAsync<ChatImagePreviewDialog>("Image", parameters, ChatImagePreviewDialog.Options);
        _ = await reference.Result;
        return true;
    }

    /// <summary>
    /// Whether a thumbnail's <c>src</c> may be shown in the preview: a path on this server or an http or https address. Anything with a
    /// control character is refused, because a browser strips tabs and line feeds from an address, so <c>/&lt;tab&gt;/host</c> would
    /// read as the protocol-relative <c>//host</c> after the check below had let it by.
    /// </summary>
    /// <param name="src">The thumbnail's <c>src</c> attribute.</param>
    private static bool IsShowable(string src)
    {
        if (string.IsNullOrWhiteSpace(src) || string.Equals(src, "#", StringComparison.Ordinal) || src.Any(char.IsControl))
        {
            return false;
        }

        if (src.StartsWith('/'))
        {
            return !src.StartsWith("//", StringComparison.Ordinal) && !src.StartsWith("/\\", StringComparison.Ordinal);
        }

        return Uri.TryCreate(src, UriKind.Absolute, out Uri? uri)
            && (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) || string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal));
    }
}
