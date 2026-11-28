namespace Agency.Huddle.App.Feed;

/// <summary>An Agent or Helper commented on a Task the Human follows (<c>feed: true</c>).</summary>
/// <param name="Id">The Task id.</param>
/// <param name="Title">The Task title.</param>
/// <param name="Team">The Task's Team, or <see langword="null"/> when it has none.</param>
/// <param name="FirstLine">The first line of the comment, trimmed and cut at 200 characters.</param>
internal sealed record TaskCommentedPayload(string Id, string Title, string? Team, string FirstLine) : FeedPayload;
