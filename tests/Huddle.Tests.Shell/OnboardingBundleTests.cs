namespace Agency.Huddle.Tests;

/// <summary>Pins that the onboarding package ships beside the app's binaries, where a running Huddle can point an AI assistant at it.</summary>
public sealed class OnboardingBundleTests
{
    /// <summary>Every file of the repository's <c>onboarding/</c> folder is beside the binaries, byte for byte.</summary>
    [Fact]
    public void BuildOutput_Onboarding_HoldsEveryFileOfTheRepositoryFolder()
    {
        string source = Path.Combine(RepoRoot(), "onboarding");
        string bundled = Path.Combine(AppContext.BaseDirectory, "onboarding");

        string[] files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
        Assert.Contains(Path.Combine(source, "START.md"), files);
        foreach (string file in files)
        {
            string copy = Path.Combine(bundled, Path.GetRelativePath(source, file));
            Assert.True(File.Exists(copy), $"The build output has no '{copy}'.");
            Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(copy));
        }
    }

    /// <summary>The pointer START.md loads is beside the onboarding folder, byte for byte, with the page that explains it.</summary>
    /// <param name="name">A file of <c>tools/agent-pointer/</c> that ships.</param>
    [Theory]
    [InlineData("pointer.js")]
    [InlineData("instructions.md")]
    public void BuildOutput_AgentPointer_HoldsTheFile(string name)
    {
        string source = Path.Combine(RepoRoot(), "tools", "agent-pointer", name);
        string copy = Path.Combine(AppContext.BaseDirectory, "agent-pointer", name);

        Assert.True(File.Exists(copy), $"The build output has no '{copy}'.");
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(copy));
    }

    /// <summary>Walks up from the test binary to the directory holding <c>Huddle.slnx</c>.</summary>
    /// <returns>The repository root.</returns>
    private static string RepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Huddle.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find Huddle.slnx above '{AppContext.BaseDirectory}'.");
    }
}
