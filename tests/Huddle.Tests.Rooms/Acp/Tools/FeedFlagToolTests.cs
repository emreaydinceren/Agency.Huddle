using System.Text.Json.Nodes;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Factories;

namespace Agency.Huddle.Tests.Acp.Tools;

/// <summary>
/// The <c>feed</c> flag through the Agent tools (Feed scopes WP-10, R-1): <c>create_task</c> and <c>update_task</c>
/// accept a boolean <c>feed</c> argument, set or clear the Task's flag, leave it alone when the key is absent,
/// and refuse a non-boolean value without writing anything.
/// </summary>
public sealed class FeedFlagToolTests
{
    private const string Team = "Platform";
    private const string FeedDescription = "Show every Agent change to this Task in the Human's Feed, under Worth knowing.";

    /// <summary>Creates a Task as the Human, with the <c>feed</c> flag set to <paramref name="feed"/>.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="feed">The flag the Task is created with.</param>
    private static TaskItem CreateWithFeed(TaskToolHarness harness, bool feed)
    {
        TaskDraft draft = new("Write the reply", Team, null, TaskState.InProgress) { Feed = feed };
        return Assert.IsType<TaskResult.Saved>(harness.Service.Create(draft, harness.HumanActor())).Task;
    }

    /// <summary>Builds an <see cref="UpdateTaskTool"/> calling as Nova.</summary>
    /// <param name="harness">The harness.</param>
    private static UpdateTaskTool UpdateAsNova(TaskToolHarness harness) =>
        new(harness.Service, harness.Store, harness.Triggers, harness.Directory, harness.Sprints, new FakePromptSource(), harness.NovaIdOrThrow());

    /// <summary>The <c>create_task</c> tool with <c>feed: true</c> saves the Task with its Feed flag set.</summary>
    [Fact]
    public async Task CreateTask_FeedTrue_SetsFlag()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TaskToolHarness harness = await TaskToolHarness.CreateAsync(ct);
        CreateTaskTool tool = new(harness.Service, harness.Triggers, harness.Directory, harness.Sprints, new FakePromptSource(), harness.NovaIdOrThrow());
        JsonObject arguments = new()
        {
            ["title"] = "Write the reply",
            ["team"] = Team,
            ["feed"] = true,
        };

        string result = await tool.InvokeAsync(arguments, ct);

        Assert.StartsWith("Created ", result, StringComparison.Ordinal); // contains-ok: the success prefix is enough here; the full text is pinned by the prompt golden.
        TaskItem saved = Assert.Single(harness.Store.All);
        Assert.True(saved.Feed);
    }

    /// <summary>The <c>update_task</c> tool with <c>feed: false</c> clears a Task's Feed flag.</summary>
    [Fact]
    public async Task UpdateTask_FeedFalse_ClearsFlag()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TaskToolHarness harness = await TaskToolHarness.CreateAsync(ct);
        TaskItem task = CreateWithFeed(harness, feed: true);
        JsonObject arguments = new() { ["taskId"] = task.Id.ToString(), ["feed"] = false };

        string result = await UpdateAsNova(harness).InvokeAsync(arguments, ct);

        Assert.StartsWith($"Updated {task.Id}:", result, StringComparison.Ordinal); // contains-ok: the success prefix is enough here; the full text is pinned by the prompt golden.
        Assert.False(harness.Store.Get(task.Id)?.Feed);
    }

    /// <summary>An <c>update_task</c> call with no <c>feed</c> key leaves a Task's Feed flag as it was.</summary>
    [Fact]
    public async Task UpdateTask_NoFeed_LeavesFlag()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TaskToolHarness harness = await TaskToolHarness.CreateAsync(ct);
        TaskItem task = CreateWithFeed(harness, feed: true);
        JsonObject arguments = new() { ["taskId"] = task.Id.ToString(), ["title"] = "Write the reply again" };

        string result = await UpdateAsNova(harness).InvokeAsync(arguments, ct);

        Assert.StartsWith($"Updated {task.Id}:", result, StringComparison.Ordinal); // contains-ok: the success prefix is enough here; the full text is pinned by the prompt golden.
        Assert.True(harness.Store.Get(task.Id)?.Feed);
    }

    /// <summary>Both Task tools declare <c>feed</c> as a boolean with the Feed description in their input schema.</summary>
    [Fact]
    public async Task Schema_HasFeedBoolean()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TaskToolHarness harness = await TaskToolHarness.CreateAsync(ct);
        FakePromptSource prompts = new();
        IReadOnlyList<JsonObject> schemas =
        [
            new CreateTaskTool(harness.Service, harness.Triggers, harness.Directory, harness.Sprints, prompts, harness.NovaIdOrThrow()).InputSchema,
            new UpdateTaskTool(harness.Service, harness.Store, harness.Triggers, harness.Directory, harness.Sprints, prompts, harness.NovaIdOrThrow()).InputSchema,
        ];

        foreach (JsonObject schema in schemas)
        {
            JsonObject properties = Assert.IsType<JsonObject>(schema["properties"]);
            JsonObject feed = Assert.IsType<JsonObject>(properties["feed"]);
            Assert.Equal("boolean", feed["type"]?.GetValue<string>());
            Assert.Equal(FeedDescription, feed["description"]?.GetValue<string>());
        }
    }

    /// <summary>An <c>update_task</c> call whose <c>feed</c> is not a boolean is refused and the Task's flag is unchanged.</summary>
    [Fact]
    public async Task UpdateTask_FeedNotBoolean_Errors()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TaskToolHarness harness = await TaskToolHarness.CreateAsync(ct);
        TaskItem task = CreateWithFeed(harness, feed: true);
        JsonObject arguments = new() { ["taskId"] = task.Id.ToString(), ["feed"] = "yes" };

        string result = await UpdateAsNova(harness).InvokeAsync(arguments, ct);

        Assert.Contains("'feed'", result, StringComparison.Ordinal); // contains-ok: the refusal names the argument; its exact wording is TaskToolText's.
        Assert.True(harness.Store.Get(task.Id)?.Feed);
    }
}
