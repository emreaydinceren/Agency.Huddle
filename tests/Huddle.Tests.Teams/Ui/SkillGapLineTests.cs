using Bunit;
using Agency.Huddle.App.Components.Teams;
using Agency.Huddle.App.Teams;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Renders <see cref="SkillGapLine"/> on its own: the label, the comma-delimited list in the role's order, and the one button that opens Get more.</summary>
public sealed class SkillGapLineTests
{
    /// <summary>Several missing Skills read as one comma-delimited list in the role's order, and a broken one carries "(not available)".</summary>
    [Fact]
    public async Task Render_SeveralSkills_ListsThemCommaDelimitedInOrder()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<SkillGapLine> cut = ctx.Render<SkillGapLine>(parameters => parameters
            .Add(p => p.Member, "Ada")
            .Add(p => p.Missing, [new MissingSkill("zeta", MissingSkillKind.Installed), new MissingSkill("alpha", MissingSkillKind.Unavailable), new MissingSkill("mid", MissingSkillKind.NotInstalled)]));

        Assert.Equal("Recommended missing skills:", cut.Find(".roster-skillgap-text").TextContent.Trim());
        Assert.Equal("zeta, alpha (not available), mid", cut.Find(".roster-skillgap-list").TextContent.Trim());
    }

    /// <summary>Each Skill is prefixed with its source as source:name, in the role's order.</summary>
    [Fact]
    public async Task Render_SkillsWithSources_PrefixEachWithItsSource()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<SkillGapLine> cut = ctx.Render<SkillGapLine>(parameters => parameters
            .Add(p => p.Member, "Ada")
            .Add(p => p.Missing, [new MissingSkill("meal-planning", MissingSkillKind.NotInstalled, "cooklang/cooklang-skills"), new MissingSkill("health-skill", MissingSkillKind.Installed, "googlarz/health-skill")]));

        Assert.Equal("cooklang/cooklang-skills:meal-planning, googlarz/health-skill:health-skill", cut.Find(".roster-skillgap-list").TextContent.Trim());
    }

    /// <summary>A Skill with an empty or blank source shows its bare name, with no colon.</summary>
    [Fact]
    public async Task Render_SkillWithoutSource_ShowsBareName()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<SkillGapLine> cut = ctx.Render<SkillGapLine>(parameters => parameters
            .Add(p => p.Member, "Ada")
            .Add(p => p.Missing, [new MissingSkill("plain", MissingSkillKind.Installed, ""), new MissingSkill("blank", MissingSkillKind.Installed, "  ")]));

        Assert.Equal("plain, blank", cut.Find(".roster-skillgap-list").TextContent.Trim());
    }

    /// <summary>A broken or withdrawn Skill reads source:name (not available).</summary>
    [Fact]
    public async Task Render_UnavailableSkillWithSource_ReadsSourceNameNotAvailable()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<SkillGapLine> cut = ctx.Render<SkillGapLine>(parameters => parameters
            .Add(p => p.Member, "Ada")
            .Add(p => p.Missing, [new MissingSkill("gone", MissingSkillKind.Unavailable, "acme/skills")]));

        Assert.Equal("acme/skills:gone (not available)", cut.Find(".roster-skillgap-list").TextContent.Trim());
    }

    /// <summary>The line has one button, "Get missing…", that links to Settings, Skills, Get more and names the Agent; nothing in it adds a Skill.</summary>
    [Fact]
    public async Task Render_Skills_HasOneGetMissingButtonAndNoAdd()
    {
        await using MudBunitContext ctx = new();

        IRenderedComponent<SkillGapLine> cut = ctx.Render<SkillGapLine>(parameters => parameters
            .Add(p => p.Member, "Ada")
            .Add(p => p.Missing, [new MissingSkill("a", MissingSkillKind.Installed), new MissingSkill("b", MissingSkillKind.NotInstalled)]));

        Assert.Single(cut.FindAll("a, button"));
        AngleSharp.Dom.IElement button = cut.Find(".roster-skillgap-get-more");
        Assert.Equal("Get missing…", button.TextContent.Trim());
        Assert.Equal("/settings/skills?view=get-more", button.GetAttribute("href"));
        Assert.Equal("Get missing Skills for Ada", button.GetAttribute("aria-label"));
    }
}
