using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.Watching;
using Agency.Huddle.Tests.Elicitation;
using Agency.Huddle.Tests.Waiting;

namespace Agency.Huddle.Tests.Avatars;

/// <summary>
/// Tests for <see cref="AvatarStore"/>: that it joins the Human and every Persona's Name with an
/// override file, tolerates every shape of a missing or malformed file without throwing, never drops
/// an entry it is not currently touching, resolves lookups case-insensitively while preserving the
/// key exactly as written, and keeps an uploaded image's opaque file name independent of the Name it
/// belongs to.
/// </summary>
public sealed class AvatarStoreTests
{
    /// <summary>A missing override file is the normal first-run case: every Name resolves to <see cref="Avatar.None"/> and the constructor never creates one.</summary>
    [Fact]
    public void Get_WithNoFile_ReturnsNoneAndCreatesNothing()
    {
        using var dataDir = new TempDataDir();
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        Assert.Equal(Avatar.None, store.Get("Jarvis"));
        Assert.False(File.Exists(Path.Combine(dataDir.Path, "avatars.json")));
    }

    /// <summary>Malformed JSON falls back to an empty set wholesale, and does not throw.</summary>
    [Fact]
    public void Get_WithMalformedFile_FallsBackToEmpty()
    {
        using var dataDir = new TempDataDir();
        File.WriteAllText(Path.Combine(dataDir.Path, "avatars.json"), "{ this is not valid json");

        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        Assert.Equal(Avatar.None, store.Get("Jarvis"));
    }

    /// <summary>An entry for a Name this store is not currently touching survives a <see cref="AvatarStore.Save"/> of a different Name.</summary>
    [Fact]
    public void Save_WithAnUnrelatedEntryAlreadyOnDisk_LeavesItUntouched()
    {
        using var dataDir = new TempDataDir();
        var path = Path.Combine(dataDir.Path, "avatars.json");
        File.WriteAllText(path, "{\"Ghost\":{\"background\":\"#000000\"}}");

        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        store.Save("Jarvis", new Avatar(Label: null, Image: null, Background: "#4a154b"));

        var json = File.ReadAllText(path);
        Assert.Contains("Ghost", json, StringComparison.Ordinal);
        Assert.Contains("#000000", json, StringComparison.Ordinal);
    }

    /// <summary>Saving an <see cref="Avatar.IsDefault"/> avatar removes the Name's entry entirely rather than writing an empty object.</summary>
    [Fact]
    public void Save_WithADefaultAvatar_RemovesTheEntry()
    {
        using var dataDir = new TempDataDir();
        var path = Path.Combine(dataDir.Path, "avatars.json");
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        store.Save("Jarvis", new Avatar(Label: null, Image: null, Background: "#4a154b"));

        store.Save("Jarvis", Avatar.None);

        Assert.Equal(Avatar.None, store.Get("Jarvis"));
        Assert.DoesNotContain("Jarvis", File.ReadAllText(path), StringComparison.Ordinal);
    }

    /// <summary>Where a picture came from survives a save and a fresh read of the file, and is not written without a picture or for an upload.</summary>
    /// <param name="image">The stored picture, or null for none.</param>
    /// <param name="fromLibrary">Whether the saved avatar says the picture came from the library.</param>
    /// <param name="expected">What a fresh store reads back, which is also whether the file names the property.</param>
    [Theory]
    [InlineData("face.png", true, true)]
    [InlineData("face.png", false, false)]
    [InlineData(null, true, false)]
    public void Save_FromLibrary_RoundTripsOnlyWithAPicture(string? image, bool fromLibrary, bool expected)
    {
        using var dataDir = new TempDataDir();
        using (var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance))
        {
            store.Save("Jarvis", new Avatar(Label: null, Image: image, Background: "#4a154b") { FromLibrary = fromLibrary });
        }

