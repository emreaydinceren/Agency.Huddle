using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Agency.Huddle.App.Appearance;
using Agency.Huddle.App.Themes;
using Agency.Huddle.App.Themes.Skins;
using Microsoft.Extensions.DependencyInjection;
using Agency.Huddle.Tests.Pipes;

namespace Agency.Huddle.Tests.Ui;

/// <summary>
/// Exercises how <c>MainLayout.razor</c> applies <see cref="Agency.Huddle.App.Appearance.AppearanceStore"/>'s
/// resolved state to MudBlazor's <c>MudThemeProvider</c>, now that a <c>MudTheme</c> is the single
/// source of theming: there is no <c>themes/{id}.css</c> link and no inline override
/// <c>&lt;style&gt;</c> for <c>App.razor</c> to emit any more - the provider renders its own
/// <c>&lt;style class='mud-theme-provider'&gt;</c> block directly from the C# <see cref="MudBlazor.MudTheme"/>,
/// prerendered into the initial HTML response the same way the rest of the interactive circuit is.
/// Writes <see cref="TeamWebApplicationFactory.AppearanceJsonPath"/> before <c>CreateClient()</c> so
/// the store's constructor reads it on first resolve.
/// </summary>
public sealed class AppearanceRenderingTests
{
    // The exact CSS custom property MudThemeProvider.GenerateTheme emits for Palette.Background, in
    // MudColor's default (rgba) string form. Present in the response only when the "Lumen Light"
    // theme's palette actually rendered. The constant keeps its historical name.
    private const string LightPrimaryVariable = "--mud-palette-background: rgba(255,255,255,1);";

    // The counterpart for "Lumen Dark", present only when IsDarkMode resolved to true before the
    // response was written. Kept as the literal rendered rgba because that is what reaches the browser.
    private const string DarkPrimaryVariable = "--mud-palette-background: rgba(8,8,11,1);";

    // Lumen Light's own Primary (#7368d3).
    private const string BrandPrimaryVariable = "--mud-palette-primary: rgba(115,104,211,1);";

    // Nordic Dark's own page ground, #14181a (fjord slate). Asserted rather than its Primary because a
    // background is this theme's and no other's.
    private const string NordicDarkBackgroundVariable = "--mud-palette-background: rgba(20,24,26,1);";

    // Nordic Light's own page ground, #f6f6f1: the default Theme's, present when a first run rendered it.
    private const string NordicLightBackgroundVariable = "--mud-palette-background: rgba(246,246,241,1);";

