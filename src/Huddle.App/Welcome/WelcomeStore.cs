using System.Text.Json;
using System.Text.Json.Nodes;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Watching;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>
/// Holds the Human's one Welcome page preference, <c>{DataDir}/welcome.json</c> (<c>{ "showOnStartup": true }</c>):
/// whether the Welcome page opens as a Tab each time the app starts. An absent file is normal, means "show it" and is
/// never created by a read; it appears on the first save. A malformed file, or a value that is not a boolean, also
/// means "show it" (with <see cref="LoadError"/> set), so a broken file can never hide the page. The file is watched,
/// so a hand edit is picked up. See <c>docs/Huddle.Welcome-Specifications.md</c>.
/// </summary>
internal sealed class WelcomeStore : IDisposable
{
    private const string FileName = "welcome.json";
    private const string ShowOnStartupKey = "showOnStartup";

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

    /// <summary>Saves whether the Welcome page opens on startup.</summary>
    /// <param name="value">The new setting.</param>
    public void SaveShowOnStartup(bool value)
    {
        Action? changed;
        lock (this.watched.Gate)
        {
            ObjectDisposedException.ThrowIf(this.watched.IsDisposed, this);

            JsonObject document = new() { [ShowOnStartupKey] = value };
            AtomicFile.WriteText(this.path, document.ToJsonString(StoreJson.Indented));

            State previous = this.watched.Current;
            State next = new(value, null);
            this.watched.Current = next;
            changed = previous == next ? null : this.Changed;
        }

        EventRaise.Isolated(changed, ex => this.logger.LogError(ex, "A {Event} handler threw and was skipped.", nameof(this.Changed)));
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

        if (!document.TryGetPropertyValue(ShowOnStartupKey, out JsonNode? value) || value is null)
        {
            return new State(true, null);
        }

        return value is JsonValue json && json.TryGetValue(out bool show)
            ? new State(show, null)
            : new State(true, $"Ignored '{ShowOnStartupKey}': the value is not true or false.");
    }

    private State Corrupt(Exception ex)
    {
        this.logger.LogWarning(ex, "Could not parse welcome file '{Path}'; the Welcome page stays on.", this.path);
        return new State(true, ex.Message);
    }

    private State LoadAtConstruction()
    {
        if (!File.Exists(this.path))
        {
            return new State(true, null);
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
            return new State(true, null);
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

    private sealed record State(bool ShowOnStartup, string? Error);
}
