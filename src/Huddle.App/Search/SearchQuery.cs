namespace Agency.Huddle.App.Search;

/// <summary>One search as every provider receives it (spec §7.1).</summary>
/// <param name="Text">The phrase, with any prefix already removed and trimmed. Empty means browse.</param>
/// <param name="Filter">The active filter.</param>
/// <param name="OpenTeam">The Team of the focused Tab, or null (spec §7.4).</param>
/// <param name="Scope">Active or Archived.</param>
/// <param name="MaxHits">The per-group cap for this view.</param>
/// <param name="Purpose">Why the search runs; <see cref="SearchPurpose.Box"/> unless the Composer's picker asked (D-4).</param>
/// <param name="RoomIds">
/// The only Rooms the Rooms provider may search, or <see langword="null"/> for every Room. The Agent <c>search</c> tool sets it
/// so a Transcript outside the caller's scope is never read; the Human's box and the picker leave it null.
/// </param>
/// <param name="CallerAgent">
/// The Agent the search runs for, or <see langword="null"/>. When set, the Library provider leaves out every other Agent's own
/// folder during the walk, so one Agent's memory and working files never reach another Agent's context. The Agent <c>search</c>
/// tool sets it for every Agent but the Chief of Staff; the Human's box and the picker leave it null.
/// </param>
public sealed record SearchQuery(string Text, SearchFilter Filter, string? OpenTeam, SearchScope Scope, int MaxHits, SearchPurpose Purpose = SearchPurpose.Box, IReadOnlySet<string>? RoomIds = null, string? CallerAgent = null);
