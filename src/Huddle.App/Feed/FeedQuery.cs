namespace Agency.Huddle.App.Feed;

/// <summary>One page of the Feed, newest first. Keyset by id, so live inserts never shift a page.</summary>
/// <param name="BeforeId">Only items with a lower id, or <see langword="null"/> for the first page.</param>
/// <param name="Limit">The most items to return.</param>
/// <param name="Agent">Only items by this actor (case-insensitive), or <see langword="null"/>.</param>
/// <param name="Team">Only items about this Team (case-insensitive), or <see langword="null"/>.</param>
/// <param name="Category">The segment to list.</param>
/// <param name="ExcludeDismissed">Whether items the Human dismissed are left out, before the limit is applied. Every list sets it but the Feed Tab's Needs you, where a dismissed ask keeps waiting.</param>
/// <param name="Scopes">Only items stored under one of these scope keys, or <see langword="null"/> for every scope. An empty list matches nothing.</param>
internal sealed record FeedQuery(long? BeforeId, int Limit, string? Agent, string? Team, FeedCategory Category = FeedCategory.All, bool ExcludeDismissed = false, IReadOnlyList<string>? Scopes = null);
