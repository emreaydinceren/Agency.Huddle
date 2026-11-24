namespace Agency.Huddle.App.WelcomePrefs;

/// <summary>What the onboarding prompt names: full paths and the address, none of them a secret.</summary>
/// <param name="StartPath">The full path of <c>START.md</c>.</param>
/// <param name="Address">The address Huddle listens on, or <see langword="null"/> when it is not known.</param>
/// <param name="DataDir">The full path of the data folder.</param>
/// <param name="InstallDir">The full path of the install folder, or <see langword="null"/> when Huddle was not installed from a release.</param>
internal sealed record OnboardingValues(string StartPath, string? Address, string DataDir, string? InstallDir);
