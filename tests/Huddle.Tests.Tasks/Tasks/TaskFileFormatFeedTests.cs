using Agency.Huddle.App.Tasks;

namespace Agency.Huddle.Tests.Tasks;

/// <summary>Tests for the <c>feed</c> frontmatter key in <see cref="TaskFileFormat"/> (Feed scopes WP-9).</summary>
public sealed class TaskFileFormatFeedTests
{
    private static readonly TaskLocation DefaultLocation = new("Platform", null, false);

    /// <summary>A minimal Task file with the given extra frontmatter lines before the description.</summary>
    /// <param name="extraLines">The extra frontmatter lines.</param>
    private static string FileText(params string[] extraLines)
    {
        List<string> lines =
        [
            "---",
            "id: PLAT-0042",
            "title: 'Reply to Acme'",
            "status: In Progress",
            "priority: Urgent",
            "creator: Emre",
            .. extraLines,
            "---",
            "Body text.",
            "",
            "## Change log",
            "- 2026-09-24T11:20:00Z | Emre | created",
        ];
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Parses <paramref name="text"/>, asserting success.</summary>
    /// <param name="text">The Task file text.</param>
    private static TaskItem ParseOk(string text)
    {
        bool result = TaskFileFormat.TryParse(text, "p.md", DefaultLocation, out TaskItem? task, out string error);

        Assert.True(result, error);
        Assert.NotNull(task);
        return task;
    }

    /// <summary>A Task with <c>feed: true</c> composes the line and parses back with the flag set.</summary>
    [Fact]
    public void Feed_True_RoundTrips()
    {
        TaskItem task = TestTasks.Make() with { Feed = true };

        string composed = TaskFileFormat.Compose(task);
        TaskItem parsed = ParseOk(composed);

        Assert.Contains("feed: true", composed.Split('\n'));
        Assert.True(parsed.Feed);
    }

    /// <summary>A Task with <see cref="TaskItem.Feed"/> false writes no <c>feed</c> line.</summary>
    [Fact]
    public void Feed_False_WritesNoLine()
    {
        TaskItem task = TestTasks.Make() with { Feed = false };

        string composed = TaskFileFormat.Compose(task);

        Assert.DoesNotContain("feed", composed, StringComparison.Ordinal);
    }

    /// <summary>A file without the key reads as false, and is rewritten without it.</summary>
    [Fact]
    public void FileWithoutFeed_ReadsFalse()
    {
        TaskItem task = ParseOk(FileText());

        Assert.False(task.Feed);
        Assert.DoesNotContain("feed:", TaskFileFormat.Compose(task), StringComparison.Ordinal);
    }

    /// <summary><c>feed</c> is a known key, so it never lands in <see cref="TaskItem.UnknownFields"/>; a truly unknown key still does.</summary>
    [Fact]
    public void UnknownFields_SurviveWithFeed()
    {
        TaskItem task = ParseOk(FileText("feed: true", "estimate: 3"));

        KeyValuePair<string, string> unknown = Assert.Single(task.UnknownFields);
        Assert.Equal("estimate", unknown.Key);
        Assert.True(task.Feed);
        Assert.Contains("estimate: 3", TaskFileFormat.Compose(task).Split('\n'));
    }
}
