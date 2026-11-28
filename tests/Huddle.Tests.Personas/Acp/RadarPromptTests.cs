using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Prompts;
using Agency.Huddle.Tests.Acp.Fakes;

namespace Agency.Huddle.Tests.Acp;

/// <summary>
/// The "Radar" paragraph (Feed spec §6.15): sent only when the session offers <c>radar</c>, with the tool's prefixed name
/// substituted, because an Adapter can defer the tool's own description and a real Agent then never called it.
/// </summary>
public sealed class RadarPromptTests
{
    private const string Key = "systemPrompt.radar";

    /// <summary>With <c>radar</c> offered, the paragraph is sent after the Following items one and names the tool as offered.</summary>
    [Fact]
    public void Compose_RadarOffered_IncludesTheParagraphAfterFollowingItems()
    {
        IReadOnlyList<PromptPart> parts = Parts(["mcp__team__get_help", "mcp__team__update_task", "mcp__team__radar"]);

        PromptPart part = Assert.Single(parts, p => p.Source is PromptPartSource.Prompt { Key: Key });
        Assert.Equal("Radar", PromptCatalog.Get(Key).Label);
        Assert.Contains("put it there with mcp__team__radar.", part.Text, StringComparison.Ordinal); // contains-ok: one clause naming the substituted tool; the whole text is pinned by the goldens.
        Assert.DoesNotContain("{{", part.Text, StringComparison.Ordinal);
        int following = IndexOf(parts, "systemPrompt.worthKnowing");
        Assert.Equal(following + 1, IndexOf(parts, Key));
    }

    /// <summary>Without <c>radar</c> offered, no paragraph is sent, so a session without the tool reads what it read before.</summary>
    [Fact]
    public void Compose_RadarNotOffered_OmitsTheParagraph()
    {
        IReadOnlyList<PromptPart> parts = Parts(["mcp__team__get_help", "mcp__team__update_task"]);

        Assert.DoesNotContain(parts, p => p.Source is PromptPartSource.Prompt { Key: Key });
    }

    /// <summary>The composed prompt with the radar offered names every offered tool and leaves no issue for the validator.</summary>
    [Fact]
    public void ValidateSystemPrompt_RadarOffered_ReportsNoIssues()
    {
        IReadOnlyList<string> tools = ["mcp__team__get_help", "mcp__team__create_task", "mcp__team__update_task", "mcp__team__radar"];

        string prompt = SystemPromptComposer.Compose(
            new Persona("Nova", "You are Nova."), new FakePromptSource(), "mcp__team__get_help", tools, [], string.Empty, null, SessionScope.Shared);

        Assert.Empty(PromptValidator.ValidateSystemPrompt(prompt, tools));
    }

    private static int IndexOf(IReadOnlyList<PromptPart> parts, string key)
    {
        for (int index = 0; index < parts.Count; index++)
        {
            if (parts[index].Source is PromptPartSource.Prompt prompt && string.Equals(prompt.Key, key, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static IReadOnlyList<PromptPart> Parts(IReadOnlyList<string> toolNames) =>
        SystemPromptComposer.ComposeParts(
            new Persona("Nova", "You are Nova."), new FakePromptSource(), "mcp__team__get_help", toolNames, [], string.Empty, memory: null, SessionScope.Shared);
}
