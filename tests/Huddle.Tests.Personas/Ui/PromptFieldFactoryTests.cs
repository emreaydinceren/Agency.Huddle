using Agency.Huddle.App.Components.Settings;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.Tests.Acp.Fakes;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Tests for <see cref="PromptFieldFactory.Build"/>, the pure grouping logic behind the Settings page's Prompts tab.</summary>
public sealed class PromptFieldFactoryTests
{
    /// <summary>An empty pending-edits dictionary, for tests that only care about the stored/default relationship.</summary>
    private static readonly Dictionary<string, string> NoPendingEdits = new(StringComparer.Ordinal);

    /// <summary>Every prompt in the catalog shows up somewhere in the built groups.</summary>
    [Fact]
    public void Build_UntouchedSource_ListsEveryCatalogPrompt()
    {
        var prompts = new FakePromptSource();

        var groups = PromptFieldFactory.Build(prompts, NoPendingEdits);

        var keys = groups.SelectMany(group => group.Fields).Select(field => field.Key).ToList();
        Assert.Equal(PromptCatalog.All.Count, keys.Count);
        foreach (var definition in PromptCatalog.All)
        {
            Assert.Contains(definition.Key, keys);
        }
    }

    /// <summary>The ten groups appear in the documented order, with the labels the Settings page shows; the Team Room lines group holds the lines posted into a Team Room, the Cadence group (Task 64) holds the digest and retro prompts, the two Skill Packs groups hold the install file body and the prompts the Human pastes, and the Helpers group holds the Helpers' prompts.</summary>
    [Fact]
    public void Build_GroupsInOrder_SystemPromptTurnGetHelpToolTasksCadenceSkillPacks()
    {
        var prompts = new FakePromptSource();

        var groups = PromptFieldFactory.Build(prompts, NoPendingEdits);

        Assert.Equal(
            ["System prompt", "Playbooks", "Turn", "Team Room lines", "Get help", "Tool descriptions", "Tasks", "Cadence", "Skill Packs: install file", "Skill Packs: prompts you paste", "Welcome page: prompt you paste", "Helpers"],
            groups.Select(group => group.Label).ToList());
    }

    /// <summary>Within a group, fields keep the catalog's own order rather than being re-sorted.</summary>
    [Fact]
    public void Build_WithinAGroup_KeepsPromptCatalogOrder()
    {
        var prompts = new FakePromptSource();

        var groups = PromptFieldFactory.Build(prompts, NoPendingEdits);

        var expectedSystemPromptKeys = PromptCatalog.All
            .Where(definition => definition.Key.StartsWith("systemPrompt.", StringComparison.Ordinal)
                && definition.Key is not ("systemPrompt.memberPlaybook" or "systemPrompt.managerPlaybook"))
            .Select(definition => definition.Key)
            .ToList();

        var systemPromptGroup = groups.Single(group => group.Label == "System prompt");
        Assert.Equal(expectedSystemPromptKeys, systemPromptGroup.Fields.Select(field => field.Key).ToList());
    }

    /// <summary>
    /// Team Playbooks spec §7.5: the two default Playbooks are the "Playbooks" group, not part of the System prompt group, with the label and
    /// helper text the spec gives, in the order Member then Manager. The other Playbook Prompts (the frame, the cut lines) stay in System prompt.
    /// </summary>
    [Fact]
    public void Build_PlaybooksGroup_HoldsTheTwoDefaultPlaybooks_WithTheSpecLabelsAndHelperText()
    {
        var groups = PromptFieldFactory.Build(new FakePromptSource(), NoPendingEdits);

        var playbooks = groups.Single(group => group.Label == "Playbooks");
        Assert.Equal(["systemPrompt.memberPlaybook", "systemPrompt.managerPlaybook"], playbooks.Fields.Select(field => field.Key).ToList());
        Assert.Equal(["Member Playbook", "Manager Playbook"], playbooks.Fields.Select(field => field.Label).ToList());
        Assert.Equal(
            [
                "How every member of a Team works. A Team with its own Member Playbook ignores this one. Running Agents hear of an edit at their next Turn.",
                "How a Team's manager runs it; it adds to the Member Playbook. A Team with its own ignores this one. Running Agents hear of an edit at their next Turn.",
            ],
            playbooks.Fields.Select(field => field.HelperText).ToList());
        Assert.All(playbooks.Fields, field => Assert.NotNull(field.ReliedWarning));
        var systemPromptKeys = groups.Single(group => group.Label == "System prompt").Fields.Select(field => field.Key).ToList();
        Assert.DoesNotContain("systemPrompt.memberPlaybook", systemPromptKeys);
        Assert.DoesNotContain("systemPrompt.managerPlaybook", systemPromptKeys);
        Assert.Contains("systemPrompt.playbooks", systemPromptKeys);
    }

