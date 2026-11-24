using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.WelcomePrefs;

namespace Agency.Huddle.Tests.WelcomePrefs;

/// <summary>Tests for <see cref="WelcomeStore"/>: the default is "show" with nothing ticked, an absent file is never created by a read, a save of either key is written and read back without losing the other, and a malformed file never hides the page.</summary>
public sealed class WelcomeStoreTests
{
    /// <summary>With no file the page is shown, no error is reported, and building the store creates nothing.</summary>
    [Fact]
    public void ShowOnStartup_WithNoFile_IsTrueAndCreatesNothing()
    {
        using TempDataDir dataDir = new();
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.True(store.ShowOnStartup);
        Assert.Null(store.LoadError);
        Assert.False(File.Exists(Path.Combine(dataDir.Path, "welcome.json")));
    }

    /// <summary>A save writes <c>welcome.json</c> and a new store over the same folder reads the saved value back.</summary>
    [Fact]
    public void SaveShowOnStartup_False_IsWrittenAndReadBackByANewStore()
    {
        using TempDataDir dataDir = new();
        using (WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance))
        {
            store.SaveShowOnStartup(false);
            Assert.False(store.ShowOnStartup);
        }

        string json = File.ReadAllText(Path.Combine(dataDir.Path, "welcome.json"));
        using WelcomeStore reloaded = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);
        Assert.False(document.RootElement.GetProperty("showOnStartup").GetBoolean());
        Assert.False(reloaded.ShowOnStartup);
    }

    /// <summary>A save that changes the value raises <see cref="WelcomeStore.Changed"/> once; saving the same value again raises nothing.</summary>
    [Fact]
    public void SaveShowOnStartup_RaisesChangedOnlyWhenTheValueChanges()
    {
        using TempDataDir dataDir = new();
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);
        int raised = 0;
        store.Changed += () => raised++;

        store.SaveShowOnStartup(false);
        store.SaveShowOnStartup(false);

        Assert.Equal(1, raised);
    }

    /// <summary>A malformed file falls back to "show" and reports why; the page can never be hidden by a broken file.</summary>
    [Fact]
    public void ShowOnStartup_WithMalformedFile_IsTrueWithALoadError()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ this is not valid json");

        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.True(store.ShowOnStartup);
        Assert.NotNull(store.LoadError);
    }

    /// <summary>A value that is not true or false is ignored with a reason, and the page stays on.</summary>
    [Fact]
    public void ShowOnStartup_WithANonBooleanValue_IsTrueWithALoadError()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ \"showOnStartup\": \"no\" }");

        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.True(store.ShowOnStartup);
        Assert.Equal("Ignored 'showOnStartup': the value is not true or false.", store.LoadError);
    }

    private static string ReadFile(TempDataDir dataDir) => File.ReadAllText(Path.Combine(dataDir.Path, "welcome.json"));

    private static string[] DoneIdsInFile(TempDataDir dataDir)
    {
        using JsonDocument document = JsonDocument.Parse(ReadFile(dataDir));
        return [.. document.RootElement.GetProperty("done").EnumerateArray().Select(static id => id.GetString() ?? string.Empty)];
    }

    /// <summary>With no file nothing is done, and no read creates the file.</summary>
    [Fact]
    public void IsDone_WithNoFile_IsFalseForEveryItem()
    {
        using TempDataDir dataDir = new();
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.False(store.IsDone(WelcomeItemIds.Profile));
        Assert.False(store.IsDone(WelcomeItemIds.Assistant));
        Assert.False(File.Exists(Path.Combine(dataDir.Path, "welcome.json")));
    }

    /// <summary>A tick is written with the switch beside it, and a new store over the same folder reads both back.</summary>
    [Fact]
    public void SaveDone_IsWrittenWithTheSwitchAndReadBackByANewStore()
    {
        using TempDataDir dataDir = new();
        using (WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance))
        {
            store.SaveDone(WelcomeItemIds.Team, true);
            Assert.True(store.IsDone(WelcomeItemIds.Team));
        }

        using JsonDocument document = JsonDocument.Parse(ReadFile(dataDir));
        using WelcomeStore reloaded = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.True(document.RootElement.GetProperty("showOnStartup").GetBoolean());
        Assert.Equal(["team"], DoneIdsInFile(dataDir));
        Assert.True(reloaded.IsDone(WelcomeItemIds.Team));
        Assert.False(reloaded.IsDone(WelcomeItemIds.Chat));
    }

    /// <summary>Ids are written in ordinal order without duplicates, and unticking removes the id.</summary>
    [Fact]
    public void SaveDone_WritesIdsSortedWithoutDuplicates_AndUntickRemoves()
    {
        using TempDataDir dataDir = new();
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        store.SaveDone(WelcomeItemIds.Team, true);
        store.SaveDone(WelcomeItemIds.Chat, true);
        store.SaveDone(WelcomeItemIds.Profile, true);
        store.SaveDone(WelcomeItemIds.Chat, true);

        Assert.Equal(["chat", "profile", "team"], DoneIdsInFile(dataDir));

        store.SaveDone(WelcomeItemIds.Chat, false);

        Assert.Equal(["profile", "team"], DoneIdsInFile(dataDir));
        Assert.False(store.IsDone(WelcomeItemIds.Chat));
    }

    /// <summary>Flipping the switch keeps the ticks, and a tick keeps the switch: both keys are written every time.</summary>
    [Fact]
    public void Saves_KeepTheOtherValue()
    {
        using TempDataDir dataDir = new();
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        store.SaveDone(WelcomeItemIds.Profile, true);
        store.SaveShowOnStartup(false);

        Assert.True(store.IsDone(WelcomeItemIds.Profile));
        Assert.Equal(["profile"], DoneIdsInFile(dataDir));

        store.SaveDone(WelcomeItemIds.Team, true);

        Assert.False(store.ShowOnStartup);
        using JsonDocument document = JsonDocument.Parse(ReadFile(dataDir));
        Assert.False(document.RootElement.GetProperty("showOnStartup").GetBoolean());
    }

    /// <summary>An id the store does not know, read from the file, survives a save of something else.</summary>
    [Fact]
    public void SaveDone_KeepsUnknownIdsFromTheFile()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ \"showOnStartup\": true, \"done\": [\"zeta\", \"alpha\"] }");
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        store.SaveDone(WelcomeItemIds.Chat, true);

        Assert.Equal(["alpha", "chat", "zeta"], DoneIdsInFile(dataDir));
        Assert.True(store.IsDone("zeta"));
    }

    /// <summary>The retired ids "guide" and "features" in an existing file load without a report and stay in the file when something else is saved.</summary>
    [Fact]
    public void SaveDone_KeepsTheRetiredGuideAndFeaturesIds()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ \"showOnStartup\": true, \"done\": [\"guide\", \"features\"] }");
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        store.SaveDone(WelcomeItemIds.Chat, true);

        Assert.Null(store.LoadError);
        Assert.Equal(["chat", "features", "guide"], DoneIdsInFile(dataDir));
    }

    /// <summary>Saving the same tick twice raises <see cref="WelcomeStore.Changed"/> once, and so does a save that finds the ticks already in that set.</summary>
    [Fact]
    public void SaveDone_RaisesChangedOnlyWhenTheTicksChange()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ \"showOnStartup\": true, \"done\": [\"team\", \"profile\"] }");
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);
        int raised = 0;
        store.Changed += () => raised++;

        store.SaveDone(WelcomeItemIds.Chat, true);
        store.SaveDone(WelcomeItemIds.Chat, true);
        store.SaveDone(WelcomeItemIds.Team, true);
        store.SaveShowOnStartup(true);

        Assert.Equal(1, raised);
    }

    /// <summary>A hand edit that adds a tick raises <see cref="WelcomeStore.Changed"/> and the store reports it.</summary>
    [Fact]
    public async Task HandEdit_AddingATick_RaisesChanged()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dataDir = new();
        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);
        TaskCompletionSource raised = new(TaskCreationOptions.RunContinuationsAsynchronously);
        store.Changed += () => raised.TrySetResult();

        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ \"showOnStartup\": true, \"done\": [\"profile\"] }");
        await raised.Task.WaitAsync(TimeSpan.FromSeconds(30), ct);

        Assert.True(store.IsDone(WelcomeItemIds.Profile));
    }

    /// <summary>A missing <c>done</c> means none; a <c>done</c> that is not a list of strings means none with a reason, and the switch keeps its own value.</summary>
    [Theory]
    [InlineData("{ \"showOnStartup\": false }", null, false)]
    [InlineData("{ \"showOnStartup\": false, \"done\": \"team\" }", "Ignored 'done': the value is not a list of ids.", false)]
    [InlineData("{ \"showOnStartup\": false, \"done\": [\"team\", 3] }", "Ignored 'done': the value is not a list of ids.", false)]
    [InlineData("{ \"showOnStartup\": \"no\", \"done\": 4 }", "Ignored 'showOnStartup': the value is not true or false.", true)]
    public void Done_WithAMissingOrBadValue_IsNoneAndReportsWhy(string json, string? error, bool show)
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), json);

        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.False(store.IsDone(WelcomeItemIds.Team));
        Assert.Equal(error, store.LoadError);
        Assert.Equal(show, store.ShowOnStartup);
    }

    /// <summary>A malformed file means "show, nothing done".</summary>
    [Fact]
    public void IsDone_WithMalformedFile_IsFalse()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ this is not valid json");

        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.False(store.IsDone(WelcomeItemIds.Team));
        Assert.True(store.ShowOnStartup);
    }

    /// <summary>A file that says false is honoured when the store starts.</summary>
    [Fact]
    public void ShowOnStartup_WithAFileSayingFalse_IsFalse()
    {
        using TempDataDir dataDir = new();
        File.WriteAllText(Path.Combine(dataDir.Path, "welcome.json"), "{ \"showOnStartup\": false }");

        using WelcomeStore store = new(dataDir.Options(), NullLogger<WelcomeStore>.Instance);

        Assert.False(store.ShowOnStartup);
        Assert.Null(store.LoadError);
    }
}
