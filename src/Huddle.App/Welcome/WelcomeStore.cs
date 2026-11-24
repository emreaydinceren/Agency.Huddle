using System.Text.Json;
using System.Text.Json.Nodes;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Watching;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>
/// Holds what the Human keeps on the Welcome page, <c>{DataDir}/welcome.json</c>
/// (<c>{ "showOnStartup": true, "done": ["profile", "team"] }</c>): whether the page opens as a Tab each time the app
/// starts, and the ids of the checklist items the Human has ticked by hand (<see cref="WelcomeItemIds"/>). An absent file
/// is normal, means "show it, nothing done" and is never created by a read; it appears on the first save, which writes
/// both keys. A malformed file, or a value of the wrong kind, also means "show it, nothing done" (with
/// <see cref="LoadError"/> set), so a broken file can never hide the page. Ids the store does not know are kept through
/// a save. The file is watched, so a hand edit is picked up. See <c>docs/Huddle.Welcome-Specifications.md</c>.
/// </summary>
internal sealed class WelcomeStore : IDisposable
{
    private const string FileName = "welcome.json";
    private const string ShowOnStartupKey = "showOnStartup";
    private const string DoneKey = "done";

    private readonly string path;
    private readonly ILogger<WelcomeStore> logger;
    private readonly WatchedFileStore<State> watched;

    /// <summary>Loads (or defaults) the file at <c>{DataDir}/welcome.json</c> and starts watching it.</summary>
    /// <param name="options">Supplies <see cref="TeamOptions.DataDir"/>.</param>
    /// <param name="logger">Used to warn about an unreadable file.</param>
    public WelcomeStore(IOptions<TeamOptions> options, ILogger<WelcomeStore> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        this.logger = logger;
        this.path = Path.Combine(options.Value.DataDir, FileName);

        string? directory = Path.GetDirectoryName(this.path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new InvalidOperationException($"'{this.path}' has no parent directory to watch.");
        }

        Directory.CreateDirectory(directory);

        this.watched = new WatchedFileStore<State>(
            directory,
            FileName,
            this.LoadAtConstruction(),
            _ => this.ReloadForWatcher(),
            (previous, rebuilt) => previous == rebuilt ? null : this.Changed,
            this.logger,
            nameof(WelcomeStore));
    }

    /// <summary>Raised after a save, and after a hand edit that changes what the store reports; outside the write lock, so a subscriber cannot deadlock against a write.</summary>
    public event Action? Changed;

    /// <summary>The absolute path of the preference file, whether or not it exists.</summary>
    public string FilePath => this.path;

    /// <summary>Whether the Welcome page opens on every app start. <see langword="true"/> until the Human unticks it.</summary>
    public bool ShowOnStartup => this.watched.Current.ShowOnStartup;

    /// <summary>Why the file could not be used (unreadable, or the value is not a boolean), or <see langword="null"/> when it was read cleanly or is absent.</summary>
    public string? LoadError => this.watched.Current.Error;

    /// <summary>Whether the Human has ticked the item with this id: "I don't need to worry about this anymore".</summary>
    /// <param name="id">One of <see cref="WelcomeItemIds"/>.</param>
    /// <returns><see langword="true"/> when the id is in the file's <c>done</c> list.</returns>
    public bool IsDone(string id) => this.watched.Current.Done.Contains(id, StringComparer.Ordinal);

    /// <summary>Saves whether the Welcome page opens on startup; the ticks are written back unchanged.</summary>
    /// <param name="value">The new setting.</param>
    public void SaveShowOnStartup(bool value) => this.Save(current => current with { ShowOnStartup = value });

