namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>The operating system of the computer Huddle runs on, as far as the Welcome page's "Open it again" text tells them apart.</summary>
public enum HostPlatform
{
    /// <summary>Any system the page has no specific advice for.</summary>
    Other,

    /// <summary>Windows: the Start menu and the Desktop.</summary>
    Windows,

    /// <summary>macOS: the Applications folder and Spotlight.</summary>
    MacOS,
}
