namespace Agency.Huddle.Tests.Acp;

using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Helpers;
using Agency.Huddle.Tests.Acp.Fakes;

/// <summary>Pins that a Helper's reply, gathered by <see cref="AdapterProcessHelperRunner"/>, keeps its segments a paragraph apart.</summary>
public sealed class HelperRunnerSegmentTests
{
    private const string Sid = "s";

    /// <summary>Text, a tool call, more text: the Helper's reply has a blank line where the tool call was.</summary>
    [Fact]
    public async Task TextToolText_JoinsWithABlankLine()
    {
        HelperTurn turn = await RunAsync(
            new MessageChunk(Sid, "Checking."),
            new ToolCallStarted(Sid, "t1", "Tool", ToolKind.Other, ToolCallStatus.InProgress, null),
            new MessageChunk(Sid, "Found it."));

        Assert.Equal("Checking.\n\nFound it.", turn.Text);
    }

    /// <summary>Chunks of one segment, and a leading tool call, add no separator at all.</summary>
    [Fact]
    public async Task OneSegmentAfterALeadingTool_AddsNoSeparator()
    {
        HelperTurn turn = await RunAsync(
            new ToolCallStarted(Sid, "t1", "Tool", ToolKind.Other, ToolCallStatus.InProgress, null),
            new MessageChunk(Sid, "Hel"),
            new MessageChunk(Sid, "lo"));

        Assert.Equal("Hello", turn.Text);
    }

    private static async Task<HelperTurn> RunAsync(params AgentEvent[] events)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeAgentSession session = new();
        session.EnqueueScriptedTurn(events);

        return await AdapterProcessHelperRunner.PromptAsync(session, new HelperPermissionHandler(), "go", ct);
    }
}
