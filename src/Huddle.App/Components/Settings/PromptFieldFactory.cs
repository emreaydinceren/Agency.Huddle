using Agency.Huddle.App.Prompts;

namespace Agency.Huddle.App.Components.Settings;

/// <summary>
/// Builds the <see cref="PromptFieldState"/> rows the Settings page's Prompts tab renders, grouped and
/// ordered for display. Pulled out of the page as a pure static function, the same way
/// <c>Components/Pages/AgentGrouping.cs</c> is pulled out of <c>Agents.razor</c>: the read-only
/// component tests this suite has can only assert on rendered HTML — <c>HtmlRenderer</c> cannot
/// dispatch a click or change a <c>&lt;select&gt;</c> — so any behaviour worth a unit test (which
/// prompts appear, what order, whether a value counts as modified) has to live where a plain test can
/// call it directly.
/// </summary>
internal static class PromptFieldFactory
{
    private const string SystemPromptPrefix = "systemPrompt.";
    private const string TurnPrefix = "turn.";
    private const string RoomPrefix = "room.";
    private const string GetHelpPrefix = "getHelp.";
    private const string ToolPrefix = "tool.";
    private const string TaskPrefix = "task.";
    private const string PromptPrefix = "prompt.";
    private const string InstallSkillPackPrefix = "installSkillPack.";
    private const string SkillPromptPrefix = "skillPrompt.";
    private const string WelcomePromptPrefix = "welcomePrompt.";
    private const string HelperPrefix = "helper.";

    /// <summary>
    /// The least rows the one prompt editor shows, the same for every prompt. The stylesheet stretches
    /// the textarea over all the height the detail pane has, so this is only a floor.
    /// </summary>
    internal const int MinEditorRows = 8;

    // The two default Playbooks (Team Playbooks spec §7.5): a group of their own, Member then Manager, not part of "System prompt".
    private static readonly string[] PlaybookKeys = ["systemPrompt.memberPlaybook", "systemPrompt.managerPlaybook"];

    // The display order and labels the Settings page's groups appear in. A key that matches no
    // prefix here contributes to no group, which cannot happen while PromptCatalog only ever adds
    // keys under one of these five areas.
    private static readonly (Func<string, bool> Matches, string Label)[] GroupOrder =
    [
        (static key => key.StartsWith(SystemPromptPrefix, StringComparison.Ordinal) && Array.IndexOf(PlaybookKeys, key) < 0, "System prompt"),
        (static key => Array.IndexOf(PlaybookKeys, key) >= 0, "Playbooks"),
        (static key => key.StartsWith(TurnPrefix, StringComparison.Ordinal), "Turn"),
        (static key => key.StartsWith(RoomPrefix, StringComparison.Ordinal), "Team Room lines"),
        (static key => key.StartsWith(GetHelpPrefix, StringComparison.Ordinal), "Get help"),
        (static key => key.StartsWith(ToolPrefix, StringComparison.Ordinal), "Tool descriptions"),
        (static key => key.StartsWith(TaskPrefix, StringComparison.Ordinal), "Tasks"),
        (static key => key.StartsWith(PromptPrefix, StringComparison.Ordinal), "Cadence"),
        (static key => key.StartsWith(InstallSkillPackPrefix, StringComparison.Ordinal), "Skill Packs: install file"),
        (static key => key.StartsWith(SkillPromptPrefix, StringComparison.Ordinal), "Skill Packs: prompts you paste"),
        (static key => key.StartsWith(WelcomePromptPrefix, StringComparison.Ordinal), "Welcome page: prompt you paste"),
        (static key => key.StartsWith(HelperPrefix, StringComparison.Ordinal), "Helpers"),
    ];

    /// <summary>
    /// Builds one <see cref="PromptFieldState"/> per <see cref="PromptCatalog"/> entry, grouped by key
    /// prefix in <see cref="GroupOrder"/>'s order, keeping <see cref="PromptCatalog.All"/>'s order
    /// within each group.
    /// </summary>
    /// <param name="prompts">The current prompt source, used to resolve each field's stored text.</param>
    /// <param name="pendingEdits">
    /// The user's uncommitted edits, keyed by <see cref="PromptDefinition.Key"/> — text typed but not
    /// yet saved. A key present here wins over <paramref name="prompts"/>'s stored value for that
    /// field's <see cref="PromptFieldState.Value"/>; a key absent here falls back to the stored value.
    /// </param>
    /// <returns>Every non-empty group, in display order.</returns>
    internal static IReadOnlyList<PromptFieldGroup> Build(IPromptSource prompts, IReadOnlyDictionary<string, string> pendingEdits)
    {
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentNullException.ThrowIfNull(pendingEdits);

        var groups = new List<PromptFieldGroup>();

        foreach (var (matches, label) in GroupOrder)
        {
            var fields = new List<PromptFieldState>();

            // A stable sort on the Playbook keys' position: it puts Member before Manager and leaves every other group in catalog order.
            foreach (var definition in PromptCatalog.All.OrderBy(static definition => Array.IndexOf(PlaybookKeys, definition.Key)))
            {
                if (matches(definition.Key))
                {
                    fields.Add(ToFieldState(definition, prompts, pendingEdits));
                }
            }

            if (fields.Count > 0)
            {
                groups.Add(new PromptFieldGroup(label, fields));
            }
        }

        return groups;
    }

