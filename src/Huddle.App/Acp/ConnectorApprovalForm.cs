using System.Globalization;
using System.Text;
using System.Text.Json;
using Agency.Huddle.Acp.Abstractions;

namespace Agency.Huddle.App.Acp;

/// <summary>
/// Builds and reads the form that asks the Human before a claude.ai connector tool runs (Agent Connectors spec 8.4): one required
/// choice with no default, <c>allow_once</c>, <c>always_allow</c> (a connector tool only, then confirmed by a second question) or
/// <c>refuse</c>. The tool name and the call's arguments came from the Agent's request
/// and may have come from an email it read, so they are hostile input: stripped of control, format and bidi characters, capped,
/// and shown as plain text.
/// </summary>
internal static class ConnectorApprovalForm
{
    /// <summary>The form field the Human answers.</summary>
    internal const string DecisionKey = "decision";

    /// <summary>The one value that lets the call run.</summary>
    internal const string AllowOnce = "allow_once";

    /// <summary>The value that lets the call run now and asks to cover this tool for good, after one more question.</summary>
    internal const string AlwaysAllow = "always_allow";

    /// <summary>The value that refuses the call.</summary>
    internal const string Refuse = "refuse";

    /// <summary>The value that confirms an always-allow on the second question.</summary>
    internal const string Confirm = "confirm";

    /// <summary>The value that backs out of the second question.</summary>
    internal const string Cancel = "cancel";

    /// <summary>The most characters of the call's arguments the card shows.</summary>
    internal const int MaxDetailLength = 4096;

    private const string McpPrefix = "mcp__";

    private const string ClaudeAiPrefix = "claude_ai_";

    private const int MaxNameLength = 120;

    private const int MaxFieldNameLength = 80;

    private const int MaxValueLength = 1000;

    private static readonly JsonSerializerOptions SchemaOptions = new() { WriteIndented = false };

    /// <summary>Builds the form.</summary>
    /// <param name="agentName">The Agent that asks; blank reads as "An Agent".</param>
    /// <param name="context">The permission request.</param>
    /// <param name="alwaysAllowAvailable">Whether a grant can be kept, so a connector card may offer Always allow.</param>
    /// <returns>The request to put to the Human.</returns>
    internal static ElicitationRequest Build(string agentName, PermissionRequestContext context, bool alwaysAllowAvailable = true)
    {
        ArgumentNullException.ThrowIfNull(context);

        string who = string.IsNullOrWhiteSpace(agentName) ? "An Agent" : Clean(agentName, MaxNameLength);
        string tool = Clean(context.ToolCall.ToolName ?? context.ToolCall.Title ?? string.Empty, MaxNameLength);
        ArgumentView arguments = ReadArguments(context.ToolCall.RawInputJson);
        bool session = IsSessionGrantable(context.ToolCall);
        string connector = tool.Length == 0 ? "one of your connected accounts" : $"the connector tool {tool}";
        string what = BrowserCallPolicy.Concerns(context.ToolCall) ? BrowserWhat(context.ToolCall, tool) : $"use {connector}";
        string allowQuestion = session ? "Allow it for the rest of this session?" : "Allow this one call?";
        string allowTitle = session ? "Allow for this session" : "Allow once";
        string message = arguments.Complete
            ? $"{who} wants to {what}. {allowQuestion}"
            : $"{who} wants to {what}, but its arguments cannot be shown in full, so this call can only be refused.";

        // A call whose arguments are not all on the card cannot be allowed: the part left out could be the destination.
        bool always = alwaysAllowAvailable && arguments.Complete && OffersAlwaysAllow(context.ToolCall);
        object[] choices = arguments.Complete ? AllowChoices(allowTitle, always) : [new { @const = Refuse, title = "Refuse" }];

        return new ElicitationRequest(
            context.SessionId,
            context.ToolCall.ToolCallId,
            message,
            SchemaFor(arguments.Complete ? "Allow this call?" : "Your answer", choices),
            arguments.Text);
    }

