namespace Agency.Huddle.App.DocHistory;

/// <summary>One source an Agent cited for a change, shown as a link under the entry in the History.</summary>
/// <param name="Label">What the link says: one line, at most 80 characters.</param>
/// <param name="Url">An absolute <c>http</c> or <c>https</c> address, or the <c>/library</c> page address of a Library document.</param>
public sealed record DocHistorySource(string Label, string Url);