    /// <summary>A prompt with no configured override and no pending edit is neither modified nor unsaved.</summary>
    [Fact]
    public void Build_UntouchedSource_IsModifiedAndHasUnsavedChangeAreFalse()
    {
        var prompts = new FakePromptSource();

        var groups = PromptFieldFactory.Build(prompts, NoPendingEdits);

        Assert.All(groups.SelectMany(group => group.Fields), field => Assert.False(field.IsModified));
        Assert.All(groups.SelectMany(group => group.Fields), field => Assert.False(field.HasUnsavedChange));
    }

    /// <summary>A prompt with a configured override that differs from the default is flagged modified, and - with no pending edit on top of it - not unsaved.</summary>
    [Fact]
    public void Build_KeyWithOverride_IsModifiedIsTrueAndHasUnsavedChangeIsFalse()
    {
        var prompts = new FakePromptSource();
        prompts.SetOverride("turn.roomLabel", "custom room label {{roomId}}");

        var groups = PromptFieldFactory.Build(prompts, NoPendingEdits);

        var field = groups.SelectMany(group => group.Fields).Single(f => f.Key == "turn.roomLabel");
        Assert.True(field.IsModified);
        Assert.False(field.HasUnsavedChange);
        Assert.Equal("custom room label {{roomId}}", field.Value);
    }

    /// <summary>
    /// The three-state distinction this factory exists to get right: a pending edit wins over the
    /// stored value for <see cref="PromptFieldState.Value"/>, and the two flags it drives are
    /// independent. Here the pending text differs from both the default and the stored override, so
    /// both flags are true.
    /// </summary>
    [Fact]
    public void Build_PendingEditDiffersFromStoredAndDefault_BothFlagsAreTrue()
    {
        var prompts = new FakePromptSource();
        prompts.SetOverride("getHelp.intro", "a previously saved override");
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["getHelp.intro"] = "text typed just now, not yet saved",
        };

        var groups = PromptFieldFactory.Build(prompts, pendingEdits);