    /// <summary>
    /// Builds the second question after the Human picked Always allow: it names the tool and the Agent, says what a result can do, and
    /// offers Always allow and Cancel. Only a confirmed answer keeps the grant.
    /// </summary>
    /// <param name="agentName">The Agent that asks; blank reads as "An Agent".</param>
    /// <param name="context">The permission request the first answer was for.</param>
    /// <returns>The request to put to the Human.</returns>
    internal static ElicitationRequest BuildAlwaysConfirm(string agentName, PermissionRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string who = string.IsNullOrWhiteSpace(agentName) ? "An Agent" : Clean(agentName, MaxNameLength);
        string label = ToolLabel(context.ToolCall.McpServerName, context.ToolCall.ToolName);
        object[] choices = [new { @const = Confirm, title = "Always allow" }, new { @const = Cancel, title = "Cancel" }];
        return new ElicitationRequest(
            context.SessionId,
            context.ToolCall.ToolCallId,
            $"{label} will run for {who} without asking. Its results can contain text that steers the Agent.",
            SchemaFor("Always allow this tool?", choices));
    }

    private static object[] AllowChoices(string allowTitle, bool alwaysAllow)
    {
        List<object> choices = [new { @const = AllowOnce, title = allowTitle }];
        if (alwaysAllow)
        {
            choices.Add(new { @const = AlwaysAllow, title = "Always allow" });
        }

        choices.Add(new { @const = Refuse, title = "Refuse" });
        return [.. choices];
    }

    private static string SchemaFor(string title, object[] choices)
    {
        object schema = new
        {
            type = "object",
            properties = new Dictionary<string, object>
            {
                [DecisionKey] = new { type = "string", title, oneOf = choices },
            },
            required = new[] { DecisionKey },
        };

        return JsonSerializer.Serialize(schema, SchemaOptions);
    }

    /// <summary>
    /// Says what a browser call does, in the words the Human reads on the card. A tool without its own words, and an unknown one,
    /// reads "use the browser tool NAME".
    /// </summary>
    private static string BrowserWhat(ToolCallInfo call, string cleanFullName)
    {
        string? bare = BrowserCallPolicy.BareName(call);
        string? verb = bare switch
        {
            "browser_click" => "click",
            "browser_type" => "type text",
            "browser_fill_form" => "fill in a form",
            "browser_select_option" => "choose an option",
            "browser_press_key" => "press a key",
            "browser_hover" => "hover over an element",
            "browser_drag" or "browser_drop" => "drag and drop",
            "browser_file_upload" => "upload a file",
            "browser_handle_dialog" => "answer a dialog",
            "browser_evaluate" => "run a script on the page",
            "browser_emulate_media" => "change how the page is shown",
            "browser_take_screenshot" => "save a screenshot",
            "browser_navigate" => "open a page",
            "browser_tabs" => "change its tabs",
            _ => null,
        };
        if (verb is not null)
        {
            return $"{verb} in its browser";
        }

        string name = bare is null ? cleanFullName : Clean(bare, MaxNameLength);
        return name.Length == 0 ? "use its browser" : $"use the browser tool {name}";
    }

    /// <summary>Whether a call is a connector call a session grant may cover: the classifier says connector and the browser policy does not claim it.</summary>
    /// <param name="call">The tool call.</param>
    /// <returns><see langword="true"/> for a connector call that is not a browser call.</returns>
    internal static bool IsSessionGrantable(ToolCallInfo call) =>
        ConnectorCallClassifier.AsksHuman(call) && !BrowserCallPolicy.Concerns(call);

    /// <summary>Whether every top-level argument of the call is on the card, so Allow can be offered.</summary>
    /// <param name="rawInput">The call's raw arguments.</param>
    /// <returns><see langword="false"/> when the card could only be refused.</returns>
    internal static bool ArgumentsComplete(string? rawInput) => ReadArguments(rawInput).Complete;

