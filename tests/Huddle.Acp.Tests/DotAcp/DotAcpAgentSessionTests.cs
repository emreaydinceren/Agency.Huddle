namespace Agency.Huddle.Acp.Tests.DotAcp;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.Acp.DotAcp;
using Agency.Huddle.Acp.Hosting;
using Agency.Huddle.Acp.Tests.Fakes;
using StreamJsonRpc.Protocol;
using Xunit;

public sealed class DotAcpAgentSessionTests
{
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_SendsSingleTextContentBlock()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            _ = await harness.Session.PromptAsync("hello", cancellationToken);

            JsonObject prompt = await harness.Launcher.Agent.WaitForAsync("session/prompt", TimeSpan.FromSeconds(2));
            JsonNode parameters = prompt["params"]!;
            Assert.Equal("sess-1", (string?)parameters["sessionId"]);
            JsonArray promptBlocks = Assert.IsType<JsonArray>(parameters["prompt"]);
            Assert.Single(promptBlocks);
            Assert.Equal("text", (string?)promptBlocks[0]!["type"]);
            Assert.Equal("hello", (string?)promptBlocks[0]!["text"]);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>A text-only <see cref="AgentPrompt"/> sends exactly the one text block the string overload always has.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_TextOnlyAgentPrompt_SendsSingleTextContentBlock()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            _ = await harness.Session.PromptAsync(new AgentPrompt("hello"), cancellationToken);

            JsonObject prompt = await harness.Launcher.Agent.WaitForAsync("session/prompt", TimeSpan.FromSeconds(2));
            JsonArray promptBlocks = Assert.IsType<JsonArray>(prompt["params"]!["prompt"]);
            Assert.Single(promptBlocks);
            Assert.Equal("text", (string?)promptBlocks[0]!["type"]);
            Assert.Equal("hello", (string?)promptBlocks[0]!["text"]);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>An empty block list is the same as none: still exactly one text block on the wire.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_EmptyBlockList_SendsSingleTextContentBlock()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            _ = await harness.Session.PromptAsync(new AgentPrompt("hello", []), cancellationToken);

            JsonObject prompt = await harness.Launcher.Agent.WaitForAsync("session/prompt", TimeSpan.FromSeconds(2));
            JsonArray promptBlocks = Assert.IsType<JsonArray>(prompt["params"]!["prompt"]);
            Assert.Single(promptBlocks);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>
    /// An image block arrives after the text, as <c>type:"image"</c> with the base64 of the bytes,
    /// the MIME type, and no <c>uri</c> value: <c>claude-agent-acp</c> drops an image that has only a
    /// <c>uri</c>, so the bytes must travel in <c>data</c> (design D-3).
    /// </summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_ImageBlock_SendsTextThenBase64Image()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            byte[] bytes = [0x41, 0x42, 0x43];
            AgentPrompt prompt = new("look at this", [new AgentImageBlock("image/png", bytes)]);

            _ = await harness.Session.PromptAsync(prompt, cancellationToken);

            JsonObject request = await harness.Launcher.Agent.WaitForAsync("session/prompt", TimeSpan.FromSeconds(2));
            JsonArray promptBlocks = Assert.IsType<JsonArray>(request["params"]!["prompt"]);
            Assert.Equal(2, promptBlocks.Count);
            Assert.Equal("text", (string?)promptBlocks[0]!["type"]);
            Assert.Equal("look at this", (string?)promptBlocks[0]!["text"]);
            Assert.Equal("image", (string?)promptBlocks[1]!["type"]);
            Assert.Equal("QUJD", (string?)promptBlocks[1]!["data"]);
            Assert.Equal("image/png", (string?)promptBlocks[1]!["mimeType"]);
            Assert.Null((string?)promptBlocks[1]!["uri"]);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>A text resource arrives as <c>type:"resource"</c> carrying the URI, the MIME type and the text.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_TextResourceBlock_SendsEmbeddedResource()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            AgentPrompt prompt = new("read it", [new AgentTextResourceBlock("file:///E:/a%20b/n.md", "text/markdown", "# t")]);

            _ = await harness.Session.PromptAsync(prompt, cancellationToken);

