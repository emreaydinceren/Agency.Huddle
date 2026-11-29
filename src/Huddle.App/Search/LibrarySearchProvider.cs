using Microsoft.Extensions.Options;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Tasks;

namespace Agency.Huddle.App.Search;

/// <summary>
/// The Library group's provider (Global Search spec §8.3 and §8.6): walks every visible Library Root
/// concurrently through <c>LibraryFileService.SearchTextAsync</c>, and leaves out Persona and
/// Task files, which the Agents and Tasks groups list instead. Under the Reference purpose (D-8, D-29) it
/// matches file names only, opens no file, and drops folders and paths that contain a backtick.
/// </summary>
/// <remarks>
/// The Library has no archived side, and a disabled Library returns nothing at once. Hits are not
/// ranked or capped across roots here; the orchestrator does that.
/// </remarks>
internal sealed class LibrarySearchProvider(
    LibraryRootStore roots,
    LibraryPathResolver resolver,
    LibraryFileService files,
    IOptions<TeamOptions> options,
    Func<LibraryRoot, CancellationToken, Task>? beforeRootForTests = null,
    WikiLinkIndex? wikiLinks = null) : ISearchProvider
{
    private readonly LibraryRootStore roots = roots;
    private readonly LibraryPathResolver resolver = resolver;
    private readonly LibraryFileService files = files;
    private readonly IOptions<TeamOptions> options = options;
    private readonly Func<LibraryRoot, CancellationToken, Task>? beforeRootForTests = beforeRootForTests;
    private readonly WikiLinkIndex? wikiLinks = wikiLinks;

    /// <summary>The group this provider fills.</summary>
    public SearchFilter Group => SearchFilter.Library;

    /// <summary>Always <see langword="true"/>: every search walks the Library from disk.</summary>
    public bool IsExpensive => true;

    /// <summary>Searches every visible Library Root, at most <c>Team:Search:LibraryParallelism</c> at a time.</summary>
    /// <param name="query">The search as the orchestrator received it.</param>
    /// <param name="ct">Cancels the search when a newer keystroke or a filter change supersedes it.</param>
    /// <returns>The Library hits from every visible root, unranked.</returns>
    public async Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        bool reference = query.Purpose == SearchPurpose.Reference;
        string phrase = query.Text.Trim();
        if (query.Scope == SearchScope.Archived || !this.options.Value.Library.Enabled || phrase.Length == 0 || (reference && phrase.Length < SearchLimits.MinChars))
        {
            return SearchResult.Empty;
        }

        string teamsRoot = Path.GetFullPath(Path.Combine(this.options.Value.DataDir, this.options.Value.Teams.Dir));
        AgentFolders agentFolders = new(
            this.roots.Roots.FirstOrDefault(static root => root.Kind == LibraryRootKind.Agents)?.FullPath,
            this.roots.Roots.FirstOrDefault(static root => root.Kind == LibraryRootKind.MemoryBackups)?.FullPath);
        Predicate<LibraryEntry> isExcluded = Exclusion(teamsRoot, agentFolders, query.CallerAgent, reference);
        List<LibraryRoot> visible = [.. this.roots.VisibleRoots.Where(static root => root.Kind is not (LibraryRootKind.MemoryBackups or LibraryRootKind.UserGuide))];
        LibraryTextSearchResult?[] perRoot = new LibraryTextSearchResult?[visible.Count];
        ParallelOptions parallel = new()
        {
            MaxDegreeOfParallelism = this.options.Value.Search.EffectiveLibraryParallelism,
            CancellationToken = ct,
        };

        await Parallel.ForEachAsync(Enumerable.Range(0, visible.Count), parallel, async (index, token) =>
        {
            LibraryRoot root = visible[index];
            if (this.beforeRootForTests is { } hook)
            {
                await hook(root, token).ConfigureAwait(false);
            }

            if (!this.resolver.TryResolve(root.Id, string.Empty, out LibraryPath? scope, out _))
            {
                return;
            }

            perRoot[index] = await this.files.SearchTextAsync(scope, query.Text, query.MaxHits, this.options.Value.Search, isExcluded, !reference, token).ConfigureAwait(false);
        }).ConfigureAwait(false);

        // Merge in root order, never in completion order, so equal-ranked hits keep one order from run to run (§7.4).
        List<LibraryHit> hits = [];
        bool truncated = false;
        for (int index = 0; index < perRoot.Length; index++)
        {
            if (perRoot[index] is { } found)
            {
                truncated |= found.Truncated;
                hits.AddRange(found.Hits.Select(hit => ToHit(visible[index], hit, agentFolders)));
            }
        }

        if (this.wikiLinks is { } aliasIndex)
        {
            truncated |= await this.AddAliasHitsAsync(aliasIndex, visible, query, hits, new AliasPaths(teamsRoot, agentFolders), ct).ConfigureAwait(false);
        }

        return new SearchResult([.. hits], truncated);
    }

    /// <summary>
    /// Adds the notes found by an alias (front matter properties spec D-7), as a note is found by its file name. A note already listed keeps one hit,
    /// the better ranked of the two; the hit shows the file name with the alias that matched beside it. Alias hits count toward the cap of their root, and the index is built off the search
    /// thread and stops when <paramref name="ct"/> is cancelled.
    /// </summary>
    /// <param name="index">The link index that holds each note's aliases.</param>
    /// <param name="visible">The roots searched.</param>
    /// <param name="query">The search; its phrase, purpose and cap apply.</param>
    /// <param name="hits">The hits so far; updated in place.</param>
    /// <param name="paths">The full path of the Teams root, and where Agents' own folders sit.</param>
    /// <param name="ct">Cancels the search.</param>
    /// <returns><see langword="true"/> when an alias hit was dropped because its root was at the cap.</returns>
    private async Task<bool> AddAliasHitsAsync(WikiLinkIndex index, List<LibraryRoot> visible, SearchQuery query, List<LibraryHit> hits, AliasPaths paths, CancellationToken ct)
    {
        string phrase = query.Text.Trim();
        bool reference = query.Purpose == SearchPurpose.Reference;
        bool truncated = false;
        foreach (LibraryRoot root in visible)
        {
            IReadOnlyList<(string NotePath, string Alias)> found = await Task.Run(() => index.NotesByAlias(root.Id, phrase, ct), ct).ConfigureAwait(false);
            int inRoot = hits.Count(hit => string.Equals(hit.RootId, root.Id, StringComparison.Ordinal));
            foreach ((string notePath, string alias) in found)
            {
                MatchTier? tier = SearchMatch.Tier(alias, phrase);
                if (tier is not { } matchTier
                    || !this.resolver.TryResolve(root.Id, notePath, out LibraryPath? note, out _)
                    || IsExcludedPath(note, isFolder: false, paths.Teams)
                    || IsOtherAgentsFolder(note.FullPath, paths.Agents, query.CallerAgent)
                    || (reference && note.FullPath.Contains('`')))
                {
                    continue;
                }

                LibraryHit hit = HitFor(root, notePath, isFolder: false, string.Concat("Alias: ", alias), matchTier, paths.Agents.OwnerOf(note.FullPath));
                int listed = hits.FindIndex(existing => string.Equals(existing.RootId, root.Id, StringComparison.Ordinal) && string.Equals(existing.RelativePath, notePath, StringComparison.Ordinal));
                if (listed < 0 && inRoot >= query.MaxHits)
                {
                    truncated = true;
                }
                else if (listed < 0)
                {
                    hits.Add(hit);
                    inRoot++;
                }
                else if (matchTier < hits[listed].Tier)
                {
                    hits[listed] = hit;
                }
            }
        }

        return truncated;
    }

    /// <summary>
    /// The entries the walk never makes a hit. Under Reference a folder or a backtick path is excluded during the walk, so it never
    /// uses up the hit cap before a file can; another Agent's own folder is excluded the same way for an Agent's search, so its
    /// files are never opened.
    /// </summary>
    /// <param name="teamsRoot">The full path of the Teams root.</param>
    /// <param name="agentFolders">Where Agents' own folders sit.</param>
    /// <param name="caller">The Agent the search runs for, or <see langword="null"/>.</param>
    /// <param name="reference">Whether the search runs under the Reference purpose.</param>
    /// <returns>The predicate.</returns>
    private static Predicate<LibraryEntry> Exclusion(string teamsRoot, AgentFolders agentFolders, string? caller, bool reference) =>
        entry => IsExcluded(entry, teamsRoot)
            || (reference && !IsReferenceable(entry))
            || IsOtherAgentsFolder(entry.Path.FullPath, agentFolders, caller);

    /// <summary>
    /// Whether an entry may be a Reference hit (D-8): a file, not a folder, whose full path has no backtick, since a
    /// backtick would break the code span the reference is written in.
    /// </summary>
    /// <param name="entry">The entry the walk matched.</param>
    /// <returns><see langword="true"/> when the entry may be referenced.</returns>
    private static bool IsReferenceable(LibraryEntry entry) => !entry.IsFolder && !entry.Path.FullPath.Contains('`');

    /// <summary>
    /// Whether an entry is never a Library hit (OP-10, §8.6): an Agent's definition file, or a Task file
    /// under the Teams root. Tested on the full path, so a pinned root that contains the data directory is covered too.
    /// </summary>
    /// <param name="entry">The entry the walk visited.</param>
    /// <param name="teamsRoot">The full path of the Teams root.</param>
    /// <returns><see langword="true"/> when the entry must not be a hit.</returns>
    private static bool IsExcluded(LibraryEntry entry, string teamsRoot) => IsExcludedPath(entry.Path, entry.IsFolder, teamsRoot);

    /// <summary>The rule of <see cref="IsExcluded"/> for a path that was not walked, such as a note found by its alias.</summary>
    /// <param name="path">The path to test.</param>
    /// <param name="isFolder">Whether the path is a folder.</param>
    /// <param name="teamsRoot">The full path of the Teams root.</param>
    private static bool IsExcludedPath(LibraryPath path, bool isFolder, string teamsRoot) =>
        path.Role == LibraryNodeRole.AgentDefinition
        || (!isFolder && TaskLayout.TryMap(teamsRoot, path.FullPath, out _, out _));

    /// <summary>
    /// Whether an Agent's search must leave <paramref name="fullPath"/> out: it is inside the own folder of an Agent other than
    /// <paramref name="caller"/>, or Memory Tidy's copy of one. Nothing is left out when there is no caller (the Human, or the Chief of Staff).
    /// </summary>
    /// <param name="fullPath">The full path of a walked entry.</param>
    /// <param name="agentFolders">Where Agents' own folders sit.</param>
    /// <param name="caller">The Agent the search runs for, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the entry belongs to another Agent.</returns>
    private static bool IsOtherAgentsFolder(string fullPath, AgentFolders agentFolders, string? caller)
    {
        // Ignoring case on every OS: this refuses a path, and two Agents' names never differ by case alone.
        return caller is not null
            && agentFolders.OwnerOf(fullPath) is { } owner
            && !string.Equals(owner, caller, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Maps one walked entry to a Library hit, naming its Team when it sits under the Teams root (OP-4).</summary>
    /// <param name="root">The root the entry was found under.</param>
    /// <param name="hit">The walked entry, with its tier and snippet.</param>
    /// <param name="agentFolders">Where Agents' own folders sit.</param>
    /// <returns>The Library hit.</returns>
    private static LibraryHit ToHit(LibraryRoot root, LibraryTextHit hit, AgentFolders agentFolders)
    {
        return HitFor(root, hit.Entry.Path.RelativePath, hit.Entry.IsFolder, hit.Snippet, hit.Tier, agentFolders.OwnerOf(hit.Entry.Path.FullPath));
    }

    /// <summary>Builds a Library hit for a path in <paramref name="root"/>, naming its Team when it sits under the Teams root (OP-4).</summary>
    /// <param name="root">The root the path is in.</param>
    /// <param name="relative">The path relative to the root.</param>
    /// <param name="isFolder">Whether the path is a folder.</param>
    /// <param name="snippet">The snippet to show beside the name, or <see langword="null"/>.</param>
    /// <param name="tier">How well the hit matched.</param>
    /// <param name="agentFolder">The Agent whose own folder holds the path, or <see langword="null"/>.</param>
    private static LibraryHit HitFor(LibraryRoot root, string relative, bool isFolder, string? snippet, MatchTier tier, string? agentFolder)
    {
        int lastSlash = relative.LastIndexOf('/');
        string folder = lastSlash < 0 ? string.Empty : relative[..lastSlash];

        string? team = null;
        if (root.Kind == LibraryRootKind.Teams && (lastSlash >= 0 || isFolder))
        {
            int firstSlash = relative.IndexOf('/');
            team = firstSlash < 0 ? relative : relative[..firstSlash];
        }

        return new LibraryHit(root.Id, root.DisplayName, relative, folder, isFolder, snippet, team, tier, agentFolder);
    }

    /// <summary>The paths the alias pass tests a note against.</summary>
    /// <param name="Teams">The full path of the Teams root.</param>
    /// <param name="Agents">Where Agents' own folders sit.</param>
    private sealed record AliasPaths(string Teams, AgentFolders Agents);

    /// <summary>
    /// Where Agents' own folders sit: under the Agents root (<c>Agents/&lt;Name&gt;/…</c>), and in Memory Tidy's copies of their
    /// memory (<c>MemoryBackups/&lt;pass&gt;/Agents/&lt;Name&gt;/…</c>). Tested on the full path, so a pinned root that contains the
    /// data directory is covered too. Paths compare ignoring case on every OS, since this refuses a path.
    /// </summary>
    /// <param name="Agents">The full path of the Agents root, or <see langword="null"/> when there is none.</param>
    /// <param name="Backups">The full path of the Memory backups root, or <see langword="null"/> when there is none.</param>
    private sealed record AgentFolders(string? Agents, string? Backups)
    {
        private const string BackupAgentsFolder = "Agents";

        /// <summary>
        /// The Agent whose own folder, or Memory Tidy's copy of it, holds <paramref name="fullPath"/>, when the path is inside
        /// that folder rather than the folder itself.
        /// </summary>
        /// <param name="fullPath">The full path of an entry.</param>
        /// <returns>The Agent folder's name, or <see langword="null"/> when the path is in no Agent's folder.</returns>
        public string? OwnerOf(string fullPath)
        {
            if (Below(fullPath, this.Agents) is { } inAgents)
            {
                return FirstFolder(inAgents);
            }

            if (Below(fullPath, this.Backups) is not { } inBackups)
            {
                return null;
            }

            int pass = inBackups.IndexOf(Path.DirectorySeparatorChar);
            return pass > 0 && Below(inBackups[(pass + 1)..], BackupAgentsFolder) is { } inPass ? FirstFolder(inPass) : null;
        }

        /// <summary>The part of <paramref name="path"/> below <paramref name="folder"/>, or <see langword="null"/> when it is not below it.</summary>
        /// <param name="path">The path to test.</param>
        /// <param name="folder">The folder, or <see langword="null"/> for none.</param>
        private static string? Below(string path, string? folder)
        {
            if (folder is null)
            {
                return null;
            }

            string prefix = folder + Path.DirectorySeparatorChar;
            return path.Length > prefix.Length && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? path[prefix.Length..] : null;
        }

        /// <summary>The first folder of <paramref name="rest"/>, or <see langword="null"/> when nothing follows it.</summary>
        /// <param name="rest">A relative path.</param>
        private static string? FirstFolder(string rest)
        {
            int separator = rest.IndexOf(Path.DirectorySeparatorChar);
            return separator > 0 ? rest[..separator] : null;
        }
    }
}