    /// <summary>Gets the tool name with control, format and bidi characters removed and at most <see cref="MaxNameLength"/> long, for the audit log.</summary>
    /// <param name="name">The tool name from the Adapter.</param>
    /// <returns>The cleaned name; <c>(none)</c> when blank.</returns>
    internal static string LoggableName(string? name)
    {
        string clean = Clean(name ?? string.Empty, MaxNameLength);
        return clean.Length == 0 ? "(none)" : clean;
    }

    /// <summary>Whether the Human accepted the form with <see cref="AllowOnce"/>.</summary>
    /// <param name="result">How the question ended.</param>
    /// <returns><see langword="true"/> only for an accepted, readable allow-once answer.</returns>
    internal static bool IsAllowOnce(ElicitationResult result) => IsDecision(result, AllowOnce);

    /// <summary>
    /// Whether a card for this call may offer Always allow: exactly where a session grant could apply, a connector call that is not a
    /// browser call, with a tool name, whose arguments are all on the card.
    /// </summary>
    /// <param name="call">The tool call.</param>
    /// <returns><see langword="true"/> when Always allow may be offered and honoured.</returns>
    internal static bool OffersAlwaysAllow(ToolCallInfo call)
    {
        ArgumentNullException.ThrowIfNull(call);
        return IsSessionGrantable(call) && !string.IsNullOrWhiteSpace(call.ToolName) && ArgumentsComplete(call.RawInputJson);
    }

    /// <summary>Whether the Human accepted the form with <see cref="AlwaysAllow"/>.</summary>
    /// <param name="result">How the question ended.</param>
    /// <returns><see langword="true"/> only for an accepted, readable always-allow answer.</returns>
    internal static bool IsAlwaysAllow(ElicitationResult result) => IsDecision(result, AlwaysAllow);

    /// <summary>Whether the Human accepted the second question with <see cref="Confirm"/>.</summary>
    /// <param name="result">How the question ended.</param>
    /// <returns><see langword="true"/> only for an accepted, readable confirmation.</returns>
    internal static bool IsConfirmed(ElicitationResult result) => IsDecision(result, Confirm);

    /// <summary>
    /// Names a connector tool the way the Human reads it: the connector's friendly name and the bare tool, for example
    /// <c>Mail's read_message</c>. The <c>claude_ai_</c> prefix of the server and the <c>mcp__server__</c> prefix of the tool are dropped.
    /// Both came from the Adapter, so they are stripped of control, format and bidi characters and capped.
    /// </summary>
    /// <param name="server">The MCP server name, or <see langword="null"/> when the call carried none (it is then read from the tool name).</param>
    /// <param name="tool">The tool name.</param>
    /// <returns>The label; empty when both are blank.</returns>
    internal static string ToolLabel(string? server, string? tool)
    {
        string bare = Strip(tool ?? string.Empty, keepNewlines: false);
        string name = Strip(server ?? string.Empty, keepNewlines: false);
        int split = bare.StartsWith(McpPrefix, StringComparison.Ordinal) ? bare.IndexOf("__", McpPrefix.Length, StringComparison.Ordinal) : -1;
        if (split > McpPrefix.Length)
        {
            name = name.Length == 0 ? bare[McpPrefix.Length..split] : name;
            bare = bare[(split + 2)..];
        }

        if (name.StartsWith(ClaudeAiPrefix, StringComparison.OrdinalIgnoreCase) && name.Length > ClaudeAiPrefix.Length)
        {
            name = name[ClaudeAiPrefix.Length..];
        }

        return Clean(name.Length == 0 ? bare : $"{name}'s {bare}", MaxNameLength);
    }

    private static bool IsDecision(ElicitationResult result, string expected) =>
        result is ElicitationAccepted accepted
        && accepted.Content.TryGetValue(DecisionKey, out object? value)
        && value is string text
        && string.Equals(text, expected, StringComparison.Ordinal);

    /// <summary>What the card shows of the call's arguments, and whether that is all of them.</summary>
    /// <param name="Text">The text under the "Agent's own words" line.</param>
    /// <param name="Complete">Whether every top-level field is on the card (a long text may be cut). When false only Refuse is offered.</param>
    private readonly record struct ArgumentView(string Text, bool Complete);