    /// <summary>Saves one tick; the startup setting and every other id, known or not, are written back unchanged.</summary>
    /// <param name="id">One of <see cref="WelcomeItemIds"/>.</param>
    /// <param name="done">Whether the item is ticked.</param>
    public void SaveDone(string id, bool done)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        this.Save(current => current with
        {
            Done = done
                ? Normalize([.. current.Done, id])
                : [.. current.Done.Where(existing => !string.Equals(existing, id, StringComparison.Ordinal))],
        });
    }

    /// <summary>Stops watching the file.</summary>
    public void Dispose()
    {
        this.watched.Dispose();
    }

    private static State ReadFile(string path)
    {
        JsonNode? node = JsonNode.Parse(File.ReadAllText(path));
        if (node is not JsonObject document)
        {
            throw new JsonException($"Expected a JSON object at the top level of '{path}'.");
        }

        bool show = true;
        string? showError = null;
        if (document.TryGetPropertyValue(ShowOnStartupKey, out JsonNode? value) && value is not null)
        {
            if (value is JsonValue json && json.TryGetValue(out bool parsed))
            {
                show = parsed;
            }
            else
            {
                showError = $"Ignored '{ShowOnStartupKey}': the value is not true or false.";
            }
        }

        IReadOnlyList<string> done = [];
        string? doneError = null;
        if (document.TryGetPropertyValue(DoneKey, out JsonNode? list) && list is not null)
        {
            if (TryReadIds(list, out IReadOnlyList<string> ids))
            {
                done = ids;
            }
            else
            {
                doneError = $"Ignored '{DoneKey}': the value is not a list of ids.";
            }
        }

        return new State(show, done, showError ?? doneError);
    }

    private static bool TryReadIds(JsonNode list, out IReadOnlyList<string> ids)
    {
        ids = [];
        if (list is not JsonArray array)
        {
            return false;
        }

        List<string> found = [];
        foreach (JsonNode? item in array)
        {
            if (item is JsonValue json && json.TryGetValue(out string? id) && !string.IsNullOrWhiteSpace(id))
            {
                found.Add(id);
            }
            else
            {
                return false;
            }
        }

        ids = Normalize(found);
        return true;
    }

    /// <summary>Ordinal order, no duplicates: the one shape a list of ids is held and written in.</summary>
    private static IReadOnlyList<string> Normalize(IEnumerable<string> ids) =>
        [.. ids.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>Writes both keys from <paramref name="change"/> applied to the current state, publishes the result and raises <see cref="Changed"/> only when it differs.</summary>
    /// <param name="change">Builds the next state from the current one.</param>
    private void Save(Func<State, State> change)
    {
        Action? changed;
        lock (this.watched.Gate)
        {
            ObjectDisposedException.ThrowIf(this.watched.IsDisposed, this);

            State previous = this.watched.Current;
            State next = change(previous) with { Error = null };

            JsonArray ids = [.. next.Done.Select(static id => JsonValue.Create(id))];
            JsonObject document = new() { [ShowOnStartupKey] = next.ShowOnStartup, [DoneKey] = ids };
            AtomicFile.WriteText(this.path, document.ToJsonString(StoreJson.Indented));

            this.watched.Current = next;
            changed = previous == next ? null : this.Changed;
        }

        EventRaise.Isolated(changed, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.Changed)));
    }

    private State Corrupt(Exception ex)
    {
        this.logger.LogWarning(ex, "Could not parse welcome file '{Path}'; the Welcome page stays on.", this.path);
        return new State(true, [], ex.Message);
    }

    private State LoadAtConstruction()
    {
        if (!File.Exists(this.path))
        {
            return new State(true, [], null);
        }

        try
        {
            return ReadFile(this.path);
        }
        catch (JsonException ex)
        {
            return this.Corrupt(ex);
        }
    }

    private State? ReloadForWatcher()
    {
        if (!File.Exists(this.path))
        {
            return new State(true, [], null);
        }

        return RetryingFileRead.Run(
            () => ReadFile(this.path),
            ex =>
            {
                if (ex is JsonException)
                {
                    return this.Corrupt(ex);
                }

                this.logger.LogWarning(ex, "Could not read welcome file '{Path}'; keeping the previous setting.", this.path);
                return null;
            });
    }

    /// <summary>The published snapshot. A list in a record compares by reference, so equality is written by hand: two states with the same ids are equal, which is what keeps an unchanged save or re-read quiet.</summary>
    private sealed record State(bool ShowOnStartup, IReadOnlyList<string> Done, string? Error)
    {
        public bool Equals(State? other) =>
            other is not null
            && this.ShowOnStartup == other.ShowOnStartup
            && string.Equals(this.Error, other.Error, StringComparison.Ordinal)
            && this.Done.SequenceEqual(other.Done, StringComparer.Ordinal);

        public override int GetHashCode()
        {
            HashCode hash = default;
            hash.Add(this.ShowOnStartup);
            hash.Add(this.Error, StringComparer.Ordinal);
            foreach (string id in this.Done)
            {
                hash.Add(id, StringComparer.Ordinal);
            }

            return hash.ToHashCode();
        }
    }
}
