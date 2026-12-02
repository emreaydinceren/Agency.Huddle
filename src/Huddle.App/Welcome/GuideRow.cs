namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>One row of the Welcome page's "Open it again" group: a leading icon, a short title and a one-line second line.</summary>
/// <param name="Id">The row's id; it names the row's hook class, <c>welcome-item-{Id}</c>.</param>
/// <param name="Icon">The row's outlined icon (an SVG path from MudBlazor's <c>Icons.Material.Outlined</c>).</param>
/// <param name="Title">The row's title.</param>
/// <param name="Text">The second line: plain words and commands.</param>
/// <param name="CopyText">The command a small button copies, or <see langword="null"/> for a row with nothing to copy.</param>
internal sealed record GuideRow(string Id, string Icon, string Title, IReadOnlyList<GuideSegment> Text, string? CopyText = null);
