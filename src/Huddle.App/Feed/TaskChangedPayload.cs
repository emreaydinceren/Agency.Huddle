namespace Agency.Huddle.App.Feed;

/// <summary>An Agent or Helper changed a Task the Human follows (<c>feed: true</c>).</summary>
/// <param name="Id">The Task id.</param>
/// <param name="Title">The Task title after the change.</param>
/// <param name="Team">The Task's Team, or <see langword="null"/> when it has none.</param>
/// <param name="Summary">The timeline line Huddle wrote for the change.</param>
internal sealed record TaskChangedPayload(string Id, string Title, string? Team, string Summary) : FeedPayload;
