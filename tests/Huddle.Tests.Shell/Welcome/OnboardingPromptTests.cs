using Agency.Huddle.App.Gateway;
using Agency.Huddle.App.WelcomePrefs;
using Agency.Huddle.Tests.SkillPacks.Prompts;

namespace Agency.Huddle.Tests.WelcomePrefs;

/// <summary>Pins <see cref="OnboardingPrompt"/>: the text the Welcome page offers for an AI assistant, its values for an installed and a source layout, and that it never holds a secret.</summary>
public sealed class OnboardingPromptTests
{
    private static string MakeBase(string root, bool installed, bool withStart = true)
    {
        string install = Path.Combine(root, "My Huddle");
        string app = installed ? Path.Combine(install, "app") : Path.Combine(root, "bin");
        _ = Directory.CreateDirectory(Path.Combine(app, "onboarding"));
        if (withStart)
        {
            File.WriteAllText(Path.Combine(app, "onboarding", "START.md"), "# Start");
        }

        if (installed)
        {
            File.WriteAllText(Path.Combine(install, "release-info.json"), "{}");
        }

        return app + Path.DirectorySeparatorChar;
    }

    private static OnboardingPrompt Build(TempDataDir dataDir, string baseDirectory, GatewayListener? gateway = null, params string[] addresses) =>
        new(new RecordingPromptSource(), dataDir.Options(), new StubServer(addresses), gateway, baseDirectory);

    /// <summary>An installed layout names the file, the address, the data folder and the install folder, each path in double quotes.</summary>
    [Fact]
    public void Text_InstalledLayout_HasAllFourLines()
    {
        using TempDataDir dataDir = new();
        string baseDirectory = MakeBase(dataDir.Path, installed: true);
        OnboardingPrompt prompt = Build(dataDir, baseDirectory, null, "http://0.0.0.0:5123");

        string? text = prompt.Text();

        string start = Path.GetFullPath(Path.Combine(baseDirectory, "onboarding", "START.md"));
        string install = Path.Combine(dataDir.Path, "My Huddle");
        Assert.Equal(
            $"Help me set up Agency.Huddle. Read \"{start}\" and follow it.\n"
            + $"Huddle is running at http://127.0.0.1:5123. Its data folder is \"{Path.GetFullPath(dataDir.Path)}\".\n"
            + $"Its install folder is \"{install}\".\n"
            + "Use these in place of the standard folders and address.",
            text);
    }

    /// <summary>A source run, with no <c>release-info.json</c> above the binaries, has no install line, and the paths with a space stay quoted.</summary>
    [Fact]
    public void Text_SourceRun_HasNoInstallLine()
    {
        using TempDataDir dataDir = new();
        string baseDirectory = MakeBase(Path.Combine(dataDir.Path, "a folder with spaces"), installed: false);
        OnboardingPrompt prompt = Build(dataDir, baseDirectory, null, "http://localhost:5100");

        string? text = prompt.Text();

        string start = Path.GetFullPath(Path.Combine(baseDirectory, "onboarding", "START.md"));
        Assert.Equal(
            $"Help me set up Agency.Huddle. Read \"{start}\" and follow it.\n"
            + $"Huddle is running at http://localhost:5100. Its data folder is \"{Path.GetFullPath(dataDir.Path)}\".\n"
            + "Use these in place of the standard folders and address.",
            text);
    }

    /// <summary>With no known address the running sentence is dropped, and the app's own URL from the gateway wins over the server's list.</summary>
    [Fact]
    public void Text_AddressUnknown_DropsTheSentence_AndTheGatewayUrlWins()
    {
        using TempDataDir dataDir = new();
        string baseDirectory = MakeBase(dataDir.Path, installed: false);
        GatewayListener gateway = new();
        gateway.RecordApp("http://127.0.0.1:6001");

        string? none = Build(dataDir, baseDirectory).Text();
        string? fromGateway = Build(dataDir, baseDirectory, gateway, "http://127.0.0.1:5999").Text();

        string start = Path.GetFullPath(Path.Combine(baseDirectory, "onboarding", "START.md"));
        string data = Path.GetFullPath(dataDir.Path);
        Assert.Equal(
            $"Help me set up Agency.Huddle. Read \"{start}\" and follow it.\nHuddle's data folder is \"{data}\".\nUse these in place of the standard folders and address.",
            none);
        Assert.Equal(
            $"Help me set up Agency.Huddle. Read \"{start}\" and follow it.\nHuddle is running at http://127.0.0.1:6001. Its data folder is \"{data}\".\nUse these in place of the standard folders and address.",
            fromGateway);
    }

    /// <summary>When <c>START.md</c> is not beside the application there is no prompt, so the page shows no card.</summary>
    [Fact]
    public void Text_NoStartFile_IsNull()
    {
        using TempDataDir dataDir = new();
        string baseDirectory = MakeBase(dataDir.Path, installed: true, withStart: false);

        Assert.Null(Build(dataDir, baseDirectory, null, "http://127.0.0.1:5123").Text());
    }

    /// <summary>The text holds no stop token, no bootstrap link and no secret, and no path is written with an environment variable or a tilde.</summary>
    [Fact]
    public void Text_HoldsNoSecretAndNoShortcutPath()
    {
        using TempDataDir dataDir = new();
        string baseDirectory = MakeBase(dataDir.Path, installed: true);

        string? text = Build(dataDir, baseDirectory, null, "http://127.0.0.1:5123").Text();

        Assert.NotNull(text);
        Assert.DoesNotContain("bootstrap", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", text, StringComparison.OrdinalIgnoreCase);

        // Only the wording is checked for shortcuts: a real path may hold a tilde (an 8.3 short name such as EMREA~1) or a percent sign.
        string template = new RecordingPromptSource().Raw(OnboardingPrompt.PromptKey);
        Assert.DoesNotContain("%", template, StringComparison.Ordinal);
        Assert.DoesNotContain("~", template, StringComparison.Ordinal);
    }

    /// <summary>The first address the server reports that is not the managed (Tailscale) endpoint is the app's address, even when the managed one is listed first.</summary>
    [Fact]
    public void Text_SkipsTheManagedEndpoint_WhenItIsListedFirst()
    {
        using TempDataDir dataDir = new();
        string baseDirectory = MakeBase(dataDir.Path, installed: false);
        GatewayListener gateway = new();
        gateway.RecordManaged(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 5101));

        OnboardingPrompt prompt = Build(dataDir, baseDirectory, gateway, "http://127.0.0.1:5101", "http://127.0.0.1:5100");

        Assert.Equal("http://127.0.0.1:5100", prompt.Values().Address);
    }
}