            JsonObject request = await harness.Launcher.Agent.WaitForAsync("session/prompt", TimeSpan.FromSeconds(2));
            JsonArray promptBlocks = Assert.IsType<JsonArray>(request["params"]!["prompt"]);
            Assert.Equal(2, promptBlocks.Count);
            Assert.Equal("resource", (string?)promptBlocks[1]!["type"]);
            JsonObject resource = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(promptBlocks[1])["resource"]);
            Assert.Equal("file:///E:/a%20b/n.md", (string?)resource["uri"]);
            Assert.Equal("text/markdown", (string?)resource["mimeType"]);
            Assert.Equal("# t", (string?)resource["text"]);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>
    /// A blob resource arrives as <c>type:"resource"</c> carrying the URI, the MIME type and the base64 of
    /// the bytes in <c>blob</c>, and no <c>text</c>: the resource object's keys are exactly
    /// <c>uri</c>, <c>mimeType</c> and <c>blob</c> (Spec §3 "Block").
    /// </summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_BlobBlock_SentAsEmbeddedBlobResource()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            byte[] bytes = [0x25, 0x50, 0x44, 0x46];
            AgentPrompt prompt = new("see attached", [new AgentBlobResourceBlock("file:///E:/r.pdf", "application/pdf", bytes)]);

            _ = await harness.Session.PromptAsync(prompt, cancellationToken);

            JsonObject request = await harness.Launcher.Agent.WaitForAsync("session/prompt", TimeSpan.FromSeconds(2));
            JsonArray promptBlocks = Assert.IsType<JsonArray>(request["params"]!["prompt"]);
            Assert.Equal(2, promptBlocks.Count);
            Assert.Equal("text", (string?)promptBlocks[0]!["type"]);
            Assert.Equal("see attached", (string?)promptBlocks[0]!["text"]);
            Assert.Equal("resource", (string?)promptBlocks[1]!["type"]);
            JsonObject resource = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(promptBlocks[1])["resource"]);
            Assert.Equal("file:///E:/r.pdf", (string?)resource["uri"]);
            Assert.Equal("application/pdf", (string?)resource["mimeType"]);
            Assert.Equal("JVBERg==", (string?)resource["blob"]);
            Assert.Null(resource["text"]);
            string[] keys = [.. resource.Select(pair => pair.Key).Where(key => key is not ("_meta" or "annotations")).Order(StringComparer.Ordinal)];
            Assert.Equal(["blob", "mimeType", "uri"], keys);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Several blocks keep the order they were given in, after the text.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_TwoImageBlocks_KeepsGivenOrder()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            AgentPrompt prompt = new(
                "two",
                [new AgentImageBlock("image/png", new byte[] { 1 }), new AgentImageBlock("image/jpeg", new byte[] { 2 })]);

            _ = await harness.Session.PromptAsync(prompt, cancellationToken);

            JsonObject request = await harness.Launcher.Agent.WaitForAsync("session/prompt", TimeSpan.FromSeconds(2));
            JsonArray promptBlocks = Assert.IsType<JsonArray>(request["params"]!["prompt"]);
            Assert.Equal(["text", "image", "image"], promptBlocks.Select(block => (string?)block!["type"]));
            Assert.Equal("image/png", (string?)promptBlocks[1]!["mimeType"]);
            Assert.Equal("image/jpeg", (string?)promptBlocks[2]!["mimeType"]);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>The string overload on the interface sends the same single text block as an <see cref="AgentPrompt"/> would.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_StringOverload_DelegatesToAgentPrompt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        FakeAgentSession session = new() { OnPrompt = _ => Task.FromResult(new PromptResult(StopReason.EndTurn)) };

        _ = await ((IAgentSession)session).PromptAsync("hello", cancellationToken);

        AgentPrompt received = Assert.Single(session.AgentPrompts);
        Assert.Equal("hello", received.Text);
        Assert.Null(received.Blocks);
    }

    [Fact(Timeout = 10000)]
    public async Task PromptAsync_ReturnsMappedStopReason()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = _ => Task.FromResult("max_tokens");

            PromptResult result = await harness.Session.PromptAsync("hello", cancellationToken);

            Assert.Equal(StopReason.MaxTokens, result.StopReason);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task PromptAsync_StreamsChunksInOrder_ThenTurnCompleted()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                await context.SendTextChunkAsync("a").ConfigureAwait(false);
                await context.SendTextChunkAsync("b").ConfigureAwait(false);
                await context.SendTextChunkAsync("c").ConfigureAwait(false);
                return "end_turn";
            };

            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", cancellationToken);
            List<AgentEvent> events = await DotAcpAgentSessionTests.ReadUntilTurnCompletedAsync(
                harness.Session.Events, cancellationToken);
            PromptResult result = await promptTask;

            Assert.Equal(
                new AgentEvent[]
                {
                    new MessageChunk("sess-1", "a"),
                    new MessageChunk("sess-1", "b"),
                    new MessageChunk("sess-1", "c"),
                    new TurnCompleted("sess-1", StopReason.EndTurn),
                },
                events);
            Assert.Equal(StopReason.EndTurn, result.StopReason);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task PromptAsync_ThoughtAndToolCallEvents_ArePublished()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                await context.SendThoughtChunkAsync("thinking").ConfigureAwait(false);
                await context.SendToolCallAsync("call-1", "Read note.txt", "read", "pending").ConfigureAwait(false);
                await context.SendToolCallUpdateAsync("call-1", "completed").ConfigureAwait(false);
                return "end_turn";
            };

            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", cancellationToken);
            List<AgentEvent> events = await DotAcpAgentSessionTests.ReadUntilTurnCompletedAsync(
                harness.Session.Events, cancellationToken);
            _ = await promptTask;

            ThoughtChunk thought = Assert.IsType<ThoughtChunk>(events[0]);
            Assert.Equal("thinking", thought.Text);

            ToolCallStarted started = Assert.IsType<ToolCallStarted>(events[1]);
            Assert.Equal(ToolKind.Read, started.Kind);
            Assert.Equal(ToolCallStatus.Pending, started.Status);

            ToolCallUpdated updated = Assert.IsType<ToolCallUpdated>(events[2]);
            Assert.Equal(ToolCallStatus.Completed, updated.Status);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task PromptAsync_WhileInFlight_ThrowsInvalidOperation()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        TaskCompletionSource gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            harness.Launcher.Agent.OnPrompt = async _ =>
            {
                await gate.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "end_turn";
            };

            Task<PromptResult> firstPrompt = harness.Session.PromptAsync("hello", cancellationToken);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => harness.Session.PromptAsync("hello again", cancellationToken));

            gate.TrySetResult();
            _ = await firstPrompt.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        finally
        {
            gate.TrySetResult();
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task PromptAsync_PermissionRequest_RoutedToSessionHandler_AgentReceivesOptionId()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Handler.Decision = new SelectedDecision("always");
            JsonObject? outcome = null;
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                outcome = await context.RequestPermissionAsync(
                    DotAcpAgentSessionTests.CreateToolCall("call-1"),
                    DotAcpAgentSessionTests.CreatePermissionOptions()).ConfigureAwait(false);
                return "end_turn";
            };

            PromptResult result = await harness.Session.PromptAsync("hello", cancellationToken);

            Assert.Equal(StopReason.EndTurn, result.StopReason);
            Assert.NotNull(outcome);
            Assert.Equal("always", (string?)outcome!["optionId"]);
            PermissionRequestContext request = Assert.Single(harness.Handler.Requests);
            Assert.Equal(ToolKind.Edit, request.ToolCall.Kind);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task PromptAsync_TwoConcurrentPermissionRequests_BothAnswered()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            JsonObject? outcomeOne = null;
            JsonObject? outcomeTwo = null;
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                Task<JsonObject> requestOne = context.RequestPermissionAsync(
                    DotAcpAgentSessionTests.CreateToolCall("call-1"),
                    DotAcpAgentSessionTests.CreatePermissionOptions());
                Task<JsonObject> requestTwo = context.RequestPermissionAsync(
                    DotAcpAgentSessionTests.CreateToolCall("call-2"),
                    DotAcpAgentSessionTests.CreatePermissionOptions());

                JsonObject[] outcomes = await Task.WhenAll(requestOne, requestTwo).ConfigureAwait(false);
                outcomeOne = outcomes[0];
                outcomeTwo = outcomes[1];
                return "end_turn";
            };

            _ = await harness.Session.PromptAsync("hello", cancellationToken);

            Assert.NotNull(outcomeOne);
            Assert.NotNull(outcomeTwo);
            Assert.Equal("selected", (string?)outcomeOne!["outcome"]);
            Assert.Equal("selected", (string?)outcomeTwo!["outcome"]);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task CancelAsync_SendsSessionCancelNotification()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                await context.SendTextChunkAsync("a").ConfigureAwait(false);
                await context.WaitForCancelAsync().WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "cancelled";
            };

            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", cancellationToken);
            AgentEvent firstEvent = await harness.Session.Events.ReadAsync(cancellationToken).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            Assert.Equal(new MessageChunk("sess-1", "a"), firstEvent);

            await harness.Session.CancelAsync(cancellationToken);

            JsonObject cancelMessage = await harness.Launcher.Agent.WaitForAsync("session/cancel", TimeSpan.FromSeconds(2));
            Assert.Equal("sess-1", (string?)cancelMessage["params"]!["sessionId"]);

            _ = await promptTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task CancelAsync_PromptReturnsCancelled()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                await context.SendTextChunkAsync("a").ConfigureAwait(false);
                await context.WaitForCancelAsync().WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "cancelled";
            };

            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", cancellationToken);
            _ = await harness.Session.Events.ReadAsync(cancellationToken).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            await harness.Session.CancelAsync(cancellationToken);
            PromptResult result = await promptTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            JsonObject cancelMessage = await harness.Launcher.Agent.WaitForAsync("session/cancel", TimeSpan.FromSeconds(2));
            Assert.Equal("sess-1", (string?)cancelMessage["params"]!["sessionId"]);
            Assert.Equal(StopReason.Cancelled, result.StopReason);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task CancelAsync_PendingPermission_AnsweredWithCancelledOutcome()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        TaskCompletionSource gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Handler.Gate = gate;
        try
        {
            JsonObject? outcome = null;
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                outcome = await context.RequestPermissionAsync(
                    DotAcpAgentSessionTests.CreateToolCall("call-1"),
                    DotAcpAgentSessionTests.CreatePermissionOptions()).ConfigureAwait(false);
                await context.WaitForCancelAsync().WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "cancelled";
            };

            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", cancellationToken);

            await DotAcpAgentSessionTests.WaitUntilAsync(
                () => harness.Handler.Requests.Count > 0, TimeSpan.FromSeconds(5), cancellationToken);

            await harness.Session.CancelAsync(cancellationToken);
            PromptResult result = await promptTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            Assert.NotNull(outcome);
            Assert.Equal("cancelled", (string?)outcome!["outcome"]);
            Assert.Equal(StopReason.Cancelled, result.StopReason);
            Assert.False(gate.Task.IsCompleted);
        }
        finally
        {
            gate.TrySetResult();
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task CancelAsync_WhenIdle_IsNoOp()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            await harness.Session.CancelAsync(cancellationToken);

            Assert.DoesNotContain(
                harness.Launcher.Agent.Received,
                message => string.Equals((string?)message["method"], "session/cancel", StringComparison.Ordinal));
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>A cancel that lands after the prompt is registered and before it is sent must not be lost: the Agent ignores a
    /// session/cancel that arrives with no prompt running, so the prompt is never sent.</summary>
    [Fact(Timeout = 10000)]
    public async Task CancelAsync_BeforeThePromptIsSent_ThePromptIsNeverSent()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            Task? cancel = null;
            CancellingBlocks blocks = new(() => cancel = harness.Session.CancelAsync(cancellationToken));

            PromptResult result = await harness.Session.PromptAsync(new AgentPrompt("hello", blocks), cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            Assert.NotNull(cancel);
            await cancel;
            Assert.Equal(StopReason.Cancelled, result.StopReason);
            Assert.Equal(new TurnCompleted("sess-1", StopReason.Cancelled), await harness.Session.Events.ReadAsync(cancellationToken));
            _ = await harness.Launcher.Agent.WaitForAsync("session/cancel", TimeSpan.FromSeconds(2));
            Assert.DoesNotContain(
                harness.Launcher.Agent.Received,
                message => string.Equals((string?)message["method"], "session/prompt", StringComparison.Ordinal));
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>A cancel made straight after the prompt call returns reaches the Agent after the prompt, never ahead of it.</summary>
    [Fact(Timeout = 10000)]
    public async Task CancelAsync_StraightAfterTheSend_ReachesTheAgentAfterThePrompt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                await context.WaitForCancelAsync().WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "cancelled";
            };

            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", cancellationToken);
            await harness.Session.CancelAsync(cancellationToken);
            PromptResult result = await promptTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            Assert.Equal(StopReason.Cancelled, result.StopReason);
            List<string?> methods = [.. harness.Launcher.Agent.Received.Select(message => (string?)message["method"])];
            Assert.InRange(methods.IndexOf("session/prompt"), 0, methods.IndexOf("session/cancel") - 1);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>The send is started under the lock <c>CancelAsync</c> takes, so a cancel made while the prompt is being put on
    /// the wire waits for it. Without that, a cancel could read "not cancelled" as already settled and write its
    /// session/cancel around a send still being started. JSON-RPC serialises session/prompt on the sending thread and traces
    /// it there, so the trace is where a second thread calls <c>CancelAsync</c>; the send goes on only once that thread has
    /// returned or is blocked.</summary>
    [Fact(Timeout = 10000)]
    public async Task CancelAsync_WhileThePromptIsBeingSent_WaitsForTheSend()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using PromptSendHook hook = new();
        await using TracedSession traced = await TracedSession.CreateAsync(hook, cancellationToken);
        traced.Launcher.Agent.OnPrompt = async context =>
        {
            await context.WaitForCancelAsync().WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
            return "cancelled";
        };
        Task? cancel = null;
        bool? cancelReturnedDuringTheSend = null;
        Thread cancelling = new(() => cancel = traced.Session.CancelAsync(cancellationToken)) { IsBackground = true };
        int sendingThread = Environment.CurrentManagedThreadId;
        int? serialisingThread = null;
        hook.Sending = () =>
        {
            serialisingThread = Environment.CurrentManagedThreadId;
            cancelling.Start();
            _ = SpinWait.SpinUntil(() => !cancelling.IsAlive || (cancelling.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0, TimeSpan.FromSeconds(5));
            cancelReturnedDuringTheSend = !cancelling.IsAlive;
        };

        Task<PromptResult> promptTask = traced.Session.PromptAsync(new AgentPrompt("hello"), cancellationToken);

        // Both must hold, or the hook proved nothing: it ran, on this thread, inside the call above.
        Assert.Equal(sendingThread, serialisingThread);
        Assert.True(cancelling.Join(TimeSpan.FromSeconds(5)));
        Assert.False(cancelReturnedDuringTheSend);
        Assert.NotNull(cancel);
        await cancel.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        Assert.Equal(StopReason.Cancelled, (await promptTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken)).StopReason);
    }

    /// <summary>A caller whose token is cancelled without a CancelAsync that took effect (a Stop that ran before the prompt
    /// was registered) still gets the Agent told, once.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_CallerTokenCancelledAfterTheSend_TellsTheAgentOnce()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                started.SetResult();
                await context.WaitForCancelAsync().WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "cancelled";
            };
            using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            await harness.Session.CancelAsync(cancellationToken);

            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", caller.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            await caller.CancelAsync();

            // Only a session/cancel lets this Agent answer in time: the token alone does not end the call.
            PromptResult result = await promptTask.WaitAsync(TimeSpan.FromSeconds(3), cancellationToken);

            Assert.Equal(StopReason.Cancelled, result.StopReason);
            Assert.Single(
                harness.Launcher.Agent.Received,
                message => string.Equals((string?)message["method"], "session/cancel", StringComparison.Ordinal));
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>The ordinary Stop, CancelAsync and then the caller's token, still sends exactly one session/cancel.</summary>
    [Fact(Timeout = 10000)]
    public async Task CancelAsync_ThenCallerTokenCancelled_SendsOneSessionCancel()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
            harness.Launcher.Agent.OnPrompt = async context =>
            {
                started.SetResult();
                await answer.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "cancelled";
            };
            using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", caller.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            await harness.Session.CancelAsync(cancellationToken);
            await caller.CancelAsync();
            answer.SetResult();
            _ = await promptTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            Assert.Single(
                harness.Launcher.Agent.Received,
                message => string.Equals((string?)message["method"], "session/cancel", StringComparison.Ordinal));
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>
    /// A prompt gets one <c>session/cancel</c> however the cancels are ordered: a <c>CancelAsync</c> that follows the
    /// caller's token, or an earlier <c>CancelAsync</c>, sends nothing more. The close is the barrier: the Agent has
    /// read everything written before it once it answers.
    /// </summary>
    [Theory(Timeout = 10000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelAsync_AfterACancelAlreadyDue_SendsNoSecondSessionCancel(bool callerTokenFirst)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        TaskCompletionSource answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            harness.Launcher.Agent.OnPrompt = async _ =>
            {
                started.SetResult();
                await answer.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false);
                return "cancelled";
            };
            using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", caller.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            if (callerTokenFirst)
            {
                await caller.CancelAsync();
            }
            else
            {
                await harness.Session.CancelAsync(cancellationToken);
            }

            await harness.Session.CancelAsync(cancellationToken);
            Assert.True(((DotAcpAgentSession)harness.Session).PromptCancellation.IsCancellationRequested);
            answer.SetResult();
            _ = await promptTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            Assert.True(await harness.Session.TryCloseAsync());

            Assert.Single(
                harness.Launcher.Agent.Received,
                message => string.Equals((string?)message["method"], "session/cancel", StringComparison.Ordinal));
        }
        finally
        {
            answer.TrySetResult();
            await harness.DisposeAsync();
        }
    }

    /// <summary>
    /// An Agent that ignores <c>session/cancel</c> cannot keep a cancelled prompt open: the call ends as cancelled, the
    /// session is abandoned and takes no second prompt, and the close it then sends is confirmed. Covers both ways of
    /// cancelling: <c>CancelAsync</c> and the caller's own token.
    /// </summary>
    [Theory(Timeout = 30000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PromptAsync_AgentIgnoresCancel_AbandonsTheSession(bool viaCancelAsync)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken, TimeSpan.FromMilliseconds(300));
        TaskCompletionSource answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            harness.Launcher.Agent.OnPrompt = async _ =>
            {
                started.SetResult();
                await answer.Task.ConfigureAwait(false);
                return "end_turn";
            };
            using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Task<PromptResult> promptTask = harness.Session.PromptAsync("hello", caller.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

            if (viaCancelAsync)
            {
                await harness.Session.CancelAsync(cancellationToken);
            }
            else
            {
                await caller.CancelAsync();
            }

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => promptTask.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken));

            Assert.True(harness.Session.IsAbandoned);
            Assert.True(((DotAcpAgentSession)harness.Session).PromptCancellation.IsCancellationRequested);
            await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Session.PromptAsync("again", cancellationToken));
            Assert.Single(
                harness.Launcher.Agent.Received,
                message => string.Equals((string?)message["method"], "session/prompt", StringComparison.Ordinal));
            Assert.True(await harness.Session.TryCloseAsync());
        }
        finally
        {
            answer.TrySetResult();
            await harness.DisposeAsync();
        }
    }

    /// <summary>An Agent that refuses <c>session/close</c> is not reported as having confirmed it.</summary>
    [Fact(Timeout = 10000)]
    public async Task TryCloseAsync_AgentRefusesTheClose_ReturnsFalse()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnSessionClose = _ => throw new FakeRpcError(-32601, "Method not found: session/close");

            Assert.False(await harness.Session.TryCloseAsync());
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task PromptAsync_AgentError_ThrowsAgentException()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = _ => throw new FakeRpcError(-32603, "boom");

            AgentException exception = await Assert.ThrowsAsync<AgentException>(
                () => harness.Session.PromptAsync("hello", cancellationToken));

            Assert.Contains("boom", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Spec §4: <c>session/prompt</c> failing with <c>-32000</c> (authRequired) surfaces as an authentication exception that carries the adapter's own message and no auth methods.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_AuthRequired_ThrowsAuthenticationRequired()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = _ => throw new FakeRpcError(-32000, "Run /login to sign in again.");

            AgentAuthenticationRequiredException exception = await Assert.ThrowsAsync<AgentAuthenticationRequiredException>(
                () => harness.Session.PromptAsync("hello", cancellationToken));

            Assert.Equal("Run /login to sign in again.", exception.Message);
            Assert.Empty(exception.AuthMethods);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Spec §4: only <c>-32000</c> is an authentication failure; any other RPC error stays a plain <see cref="AgentException"/> and not the authentication subtype.</summary>
    [Fact(Timeout = 10000)]
    public async Task PromptAsync_OtherRpcError_StillAgentException()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = _ => throw new FakeRpcError(-32603, "internal failure");

            AgentException exception = await Assert.ThrowsAsync<AgentException>(
                () => harness.Session.PromptAsync("hello", cancellationToken));

            Assert.IsNotType<AgentAuthenticationRequiredException>(exception);
            Assert.Contains("internal failure", exception.Message, StringComparison.Ordinal); // contains-ok: the host prefixes the adapter's text with "session/prompt failed:".
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task AgentClosesStdout_PromptFaultsWithAgentDisconnected_AndChannelCompletes()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnPrompt = context =>
            {
                harness.Launcher.Agent.CloseOutput();
                return Task.FromResult("end_turn");
            };

            await Assert.ThrowsAsync<AgentDisconnectedException>(
                () => harness.Session.PromptAsync("hello", cancellationToken));

            await Assert.ThrowsAsync<AgentDisconnectedException>(
                () => harness.Session.Events.Completion.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken));
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact(Timeout = 10000)]
    public async Task DisposeAsync_CompletesChannel_AndUnregisters()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            ChannelReader<AgentEvent> events = harness.Session.Events;
            string sessionId = harness.Session.SessionId;

            await harness.Session.DisposeAsync();

            await events.Completion.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken);
            Assert.True(events.Completion.IsCompletedSuccessfully);

            JsonObject update = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = "session/update",
                ["params"] = new JsonObject
                {
                    ["sessionId"] = sessionId,
                    ["update"] = new JsonObject
                    {
                        ["sessionUpdate"] = "agent_message_chunk",
                        ["content"] = new JsonObject
                        {
                            ["type"] = "text",
                            ["text"] = "after dispose",
                        },
                    },
                },
            };
            await harness.Launcher.Agent.WriteMessageAsync(update);
            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);

            Assert.False(events.TryRead(out _));
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Spec §6.8: disposal sends exactly one <c>session/close</c> carrying the session id.</summary>
    [Fact(Timeout = 10000)]
    public async Task DisposeAsync_SendsSessionCloseWithSessionId()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        string sessionId = harness.Session.SessionId;
        try
        {
            await harness.Session.DisposeAsync();

            JsonObject closeMessage = await harness.Launcher.Agent.WaitForAsync("session/close", TimeSpan.FromSeconds(2));
            Assert.Equal(sessionId, (string?)closeMessage["params"]!["sessionId"]);

            int closeCount = harness.Launcher.Agent.Received.Count(
                message => string.Equals((string?)message["method"], "session/close", StringComparison.Ordinal));
            Assert.Equal(1, closeCount);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Spec §6.8: a failing <c>session/close</c> is a courtesy, never a condition of our own teardown - disposal still completes.</summary>
    [Fact(Timeout = 10000)]
    public async Task DisposeAsync_SessionCloseFails_DisposalStillCompletes()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            harness.Launcher.Agent.OnSessionClose = _ => throw new FakeRpcError(-32603, "close failed");

            await harness.Session.DisposeAsync();

            await harness.Session.Events.Completion.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken);
            Assert.True(harness.Session.Events.Completion.IsCompletedSuccessfully);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Spec §6.8: the <c>disposed</c> flag is the idempotency guard - a second disposal sends nothing further.</summary>
    [Fact(Timeout = 10000)]
    public async Task DisposeAsync_CalledTwice_SendsSessionCloseOnlyOnce()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            await harness.Session.DisposeAsync();
            _ = await harness.Launcher.Agent.WaitForAsync("session/close", TimeSpan.FromSeconds(2));

            await harness.Session.DisposeAsync();

            int closeCount = harness.Launcher.Agent.Received.Count(
                message => string.Equals((string?)message["method"], "session/close", StringComparison.Ordinal));
            Assert.Equal(1, closeCount);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Spec §6.8: disposal is bounded by a short timeout when the peer never answers <c>session/close</c>.</summary>
    [Fact(Timeout = 10000)]
    public async Task DisposeAsync_SessionCloseNeverAnswered_CompletesWithinBound()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Harness harness = await Harness.CreateAsync(cancellationToken);
        try
        {
            TaskCompletionSource<JsonObject> neverCompletes = new TaskCompletionSource<JsonObject>();
            harness.Launcher.Agent.OnSessionClose = _ => neverCompletes.Task;

            Stopwatch stopwatch = Stopwatch.StartNew();
            await harness.Session.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            stopwatch.Stop();

            Assert.True(
                stopwatch.Elapsed < TimeSpan.FromSeconds(5),
                $"Disposal took {stopwatch.Elapsed}, expected it bounded by the 2s session/close timeout.");
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    private static JsonObject CreateToolCall(string toolCallId)
    {
        return new JsonObject
        {
            ["toolCallId"] = toolCallId,
            ["title"] = "Write hello.txt",
            ["kind"] = "edit",
            ["status"] = "pending",
        };
    }

    private static JsonObject[] CreatePermissionOptions()
    {
        return new JsonObject[]
        {
            new JsonObject { ["optionId"] = "allow", ["name"] = "Allow once", ["kind"] = "allow_once" },
            new JsonObject { ["optionId"] = "always", ["name"] = "Allow always", ["kind"] = "allow_always" },
            new JsonObject { ["optionId"] = "reject", ["name"] = "Reject", ["kind"] = "reject_once" },
        };
    }

    private static async Task<List<AgentEvent>> ReadUntilTurnCompletedAsync(
        ChannelReader<AgentEvent> reader, CancellationToken cancellationToken)
    {
        List<AgentEvent> events = new List<AgentEvent>();
        using CancellationTokenSource timeoutSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, timeoutSource.Token);

        while (true)
        {
            AgentEvent agentEvent = await reader.ReadAsync(linkedSource.Token);
            events.Add(agentEvent);

            if (agentEvent is TurnCompleted)
            {
                return events;
            }
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutSource = new CancellationTokenSource(timeout);
        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, timeoutSource.Token);

        while (!condition())
        {
            linkedSource.Token.ThrowIfCancellationRequested();
            await Task.Delay(TimeSpan.FromMilliseconds(20), linkedSource.Token);
        }
    }

    /// <summary>An empty block list that runs an action when it is enumerated, which the session does between registering a
    /// prompt and sending it.</summary>
    private sealed class CancellingBlocks(Action onEnumerate) : IReadOnlyList<AgentPromptBlock>
    {
        public int Count => 0;

        public AgentPromptBlock this[int index] => throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator<AgentPromptBlock> GetEnumerator()
        {
            onEnumerate();
            return Enumerable.Empty<AgentPromptBlock>().GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.GetEnumerator();
    }

    /// <summary>Runs <see cref="Sending"/> on the thread that serialises session/prompt. Thread-safe by declaration, so
    /// tracing takes no lock of its own that a second sender could block on instead of the session's.</summary>
    private sealed class PromptSendHook : TraceListener
    {
        /// <summary>Gets or sets what runs while session/prompt is being serialised.</summary>
        internal Action? Sending { get; set; }

        public override bool IsThreadSafe => true;

        public override void TraceData(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, object? data)
        {
            if (data is JsonRpcRequest { Method: "session/prompt" })
            {
                this.Sending?.Invoke();
            }
        }

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message)
        {
        }
    }

    /// <summary>A session built the way the host builds it, but over a connection that traces to a <see cref="PromptSendHook"/>.</summary>
    private sealed class TracedSession(FakeAgentProcessLauncher launcher, dotacp.client.Connection connection, NdjsonMethodRewriteStream agentOutput, DotAcpAgentSession session) : IAsyncDisposable
    {
        /// <summary>Gets the launcher that owns the fake agent.</summary>
        internal FakeAgentProcessLauncher Launcher => launcher;

        /// <summary>Gets the session under test.</summary>
        internal DotAcpAgentSession Session => session;

        internal static async Task<TracedSession> CreateAsync(PromptSendHook hook, CancellationToken cancellationToken)
        {
            FakeAgentProcessLauncher launcher = new();
            IAgentProcess process = launcher.Launch(new AgentProcessOptions("fake", []));
            WireOrderLedger ledger = new();
            NdjsonMethodRewriteStream agentOutput = new(process.StandardOutput, ledger, rewriteElicitation: false);
            DotAcpClientAdapter adapter = new(new ListLogger<DotAcpClientAdapter>(), ledger);
            TraceSource trace = new("test", SourceLevels.Information);
            trace.Listeners.Clear();
            _ = trace.Listeners.Add(hook);
            dotacp.client.Connection connection = dotacp.client.Connection.RunClient(adapter, process.StandardInput, agentOutput, trace)
                ?? throw new InvalidOperationException("Failed to create connection.");
            _ = await connection.InitializeAsync(
                new dotacp.protocol.InitializeRequest
                {
                    ProtocolVersion = dotacp.protocol.ProtocolMeta.Version,
                    ClientCapabilities = new dotacp.protocol.ClientCapabilities(),
                    ClientInfo = new dotacp.protocol.Implementation { Name = "test", Version = "0" },
                },
                cancellationToken);
            dotacp.protocol.NewSessionResponse created = await connection.NewSessionAsync(
                new dotacp.protocol.NewSessionRequest { Cwd = Path.GetTempPath(), McpServers = [] },
                cancellationToken);

#pragma warning disable HAA0601 // The protocol id is a struct with an implicit conversion to string: a method call, not a boxing conversion.
            string sessionId = (string)created.SessionId;
#pragma warning restore HAA0601
            DotAcpAgentSession session = new(
                sessionId,
                connection,
                new RecordingPermissionHandler(),
                id => adapter.Unregister(id),
                new ListLogger<DotAcpAgentHost>(),
                [],
                ledger);
            adapter.Register(session);
            return new TracedSession(launcher, connection, agentOutput, session);
        }

        public async ValueTask DisposeAsync()
        {
            await session.DisposeAsync();
            connection.Dispose();
            await agentOutput.DisposeAsync();
        }
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly Lock gate = new Lock();

        private bool disposed;

        private Harness(
            FakeAgentProcessLauncher launcher,
            DotAcpAgentHost host,
            RecordingPermissionHandler handler,
            IAgentSession session)
        {
            this.Launcher = launcher;
            this.Host = host;
            this.Handler = handler;
            this.Session = session;
        }

        internal FakeAgentProcessLauncher Launcher { get; }

        internal DotAcpAgentHost Host { get; }

        internal RecordingPermissionHandler Handler { get; }

        internal IAgentSession Session { get; }

        internal static async Task<Harness> CreateAsync(CancellationToken cancellationToken, TimeSpan? cancelGrace = null)
        {
            FakeAgentProcessLauncher launcher = new FakeAgentProcessLauncher();
            DotAcpAgentHost host = new DotAcpAgentHost(
                new AgentProcessOptions("fake", []),
                launcher,
                new DotAcpHostOptions(CancelGrace: cancelGrace),
                new ListLoggerFactory());
            await host.StartAsync(cancellationToken);

            RecordingPermissionHandler handler = new RecordingPermissionHandler();
            IAgentSession session = await host.StartSessionAsync(
                new AgentSessionOptions(Path.GetTempPath(), handler), cancellationToken);

            return new Harness(launcher, host, handler, session);
        }

        public async ValueTask DisposeAsync()
        {
            lock (this.gate)
            {
                if (this.disposed)
                {
                    return;
                }

                this.disposed = true;
            }

            await this.Session.DisposeAsync();
            await this.Host.DisposeAsync();
        }
    }
}
