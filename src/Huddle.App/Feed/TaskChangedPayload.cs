namespace Agency.Huddle.App.Feed;

/// <summary>An Agent or Helper changed a Task the Human follows (<c>feed: true</c>).</summary>
/// <param name="Id">The Task id.</param>
/// <param name="Title">The Task title after the change.</param>
/// <param name="Team">The Task's Team, or <see langword="null"/> when it has none.</param>
/// <param name="Summary">The timeline line Huddle wrote for the change.</param>
/// <param name="Sentence">
/// A plain sentence about the change without the actor's Name, such as <c>added the tag onboarding</c>; the card puts the Name in front.
/// <see langword="null"/> on an item stored before the sentence existed, which the card shows by <paramref name="Summary"/> instead.
/// </param>
internal sealed record TaskChangedPayload(string Id, string Title, string? Team, string Summary, string? Sentence = null) : FeedPayload;
