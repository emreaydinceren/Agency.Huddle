namespace Agency.Huddle.App.Library;

/// <summary>The pixel size of an image file, read from its header.</summary>
/// <param name="Width">The width in pixels; always positive.</param>
/// <param name="Height">The height in pixels; always positive.</param>
public sealed record ImageSize(int Width, int Height);
