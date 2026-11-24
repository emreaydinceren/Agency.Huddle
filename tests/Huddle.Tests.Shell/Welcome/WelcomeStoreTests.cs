using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.WelcomePrefs;

namespace Agency.Huddle.Tests.WelcomePrefs;

/// <summary>Tests for <see cref="WelcomeStore"/>: the default is "show", an absent file is never created by a read, a save is written and read back, and a malformed file never hides the page.</summary>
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
