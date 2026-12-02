namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>One run of text in a line of the guide: plain words, or a command drawn as inline code.</summary>
/// <param name="Text">The words or the command.</param>
/// <param name="IsCommand">True when <paramref name="Text"/> is a command to type.</param>
internal sealed record GuideSegment(string Text, bool IsCommand = false);