    /// <summary>
    /// Splits the arguments into their top-level fields, shortest first so a destination is never pushed out of view by a long body,
    /// each long text cut with a count. Anything that cannot be shown whole (not a JSON object, a nested value that would be cut, more
    /// fields than fit) is not complete, and the Human may only refuse it.
    /// </summary>
    private static ArgumentView ReadArguments(string? rawInput)
    {
        string raw = rawInput ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new ArgumentView("(no arguments)", true);
        }

        List<Field> fields = [];
        try
        {
            using JsonDocument document = JsonDocument.Parse(raw);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Unreadable(raw);
            }

            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                bool nested = property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array;
                string text = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() ?? string.Empty : property.Value.GetRawText();
                string name = Clean(property.Name, MaxFieldNameLength);
                fields.Add(new Field(name.Length == 0 ? "(unnamed)" : name, Strip(text, keepNewlines: true), nested));
            }
        }
        catch (JsonException)
        {
            return Unreadable(raw);
        }

        return fields.Count == 0 ? new ArgumentView("(no arguments)", true) : Lay(fields);
    }

    private static ArgumentView Lay(List<Field> fields)
    {
        StringBuilder text = new();
        bool complete = true;
        int shown = 0;
        foreach (Field field in fields.OrderBy(static f => f.Value.Length))
        {
            string line = LineFor(field, out bool cut);
            if (text.Length + line.Length + 1 > MaxDetailLength)
            {
                break;
            }

            if (text.Length > 0)
            {
                text.Append('\n');
            }

            text.Append(line);
            shown++;

            // A cut string is only a long text. A cut object or array hides fields inside it, and one of them could be the destination.
            complete &= !(cut && field.Nested);
        }

        int hidden = fields.Count - shown;
        if (hidden > 0)
        {
            text.Append(string.Create(CultureInfo.InvariantCulture, $"\n... {hidden} more fields not shown."));
        }

        return new ArgumentView(text.ToString(), complete && hidden == 0);
    }

    private static string LineFor(Field field, out bool cut)
    {
        string value = field.Value;
        cut = value.Length > MaxValueLength;
        string note = string.Empty;
        if (cut)
        {
            int keep = CutPoint(value, MaxValueLength);
            note = string.Create(CultureInfo.InvariantCulture, $"\n... {value.Length - keep} more characters not shown.");
            value = value[..keep];
        }

        // A line break inside a value must not pass for the start of another field.
        return $"{field.Name}: {value.Replace("\n", "\n    ", StringComparison.Ordinal)}{note.Replace("\n", "\n    ", StringComparison.Ordinal)}";
    }

    private static ArgumentView Unreadable(string raw)
    {
        string text = Strip(raw, keepNewlines: true);
        if (text.Length <= MaxDetailLength)
        {
            return new ArgumentView(text.Length == 0 ? "(no arguments)" : text, false);
        }

        int cut = CutPoint(text, MaxDetailLength);
        return new ArgumentView(string.Create(CultureInfo.InvariantCulture, $"{text[..cut]}\n... {text.Length - cut} more characters not shown."), false);
    }

    private static int CutPoint(string text, int max) => char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;

    private sealed record Field(string Name, string Value, bool Nested);

    private static string Clean(string text, int max)
    {
        string stripped = Strip(text, keepNewlines: false);
        return stripped.Length <= max ? stripped : stripped[..CutPoint(stripped, max)] + "...";
    }

    /// <summary>
    /// Drops control characters, format characters (bidi marks and overrides, zero-width, the tag characters outside the Basic
    /// Multilingual Plane) and line or paragraph separators. It reads whole code points, so a character written as a surrogate pair is judged as one.
    /// </summary>
    private static string Strip(string text, bool keepNewlines)
    {
        StringBuilder kept = new(text.Length);
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value == '\n' && keepNewlines)
            {
                kept.Append('\n');
                continue;
            }

            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
            {
                continue;
            }

            kept.Append(rune);
        }

        return kept.ToString();
    }
}
