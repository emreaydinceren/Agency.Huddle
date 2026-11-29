namespace Agency.Huddle.App.Search;

/// <summary>A Library hit: a file or folder under one Library Root, with a snippet for a content match.</summary>
/// <param name="RootId">The root the hit is under.</param>
/// <param name="RootName">The root's display name.</param>
/// <param name="RelativePath">The path relative to the root.</param>
/// <param name="FolderPath">The folder part of <paramref name="RelativePath"/>.</param>
/// <param name="IsFolder">Whether the hit is a folder.</param>
/// <param name="Snippet">The matching line for a content match, or <see langword="null"/>.</param>
/// <param name="TeamName">The Team the hit belongs to, or <see langword="null"/>.</param>
/// <param name="Tier">How well the hit matched.</param>
/// <param name="AgentFolder">
/// The Agent whose own folder holds the hit (<c>Agents/&lt;Name&gt;/…</c>, under whichever root reached it), or
/// <see langword="null"/> when the hit is in no Agent's folder. The Agent <c>search</c> tool uses it to tell the Chief of Staff
/// whose view a hit is.
/// </param>
public sealed record LibraryHit(string RootId, string RootName, string RelativePath, string FolderPath, bool IsFolder, string? Snippet, string? TeamName, MatchTier Tier, string? AgentFolder = null)
    : SearchHit(RelativePath[(RelativePath.LastIndexOf('/') + 1)..], TeamName, false, Tier);
