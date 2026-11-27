using Agency.Huddle.App.DocHistory;

namespace Agency.Huddle.App.Feed;

/// <summary>An Agent or Helper changed a note the Human follows (<c>feed: true</c>).</summary>
/// <param name="Path">The note's absolute path.</param>
/// <param name="RootName">The Library root's name.</param>
/// <param name="RelativePath">The path under the root.</param>
/// <param name="Kind">The kind of change.</param>
/// <param name="Summary">The change's one-line summary.</param>
/// <param name="Sources">Where the Agent learned it: at most five, each safe to link.</param>
internal sealed record NoteChangedPayload(string Path, string RootName, string RelativePath, string Kind, string Summary, IReadOnlyList<DocHistorySource> Sources) : FeedPayload;