        using var reread = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        Assert.Equal(expected, reread.Get("Jarvis").FromLibrary);
        Assert.Equal(expected, File.ReadAllText(Path.Combine(dataDir.Path, "avatars.json")).Contains("fromLibrary", StringComparison.Ordinal));
    }

    /// <summary>A hand-edited <c>fromLibrary</c> that is not a boolean reads as false and leaves the rest of the entry in place.</summary>
    [Fact]
    public void Get_WithAFromLibraryThatIsNotABoolean_ReadsFalse()
    {
        using var dataDir = new TempDataDir();
        File.WriteAllText(Path.Combine(dataDir.Path, "avatars.json"), "{\"Jarvis\":{\"image\":\"face.png\",\"fromLibrary\":\"yes\"}}");

        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        Assert.Equal("face.png", store.Get("Jarvis").Image);
        Assert.False(store.Get("Jarvis").FromLibrary);
    }

    /// <summary>A lookup matches an entry regardless of the case the Name is spelled in.</summary>
    [Fact]
    public void Get_WithDifferentCase_FindsTheStoredEntry()
    {
        using var dataDir = new TempDataDir();
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        store.Save("Jarvis", new Avatar(Label: null, Image: null, Background: "#4a154b"));

        Assert.Equal("#4a154b", store.Get("jarvis").Background);
    }

    /// <summary><see cref="AvatarStore.Rename"/> moves the entry to the new Name and leaves the image file it references untouched on disk.</summary>
    [Fact]
    public void Rename_MovesTheEntryAndLeavesTheImageFileOnDisk()
    {
        using var dataDir = new TempDataDir();
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        var imageFile = store.WriteImage([0x89, 0x50, 0x4E, 0x47], ".png");
        store.Save("Jarvis", new Avatar(Label: null, Image: imageFile, Background: null));

        store.Rename("Jarvis", "JarvisPrime");

        Assert.Equal(Avatar.None, store.Get("Jarvis"));
        Assert.Equal(imageFile, store.Get("JarvisPrime").Image);
        Assert.True(File.Exists(Path.Combine(store.ImageDirectory, imageFile)));
    }

    /// <summary><see cref="AvatarStore.Rename"/> keeps that a picture came from the library.</summary>
    [Fact]
    public void Rename_KeepsFromLibrary()
    {
        using TempDataDir dataDir = new();
        using AvatarStore store = new(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        store.Save("Jarvis", new Avatar(Label: null, Image: "face.png", Background: null) { FromLibrary = true });

        store.Rename("Jarvis", "JarvisPrime");

        Assert.True(store.Get("JarvisPrime").FromLibrary);
    }

    /// <summary><see cref="AvatarStore.Remove"/> deletes both the entry and the image file it references.</summary>
    [Fact]
    public void Remove_DeletesTheEntryAndItsImageFile()
    {
        using var dataDir = new TempDataDir();
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        var imageFile = store.WriteImage([0x89, 0x50, 0x4E, 0x47], ".png");
        store.Save("Jarvis", new Avatar(Label: null, Image: imageFile, Background: null));

        store.Remove("Jarvis");

        Assert.Equal(Avatar.None, store.Get("Jarvis"));
        Assert.False(File.Exists(Path.Combine(store.ImageDirectory, imageFile)));
    }

    /// <summary>
    /// A single-codepoint emoji label round-trips through the file unescaped, because
    /// <c>avatars.json</c> is meant to be hand-readable. Deliberately U+2615 (within the Basic
    /// Multilingual Plane), not a full-colour emoji built from a UTF-16 surrogate pair: System.Text.Json
    /// writes every character outside the BMP as a <c>\uXXXX\uXXXX</c> escape regardless of
    /// <see cref="System.Text.Encodings.Web.JavaScriptEncoder"/> configuration, so that half of the
    /// AvatarStore's encoder choice is not something this test - or any encoder setting - can prove.
    /// </summary>
    [Fact]
    public void Save_WithAnEmojiLabel_RoundTripsUnescaped()
    {
        using var dataDir = new TempDataDir();
        var path = Path.Combine(dataDir.Path, "avatars.json");
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        store.Save("Jarvis", new Avatar(Label: "☕", Image: null, Background: null));

        var json = File.ReadAllText(path);
        Assert.DoesNotContain("\\u", json, StringComparison.Ordinal);
        Assert.Equal("☕", store.Get("Jarvis").Label);
    }

    /// <summary>A label of eight text elements read from the file is trimmed to six, the same tolerance an unknown theme id gets.</summary>
    [Fact]
    public void Get_WithALabelOfEightTextElements_TrimsToSix()
    {
        using var dataDir = new TempDataDir();
        var path = Path.Combine(dataDir.Path, "avatars.json");
        File.WriteAllText(path, "{\"Jarvis\":{\"label\":\"12345678\"}}");

        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        Assert.Equal("123456", store.Get("Jarvis").Label);
    }

    /// <summary><see cref="AvatarStore.WriteImage"/> returns an opaque file name, never the Agent's Name, and creates the file on disk.</summary>
    [Fact]
    public void WriteImage_ReturnsAnOpaqueNameAndCreatesTheFile()
    {
        using var dataDir = new TempDataDir();
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        var fileName = store.WriteImage([0x89, 0x50, 0x4E, 0x47], ".png");

        Assert.NotEqual("Jarvis.png", fileName);
        Assert.True(File.Exists(Path.Combine(store.ImageDirectory, fileName)));
    }

    /// <summary><see cref="AvatarStore.DeleteImage"/> is a no-op, never a throw, for a <see langword="null"/> or already-absent file name.</summary>
    [Fact]
    public void DeleteImage_WithNullOrMissingFile_DoesNothing()
    {
        using var dataDir = new TempDataDir();
        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        store.DeleteImage(null);
        store.DeleteImage("does-not-exist.png");

        Assert.False(File.Exists(Path.Combine(store.ImageDirectory, "does-not-exist.png")));
    }

    /// <summary>
    /// A hand-edited <c>background</c> that is not a colour resolves to <see langword="null"/> rather
    /// than reaching a render, because <c>MudColor</c>'s string constructor throws on one and a Razor
    /// render that throws on Blazor Server tears down the circuit - so one mistyped colour would take
    /// out the page rather than one avatar. The rest of the entry survives, and the file is untouched.
    /// </summary>
    /// <param name="background">A <c>background</c> value <c>MudColor</c> cannot parse.</param>
    [Theory]
    [InlineData("not-a-colour")]
    [InlineData("zzz")]
    [InlineData("")]
    public void Get_WithABackgroundThatIsNotAColour_FallsBackToTheThemeAndKeepsTheRest(string background)
    {
        using var dataDir = new TempDataDir();
        var path = Path.Combine(dataDir.Path, "avatars.json");
        var json = string.Create(
            CultureInfo.InvariantCulture,
            $"{{\"Jarvis\":{{\"label\":\"JA\",\"background\":\"{background}\"}}}}");
        File.WriteAllText(path, json);

        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        var avatar = store.Get("Jarvis");

        Assert.Null(avatar.Background);
        Assert.Equal("JA", avatar.Label);
        Assert.Equal(json, File.ReadAllText(path));
    }

    /// <summary>A well-formed <c>background</c> is kept exactly as written, so the guard above rejects only what genuinely cannot be parsed.</summary>
    [Fact]
    public void Get_WithAValidBackground_KeepsItExactly()
    {
        using var dataDir = new TempDataDir();
        File.WriteAllText(
            Path.Combine(dataDir.Path, "avatars.json"),
            "{\"Jarvis\":{\"background\":\"#4a154b\"}}");

        using var store = new AvatarStore(dataDir.Options(), NullLogger<AvatarStore>.Instance);

        Assert.Equal("#4a154b", store.Get("Jarvis").Background);
    }

    /// <summary>The store's own save raises <see cref="AvatarStore.AvatarsChanged"/> once, and the watcher's later re-read of that same write raises nothing more.</summary>
    [Fact]
    public async Task Save_RaisesAvatarsChangedOnce_EvenAfterTheWatcherRereadsTheWrite()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dataDir = new();
        using AvatarStore store = new(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        int raised = 0;
        store.AvatarsChanged += () => Interlocked.Increment(ref raised);

        store.Save("Jarvis", new Avatar(Label: "JA", Image: null, Background: null));

        Assert.Equal(1, Volatile.Read(ref raised));
        await Task.Delay(3 * DebouncedFileWatcher.DebounceMilliseconds, ct);
        Assert.Equal(1, Volatile.Read(ref raised));
    }

    /// <summary>A hand edit that rewrites the file with the same content raises nothing.</summary>
    [Fact]
    public async Task AvatarsChanged_ExternalEditWithIdenticalContent_RaisesNothing()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dataDir = new();
        string path = Path.Combine(dataDir.Path, "avatars.json");
        const string text = """{ "Jarvis": { "label": "JA", "background": "#4a154b" } }""";
        File.WriteAllText(path, text);
        using AvatarStore store = new(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        int raised = 0;
        store.AvatarsChanged += () => Interlocked.Increment(ref raised);

        File.WriteAllText(path, text);
        await Task.Delay(3 * DebouncedFileWatcher.DebounceMilliseconds, ct);

        Assert.Equal(0, Volatile.Read(ref raised));
        Assert.Equal("JA", store.Get("Jarvis").Label);
    }

    /// <summary>A hand edit that changes one field of one avatar raises <see cref="AvatarStore.AvatarsChanged"/>.</summary>
    [Fact]
    public async Task AvatarsChanged_ExternalEditToOneField_IsRaised()
    {
        using TempDataDir dataDir = new();
        string path = Path.Combine(dataDir.Path, "avatars.json");
        File.WriteAllText(path, """{ "Jarvis": { "label": "JA" } }""");
        using AvatarStore store = new(dataDir.Options(), NullLogger<AvatarStore>.Instance);
        int raised = 0;
        store.AvatarsChanged += () => Interlocked.Increment(ref raised);

        File.WriteAllText(path, """{ "Jarvis": { "label": "JB" } }""");

        await Eventually.UntilAsync(() => Volatile.Read(ref raised) >= 1, TestContext.Current.CancellationToken, timeout: TestBudgets.Slow, interval: TimeSpan.FromMilliseconds(50));
        Assert.Equal("JB", store.Get("Jarvis").Label);
    }

    /// <summary>
    /// A watcher rebuild that cannot read <c>avatars.json</c> on any attempt (an editor holds it exclusively) logs a
    /// warning and keeps the previously resolved avatars instead of letting the <see cref="IOException"/> escape the timer thread.
    /// </summary>
    [Fact]
    public async Task Get_FileLockedForEveryRetry_KeepsThePreviousAvatars()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dataDir = new();
        string path = Path.Combine(dataDir.Path, "avatars.json");
        File.WriteAllText(path, """{ "Ghost": { "background": "#000000" } }""");
        RecordingLogger<AvatarStore> logger = new();
        using AvatarStore store = new(dataDir.Options(), logger);

        using (FileStream held = LockedWatcherFileSupport.WriteAndHold(path, """{ "Ghost": { "background": "#ffffff" } }"""))
        {
            await LockedWatcherFileSupport.WaitForWarningAsync(logger, ct);

            Assert.Equal("#000000", store.Get("Ghost").Background);
        }
    }
}
