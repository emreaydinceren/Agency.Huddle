using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Acp.Tools;
using Agency.Huddle.App.DocHistory;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Profile;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Library;

namespace Agency.Huddle.Tests.DocHistory;

/// <summary>Pins the <c>log_change</c> tool (DocHistory spec §6.3): the entry it writes, who it writes it as, and each refusal's text.</summary>
public sealed class LogChangeToolTests
{
    /// <summary>The tool's model-facing name is <c>log_change</c>, and its schema names the three arguments and no actor.</summary>
    [Fact]
    public void Schema_NamesPathKindAndSummary_AndNoActor()
    {
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        LogChangeTool tool = Build(fixture, "Nova", out _);

        JsonObject properties = Assert.IsType<JsonObject>(tool.InputSchema["properties"]);

        JsonArray required = Assert.IsType<JsonArray>(tool.InputSchema["required"]);

        Assert.Equal("log_change", tool.Name);
        Assert.Equal(["path", "kind", "summary", "sources"], properties.Select(property => property.Key));
        Assert.Equal(["path", "kind", "summary"], required.Select(static node => (string?)node));
    }

    /// <summary>More than five sources are refused with the rule's name and nothing is written.</summary>
    [Fact]
    public async Task Sources_MoreThanFive_Rejected()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out DocHistoryStore store);
        JsonObject arguments = Args(Path.Combine(vault, "a.md"), "edited", "Cited");
        JsonArray sources = [];
        for (int index = 0; index < 6; index++)
        {
            sources.Add(Source("Source " + index, "https://example.com/" + index));
        }

        arguments["sources"] = sources;
        string result = await tool.InvokeAsync(arguments, ct);

        Assert.Equal("'sources' takes at most 5 entries.", result);
        Assert.Empty(store.Read(fixture.Resolve(vault, "a.md")));
    }

    /// <summary>A url that is neither a web address nor a Library path, and a blank or long label, are each refused by name.</summary>
    [Fact]
    public async Task Sources_NonWebUrl_Rejected()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out DocHistoryStore store);
        string path = Path.Combine(vault, "a.md");

        string javascript = await tool.InvokeAsync(WithSources(path, Source("Bad", "javascript:alert(1)")), ct);
        string ftp = await tool.InvokeAsync(WithSources(path, Source("Bad", "ftp://example.com/x")), ct);
        string outside = await tool.InvokeAsync(WithSources(path, Source("Bad", Path.Combine(Path.GetTempPath(), "elsewhere", "x.md"))), ct);
        string blank = await tool.InvokeAsync(WithSources(path, Source("  ", "https://example.com")), ct);
        string longLabel = await tool.InvokeAsync(WithSources(path, Source(new string('x', 81), "https://example.com")), ct);

        Assert.Equal("A source's 'url' must be an http or https address, or a path inside a Library root.", javascript);
        Assert.Equal(javascript, ftp);
        Assert.Equal(javascript, outside);
        Assert.Equal("A source's 'label' is required, one line of at most 80 characters.", blank);
        Assert.Equal(blank, longLabel);
        Assert.Empty(store.Read(fixture.Resolve(vault, "a.md")));
    }

    /// <summary>Valid sources, a web address and a Library path, are stored in the entry in order.</summary>
    [Fact]
    public async Task Sources_Valid_StoredInHistory()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        File.WriteAllText(Path.Combine(vault, "b.md"), "y");
        LogChangeTool tool = Build(fixture, "Ruth", out DocHistoryStore store);

        string result = await tool.InvokeAsync(WithSources(Path.Combine(vault, "a.md"), Source("Survey", "https://example.com/survey"), Source("Notes", Path.Combine(vault, "b.md"))), ct);

        Assert.Equal("Logged.", result);
        IReadOnlyList<DocHistorySource> sources = Assert.Single(store.Read(fixture.Resolve(vault, "a.md"))).Sources ?? [];
        Assert.Equal(["Survey", "Notes"], sources.Select(static source => source.Label));
        Assert.Equal("https://example.com/survey", sources[0].Url);
        Assert.Equal(LibraryLinkQuery.BuildPageUri(fixture.Resolve(vault, "b.md")), sources[1].Url);
    }

    /// <summary>A label with a line break is refused by the one-line rule, and a relative url such as <c>example.com/page</c> is refused as not a web or rooted Library address.</summary>
    [Fact]
    public async Task Sources_MultiLineLabelAndRelativeUrl_Rejected()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out DocHistoryStore store);
        string path = Path.Combine(vault, "a.md");

        string label = await tool.InvokeAsync(WithSources(path, Source("two\nlines", "https://example.com")), ct);
        string relative = await tool.InvokeAsync(WithSources(path, Source("Page", "example.com/page")), ct);
        string workDirRelative = await tool.InvokeAsync(WithSources(path, Source("Page", "a.md")), ct);

        Assert.Equal("A source's 'label' is required, one line of at most 80 characters.", label);
        Assert.Equal("A source's 'url' must be an http or https address, or a path inside a Library root.", relative);
        Assert.Equal(relative, workDirRelative);
        Assert.Empty(store.Read(fixture.Resolve(vault, "a.md")));
    }

    /// <summary>A <c>sources</c> that is not a list, and an item that is not a label and url object, are refused by name.</summary>
    [Fact]
    public async Task Sources_WrongShape_Rejected()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out _);
        JsonObject notList = Args(Path.Combine(vault, "a.md"), "edited", "Cited");
        notList["sources"] = "https://example.com";
        JsonObject notObject = Args(Path.Combine(vault, "a.md"), "edited", "Cited");
        notObject["sources"] = new JsonArray("https://example.com");

        string listResult = await tool.InvokeAsync(notList, ct);
        string objectResult = await tool.InvokeAsync(notObject, ct);

        Assert.Equal("'sources' must be a list of { label, url } objects.", listResult);
        Assert.Equal("Each source must be an object with a text 'label' and a text 'url'.", objectResult);
    }

    /// <summary>A valid call writes one Agent entry under the Name the tool was built for and answers <c>Logged.</c>.</summary>
    [Fact]
    public async Task Invoke_Valid_WritesAnAgentEntry()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "findings.md"), "# Findings");
        LogChangeTool tool = Build(fixture, "Ruth", out DocHistoryStore store);

        string result = await tool.InvokeAsync(Args(Path.Combine(vault, "findings.md"), "Reviewed", "Checked every citation\nagainst the source"), ct);

        Assert.Equal("Logged.", result);
        DocHistoryEntry entry = Assert.Single(store.Read(fixture.Resolve(vault, "findings.md")));
        Assert.Equal(("Ruth", DocActorKind.Agent, DocChangeKind.Reviewed, "Checked every citation against the source"), (entry.Actor, entry.ActorKind, entry.Kind, entry.Summary));
    }

    /// <summary>A path outside every Library Root is refused with the spec's text and writes nothing.</summary>
    [Fact]
    public async Task Invoke_OutsideTheLibrary_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        _ = fixture.CreatePinnedRoot("Vault");
        string outside = Path.Combine(Path.GetTempPath(), "elsewhere", "x.md");
        LogChangeTool tool = Build(fixture, "Ruth", out _);

        string result = await tool.InvokeAsync(Args(outside, "edited", "x"), ct);

        Assert.Equal($"'{outside}' is not in the Library. Only Library documents have a history.", result);
    }

    /// <summary>A file that is not Markdown is refused.</summary>
    [Fact]
    public async Task Invoke_NotMarkdown_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "notes.txt"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out _);

        string result = await tool.InvokeAsync(Args(Path.Combine(vault, "notes.txt"), "edited", "x"), ct);

        Assert.Equal("Only Markdown documents have a history.", result);
    }

    /// <summary>A Markdown path that is not on disk is refused, so an Agent logs after the file is written.</summary>
    [Fact]
    public async Task Invoke_MissingFile_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        string missing = Path.Combine(vault, "later.md");
        LogChangeTool tool = Build(fixture, "Ruth", out _);

        string result = await tool.InvokeAsync(Args(missing, "created", "x"), ct);

        Assert.Equal($"'{missing}' does not exist. Log a change after the file is written.", result);
    }

    /// <summary>An unknown kind is refused with the four allowed values.</summary>
    [Fact]
    public async Task Invoke_UnknownKind_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out _);

        string result = await tool.InvokeAsync(Args(Path.Combine(vault, "a.md"), "deleted", "x"), ct);

        Assert.Equal("'kind' must be created, edited, reviewed or objected.", result);
    }

    /// <summary>A blank summary and a summary over the limit are both refused, and neither writes an entry.</summary>
    [Fact]
    public async Task Invoke_BlankOrLongSummary_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out DocHistoryStore store);
        string expected = "'summary' is required, one line of at most 200 characters.";

        string blank = await tool.InvokeAsync(Args(Path.Combine(vault, "a.md"), "edited", "  \n "), ct);
        string tooLong = await tool.InvokeAsync(Args(Path.Combine(vault, "a.md"), "edited", new string('x', 201)), ct);

        Assert.Equal([expected, expected], [blank, tooLong]);
        Assert.Empty(store.Read(fixture.Resolve(vault, "a.md")));
    }

    /// <summary>A missing <c>path</c> is reported as text and never thrown.</summary>
    [Fact]
    public async Task Invoke_MissingPath_ReturnsRequiredArgumentText()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        LogChangeTool tool = Build(fixture, "Ruth", out _);

        string result = await tool.InvokeAsync([], ct);

        Assert.Equal("'path' is a required argument.", result);
    }

    /// <summary>A number is not a kind: <c>1</c> is refused although it would parse as an enum value.</summary>
    [Fact]
    public async Task Invoke_NumericKind_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Ruth", out DocHistoryStore store);

        string result = await tool.InvokeAsync(Args(Path.Combine(vault, "a.md"), "1", "x"), ct);

        Assert.Equal("'kind' must be created, edited, reviewed or objected.", result);
        Assert.Empty(store.Read(fixture.Resolve(vault, "a.md")));
    }

    /// <summary>An <c>actor</c> argument the schema does not have is ignored: the entry is under the bound Name.</summary>
    [Fact]
    public async Task Invoke_ExtraActorArgument_IsIgnored()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string vault = fixture.CreatePinnedRoot("Vault");
        File.WriteAllText(Path.Combine(vault, "a.md"), "x");
        LogChangeTool tool = Build(fixture, "Nova", out DocHistoryStore store);
        JsonObject arguments = Args(Path.Combine(vault, "a.md"), "edited", "Tidied");
        arguments["actor"] = "Ruth";

        string result = await tool.InvokeAsync(arguments, ct);

        Assert.Equal("Logged.", result);
        Assert.Equal("Nova", Assert.Single(store.Read(fixture.Resolve(vault, "a.md"))).Actor);
    }

    /// <summary>A document in a read-only root is refused with the Library's own reason and nothing is written.</summary>
    [Fact]
    public async Task Invoke_ReadOnlyRoot_IsRefused()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string folder = Path.Combine(fixture.DataDir, "SkillSources");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "SKILLS.md"), "# Skills");
        LogChangeTool tool = Build(fixture, "Ruth", out _);

        string result = await tool.InvokeAsync(Args(Path.Combine(folder, "SKILLS.md"), "edited", "x"), ct);

        Assert.Equal(Agency.Huddle.App.Library.LibraryPath.ReadOnlyReason, result);
        Assert.False(Directory.Exists(Path.Combine(fixture.DataDir, "doc-history")));
    }

    /// <summary>A relative path is the file under the Agent's own Work Dir, so the name the Agent was given in a Message works.</summary>
    [Fact]
    public async Task Invoke_RelativePath_ResolvesUnderTheAgentsWorkDir()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        string workDir = new AgentPaths(fixture.BoundOptions).WorkDir("Nova");
        Directory.CreateDirectory(workDir);
        File.WriteAllText(Path.Combine(workDir, "brief.md"), "x");
        LogChangeTool tool = Build(fixture, "Nova", out DocHistoryStore store);

        string result = await tool.InvokeAsync(Args("brief.md", "created", "Wrote the brief"), ct);

        Assert.Equal("Logged.", result);
        Assert.Equal("Nova", Assert.Single(store.Read(fixture.Resolve(workDir, "brief.md"))).Actor);
    }

    /// <summary>A relative path that does not exist under the Work Dir is refused as missing, not as outside the Library.</summary>
    [Fact]
    public async Task Invoke_RelativePathNotThere_SaysItDoesNotExist()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        Directory.CreateDirectory(new AgentPaths(fixture.BoundOptions).WorkDir("Nova"));
        LogChangeTool tool = Build(fixture, "Nova", out _);

        string result = await tool.InvokeAsync(Args("later.md", "created", "x"), ct);

        Assert.Equal("'later.md' does not exist. Log a change after the file is written.", result);
    }

    /// <summary>Builds the tool over the fixture's Library with a recorder and store of its own.</summary>
    /// <param name="fixture">The Library fixture.</param>
    /// <param name="agentName">The Name the tool is bound to.</param>
    /// <param name="store">The store the tool writes to.</param>
    /// <returns>The tool.</returns>
    private static LogChangeTool Build(LibraryFileServiceFixture fixture, string agentName, out DocHistoryStore store)
    {
        store = new DocHistoryStore(fixture.BoundOptions, NullLogger<DocHistoryStore>.Instance);
        DocHistoryRecorder recorder = new(store, fixture.BoundOptions, NullLogger<DocHistoryRecorder>.Instance, new ConfiguredHumanIdentity("Emre"));
        return new LogChangeTool(recorder, fixture.Resolver, fixture.BoundOptions, new AgentPaths(fixture.BoundOptions), agentName, new FakePromptSource());
    }

    /// <summary>The arguments of one call.</summary>
    /// <param name="path">The document's full path.</param>
    /// <param name="kind">The kind text.</param>
    /// <param name="summary">The summary text.</param>
    /// <returns>The arguments.</returns>
    private static JsonObject Args(string path, string kind, string summary) =>
        new() { ["path"] = path, ["kind"] = kind, ["summary"] = summary };

    /// <summary>The arguments of a valid <c>edited</c> call carrying <paramref name="sources"/>.</summary>
    /// <param name="path">The document's full path.</param>
    /// <param name="sources">The source objects.</param>
    /// <returns>The arguments.</returns>
    private static JsonObject WithSources(string path, params JsonObject[] sources)
    {
        JsonObject arguments = Args(path, "edited", "Cited");
        arguments["sources"] = new JsonArray([.. sources]);
        return arguments;
    }

    /// <summary>One source object.</summary>
    /// <param name="label">The label.</param>
    /// <param name="url">The url.</param>
    /// <returns>The object.</returns>
    private static JsonObject Source(string label, string url) => new() { ["label"] = label, ["url"] = url };
}