        var field = groups.SelectMany(group => group.Fields).Single(f => f.Key == "getHelp.intro");
        Assert.Equal("text typed just now, not yet saved", field.Value);
        Assert.True(field.IsModified);
        Assert.True(field.HasUnsavedChange);
    }

    /// <summary>
    /// <see cref="PromptFieldState.IsModified"/> and <see cref="PromptFieldState.HasUnsavedChange"/> are
    /// independent: a pending edit equal to the stored override (itself already equal to the
    /// default) is neither modified nor unsaved, even though a pending edit exists in the dictionary.
    /// </summary>
    [Fact]
    public void Build_PendingEditEqualToStoredDefault_NeitherFlagIsTrue()
    {
        var prompts = new FakePromptSource();
        var definition = PromptCatalog.Get("getHelp.intro");
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["getHelp.intro"] = definition.Default,
        };

        var groups = PromptFieldFactory.Build(prompts, pendingEdits);

        var field = groups.SelectMany(group => group.Fields).Single(f => f.Key == "getHelp.intro");
        Assert.False(field.IsModified);
        Assert.False(field.HasUnsavedChange);
    }

    /// <summary>
    /// The Reset case: staging the default over an already-overridden stored value makes
    /// <see cref="PromptFieldState.HasUnsavedChange"/> true (there is something to save) while
    /// <see cref="PromptFieldState.IsModified"/> is false (the pending value matches the shipped
    /// default) - the exact combination <see cref="PromptFieldState"/>'s remarks call out as the one
    /// most likely to be got backwards.
    /// </summary>
    [Fact]
    public void Build_PendingEditEqualToDefaultButStoredIsAnOverride_IsModifiedFalseHasUnsavedChangeTrue()
    {
        var prompts = new FakePromptSource();
        var definition = PromptCatalog.Get("getHelp.intro");
        prompts.SetOverride(definition.Key, "a previously saved override");
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [definition.Key] = definition.Default,
        };

        var groups = PromptFieldFactory.Build(prompts, pendingEdits);

        var field = groups.SelectMany(group => group.Fields).Single(f => f.Key == definition.Key);
        Assert.False(field.IsModified);
        Assert.True(field.HasUnsavedChange);
    }

    /// <summary>
    /// A multi-line prompt's default carries whatever line endings <c>PromptCatalog.cs</c> had at compile
    /// time (raw string literals preserve them, they do not normalise — see
    /// <c>docs/engineering/traps.md</c>), while a browser <c>&lt;textarea&gt;</c> always hands back
    /// <c>\n</c>. A pending edit that is the default with every line ending collapsed to <c>\n</c>
    /// must still read as unmodified, not as a change the badge should flag.
    /// </summary>
    [Fact]
    public void Build_PendingEditIsLfNormalisedDefault_IsModifiedFalse()
    {
        var prompts = new FakePromptSource();
        var definition = PromptCatalog.Get("getHelp.intro");
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [definition.Key] = definition.Default.ReplaceLineEndings("\n"),
        };

        var groups = PromptFieldFactory.Build(prompts, pendingEdits);

        var field = groups.SelectMany(group => group.Fields).Single(f => f.Key == definition.Key);
        Assert.False(field.IsModified);
    }

    /// <summary>
    /// The reverse of <see cref="Build_PendingEditIsLfNormalisedDefault_IsModifiedFalse"/>: a pending
    /// edit that is the default with every line ending forced to <c>\r\n</c> must also read as
    /// unmodified, whichever line ending the default itself happens to carry on this checkout.
    /// </summary>
    [Fact]
    public void Build_PendingEditIsCrlfNormalisedDefault_IsModifiedFalse()
    {
        var prompts = new FakePromptSource();
        var definition = PromptCatalog.Get("getHelp.intro");
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [definition.Key] = definition.Default.ReplaceLineEndings("\r\n"),
        };

        var groups = PromptFieldFactory.Build(prompts, pendingEdits);

        var field = groups.SelectMany(group => group.Fields).Single(f => f.Key == definition.Key);
        Assert.False(field.IsModified);
    }

    /// <summary>An invalid pending value (missing a required placeholder) surfaces as an issue on that field.</summary>
    [Fact]
    public void Build_PendingEditMissingRequiredPlaceholder_ProducesAnIssue()
    {
        var prompts = new FakePromptSource();
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["turn.roomLabel"] = "[Room: {{roomName}}]",
        };

        var groups = PromptFieldFactory.Build(prompts, pendingEdits);

        var field = groups.SelectMany(group => group.Fields).Single(f => f.Key == "turn.roomLabel");
        Assert.Contains(field.Issues, issue => issue.Severity == PromptIssueSeverity.Error);
    }

    /// <summary>A field with no problems has no issues.</summary>
    [Fact]
    public void Build_UntouchedSource_HasNoIssues()
    {
        var prompts = new FakePromptSource();

        var groups = PromptFieldFactory.Build(prompts, NoPendingEdits);

        Assert.All(groups.SelectMany(group => group.Fields), field => Assert.Empty(field.Issues));
    }

    /// <summary>
    /// <see cref="PromptFieldFactory.StageAllDefaults"/> - the "Reset all to defaults" logic - stages
    /// every catalog key's default into the pending-edits map, so that once
    /// <see cref="PromptFieldFactory.Build"/> is run against it every field reports
    /// <see cref="PromptFieldState.IsModified"/> false, regardless of what override was configured
    /// beforehand.
    /// </summary>
    [Fact]
    public void StageAllDefaults_ThenBuild_EveryFieldReportsIsModifiedFalse()
    {
        var prompts = new FakePromptSource();
        prompts.SetOverride("turn.roomLabel", "custom room label {{roomId}}");
        prompts.SetOverride("getHelp.intro", "a custom introduction");
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal);

        PromptFieldFactory.StageAllDefaults(pendingEdits);
        var groups = PromptFieldFactory.Build(prompts, pendingEdits);

        Assert.All(groups.SelectMany(group => group.Fields), field => Assert.False(field.IsModified));
    }

    /// <summary>Staging every default touches only the in-memory pending-edits map - it never calls into a prompt source or any storage.</summary>
    [Fact]
    public void StageAllDefaults_StagesExactlyOneEntryPerCatalogKey()
    {
        var pendingEdits = new Dictionary<string, string>(StringComparer.Ordinal);

        PromptFieldFactory.StageAllDefaults(pendingEdits);

        Assert.Equal(PromptCatalog.All.Count, pendingEdits.Count);
        foreach (var definition in PromptCatalog.All)
        {
            Assert.Equal(definition.Default, pendingEdits[definition.Key]);
        }
    }

    /// <summary>The editor's row count is only a floor of eight, the same for every prompt; the stylesheet stretches the textarea to the pane.</summary>
    [Fact]
    public void MinEditorRows_IsAFloorOfEight()
    {
        Assert.Equal(8, PromptFieldFactory.MinEditorRows);
    }

    /// <summary>A search matches a prompt's description as well as its title and key.</summary>
    [Fact]
    public void Filter_Search_MatchesTheDescription()
    {
        var groups = PromptFieldFactory.Build(new FakePromptSource(), NoPendingEdits);
        var target = groups.SelectMany(g => g.Fields).First(field => field.HelperText.Length > 20);
        var phrase = target.HelperText.Substring(5, 12);

        var filtered = PromptFieldFactory.Filter(groups, phrase, PromptFilter.All);

        Assert.Contains(filtered.SelectMany(g => g.Fields), field => field.Key == target.Key);
    }

    /// <summary>Filtering with a blank search and the All filter returns every group and field unchanged.</summary>
    [Fact]
    public void Filter_NoSearchAllFilter_KeepsEverything()
    {
        var groups = PromptFieldFactory.Build(new FakePromptSource(), NoPendingEdits);

        var filtered = PromptFieldFactory.Filter(groups, "  ", PromptFilter.All);

        Assert.Equal(groups.Select(g => g.Label), filtered.Select(g => g.Label));
        Assert.Equal(groups.Sum(g => g.Fields.Count), filtered.Sum(g => g.Fields.Count));
    }

    /// <summary>A search matches a prompt's title or its key, ignoring case, and drops a group left with no match.</summary>
    [Fact]
    public void Filter_Search_MatchesTitleOrKeyIgnoringCase_AndDropsEmptyGroups()
    {
        var groups = PromptFieldFactory.Build(new FakePromptSource(), NoPendingEdits);
        var target = PromptCatalog.All.First(definition => definition.Key.StartsWith("turn.", StringComparison.Ordinal));

        var byKey = PromptFieldFactory.Filter(groups, target.Key.ToUpperInvariant(), PromptFilter.All);
        var byLabel = PromptFieldFactory.Filter(groups, target.Label.ToLowerInvariant(), PromptFilter.All);

        Assert.Contains(byKey.SelectMany(g => g.Fields), field => field.Key == target.Key);
        Assert.Contains(byLabel.SelectMany(g => g.Fields), field => field.Key == target.Key);
        Assert.DoesNotContain(byKey, group => group.Fields.Count == 0);
        Assert.Contains(byKey, group => group.Label == "Turn");
        Assert.DoesNotContain(byKey, group => group.Label == "Playbooks");
    }

    /// <summary>The Changed filter keeps only a prompt whose pending text differs from what is saved.</summary>
    [Fact]
    public void Filter_Changed_KeepsOnlyUnsavedChanges()
    {
        var edited = PromptCatalog.All[0];
        var pending = new Dictionary<string, string>(StringComparer.Ordinal) { [edited.Key] = edited.Default + " edited" };
        var groups = PromptFieldFactory.Build(new FakePromptSource(), pending);

        var filtered = PromptFieldFactory.Filter(groups, null, PromptFilter.Changed);

        Assert.Equal(edited.Key, Assert.Single(filtered.SelectMany(g => g.Fields)).Key);
    }
}
