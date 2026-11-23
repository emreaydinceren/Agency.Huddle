using System.Text.RegularExpressions;
using Agency.Huddle.Tests.Css;

namespace Agency.Huddle.Tests.Ui.Teams;

/// <summary>
/// Source-text guards for the step strip of Build a team. A step's badge also wears the Label (<c>.group-label</c>), and a Theme trait
/// recolours the Label from behind a <c>:root</c> scope, so the badge's own colour has to outrank that rule (#776). A browser is not
/// rendered here, so the selectors' weights are compared in the stylesheet source.
/// </summary>
public sealed partial class BuildStepperStyleSourceTests
{
    /// <summary>
    /// The badge of a done or current step writes the primary text on its primary fill, and its rule outranks every rule that colours the
    /// Label from the page root. A tie is a loss: <c>task-form.css</c> is linked after <c>teams.css</c>.
    /// </summary>
    /// <param name="state">The step's state class.</param>
    [Theory]
    [InlineData("build-step-current")]
    [InlineData("build-step-done")]
    public void AppCss_FilledStepBadge_OutranksEveryLabelColour(string state)
    {
        List<(string Selector, string Body)> rules = [.. Rules().Where(static rule => ColourDeclaration().IsMatch(rule.Body))];

        (string badge, string body) = Assert.Single(rules, rule => rule.Selector.Contains($".{state} ", StringComparison.Ordinal) && rule.Selector.Contains(".build-step-badge", StringComparison.Ordinal));
        List<string> labels = [.. rules.Select(static rule => rule.Selector).Where(static selector => LabelFromTheRoot().IsMatch(selector))];

        Assert.Equal("var(--mud-palette-primary-text)", ColourDeclaration().Match(body).Groups["value"].Value);
        Assert.Contains(".group-label", labels);
        Assert.Contains(":root:has([data-hu-labels=\"upper\"]) .group-label", labels);
        Assert.All(labels, label => Assert.True(Weight(badge) > Weight(label), $"'{badge}' must outrank '{label}'."));
    }

    /// <summary>A step still to do keeps the Label's colour: no rule gives the badge a colour outside a done or current step.</summary>
    [Fact]
    public void AppCss_TodoStepBadge_KeepsTheLabelColour()
    {
        Assert.DoesNotContain(
            Rules(),
            static rule => rule.Selector.Contains(".build-step-badge", StringComparison.Ordinal)
                && !rule.Selector.Contains(".build-step-current ", StringComparison.Ordinal)
                && !rule.Selector.Contains(".build-step-done ", StringComparison.Ordinal)
                && ColourDeclaration().IsMatch(rule.Body));
    }

    /// <summary>Every rule of the application's stylesheets, one entry per selector of its list.</summary>
    /// <returns>The selector and the text between the braces.</returns>
    private static IEnumerable<(string Selector, string Body)> Rules() =>
        Rule().Matches(CssText.StripComments(CssText.AppCss()))
            .SelectMany(static rule => rule.Groups["selectors"].Value
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(selector => (selector, rule.Groups["body"].Value)));

    /// <summary>
    /// The class-level specificity of a selector built from classes, attributes and <c>:root</c>. <c>:has()</c> weighs what its argument
    /// weighs, so counting the parts inside it is enough.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The number of classes, attributes and pseudo-classes.</returns>
    private static int Weight(string selector) => WeighingPart().Count(selector);

    [GeneratedRegex(@"(?<selectors>[^{}]+)\{(?<body>[^{}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Rule();

    [GeneratedRegex(@"(?<![\w-])color:\s*(?<value>[^;]+);", RegexOptions.CultureInvariant)]
    private static partial Regex ColourDeclaration();

    [GeneratedRegex(@"^(:root\S* )?\.group-label$", RegexOptions.CultureInvariant)]
    private static partial Regex LabelFromTheRoot();

    [GeneratedRegex(@"\.[\w-]+|\[[^\]]+\]|:root", RegexOptions.CultureInvariant)]
    private static partial Regex WeighingPart();
}
