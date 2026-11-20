namespace Agency.Huddle.App.Components.Shared;

/// <summary>
/// Which of a Message's pictures the preview shows, and where it can go next (ChatImages spec 6.4, D-5). Immutable: stepping returns a
/// new model, and stops at the ends rather than wrapping.
/// </summary>
internal sealed class ChatImagePreviewModel
{
    /// <summary>Creates the model for <paramref name="images"/>, showing the one at <paramref name="index"/>, held inside the list.</summary>
    /// <param name="images">The Message's pictures, in order; at least one.</param>
    /// <param name="index">The picture to show first; a value outside the list is moved to the nearest end.</param>
    public ChatImagePreviewModel(IReadOnlyList<ChatImage> images, int index)
    {
        ArgumentNullException.ThrowIfNull(images);
        ArgumentOutOfRangeException.ThrowIfZero(images.Count);

        this.Images = images;
        this.Index = Math.Clamp(index, 0, images.Count - 1);
    }

    /// <summary>Gets the Message's pictures, in order.</summary>
    public IReadOnlyList<ChatImage> Images { get; }

    /// <summary>Gets the zero-based position of the picture shown.</summary>
    public int Index { get; }

    /// <summary>Gets the picture shown.</summary>
    public ChatImage Current => this.Images[this.Index];

    /// <summary>Gets a value indicating whether there is more than one picture, which is when the step buttons are drawn.</summary>
    public bool HasSeveral => this.Images.Count > 1;

    /// <summary>Gets a value indicating whether a picture comes before this one.</summary>
    public bool CanPrevious => this.Index > 0;

    /// <summary>Gets a value indicating whether a picture comes after this one.</summary>
    public bool CanNext => this.Index < this.Images.Count - 1;

    /// <summary>
    /// Gets the caption: the alt text, then "n of N" when there is more than one picture. An empty alt text is dropped, and a lone
    /// picture with none has no caption at all.
    /// </summary>
    public string Caption
    {
        get
        {
            string alt = this.Current.Alt.Trim();
            if (!this.HasSeveral)
            {
                return alt;
            }

            string position = $"{this.Index + 1} of {this.Images.Count}";
            return alt.Length == 0 ? position : $"{alt} — {position}";
        }
    }

    /// <summary>Steps to the next picture, or returns this model at the last one.</summary>
    /// <returns>The model one picture on.</returns>
    public ChatImagePreviewModel Next() => this.CanNext ? new ChatImagePreviewModel(this.Images, this.Index + 1) : this;

    /// <summary>Steps to the previous picture, or returns this model at the first one.</summary>
    /// <returns>The model one picture back.</returns>
    public ChatImagePreviewModel Previous() => this.CanPrevious ? new ChatImagePreviewModel(this.Images, this.Index - 1) : this;
}
