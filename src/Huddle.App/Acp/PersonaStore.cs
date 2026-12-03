using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Jobs;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Profile;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.App.Acp;

/// <summary>
/// A Persona is a markdown file whose body becomes a Claude agent's system prompt. Files live under
/// <see cref="AgentPaths.DefinitionsRoot"/>, optionally nested under Team sub-folders that are purely
/// organisational - <c>Teams/Business/coo.md</c> is exactly as much a Persona as <c>Teams/coo.md</c>,
/// and which sub-folder (if any) a file sits under plays no part in its identity or its Team
/// membership.
/// </summary>
/// <remarks>
/// <para>
/// A Persona's identity - <see cref="PersonaIdentity.Name"/>, <see cref="PersonaIdentity.Title"/>
/// and <see cref="PersonaIdentity.Alias"/>, all required, plus an optional
/// <see cref="PersonaIdentity.Teams"/> - comes entirely from its leading YAML frontmatter block,
/// read by <see cref="PersonaFrontmatter.TryReadIdentity(string, out PersonaIdentity?, out string)"/>
/// and assembled across every file by <see cref="PersonaIndex"/>. The filename a file happens to
/// have on disk is storage only: it plays no further part once the file exists, which is what lets
/// <see cref="Update"/> change a Persona's Name without renaming its file, and what makes moving a
/// file between Team sub-folders a complete no-op. A file with no frontmatter, a missing identity
/// field, or an identity that collides with another file's (see <see cref="PersonaIndex"/> for the
/// collision rules) does not become a Persona at all: it is invisible to <see cref="ListNames"/> and
/// <see cref="Get"/>, and shows up only in <see cref="RejectedFiles"/>, naming why - the read path
/// never throws for a bad file.
/// </para>
/// <para>
/// <see cref="PersonaFrontmatter.ComposeJobDescription"/> is a separate concern from identity and
/// stays unenforced: it reads whatever OTHER top-level frontmatter fields a file has to compose the
/// job description <c>mcp__team__list_agents</c> shows, valid identity or not.
/// </para>
/// <para>
/// A Persona's chosen <see cref="Persona.Model"/> and <see cref="Persona.Effort"/> live separately,
/// in <see cref="PersonaModelStore"/>'s and <see cref="PersonaEffortStore"/>'s SQLite tables, keyed
/// by the frontmatter Name - never the filename, and never anything else - because they are mutable
/// app state layered on top of the Persona, not Persona content itself. <see cref="Get"/> is where
/// the file and the two stored values are joined back into one <see cref="Persona"/>, and it is the
/// only place that join happens. A Persona name (front-matter Name, or the filename <see cref="Add"/>
/// writes to) is validated with the same rules as an Agent name, because bringing a Persona online
/// registers an Agent over the pipe.
/// </para>
/// </remarks>
internal sealed class PersonaStore : IDisposable, IMentionAliasSource, IConnectorToolGrants
{
    // Editors commonly fire several filesystem events per save (a temp-file write plus a rename,
    // or several partial writes), so raising PersonasChanged straight off FileSystemWatcher would
    // thrash every observer (the /agents page, PersonaSupervisor). Coalesce a burst of events
    // into one PersonasChanged per pause in activity.
    private const int WatcherDebounceMilliseconds = 500;

    // FileSystemWatcher buffers events in a fixed-size kernel window (8 KB by default) and the OS
    // drops events outright — no exception, no log, nothing — when it overflows; it raises the
    // Error event instead. A `git checkout` or a script touching a dozen Persona files at once is
    // enough to trigger it at the default size. 64 KB is cheap at this file count and makes an
    // overflow far rarer, though OnWatcherError below is the real backstop.
    private const int WatcherInternalBufferSize = 64 * 1024;

    // A definition file can be locked (an editor saving, antivirus, a rename's folder move) at the
    // exact instant the debounce timer fires. Skipping it would publish an index WITHOUT that
    // Persona and raise PersonaRemoved, cascading into an avatar/file-state/Room Session delete for
    // a Persona that never actually went away - so the debounced rebuild aborts instead and retries
    // on the same debounce interval, capped here so a permanently-locked file cannot retry forever.
    private const int MaxConsecutiveLockRetries = 10;

    private readonly AgentPaths agentPaths;
    private readonly PersonaModelStore models;
    private readonly PersonaEffortStore efforts;
    private readonly PersonaWorkModeStore workModes;
    private readonly PersonaConnectorsStore? connectors;
    private readonly PersonaBrowserStore? browser;
    private readonly IFeedPublisher? feed;
    private readonly ILogger<PersonaStore> logger;
    private readonly IHumanIdentity? human;
    private readonly Lock watchGate = new();

    // Serialises Add and Update end to end - exists-check through the synchronous index publish -
    // so a second writer can never validate against a snapshot the first writer's own write is
    // about to invalidate (Spec §14 D-14). Held ONLY across that span; the event raise that follows
    // (NotifyChanged) always runs after this lock is released - see that method's remarks for why.
    // A distinct lock from watchGate on purpose: watchGate guards the index SWAP itself (taken by
    // the watcher's debounce too), while writeGate guards the whole check-then-write-then-publish
    // sequence around a caller's own edit. The watcher's debounce rescan also takes writeGate (see
    // OnDebounceElapsed) so it can never publish the index in the middle of an Add or Update.
    // Nested only in one direction - writeGate, then watchGate, inside PublishFreshIndex and
    // OnDebounceElapsed - never the reverse; see PublishFreshIndex's remarks for the ordering proof.
    private readonly Lock writeGate = new();

    private readonly FileSystemWatcher watcher;
    private readonly Timer debounceTimer;
    private bool disposed;

    // The whole discovered state of the Teams directory, swapped in as one immutable reference under
    // watchGate. Readers never take the lock: a `volatile` field is all a single-writer-many-readers
    // publish of an immutable snapshot needs, and PersonaIndex never mutates once built.
    private volatile PersonaIndex index;

    // Computed alongside `index` by RebuildIndexFromDisk, and swapped in at the same three call
    // sites (the constructor, PublishFreshIndex and OnDebounceElapsed) - never on its own, so a
    // reader never sees warnings for a stale index or vice versa.
    private volatile IReadOnlyList<RejectedPersonaFile> folderWarnings = [];

    // Guarded by watchGate. Counts consecutive debounced rebuilds aborted by a locked file; reset
    // to 0 by a successful rebuild or by OnWatcherEvent scheduling a fresh debounce for a new
    // external change, so a permanently-locked file gives up after MaxConsecutiveLockRetries rather
    // than retrying forever, but a later, unrelated change gets its own full retry budget.
    private int consecutiveLockRetries;

    /// <summary>Scans the Teams directory and starts watching it for changes.</summary>
    /// <param name="agentPaths">Locates the Teams directory that this store scans and watches.</param>
    /// <param name="models">The SQLite-backed store for each Persona's chosen Model.</param>
    /// <param name="efforts">The SQLite-backed store for each Persona's chosen Effort.</param>
    /// <param name="workModes">The SQLite-backed store for each Persona's chosen Work Mode.</param>
    /// <param name="logger">Used to warn if the filesystem watcher reports a dropped-event buffer overflow.</param>
    /// <param name="human">The Human's live identity (rules.md); built by hand without one, no Agent Name is refused for matching it.</param>
    /// <param name="connectors">The SQLite-backed store of which Personas may use the account connectors; built by hand without one, every Persona reads as off and <see cref="SetConnectors"/> throws.</param>
    /// <param name="feed">Where a connectors or browser change is recorded for the Human; without one nothing is recorded.</param>
    /// <param name="browser">The SQLite-backed store of which Personas the Human switched the browser off for; built by hand without one, every Persona reads as on and <see cref="SetBrowser"/> throws.</param>
    public PersonaStore(
        AgentPaths agentPaths,
        PersonaModelStore models,
        PersonaEffortStore efforts,
        PersonaWorkModeStore workModes,
        ILogger<PersonaStore> logger,
        IHumanIdentity? human = null,
        PersonaConnectorsStore? connectors = null,
        IFeedPublisher? feed = null,
        PersonaBrowserStore? browser = null)
    {
        ArgumentNullException.ThrowIfNull(agentPaths);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(efforts);
        ArgumentNullException.ThrowIfNull(workModes);
        ArgumentNullException.ThrowIfNull(logger);

        this.agentPaths = agentPaths;
        this.models = models;
        this.efforts = efforts;
        this.workModes = workModes;
        this.logger = logger;
        this.human = human;
        this.connectors = connectors;
        this.browser = browser;
        this.feed = feed;

        // Created eagerly (rather than lazily on first Add) so the watcher below has a directory
        // to watch from the moment the app starts, even before any Persona has been added.
        Directory.CreateDirectory(this.Paths.DefinitionsRoot);

        // The initial scan never aborts: there is no previous index to protect from a stray
        // PersonaRemoved, so a locked file is simply treated as a rejected file (isInitialScan:
        // true never returns null - the `??` below is unreachable, kept only so the compiler can
        // prove `index` is assigned without a null-forgiving operator).
        var initialScan = this.RebuildIndexFromDisk(isInitialScan: true);
        (this.index, this.folderWarnings) = initialScan ?? (PersonaIndex.Build([]), []);

        this.debounceTimer = new Timer(this.OnDebounceElapsed, null, Timeout.Infinite, Timeout.Infinite);

        // Filter widened from "*.md" to "*" (see IsMarkdownFile in OnWatcherEvent, which restores
        // the narrowing): a directory rename - Teams/Business becoming Teams/BusinessOps - raises
        // a Renamed event whose Name is the directory itself, never matching "*.md", which would
        // otherwise drop the event and leave every Persona path nested under it stale.
        // IncludeSubdirectories = true is the headline fix of this phase: without it, a Persona
        // under a Team sub-folder is found once by the startup scan and then never reloads on
        // edit again - no error, no log, nothing, exactly the shape docs/engineering/traps.md warns
        // about. NotifyFilters.DirectoryName is what makes a directory rename raise an event at
        // all.
        this.watcher = new FileSystemWatcher(this.Paths.DefinitionsRoot, "*")
        {
            IncludeSubdirectories = true,
            InternalBufferSize = WatcherInternalBufferSize,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName,
        };
        this.watcher.Changed += this.OnWatcherEvent;
        this.watcher.Created += this.OnWatcherEvent;
        this.watcher.Deleted += this.OnWatcherEvent;
        this.watcher.Renamed += this.OnWatcherEvent;
        this.watcher.Error += this.OnWatcherError;
        this.watcher.EnableRaisingEvents = true;
    }

    /// <summary>
    /// Raised exactly once per write operation - <see cref="Add"/>, <see cref="Update"/> and
    /// <see cref="Remove"/> each raise it once themselves after refreshing the index, and the
    /// filesystem watcher's debounce raises it once per settled burst of external changes. Never
    /// raised while the index is stale: every raise is preceded by a fresh <see cref="RebuildIndexFromDisk"/>.
    /// </summary>
    public event Action? PersonasChanged;

