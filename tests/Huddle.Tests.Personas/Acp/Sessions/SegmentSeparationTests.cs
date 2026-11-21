namespace Agency.Huddle.Tests.Acp.Sessions;

using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Acp.Sessions;
using Agency.Huddle.Contracts;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Acp.Sessions.Fakes;
using Agency.Huddle.Tests.Waiting;

/// <summary>
/// Pins how a Turn's streamed text is joined when the Agent speaks, works, then speaks again: the text
/// before and after the non-text updates (tool calls, thoughts, plans) is kept as separate paragraphs,
/// and the streamed draft and the posted Message agree on it.
/// </summary>
public sealed class SegmentSeparationTests
{
    private const string Sid = "s";

    private static readonly WorkItem Item = new("room-a", "Room A", "Bob", "hello", []);

    /// <summary>Text, a tool call, then more text: the two segments are a blank line apart, not run together.</summary>
    [Fact]
    public async Task TextToolText_JoinsWithABlankLine()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("Screenshots are done."), Tool("t1"), Text("I took five."));

        Assert.Equal("Screenshots are done.\n\nI took five.", Posted(owner));
    }

    /// <summary>The streamed draft is exactly the posted text, separator included.</summary>
    [Fact]
    public async Task TextToolText_DraftEqualsThePostedMessage()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("One."), Tool("t1"), Text("Two."));

        Assert.Equal(Posted(owner), Streamed(owner));
    }

    /// <summary>A first segment that already ends in one newline gets one more, so the gap is a blank line and not two.</summary>
    [Fact]
    public async Task FirstSegmentEndingInANewline_GetsJustEnoughNewlines()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A\n"), Tool("t1"), Text("B"));

        Assert.Equal("A\n\nB", Posted(owner));
    }

    /// <summary>A first segment that already ends in a blank line gets nothing added.</summary>
    [Fact]
    public async Task FirstSegmentEndingInABlankLine_AddsNothing()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A\n\n"), Tool("t1"), Text("B"));

        Assert.Equal("A\n\nB", Posted(owner));
    }

    /// <summary>Chunks of one segment concatenate exactly, including a chunk that starts with a space or a newline.</summary>
    [Fact]
    public async Task ChunksOfOneSegment_ConcatenateExactly()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("Hel"), Text("lo"), Text(" wor"), Text("ld\n"), Text("next"));

        Assert.Equal("Hello world\nnext", Posted(owner));
    }

    /// <summary>A thought between two texts breaks the segment as a tool call does.</summary>
    [Fact]
    public async Task TextThoughtText_JoinsWithABlankLine()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A."), new ThoughtChunk(Sid, "hmm"), Text("B."));

        Assert.Equal("A.\n\nB.", Posted(owner));
    }

    /// <summary>A plan update between two texts breaks the segment too.</summary>
    [Fact]
    public async Task TextPlanText_JoinsWithABlankLine()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A."), new PlanUpdated(Sid, []), Text("B."));

        Assert.Equal("A.\n\nB.", Posted(owner));
    }

    /// <summary>Several non-text updates in a row add one separator, not one each.</summary>
    [Fact]
    public async Task SeveralUpdatesBetween_AddOneSeparator()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A."), Tool("t1"), Tool("t2"), new ThoughtChunk(Sid, "x"), Text("B."));

        Assert.Equal("A.\n\nB.", Posted(owner));
    }

    /// <summary>A Turn that opens with a tool call has no leading separator before its first text.</summary>
    [Fact]
    public async Task ToolFirst_NoLeadingSeparator()
    {
        FakeRoomSessionOwner owner = await RunAsync(Tool("t1"), Text("Done."));

        Assert.Equal("Done.", Posted(owner));
        Assert.Equal("Done.", Streamed(owner));
    }

    /// <summary>A tool call after the last text adds nothing to the end.</summary>
    [Fact]
    public async Task TrailingTool_AddsNothing()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("Done."), Tool("t1"));

        Assert.Equal("Done.", Posted(owner));
    }

    /// <summary>An empty chunk after a tool call does not use up the break: the separator comes with the next real text.</summary>
    [Fact]
    public async Task EmptyChunkAfterATool_DoesNotConsumeOrCreateASeparator()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A."), Tool("t1"), Text(string.Empty), Text("B."));

        Assert.Equal("A.\n\nB.", Posted(owner));
    }

    /// <summary>An empty chunk with no tool call in sight adds nothing.</summary>
    [Fact]
    public async Task EmptyChunkInsideASegment_AddsNothing()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A"), Text(string.Empty), Text("B"));

        Assert.Equal("AB", Posted(owner));
    }

    /// <summary>A usage update arriving mid-sentence is not a break.</summary>
    [Fact]
    public async Task UsageUpdateMidSegment_IsNotABreak()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("Hel"), new UsageUpdated(Sid, 1000, 10), Text("lo"));

        Assert.Equal("Hello", Posted(owner));
    }

    /// <summary>Three segments get two separators, and the draft still equals the posted text.</summary>
    [Fact]
    public async Task ThreeSegments_GetTwoSeparators()
    {
        FakeRoomSessionOwner owner = await RunAsync(Text("A."), Tool("t1"), Text("B."), Tool("t2"), Text("C."));

        Assert.Equal("A.\n\nB.\n\nC.", Posted(owner));
        Assert.Equal("A.\n\nB.\n\nC.", Streamed(owner));
    }

    private static MessageChunk Text(string text) => new(Sid, text);

    private static ToolCallStarted Tool(string id) => new(Sid, id, "Tool", ToolKind.Other, ToolCallStatus.InProgress, null);

    /// <summary>Runs one Turn that publishes <paramref name="events"/> in order and waits for its final delta.</summary>
    /// <param name="events">What the Adapter streams during the Turn.</param>
    private static async Task<FakeRoomSessionOwner> RunAsync(params AgentEvent[] events)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeAgentSession session = new();
        session.EnqueueScriptedTurn(events);
        FakeRoomSessionOwner owner = new();
        await using RoomSessionHarness harness = RoomSessionHarness.Create(owner, RoomSessionHarness.FixedOpen(session), new() { RoomId = null });
        harness.Room.Enqueue(new QueuedWork(1, Item));

        await Eventually.UntilAsync(() => owner.Written.OfType<MessageDelta>().Any(delta => delta.IsFinal), ct, timeout: TestBudgets.Standard);

        return owner;
    }

    /// <summary>The text of the single Message the Turn posted.</summary>
    /// <param name="owner">The owner the Turn wrote to.</param>
    private static string Posted(FakeRoomSessionOwner owner) => Assert.Single(owner.Written.OfType<PostMessage>()).Text;

    /// <summary>Everything the page was sent as streamed text, in order.</summary>
    /// <param name="owner">The owner the Turn wrote to.</param>
    private static string Streamed(FakeRoomSessionOwner owner) =>
        string.Concat(owner.Written.OfType<MessageDelta>().Where(static delta => !delta.IsFinal).Select(static delta => delta.Text));
}
