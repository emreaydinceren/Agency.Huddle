namespace Agency.Huddle.App.Components;

/// <summary>
/// One picture of a Message as the preview needs it: the <c>src</c> the renderer already wrote on the thumbnail (trusted, never
/// rebuilt from the Message text) and its alt text. Public because it is a parameter of <c>ChatImagePreviewDialog</c> and the
/// argument of a script callback; in <c>Agency.Huddle.App.Components</c>, like <see cref="AdapterModelEffortChoice"/>, because a
/// public type in a namespace ending <c>Shared</c> fails CA1716.
/// </summary>
/// <param name="Src">The thumbnail's <c>src</c>.</param>
/// <param name="Alt">The alt text, empty when the Message gave none.</param>
public sealed record ChatImage(string Src, string Alt);
