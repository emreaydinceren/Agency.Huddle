namespace Agency.Huddle.App.Acp.Tools;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.DocHistory;
using Agency.Huddle.App.Goldfish;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Prompts;
using Microsoft.Extensions.Options;

/// <summary>Records one line in a Library document's history on the Agent's word (DocHistory spec §6.3).</summary>
/// <remarks>
/// Follows <see cref="WatchFolderTool"/>'s pattern: an <c>agentName</c> bound at construction, so the actor is never an
/// argument, and result texts written in code. Never throws for an expected failure; every refusal is one line the Agent can
/// act on. Nothing here checks that the document really changed (ADR-0060).
/// </remarks>
internal sealed class LogChangeTool(
    DocHistoryRecorder recorder,
    LibraryPathResolver resolver,
    IOptions<TeamOptions> options,
    AgentPaths paths,
    string agentName,
    IPromptSource prompts,
    GoldfishGuard? goldfish = null,
    ITeamDirectory? directory = null) : IAppTool
{
    private const int MaxSources = 5;
    private const int MaxLabelLength = 80;

    /// <inheritdoc />
    public string Name => "log_change";

    /// <inheritdoc />
    public string Description => prompts.Render("tool.logChange.description");

    /// <inheritdoc />
    public JsonObject InputSchema => BuildSchema();

    /// <summary>The input schema the live tests' stand-in tool repeats verbatim (DocHistory spec §10).</summary>
    /// <returns>A new schema object.</returns>
    internal static JsonObject BuildSchema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["path"] = new JsonObject { ["type"] = "string" },
            ["kind"] = new JsonObject
            {
                ["type"] = "string",
                ["enum"] = new JsonArray { "created", "edited", "reviewed", "objected" },
            },
            ["summary"] = new JsonObject { ["type"] = "string" },
            ["sources"] = new JsonObject
            {
                ["type"] = "array",
                ["maxItems"] = MaxSources,
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["label"] = new JsonObject { ["type"] = "string" },
                        ["url"] = new JsonObject { ["type"] = "string" },
                    },
                    ["required"] = new JsonArray { "label", "url" },
                },
            },
        },
        ["required"] = new JsonArray { "path", "kind", "summary" },
    };

    /// <inheritdoc />
    public async Task<string> InvokeAsync(JsonObject arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        bool isGoldfish = await this.IsGoldfishAsync(cancellationToken).ConfigureAwait(false);
        return this.Log(arguments, isGoldfish);
    }

    /// <summary>Whether the caller's Turn is possessed. A failed lookup of the caller means not a goldfish.</summary>
    /// <param name="cancellationToken">Propagated to the directory lookup.</param>
    /// <returns><see langword="true"/> while the caller is a goldfish.</returns>
    private async Task<bool> IsGoldfishAsync(CancellationToken cancellationToken)
    {
        if (goldfish is null || directory is null)
        {
            return false;
        }

        User? user = await directory.FindUserByNameAsync(agentName, cancellationToken).ConfigureAwait(false);
        return user is not null && goldfish.PossessionOf(user.Id) is not null;
    }

    /// <summary>Checks the arguments in the order of the spec's refusal table and records the entry.</summary>
    /// <param name="arguments">The call's arguments.</param>
    /// <param name="isGoldfish">Whether the caller is a goldfish, so the entry is flagged.</param>
    /// <returns>The text the Agent reads.</returns>
    private string Log(JsonObject arguments, bool isGoldfish)
    {
        if (!TaskToolText.TryGetString(arguments, "path", out string? path, out string pathRefusal))
        {
            return pathRefusal;
        }

        if (!TaskToolText.TryGetString(arguments, "kind", out string? kindText, out string kindRefusal))
        {
            return kindRefusal;
        }

        if (!TaskToolText.TryGetString(arguments, "summary", out string? summaryText, out string summaryRefusal))
        {
            return summaryRefusal;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return "'path' is a required argument.";
        }

        if (!resolver.TryResolveAbsolute(this.Absolute(path), out LibraryPath? file))
        {
            return $"'{path}' is not in the Library. Only Library documents have a history.";
        }

        string? refusal = RefuseFile(path, file);
        if (refusal is not null)
        {
            return refusal;
        }

        if (!TryParseKind(kindText, out DocChangeKind kind))
        {
            return "'kind' must be created, edited, reviewed or objected.";
        }

        int max = options.Value.DocHistory.MaxSummaryLength;
        string summary = OneLine(summaryText);
        if (summary.Length == 0 || summary.Length > max)
        {
            return $"'summary' is required, one line of at most {max} characters.";
        }

        string? sourcesRefusal = this.TryReadSources(arguments, out IReadOnlyList<DocHistorySource>? sources);
        if (sourcesRefusal is not null)
        {
            return sourcesRefusal;
        }

        return recorder.AgentLogged(file, agentName, kind, summary, isGoldfish, sources)
            ? "Logged."
            : "The change could not be recorded. The document itself is unchanged.";
    }

    /// <summary>Reads and checks the optional <c>sources</c>: at most five, each a one-line label and a web address or a Library path.</summary>
    /// <param name="arguments">The call's arguments.</param>
    /// <param name="sources">The checked sources, or <see langword="null"/> when none were given.</param>
    /// <returns>The refusal naming the broken rule, or <see langword="null"/> when the sources are fine.</returns>
    private string? TryReadSources(JsonObject arguments, out IReadOnlyList<DocHistorySource>? sources)
    {
        sources = null;
        JsonNode? node = arguments["sources"];
        if (node is null)
        {
            return null;
        }

        if (node is not JsonArray array)
        {
            return "'sources' must be a list of { label, url } objects.";
        }

        if (array.Count > MaxSources)
        {
            return $"'sources' takes at most {MaxSources} entries.";
        }

        List<DocHistorySource> read = new(array.Count);
        foreach (JsonNode? item in array)
        {
            if (!this.TryReadSource(item, out DocHistorySource? source, out string refusal))
            {
                return refusal;
            }

            read.Add(source);
        }

        sources = read.Count == 0 ? null : read;
        return null;
    }

    /// <summary>Checks one source object.</summary>
    /// <param name="item">The array item.</param>
    /// <param name="source">The source, when it is valid.</param>
    /// <param name="refusal">The refusal naming the broken rule, or empty when the source is valid.</param>
    /// <returns>Whether the source is valid.</returns>
    private bool TryReadSource(JsonNode? item, [NotNullWhen(true)] out DocHistorySource? source, out string refusal)
    {
        source = null;
        refusal = string.Empty;
        if (item is not JsonObject entry
            || !TaskToolText.TryGetString(entry, "label", out string? labelText, out _)
            || !TaskToolText.TryGetString(entry, "url", out string? urlText, out _))
        {
            refusal = "Each source must be an object with a text 'label' and a text 'url'.";
            return false;
        }

        string label = (labelText ?? string.Empty).Trim();
        if (label.Length == 0 || label.Length > MaxLabelLength || label.Contains('\n') || label.Contains('\r'))
        {
            refusal = $"A source's 'label' is required, one line of at most {MaxLabelLength} characters.";
            return false;
        }

        string? url = this.NormalizeUrl((urlText ?? string.Empty).Trim());
        if (url is null)
        {
            refusal = "A source's 'url' must be an http or https address, or a path inside a Library root.";
            return false;
        }

        source = new DocHistorySource(label, url);
        return true;
    }

    /// <summary>A web address as given, or a Library path as its <c>/library</c> page address, or <see langword="null"/> for anything else.</summary>
    /// <param name="url">The trimmed url the Agent gave.</param>
    /// <returns>The url to store.</returns>
    private string? NormalizeUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Host.Length > 0
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return url;
        }

        return Path.IsPathRooted(url) && resolver.TryResolveAbsolute(url, out LibraryPath? target)
            ? LibraryLinkQuery.BuildPageUri(target)
            : null;
    }

    /// <summary>
    /// A path the Agent gave relative, resolved against its own Work Dir, which is the folder it was told it works in. An
    /// Agent's own file tools take full paths, but it often logs the name it was given in the Message (DocHistory spec §6.3).
    /// </summary>
    /// <param name="path">The path as the Agent gave it.</param>
    /// <returns>The path unchanged when it is rooted or a <c>file:</c> URL, else the path under the Agent's Work Dir.</returns>
    private string Absolute(string path) =>
        Path.IsPathRooted(path) || path.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            ? path
            : Path.Combine(paths.WorkDir(agentName), path);

    /// <summary>Reads one of the four kind names, in any letter case. A number is not a name.</summary>
    /// <param name="text">The Agent's text.</param>
    /// <param name="kind">The kind, when the text names one.</param>
    /// <returns>Whether <paramref name="text"/> is one of the four names.</returns>
    private static bool TryParseKind(string? text, out DocChangeKind kind)
    {
        DocChangeKind? parsed = text?.Trim().ToUpperInvariant() switch
        {
            "CREATED" => DocChangeKind.Created,
            "EDITED" => DocChangeKind.Edited,
            "REVIEWED" => DocChangeKind.Reviewed,
            "OBJECTED" => DocChangeKind.Objected,
            _ => null,
        };
        kind = parsed.GetValueOrDefault();
        return parsed is not null;
    }

    /// <summary>The refusal for a resolved path that cannot have a history, or <see langword="null"/>.</summary>
    /// <param name="path">The path as the Agent gave it.</param>
    /// <param name="file">The resolved Library path.</param>
    /// <returns>The refusal text, or <see langword="null"/> when the document can take an entry.</returns>
    private static string? RefuseFile(string path, LibraryPath file)
    {
        if (!LibraryFileKinds.IsMarkdown(file.RelativePath))
        {
            return "Only Markdown documents have a history.";
        }

        if (file.ReadOnly)
        {
            return file.ReadOnlyMessage;
        }

        return File.Exists(file.FullPath)
            ? null
            : $"'{path}' does not exist. Log a change after the file is written.";
    }

    /// <summary>Replaces line breaks with spaces and trims.</summary>
    /// <param name="text">The Agent's summary, or <see langword="null"/>.</param>
    /// <returns>The one-line summary, empty when none was given.</returns>
    private static string OneLine(string? text) =>
        (text ?? string.Empty).Replace("\r\n", " ", StringComparison.Ordinal).Replace('\n', ' ').Replace('\r', ' ').Trim();
}
