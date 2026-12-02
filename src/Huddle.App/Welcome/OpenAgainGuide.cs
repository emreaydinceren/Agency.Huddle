namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>
/// What the Welcome page's "Open it again" group says to a person who closed the browser tab or stopped the app:
/// how to open Agency Huddle again (by operating system of the computer Huddle runs on) and how to stop it. Pure, so the
/// per-system text is tested without depending on the machine the tests run on. See <c>docs/Huddle.Welcome-Specifications.md</c>.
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

    /// <summary>The line saying how to open Huddle again on <paramref name="platform"/>; empty for a system with no specific advice.</summary>
    public static IReadOnlyList<GuideSegment> Open(HostPlatform platform) => platform switch
    {
        HostPlatform.Windows =>
        [
            new("To open Agency Huddle again, choose Agency Huddle in the Start menu, or use the icon on your Desktop if you made one. No Desktop icon? In a PowerShell window, run: "),
            new(ShortcutCommand, IsCommand: true),
        ],
        HostPlatform.MacOS =>
        [
            new("To open Agency Huddle again, open Agency Huddle from your Applications folder, or find it with Spotlight. Want an icon on your Desktop? In Terminal, run: "),
            new(ShortcutCommand, IsCommand: true),
        ],
        _ => [],
    };

    /// <summary>The line saying that closing the tab does not stop Huddle and how to stop it; the same on every system.</summary>
    public static IReadOnlyList<GuideSegment> Stop() =>
    [
        new("Closing this browser tab does not stop Huddle. To stop it, run: "),
        new(StopCommand, IsCommand: true),
        new(". Bookmark this page: it works whenever Huddle is running."),
    ];
}