    /// <summary>
    /// Stages every catalog key's default text into <paramref name="pendingEdits"/> — the pure logic
    /// behind the Settings page's "Reset all to defaults" button, pulled out here for the same reason
    /// <see cref="Build"/> is: a plain test can call it directly, where a rendered click cannot be
    /// simulated. Mirrors a single-field Reset exactly, just for every key at once: it only ever
    /// writes into the in-memory pending-edits map, never <c>PromptStore</c> itself, so nothing reaches
    /// disk until a caller goes on to save.
    /// </summary>
    /// <param name="pendingEdits">The Settings page's uncommitted-edits map to stage every default into.</param>
    internal static void StageAllDefaults(IDictionary<string, string> pendingEdits)
    {
        ArgumentNullException.ThrowIfNull(pendingEdits);

        foreach (var definition in PromptCatalog.All)
        {
            pendingEdits[definition.Key] = definition.Default;
        }
    }

    /// <summary>
    /// Keeps the fields whose label or key contains <paramref name="search"/> (ignoring case) and, for
    /// <see cref="PromptFilter.Changed"/>, only those with an unsaved change. A group left with no
    /// field is dropped, so the list never shows a bare heading.
    /// </summary>
    /// <param name="groups">The groups to narrow, in display order.</param>
    /// <param name="search">The text typed in the search box; <see langword="null"/> or blank matches everything.</param>
    /// <param name="filter">Which of the matches to keep.</param>
    /// <returns>The narrowed groups, in the same order.</returns>
    internal static IReadOnlyList<PromptFieldGroup> Filter(IReadOnlyList<PromptFieldGroup> groups, string? search, PromptFilter filter)
    {
        ArgumentNullException.ThrowIfNull(groups);

        var term = search?.Trim();
        var narrowed = new List<PromptFieldGroup>();

        foreach (var group in groups)
        {
            var fields = group.Fields
                .Where(field => (filter == PromptFilter.All || field.HasUnsavedChange)
                    && (string.IsNullOrEmpty(term)
                        || field.Label.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || field.Key.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || field.HelperText.Contains(term, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (fields.Count > 0)
            {
                narrowed.Add(new PromptFieldGroup(group.Label, fields));
            }
        }

        return narrowed;
    }

    /// <summary>
    /// Resolves one <see cref="PromptDefinition"/> into the row its Settings field renders. Both
    /// modified/unsaved comparisons normalise line endings first: <see cref="PromptDefinition.Default"/>
    /// carries whatever <c>PromptCatalog.cs</c>'s own line endings were at compile time (raw string
    /// literals preserve them, they do not normalise), while a browser <c>&lt;textarea&gt;</c> always
    /// hands back <c>\n</c>. Comparing the two verbatim leaves a multi-line prompt's "Modified" badge
    /// stuck on even when nothing but the line ending differs.
    /// </summary>
    /// <param name="definition">The catalog entry to resolve.</param>
    /// <param name="prompts">The current prompt source, giving this field's stored value.</param>
    /// <param name="pendingEdits">The user's uncommitted edits; see <see cref="Build"/>.</param>
    private static PromptFieldState ToFieldState(PromptDefinition definition, IPromptSource prompts, IReadOnlyDictionary<string, string> pendingEdits)
    {
        var stored = prompts.Raw(definition.Key);
        var value = pendingEdits.TryGetValue(definition.Key, out var pending) ? pending : stored;

        return new PromptFieldState(
            Key: definition.Key,
            Label: definition.Label,
            HelperText: definition.HelperText,
            Value: value,
            DefaultValue: definition.Default,
            Placeholders: definition.Placeholders,
            Timing: definition.Timing,
            IsModified: !string.Equals(
                value.ReplaceLineEndings("\n"), definition.Default.ReplaceLineEndings("\n"), StringComparison.Ordinal),
            HasUnsavedChange: !string.Equals(
                value.ReplaceLineEndings("\n"), stored.ReplaceLineEndings("\n"), StringComparison.Ordinal),
            Issues: PromptValidator.Validate(definition, value),
            ReliedWarning: definition.ReliedWarning,
            RequiredPlaceholders: definition.RequiredPlaceholders);
    }
}
