using System.Text.RegularExpressions;
using Agency.Huddle.App.Components.Settings;
using Agency.Huddle.App.Components.Settings.Skills;
using Agency.Huddle.App.Skills.Ui;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Agency.Huddle.Tests.Ui.SkillPacks;

/// <summary>Pins <see cref="SkillsHelpDialog"/> and <see cref="SkillGuide.Help"/> (Skill Packs spec §6.9.12): Learn more
/// opens the page's help with Close and navigates nowhere, and every help paragraph is in the User Guide word for word.</summary>
public sealed partial class SkillsHelpTests : IDisposable
{
    private readonly SkillsUiFixture fixture = new();

    /// <summary>Disposes the fixture.</summary>
    public void Dispose()
    {
        this.fixture.Dispose();
    }

    /// <summary>Learn more opens the help titled Skills, showing its text and a Close button, and the address does not
    /// change.</summary>
    [Fact]
    public async Task LearnMore_OpensTheHelp_NavigatesNowhere()
    {
        await this.fixture.SeedAsync();
        await using MudBunitContext ctx = this.fixture.NewContext();
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/settings/skills");
        string address = navigation.Uri;
        IRenderedComponent<ContainerFragment> cut = ctx.RenderWithPopovers(static builder =>
        {
            builder.OpenComponent<SkillsPanel>(0);
            builder.CloseComponent();
        });

        await cut.InvokeAsync(() => cut.Find(".skills-learn-more").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal("Skills", cut.Find(".mud-dialog-title").TextContent.Trim()));
        Assert.Equal(Normalise(StripMarkdown(SkillGuide.Help)), Normalise(cut.Find(".skills-help-text").TextContent));
        Assert.Empty(cut.FindAll(".skills-help-dialog .mud-dialog-actions"));
        Assert.NotEmpty(cut.FindAll(".skills-help-dialog .mud-button-close"));
        Assert.Equal(address, navigation.Uri);
    }

    /// <summary>Every paragraph of the help text occurs word for word in the User Guide's section, and the help text does
    /// not exceed 250 words.</summary>
    [Fact]
    public void SkillsHelpText_IsInTheUserGuide()
    {
        const string heading = "The Skills page";
        string guide = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "UserGuide", "skills.md")).Replace("\r\n", "\n", StringComparison.Ordinal);
        int start = guide.IndexOf($"## {heading}\n", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The User Guide's Skills page has no '{heading}' section.");
        int end = guide.IndexOf("\n#", start + 4, StringComparison.Ordinal);
        string subsection = guide[start..(end < 0 ? guide.Length : end)];
        string help = SkillGuide.Help.Replace("\r\n", "\n", StringComparison.Ordinal);

        IReadOnlyList<string> paragraphs = [.. help.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

        Assert.NotEmpty(paragraphs);
        Assert.All(paragraphs, paragraph => Assert.Contains(paragraph, subsection, StringComparison.Ordinal)); // contains-ok: each paragraph must occur in the guide's section, which holds more
        Assert.InRange(Words().Count(help), 1, 250);
    }

    /// <summary>The repository root, found from the test output folder.</summary>
    private static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Huddle.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Huddle.slnx was not found above the test output.");
    }

    /// <summary>The text with Markdown emphasis removed, as the rendered page reads.</summary>
    private static string StripMarkdown(string markdown) => markdown.Replace("**", string.Empty, StringComparison.Ordinal);

    /// <summary>Runs of white space collapsed to one space.</summary>
    private static string Normalise(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex(@"\S+", RegexOptions.CultureInvariant)]
    private static partial Regex Words();
}