    /// <summary>
    /// Raised when an existing Persona file's front-matter Name changed - detected in
    /// <see cref="RaiseRenames"/> by comparing the previous index against the freshly rebuilt one,
    /// keyed by <see cref="PersonaEntry.Path"/> rather than Name, because the path is the one thing a
    /// rename cannot touch: <see cref="Update"/> deliberately rewrites the SAME physical file, and a
    /// file hand-edited outside the app reaches only the debounced watcher path
    /// (<see cref="OnDebounceElapsed"/>), where no other record of the old Name survives anywhere.
    /// Compared with <see cref="StringComparison.Ordinal"/> rather than
    /// <see cref="StringComparison.OrdinalIgnoreCase"/>, so a case-only rename ("coo" to "Coo") is
    /// still announced - the display Name genuinely changed even though SQLite's Model/Effort rows
    /// and <see cref="PersonaIndex"/> itself treat the two as equal.
    /// </summary>
    /// <remarks>
    /// Raised SYNCHRONOUSLY and to completion, strictly BEFORE <see cref="PersonasChanged"/>, from
    /// <see cref="NotifyChanged"/> - called by <see cref="Add"/>, <see cref="Update"/> and
    /// <see cref="Remove"/> (via <see cref="RefreshIndexAndNotify"/>) after each writes to disk, and
    /// by <see cref="OnDebounceElapsed"/> when the watcher settles on an external change. This
    /// ordering is load-bearing, not incidental: <see cref="Agency.Huddle.App.Acp.PersonaSupervisor"/> reacts to
    /// <see cref="PersonasChanged"/> by stopping the OLD Name's runner and starting the NEW Name's,
    /// and the newly started runner registers itself over the pipe under the new Name the instant it
    /// connects. If the Team Directory row has not already been renamed in place by the time that
    /// registration happens, it mints a brand-new Team Directory user id instead of reusing the
    /// renamed row's - the exact ghost (a stale Agent, its Rooms and its Transcripts left behind
    /// under the old Name) this event exists to prevent. Firing this event first, and waiting for
    /// every subscriber to finish handling it, is what guarantees the rename-in-place wins that race.
    /// This class deliberately takes no dependency on
    /// <see cref="Agency.Huddle.App.Data.ITeamDirectory"/> to do the renaming itself - see
    /// docs/engineering/rules.md - it only announces that a rename happened.
    /// </remarks>
    internal event Action<PersonaRenamed>? PersonaRenamed;

    /// <summary>
    /// Raised when a Persona file that used to exist is gone - detected in <see cref="RaiseRemovals"/>
    /// by the same path-keyed diff <see cref="RaiseRenames"/> uses: a path present only in
    /// <c>previous</c> is a deletion, never a rename, because a rename keeps its path. Raised from
    /// both doors <see cref="PersonaRenamed"/> is raised from, and for the same reason: from
    /// <see cref="Remove"/>'s own call to <see cref="RefreshIndexAndNotify"/>, and from
    /// <see cref="OnDebounceElapsed"/>, which is the only place a <c>.md</c> file deleted in an editor
    /// is ever noticed. Covering just the first would leave a hand-deleted Persona's per-Persona state
    /// behind with nothing left to collect it.
    /// </summary>
    /// <remarks>
    /// Raised SYNCHRONOUSLY and to completion, strictly BEFORE <see cref="PersonasChanged"/>, for the
    /// same reason as <see cref="PersonaRenamed"/>: a subscriber cascading a removal (see
    /// <see cref="Agency.Huddle.App.Acp.PersonaRenameCascade"/>) needs the fact settled before
    /// <see cref="PersonaSupervisor"/> reacts to <see cref="PersonasChanged"/>. This class deliberately
    /// takes no dependency on anything downstream to do the cascading itself - see
    /// docs/engineering/rules.md - it only announces that a removal happened.
    /// </remarks>
    internal event Action<PersonaRemoved>? PersonaRemoved;

    /// <summary>Every Persona that loaded cleanly, ordered by Name (ordinal). A projection over <see cref="Entries"/>.</summary>
    public IReadOnlyList<string> ListNames() => this.index.Entries.Select(entry => entry.Name).ToList();

    /// <summary>Every Persona that loaded cleanly, with its identity, discovered path and cached text.</summary>
    public IReadOnlyList<PersonaEntry> Entries => this.index.Entries;

    /// <summary>
    /// Every file under the Teams directory that did NOT become a Persona - a missing identity field,
    /// or a Name/Alias collision with another file - for the UI to show the user why a file they
    /// expected to see is missing. Never throws; a bad file is data, not an error.
    /// </summary>
    public IReadOnlyList<RejectedPersonaFile> RejectedFiles => this.index.Rejected;

    /// <summary>
    /// Every Persona that loaded cleanly even though its own file's folder is named differently
    /// from its frontmatter Name (corrections-B2 item 12) - loaded, not rejected, but flagged so
    /// the mismatch can be surfaced to the user.
    /// </summary>
    internal IReadOnlyList<RejectedPersonaFile> FolderWarnings => this.folderWarnings;

    /// <summary>The distinct Team names named by any valid Persona's frontmatter, sorted (ordinal).</summary>
    public IReadOnlyList<string> Teams => this.index.Teams;

    /// <summary>
    /// The <see cref="AgentPaths"/> this store resolves every Persona-file path through -
    /// exposed so <c>BuiltinAgentSeeder</c> can resolve a candidate's definition path itself
    /// without this store taking a dependency on the seeder.
    /// </summary>
    internal AgentPaths Paths => this.agentPaths;

    /// <summary>
    /// The absolute path of the Teams directory this store reads and writes Persona files under.
    /// Exposed so <c>CandidateChecker</c> can rewrite an absolute path inside a
    /// <see cref="Check"/> rejection message into one relative to it (Spec §6.8), without this
    /// store's own layout leaking any further than that one call site.
    /// </summary>
    internal string TeamsDirectory => this.Paths.DefinitionsRoot;

    /// <summary>
    /// Every valid Persona's Alias, paired with its Name. Implements <see cref="IMentionAliasSource"/>
    /// so <see cref="MentionParser"/> and <see cref="ChatService"/> can resolve an
    /// Alias as a Mention or an <c>/invite</c> target through the interface alone - registered against
    /// this same singleton instance (see
    /// <see cref="Agency.Huddle.App.ServiceCollectionExtensions.AddTeamServices"/>) - without either
    /// one taking a direct dependency on <see cref="PersonaStore"/> itself.
    /// </summary>
    public IReadOnlyList<MentionAlias> Aliases => this.index.Entries.Select(entry => new MentionAlias(entry.Alias, entry.Name)).ToList();

    /// <summary>Resolves a Persona by Name first, then by Alias, both case-insensitively. Identity only - no Model/Effort join; see <see cref="Get"/> for that.</summary>
    /// <param name="nameOrAlias">The Name or Alias to resolve.</param>
    public PersonaEntry? ResolveByNameOrAlias(string nameOrAlias) => this.index.ByNameOrAlias(nameOrAlias);

    /// <summary>The team-type role of the Persona with this front-matter Name, as parsed when the index was built; <see langword="null"/> when no Persona has that Name or it has no role. Matches the Name only, never an Alias, like <see cref="Get(string)"/>.</summary>
    /// <param name="name">The Persona's Name.</param>
    public RoleRef? RoleOf(string name) => this.index.ByName(name)?.Role;

    /// <summary>Looks up a Persona by its front-matter Name, joining in its stored Model and Effort. Returns <see langword="null"/>, never throws, when no Persona has that Name.</summary>
    /// <param name="name">The Persona's Name.</param>
    public Persona? Get(string name)
    {
        var entry = this.index.ByName(name);
        if (entry is null)
        {
            return null;
        }

        // This one line is the entire file-to-database join, and it happens in exactly one place:
        // both PersonaSupervisor and the razor page already go through Get. Adapter is not part of
        // that join - unlike Model and Effort, it travels with the file itself (Spec §7.1), so it
        // is carried straight off the entry rather than looked up in a store.
        return new Persona(entry.Name, entry.Text, this.models.Get(entry.Name), this.efforts.Get(entry.Name), entry.Adapter, this.workModes.Get(entry.Name), this.connectors?.IsOn(entry.Name) ?? false, this.browser?.IsOff(entry.Name) ?? false);
    }

    /// <summary>
    /// Creates a new Persona file at the Teams root - never inside a Team sub-folder, because
    /// sub-folders are the user's own filing system and the app never guesses which one a new file
    /// belongs in. The identity is supplied structurally, as <paramref name="identity"/>, rather
    /// than parsed out of raw text: this method composes the file's frontmatter itself (see
    /// <see cref="PersonaFrontmatter.Compose"/>), so the filename it writes to
    /// (<c>{identity.Name}.md</c>) and the identity the file actually contains can never disagree -
    /// the exact bug this signature replaces, where a caller could write <c>Bob.md</c> containing a
    /// Persona named "Jarvis". <see cref="NameRules.IsValidAgentName(string?)"/> guards
    /// <paramref name="identity"/>'s Name, which makes this the one remaining path-traversal guard
    /// now that <see cref="Get"/>, <see cref="PathFor"/>, <see cref="Update"/> and
    /// <see cref="Remove"/> all resolve a path through the index - an enumeration of files actually
    /// on disk, never a concatenation - instead. Its Alias is guarded the same way: an Alias never
    /// reaches a path, but it is still an identifier a caller could otherwise write something
    /// invalid into. An <paramref name="identity"/>/<paramref name="body"/> combination that would
    /// not load cleanly once composed (a blank Title, or a Name/Alias that collides with an
    /// existing Persona) throws <see cref="ChatException"/> before anything is written to disk, and
    /// the identity used to key <paramref name="model"/> and <paramref name="effort"/> in SQLite is
    /// whatever the composed text's frontmatter Name resolves to - normally
    /// <paramref name="identity"/>'s own Name, unless composing and re-parsing it somehow changed
    /// it, which <see cref="ValidateCandidate"/> would already have rejected.
    /// </summary>
    /// <param name="identity">The new Persona's Name, Title, Alias and Teams.</param>
    /// <param name="body">The Persona's system-prompt body - everything after the frontmatter this method composes.</param>
    /// <param name="model">The Model to store for the new Persona, or <see langword="null"/> for the agent's default.</param>
    /// <param name="effort">The Effort to store for the new Persona, or <see langword="null"/> for the model's default.</param>
    /// <param name="workMode">The Work Mode to store for the new Persona, or <see langword="null"/> for the Adapter's own mode.</param>
    /// <param name="browserOff"><see langword="true"/> to start the new Persona with its browser switched off (a Team duplicate copying a member's "off"); <see langword="false"/> starts it on, clearing any stale row. Written inside the write gate, so no host of the new Agent ever starts with the wrong value.</param>
    public Persona Add(PersonaIdentity identity, string body, string? model = null, string? effort = null, string? workMode = null, bool browserOff = false)
    {
        ArgumentNullException.ThrowIfNull(identity);

        if (!NameRules.IsValidAgentName(identity.Name))
        {
            throw new ChatException(ErrorCodes.BadMessage, $"'{identity.Name}' is not a valid Persona name.");
        }

        if (!NameRules.IsValidAgentName(identity.Alias))
        {
            throw new ChatException(ErrorCodes.BadMessage, $"'{identity.Alias}' is not a valid Persona alias.");
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new ChatException(ErrorCodes.BadMessage, "Persona text must not be blank.");
        }

        string text;
        PersonaEntry entry;
        (PersonaIndex Previous, PersonaIndex Updated)? change;

        // Spec §14 D-14: the exists-check, the collision check AND the write must all run under
        // ONE lock, held through the synchronous index publish below - otherwise a second Add
        // racing this one could pass its own check against the same pre-write snapshot and write
        // a colliding file before this Add's write is ever visible to it.
        lock (this.writeGate)
        {
            var path = this.Paths.DefinitionFile(identity.Name);
            if (File.Exists(path))
            {
                throw new ChatException(ErrorCodes.BadMessage, $"Persona '{identity.Name}' already exists.");
            }

            text = PersonaFrontmatter.Compose(identity, body);

            entry = this.ValidateCandidate(path, text, excludingPath: null);

            Directory.CreateDirectory(this.Paths.AgentFolder(identity.Name));
            AtomicFile.WriteText(path, text);

            // A new Agent starts with the connectors off (spec 6.3), whatever row a file deleted outside Remove left behind.
            this.connectors?.Remove(entry.Name);

            // The browser starts on unless the caller says off, and a stale row of a file deleted outside Remove must not decide it.
            this.browser?.Set(entry.Name, !browserOff);
            this.models.Set(entry.Name, model);
            this.efforts.Set(entry.Name, effort);
            this.workModes.Set(entry.Name, workMode);

            // Published BEFORE writeGate is released, not after: the next Add or Update to take
            // this lock must see an index that already reflects THIS write, or it would pass
            // ValidateCandidate against the same stale snapshot this Add itself just resolved.
            change = this.PublishFreshIndex();
        }

        // Raised only after writeGate is released - see NotifyChanged's remarks for why.
        this.NotifyChanged(change);

        return new Persona(entry.Name, text, model, effort, entry.Adapter, workMode, BrowserOff: browserOff && this.browser is not null);
    }

