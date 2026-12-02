using MudBlazor;

namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>
/// What the Welcome page's "Open it again" group says to a person who closed the browser tab or stopped the app: up to three
/// one-line rows, how to open Agency Huddle again (by operating system of the computer Huddle runs on), how to add a Desktop icon
/// and how to stop it. Pure, so the per-system rows are tested without depending on the machine the tests run on. See
/// <c>docs/Huddle.Welcome-Specifications.md</c>.
/// </summary>
internal static class OpenAgainGuide
{
    /// <summary>The command that creates the Desktop shortcut.</summary>
    public const string ShortcutCommand = "huddle shortcut";

    /// <summary>The command that stops the app.</summary>
    public const string StopCommand = "huddle stop";

    /// <summary>The system this process runs on.</summary>
    public static HostPlatform Detect()
    {
        if (OperatingSystem.IsWindows())
        {
            return HostPlatform.Windows;
        }

        return OperatingSystem.IsMacOS() ? HostPlatform.MacOS : HostPlatform.Other;
    }

    /// <summary>The caption under the group label: where to paste the commands below, named for the system's own terminal.</summary>
    public static string TerminalHint(HostPlatform platform) => platform switch
    {
        HostPlatform.Windows => "Paste the commands below into PowerShell.",
        HostPlatform.MacOS => "Paste the commands below into Terminal.",
        _ => "Paste the commands below into a terminal.",
    };

    /// <summary>The rows for <paramref name="platform"/>, in the order they are drawn: Open and Add a Desktop icon on Windows and macOS, Stop on every system.</summary>
    public static IReadOnlyList<GuideRow> Rows(HostPlatform platform)
    {
        List<GuideRow> rows = [];
        if (OpenText(platform) is { } openText)
        {
            rows.Add(new("open", Icons.Material.Outlined.Launch, "Open", [new(openText)]));
            rows.Add(new(
                "shortcut",
                Icons.Material.Outlined.InstallDesktop,
                "Add a Desktop icon",
                [new(ShortcutCommand, IsCommand: true)],
                ShortcutCommand));
        }

        rows.Add(new(
            "stop",
            Icons.Material.Outlined.PowerSettingsNew,
            "Stop",
            [new(StopCommand, IsCommand: true), new(" (closing the tab does not stop it)")],
            StopCommand));
        return rows;
    }

    private static string? OpenText(HostPlatform platform) => platform switch
    {
        HostPlatform.Windows => "Start menu › Agency Huddle",
        HostPlatform.MacOS => "Applications › Agency Huddle (or Spotlight)",
        _ => null,
    };
}
