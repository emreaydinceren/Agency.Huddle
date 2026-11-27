using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.Tests.Acp.Fakes;

namespace Agency.Huddle.Tests.Acp;

/// <summary>
/// The "Following items" paragraph (Feed scopes, WP-15): sent only when the session offers <c>update_task</c> or
/// <c>log_change</c>, with each tool's prefixed name substituted, and the tool descriptions that name the <c>feed</c> flag.
/// </summary>
public sealed class WorthKnowingPromptTests
{
    private const string Key = "systemPrompt.worthKnowing";

    private static readonly IReadOnlyList<string> MemberTools =
    [
        "mcp__team__get_help",
        "mcp__team__create_task",
        "mcp__team__update_task",
        "mcp__team__add_comment",
        "mcp__team__log_change",
    ];

    private static readonly IReadOnlyList<string> ManagerTools =
    [
        .. MemberTools,
        "mcp__team__list_tasks",
        "mcp__team__propose_sprint",
        "mcp__team__invite_agent",
    ];

    private static readonly IReadOnlyList<string> SecondBrainTools =
    [
        .. MemberTools,
        "mcp__team__memory",
        "mcp__team__propose_team_memory",
        "mcp__team__jobs",
        "mcp__team__propose_retro_changes",
        "mcp__team__list_tasks",
        "mcp__team__search",
    ];

    /// <summary>With the Task and log tools offered, the paragraph is sent and names each tool as offered.</summary>
    [Fact]
    public void Compose_TaskToolsOffered_IncludesWorthKnowing()
    {
        PromptPart part = Assert.Single(Parts(MemberTools), p => p.Source is PromptPartSource.Prompt { Key: Key });

        Assert.Contains("call mcp__team__log_change with a summary", part.Text, StringComparison.Ordinal); // contains-ok: one clause naming a substituted tool; the whole text is pinned by the goldens.
        Assert.Contains("feed=true on mcp__team__create_task or mcp__team__update_task", part.Text, StringComparison.Ordinal); // contains-ok: one clause naming substituted tools; the whole text is pinned by the goldens.
        Assert.Contains("one comment with mcp__team__add_comment", part.Text, StringComparison.Ordinal); // contains-ok: one clause naming a substituted tool; the whole text is pinned by the goldens.
        Assert.DoesNotContain("{{", part.Text, StringComparison.Ordinal);
    }

    /// <summary>With neither <c>update_task</c> nor <c>log_change</c> offered, no paragraph is sent.</summary>
    [Fact]
    public void Compose_NoTaskOrLogTool_OmitsWorthKnowing()
    {
        var parts = Parts(["mcp__team__get_help", "mcp__team__create_task", "mcp__team__add_comment"]);

        Assert.DoesNotContain(parts, p => p.Source is PromptPartSource.Prompt { Key: Key });
    }

    /// <summary>A tool that is not offered renders as the unavailable phrase, never a bare name or a token.</summary>
    [Fact]
    public void Compose_OnlyLogChangeOffered_RendersTheOthersUnavailable()
    {
        PromptPart part = Assert.Single(Parts(["mcp__team__get_help", "mcp__team__log_change"]), p => p.Source is PromptPartSource.Prompt { Key: Key });

        Assert.Contains("call mcp__team__log_change with a summary", part.Text, StringComparison.Ordinal); // contains-ok: one clause naming a substituted tool; the whole text is pinned by the goldens.
        Assert.Contains("(not available here; tell the Human)", part.Text, StringComparison.Ordinal); // contains-ok: the unavailable phrase; the whole text is pinned by the goldens.
        Assert.DoesNotContain("{{", part.Text, StringComparison.Ordinal);
    }

    /// <summary>The Task tool descriptions name the feed flag, and the comment and log descriptions explain what reaches the Feed.</summary>
    [Fact]
    public void TaskPrompts_NameTheFeedFlag()
    {
        Assert.Contains("Set feed to true when the Task is one you track for the Human", PromptCatalog.Get("tool.createTask.description").Default, StringComparison.Ordinal); // contains-ok: the added sentence of a long description; the whole text is pinned by toolDescriptions.txt.
        Assert.Contains("human_gate and feed are saved without waking anyone", PromptCatalog.Get("tool.updateTask.description").Default, StringComparison.Ordinal); // contains-ok: the amended list of a long description; the whole text is pinned by toolDescriptions.txt.
        Assert.Contains("Set feed to true to let the Human follow the Task", PromptCatalog.Get("tool.updateTask.description").Default, StringComparison.Ordinal); // contains-ok: the added sentence of a long description; the whole text is pinned by toolDescriptions.txt.
        Assert.Contains("the comment's first line also reaches the Human's Feed", PromptCatalog.Get("tool.addComment.description").Default, StringComparison.Ordinal); // contains-ok: the added sentence of a long description; the whole text is pinned by toolDescriptions.txt.
        Assert.Contains("Optionally pass sources, up to five", PromptCatalog.Get("tool.logChange.description").Default, StringComparison.Ordinal); // contains-ok: the added sentence of a long description; the whole text is pinned by toolDescriptions.txt.
    }

    /// <summary>The member, manager and Second Brain tool sets each compose a prompt that names every offered tool (the sets differ only in the tools offered).</summary>
    [Fact]
    public void ValidateSystemPrompt_MemberManagerAndSecondBrainToolSets_ReportsNoIssues()
    {
        Assert.Equal("Following items", PromptCatalog.Get(Key).Label);

        foreach (var tools in new[] { MemberTools, ManagerTools, SecondBrainTools })
        {
            string prompt = SystemPromptComposer.Compose(
                new Persona("Nova", "You are Nova."), new FakePromptSource(), "mcp__team__get_help", tools, [], string.Empty, null, SessionScope.Shared);

            Assert.Empty(PromptValidator.ValidateSystemPrompt(prompt, tools));
            Assert.Contains("The Human follows some notes and Tasks", prompt, StringComparison.Ordinal); // contains-ok: opening clause of the paragraph in the whole composed prompt; the text is pinned by the goldens.
        }
    }

    private static IReadOnlyList<PromptPart> Parts(IReadOnlyList<string> toolNames) =>
        SystemPromptComposer.ComposeParts(
            new Persona("Nova", "You are Nova."), new FakePromptSource(), "mcp__team__get_help", toolNames, [], string.Empty, memory: null, SessionScope.Shared);
}