    /// <summary>
    /// Overwrites an existing Persona's file, at whichever path it was actually discovered under -
    /// nested or not - and its stored model and effort together. Because a system prompt, a model AND
    /// an effort are all fixed at <c>session/new</c> (docs/engineering/acp-agent-guide.md §3.5), the only way for
    /// any of these edits to take effect is for the observer of <see cref="PersonasChanged"/>
    /// (<see cref="PersonaSupervisor"/>) to restart that Persona's session, losing its conversation
    /// memory. There is deliberately no default for <paramref name="model"/> or
    /// <paramref name="effort"/>, and no separate "SetModel"/"SetEffort" method: a defaulted overload
    /// of either would let an existing call site silently wipe a stored value, and a separate
    /// single-field setter would raise its own PersonasChanged, causing the exact multi-restart this
    /// method's single event avoids.
    /// </summary>
    /// <remarks>
    /// A <paramref name="text"/> that would not load cleanly (no valid identity, or a collision) is
    /// rejected with <see cref="ChatException"/> and the file is left untouched. When
    /// <paramref name="text"/>'s frontmatter Name differs from the Persona's current Name, the OLD
    /// Name's Model, Effort and Work Mode rows are removed before the new ones are stored under the
    /// NEW Name - without this, editing <c>name:</c> would silently drop the agent's Model and
    /// Effort, the exact "silently resurrect an old setting" failure docs/engineering/rules.md exists
    /// to prevent, just running the other way (silently DROPPING a setting rather than resurrecting
    /// one). <paramref name="workMode"/> has no default for the same reason as the other two: a caller
    /// that forgot it would wipe the stored mode, so every caller must pass it.
    /// </remarks>
    public Persona Update(string name, string text, string? model, string? effort, string? workMode)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ChatException(ErrorCodes.BadMessage, "Persona text must not be blank.");
        }

        PersonaEntry entry;
        (PersonaIndex Previous, PersonaIndex Updated)? change;

        // Same hole as Add, and the same fix: the "current Persona" lookup, the collision check
        // AND the write must all run under ONE lock, held through the synchronous index publish -
        // otherwise a concurrent Add or Update could validate against the same pre-write snapshot
        // this Update resolves its own collision check against.
        lock (this.writeGate)
        {
            var current = this.index.ByName(name) ?? throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' does not exist.");

            entry = this.ValidateCandidate(current.Path, text, excludingPath: current.Path);

            AtomicFile.WriteText(current.Path, text);

            if (!string.Equals(current.Name, entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                this.models.Remove(current.Name);
                this.efforts.Remove(current.Name);
                this.workModes.Remove(current.Name);
                this.connectors?.Remove(current.Name);

                // The target name starts off as well: a stale row under it must not grant the renamed Agent access.
                this.connectors?.Remove(entry.Name);

                // The browser row moves with the Agent, unlike connectors: off stays off, and the target name takes the
                // source's value so a stale row under it cannot decide it.
                if (this.browser is not null)
                {
                    bool wasOff = this.browser.IsOff(current.Name);
                    this.browser.Remove(current.Name);
                    this.browser.Set(entry.Name, !wasOff);
                }
            }

            this.models.Set(entry.Name, model);
            this.efforts.Set(entry.Name, effort);
            this.workModes.Set(entry.Name, workMode);

            // Published BEFORE writeGate is released - see Add's matching comment.
            change = this.PublishFreshIndex();
        }

        // Raised only after writeGate is released - see NotifyChanged's remarks for why.
        this.NotifyChanged(change);

        return new Persona(entry.Name, text, model, effort, entry.Adapter, workMode);
    }

    /// <summary>
    /// Replaces the text of several Personas in one call: every candidate is validated first, so one
    /// invalid text refuses the whole batch before any write; the files are then written atomically and
    /// <see cref="PersonasChanged"/> is raised once. Model, Effort and Work Mode are untouched. An edit
    /// whose file no longer holds its expected text (or has vanished) is skipped, never overwritten.
    /// </summary>
    /// <param name="edits">The edits to apply.</param>
    /// <returns>The Names of the edits that were skipped.</returns>
    /// <exception cref="ChatException">A candidate would not load cleanly, or would rename its Persona.</exception>
    internal IReadOnlyList<string> UpdateMany(IReadOnlyList<PersonaTextEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(edits);

        List<string> skipped = [];
        (PersonaIndex Previous, PersonaIndex Updated)? change = null;
        try
        {
            lock (this.writeGate)
            {
                List<(string Path, string NewText)> writes = this.PlanWrites(edits, skipped);
                try
                {
                    foreach ((string path, string newText) in writes)
                    {
                        AtomicFile.WriteText(path, newText);
                    }
                }
                finally
                {
                    // Published BEFORE writeGate is released, even after a partial failure, so the index matches the disk.
                    if (writes.Count > 0)
                    {
                        change = this.PublishFreshIndex();
                    }
                }
            }
        }
        finally
        {
            this.NotifyChanged(change);
        }

        return skipped;
    }

    /// <summary>Validates every edit against its file; an edit whose file changed or vanished is added to <paramref name="skipped"/>.</summary>
    /// <param name="edits">The edits.</param>
    /// <param name="skipped">Receives the Names of the skipped edits.</param>
    private List<(string Path, string NewText)> PlanWrites(IReadOnlyList<PersonaTextEdit> edits, List<string> skipped)
    {
        List<(string Path, string NewText)> writes = [];
        foreach (PersonaTextEdit edit in edits)
        {
            var current = this.index.ByName(edit.Name);
            if (current is null || !File.Exists(current.Path)
                || !string.Equals(File.ReadAllText(current.Path), edit.ExpectedText, StringComparison.Ordinal))
            {
                skipped.Add(edit.Name);
                continue;
            }

            var entry = this.ValidateCandidate(current.Path, edit.NewText, excludingPath: current.Path);
            if (!string.Equals(entry.Name, current.Name, StringComparison.Ordinal))
            {
                throw new ChatException(ErrorCodes.BadMessage, "Replacing the text must not rename the Persona.");
            }

            writes.Add((current.Path, edit.NewText));
        }

        return writes;
    }

    /// <summary>
    /// Replaces a Persona's file text only if the file still holds <paramref name="expectedText"/>,
    /// leaving its stored Model, Effort and Work Mode untouched. The compare and the write run under
    /// the same lock as <see cref="Add"/> and <see cref="Update"/>, and the write is atomic, so a
    /// Human's edit that lands first is never overwritten and a crash never leaves half a file.
    /// </summary>
    /// <param name="name">The Persona's current Name.</param>
    /// <param name="expectedText">The text the caller judged safe to replace.</param>
    /// <param name="newText">The text to write; it must load cleanly under the same Name.</param>
    /// <returns><see langword="true"/> if the file was replaced; <see langword="false"/> if it changed in the meantime or vanished.</returns>
    /// <exception cref="ChatException"><paramref name="newText"/> would not load cleanly.</exception>
    public bool TryReplaceText(string name, string expectedText, string newText)
    {
        ArgumentNullException.ThrowIfNull(expectedText);
        ArgumentException.ThrowIfNullOrWhiteSpace(newText);

        (PersonaIndex Previous, PersonaIndex Updated)? change;
        lock (this.writeGate)
        {
            var current = this.index.ByName(name);
            if (current is null || !File.Exists(current.Path)
                || !string.Equals(File.ReadAllText(current.Path), expectedText, StringComparison.Ordinal))
            {
                return false;
            }

            var entry = this.ValidateCandidate(current.Path, newText, excludingPath: current.Path);
            if (!string.Equals(entry.Name, current.Name, StringComparison.Ordinal))
            {
                throw new ChatException(ErrorCodes.BadMessage, "Replacing the text must not rename the Persona.");
            }

            AtomicFile.WriteText(current.Path, newText);
            change = this.PublishFreshIndex();
        }

        this.NotifyChanged(change);
        return true;
    }

    /// <summary>
    /// Deletes a Persona's file, which stops its runner the next time
    /// <see cref="PersonasChanged"/> is observed. This intentionally does NOT cascade: the Agent,
    /// its Rooms, its memberships and its Transcripts all remain in the Team Directory untouched (a
    /// decision of the repo owner). The Agent simply goes offline permanently, exactly as any pipe
    /// client that disconnects does — "removing a Persona" is not "deleting an Agent". The stored
    /// Model and Effort DO go with the file, though: unlike Agents/Rooms/Transcripts, which are chat
    /// facts that outlive the Persona that created them, a Model and an Effort are part of the
    /// Persona itself. Leaving either row behind would silently resurrect an old setting if a
    /// Persona of the same name were re-created later.
    /// </summary>
    public void Remove(string name)
    {
        var current = this.index.ByName(name) ?? throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' does not exist.");

        File.Delete(current.Path);
        this.models.Remove(current.Name);
        this.efforts.Remove(current.Name);
        this.workModes.Remove(current.Name);
        this.connectors?.Remove(current.Name);
        this.browser?.Remove(current.Name);

        this.RefreshIndexAndNotify();
    }

    /// <summary>When the Human switched account connectors on for a Persona, or <see langword="null"/> when they are off.</summary>
    /// <param name="name">The Persona's Name.</param>
    /// <returns>The moment, in UTC, or <see langword="null"/>.</returns>
    public DateTimeOffset? ConnectorsEnabledAt(string name) => this.connectors?.EnabledAt(name);

    /// <summary>
    /// Switches the account connectors (the claude.ai sign-in's mail, files and calendar) on or off for one
    /// Persona. The only writer of <see cref="PersonaConnectorsStore"/>: no Agent Tool, proposal or
    /// frontmatter key reaches it (docs/Huddle.AgentConnectors-Specifications.md section 6). A change
    /// raises <see cref="PersonasChanged"/> once, so the supervisor restarts the host and the new session
    /// <c>_meta</c> takes the setting; the same value again does nothing. Records the change in the Feed.
    /// </summary>
    /// <param name="name">The Persona's Name.</param>
    /// <param name="enabled"><see langword="true"/> to allow the connectors, <see langword="false"/> to withdraw them.</param>
    /// <exception cref="ChatException">No Persona has that Name.</exception>
    /// <exception cref="InvalidOperationException">The store was built without a connectors store.</exception>
    public void SetConnectors(string name, bool enabled)
    {
        PersonaConnectorsStore store = this.connectors ?? throw new InvalidOperationException("This PersonaStore has no connectors store.");
        (PersonaIndex Previous, PersonaIndex Updated)? change;
        string personaName;

        lock (this.writeGate)
        {
            PersonaEntry current = this.index.ByName(name) ?? throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' does not exist.");
            if (store.IsOn(current.Name) == enabled)
            {
                return;
            }

            personaName = current.Name;
            store.Set(personaName, enabled);
            change = this.PublishFreshIndex();
        }

        this.NotifyChanged(change);
        this.PostConnectorsChanged(personaName, enabled);
    }

    private void PostConnectorsChanged(string personaName, bool enabled)
    {
        try
        {
            this.feed?.Post(new FeedMessage(FeedSourceType.AgentConnectorsChanged, personaName, new FeedActor(FeedActorKind.Human, "You"), false, new AgentConnectorsPayload(personaName, enabled)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The Feed is a record for the Human, not part of the switch: a failed post must not undo it.
            this.logger.LogWarning(ex, "The Feed could not record the connectors change for {Persona}.", personaName);
        }
    }

    /// <summary>The connector tools the Human always allowed for a Persona, oldest first; empty when none, when connectors are off or without a connectors store.</summary>
    /// <param name="name">The Persona's Name.</param>
    /// <returns>The grants.</returns>
    public IReadOnlyList<ConnectorToolGrant> ConnectorToolGrants(string name) => this.connectors?.Grants(name) ?? [];

    /// <summary>
    /// Always allows one connector tool (this MCP server and tool, matched exactly) for one Persona: the Human's own answer on the
    /// approval card, confirmed once more (docs/adr/0117). With <see cref="SetConnectors"/> the only writer of
    /// <see cref="PersonaConnectorsStore"/>: no Agent Tool, proposal or frontmatter key reaches it. It needs the connectors switch on and
    /// does nothing otherwise. It raises no <see cref="PersonasChanged"/>, because nothing in the session <c>_meta</c> changes: the
    /// permission handler reads the grants when a call asks. Records the grant in the Feed; the same grant again records nothing.
    /// </summary>
    /// <param name="name">The Persona's Name.</param>
    /// <param name="server">The MCP server's name as the Adapter reported it; empty when it reported none.</param>
    /// <param name="tool">The tool's name as the Adapter reported it.</param>
    /// <returns><see langword="true"/> when the tool is now always allowed; <see langword="false"/> when connectors are off.</returns>
    /// <exception cref="ChatException">No Persona has that Name.</exception>
    /// <exception cref="InvalidOperationException">The store was built without a connectors store.</exception>
    public bool AlwaysAllowConnectorTool(string name, string server, string tool)
    {
        PersonaConnectorsStore store = this.connectors ?? throw new InvalidOperationException("This PersonaStore has no connectors store.");
        ArgumentException.ThrowIfNullOrWhiteSpace(tool);
        string personaName;
        bool added;

        lock (this.writeGate)
        {
            PersonaEntry current = this.index.ByName(name) ?? throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' does not exist.");
            personaName = current.Name;
            added = store.AddGrant(personaName, server, tool);
            if (!added && !store.IsGranted(personaName, server, tool))
            {
                return false;
            }
        }

        if (added)
        {
            this.PostGrantChanged(personaName, server, tool, granted: true);
        }

        return true;
    }

    /// <summary>
    /// Removes one always-allow, the Human's act from the Agent card. Raises no <see cref="PersonasChanged"/>. Records the removal in the
    /// Feed; removing a grant that is not there records nothing.
    /// </summary>
    /// <param name="name">The Persona's Name.</param>
    /// <param name="server">The MCP server's name, as listed by <see cref="ConnectorToolGrants"/>.</param>
    /// <param name="tool">The tool's name, as listed by <see cref="ConnectorToolGrants"/>.</param>
    /// <returns><see langword="true"/> when a grant was removed.</returns>
    /// <exception cref="ChatException">No Persona has that Name.</exception>
    /// <exception cref="InvalidOperationException">The store was built without a connectors store.</exception>
    public bool RemoveConnectorToolGrant(string name, string server, string tool)
    {
        PersonaConnectorsStore store = this.connectors ?? throw new InvalidOperationException("This PersonaStore has no connectors store.");
        string personaName;

        lock (this.writeGate)
        {
            PersonaEntry current = this.index.ByName(name) ?? throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' does not exist.");
            personaName = current.Name;
            if (!store.RemoveGrant(personaName, server, tool))
            {
                return false;
            }
        }

        this.PostGrantChanged(personaName, server, tool, granted: false);
        return true;
    }

    /// <inheritdoc />
    bool IConnectorToolGrants.IsAlwaysAllowed(string personaName, string server, string tool) =>
        this.connectors?.IsGranted(personaName, server, tool) ?? false;

    /// <inheritdoc />
    bool IConnectorToolGrants.AlwaysAllow(string personaName, string server, string tool)
    {
        try
        {
            return this.AlwaysAllowConnectorTool(personaName, server, tool);
        }
        catch (ChatException)
        {
            // The Agent was removed while its call waited for the Human: nothing to keep, and the call still runs for this session.
            return false;
        }
    }

    private void PostGrantChanged(string personaName, string server, string tool, bool granted)
    {
        try
        {
            this.feed?.Post(new FeedMessage(FeedSourceType.AgentConnectorToolGrantChanged, personaName, new FeedActor(FeedActorKind.Human, "You"), false, new AgentConnectorToolGrantPayload(personaName, server, tool, granted)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The Feed is a record for the Human, not part of the grant: a failed post must not undo it.
            this.logger.LogWarning(ex, "The Feed could not record the connector tool grant change for {Persona}.", personaName);
        }
    }

    /// <summary>
    /// Switches the Persona's browser (the Playwright MCP server, issue #551) on or off. The only writer of
    /// <see cref="PersonaBrowserStore"/> besides <see cref="Add"/> for a new Agent: no Agent Tool, proposal
    /// or frontmatter key reaches it, and <see cref="Update"/> does not take the flag. A change raises
    /// <see cref="PersonasChanged"/> once, so the supervisor restarts the host and the new session
    /// <c>_meta</c> takes the setting; the same value again does nothing. Records the change in the Feed.
    /// </summary>
    /// <param name="name">The Persona's Name.</param>
    /// <param name="on"><see langword="true"/> to give the Persona its browser, <see langword="false"/> to take it away.</param>
    /// <exception cref="ChatException">No Persona has that Name.</exception>
    /// <exception cref="InvalidOperationException">The store was built without a browser store.</exception>
    public void SetBrowser(string name, bool on)
    {
        PersonaBrowserStore store = this.browser ?? throw new InvalidOperationException("This PersonaStore has no browser store.");
        (PersonaIndex Previous, PersonaIndex Updated)? change;
        string personaName;

        lock (this.writeGate)
        {
            PersonaEntry current = this.index.ByName(name) ?? throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' does not exist.");
            if (store.IsOff(current.Name) == !on)
            {
                return;
            }

            personaName = current.Name;
            store.Set(personaName, on);
            change = this.PublishFreshIndex();
        }

        this.NotifyChanged(change);
        this.PostBrowserChanged(personaName, on);
    }

    private void PostBrowserChanged(string personaName, bool on)
    {
        try
        {
            this.feed?.Post(new FeedMessage(FeedSourceType.AgentBrowserChanged, personaName, new FeedActor(FeedActorKind.Human, "You"), false, new AgentBrowserPayload(personaName, on)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The Feed is a record for the Human, not part of the switch: a failed post must not undo it.
            this.logger.LogWarning(ex, "The Feed could not record the browser change for {Persona}.", personaName);
        }
    }

    /// <summary>The absolute path of a Persona's file, at whichever path it was actually discovered under, for the "open in default editor" feature.</summary>
    public string PathFor(string name)
    {
        var current = this.index.ByName(name) ?? throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' does not exist.");

        return current.Path;
    }

    /// <summary>
    /// Throws the same <see cref="ChatException"/> <see cref="Add"/> itself throws when a file
    /// already sits at the path <see cref="Add"/> would write <paramref name="name"/> to - checked
    /// directly against the filesystem, since a file that never became a valid Persona is invisible
    /// to <see cref="Entries"/> and <see cref="Check"/>'s collision rules alike, both of which only
    /// see parsed identities. Does nothing when no such file exists. <c>CandidateChecker</c> is the
    /// one caller (Spec §6.8's "files" step); it catches this the way it catches any
    /// <see cref="ChatException"/> the store raises, turning it into a problem string.
    /// </summary>
    /// <param name="name">The Name to check a file does not already exist for.</param>
    internal void EnsureNoFileExistsFor(string name)
    {
        var path = this.Paths.DefinitionFile(name);
        if (File.Exists(path))
        {
            throw new ChatException(ErrorCodes.BadMessage, $"Persona '{name}' already exists.");
        }
    }

    /// <summary>Stops watching the Teams directory and releases the debounce timer.</summary>
    public void Dispose()
    {
        lock (this.watchGate)
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
        }

        this.watcher.EnableRaisingEvents = false;
        this.watcher.Changed -= this.OnWatcherEvent;
        this.watcher.Created -= this.OnWatcherEvent;
        this.watcher.Deleted -= this.OnWatcherEvent;
        this.watcher.Renamed -= this.OnWatcherEvent;
        this.watcher.Error -= this.OnWatcherError;
        this.watcher.Dispose();
        this.debounceTimer.Dispose();
    }

    /// <summary>
    /// Reports every problem each of <paramref name="texts"/> would hit if it were written as a brand
    /// new Persona right now - collisions with the current entries AND with each other - without
    /// writing anything to disk or raising any event (Spec §6.8). "Extract, do not copy": this runs
    /// through <see cref="BuildCandidateIndex"/>, the exact same engine <see cref="ValidateCandidate"/>
    /// uses for <see cref="Add"/> and <see cref="Update"/>, rather than re-implementing the collision
    /// rules a second time. Each text is assigned a synthetic path under the Teams directory
    /// (<see cref="SyntheticPathsFor"/>) purely so its own rejection - or the lack of one - can be
    /// matched back to it once the shared candidate index is built; that path is never written to.
    /// Guaranteed one result per input text, in input order, even when two texts share a Name and
    /// therefore share the same rejection reason.
    /// </summary>
    /// <param name="texts">Candidate Persona file texts, none of which exist on disk yet.</param>
    /// <returns>
    /// One pair per input text, in the same order: the text itself, and either <see langword="null"/>
    /// when it has no problem, or the exact rejection reason <see cref="PersonaIndex.Build"/> produced
    /// for it.
    /// </returns>
    internal IReadOnlyList<(string Text, string? Problem)> Check(IReadOnlyList<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        var syntheticPaths = this.SyntheticPathsFor(texts);
        var additions = texts.Zip(syntheticPaths, (text, path) => (Path: path, Text: text)).ToList();

        var candidate = this.BuildCandidateIndex(additions, excludingPath: null);

        var reasonsByPath = candidate.Rejected.ToDictionary(file => file.Path, file => file.Reason, StringComparer.Ordinal);

        return texts.Select((text, index) => (text, reasonsByPath.GetValueOrDefault(syntheticPaths[index]))).ToList();
    }

    /// <summary>
    /// One stable, synthetic, never-written-to path per <paramref name="texts"/> entry, in the same
    /// order - <c>{Name}.md</c> for the FIRST text that parses to a given Name (matching the real path
    /// <see cref="Add"/> would write it to), and <c>{Name}~{n}.md</c> for every LATER text that parses
    /// to that SAME Name, OR whose plain <c>{Name}.md</c> is already taken by a real file
    /// (<see cref="PlainPathIsTaken"/>). Without the suffix, two Candidates proposing the same Name -
    /// or one Candidate proposing a Name a real Persona already has - would collapse onto one
    /// identical Path in the candidate index, and <see cref="PersonaIndex.Build"/>'s "others"
    /// exclusion (which compares Path to tell a file apart from itself) would then see no "other" file
    /// for either one - an empty, useless "used by" list instead of the real collision. A text whose
    /// frontmatter does not parse falls back to an index-based placeholder, since it has no Name to
    /// key on and cannot collide with another text on Name either way.
    /// </summary>
    /// <param name="texts">The texts <see cref="Check"/> was given, in order.</param>
    private List<string> SyntheticPathsFor(IReadOnlyList<string> texts)
    {
        var occurrencesByName = new Dictionary<string, int>(StringComparer.Ordinal);
        var paths = new List<string>(texts.Count);

        for (var textIndex = 0; textIndex < texts.Count; textIndex++)
        {
            if (!PersonaFrontmatter.TryReadIdentity(texts[textIndex], out var identity, out _))
            {
                paths.Add(Path.Combine(this.Paths.DefinitionsRoot, $"__check-{textIndex}.md"));
                continue;
            }

            if (!occurrencesByName.ContainsKey(identity.Name) && this.PlainPathIsTaken(identity.Name))
            {
                // The plain "{Name}.md" path is already a real file's own path - a loaded Persona
                // entry, or a file on disk that never became one - so the FIRST text proposing this
                // Name must not reuse that exact Path too. Seeding the occurrence count at 1 gives it
                // "{Name}~1.md" instead, exactly like a second sibling proposing the same Name
                // already got before this fix.
                occurrencesByName[identity.Name] = 1;
            }

            var occurrence = occurrencesByName.GetValueOrDefault(identity.Name);
            occurrencesByName[identity.Name] = occurrence + 1;

            paths.Add(occurrence == 0
                ? this.Paths.DefinitionFile(identity.Name)
                : Path.Combine(this.Paths.AgentFolder(identity.Name), $"{identity.Name}~{occurrence}.md"));
        }

        return paths;
    }

    /// <summary>
    /// Whether <see cref="AgentPaths.DefinitionFile(string)"/>'s path for <paramref name="name"/> - the plain synthetic path <see cref="SyntheticPathsFor"/>
    /// would otherwise give the FIRST text proposing <paramref name="name"/> - is already a real
    /// file's own path: a loaded Persona entry's <see cref="PersonaEntry.Path"/>, or a file on disk
    /// that never became one (a rejected file, or one written outside this process).
    /// </summary>
    /// <param name="name">The Name to check.</param>
    private bool PlainPathIsTaken(string name)
    {
        var plainPath = this.Paths.DefinitionFile(name);
        return this.index.Entries.Any(entry => string.Equals(entry.Path, plainPath, StringComparison.Ordinal)) || File.Exists(plainPath);
    }

    /// <summary>
    /// Builds a candidate index - the current valid entries, minus the entry at
    /// <paramref name="excludingPath"/> if any, plus every <paramref name="additions"/> file - with no
    /// filesystem access of its own. The one place <see cref="ValidateCandidate"/> and <see cref="Check"/>
    /// both build the hypothetical index they inspect, so a candidate edit is always validated by
    /// exactly the same engine that decides what the read path shows.
    /// </summary>
    /// <param name="additions">The candidate file(s) to add - one for <see cref="ValidateCandidate"/>, one per text for <see cref="Check"/>.</param>
    /// <param name="excludingPath">
    /// For an update, the path of the entry being replaced, removed from the base set before the
    /// candidate is added back in. <see langword="null"/> when nothing should be removed.
    /// </param>
    private PersonaIndex BuildCandidateIndex(IReadOnlyList<(string Path, string Text)> additions, string? excludingPath)
    {
        var files = this.index.Entries
            .Where(existing => excludingPath is null || !string.Equals(existing.Path, excludingPath, StringComparison.Ordinal))
            .Select(existing => (existing.Path, existing.Text))
            .Concat(additions)
            .ToList();

        return PersonaIndex.Build(files);
    }

    /// <summary>Whether <paramref name="nameOrAlias"/> is the Human's Name or Alias, ignoring case; always <see langword="false"/> when the store was built without a Human.</summary>
    /// <param name="nameOrAlias">The Name or Alias to test.</param>
    internal bool IsHuman(string? nameOrAlias) => this.human?.Matches(nameOrAlias) == true;

    /// <summary>
    /// Builds a candidate index - the current valid entries, with the file at <paramref name="path"/>
    /// substituted for <paramref name="text"/> (and, for an update, its OLD entry at
    /// <paramref name="excludingPath"/> removed first) - and returns the resulting entry for
    /// <paramref name="path"/>, or throws <see cref="ChatException"/> naming the rejection reason if
    /// the candidate would not load. Pure and disk-free: <see cref="Add"/> and <see cref="Update"/>
    /// both call this BEFORE writing anything, so a rejected save never touches the file. Delegates to
    /// <see cref="BuildCandidateIndex"/> for the actual build - the same code <see cref="Check"/> uses.
    /// </summary>
    /// <param name="path">The path the candidate file would live (or already lives) at.</param>
    /// <param name="text">The candidate file's full raw text.</param>
    /// <param name="excludingPath">
    /// For an update, the path of the entry being replaced (normally equal to <paramref name="path"/>
    /// itself), removed from the base set before the candidate is added back in. <see langword="null"/>
    /// for a brand new file, which has no existing entry to remove.
    /// </param>
    private PersonaEntry ValidateCandidate(string path, string text, string? excludingPath)
    {
        var candidate = this.BuildCandidateIndex([(path, text)], excludingPath);

        var rejection = candidate.Rejected.FirstOrDefault(file => string.Equals(file.Path, path, StringComparison.Ordinal));
        if (rejection is not null)
        {
            throw new ChatException(ErrorCodes.BadMessage, rejection.Reason);
        }

        PersonaEntry result = candidate.Entries.First(entry => string.Equals(entry.Path, path, StringComparison.Ordinal));
        this.RefuseHumanName(result, excludingPath);
        return result;
    }

    /// <summary>
    /// Refuses a candidate whose Name or Alias is the Human's. An Agent that already matches (a hand-written file
    /// the rescan loaded) may still be saved while the Name or Alias it matches is left unchanged.
    /// </summary>
    /// <param name="candidate">The entry the candidate text would produce.</param>
    /// <param name="excludingPath">The path of the entry being replaced, or <see langword="null"/> for a new file.</param>
    private void RefuseHumanName(PersonaEntry candidate, string? excludingPath)
    {
        if (this.human is null)
        {
            return;
        }

        PersonaEntry? previous = excludingPath is null
            ? null
            : this.index.Entries.FirstOrDefault(entry => string.Equals(entry.Path, excludingPath, StringComparison.Ordinal));

        foreach (string value in new[] { candidate.Name, candidate.Alias })
        {
            bool unchanged = previous is not null
                && (string.Equals(previous.Name, value, StringComparison.OrdinalIgnoreCase) || string.Equals(previous.Alias, value, StringComparison.OrdinalIgnoreCase));
            if (this.human.Matches(value) && !unchanged)
            {
                throw new ChatException(ErrorCodes.BadMessage, $"'{value}' is your own name. Choose another for this Agent.");
            }
        }
    }

    /// <summary>
    /// Scans the Agents directory with ADR-0031's one-level layout (Spec §6.15) and parses every
    /// admissible ".md" file into a fresh <see cref="PersonaIndex"/>. The only place this class
    /// touches the filesystem to build the index - <see cref="ValidateCandidate"/>, and
    /// <see cref="PersonaIndex"/> itself, are pure.
    /// </summary>
    /// <remarks>
    /// A file directly under <see cref="AgentPaths.DefinitionsRoot"/> is rejected outright (a
    /// definition must live inside its own agent folder). Inside each agent folder, only the
    /// top-level ".md" whose stem matches the folder Name (case-insensitively) is a candidate
    /// definition - <c>work/</c> and any other sub-folder are never descended into. Every OTHER
    /// top-level ".md" in that folder is rejected (corrections-B2 item 14), except the Agent's Job file,
    /// <see cref="JobFiles.FileName"/>, which is skipped. A folder named
    /// <c>_unsorted</c> is scanned recursively and every file inside it rejected with a fixed
    /// migration reason (item 15); any other <c>_</c>- or <c>.</c>-prefixed folder is skipped
    /// entirely - no Persona, no rejection.
    /// </remarks>
    /// <returns>
    /// The fresh index, and the folder-name-mismatch warnings (corrections-B2 item 12) for every
    /// entry it loaded whose own folder is named differently from its frontmatter Name.
    /// </returns>
    /// <param name="isInitialScan">
    /// <see langword="true"/> only for the constructor's first scan, which has no previous index to
    /// protect: a locked definition file is recorded as a rejected file (never <see langword="null"/>).
    /// <see langword="false"/> for every rescan that follows (the debounced watcher path and
    /// <see cref="RescanNow"/>/<see cref="PublishFreshIndex"/>): a locked file there aborts the whole
    /// rebuild and returns <see langword="null"/>, so the caller keeps its current index rather than
    /// publish one missing that Persona and raising a spurious <see cref="PersonaRemoved"/>.
    /// </param>
    private (PersonaIndex Index, IReadOnlyList<RejectedPersonaFile> FolderWarnings)? RebuildIndexFromDisk(bool isInitialScan)
    {
        if (!Directory.Exists(this.Paths.DefinitionsRoot))
        {
            return (PersonaIndex.Build([]), []);
        }

        var candidates = new List<(string Path, string Text)>();
        var preRejected = new List<RejectedPersonaFile>();
        string[] rootFiles;
        string[] folders;
        try
        {
            rootFiles = Directory.GetFiles(this.Paths.DefinitionsRoot, "*.md", SearchOption.TopDirectoryOnly);
            folders = Directory.GetDirectories(this.Paths.DefinitionsRoot);
        }
        catch (DirectoryNotFoundException)
        {
            // Deleted between the Exists check and the listing: the same as a missing folder. Thrown from the debounce
            // timer, this used to end the process (seen as a crashed test host on the full suite, 2026-11-03).
            return (PersonaIndex.Build([]), []);
        }
        catch (Exception ex) when (!isInitialScan && ex is IOException or UnauthorizedAccessException)
        {
            // Still there but unreadable says nothing about any Agent, so a rescan keeps what it has. At startup it stays an error: the watcher on this folder could not start either.
            this.logger.LogWarning(ex, "PersonaStore couldn't list '{Path}'; the current index is kept and the rebuild will retry.", this.Paths.DefinitionsRoot);
            return null;
        }

        foreach (var rootFile in rootFiles)
        {
            preRejected.Add(new RejectedPersonaFile(rootFile, "A definition must be inside its agent's folder."));
        }

        if (!this.TryScanAgentFolders(folders, isInitialScan, candidates, preRejected))
        {
            return null;
        }

        var built = PersonaIndex.Build(candidates);
        var rejected = preRejected
            .Concat(built.Rejected)
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToList();

        return (new PersonaIndex(built.Entries, rejected, built.Teams), FolderWarningsFor(built.Entries));
    }

    /// <summary>Scans each agent folder under the definitions root, surviving one that is deleted or cannot be listed.</summary>
    /// <param name="folders">The agent folders' full paths.</param>
    /// <param name="isInitialScan">See <see cref="RebuildIndexFromDisk"/>.</param>
    /// <param name="candidates">Receives each folder's definition file and its text.</param>
    /// <param name="preRejected">Receives the files and folders rejected without being parsed.</param>
    /// <returns><see langword="false"/> when something locked or unlistable aborts a rescan; otherwise <see langword="true"/>.</returns>
    private bool TryScanAgentFolders(
        string[] folders,
        bool isInitialScan,
        List<(string Path, string Text)> candidates,
        List<RejectedPersonaFile> preRejected)
    {
        foreach (var folder in folders)
        {
            try
            {
                if (!this.TryScanAgentFolder(folder, isInitialScan, candidates, preRejected))
                {
                    return false;
                }
            }
            catch (DirectoryNotFoundException)
            {
                // The Agent folder was deleted after the listing: it holds no definition any more, so it is skipped.
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A folder being deleted lists as "access denied" on Windows. Treated as a locked file: thrown from the debounce timer this
                // ended the process, and skipping it on a rescan would raise a false PersonaRemoved for an Agent that may still be there.
                if (!isInitialScan)
                {
                    this.logger.LogWarning(ex, "PersonaStore couldn't list '{Path}'; the current index is kept and the rebuild will retry.", folder);
                    return false;
                }

                preRejected.Add(new RejectedPersonaFile(folder, "Couldn't read this folder; it's in use."));
            }
        }

        return true;
    }

    /// <summary>
    /// Scans one agent folder under the definitions root, adding its own definition to
    /// <paramref name="candidates"/> and every other file it must reject to <paramref name="preRejected"/>.
    /// </summary>
    /// <param name="folder">The agent folder's full path.</param>
    /// <param name="isInitialScan">See <see cref="RebuildIndexFromDisk"/>.</param>
    /// <param name="candidates">Receives the folder's definition file and its text.</param>
    /// <param name="preRejected">Receives the files rejected without being parsed.</param>
    /// <returns><see langword="false"/> when a locked definition file aborts a rescan; otherwise <see langword="true"/>.</returns>
    private bool TryScanAgentFolder(
        string folder,
        bool isInitialScan,
        List<(string Path, string Text)> candidates,
        List<RejectedPersonaFile> preRejected)
    {
        var folderName = Path.GetFileName(folder);

        if (string.Equals(folderName, "_unsorted", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var strayFile in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                preRejected.Add(new RejectedPersonaFile(strayFile, "Moved here by the layout migration."));
            }

            return true;
        }

        if (folderName.StartsWith('_') || folderName.StartsWith('.'))
        {
            return true;
        }

        var markdownFiles = Directory.GetFiles(folder, "*.md", SearchOption.TopDirectoryOnly);
        var ownDefinition = markdownFiles.FirstOrDefault(file =>
            string.Equals(Path.GetFileNameWithoutExtension(file), folderName, StringComparison.OrdinalIgnoreCase));

        foreach (var file in markdownFiles)
        {
            if (string.Equals(file, ownDefinition, StringComparison.Ordinal))
            {
                string text;
                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (isInitialScan)
                    {
                        preRejected.Add(new RejectedPersonaFile(file, "Couldn't read this file; it's in use."));
                        continue;
                    }

                    this.logger.LogWarning(
                        ex,
                        "PersonaStore couldn't read '{Path}' while rebuilding the index; it's in use, so the current index is kept and the rebuild will retry.",
                        file);
                    return false;
                }

                candidates.Add((file, text));
            }
            else if (!JobFiles.IsSidecar(file))
            {
                preRejected.Add(new RejectedPersonaFile(file, "An agent folder holds only its definition; use work/."));
            }
        }

        return true;
    }

    /// <summary>
    /// Every entry (corrections-B2 item 12) whose own file's folder is named differently from its
    /// frontmatter Name - loaded, not rejected, but flagged so the mismatch can be surfaced.
    /// </summary>
    /// <param name="entries">The entries <see cref="PersonaIndex.Build"/> just produced.</param>
    private static List<RejectedPersonaFile> FolderWarningsFor(IReadOnlyList<PersonaEntry> entries)
    {
        var warnings = new List<RejectedPersonaFile>();

        foreach (var entry in entries)
        {
            var folderName = Path.GetFileName(Path.GetDirectoryName(entry.Path));
            if (!string.Equals(folderName, entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(new RejectedPersonaFile(entry.Path, $"Its folder is named '{folderName}', not '{entry.Name}'."));
            }
        }

        return warnings.OrderBy(file => file.Path, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Rebuilds the index from disk and swaps it in, with no event raised - the publish half of
    /// what used to be one <c>RefreshIndexAndNotify</c> method, split so <see cref="Add"/> and
    /// <see cref="Update"/> can call this synchronously, BEFORE releasing <see cref="writeGate"/>,
    /// while still raising events only afterwards through <see cref="NotifyChanged"/> (Spec §14
    /// D-14). Takes <see cref="watchGate"/> for the swap itself, exactly as the pre-split code did -
    /// still the single lock that guards <see cref="index"/> against <see cref="Dispose"/> and the
    /// watcher's own debounced swap (<see cref="OnDebounceElapsed"/>). Called from inside
    /// <see cref="writeGate"/> by <see cref="Add"/> and <see cref="Update"/>, so the lock order at
    /// that call site is always <see cref="writeGate"/> THEN <see cref="watchGate"/>. Ordering proof:
    /// <see cref="Add"/>, <see cref="Update"/> and <see cref="OnDebounceElapsed"/> take
    /// <see cref="writeGate"/> THEN <see cref="watchGate"/>; <see cref="Dispose"/>,
    /// <see cref="OnWatcherEvent"/>, <see cref="OnWatcherError"/> and the unlocked callers of this
    /// method (<see cref="Remove"/>, <see cref="RescanNow"/>) take ONLY <see cref="watchGate"/>;
    /// nothing takes <see cref="watchGate"/> and then attempts <see cref="writeGate"/>. With every
    /// nested acquisition in the same direction there is no cycle, so the two locks cannot deadlock.
    /// Nothing runs under <see cref="writeGate"/> that waits on the debounce callback either:
    /// <see cref="Dispose"/> disposes the timer without waiting for a callback in flight.
    /// </summary>
    /// <returns>
    /// The (previous, updated) index pair for <see cref="NotifyChanged"/> to diff, or
    /// <see langword="null"/> if the store was disposed mid-write, in which case there is nothing
    /// left to publish or notify.
    /// </returns>
    private (PersonaIndex Previous, PersonaIndex Updated)? PublishFreshIndex()
    {
        lock (this.watchGate)
        {
            if (this.disposed)
            {
                return null;
            }

            var rebuilt = this.RebuildIndexFromDisk(isInitialScan: false);
            if (rebuilt is not { } fresh)
            {
                // A locked file aborted the rebuild: nothing to publish, same as the disposed
                // case above - RescanNow (PersonaRenameCascade's caller) must not throw here, and
                // Add/Update still wrote their own file successfully even though this republish
                // of the WHOLE index did not happen this time.
                return null;
            }

            this.consecutiveLockRetries = 0;
            var previous = this.index;
            (this.index, this.folderWarnings) = fresh;
            return (previous, this.index);
        }
    }

    /// <summary>
    /// Raises <see cref="PersonaRenamed"/>, then <see cref="PersonaRemoved"/>, then
    /// <see cref="PersonasChanged"/> - in that order, for the reasons each event's own remarks give -
    /// from the (previous, updated) pair <see cref="PublishFreshIndex"/> produced, or does nothing if
    /// that pair is <see langword="null"/> (the store was disposed before publishing). <see cref="Add"/>
    /// and <see cref="Update"/> call this only AFTER releasing <see cref="writeGate"/>, and
    /// <see cref="OnDebounceElapsed"/> only after releasing both <see cref="writeGate"/> and
    /// <see cref="watchGate"/>: invoking
    /// arbitrary subscriber code while holding either lock is exactly the shape that deadlocks the
    /// moment a future subscriber takes a lock of its own - the same reasoning
    /// <see cref="OnDebounceElapsed"/>'s own remarks already gave for <see cref="watchGate"/>, now
    /// extended to <see cref="writeGate"/> too.
    /// </summary>
    /// <param name="change">The pair <see cref="PublishFreshIndex"/> returned.</param>
    private void NotifyChanged((PersonaIndex Previous, PersonaIndex Updated)? change)
    {
        if (change is not { } value)
        {
            return;
        }

        // A rename seen only by the watcher (a hand-edited name:) keeps the Human's "off" as Update does, before the old row goes below.
        this.CarryBrowserOffAcrossRenames(value.Previous, value.Updated);

        // A Persona file that vanished (deleted or moved outside Remove, seen by a rescan) takes its connectors row with it, so a
        // later Agent of the same name cannot inherit the access.
        foreach (PersonaEntry gone in value.Previous.Entries.Where(entry => value.Updated.ByName(entry.Name) is null))
        {
            this.connectors?.Remove(gone.Name);
            this.browser?.Remove(gone.Name);
        }

        // PersonaRenamed BEFORE PersonasChanged - see that event's own remarks for why the ordering
        // is load-bearing rather than incidental.
        this.RaiseRenames(value.Previous, value.Updated);

        // PersonaRemoved after PersonaRenamed and still before PersonasChanged, for the same reason:
        // a subscriber cascading a removal needs it settled before PersonaSupervisor reacts.
        this.RaiseRemovals(value.Previous, value.Updated);

        // Exactly one PersonasChanged per operation: three writes raising three events would cause
        // three restarts (PersonaSupervisor spawning three "node" adapter processes) for what the
        // caller sees as a single save.
        EventRaise.Isolated(this.PersonasChanged, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.PersonasChanged)));
    }

    /// <summary>
    /// Publishes a fresh index and notifies, as one call - used by <see cref="Remove"/>, which has
    /// no <see cref="writeGate"/> hole to close: Spec §14 D-14 is about two WRITES racing each
    /// other, and a delete never collides with anything the way a colliding Name or Alias can.
    /// <see cref="Add"/> and <see cref="Update"/> instead call <see cref="PublishFreshIndex"/>
    /// themselves, synchronously, before releasing <see cref="writeGate"/>, and call
    /// <see cref="NotifyChanged"/> only after releasing it. Also called directly, as
    /// <see cref="RescanNow"/>, by <see cref="PersonaRenameCascade"/> right after it moves a
    /// Agent folder on disk - without that call, this store's cached index would keep pointing
    /// a subsequent <see cref="Update"/> at the pre-move path until the file system watcher's own
    /// <see cref="WatcherDebounceMilliseconds"/>-later rescan caught up, and a rename applied again
    /// before then would fail writing to a folder the move had already renamed away.
    /// </summary>
    private void RefreshIndexAndNotify() => this.NotifyChanged(this.PublishFreshIndex());

    /// <summary>
    /// Rescans disk and republishes the index immediately, exactly as the debounced file system
    /// watcher eventually would on its own. Exposed for <see cref="PersonaRenameCascade"/> to call
    /// right after it moves an Agent folder out from under this store's cached index - see
    /// <see cref="RefreshIndexAndNotify"/>'s remarks for why waiting for the watcher's own debounce
    /// is not good enough there.
    /// </summary>
    internal void RescanNow() => this.RefreshIndexAndNotify();

    /// <summary>
    /// Writes the browser "off" row under the new Name of every Persona whose file kept its path but changed its Name, when the old Name
    /// is still off. <see cref="Update"/> has already moved the row for a rename it made, so this only acts on a rename the watcher found
    /// (a hand-edited <c>name:</c>), which would otherwise lose the Human's "off" when the old Name's row is removed.
    /// </summary>
    /// <param name="previous">The index before the change.</param>
    /// <param name="updated">The index after it.</param>
    private void CarryBrowserOffAcrossRenames(PersonaIndex previous, PersonaIndex updated)
    {
        if (this.browser is null)
        {
            return;
        }

        Dictionary<string, PersonaEntry> updatedByPath = updated.Entries.ToDictionary(entry => entry.Path, StringComparer.Ordinal);
        foreach (PersonaEntry before in previous.Entries)
        {
            if (updatedByPath.TryGetValue(before.Path, out PersonaEntry? after)
                && !string.Equals(before.Name, after.Name, StringComparison.Ordinal)
                && this.browser.IsOff(before.Name))
            {
                this.browser.Set(after.Name, on: false);
            }
        }
    }

    /// <summary>
    /// Diffs <paramref name="previous"/> against <paramref name="updated"/>, keyed by
    /// <see cref="PersonaEntry.Path"/>, and publishes <see cref="PersonaRenamed"/> once for every
    /// path present in both whose Name differs. A path present only in <paramref name="updated"/> is
    /// a new Persona, and a path present only in <paramref name="previous"/> is a deletion - neither
    /// is a rename. Two files swapping Names is two renames, and falls out of this the same way as
    /// any other pair. Naturally idempotent: a debounced watcher settling on a change already
    /// reflected in <paramref name="previous"/> (the second, ~500&#160;ms-later PersonasChanged a
    /// single save raises - see <see cref="Update"/>) compares two indexes that already agree on
    /// every shared path, so nothing fires the second time.
    /// </summary>
    /// <param name="previous">The index in effect before this refresh.</param>
    /// <param name="updated">The freshly rebuilt index about to become current.</param>
    private void RaiseRenames(PersonaIndex previous, PersonaIndex updated)
    {
        if (this.PersonaRenamed is null || previous.Entries.Count == 0)
        {
            return;
        }

        var updatedByPath = updated.Entries.ToDictionary(entry => entry.Path, StringComparer.Ordinal);

        foreach (var before in previous.Entries)
        {
            if (!updatedByPath.TryGetValue(before.Path, out var after))
            {
                continue;
            }

            if (string.Equals(before.Name, after.Name, StringComparison.Ordinal))
            {
                continue;
            }

            this.PublishRenamed(new PersonaRenamed(before.Name, after.Name));
        }
    }

    /// <summary>
    /// Invokes every <see cref="PersonaRenamed"/> subscriber in turn, logging and skipping one that
    /// throws rather than letting it stop the remaining subscribers or propagate - the same rule
    /// <see cref="Agency.Huddle.App.Services.RoomEvents"/> documents for its own events.
    /// </summary>
    /// <param name="renamed">The old and the new Name to publish.</param>
    private void PublishRenamed(PersonaRenamed renamed)
    {
        EventRaise.Isolated(this.PersonaRenamed, renamed, ex => this.logger.LogError(ex, "A PersonaRenamed handler threw for '{OldName}' -> '{NewName}' and was skipped.", renamed.OldName, renamed.NewName));
    }

    /// <summary>
    /// Diffs <paramref name="previous"/> against <paramref name="updated"/>, keyed by
    /// <see cref="PersonaEntry.Name"/> (case-insensitive), and publishes <see cref="PersonaRemoved"/>
    /// once for every Name present in <paramref name="previous"/> with no matching Name in
    /// <paramref name="updated"/>. Keyed by Name rather than by <see cref="PersonaEntry.Path"/>
    /// (corrections-B2 item 19): an Agent-folder move changes a Persona's Path without changing its
    /// Name, and a Path-keyed diff would misread that move as the old Path disappearing - raising a
    /// false <see cref="PersonaRemoved"/> for the Persona <see cref="PersonaRenameCascade"/> had just
    /// renamed, which <see cref="PersonaRenameCascade.OnPersonaRemoved"/> would then react to by
    /// deleting the just-renamed Avatar, File Changes state and Room Session it exists to preserve.
    /// </summary>
    /// <param name="previous">The index in effect before this refresh.</param>
    /// <param name="updated">The freshly rebuilt index about to become current.</param>
    private void RaiseRemovals(PersonaIndex previous, PersonaIndex updated)
    {
        if (this.PersonaRemoved is null || previous.Entries.Count == 0)
        {
            return;
        }

        var updatedNames = updated.Entries.Select(entry => entry.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var before in previous.Entries)
        {
            if (updatedNames.Contains(before.Name))
            {
                continue;
            }

            this.PublishRemoved(new PersonaRemoved(before.Name));
        }
    }

    /// <summary>
    /// Invokes every <see cref="PersonaRemoved"/> subscriber in turn, logging and skipping one that
    /// throws rather than letting it stop the remaining subscribers or propagate - the same rule
    /// <see cref="PublishRenamed"/> follows for its own event.
    /// </summary>
    /// <param name="removed">The Name to publish.</param>
    private void PublishRemoved(PersonaRemoved removed)
    {
        EventRaise.Isolated(this.PersonaRemoved, removed, ex => this.logger.LogError(ex, "A PersonaRemoved handler threw for '{Name}' and was skipped.", removed.Name));
    }

    private void OnWatcherEvent(object sender, FileSystemEventArgs e)
    {
        if (!AffectsATeamsFile(this.Paths.DefinitionsRoot, e))
        {
            return;
        }

        lock (this.watchGate)
        {
            if (this.disposed)
            {
                return;
            }

            // A genuine new external change gets its own full retry budget, even if the previous
            // burst had exhausted MaxConsecutiveLockRetries against a file that was locked then.
            this.consecutiveLockRetries = 0;
            this.debounceTimer.Change(WatcherDebounceMilliseconds, Timeout.Infinite);
        }
    }

    // The watcher's filter is "*" (widened from "*.md" in the constructor), so this is now the
    // only thing keeping a stray non-Persona file (a ".txt", a lock file) from churning the
    // debounce and restarting every online Persona for no reason. Three deliberate exceptions:
    //   - A directory appearing: on Linux, IncludeSubdirectories is emulated - the watcher adds an
    //     inotify watch for a new sub-folder only after it reads that folder's own Created event,
    //     so a Persona file written into the folder in that gap raises nothing at all (mkdir then
    //     write: every new Agents/<Name>/ folder, or a copied or unzipped one). The folder's Created event is the one signal
    //     that is guaranteed, and the debounced refresh rescans from disk, so it finds whatever
    //     landed inside. Missing this left the Persona unloaded until some unrelated change
    //     happened to trigger a rescan - under CI load, roughly one new folder in six.
    //   - A directory rename: Teams/Business becoming Teams/BusinessOps raises a Renamed event
    //     whose Name is the directory itself, which never matches ".md", yet every Persona path
    //     nested under it just went stale. Directory.Exists(e.FullPath) is safe to call here
    //     because a rename never deletes the item - the new path exists for as long as this
    //     handler runs, which FileSystemWatcher guarantees by invoking it synchronously off the
    //     event.
    //   - A directory delete or move-away: the same sub-folder disappearing outright raises a
    //     Deleted event, also named after the directory, but by the time this handler runs
    //     Directory.Exists(e.FullPath) is false - the Rename check above cannot catch it. A
    //     directory name has no extension, so HasNoExtension is the cheap, sufficient signal (the
    //     worst case is one extra, harmless refresh for a rare extension-less non-Persona file).
    //     Missing this used to just mean a stale ListNames() entry; now that the index CACHES each
    //     file's text, missing it means PersonaSupervisor and the razor card keep serving stale
    //     prompt text for every Persona that was nested under the removed folder, forever.
    //
    // corrections-B2 item 13: on top of that, an event matters only when its path relative to
    // DefinitionsRoot has AT MOST 2 SEGMENTS ("<Folder>" or "<Folder>/<file>") - never "ignore a
    // segment equal to Acp.WorkDir", which would also hide an agent genuinely named "work". This
    // is what keeps a write under an agent's own work/ folder from restarting it. The
    // directory-Created rescan above is narrower still: only a folder ONE segment deep (a new
    // Agents/<Name>/) can hold a definition, so creating <Name>/work/ or anything below it never
    // triggers one (Watcher_WriteUnderWork_DoesNotRaisePersonasChanged).
    //
    // Manager's review of part (a): a RenamedEventArgs also matters when its OLD path (not just its
    // new one) was a definition. Windows' FileSystemWatcher reports a cross-directory move as
    // separate Deleted/Created events (so this never manifests there - the Deleted-at-old-path event
    // already qualifies through IsMarkdownFile below), but a platform whose watcher correlates a
    // cross-directory move into one Renamed event (this solution's CI runs on Linux) would otherwise
    // ignore it entirely on the strength of the new, deeper path alone: moving
    // Agents/Nova/Nova.md into Agents/Nova/work/Nova.md must still be noticed, or Nova keeps
    // loading from a file that no longer exists.
    //
    // A Job file (schedule.md beside a definition, JobFiles.IsSidecar) is never a Persona and is written on every Job edit, so
    // its events are dropped here; a rename still counts when its OLD path was a definition.
    internal static bool AffectsATeamsFile(string definitionsRoot, FileSystemEventArgs e) =>
        !(JobFiles.IsSidecar(e.FullPath) && (e is not RenamedEventArgs moved || JobFiles.IsSidecar(moved.OldFullPath)))
        && (HasAtMostTwoSegments(definitionsRoot, e.FullPath)
            || (e is RenamedEventArgs renamed && HasAtMostTwoSegments(definitionsRoot, renamed.OldFullPath)))
        && (IsMarkdownFile(e.Name)
            || (e.ChangeType == WatcherChangeTypes.Created && SegmentCount(definitionsRoot, e.FullPath) == 1 && Directory.Exists(e.FullPath))
            || (e.ChangeType == WatcherChangeTypes.Renamed && Directory.Exists(e.FullPath))
            || (e.ChangeType == WatcherChangeTypes.Deleted && HasNoExtension(e.Name)));

    private static bool HasAtMostTwoSegments(string definitionsRoot, string fullPath) =>
        SegmentCount(definitionsRoot, fullPath) <= 2;

    private static int SegmentCount(string definitionsRoot, string fullPath)
    {
        var relative = Path.GetRelativePath(definitionsRoot, fullPath);
        return relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private static bool IsMarkdownFile(string? name) =>
        name is not null && string.Equals(Path.GetExtension(name), ".md", StringComparison.OrdinalIgnoreCase);

    private static bool HasNoExtension(string? name) => name is not null && Path.GetExtension(name).Length == 0;

    /// <summary>
    /// FileSystemWatcher raises this instead of a normal change event when its internal buffer
    /// overflows and the OS drops events - see <see cref="WatcherInternalBufferSize"/>'s comment.
    /// There is no way to know which paths were dropped, so the only correct response is the same
    /// one a normal change takes: schedule a refresh on the existing debounce path rather than trust
    /// whatever the watcher's view of the world now is. <c>internal</c> rather than <c>private</c>
    /// only so <c>Huddle.Tests</c> can invoke it directly after <see cref="Dispose"/> - see
    /// docs/engineering/known-limits.md's "Third known flake" entry and
    /// <c>PersonaStoreTests.OnWatcherError_AfterDispose_DoesNotLog</c>.
    /// </summary>
    /// <param name="sender">Unused; required by the <see cref="FileSystemWatcher.Error"/> event shape.</param>
    /// <param name="e">Carries the exception the watcher caught.</param>
    internal void OnWatcherError(object sender, ErrorEventArgs e)
    {
        lock (this.watchGate)
        {
            // Checked BEFORE logging, not after: logging first and checking disposed second meant
            // a watcher Error event that fires during host teardown, after this store (and possibly
            // the logging provider itself) has been disposed, threw an unhandled
            // ObjectDisposedException on the watcher callback thread and crashed the process -
            // docs/engineering/known-limits.md's "Third known flake" entry.
            // SkillStore.OnWatcherError already gets this ordering right; this now matches it.
            if (this.disposed)
            {
                return;
            }

            this.logger.LogWarning(
                e.GetException(),
                "PersonaStore's FileSystemWatcher reported an error (likely a dropped-event buffer overflow); scheduling a refresh.");
            this.debounceTimer.Change(WatcherDebounceMilliseconds, Timeout.Infinite);
        }
    }

    /// <summary>
    /// Whether two rescans saw the same disk: the same Personas (every field, including the cached
    /// file text, so an outside body edit still counts as a change), the same rejected files and the
    /// same folder warnings. <see cref="PersonaEntry"/>'s own record equality is not enough because
    /// its list members compare by reference.
    /// </summary>
    /// <param name="currentIndex">The index currently published.</param>
    /// <param name="currentWarnings">The folder warnings currently published.</param>
    /// <param name="freshIndex">The index just rebuilt from disk.</param>
    /// <param name="freshWarnings">The folder warnings just rebuilt from disk.</param>
    private static bool IsSameSnapshot(
        PersonaIndex currentIndex,
        IReadOnlyList<RejectedPersonaFile> currentWarnings,
        PersonaIndex freshIndex,
        IReadOnlyList<RejectedPersonaFile> freshWarnings)
    {
        return currentIndex.Entries.SequenceEqual(freshIndex.Entries, PersonaEntryComparer.Instance)
            && currentIndex.Rejected.SequenceEqual(freshIndex.Rejected)
            && currentIndex.Teams.SequenceEqual(freshIndex.Teams, StringComparer.Ordinal)
            && currentWarnings.SequenceEqual(freshWarnings);
    }

    /// <summary>Compares <see cref="PersonaEntry"/> values field by field, treating list members by content.</summary>
    private sealed class PersonaEntryComparer : IEqualityComparer<PersonaEntry>
    {
        /// <summary>The shared instance.</summary>
        public static readonly PersonaEntryComparer Instance = new();

        /// <inheritdoc />
        public bool Equals(PersonaEntry? x, PersonaEntry? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }

            if (x is null || y is null)
            {
                return false;
            }

            return string.Equals(x.Name, y.Name, StringComparison.Ordinal)
                && string.Equals(x.Title, y.Title, StringComparison.Ordinal)
                && string.Equals(x.Alias, y.Alias, StringComparison.Ordinal)
                && string.Equals(x.Path, y.Path, StringComparison.Ordinal)
                && string.Equals(x.Text, y.Text, StringComparison.Ordinal)
                && string.Equals(x.Adapter, y.Adapter, StringComparison.Ordinal)
                && string.Equals(x.Builtin, y.Builtin, StringComparison.Ordinal)
                && x.Teams.SequenceEqual(y.Teams, StringComparer.Ordinal)
                && (x.Skills ?? []).SequenceEqual(y.Skills ?? [], StringComparer.Ordinal);
        }

        /// <inheritdoc />
        public int GetHashCode(PersonaEntry obj)
        {
            ArgumentNullException.ThrowIfNull(obj);
            return HashCode.Combine(obj.Name, obj.Path, obj.Text);
        }
    }

    /// <summary>
    /// The debounce timer's callback: rescans disk, swaps the index and raises the change events.
    /// <c>internal</c> rather than <c>private</c> only so <c>Huddle.Tests</c> can fire it at an exact
    /// moment - a debounce that lands in the middle of an <see cref="Update"/> cannot be scheduled
    /// deterministically through the real timer - see
    /// <c>PersonaStoreTests.Update_ADebounceRescanDuringTheWrite_DoesNotStealTheRename</c>.
    /// </summary>
    /// <param name="state">Unused; required by the <see cref="TimerCallback"/> shape.</param>
    internal void OnDebounceElapsed(object? state)
    {
        if (this.TryRebuildAndSwap() is not { } swap)
        {
            return;
        }

        // This is the door a hand-edited file (bypassing Update entirely) reaches - the ONLY place
        // a rename made outside the app is ever detected, which is why RaiseRenames has to run here
        // too, not only from RefreshIndexAndNotify. Still strictly before PersonasChanged. The browser "off" is carried first, as NotifyChanged does.
        this.CarryBrowserOffAcrossRenames(swap.Previous, swap.Updated);
        this.RaiseRenames(swap.Previous, swap.Updated);

        // And for exactly the same reason, in the same order as RefreshIndexAndNotify: a .md file
        // DELETED in an editor is detected here and nowhere else. Raising renames here but not
        // removals would leave a hand-deleted Persona's per-Persona state behind with nothing to
        // ever collect it - the silent resurrection rules.md's removal row exists to prevent, since
        // a later Persona reusing that Name would inherit it. Idempotent for the same reason
        // RaiseRenames is: the ~500 ms debounce that follows an in-app Remove compares two indexes
        // that already agree the path is gone, so nothing fires a second time.
        this.RaiseRemovals(swap.Previous, swap.Updated);
        EventRaise.Isolated(swap.Changed, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.PersonasChanged)));
    }

    /// <summary>What <see cref="TryRebuildAndSwap"/> captured under the locks, to raise the events outside them.</summary>
    /// <param name="Previous">The index before the swap.</param>
    /// <param name="Updated">The index after the swap.</param>
    /// <param name="Changed">The captured <see cref="PersonasChanged"/> delegate.</param>
    private readonly record struct DebounceSwap(PersonaIndex Previous, PersonaIndex Updated, Action? Changed);

    /// <summary>
    /// Rescans disk and swaps the index under both gates, capturing what the caller raises afterwards.
    /// </summary>
    /// <returns>The captured swap, or <see langword="null"/> when disposed, aborted by a locked file, or nothing changed.</returns>
    private DebounceSwap? TryRebuildAndSwap()
    {
        // writeGate FIRST, then watchGate - the same order PublishFreshIndex's callers use. Without
        // it this rescan could run in the middle of an Add or Update: after that call has written
        // its file but before it publishes its own index. The debounce would then publish the new
        // Name first and raise PersonaRenamed / PersonasChanged from THIS timer thread, so the
        // Update's own publish found nothing to diff, raised nothing, and returned while the
        // cascade (Team Directory row rename) was still running on another thread - a caller
        // reading the Team Directory right after Update saw the OLD Name. Taking writeGate makes an
        // Update's write-and-publish atomic against this rescan. The events below are still raised
        // outside every lock.
        lock (this.writeGate)
        {
            lock (this.watchGate)
            {
                // Checked and captured under the same lock Dispose() takes, so a Dispose() racing
                // this callback either finishes first (this returns without capturing anything) or
                // this captures the delegate before Dispose() can flip the flag — never both. The
                // delegate is invoked OUTSIDE both locks, by the caller: no current subscriber takes either gate,
                // but invoking arbitrary subscriber code while holding a lock this class also takes
                // from Dispose() and every watcher-event handler is exactly the shape that deadlocks
                // the moment a future subscriber does take a lock of its own.
                if (this.disposed)
                {
                    return null;
                }

                // Rebuilt under the same lock, and BEFORE the delegate capture below: an observer
                // reading this store from inside its own PersonasChanged handler (PersonaSupervisor
                // does exactly this) must see the state the filesystem change just produced, not
                // whatever was true before it.
                var rebuilt = this.RebuildIndexFromDisk(isInitialScan: false);
                if (rebuilt is not { } fresh)
                {
                    this.RetryAfterLockedFile();
                    return null;
                }

                this.consecutiveLockRetries = 0;

                // The watcher cannot tell the store's own write from an outside edit, so every
                // in-app Add/Update/Remove is followed ~500 ms later by a rescan that finds exactly
                // what PublishFreshIndex already published. Raising again would make every
                // subscriber (Agents page reload, PersonaSupervisor) redo its work for nothing.
                if (IsSameSnapshot(this.index, this.folderWarnings, fresh.Index, fresh.FolderWarnings))
                {
                    return null;
                }

                var previous = this.index;
                PersonaIndex updated;
                (updated, this.folderWarnings) = fresh;
                this.index = updated;
                return new DebounceSwap(previous, updated, this.PersonasChanged);
            }
        }
    }

    /// <summary>
    /// Aborted by a locked file: keep the current index, raise nothing (skipping the
    /// file would raise a spurious PersonaRemoved and cascade-delete its state - see
    /// RebuildIndexFromDisk's remarks), and re-arm the debounce to retry, capped so a
    /// permanently-locked file does not retry forever. Called with both gates held.
    /// </summary>
    private void RetryAfterLockedFile()
    {
        this.consecutiveLockRetries++;
        if (this.consecutiveLockRetries <= MaxConsecutiveLockRetries)
        {
            this.debounceTimer.Change(WatcherDebounceMilliseconds, Timeout.Infinite);
        }
        else
        {
#pragma warning disable HAA0601 // Boxing a value-type log argument is the cost of ILogger params object[]; accepted together with HAA0101.
            this.logger.LogError(
                "PersonaStore gave up retrying a locked Persona file after {Retries} consecutive attempts; it will try again on the next change.",
                this.consecutiveLockRetries);
#pragma warning restore HAA0601
        }
    }
}