    /// <summary>
    /// With no <c>appearance.json</c> - a first run - the shell links no <c>themes/</c> stylesheet (that mechanism
    /// is gone entirely) and renders the default, Nordic Light: its marker and its light palette, through MudBlazor's own
    /// generated <c>&lt;style&gt;</c> block.
    /// </summary>
    [Fact]
    public async Task AppShell_WithNoAppearanceFile_RendersNordicLight()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);
        IHtmlDocument page = new HtmlParser().ParseDocument(html);

        Assert.DoesNotContain("themes/", html, StringComparison.Ordinal);
        Assert.Equal("nordic-light", Assert.Single(page.QuerySelectorAll("span.theme-marker")).GetAttribute("data-huddle-theme"));
        Assert.Contains(NordicLightBackgroundVariable, html, StringComparison.Ordinal); // contains-ok: rendered CSS variable text
        Assert.DoesNotContain(LightPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>A saved Theme wins over the default on the first render: a file naming Lumen Light renders Lumen Light, not Nordic Light.</summary>
    [Fact]
    public async Task AppShell_WithASavedLightTheme_RendersItInsteadOfTheDefault()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-light\"}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);
        IHtmlDocument page = new HtmlParser().ParseDocument(html);

        Assert.Equal("lumen-light", Assert.Single(page.QuerySelectorAll("span.theme-marker")).GetAttribute("data-huddle-theme"));
        Assert.Contains(LightPrimaryVariable, html, StringComparison.Ordinal); // contains-ok: rendered CSS variable text
        Assert.DoesNotContain(NordicLightBackgroundVariable, html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Selecting a dark theme is the whole of selecting dark mode: the file names a theme and
    /// nothing else, and the dark palette renders, with no page reload involved - the provider lives
    /// in the render tree.
    /// </summary>
    [Fact]
    public async Task AppShell_WithADarkThemeSelected_RendersTheDarkPalette()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-dark\"}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);

        Assert.Contains(DarkPrimaryVariable, html, StringComparison.Ordinal);
        Assert.DoesNotContain(LightPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>
    /// The regression this whole change exists for. An <c>appearance.json</c> written before the
    /// light/dark control was folded into the theme can say <c>"theme": "nordic-dark"</c> and
    /// <c>"dark": "light"</c> at the same time. That used to render the light palette a dark theme
    /// borrowed - which was Huddle's own - so the application showed Huddle Light under Nordic
    /// Dark's name. Now the theme decides, the retired key is ignored, and Nordic Dark's real
    /// palette renders.
    /// </summary>
    [Fact]
    public async Task AppShell_WithARetiredLightPreferenceBesideADarkTheme_StillRendersThatThemesOwnPalette()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"nordic-dark\",\"dark\":\"light\"}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);

        Assert.Contains(NordicDarkBackgroundVariable, html, StringComparison.Ordinal); // contains-ok: rendered CSS variable text
        Assert.DoesNotContain(LightPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>An unknown theme id is a warning, never a failure: the page still renders, with the catalog's default theme applied instead of a 500 or a blank palette.</summary>
    [Fact]
    public async Task AppShell_WithAnUnknownThemeId_StillRendersTheDefaultTheme()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"nonsense\"}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);

        Assert.Contains(NordicLightBackgroundVariable, html, StringComparison.Ordinal); // contains-ok: rendered CSS variable text
    }

    /// <summary>
    /// A customized <c>palette.primary</c> for the shown Theme renders that colour, not the Theme's own Primary - from a
    /// plain HTTP GET, with no browser JavaScript involved: the customization is a server-persisted value known
    /// synchronously on the very first render.
    /// </summary>
    [Fact]
    public async Task AppShell_WithACustomizedPrimary_RendersThatColourNotTheThemesOwn()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-light\",\"customizations\":{\"lumen-light\":{\"palette\":{\"primary\":\"#00b294\"}}}}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);

        Assert.Contains("--mud-palette-primary:", html, StringComparison.Ordinal);
        Assert.DoesNotContain(BrandPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>With no customization the shell renders the Theme's own Primary rather than an error or a blank palette.</summary>
    [Fact]
    public async Task AppShell_WithNoCustomization_RendersTheThemesOwnPrimary()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-light\"}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);

        Assert.Contains(BrandPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>A customization of another Theme does not touch the shown one.</summary>
    [Fact]
    public async Task AppShell_WithAnotherThemesCustomization_RendersTheShownThemesOwnPrimary()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-light\",\"customizations\":{\"nordic-light\":{\"palette\":{\"primary\":\"#00b294\"}}}}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);

        Assert.Contains(BrandPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>A customized token reaches the <c>hu-skin</c> block of the prerendered page.</summary>
    [Fact]
    public async Task AppShell_WithACustomizedToken_RendersItInTheSkinBlock()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-light\",\"customizations\":{\"lumen-light\":{\"tokens\":{\"ground.rail\":\"#112233\"}}}}");
        using HttpClient client = factory.CreateClient();

        string html = await client.GetStringAsync("/", ct);

        Assert.Contains("--hu-ground-rail:#112233;", SkinStyleOf(html), StringComparison.Ordinal);
    }

    /// <summary>An invalid customization never breaks the render: the page is the Theme without it.</summary>
    [Fact]
    public async Task AppShell_WithAnInvalidCustomization_StillRendersTheTheme()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-light\",\"customizations\":{\"lumen-light\":{\"palette\":{\"primary\":\"nope\"},\"tokens\":{\"ground.rail\":\"url(x)\"}}}}");
        using HttpClient client = factory.CreateClient();

        var html = await client.GetStringAsync("/", ct);

        Assert.Contains(BrandPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>
    /// An <c>appearance.json</c> written by the previous release (<c>custom-accent</c> with an <c>accentColor</c>) opens as Lumen
    /// Light with that colour as its Primary: the migration reaches the first render.
    /// </summary>
    [Fact]
    public async Task AppShell_WithALegacyCustomAccentFile_RendersLumenLightWithTheColour()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"custom-accent\",\"accentColor\":\"#00b294\"}");
        using HttpClient client = factory.CreateClient();

        string html = await client.GetStringAsync("/", ct);
        IHtmlDocument page = new HtmlParser().ParseDocument(html);

        Assert.Equal("lumen-light", Assert.Single(page.QuerySelectorAll("span.theme-marker")).GetAttribute("data-huddle-theme"));
        Assert.Contains(LightPrimaryVariable, html, StringComparison.Ordinal);
        Assert.DoesNotContain(BrandPrimaryVariable, html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Selecting Nordic Light renders the Theme marker with its id and Nordic's ten <c>data-hu-*</c> trait values, and
    /// the <c>hu-skin</c> block carries the reading face <c>--font-read</c> with "Literata"; no pack stylesheet is linked.
    /// </summary>
    [Fact]
    public async Task AppShell_WithNordicSelected_MarksTheThemeAndItsTraits()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"nordic-light\"}");
        using HttpClient client = factory.CreateClient();

        string html = await client.GetStringAsync("/", ct);
        IHtmlDocument page = new HtmlParser().ParseDocument(html);

        IElement marker = Assert.Single(page.QuerySelectorAll("span.theme-marker"));
        Assert.Equal("nordic-light", marker.GetAttribute("data-huddle-theme"));
        Assert.False(marker.HasAttribute("data-theme-pack"));
        Dictionary<string, string> expected = new(StringComparer.Ordinal)
        {
            ["data-hu-message"] = "row",
            ["data-hu-send"] = "text",
            ["data-hu-status"] = "pill",
            ["data-hu-labels"] = "upper",
            ["data-hu-composer"] = "card",
            ["data-hu-nav"] = "tile",
            ["data-hu-surface"] = "paper",
            ["data-hu-voice"] = "book",
        };
        foreach (KeyValuePair<string, string> pair in expected)
        {
            Assert.Equal(pair.Value, marker.GetAttribute(pair.Key));
        }

        string css = SkinStyleOf(html);
        Assert.Matches("--font-read:[^;]*Literata", css);
        Assert.Empty(page.QuerySelectorAll("link[rel='stylesheet'][href*='packs/']"));
    }

    /// <summary>The marker carries no <c>data-theme-pack</c> attribute for any Theme: the pack mechanism is gone.</summary>
    [Fact]
    public async Task Marker_HasNoPackAttribute()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        using HttpClient client = factory.CreateClient();

        string html = await client.GetStringAsync("/", ct);
        IHtmlDocument page = new HtmlParser().ParseDocument(html);

        IElement marker = Assert.Single(page.QuerySelectorAll("span.theme-marker"));
        Assert.Equal("nordic-light", marker.GetAttribute("data-huddle-theme"));
        Assert.False(marker.HasAttribute("data-theme-pack"));
    }

    /// <summary>Extracts the raw content of the skin style block from a prerendered response, or fails when there is not exactly one.</summary>
    /// <param name="html">The response body.</param>
    private static string SkinStyleOf(string html)
    {
        MatchCollection blocks = Regex.Matches(html, "<style id=\"hu-skin\">(?<css>.*?)</style>", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        return Assert.Single(blocks).Groups["css"].Value;
    }

    /// <summary>
    /// The layout prerenders the skin as one raw <c>&lt;style id="hu-skin"&gt;</c> block (C10): every registry token is
    /// declared, and nothing in it is HTML-encoded, so the quotes in a font stack survive the prerender.
    /// </summary>
    [Fact]
    public async Task AppShell_RendersSkinStyleBlock()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        using HttpClient client = factory.CreateClient();

        string html = await client.GetStringAsync("/", ct);
        string css = SkinStyleOf(html);

        Assert.Matches(@"^:root\{.*\}$", css);
        foreach (Token token in SkinTokens.All)
        {
            Assert.Matches(Regex.Escape(token.CssName) + ":", css);
        }

        Assert.DoesNotContain("&quot;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("&amp;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("&#", css, StringComparison.Ordinal);
    }

    /// <summary>The marker carries the ten structural traits as <c>data-hu-*</c> attributes, at Lumen Light's when it is selected.</summary>
    [Fact]
    public async Task AppShell_MarkerCarriesTenTraitAttributes()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        File.WriteAllText(factory.AppearanceJsonPath, "{\"theme\":\"lumen-light\"}");
        using HttpClient client = factory.CreateClient();

        string html = await client.GetStringAsync("/", ct);
        IHtmlDocument page = new HtmlParser().ParseDocument(html);

        IElement marker = Assert.Single(page.QuerySelectorAll("span.theme-marker"));
        Dictionary<string, string> expected = new(StringComparer.Ordinal)
        {
            ["data-hu-message"] = "row",
            ["data-hu-send"] = "square",
            ["data-hu-status"] = "glyph",
            ["data-hu-labels"] = "sentence",
            ["data-hu-composer"] = "card",
            ["data-hu-nav"] = "tile",
            ["data-hu-surface"] = "hairline",
            ["data-hu-voice"] = "plain",
            ["data-hu-ids"] = "mono",
        };
        Assert.Equal(expected.Count, marker.Attributes.Count(static attribute => attribute.Name.StartsWith("data-hu-", StringComparison.Ordinal)));
        foreach (KeyValuePair<string, string> pair in expected)
        {
            Assert.Equal(pair.Value, marker.GetAttribute(pair.Key));
        }
    }

    /// <summary>
    /// Switching the Theme through the appearance store re-renders the skin block from the newly selected descriptor: still
    /// exactly one block, and byte-for-byte that descriptor's own. (Every shipped skin overrides no token yet, so two Themes'
    /// blocks are equal today; <c>Descriptor_TokenOverride_ChangesStyleBlock</c> pins that an override changes the block.)
    /// </summary>
    [Fact]
    public async Task AppShell_ThemeChange_ReplacesStyleBlock()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(10));
        CancellationToken ct = cts.Token;

        await using TeamWebApplicationFactory factory = new() { Budget = cts };
        using HttpClient client = factory.CreateClient();

        _ = SkinStyleOf(await client.GetStringAsync("/", ct));
        factory.Services.GetRequiredService<AppearanceStore>().Save("nordic-dark");
        string html = await client.GetStringAsync("/", ct);
        string after = SkinStyleOf(html);

        ThemeDescriptor nordicDark = ThemeCatalog.BuiltIn.Single(static descriptor => descriptor.Id == "nordic-dark");
        Assert.Equal(nordicDark.StyleBlock, $"<style id=\"hu-skin\">{after}</style>");
        Assert.Equal("nordic-dark", new HtmlParser().ParseDocument(html).QuerySelector("span.theme-marker")?.GetAttribute("data-huddle-theme"));
    }
}
