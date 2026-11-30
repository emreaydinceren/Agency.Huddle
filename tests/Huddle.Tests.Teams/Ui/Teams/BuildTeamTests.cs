using System.Globalization;
using Agency.Huddle.Tests.Factories;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Components.Pages;
using Agency.Huddle.App.Components.Teams;
using Agency.Huddle.App.Agents;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.HiringPool;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Pipes;
using Agency.Huddle.App.Profile;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Agents;
using Agency.Huddle.Tests.Elicitation;
using Agency.Huddle.Tests.Teams;

namespace Agency.Huddle.Tests.Ui.Teams;

/// <summary>
/// Pins step 1 of the Build a team page <c>BuildTeam</c>: the route, the one h1, the four-step strip, the team type
/// cards (eight to begin with, every type after "All N team types"), "You have one" for a type a Team already uses,
/// and a chosen type completing step 1 and being kept in the address.
/// </summary>
public sealed class BuildTeamTests
{
    private const string Card = ".build-team-section:not(.build-team-hire) button.team-type-card";

    /// <summary>The page declares the one route <c>/teams/build</c>; an existing Team is edited in its Team page's Details and Members tabs, not on a page of its own.</summary>
    [Fact]
    public void Route_IsTeamsBuild()
    {
        string template = Assert.Single(typeof(BuildTeam)
            .GetCustomAttributes(typeof(RouteAttribute), inherit: false)
            .OfType<RouteAttribute>()
            .Select(route => route.Template));

        Assert.Equal("/teams/build", template);
    }

    /// <summary>The page opens with <c>PageHeader</c>: the only h1 reads "Build a team" at Typo.h5, inside a <c>pa-4</c> container.</summary>
    [Fact]
    public async Task Header_IsBuildATeamAsTheOnlyH1()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement heading = Assert.Single(cut.FindAll("h1"));
        Assert.Equal("Build a team", heading.TextContent.Trim());
        Assert.Contains("mud-typography-h5", heading.ClassList);
        Assert.Contains("pa-4", cut.Find(".build-team.mud-container").ClassList);
    }

    /// <summary>With no choice made, the strip lists all four steps and step 1 is the current one.</summary>
    [Fact]
    public async Task Stepper_NothingChosen_ShowsFourStepsWithStepOneCurrent()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<IElement> steps = cut.FindAll("ol.build-stepper > li");
        Assert.Equal(["Team type", "Team details", "Hire", "Approve"], steps.Select(step => step.QuerySelector(".build-step-label")?.TextContent.Trim()));
        Assert.Equal("step", steps[0].GetAttribute("aria-current"));
        Assert.Null(steps[1].GetAttribute("aria-current"));
    }

    /// <summary>Every type is a card in the one grid (the stylesheet lays it out in two rows that scroll right) and there is no "All N team types" button.</summary>
    [Fact]
    public async Task Grid_ShowsEveryTypeAndNoAllButton()
    {
        using Fixture fixture = new(typeCount: 10);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal(11, cut.FindAll(Card).Count);
        Assert.Empty(cut.FindAll("button.build-team-all"));
        Assert.Single(cut.FindAll("div.team-type-grid"));
    }

    /// <summary>A card names its manager and the roles around it: the manager is not counted among the roles.</summary>
    [Fact]
    public async Task Card_CountsRolesBesidesTheManager()
    {
        using Fixture fixture = new(typeCount: 1);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("Manager + 2 roles", cut.FindAll(".team-type-roles")[1].TextContent.Trim());
    }

    /// <summary>Pressing a card marks it pressed, completes step 1 with the type's name and puts the choice in the address.</summary>
    [Fact]
    public async Task Pick_MarksCardCompletesStepOneAndKeepsChoiceInTheAddress()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        Assert.Equal("true", cut.FindAll(Card)[1].GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.FindAll(Card)[2].GetAttribute("aria-pressed"));
        IReadOnlyList<IElement> steps = cut.FindAll("ol.build-stepper > li");
        Assert.Equal("build-step build-step-done", steps[0].ClassName);
        Assert.Equal("Type 01", steps[0].QuerySelector(".build-step-detail")?.TextContent.Trim());
        Assert.Equal("/teams/build?type=t01", new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).PathAndQuery);
    }

    /// <summary>Pressing the chosen card again clears the choice and the address.</summary>
    [Fact]
    public async Task Pick_SameCardAgain_ClearsTheChoice()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.FindAll(Card)[0].ClickAsync());
        await cut.InvokeAsync(() => cut.FindAll(Card)[0].ClickAsync());

        Assert.Equal("false", cut.FindAll(Card)[0].GetAttribute("aria-pressed"));
        Assert.DoesNotContain("type=", ctx.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
        Assert.Equal("Choose one", cut.Find("ol.build-stepper > li .build-step-detail").TextContent.Trim());
    }

    /// <summary>Choosing a type scrolls the Team details section to the top, smoothly, and focuses the Team name field (#761).</summary>
    [Fact]
    public async Task Pick_ChoosingAType_ScrollsTeamDetailsIntoViewAndFocusesTheName()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Module(JsModule.Scroll).Setup<bool>("intoView", _ => true).SetResult(true);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        cut.WaitForAssertion(() =>
        {
            JSRuntimeInvocation call = Assert.Single(ctx.Module(JsModule.Scroll).Invocations["intoView"]);
            Assert.Equal("build-team-details", call.Arguments[0]);
            Assert.NotNull(cut.Find("#build-team-details"));
        });
    }

    /// <summary>Pressing the chosen card again clears the type and does not scroll: only choosing scrolls (#761).</summary>
    [Fact]
    public async Task Pick_SameCardAgain_DoesNotScrollAgain()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Module(JsModule.Scroll).Setup<bool>("intoView", _ => true).SetResult(true);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());
        cut.WaitForAssertion(() => Assert.Single(ctx.Module(JsModule.Scroll).Invocations["intoView"]));

        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        Assert.Equal("false", cut.FindAll(Card)[1].GetAttribute("aria-pressed"));
        Assert.Single(ctx.Module(JsModule.Scroll).Invocations["intoView"]);
    }

    /// <summary>A type in the address, present on arrival, does not scroll or take focus (#761).</summary>
    [Fact]
    public async Task TypeInTheAddress_OnArrival_DoesNotScroll()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Module(JsModule.Scroll).Setup<bool>("intoView", _ => true).SetResult(true);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t01");

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Single(cut.FindAll(Card + "[aria-pressed=true]"));
        Assert.Empty(ctx.Module(JsModule.Scroll).Invocations["intoView"]);
    }

    /// <summary>Pressing a type card on a Team's own Details tab changes nothing and does not scroll (#761).</summary>
    [Fact]
    public async Task EditMode_PressingATypeCard_DoesNotScroll()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Catalog.Teams = [new TeamSummary("Core", [], [], true) { TeamType = new VersionedRef("t02", "1.0.0") }];
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Module(JsModule.Scroll).Setup<bool>("intoView", _ => true).SetResult(true);
        IRenderedComponent<ContainerFragment> cut = RenderEdit(ctx, "Core");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".build-team-name")));

        await cut.InvokeAsync(() => cut.FindAll(Card)[0].ClickAsync());

        Assert.Empty(ctx.Module(JsModule.Scroll).Invocations["intoView"]);
    }

    /// <summary>A type in the address is chosen on arrival.</summary>
    [Fact]
    public async Task TypeInTheAddress_IsChosenOnArrival()
    {
        using Fixture fixture = new(typeCount: 10);
        await using MudBunitContext ctx = fixture.NewContext();

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t10");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement pressed = Assert.Single(cut.FindAll(Card + "[aria-pressed=true]"));
        Assert.Equal("Type 10", pressed.QuerySelector(".team-type-name")?.TextContent.Trim());
        Assert.Equal(11, cut.FindAll(Card).Count);
    }

    /// <summary>A type a Team already uses is marked "You have one", and the intro names it.</summary>
    [Fact]
    public async Task OwnedType_ShowsYouHaveOneAndIsNamedInTheIntro()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Catalog.Teams = [new TeamSummary("Core", [], [], true) { TeamType = new VersionedRef("t02", "1.0.0") }];
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IElement owned = Assert.Single(cut.FindAll(".team-type-owned"));
        Assert.Equal("You have one", owned.TextContent.Trim());
        Assert.Equal("Type 02", owned.Closest(Card)?.QuerySelector(".team-type-name")?.TextContent.Trim());
        Assert.Equal("Huddle hires a manager and the roles around it. 3 types — you already run Type 02.", cut.Find(".build-team-intro").TextContent.Trim());
    }

    /// <summary>On a Team's own Details tab the type cards carry no "You have one" (#709), and the empty purpose and Library folder show a placeholder.</summary>
    [Fact]
    public async Task EditMode_ShowsNoYouHaveOne_AndPlaceholdersOnEmptyOptionalFields()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Catalog.Teams = [new TeamSummary("Core", [], [], true) { TeamType = new VersionedRef("t02", "1.0.0") }];
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderEdit(ctx, "Core");

        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll(".team-type-owned"));
            Assert.Equal("Add a line about this Team…", cut.Find(".build-team-purpose textarea").GetAttribute("placeholder"));
            Assert.Equal("None", cut.Find(".build-team-workspace input").GetAttribute("placeholder"));
        });
    }

    /// <summary>With no Chief of Staff Persona the header has no subtitle.</summary>
    [Fact]
    public async Task NoChiefOfStaff_HasNoSubtitle()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Empty(cut.FindAll(".page-header-subtitle"));
    }

    /// <summary>Nothing of step 2 shows until a type is chosen; choosing one opens "Team details" with the type's name filled in.</summary>
    [Fact]
    public async Task Details_ShowOnlyOnceATypeIsChosen_WithTheTypeNameFilledIn()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Assert.Empty(cut.FindAll(".build-team-details"));

        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        Assert.Equal("Team details", cut.Find("#build-team-details-heading").TextContent.Trim());
        Assert.Equal("Type 01", cut.Find(".build-team-name input").GetAttribute("value"));
        Assert.Equal("Team name", cut.Find(".build-team-name label").TextContent.Trim());
        Assert.Equal("What it’s for", cut.Find(".build-team-purpose label").TextContent.Trim());
        Assert.Equal("4", cut.Find(".build-team-purpose textarea").GetAttribute("rows")); // Q-B3-1: long text is 4 rows
        Assert.Equal("Library folder", cut.Find(".build-team-workspace label").TextContent.Trim());
        IReadOnlyList<IElement> steps = cut.FindAll("ol.build-stepper > li");
        Assert.Equal("build-step build-step-done", steps[1].ClassName);
        Assert.Equal("Type 01", steps[1].QuerySelector(".build-step-detail")?.TextContent.Trim());
        Assert.Equal("build-step build-step-current", steps[2].ClassName);
    }

    /// <summary>A name that matches an existing Team is refused with the same words as New team from a type, and step 2 stays open.</summary>
    [Fact]
    public async Task Details_ExistingTeamName_IsRefusedAndKeepsStepTwoOpen()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Catalog.Teams = [new TeamSummary("Core", [], [], true)];
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("core"));

        Assert.Equal("A Team with that name exists.", cut.Find(".build-team-name .mud-input-helper-text").TextContent.Trim());
        Assert.Equal("build-step build-step-current", cut.FindAll("ol.build-stepper > li")[1].ClassName);
    }

    /// <summary>A name that matches an archived Team is refused up front with the provisioner's text, and step 2 stays open.</summary>
    [Fact]
    public async Task Details_ArchivedTeamName_IsRefusedWithTheProvisionersText()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Folders.ArchivedNames = ["Home"];
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("home"));

        Assert.Equal("A Team named Home is archived. Unarchive it or pick another name.", cut.Find(".build-team-name .mud-input-helper-text").TextContent.Trim());
        Assert.Equal("build-step build-step-current", cut.FindAll("ol.build-stepper > li")[1].ClassName);
    }

    private static string OwnFolder(Fixture fixture, string team) => Path.GetFullPath(Path.Combine(fixture.DirPath, new TeamOptions().Teams.Dir, team));

    private static string WorkspaceValue(IRenderedComponent<ContainerFragment> cut) => cut.Find(".build-team-workspace input").GetAttribute("value") ?? string.Empty;

    /// <summary>A new build's "Library folder" starts as the Team's own folder under the Teams folder, named from the type's name.</summary>
    [Fact]
    public async Task Details_LibraryFolder_StartsAsTheTeamsOwnFolder()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        Assert.Equal(OwnFolder(fixture, "Type 01"), WorkspaceValue(cut));
        Assert.Empty(cut.FindAll(".build-team-workspace .mud-input-helper-text"));
        Assert.Equal("build-step build-step-done", cut.FindAll("ol.build-stepper > li")[1].ClassName);
    }

    /// <summary>The folder follows the Team name as it is typed until the Human edits the folder; after that it stays what they wrote, and clearing it keeps it empty.</summary>
    [Fact]
    public async Task Details_LibraryFolder_FollowsTheNameUntilEditedByHand()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Home"));

        Assert.Equal(OwnFolder(fixture, "Home"), WorkspaceValue(cut));

        await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(fixture.DirPath));
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Away"));

        Assert.Equal(fixture.DirPath, WorkspaceValue(cut));

        await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(string.Empty));
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Other"));

        Assert.Equal(string.Empty, WorkspaceValue(cut));
        Assert.Empty(cut.FindAll(".build-team-workspace .mud-input-helper-text"));
    }

    /// <summary>The Team's own folder is accepted although it does not exist yet, however it is written (trailing separator, other case on Windows); another missing folder, or a sub-folder of it, is still refused.</summary>
    [Fact]
    public async Task Details_LibraryFolder_OwnFolderAcceptedWhileMissing_OthersRefused()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.FindAll(Card)[1].ClickAsync());
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Home"));
        string own = OwnFolder(fixture, "Home");
        Assert.False(Directory.Exists(own));

        foreach (string typed in new[] { own, own + Path.DirectorySeparatorChar, Path.Combine(fixture.DirPath, "Teams", "..", "Teams", "Home") })
        {
            await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(typed));

            Assert.Empty(cut.FindAll(".build-team-workspace .mud-input-helper-text"));
            Assert.Equal("build-step build-step-done", cut.FindAll("ol.build-stepper > li")[1].ClassName);
        }

        foreach (string typed in new[] { Path.Combine(own, "site"), OwnFolder(fixture, "Elsewhere") })
        {
            await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(typed));

            Assert.Equal("That folder does not exist.", cut.Find(".build-team-workspace .mud-input-helper-text").TextContent.Trim());
        }
    }

    /// <summary>Approve &amp; hire with the Team's own folder set by hand, which does not exist yet, shows no error, creates the folder and writes it as the Team's workspace.</summary>
    [Fact]
    public async Task Approve_OwnFolderMissing_CreatesItAndWritesItAsTheWorkspace()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t01");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Home"));
        string own = OwnFolder(fixture, "Home");
        await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(own));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());
        const string Button = "button.build-team-approve-button";
        Assert.Empty(cut.FindAll(".build-team-workspace .mud-input-helper-text"));
        Assert.False(cut.Find(Button).HasAttribute("disabled"));
        Assert.False(Directory.Exists(own));

        await cut.InvokeAsync(() => cut.Find(Button).ClickAsync());

        Assert.True(Directory.Exists(own));
        Assert.Equal(own, fixture.Folders.CreatedFile?.Workspace);
    }

    /// <summary>On a Team's own Details tab the folder shows what <c>_team.md</c> holds: no default is invented for a Team that has none.</summary>
    [Fact]
    public async Task EditMode_LibraryFolder_ShowsTheTeamFileValueAndNoDefault()
    {
        using Fixture fixture = new(typeCount: 3);
        string repo = Path.Combine(fixture.DirPath, "repo");
        Directory.CreateDirectory(repo);
        fixture.Catalog.Teams =
        [
            new TeamSummary("Core", [], [], true) { TeamType = new VersionedRef("t01", "1.0.0"), Workspace = repo },
            new TeamSummary("Bare", [], [], true) { TeamType = new VersionedRef("t01", "1.0.0") },
        ];
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> core = RenderEdit(ctx, "Core");
        core.WaitForAssertion(() => Assert.Equal(repo, WorkspaceValue(core)));
        await using MudBunitContext second = fixture.NewContext();
        IRenderedComponent<ContainerFragment> bare = RenderEdit(second, "Bare");

        bare.WaitForAssertion(() => Assert.Equal(string.Empty, WorkspaceValue(bare)));
    }

    /// <summary>The "Library folder" of a type that requires a repository starts empty, even with a name, and blocks until one is chosen; a missing folder is refused, and an existing one is allowed.</summary>
    [Fact]
    public async Task Details_LibraryFolder_RequiredTypeStartsEmptyAndIsValidated()
    {
        using Fixture fixture = new(typeCount: 3);
        Directory.CreateDirectory(Path.GetFullPath(Path.Combine(fixture.DirPath, new TeamOptions().Teams.Dir)));
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.FindAll(Card)[2].ClickAsync());

        Assert.Equal("Library folder", cut.Find(".build-team-workspace label").TextContent.Trim());
        Assert.Equal(string.Empty, WorkspaceValue(cut));
        Assert.Equal("build-step build-step-current", cut.FindAll("ol.build-stepper > li")[1].ClassName);

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Home"));

        Assert.Equal(string.Empty, WorkspaceValue(cut));

        await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(Path.Combine(fixture.DirPath, "nowhere")));

        Assert.Equal("That folder does not exist.", cut.Find(".build-team-workspace .mud-input-helper-text").TextContent.Trim());
        Assert.Equal("build-step build-step-current", cut.FindAll("ol.build-stepper > li")[1].ClassName);

        await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(fixture.DirPath));

        Assert.Empty(cut.FindAll(".build-team-workspace .mud-input-helper-text"));
        Assert.Equal("build-step build-step-done", cut.FindAll("ol.build-stepper > li")[1].ClassName);
    }

    /// <summary>A type that requires a workspace keeps step 2 open, and says what it needs by the type's own word, until a folder is named.</summary>
    [Fact]
    public async Task Details_TypeRequiringAWorkspace_NeedsAFolder()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.FindAll(Card)[2].ClickAsync());

        Assert.Equal("Choose this Team's project folder.", cut.Find(".build-team-workspace .mud-input-helper-text").TextContent.Trim());
        Assert.Equal("build-step build-step-current", cut.FindAll("ol.build-stepper > li")[1].ClassName);
        Assert.Empty(cut.FindAll(".build-team-hire"));

        await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(fixture.DirPath));

        Assert.Equal("build-step build-step-done", cut.FindAll("ol.build-stepper > li")[1].ClassName);
    }

    /// <summary>A type offering several processes lets the Human choose one, starting on its default; a type with one asks nothing.</summary>
    [Fact]
    public async Task Details_ProcessChoice_ShowsOnlyWhenTheTypeOffersSeveral()
    {
        using Fixture fixture = new(typeCount: 1, managedJob: true);
        await using MudBunitContext one = fixture.NewContext();
        one.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t01");
        IRenderedComponent<ContainerFragment> single = Render(one);
        Assert.Empty(single.FindAll(".build-team-process"));

        await using MudBunitContext two = fixture.NewContext();
        two.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t97");
        IRenderedComponent<ContainerFragment> several = Render(two);

        Assert.Equal("flow", several.Find(".build-team-process input").GetAttribute("value"));
    }

    /// <summary>Approving a typed Team gives it the type's process before anyone is hired, and its manager the onboarding steps once it runs: the two things a Team needs that used to wait on the manager's card.</summary>
    [Fact]
    public async Task Approve_ProvisionsTheProcessAndOnboardsTheManager()
    {
        using Fixture fixture = new(typeCount: 1, managedJob: true);
        fixture.PointFoldersAtDisk(new VersionedRef("t97", "1.0.0"));
        fixture.Gate.OnWait = _ => Assert.True(File.Exists(fixture.AgentsMdPath));
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t97");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        string manager = cut.Find(".roster-name").TextContent.Trim();

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.StartsWith("# Flow", File.ReadAllText(fixture.AgentsMdPath), StringComparison.Ordinal); // contains-ok: haystack is the written process file, whose settings are split off
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(manager, Assert.Single(fixture.Poster.OneToOnePosts).Manager);
            Assert.Empty(fixture.Poster.Posts);
        });
    }

    /// <summary>A manager drafted from a type carries the role's Skills, which add the Second Brain's to the job's; the same job on a Blank Team carries only its own.</summary>
    [Fact]
    public async Task Approve_ManagerRole_CarriesTheSecondBrainSkills()
    {
        using Fixture fixture = new(typeCount: 1, managedJob: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t97");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Count > 0);
        Assert.True(PersonaFrontmatter.TryReadIdentity(hired.Text, out PersonaIdentity? identity, out _));
        Assert.Equal(["ext-skill", "ingest", "wrap-up", "brain-check"], identity.Skills);
    }

    /// <summary>A custom role with no instructions hires an Agent with text to work from, not a half-created Team: the role's description, or else its title.</summary>
    [Theory]
    [InlineData("Grows things.", "Grows things.")]
    [InlineData("", "Gardener")]
    public async Task Approve_CustomRoleWithoutInstructions_StillHires(string description, string expected)
    {
        using Fixture fixture = new(typeCount: 3);
        _ = fixture.Roles.Add("Gardener", description, string.Empty, ModelTier.Fast);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Gardener']").ClickAsync());

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        Assert.EndsWith(expected, hired.Text.TrimEnd(), StringComparison.Ordinal); // contains-ok: haystack is the Persona file, whose frontmatter comes first
    }

    /// <summary>The hard-coded Blank Team is the first card, says you decide everything, and is not counted among the types.</summary>
    [Fact]
    public async Task BlankTeam_IsTheFirstCard_AndNotCountedAmongTheTypes()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<IElement> cards = cut.FindAll(Card);
        Assert.Equal(4, cards.Count);
        Assert.Equal("Blank Team", cards[0].QuerySelector(".team-type-name")?.TextContent.Trim());
        Assert.Equal("You decide everything", cards[0].QuerySelector(".team-type-roles")?.TextContent.Trim());
        Assert.Equal("Start from nothing", cards[0].QuerySelector(".team-type-tagline")?.TextContent.Trim().Split('.')[0]);
        Assert.Equal("Huddle hires a manager and the roles around it. 3 types.", cut.Find(".build-team-intro").TextContent.Trim());
    }

    /// <summary>Choosing the Blank Team leaves the name and the purpose empty for the Human to write, offers the folder as optional, and keeps step 2 open until a name is typed.</summary>
    [Fact]
    public async Task BlankTeam_StartsEmpty_WithAnOptionalFolder_AndNeedsAName()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.FindAll(Card)[0].ClickAsync());

        Assert.Equal("Blank Team", cut.FindAll("ol.build-stepper > li")[0].QuerySelector(".build-step-detail")?.TextContent.Trim());
        Assert.Equal(string.Empty, cut.Find(".build-team-name input").GetAttribute("value") ?? string.Empty);
        Assert.Equal("Library folder", cut.Find(".build-team-workspace label").TextContent.Trim());
        Assert.Equal("build-step build-step-current", cut.FindAll("ol.build-stepper > li")[1].ClassName);
        Assert.Equal("/teams/build?type=blank", new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).PathAndQuery);

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        Assert.Equal("build-step build-step-done", cut.FindAll("ol.build-stepper > li")[1].ClassName);
    }

    /// <summary>The folder field's Browse button opens the picker at the typed folder; opening a sub-folder and pressing Select puts it in the field.</summary>
    [Fact]
    public async Task Workspace_Browse_PicksASubFolder()
    {
        using Fixture fixture = new(typeCount: 3);
        string repo = Path.Combine(fixture.DirPath, "repo");
        Directory.CreateDirectory(repo);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.FindAll(Card)[0].ClickAsync());
        await cut.InvokeAsync(() => cut.Find(".build-team-workspace input").InputAsync(fixture.DirPath));

        _ = cut.InvokeAsync(() => { _ = cut.Find("[aria-label='Browse for library folder']").ClickAsync(); });

        Assert.Equal("Choose a folder", cut.Find(".mud-dialog-title").TextContent.Trim());
        IElement item = cut.FindAll(".folder-picker-item").Single(candidate => string.Equals(candidate.TextContent.Trim(), "repo", StringComparison.Ordinal));

        await cut.InvokeAsync(() => item.ClickAsync());
        await cut.InvokeAsync(() => cut.Find("button.folder-picker-select").ClickAsync());

        Assert.Equal(repo, cut.Find(".build-team-workspace input").GetAttribute("value"));
    }

    /// <summary>Step 3 (Hire) stays hidden until step 2 is complete, then offers the Add card first, then the roles of the hiring pool.</summary>
    [Fact]
    public async Task Hire_ShowsOnceDetailsAreReady_WithTheAddCardFirst()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.FindAll(Card)[0].ClickAsync());
        Assert.Empty(cut.FindAll(".build-team-hire"));

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        Assert.Equal("Hire", cut.Find("#build-team-hire-heading").TextContent.Trim());
        Assert.Equal("2 roles available", cut.Find(".build-team-roles-subtitle").TextContent.Trim());
        Assert.NotNull(cut.Find("[aria-label='Add a custom role']"));
        Assert.Equal(["Bookkeeper", "Tutor"], cut.FindAll(".build-team-hire .role-card .team-type-name").Select(name => name.TextContent.Trim()));
    }

    /// <summary>A pool role the chosen type's template defines carries a "Suggested" chip and comes before the others (the Tutor would follow the Bookkeeper by title); the others, and every role under the Blank Team, do not.</summary>
    [Fact]
    public async Task Hire_RoleInTheTemplate_IsMarkedSuggested()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t01");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        IReadOnlyList<IElement> chips = cut.FindAll(".build-team-hire .role-suggested");

        Assert.Equal("Suggested", Assert.Single(chips).TextContent.Trim());
        Assert.Equal(["Add", "Suggested"], chips[0].ParentElement?.Children.Select(child => child.TextContent.Trim()));
        Assert.Equal("Tutor", chips[0].Closest(".role-card")?.QuerySelector(".team-type-name")?.TextContent.Trim());
        Assert.Equal(["Tutor", "Bookkeeper"], cut.FindAll(".build-team-hire .role-card .team-type-name").Select(name => name.TextContent.Trim()));

        await cut.InvokeAsync(() => cut.Find(Card).ClickAsync());
        await cut.InvokeAsync(() => cut.Find(Card).ClickAsync());
        await cut.InvokeAsync(() => cut.FindAll(Card)[0].ClickAsync());
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        Assert.Empty(cut.FindAll(".build-team-hire .role-suggested"));
    }

    /// <summary>One press of "Add all suggested" drafts every role the type's template defines, each with a distinct Name; a second press finds nothing left, so the button goes and no draft is added.</summary>
    [Fact]
    public async Task Hire_AddAllSuggested_DraftsEverySuggestedRoleOnce()
    {
        using Fixture fixture = new(typeCount: 1, twoSuggested: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t96");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Assert.Empty(cut.FindAll(".roster-card"));

        await cut.InvokeAsync(() => cut.Find(".role-picker-add-all").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".roster-card").Count));
        Assert.Equal(["Bookkeeper", "Tutor"], cut.FindAll(".roster-card .roster-title").Select(title => title.TextContent.Trim()).Order(StringComparer.Ordinal));
        Assert.Equal(2, cut.FindAll(".roster-card .roster-name").Select(name => name.TextContent.Trim()).Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(cut.FindAll(".role-picker-add-all"));
        Assert.Equal("2 Agents drafted", cut.FindAll("ol.build-stepper > li")[2].QuerySelector(".build-step-detail")?.TextContent.Trim());
    }

    /// <summary>With one suggested role already drafted, "Add all suggested" drafts only the missing one.</summary>
    [Fact]
    public async Task Hire_AddAllSuggested_SkipsAlreadyDraftedRoles()
    {
        using Fixture fixture = new(typeCount: 1, twoSuggested: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t96");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());

        await cut.InvokeAsync(() => cut.Find(".role-picker-add-all").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".roster-card").Count));
        Assert.Equal(["Bookkeeper", "Tutor"], cut.FindAll(".roster-card .roster-title").Select(title => title.TextContent.Trim()).Order(StringComparer.Ordinal));
    }

    /// <summary>With room for one Agent and two suggested roles, "Add all suggested" drafts the manager's role only and says one was left out; every Add is then off with the reason shown.</summary>
    [Fact]
    public async Task Hire_AddAllSuggested_StopsAtTheTeamLimitManagerFirst()
    {
        using Fixture fixture = new(typeCount: 1, twoSuggested: true);
        fixture.Settings.Value.Acp.MaxAgentsPerTeam = 1;
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t96");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find(".role-picker-add-all").ClickAsync());

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".roster-card")));
        Assert.Equal("Bookkeeper", cut.Find(".roster-card .roster-title").TextContent.Trim());
        Assert.Equal("1 of 2 suggested Agents added; a Team holds at most 1.", cut.Find(".build-team-left-out").TextContent.Trim());
        const string Reason = "A Team holds at most 1 Agent, and this roster has 1 Agent. Remove one to add another.";
        Assert.Equal(Reason, cut.Find(".role-picker-blocked").TextContent.Trim());
        Assert.True(cut.Find("[aria-label='Add Tutor']").HasAttribute("disabled"));
        Assert.Equal(Reason, cut.Find("[aria-label='Add Tutor']").GetAttribute("title"));
        Assert.True(cut.Find(".role-picker-add-all").HasAttribute("disabled"));
    }

    /// <summary>When the manager's role is listed after another suggested role and only one Agent fits, "Add all suggested" drafts the manager, not the first-listed role.</summary>
    [Fact]
    public async Task Hire_AddAllSuggested_ManagerListedLast_IsStillDraftedWhenOnlyOneFits()
    {
        using Fixture fixture = new(typeCount: 1, twoSuggested: true);
        fixture.Settings.Value.Acp.MaxAgentsPerTeam = 1;
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t95");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find(".role-picker-add-all").ClickAsync());

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".roster-card")));
        Assert.Equal("Tutor", cut.Find(".roster-card .roster-title").TextContent.Trim());
    }

    /// <summary>A limit of zero means no limit: "Add all suggested" drafts every role, with no notice and nothing disabled.</summary>
    [Fact]
    public async Task Hire_TeamLimitZero_AddsEverythingAndDisablesNothing()
    {
        using Fixture fixture = new(typeCount: 1, twoSuggested: true);
        fixture.Settings.Value.Acp.MaxAgentsPerTeam = 0;
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t96");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find(".role-picker-add-all").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".roster-card").Count));
        Assert.Empty(cut.FindAll(".build-team-left-out"));
        Assert.Empty(cut.FindAll(".role-picker-blocked"));
        Assert.False(cut.Find("[aria-label='Add Tutor']").HasAttribute("disabled"));
    }

    /// <summary>A roster that is over the limit (the setting was lowered while drafting) keeps Approve off and says why, so the hire is never called.</summary>
    [Fact]
    public async Task Approve_RosterOverTheTeamLimit_IsBlockedWithTheReason()
    {
        using Fixture fixture = new(typeCount: 1, twoSuggested: true);
        fixture.Settings.Value.Acp.MaxAgentsPerTeam = 2;
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t96");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find(".role-picker-add-all").ClickAsync());
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".roster-card").Count));
        Assert.False(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));

        fixture.Settings.Value.Acp.MaxAgentsPerTeam = 1;
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Gardens"));

        Assert.True(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));
        Assert.Equal("A Team holds at most 1 Agent, and this roster has 2 Agents. Remove 1 to continue.", cut.Find(".build-team-approve-hint").TextContent.Trim());
        Assert.Empty(fixture.Personas.Entries);
    }

    /// <summary>The Blank Team suggests no role, so the Hire step draws no "Add all suggested" button.</summary>
    [Fact]
    public async Task Hire_BlankTeam_HasNoAddAllSuggestedButton()
    {
        using Fixture fixture = new(typeCount: 1, twoSuggested: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        Assert.Empty(cut.FindAll(".role-picker-add-all"));
        Assert.NotEmpty(cut.FindAll(".build-team-hire .role-card"));
    }

    /// <summary>Add puts a draft Agent for the role on the roster with a Name, the step strip counts it, and the role can be added again.</summary>
    [Fact]
    public async Task Hire_AddingARole_PutsADraftAgentOnTheRoster()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        Assert.Empty(cut.FindAll(".build-team-roster-summary"));
        Assert.Equal("No Agents yet", cut.Find(".roster-empty .empty-state-title").TextContent.Trim());
        Assert.Equal("Add a role above to draft the first Agent, with a name and an avatar.", cut.Find(".roster-empty .empty-state-text").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll(".roster-empty .empty-state-icon"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal("Bookkeeper", card.QuerySelector(".roster-title")?.TextContent.Trim());
        Assert.NotEqual(string.Empty, card.QuerySelector(".roster-name")?.TextContent.Trim());
        Assert.Equal("balanced", card.QuerySelector(".roster-tier")?.TextContent.Trim());
        Assert.Equal("1 Agent drafted", cut.FindAll("ol.build-stepper > li")[2].QuerySelector(".build-step-detail")?.TextContent.Trim());
        Assert.Equal("1 draft Agent · dashed ring = not hired yet", cut.Find(".build-team-roster-summary").TextContent.Trim());
        Assert.Empty(cut.FindAll(".roster-empty"));
        Assert.Equal("On the draft roster", Assert.Single(cut.FindAll(".role-card-taken")).TextContent.Trim());
        Assert.Equal("Bookkeeper", cut.Find(".role-card-taken").Closest(".role-card")?.QuerySelector(".team-type-name")?.TextContent.Trim());

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        Assert.Equal(2, cut.FindAll(".roster-card").Count);
        Assert.DoesNotContain(fixture.Personas.Entries, entry => string.Equals(entry.Title, "Bookkeeper", StringComparison.Ordinal));
    }

    /// <summary>Registers what the roster card's Adapter, Model and Effort rows read: a model catalog, one Adapter and the real <see cref="AgentProfiles"/> over the fixture's stores.</summary>
    /// <param name="ctx">The context to register into, before anything renders.</param>
    /// <param name="catalog">The model catalog: the fake, or a real <see cref="ModelCatalogProbe"/> over a fake runner.</param>
    private static void AddProfiles(MudBunitContext ctx, IModelCatalog catalog)
    {
        ctx.Services.AddSingleton<IModelCatalog>(catalog);
        ctx.Services.AddSingleton(AgentProfileCardTestSupport.BuildAdapterCatalog(("claude", "Claude Code")));
        ctx.Services.AddSingleton(services => new AgentProfiles(
            services.GetRequiredService<PersonaStore>(),
            services.GetRequiredService<TeamTypeCatalog>(),
            services.GetRequiredService<HiringPoolCatalog>(),
            services.GetRequiredService<AvatarStore>(),
            services.GetRequiredService<ITeamCatalog>(),
            services.GetRequiredService<ITeamDirectory>(),
            services.GetRequiredService<IAgentGateway>(),
            services.GetRequiredService<PersonaHealth>(),
            services.GetRequiredService<AdapterCatalog>(),
            services.GetRequiredService<IModelCatalog>(),
            NullLogger<AgentProfiles>.Instance));
    }

    /// <summary>A draft's Model and Effort picked in the Agent card and saved show on its roster card, so the Human sees what the Agent will run on before approving (#542). Nothing is cached, so the card reads the stored ids: Haiku replaces the tier's default Sonnet.</summary>
    [Fact]
    public async Task Roster_DraftEditedToAModel_ShowsTheChosenModelAndEffortOnItsCard()
    {
        using Fixture fixture = new(typeCount: 3);
        await using TeamWebApplicationFactory factory = new();
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        // The Agent card injects services the page itself never touches (supervisor, spend, reset, host actions); the app's own stand in for them.
        ctx.Services.CopyFrom(
            factory.Services,
            typeof(PersonaSpend),
            typeof(PersonaCommands),
            typeof(PersonaSupervisor),
            typeof(BuiltinAgentReset),
            typeof(Agency.Huddle.App.Gateway.HostActions),
            typeof(Agency.Huddle.App.Gateway.IRemoteAccessState));
        FakeModelCatalog catalog = new()
        {
            Models = [new AgentModelOption("haiku", "Haiku", null), new AgentModelOption("sonnet", "Sonnet", null)],
            DefaultEffortLevels = [new AgentEffortOption("low", "Low", null), new AgentEffortOption("high", "High", null)],
        };
        AddProfiles(ctx, catalog);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find("button.roster-edit").ClickAsync());
        cut.WaitForAssertion(() => Assert.False(AgentProfileCardTestSupport.IsSelectInert(cut, "Model")));

        await AgentProfileCardTestSupport.OpenSelectAsync(cut, "Model");
        await AgentProfileCardTestSupport.ClickSelectItemAsync(cut, "Haiku");
        cut.WaitForAssertion(() => Assert.False(AgentProfileCardTestSupport.IsSelectInert(cut, "Effort")));
        await AgentProfileCardTestSupport.OpenSelectAsync(cut, "Effort");
        await AgentProfileCardTestSupport.ClickSelectItemAsync(cut, "Low");
        await AgentProfileCardTestSupport.ClickButtonAsync(cut, "Save draft");

        cut.WaitForAssertion(() =>
        {
            IElement card = Assert.Single(cut.FindAll(".roster-card"));
            Assert.Equal("Claude Code", card.QuerySelector(".roster-runtime-adapter")?.TextContent.Trim());
            Assert.Equal("haiku", card.QuerySelector(".roster-runtime-model")?.TextContent.Trim());
            Assert.Equal("low", card.QuerySelector(".roster-runtime-effort")?.TextContent.Trim());
        });
    }

    /// <summary>A fresh draft that has no Effort picked still says what it runs on: the Adapter, the Model its tier gave it (an id, as the cache holds no name) and the default wording for Effort.</summary>
    [Fact]
    public async Task Roster_FreshDraft_ShowsTheAdapterAndTheDefaultWording()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        AddProfiles(ctx, new FakeModelCatalog());
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal("Claude Code", card.QuerySelector(".roster-runtime-adapter")?.TextContent.Trim());
        Assert.Equal("sonnet", card.QuerySelector(".roster-runtime-model")?.TextContent.Trim());
        Assert.Equal("Model default", card.QuerySelector(".roster-runtime-effort")?.TextContent.Trim());
        Assert.Equal("balanced", card.QuerySelector(".roster-tier")?.TextContent.Trim());
    }

    /// <summary>Over the real <see cref="ModelCatalogProbe"/> with nothing cached, a fresh draft's card names its tier's Model by its alias ("Sonnet", not "sonnet") and opening the page spawns no probe. Pressing Add spawns exactly one, the sign-in check (#564); here it fails, so nothing is cached and the alias still shows.</summary>
    [Fact]
    public async Task Roster_FreshDraft_ShowsTheAliasNameWhenNothingIsCached()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        using TempDataDir dir = new();
        FakeAdapterProbeRunner runner = new() { Handler = static (_, _, _) => throw new IOException("probe failed") };

        // An explicit AdapterPath, so the probe reaches the fake runner on any machine rather than only where AdapterLocator finds an installed adapter.
        AcpOptions acp = new() { Adapters = [new AdapterProfileOptions { Id = "claude", DisplayName = "Claude Code", Command = "node", AdapterPath = "adapter.js" }] };
        IOptions<TeamOptions> options = dir.Options(opts => opts.Acp = acp);
        using ModelCatalogProbe probe = new(new(options), NullLoggerFactory.Instance, new AdapterProfileResolver(new AdapterCatalog(options)), runner, new WorkModePolicy(options));
        AddProfiles(ctx, probe);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        Assert.Empty(runner.Calls);

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal("Sonnet", card.QuerySelector(".roster-runtime-model")?.TextContent.Trim());
        Assert.Single(runner.Calls);
    }

    /// <summary>A new draft whose tier names no model takes the Adapter's own default model when it is added: its card names that model (no "(default)") and Approve &amp; hire stores it, so the card never promises a model the hire does not store (#607). The tier chip stays.</summary>
    [Fact]
    public async Task Roster_FreshDraftWithNoTierModel_TakesTheAdaptersDefaultAndTheHireStoresIt()
    {
        using Fixture fixture = new(typeCount: 1, managedJob: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.AddSingleton<IHireContext>(new UnmappedTierContext());
        FakeModelCatalog catalog = new()
        {
            Models = [new AgentModelOption("sonnet", "Sonnet 5.5", null)],
            DefaultModel = "sonnet",
            Runtime = new RuntimeNames("Sonnet 5.5", null),
        };
        AddProfiles(ctx, catalog);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t97");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal("Sonnet 5.5", card.QuerySelector(".roster-runtime-model")?.TextContent.Trim());
        Assert.Equal("Model default", card.QuerySelector(".roster-runtime-effort")?.TextContent.Trim());
        Assert.Equal("balanced", card.QuerySelector(".roster-tier")?.TextContent.Trim());
        string name = card.QuerySelector(".roster-name")?.TextContent.Trim() ?? string.Empty;

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Persona hired = Assert.IsType<Persona>(fixture.Personas.Get(name));
        Assert.Equal("sonnet", hired.Model);
        Assert.Null(hired.Effort);
    }

    /// <summary>A member hired with the Adapter's default model keeps its tier chip on the Members tab while the Adapter still reports that default (the empty tier map names no model); a model that is not the default and no tier names shows no chip.</summary>
    [Theory]
    [InlineData("sonnet", "balanced")]
    [InlineData("opus", null)]
    public async Task Roster_ExistingMemberOnTheAdapterDefault_KeepsItsTierChip(string adapterDefault, string? expectedChip)
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Personas.Add(new PersonaIdentity("Ada", "Lead", "ada", Teams: ["Garden"], Role: new RoleRef("t01", "tutor", "1.0.0")), "You lead.", "sonnet", null);
        fixture.Catalog.Teams = [new TeamSummary("Garden", [], ["Ada"], true) { TeamType = new VersionedRef("t01", "1.0.0"), Manager = "Ada" }];
        fixture.Folders.UpdateResult = true;
        fixture.Folders.ReadResult = new TeamFile(new VersionedRef("t01", "1.0.0"), "Ada", null, null, string.Empty);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.AddSingleton<IHireContext>(new UnmappedTierContext());
        AddProfiles(ctx, new FakeModelCatalog { DefaultModel = adapterDefault });

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal(expectedChip, card.QuerySelector(".roster-tier")?.TextContent.Trim());
    }

    /// <summary>When the Adapter's default cannot be learned (the probe fails), a new draft with no tier model reads "Agent default" and the hire stores no Model: the card promises nothing it cannot keep.</summary>
    [Fact]
    public async Task Roster_FreshDraftWithNoTierModel_ProbeFails_ReadsAgentDefaultAndStoresNothing()
    {
        using Fixture fixture = new(typeCount: 1, managedJob: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.AddSingleton<IHireContext>(new UnmappedTierContext());
        AddProfiles(ctx, new FakeModelCatalog { ThrowOnProbe = true, Runtime = new RuntimeNames("Sonnet 5.5", null) });
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t97");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal("Agent default", card.QuerySelector(".roster-runtime-model")?.TextContent.Trim());
        Assert.Equal("balanced", card.QuerySelector(".roster-tier")?.TextContent.Trim());
        string name = card.QuerySelector(".roster-name")?.TextContent.Trim() ?? string.Empty;

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Persona hired = Assert.IsType<Persona>(fixture.Personas.Get(name));
        Assert.Null(hired.Model);
    }

    /// <summary>A draft whose Model is cleared to the blank "Agent default" option in Edit draft reads "Agent default" on its card, not "{name} (default)" although the cache knows the default's name, because a draft stores exactly what it carries (#607).</summary>
    [Fact]
    public async Task Roster_DraftEditedToAgentDefault_ReadsAgentDefaultNotTheCachedName()
    {
        using Fixture fixture = new(typeCount: 3);
        await using TeamWebApplicationFactory factory = new();
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.CopyFrom(
            factory.Services,
            typeof(PersonaSpend),
            typeof(PersonaCommands),
            typeof(PersonaSupervisor),
            typeof(BuiltinAgentReset),
            typeof(Agency.Huddle.App.Gateway.HostActions),
            typeof(Agency.Huddle.App.Gateway.IRemoteAccessState));
        FakeModelCatalog catalog = new()
        {
            Models = [new AgentModelOption("haiku", "Haiku", null), new AgentModelOption("sonnet", "Sonnet", null)],
            Runtime = new RuntimeNames("Sonnet 5.5", null),
        };
        AddProfiles(ctx, catalog);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find("button.roster-edit").ClickAsync());
        cut.WaitForAssertion(() => Assert.False(AgentProfileCardTestSupport.IsSelectInert(cut, "Model")));

        await AgentProfileCardTestSupport.OpenSelectAsync(cut, "Model");
        await AgentProfileCardTestSupport.ClickSelectItemAsync(cut, "Agent default");
        await AgentProfileCardTestSupport.ClickButtonAsync(cut, "Save draft");

        string name = string.Empty;
        cut.WaitForAssertion(() =>
        {
            IElement card = Assert.Single(cut.FindAll(".roster-card"));
            Assert.Equal("Agent default", card.QuerySelector(".roster-runtime-model")?.TextContent.Trim());
            name = card.QuerySelector(".roster-name")?.TextContent.Trim() ?? string.Empty;
        });

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Persona hired = Assert.IsType<Persona>(fixture.Personas.Get(name));
        Assert.Null(hired.Model);
    }

    /// <summary>A member on the Team page's Members tab shows the Model and Effort stored for it, as its avatar popover does.</summary>
    [Fact]
    public async Task Roster_ExistingMember_ShowsItsStoredModel()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Personas.Add(new PersonaIdentity("Ada", "Lead", "ada", Teams: ["Garden"], Role: new RoleRef("t01", "tutor", "1.0.0")), "You lead.", "sonnet", "high");
        fixture.Catalog.Teams = [new TeamSummary("Garden", [], ["Ada"], true) { TeamType = new VersionedRef("t01", "1.0.0"), Manager = "Ada" }];
        fixture.Folders.UpdateResult = true;
        fixture.Folders.ReadResult = new TeamFile(new VersionedRef("t01", "1.0.0"), "Ada", null, null, string.Empty);
        await using MudBunitContext ctx = fixture.NewContext();
        AddProfiles(ctx, new FakeModelCatalog { Runtime = new RuntimeNames("Sonnet", "High") });

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal("Sonnet", card.QuerySelector(".roster-runtime-model")?.TextContent.Trim());
        Assert.Equal("High", card.QuerySelector(".roster-runtime-effort")?.TextContent.Trim());
    }

    /// <summary>A role with suggested avatars draws one of them; a role without draws from the whole library; the draft shows the image, and Re-roll draws again.</summary>
    [Fact]
    public async Task Hire_AddingARole_DrawsALibraryAvatar()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());

        Assert.Equal("book-1.png", fixture.Library.Reads[0]);
        Assert.Matches(@"^lib-[123]\.png$", fixture.Library.Reads[1]);
        IReadOnlyList<IElement> images = cut.FindAll(".roster-avatar img");
        Assert.Equal(2, images.Count);
        Assert.Equal("data:image/png;base64,AQID", images[0].GetAttribute("src"));

        await cut.InvokeAsync(() => cut.FindAll(".roster-reroll")[1].ClickAsync());

        Assert.Equal(3, fixture.Library.Reads.Count);
    }

    /// <summary>Approve &amp; hire stays off until the details are complete and the roster has an Agent; then it creates the Team, hires the roster into it (each drawn picture saved as the library's) and opens it.</summary>
    [Fact]
    public async Task Approve_NeedsDetailsAndAAgent_ThenCreatesTheTeamAndHires()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t01");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        const string Button = "button.build-team-approve-button";
        Assert.True(cut.Find(Button).HasAttribute("disabled"));
        Assert.Equal("Add at least one Agent to the roster.", cut.Find(".build-team-approve-hint").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync(string.Empty));

        Assert.True(cut.Find(Button).HasAttribute("disabled"));
        Assert.Equal("Finish the team details first.", cut.Find(".build-team-approve-hint").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());

        Assert.False(cut.Find(Button).HasAttribute("disabled"));
        Assert.Equal("Approve & hire", cut.Find(Button).TextContent.Trim());
        Assert.Equal("1 draft Agent · dashed ring = not hired yet", cut.Find(".build-team-roster-summary").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Find(Button).ClickAsync());

        Assert.Contains("CreateTeam:Garden", fixture.Folders.Calls);
        Assert.Contains("UpdateTeamFile:Garden", fixture.Folders.Calls);
        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        Assert.Equal("Tutor", hired.Title);
        Assert.NotNull(fixture.Avatars.Get(hired.Name).Image);
        Assert.True(fixture.Avatars.Get(hired.Name).FromLibrary);
        Assert.Equal("/teams/Garden", new Uri(ctx.Services.GetRequiredService<NavigationManager>().Uri).AbsolutePath);
    }

    /// <summary>A role's Skills show on its draft, are copied into Skills/ before anything is written, and are carried by the hired Agent.</summary>
    [Fact]
    public async Task Approve_CopiesTheRolesSkills_AndTheAgentCarriesThem()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        Assert.Equal("1 skill", cut.Find(".roster-skills").TextContent.Trim());
        Assert.Empty(cut.FindAll(".roster-setup"));

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Equal(["ext-skill"], Assert.Single(fixture.Installer.Calls));
        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        Assert.True(PersonaFrontmatter.TryReadIdentity(hired.Text, out PersonaIdentity? identity, out _));
        Assert.Equal(["ext-skill"], identity.Skills);
        Assert.Equal("claude-agent-acp", identity.Adapter);
    }

    /// <summary>A role mapping written while the page is open is on the next draft of a role the chosen type lists itself.</summary>
    [Fact]
    public async Task AddRole_AfterTheRoleMappingChanges_TheDraftCarriesTheMappedSkill()
    {
        using Fixture fixture = new(typeCount: 3, managedJob: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t97");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        Directory.CreateDirectory(Path.GetDirectoryName(fixture.Pool.RoleMappingPath) ?? fixture.DirPath);
        await File.WriteAllTextAsync(
            fixture.Pool.RoleMappingPath,
            """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "mapped-skill", "source": "local/test" } ] } ] }""",
            Xunit.TestContext.Current.CancellationToken);

        await cut.InvokeAsync(fixture.Pool.Reload);
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        // The job's Skill, the mapped one and the three Second Brain Skills a manager gets.
        Assert.Equal("5 skills", Assert.Single(cut.FindAll(".roster-skills")).TextContent.Trim());
    }

    /// <summary>Two drafts that carry the same Skill ask the copier once with the distinct names, and before the Team or any Agent is written.</summary>
    [Fact]
    public async Task Approve_TwoDraftsSharingASkill_CopiesItOnceBeforeAnythingIsWritten()
    {
        using Fixture fixture = new(typeCount: 3);
        bool teamCreatedWhileCopying = true;
        int teamAgentsWhileCopying = -1;
        fixture.Installer.OnEnsure = _ =>
        {
            teamCreatedWhileCopying = fixture.Folders.Calls.Contains("CreateTeam:Garden");
            teamAgentsWhileCopying = fixture.Personas.Entries.Count(entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        };
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Equal(["ext-skill"], Assert.Single(fixture.Installer.Calls));
        Assert.False(teamCreatedWhileCopying);
        Assert.Equal(0, teamAgentsWhileCopying);
        Assert.Equal(2, fixture.Personas.Entries.Count(entry => entry.Teams.Contains("Garden", StringComparer.Ordinal)));
    }

    /// <summary>A Skill that is not downloaded never stops the approval: the draft is Ready, and when the copy fails the Team is
    /// hired without it (ADR-0115).</summary>
    [Fact]
    public async Task Approve_SkillNotReady_DoesNotBlockAndHiresWithoutIt()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Installer.Missing = [FakeSkillCopier.NotDownloaded("ext-skill")];
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        Assert.Empty(cut.FindAll(".roster-setup"));

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Empty(cut.FindAll(".build-team-approve-error"));
        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        Assert.True(PersonaFrontmatter.TryReadIdentity(hired.Text, out PersonaIdentity? identity, out _));
        Assert.Empty(identity.Skills ?? []);
    }

    /// <summary>A Skill only the role mapping added never stops the approval: when its copy fails, the Team is hired without
    /// it (ADR-0113).</summary>
    [Fact]
    public async Task Approve_MappedSkillNotCopied_HiresWithoutIt()
    {
        using Fixture fixture = new(typeCount: 3);
        await fixture.MapBookkeeperAsync("mapped-skill");
        fixture.Installer.Missing = [FakeSkillCopier.NotDownloaded("mapped-skill")];
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Empty(cut.FindAll(".build-team-approve-error"));
        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        Assert.True(PersonaFrontmatter.TryReadIdentity(hired.Text, out PersonaIdentity? identity, out _));
        Assert.Equal(["ext-skill"], identity.Skills);
    }

    /// <summary>A Skill the Human hand-picked on a draft, which is not ready when the Team is hired, never stops the approval: the
    /// draft asks for no setup, the copier is still asked for it, and the hired Agent's <c>skills:</c> lacks it (ADR-0115).</summary>
    [Fact]
    public async Task Approve_HandPickedSkillNotReady_HiresWithoutNeedsSetupAndWithoutIt()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Installer.Missing = [FakeSkillCopier.NotDownloaded("team-building")];
        await using TeamWebApplicationFactory factory = new();
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.CopyFrom(
            factory.Services,
            typeof(PersonaSpend),
            typeof(PersonaCommands),
            typeof(PersonaSupervisor),
            typeof(BuiltinAgentReset),
            typeof(Agency.Huddle.App.Gateway.HostActions),
            typeof(Agency.Huddle.App.Gateway.IRemoteAccessState));
        AddProfiles(ctx, new FakeModelCatalog { Models = [new AgentModelOption("sonnet", "Sonnet", null)] });
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find("button.roster-edit").ClickAsync());
        cut.WaitForAssertion(() => Assert.False(AgentProfileCardTestSupport.IsSelectInert(cut, "Model")));
        await AgentProfileCardTestSupport.SetSkillTickedAsync(cut, "team-building", ticked: true);
        await AgentProfileCardTestSupport.ClickButtonAsync(cut, "Save draft");
        cut.WaitForAssertion(() => Assert.Equal("2 skills", cut.Find(".roster-skills").TextContent.Trim()));
        Assert.Empty(cut.FindAll(".roster-setup"));

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Empty(cut.FindAll(".build-team-approve-error"));
        Assert.Equal(["ext-skill", "team-building"], Assert.Single(fixture.Installer.Calls).Order(StringComparer.Ordinal));
        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        Assert.True(PersonaFrontmatter.TryReadIdentity(hired.Text, out PersonaIdentity? identity, out _));
        Assert.Equal(["ext-skill"], identity.Skills);
    }

    /// <summary>A mapped Skill that grants App Tools is not on the hired Agent, and the draft does not ask for setup (ADR-0113).</summary>
    [Fact]
    public async Task Approve_MappedSkillGrantingTools_IsLeftOff()
    {
        using Fixture fixture = new(typeCount: 3);
        await fixture.MapBookkeeperAsync("mapped-skill");
        _ = fixture.Availability.Granting.Add("mapped-skill");
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        Assert.Empty(cut.FindAll(".roster-setup"));

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Equal(["ext-skill"], Assert.Single(fixture.Installer.Calls));
        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
        Assert.True(PersonaFrontmatter.TryReadIdentity(hired.Text, out PersonaIdentity? identity, out _));
        Assert.Equal(["ext-skill"], identity.Skills);
    }

    /// <summary>A mapped Skill that is not there when the draft is made is logged then, once, naming the role: drawing the
    /// page again and approving add no further line (ADR-0113).</summary>
    [Fact]
    public async Task AddRole_MappedSkillNotAvailable_IsLoggedOnce()
    {
        using Fixture fixture = new(typeCount: 3);
        await fixture.MapBookkeeperAsync("mapped-skill");
        _ = fixture.Availability.WithSkill("mapped-skill", SkillAvailability.Unknown);
        RecordingLogger<BuildTeam> logger = new(LogLevel.Warning);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.AddSingleton<ILogger<BuildTeam>>(logger);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Orchard"));
        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Equal(
            "A card for role bookkeeper leaves off a Skill: There is no Skill called 'mapped-skill' here or in any catalog. Check the spelling, or add its Source. New hires don't get it.",
            Assert.Single(logger.Messages));
    }

    /// <summary>A role that needs a connector that is not connected shows an informational "Not connected yet" line, no Needs setup line, and is hired by Approve.</summary>
    [Fact]
    public async Task Hire_RoleNeedingAnUnconnectedConnector_ShowsNotConnectedYetAndIsHired()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());

        Assert.Equal("Not connected yet: email:read", cut.Find(".roster-connect").TextContent.Trim());
        Assert.Empty(cut.FindAll(".roster-setup"));
        Assert.False(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
    }

    /// <summary>Renders Build a team over <paramref name="catalog"/> with the Blank type, a Team name typed and the Bookkeeper role added, and returns the page.</summary>
    /// <param name="ctx">The context, with nothing rendered yet.</param>
    /// <param name="catalog">The fake model catalog the test reads afterwards.</param>
    /// <param name="add">False to stop after the page opens, before Add is pressed.</param>
    private static async Task<IRenderedComponent<ContainerFragment>> OpenWithDraftAsync(MudBunitContext ctx, FakeModelCatalog catalog, bool add = true)
    {
        AddProfiles(ctx, catalog);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        if (add)
        {
            await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());
        }

        return cut;
    }

    /// <summary>An Adapter that reports nobody signed in puts a warning naming it on the new draft's card, after Add, and Approve &amp; hire stays on and hires (#564).</summary>
    [Fact]
    public async Task SignIn_AdapterSignedOut_WarnsOnTheDraftAndStillHires()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        FakeModelCatalog catalog = new() { SignIn = AgentSignInStatus.SignedOut };

        IRenderedComponent<ContainerFragment> cut = await OpenWithDraftAsync(ctx, catalog);

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Equal(
            "Claude Code does not seem to be signed in. The hire will work, but this Agent's first Turn will fail until you sign in.Check again",
            card.QuerySelector(".roster-signin")?.TextContent.Trim());
        Assert.False(Assert.Single(catalog.SignInChecks).Refresh);
        Assert.False(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Single(fixture.Personas.Entries, entry => entry.Teams.Contains("Garden", StringComparer.Ordinal));
    }

    /// <summary>An Adapter that reports a person signed in draws no sign-in line.</summary>
    [Fact]
    public async Task SignIn_AdapterSignedIn_ShowsNoWarning()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = await OpenWithDraftAsync(ctx, new FakeModelCatalog { SignIn = AgentSignInStatus.SignedIn });

        Assert.Empty(cut.FindAll(".roster-signin"));
    }

    /// <summary>When Huddle cannot tell (the probe failed, or the Adapter does not report), the card makes no sign-in claim at all.</summary>
    [Fact]
    public async Task SignIn_Unknown_ShowsNothingAboutSigningIn()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = await OpenWithDraftAsync(ctx, new FakeModelCatalog { SignIn = AgentSignInStatus.Unknown, ThrowOnProbe = true });

        IElement card = Assert.Single(cut.FindAll(".roster-card"));
        Assert.Empty(cut.FindAll(".roster-signin"));
        Assert.DoesNotContain("signed in", card.TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sign in", card.TextContent, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>"Check again" probes with a refresh, and the warning goes once the Adapter reports a person signed in.</summary>
    [Fact]
    public async Task SignIn_CheckAgain_RefreshesAndClearsTheWarningOnceSignedIn()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        FakeModelCatalog catalog = new() { SignIn = AgentSignInStatus.SignedOut, SignInAfterRefresh = AgentSignInStatus.SignedIn };
        IRenderedComponent<ContainerFragment> cut = await OpenWithDraftAsync(ctx, catalog);
        Assert.NotEmpty(cut.FindAll(".roster-signin"));
        Assert.DoesNotContain(catalog.SignInChecks, check => check.Refresh);

        await cut.InvokeAsync(() => cut.Find("button.roster-signin-check").ClickAsync());

        Assert.Single(catalog.SignInChecks, check => check.Refresh);
        Assert.Empty(cut.FindAll(".roster-signin"));
    }

    /// <summary>Opening the page, with no Add pressed, never asks the catalog about signing in: a load must not probe.</summary>
    [Fact]
    public async Task SignIn_PlainLoad_AsksNothing()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        FakeModelCatalog catalog = new() { SignIn = AgentSignInStatus.SignedOut };

        _ = await OpenWithDraftAsync(ctx, catalog, add: false);

        Assert.Empty(catalog.SignInChecks);
        Assert.Equal(0, catalog.ProbeCount);
    }

    /// <summary>The sign-in warning is not a setup reason: no Needs setup line, and no setup reason on the card.</summary>
    [Fact]
    public async Task SignIn_Warning_IsNotASetupReason()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = await OpenWithDraftAsync(ctx, new FakeModelCatalog { SignIn = AgentSignInStatus.SignedOut });

        Assert.NotEmpty(cut.FindAll(".roster-signin"));
        Assert.Empty(cut.FindAll(".roster-setup"));
    }

    /// <summary>A name an existing Agent already has is refused before the Team is created, and nothing is written.</summary>
    [Fact]
    public async Task Approve_NameInUse_IsRefusedBeforeAnythingIsWritten()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());
        string drafted = cut.Find(".roster-name").TextContent.Trim();
        fixture.Personas.Add(new PersonaIdentity(drafted, "Other", drafted.ToLowerInvariant(), Teams: []), "You are other.");

        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Equal($"The name '{drafted}' is already in use.", cut.Find(".build-team-approve-error").TextContent.Trim());
        Assert.DoesNotContain("CreateTeam:Garden", fixture.Folders.Calls);
    }

    /// <summary>Re-roll gives the draft another Name, and Remove takes it off the roster.</summary>
    [Fact]
    public async Task Hire_RerollAndRemove_ChangeTheDraft()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());
        string? before = cut.Find(".roster-name").TextContent.Trim();
        Assert.NotNull(cut.Find(".roster-avatar").GetAttribute("style"));

        await cut.InvokeAsync(() => cut.Find(".roster-reroll").ClickAsync());

        Assert.NotEqual(before, cut.Find(".roster-name").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Find(".roster-remove").ClickAsync());

        Assert.Empty(cut.FindAll(".roster-card"));
        Assert.Empty(cut.FindAll(".role-card-taken"));
    }

    /// <summary>The template's manager role, once added, is badged Manager on the roster; other roles are not.</summary>
    [Fact]
    public async Task Hire_TheManagerRole_IsBadged()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t01");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        IReadOnlyList<IElement> cards = cut.FindAll(".roster-card");
        Assert.Equal(2, cards.Count);
        Assert.Equal("Manager", Assert.Single(cards[0].QuerySelectorAll(".roster-manager-badge")).TextContent.Trim());
        Assert.Empty(cards[1].QuerySelectorAll(".roster-manager-badge"));
    }

    /// <summary>The Add card opens the role form; Save stores the role in the custom roles file and shows it as an editable role card.</summary>
    [Fact]
    public async Task Hire_AddingACustomRole_StoresItAndShowsIt()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        _ = cut.InvokeAsync(() => { _ = cut.Find("[aria-label='Add a custom role']").ClickAsync(); });
        Assert.Equal("Add a role", cut.Find(".mud-dialog-title").TextContent.Trim());
        Assert.True(cut.Find("button.custom-role-save").HasAttribute("disabled"));
        await cut.InvokeAsync(() => cut.Find(".custom-role-title input").InputAsync("Gardener"));
        await cut.InvokeAsync(() => cut.Find("button.custom-role-save").ClickAsync());

        CustomRole stored = Assert.Single(fixture.Roles.Roles);
        Assert.Equal("Gardener", stored.Title);
        Assert.Equal("custom-gardener", stored.Id);
        Assert.True(File.Exists(Path.Combine(fixture.DirPath, "custom-roles.json")));
        Assert.Equal("Gardener", cut.Find(".build-team-hire .role-card .team-type-name").TextContent.Trim());
        Assert.Empty(cut.FindAll(".roster-card"));
    }

    /// <summary>Edit opens the form with the role's fields and stores the changes; Delete asks first and then removes the role.</summary>
    [Fact]
    public async Task Hire_EditAndDeleteACustomRole_ChangeTheStore()
    {
        using Fixture fixture = new(typeCount: 3);
        CustomRole role = fixture.Roles.Add("Gardener", "Grows things.", "You garden.", ModelTier.Fast);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        _ = cut.InvokeAsync(() => { _ = cut.Find("[aria-label='Edit Gardener']").ClickAsync(); });
        Assert.Equal("Edit role", cut.Find(".mud-dialog-title").TextContent.Trim());
        Assert.Equal("Gardener", cut.Find(".custom-role-title input").GetAttribute("value"));
        await cut.InvokeAsync(() => cut.Find(".custom-role-title input").InputAsync("Head gardener"));
        await cut.InvokeAsync(() => cut.Find("button.custom-role-save").ClickAsync());

        Assert.Equal("Head gardener", fixture.Roles.Find(role.Id)?.Title);

        _ = cut.InvokeAsync(() => { _ = cut.Find("[aria-label='Delete Head gardener']").ClickAsync(); });
        await cut.InvokeAsync(() => cut.FindAll(".mud-dialog button").Single(button => string.Equals(button.TextContent.Trim(), "Delete", StringComparison.Ordinal)).ClickAsync());

        Assert.Empty(fixture.Roles.Roles);
        Assert.Empty(cut.FindAll(".role-card-edit"));
    }

    /// <summary>A renamed Chief of Staff is named in the subtitle, whatever Name it was given.</summary>
    [Fact]
    public async Task RenamedChiefOfStaff_IsNamedInTheSubtitle()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Personas.Add(new PersonaIdentity("Margot", "Assistant", "mar", Teams: [], Builtin: "chief-of-staff"), "You are Margot.");
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("with Margot, your Chief of Staff", cut.Find(".page-header-subtitle").TextContent.Trim());
    }

    /// <summary>A Chief of Staff still on its default Name is not named twice: "with your Chief of Staff".</summary>
    [Fact]
    public async Task DefaultNamedChiefOfStaff_ReadsWithYourChiefOfStaff()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Personas.Add(new PersonaIdentity("Chief of Staff", "Assistant", "cos", Teams: [], Builtin: "chief-of-staff"), "You are the Chief of Staff.");
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.Equal("with your Chief of Staff", cut.Find(".page-header-subtitle").TextContent.Trim());
    }

    /// <summary>The Details tab shows only the Team's own type and its name disabled, with no header, steps, section numbers or Hire section, and keeps Save off until a detail changes.</summary>
    [Fact]
    public async Task Details_ShowsTheTypeAndDetails_WithTheNameFixed_AndNoHire()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderEdit(ctx, "Garden");

        Assert.Empty(cut.FindAll("h1"));
        Assert.Empty(cut.FindAll(".build-stepper"));
        Assert.Empty(cut.FindAll(".build-team-section-number"));
        Assert.Single(cut.FindAll(".team-details"));
        Assert.Equal("Type 01", Assert.Single(cut.FindAll(Card)).QuerySelector(".team-type-name")?.TextContent.Trim());
        Assert.True(cut.Find(".build-team-name input").HasAttribute("disabled"));
        Assert.Equal("Grows things.", cut.Find(".build-team-purpose textarea").TextContent.Trim());
        Assert.Empty(cut.FindAll(".build-team-hire"));
        Assert.Empty(cut.FindAll(".build-team-savebar"));
        Assert.Empty(cut.FindAll("button.build-team-approve-button"));
    }

    /// <summary>The Members tab shows the Hire section alone: no header, steps, type or details; the members on the roster with the manager badged, and Save off until something changes.</summary>
    [Fact]
    public async Task Members_LoadsTheRoster_WithoutTheRestOfThePage()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        Assert.Empty(cut.FindAll("h1"));
        Assert.Empty(cut.FindAll(".build-stepper"));
        Assert.Empty(cut.FindAll(Card));
        Assert.Empty(cut.FindAll(".build-team-details"));
        Assert.NotNull(cut.Find("[aria-label='Add an Agent']"));
        Assert.Empty(cut.FindAll(".role-picker"));
        Assert.Equal(["Ada", "Bo"], cut.FindAll(".roster-name").Select(static name => name.TextContent.Trim()));
        Assert.Equal("Manager", Assert.Single(cut.FindAll(".roster-card")[0].QuerySelectorAll(".roster-manager-badge")).TextContent.Trim());
        Assert.Equal(2, cut.FindAll(".roster-card-existing").Count);
        Assert.Empty(cut.FindAll(".roster-reroll"));
        Assert.Empty(cut.FindAll(".build-team-savebar"));
        Assert.Empty(cut.FindAll("button.build-team-approve-button"));
    }

    /// <summary>The save bar is drawn only once something is unsaved, and it goes again after the save.</summary>
    [Fact]
    public async Task Members_SaveBar_ShowsOnlyWithUnsavedChanges()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        Assert.Empty(cut.FindAll(".build-team-savebar"));

        await AddMemberAsync(cut, "Bookkeeper");

        Assert.False(cut.Find(".build-team-savebar button.build-team-approve-button").HasAttribute("disabled"));
        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());
        Assert.Empty(cut.FindAll(".build-team-savebar"));
    }

    /// <summary>The roster heading, and the role heading in the "Add an Agent" dialog, carry their count as secondary meta text, and the roles wrap in their own grid.</summary>
    [Fact]
    public async Task Members_Headings_CarryTheirCountAsMeta()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        Assert.Equal("Roster", cut.Find(".build-team-roster .build-team-subhead h3").TextContent.Trim());
        Assert.Contains("chip-meta", cut.Find(".build-team-roster-summary").ClassList);
        OpenAddMember(cut);
        Assert.Contains("chip-meta", cut.Find(".build-team-roles-subtitle").ClassList);
        Assert.Single(cut.FindAll(".role-grid"));
    }

    /// <summary>The Members tab shows only the roster, led by an "Add an Agent" tile; the tile opens the roles, explained, in a dialog.</summary>
    [Fact]
    public async Task Members_AddAMember_OpensTheRolesInADialog()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        Assert.Equal(["Roster"], cut.FindAll(".build-team-hire h3").Select(static heading => heading.TextContent.Trim()));
        Assert.Empty(cut.FindAll(".role-picker"));
        IElement first = cut.Find(".roster-grid").Children[0];
        Assert.Equal("listitem", first.GetAttribute("role"));
        Assert.Equal("Add an Agent", first.QuerySelector("button")?.GetAttribute("aria-label"));

        OpenAddMember(cut);

        IElement dialog = cut.Find(".role-picker-dialog");
        Assert.Equal("Roles", dialog.QuerySelector(".role-picker h3")?.TextContent.Trim());
        Assert.Equal(RolePickerDialog.Explainer, dialog.QuerySelector(".build-team-roles-intro")?.TextContent.Trim());
        Assert.NotNull(dialog.QuerySelector(".build-team-role-type-filter"));
    }

    /// <summary>Add on a role in the dialog closes it and puts one new draft for that role on the roster; nothing is hired yet.</summary>
    [Fact]
    public async Task Members_AddingFromTheDialog_ClosesItAndDraftsTheRole()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        await AddMemberAsync(cut, "Bookkeeper");

        Assert.Empty(cut.FindAll(".mud-dialog"));
        IElement draft = Assert.Single(cut.FindAll(".roster-card"), card => !card.ClassList.Contains("roster-card-existing"));
        Assert.Equal("Bookkeeper", draft.QuerySelector(".roster-title")?.TextContent.Trim());
        Assert.Equal(2, fixture.Personas.Entries.Count);
    }

    /// <summary>Closing the "Add an Agent" dialog without choosing a role adds nothing.</summary>
    [Fact]
    public async Task Members_ClosingTheDialog_AddsNobody()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);

        await cut.InvokeAsync(() => cut.Find(".mud-dialog .mud-button-close").ClickAsync());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".mud-dialog")));
        Assert.Equal(2, cut.FindAll(".roster-card").Count);
        Assert.Empty(cut.FindAll(".build-team-savebar"));
    }

    /// <summary>An Agent file that does not load is named, with its reason, above the Members tab's roster; with none there is no notice.</summary>
    [Fact]
    public async Task Members_AgentFileThatDidNotLoad_IsNamedAboveTheRoster()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        Assert.Empty(cut.FindAll(".build-team-load-notice"));

        string path = fixture.WriteBrokenAgent();

        cut.WaitForAssertion(() => Assert.Equal(path, cut.Find(".build-team-load-notice .agents-rejected-path").TextContent.Trim()));
        Assert.Equal("Files that didn't load", cut.Find(".build-team-load-notice h6, .build-team-load-notice .mud-typography-subtitle2").TextContent.Trim());
        Assert.Equal(Assert.Single(fixture.Personas.RejectedFiles).Reason, cut.Find(".build-team-load-notice .agents-rejected-reason").TextContent.Trim());
    }

    /// <summary>The "Add an Agent" tile carries its three sources in order, and a press (a tap, or Enter) opens it, which hover and focus do in CSS.</summary>
    [Fact]
    public async Task Members_AddAMemberTile_OffersThreeSources_AndOpensOnPress()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        Assert.Equal("false", cut.Find("button.roster-add-card").GetAttribute("aria-expanded"));
        Assert.DoesNotContain("roster-add-open", cut.Find(".roster-add-item").ClassList);

        await cut.InvokeAsync(() => cut.Find("button.roster-add-card").ClickAsync());

        Assert.Equal("true", cut.Find("button.roster-add-card").GetAttribute("aria-expanded"));
        Assert.Contains("roster-add-open", cut.Find(".roster-add-item").ClassList);
        Assert.Equal(["From roles catalog", "From other teams", "From scratch"],
            cut.FindAll(".roster-add-choices button").Select(static choice => choice.TextContent.Trim()));
    }

    /// <summary>"From other teams" offers every Agent not on this Team, under the Teams they are in, with the Agents in no Team last.</summary>
    [Fact]
    public async Task Members_FromOtherTeams_ListsOtherAgentsByTeam()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        SeedOutsiders(fixture);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        OpenFromOtherTeams(cut);

        IElement dialog = cut.Find(".agent-picker-dialog");
        Assert.Equal(["Orchard", "No team"], dialog.QuerySelectorAll(".agent-picker-heading").Select(static heading => heading.FirstChild?.TextContent.Trim()));
        Assert.Equal(["Cy", "Di"], dialog.QuerySelectorAll(".agent-picker-name").Select(static name => name.TextContent.Trim()));
    }

    /// <summary>An Agent picked from another Team waits on the roster as new, and joins on save while staying in its own Team.</summary>
    [Fact]
    public async Task Members_FromOtherTeams_JoinsOnSave_AndKeepsItsOtherTeam()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        SeedOutsiders(fixture);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        await JoinFromOtherTeamAsync(cut, "Cy");

        Assert.Empty(cut.FindAll(".mud-dialog"));
        Assert.Equal(["Orchard"], TeamsOf(fixture, "Cy"));
        Assert.Equal("2 Agents · 1 new", cut.Find(".build-team-roster-summary").TextContent.Trim());
        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());
        cut.WaitForAssertion(() => Assert.Equal(["Garden", "Orchard"], TeamsOf(fixture, "Cy").Order(StringComparer.Ordinal)));
        Assert.Equal(4, fixture.Personas.Entries.Count);
    }

    /// <summary>Removing an Agent picked from another Team before saving takes it off the roster and changes nothing.</summary>
    [Fact]
    public async Task Members_FromOtherTeams_RemovedBeforeSave_ChangesNothing()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        SeedOutsiders(fixture);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        await JoinFromOtherTeamAsync(cut, "Di");

        await cut.InvokeAsync(() => cut.Find("[aria-label='Remove Di']").ClickAsync());

        Assert.Equal(2, cut.FindAll(".roster-card").Count);
        Assert.Empty(cut.FindAll(".build-team-savebar"));
        Assert.Empty(TeamsOf(fixture, "Di"));
    }

    /// <summary>"From scratch" opens a blank New agent card that asks for no Teams and no Alias; what it saves is a draft on the roster, hired into the Team on save.</summary>
    [Fact]
    public async Task Members_FromScratch_DraftsTheNewAgent_AndHiresItOnSave()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using TeamWebApplicationFactory factory = new();
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.CopyFrom(
            factory.Services,
            typeof(PersonaSpend),
            typeof(PersonaCommands),
            typeof(PersonaSupervisor),
            typeof(BuiltinAgentReset),
            typeof(Agency.Huddle.App.Gateway.HostActions),
            typeof(Agency.Huddle.App.Gateway.IRemoteAccessState));
        AddProfiles(ctx, new FakeModelCatalog { Models = [new AgentModelOption("sonnet", "Sonnet", null)] });
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        _ = cut.InvokeAsync(() => { _ = cut.Find("button.roster-add-scratch").ClickAsync(); });
        cut.WaitForAssertion(() => Assert.Equal("New agent", cut.Find(".mud-dialog-title").TextContent.Trim()));
        string[] labels = [.. cut.FindAll(".mud-dialog label").Select(static label => label.TextContent.Trim())];
        Assert.DoesNotContain("Teams", labels);
        Assert.DoesNotContain("Alias", labels);
        Assert.Equal("None ticked.", cut.Find(".mud-dialog .agent-profile-card-skills-helper").TextContent.Trim());
        Assert.DoesNotContain("restarts", cut.Find(".mud-dialog").TextContent, StringComparison.Ordinal); // contains-ok: no line of a new Agent's card may promise a restart
        await cut.InvokeAsync(() => cut.Find(".mud-dialog .agent-profile-card-identity-row input").ChangeAsync("Planner"));
        await AgentProfileCardTestSupport.ClickButtonAsync(cut, "Save draft");

        cut.WaitForAssertion(() => Assert.Equal(["Planner"], cut.FindAll(".roster-card")
            .Where(static card => !card.ClassList.Contains("roster-card-existing"))
            .Select(static card => card.QuerySelector(".roster-title")?.TextContent.Trim())));
        Assert.Equal(2, fixture.Personas.Entries.Count);
        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());
        cut.WaitForAssertion(() => Assert.Equal(["Garden"],
            Assert.Single(fixture.Personas.Entries, static entry => string.Equals(entry.Title, "Planner", StringComparison.Ordinal)).Teams));
    }

    /// <summary>Build a team keeps the roles first and the draft roster under them, with no Members-tab explainer.</summary>
    [Fact]
    public async Task Hire_RolesComeBeforeDraftRoster()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        string[] headings = [.. cut.FindAll(".build-team-hire h3").Select(static heading => heading.TextContent.Trim())];
        Assert.Equal(["Roles", "Draft roster"], headings);
        Assert.Empty(cut.FindAll(".build-team-roles-intro"));
        Assert.Empty(cut.FindAll("[aria-label='Add an Agent']"));
    }

    /// <summary>A team type's icon tile is the one quiet tile for every type: no per-type hue class.</summary>
    [Fact]
    public async Task TeamTypeCards_ShareOneQuietIconTile()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build");

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.All(cut.FindAll($"{Card} .team-type-icon"), icon => Assert.Equal("team-type-icon", icon.ClassName));
    }

    /// <summary>A new draft saved into an existing Team is the only Agent hired; the members are left as they were and the tab stays, with nothing pending.</summary>
    [Fact]
    public async Task Members_AddingADraft_HiresOnlyTheNewOne()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        string adaBefore = fixture.Personas.Get("Ada")?.Text ?? string.Empty;
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        await AddMemberAsync(cut, "Bookkeeper");
        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        PersonaEntry hired = Assert.Single(fixture.Personas.Entries, entry => string.Equals(entry.Title, "Bookkeeper", StringComparison.Ordinal));
        Assert.Equal(["Garden"], hired.Teams);
        Assert.Equal(3, fixture.Personas.Entries.Count);
        Assert.Equal(adaBefore, fixture.Personas.Get("Ada")?.Text);
        Assert.DoesNotContain("CreateTeam:Garden", fixture.Folders.Calls);
        Assert.Empty(cut.FindAll(".build-team-savebar"));
    }

    /// <summary>Remove marks a member, Undo keeps them; saving asks first, then deletes the Agent (not only their Team label) and takes them off the roster.</summary>
    [Fact]
    public async Task Members_RemovingAMember_DeletesTheAgentAfterAsking()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        await PickRemoveAsync(cut, "Bo", ".menu-item-destructive");
        Assert.Equal("Will be deleted when you save", cut.Find(".roster-card-removed .roster-removing").TextContent.Trim());
        await cut.InvokeAsync(() => cut.Find("[aria-label='Keep Bo']").ClickAsync());
        Assert.Empty(cut.FindAll(".roster-card-removed"));
        await PickRemoveAsync(cut, "Bo", ".menu-item-destructive");

        _ = cut.InvokeAsync(() => { _ = cut.Find("button.build-team-approve-button").ClickAsync(); });
        cut.WaitForAssertion(() => Assert.Equal("Delete 1 Agent?", cut.Find(".mud-dialog-title").TextContent.Trim()));
        await cut.InvokeAsync(() => cut.FindAll(".mud-dialog button").Single(button => string.Equals(button.TextContent.Trim(), "Delete", StringComparison.Ordinal)).ClickAsync());

        Assert.Null(fixture.Personas.Get("Bo"));
        Assert.NotNull(fixture.Personas.Get("Ada"));
        Assert.Equal(["Ada"], cut.FindAll(".roster-name").Select(static name => name.TextContent.Trim()));
    }

    /// <summary>Removing the manager blocks Save until another member in a manager role is chosen; saving then makes them the manager before the old one is deleted.</summary>
    [Fact]
    public async Task Members_RemovingTheManager_NeedsANewOne_WhoIsMadeManagerFirst()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        await PickRemoveAsync(cut, "Ada", ".menu-item-destructive");

        Assert.True(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));
        Assert.Equal("Choose a new manager before removing Ada.",cut.Find(".build-team-approve-hint").TextContent.Trim());

        await AddMemberAsync(cut, "Tutor");
        string successor = cut.FindAll(".roster-name")[^1].TextContent.Trim();

        Assert.False(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));

        _ = cut.InvokeAsync(() => { _ = cut.Find("button.build-team-approve-button").ClickAsync(); });
        await cut.InvokeAsync(() => cut.FindAll(".mud-dialog button").Single(button => string.Equals(button.TextContent.Trim(), "Delete", StringComparison.Ordinal)).ClickAsync());

        Assert.Equal(successor, fixture.Folders.ReadResult?.Manager);
        Assert.Null(fixture.Personas.Get("Ada"));
        Assert.NotNull(fixture.Personas.Get(successor));
    }

    /// <summary>Marking every member to go keeps Save off and says the roster must keep someone; the summary counts who leaves and who is deleted.</summary>
    [Fact]
    public async Task Members_RemovingEveryone_KeepsSaveOff()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        await PickRemoveAsync(cut, "Ada", ".menu-item-destructive");
        await PickRemoveAsync(cut, "Bo", ".roster-leave");

        Assert.True(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));
        Assert.Equal("Keep at least one Agent on the roster.", cut.Find(".build-team-approve-hint").TextContent.Trim());
        Assert.Equal("2 Agents · 1 leaving · 1 to delete", cut.Find(".build-team-roster-summary").TextContent.Trim());
    }

    /// <summary>Remove from team takes the member's Team label away on save without asking, and the Agent stays.</summary>
    [Fact]
    public async Task Members_RemoveFromTeam_KeepsTheAgent()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        await PickRemoveAsync(cut, "Bo", ".roster-leave");
        Assert.Equal("Will leave the Team when you save", cut.Find(".roster-card-removed .roster-removing").TextContent.Trim());
        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Empty(cut.FindAll(".mud-dialog"));
        PersonaEntry? bo = fixture.Personas.ResolveByNameOrAlias("Bo");
        Assert.NotNull(bo);
        Assert.Empty(bo.Teams);
    }

    /// <summary>Each member shows its status dot, and a member that can be messaged has a Message button that reports its Name.</summary>
    [Fact]
    public async Task Members_ShowStatus_AndMessage()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        List<string> messaged = [];
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden", messaged);

        Assert.Equal(2, cut.FindAll(".roster-card .presence-anchor > .agent-dot.on-avatar.online").Count);
        Assert.Empty(cut.FindAll("[aria-label='Message Bo']"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Message Ada']").ClickAsync());

        Assert.Equal(["Ada"], messaged);
    }

    /// <summary>A member whose role recommends a Skill that is not on this computer shows the warning, with Get more linking to the Get more tab and no Add button, and the tab says one Agent has recommended Skills to add.</summary>
    [Fact]
    public async Task Members_RecommendedSkillNotDownloaded_WarnsWithGetMore()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.Availability.WithSkill("ext-skill", SkillAvailability.NotDownloaded);
        fixture.SeedOrchard(("Ada", []));
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");

        Assert.Equal("ext-skill", cut.Find(".roster-skillgap-name").TextContent.Trim());
        Assert.Equal("/settings/skills?view=get-more", cut.Find(".roster-skillgap-get-more").GetAttribute("href"));
        Assert.Empty(cut.FindAll(".roster-skillgap-add"));
        Assert.Equal("1 Agent has recommended Skills to add.", cut.Find(".roster-skillgap-summary").TextContent.Trim());
        Assert.Equal("Recommended Skills for this role:", cut.Find(".roster-skillgap-text").TextContent.Trim());
    }

    /// <summary>A member holding no Skill sees the restart note, because ADR-0114 restarts an Agent that held none; pressing Add copies the Skill and writes it to the Agent file, and the warning goes.</summary>
    [Fact]
    public async Task Members_RecommendedSkillInstalled_AddSavesTheAgentWithIt()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.SeedOrchard(("Ada", []));
        fixture.ExtraServices = services => services.AddSingleton<Agency.Huddle.App.SkillSources.ISkillCopier>(fixture.Installer);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");

        Assert.Equal("This Agent holds no Skill yet, so adding one restarts it, which clears what it remembers.", cut.Find(".roster-skillgap-note").TextContent.Trim());
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add ext-skill to Ada']").ClickAsync());

        Assert.Equal(["ext-skill"], Assert.Single(fixture.Installer.Calls));
        Assert.True(PersonaFrontmatter.TryReadIdentity(fixture.Personas.Get("Ada")?.Text ?? string.Empty, out PersonaIdentity? saved, out _));
        Assert.Equal(["ext-skill"], saved.Skills);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".roster-skillgap")));
        Assert.Empty(cut.FindAll(".roster-skillgap-summary"));
    }

    /// <summary>A member that already holds a Skill gets an installed one without a restart (ADR-0114), so its warning offers Add with no restart note.</summary>
    [Fact]
    public async Task Members_AgentHoldsASkill_AddHasNoRestartNote()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.SeedOrchard(("Ada", ["other-skill"]));
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");

        Assert.Single(cut.FindAll(".roster-skillgap-add"));
        Assert.Empty(cut.FindAll(".roster-skillgap-note"));
    }

    /// <summary>A member holding every recommended Skill, and one with no role, show no warning, and the tab shows no summary.</summary>
    [Fact]
    public async Task Members_HoldingEverySkillOrNoRole_ShowsNoWarning()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.SeedOrchard(("Ada", ["ext-skill"]), ("Cy", null));
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");

        Assert.Equal(2, cut.FindAll(".roster-card").Count);
        Assert.Empty(cut.FindAll(".roster-skillgap"));
        Assert.Empty(cut.FindAll(".roster-skillgap-summary"));
    }

    /// <summary>The summary counts the Agents that lack a Skill, not the Skills, and leaves out one that holds them all.</summary>
    [Fact]
    public async Task Members_SeveralLackingSkills_SummaryCountsAgents()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.SeedOrchard(("Ada", []), ("Bea", []), ("Cy", ["ext-skill"]));
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");

        Assert.Equal("2 Agents have recommended Skills to add.", cut.Find(".roster-skillgap-summary").TextContent.Trim());
        Assert.Equal(2, cut.FindAll(".roster-skillgap").Count);
    }

    /// <summary>A mapped third-party Skill that grants App Tools is never listed as recommended, since no hire is given it.</summary>
    [Fact]
    public async Task Members_RecommendedSkillGrantingAppTools_IsNeverListed()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.Availability.Granting.Add("ext-skill");
        fixture.SeedOrchard(("Ada", []));
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");

        Assert.Empty(cut.FindAll(".roster-skillgap"));
        Assert.Empty(cut.FindAll(".roster-skillgap-summary"));
    }

    /// <summary>A manager's built-in Skills (the Second Brain Skills) are on at run time, so only its third-party Skill is listed as missing.</summary>
    [Fact]
    public async Task Members_MissingBuiltInSkills_AreNotListed()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.SeedManor("Ada");
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Manor");

        Assert.Equal(["ext-skill"], cut.FindAll(".roster-skillgap-name").Select(name => name.TextContent.Trim()));
    }

    /// <summary>An Agent that lacks only built-in Skills shows no warning and is not counted in the summary.</summary>
    [Fact]
    public async Task Members_MissingOnlyBuiltInSkills_ShowsNoWarningAndIsNotCounted()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.SeedManor("Ada", "ext-skill");
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Manor");

        Assert.Single(cut.FindAll(".roster-card"));
        Assert.Empty(cut.FindAll(".roster-skillgap"));
        Assert.Empty(cut.FindAll(".roster-skillgap-summary"));
    }

    /// <summary>A recommended Skill that is broken is named as not available, with neither Add nor Get more.</summary>
    [Fact]
    public async Task Members_RecommendedSkillBroken_IsNotAvailable()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        fixture.Availability.WithSkill("ext-skill", SkillAvailability.Broken);
        fixture.SeedOrchard(("Ada", []));
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");

        Assert.Equal("not available", cut.Find(".roster-skillgap-unavailable").TextContent.Trim());
        Assert.Empty(cut.FindAll(".roster-skillgap-add"));
        Assert.Empty(cut.FindAll(".roster-skillgap-get-more"));
    }

    /// <summary>When the registry changes because the Skill arrives on this computer, the Get more link on a card becomes an Add button.</summary>
    [Fact]
    public async Task Members_SkillInstalledLater_GetMoreBecomesAdd()
    {
        using Fixture fixture = new(typeCount: 3, twoSuggested: true);
        using Agency.Huddle.Tests.SkillPacks.RegistryService.RegistryHost host = new();
        host.Source();
        host.SkillsMd(host.Catalog("extra", ["ext-skill"]));
        await host.ReadAsync();
        fixture.ExtraServices = services =>
        {
            services.AddSingleton(host.Registry);
            services.AddSingleton<ISkillAvailability>(host.Registry);
        };
        fixture.SeedOrchard(("Ada", []));
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Orchard");
        Assert.Single(cut.FindAll(".roster-skillgap-get-more"));

        host.SkillsMd(host.Catalog("extra", ["ext-skill"], _ => host.CloneSkill("ext-skill")));
        await host.ReadAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".roster-skillgap-add")));
        Assert.Empty(cut.FindAll(".roster-skillgap-get-more"));
    }

    /// <summary>On the Details tab a changed "What it's for" is written to the team file as one line, and the tab stays with nothing pending.</summary>
    [Fact]
    public async Task Details_ChangingWhatItsFor_UpdatesTheTeamFile()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderEdit(ctx, "Garden");

        await cut.InvokeAsync(() => cut.Find(".build-team-purpose textarea").InputAsync("Grows\nvegetables."));
        await cut.InvokeAsync(() => cut.Find("button.build-team-approve-button").ClickAsync());

        Assert.Equal("Grows vegetables.", fixture.Folders.ReadResult?.Owns);
        Assert.Equal("Ada", fixture.Folders.ReadResult?.Manager);
        Assert.Empty(cut.FindAll(".build-team-savebar"));
    }

    /// <summary>The Members tab offers a cloud of the catalog's team types between the "Roles" heading (with its count and explainer) and the roles, without the Blank Team, which defines no roles to filter by; every role still shows.</summary>
    [Fact]
    public async Task Members_OffersATeamTypeCloudBetweenTheRolesHeadingAndTheRoles()
    {
        using Fixture fixture = new(typeCount: 2, filterTypes: true);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);

        IElement filter = cut.Find(".build-team-role-type-filter");
        IElement? intro = filter.PreviousElementSibling;
        Assert.NotNull(intro);
        Assert.Contains("build-team-roles-intro", intro.ClassList);
        IElement? heading = intro.PreviousElementSibling;
        Assert.NotNull(heading);
        Assert.Contains("build-team-subhead", heading.ClassList);
        Assert.Equal("Roles", heading.QuerySelector("h3")?.TextContent.Trim());
        IElement? grid = filter.NextElementSibling;
        Assert.NotNull(grid);
        Assert.Contains("role-grid", grid.ClassList);
        Assert.Equal("Team types", filter.QuerySelector(".chip-cloud-title")?.TextContent.Trim());
        Assert.Equal(["Type 01", "Type 02", "Solo", "Books"], filter.QuerySelectorAll(".chip-cloud-chip-text").Select(chip => chip.TextContent.Trim()));
        Assert.Equal(["Tutor", "Bookkeeper"], RoleNames(cut));
    }

    /// <summary>The Build a team page keeps its roles unfiltered: the team type filter is the Members tab's alone.</summary>
    [Fact]
    public async Task Build_DoesNotOfferTheTeamTypeFilter()
    {
        using Fixture fixture = new(typeCount: 2, filterTypes: true);
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=t01");

        IRenderedComponent<ContainerFragment> cut = Render(ctx);

        Assert.NotEmpty(cut.FindAll(".build-team-hire"));
        Assert.Empty(cut.FindAll(".build-team-role-type-filter"));
        Assert.Equal(["Tutor", "Bookkeeper"], RoleNames(cut));
    }

    /// <summary>
    /// Pressing a type in the cloud floats it to the left of the cloud as a "Team type" chip with no caret and no menu, takes it out of the
    /// cloud's own chips, and keeps only the roles that type defines, the Add card included, so a role the Team's own type suggested goes
    /// when another type is chosen.
    /// </summary>
    [Fact]
    public async Task Members_PickingATeamType_FloatsItLeftAndFiltersTheRolesToWhatItDefines()
    {
        using Fixture fixture = new(typeCount: 2, filterTypes: true);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);

        await cut.InvokeAsync(() => TypeChip(cut, "Books").ClickAsync());

        IElement chip = cut.Find(".build-team-role-type-chip");
        Assert.Equal("Team type filter: Books", chip.GetAttribute("aria-label"));
        Assert.Equal("Team type filter: Books", cut.Find(".build-team-role-type-filter .chip-cloud .filter-chip").GetAttribute("aria-label"));
        Assert.Equal(["Type 01", "Type 02", "Solo"], CloudTypeNames(cut));
        Assert.Empty(chip.QuerySelectorAll(".chip-menu, .chip-trigger"));
        Assert.Equal("Books", chip.QuerySelector(".chip-value")?.TextContent.Trim());
        Assert.Equal(["Bookkeeper"], RoleNames(cut));
        Assert.Single(cut.FindAll("[aria-label='Add a custom role']"));
        Assert.Empty(cut.FindAll(".build-team-role-type-empty"));
    }

    /// <summary>The chip's clear button removes the filter: the type goes back among the cloud's chips and every role shows again.</summary>
    [Fact]
    public async Task Members_ClearingTheTeamTypeFilter_PutsTheTypeBackAndShowsEveryRoleAgain()
    {
        using Fixture fixture = new(typeCount: 2, filterTypes: true);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);
        await cut.InvokeAsync(() => TypeChip(cut, "Books").ClickAsync());

        await cut.InvokeAsync(() => cut.Find("[aria-label='Clear Team type filter']").ClickAsync());

        Assert.Empty(cut.FindAll(".build-team-role-type-chip"));
        Assert.Equal(["Type 01", "Type 02", "Solo", "Books"], CloudTypeNames(cut));
        Assert.Equal(["Tutor", "Bookkeeper"], RoleNames(cut));
    }

    /// <summary>
    /// A long pool wraps into whole cards and shows only the first dozen, with a "Show all" button that reveals the rest and "Show fewer roles" that folds
    /// them again, so the grid never scrolls sideways and cuts a card through (#474).
    /// </summary>
    [Fact]
    public async Task Members_ALongPool_ShowsTheFirstRolesThenAllOnRequest()
    {
        using Fixture fixture = new(typeCount: 3, extraJobs: 20);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);

        Assert.Equal(11, RoleNames(cut).Count);
        IElement toggle = cut.Find(".role-grid-toggle");
        Assert.Equal("Show all 22 roles", toggle.TextContent.Trim());
        Assert.Equal("false", toggle.GetAttribute("aria-expanded"));

        await cut.InvokeAsync(() => toggle.ClickAsync());

        Assert.Equal(22, RoleNames(cut).Count);
        Assert.Equal("Show fewer roles", cut.Find(".role-grid-toggle").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Find(".role-grid-toggle").ClickAsync());

        Assert.Equal(11, RoleNames(cut).Count);
    }

    /// <summary>A pool that fits in the first dozen cards has no "Show all" button.</summary>
    [Fact]
    public async Task Members_AShortPool_HasNoShowAllButton()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);

        Assert.Empty(cut.FindAll(".role-grid-toggle"));
    }

    /// <summary>Pressing another type in the cloud changes the filter to it instead, and the type that was chosen goes back among the chips.</summary>
    [Fact]
    public async Task Members_PickingAnotherTeamType_ReplacesTheFilter()
    {
        using Fixture fixture = new(typeCount: 2, filterTypes: true);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);
        await cut.InvokeAsync(() => TypeChip(cut, "Books").ClickAsync());

        await cut.InvokeAsync(() => TypeChip(cut, "Type 01").ClickAsync());

        Assert.Equal("Team type filter: Type 01", cut.Find(".build-team-role-type-chip").GetAttribute("aria-label"));
        Assert.Equal(["Type 02", "Solo", "Books"], CloudTypeNames(cut));
        Assert.Equal(["Tutor"], RoleNames(cut));
    }

    /// <summary>A type none of whose roles the hiring pool has a job for leaves only the Add card, and says so instead of showing an unexplained empty grid.</summary>
    [Fact]
    public async Task Members_ATeamTypeWithNoHireableRoles_SaysSo()
    {
        using Fixture fixture = new(typeCount: 2, filterTypes: true);
        fixture.SeedGarden();
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");
        OpenAddMember(cut);

        await cut.InvokeAsync(() => TypeChip(cut, "Solo").ClickAsync());

        Assert.Empty(RoleNames(cut));
        Assert.Single(cut.FindAll("[aria-label='Add a custom role']"));
        Assert.Equal("Solo has no roles to hire from here.", cut.Find(".build-team-role-type-empty").TextContent.Trim());
    }

    /// <summary>The role cards' titles in the role picker (Build a team's Hire section, or the Members tab's dialog), in the order they are drawn.</summary>
    private static IReadOnlyList<string> RoleNames(IRenderedComponent<ContainerFragment> cut) =>
        [.. cut.FindAll(".role-picker .role-card .team-type-name").Select(name => name.TextContent.Trim())];

    /// <summary>Presses the Members tab's "From roles catalog" choice and waits for the roles dialog. The click is not awaited: it completes only when the dialog closes.</summary>
    private static void OpenAddMember(IRenderedComponent<ContainerFragment> cut)
    {
        _ = cut.InvokeAsync(() => { _ = cut.Find("button.roster-add-catalog").ClickAsync(); });
        cut.WaitForAssertion(() => Assert.Equal("Add an Agent", cut.Find(".mud-dialog-title").TextContent.Trim()));
    }

    /// <summary>Presses the Members tab's "From other teams" choice and waits for the Agent picker. The click is not awaited: it completes only when the dialog closes.</summary>
    private static void OpenFromOtherTeams(IRenderedComponent<ContainerFragment> cut)
    {
        _ = cut.InvokeAsync(() => { _ = cut.Find("button.roster-add-teams").ClickAsync(); });
        cut.WaitForAssertion(() => Assert.Equal("From other teams", cut.Find(".mud-dialog-title").TextContent.Trim()));
    }

    /// <summary>Picks an Agent in the "From other teams" dialog and waits for it on the roster.</summary>
    private static async Task JoinFromOtherTeamAsync(IRenderedComponent<ContainerFragment> cut, string name)
    {
        int before = cut.FindAll(".roster-card").Count;
        OpenFromOtherTeams(cut);
        await cut.InvokeAsync(() => cut.Find($".agent-picker-tile[aria-label='Add {name}']").ClickAsync());
        cut.WaitForAssertion(() => Assert.Equal(before + 1, cut.FindAll(".roster-card").Count));
    }

    /// <summary>Seeds two Agents outside Garden: Cy in the Orchard Team, and Di in no Team.</summary>
    private static void SeedOutsiders(Fixture fixture)
    {
        fixture.Personas.Add(new PersonaIdentity("Cy", "Gardener", "cy", Teams: ["Orchard"]), "You grow fruit.");
        fixture.Personas.Add(new PersonaIdentity("Di", "Analyst", "di", Teams: []), "You count things.");
    }

    /// <summary>The Teams an Agent's card names now.</summary>
    private static IReadOnlyList<string> TeamsOf(Fixture fixture, string name) =>
        fixture.Personas.Entries.Single(entry => string.Equals(entry.Name, name, StringComparison.Ordinal)).Teams;

    /// <summary>Adds a draft member for the role through the "Add an Agent" dialog and waits for it on the roster.</summary>
    private static async Task AddMemberAsync(IRenderedComponent<ContainerFragment> cut, string role)
    {
        int before = cut.FindAll(".roster-card").Count;
        OpenAddMember(cut);
        await cut.InvokeAsync(() => cut.Find($"[aria-label='Add {role}']").ClickAsync());
        cut.WaitForAssertion(() => Assert.Equal(before + 1, cut.FindAll(".roster-card").Count));
    }

    /// <summary>The names of the team types still offered as chips in the Members tab's cloud, in the order drawn: the chosen type is not among them.</summary>
    private static IReadOnlyList<string> CloudTypeNames(IRenderedComponent<ContainerFragment> cut) =>
        [.. cut.FindAll(".build-team-role-type-filter .chip-cloud-chip-text").Select(chip => chip.TextContent.Trim())];

    /// <summary>The chip for a team type in the Members tab's cloud.</summary>
    private static IElement TypeChip(IRenderedComponent<ContainerFragment> cut, string name) =>
        cut.FindAll(".build-team-role-type-filter .chip-cloud-chip").Single(chip => string.Equals(chip.TextContent.Trim(), name, StringComparison.Ordinal));

    /// <summary>Editing a Team that does not exist says so instead of drawing the page.</summary>
    [Fact]
    public async Task Details_UnknownTeam_SaysSo()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();

        IRenderedComponent<ContainerFragment> cut = RenderEdit(ctx, "Nowhere");

        Assert.Equal("There is no Team named \"Nowhere\".", cut.Find(".build-team-missing").TextContent.Trim());
        Assert.Empty(cut.FindAll(".build-team-section"));
    }

    /// <summary>Renders the page as the Details tab does: only the Team set.</summary>
    private static IRenderedComponent<ContainerFragment> RenderEdit(MudBunitContext ctx, string team)
    {
        return ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<BuildTeam>(0);
            builder.AddAttribute(1, nameof(BuildTeam.Team), team);
            builder.CloseComponent();
        });
    }

    /// <summary>Renders the page as the Members tab does: members only, with every member Online and messageable, and Message presses recorded in <paramref name="messaged"/>.</summary>
    private static IRenderedComponent<ContainerFragment> RenderMembers(MudBunitContext ctx, string team, List<string>? messaged = null)
    {
        return ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<BuildTeam>(0);
            builder.AddAttribute(1, nameof(BuildTeam.Team), team);
            builder.AddAttribute(2, nameof(BuildTeam.MembersOnly), true);
            builder.AddAttribute(3, nameof(BuildTeam.MemberState), (Func<string, PersonaState>)(static _ => PersonaState.Online));
            builder.AddAttribute(4, nameof(BuildTeam.CanMessage), (Func<string, bool>)(static name => !string.Equals(name, "Bo", StringComparison.Ordinal)));
            builder.AddAttribute(5, nameof(BuildTeam.OnMessage), EventCallback.Factory.Create<string>(new object(), name => messaged?.Add(name)));
            builder.CloseComponent();
        });
    }

    /// <summary>A draft whose role's Skill is not downloaded, as the real registry sees it, is Ready: no setup line, no Copy
    /// prompt, and Approve stays on (ADR-0115).</summary>
    [Fact]
    public async Task BuildTeamSetup_NotDownloaded_DraftIsReadyAndApproveIsOn()
    {
        using Fixture fixture = new(typeCount: 3);
        using Agency.Huddle.Tests.SkillPacks.RegistryService.RegistryHost host = new();
        host.Source();
        string catalog = host.Catalog("extra", ["ext-skill"]);
        host.SkillsMd(catalog);
        await host.ReadAsync();
        fixture.ExtraServices = services =>
        {
            services.AddSingleton(host.Registry);
            services.AddSingleton<ISkillAvailability>(host.Registry);
        };
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        Assert.Empty(cut.FindAll(".roster-copy-prompt"));
        Assert.Empty(cut.FindAll(".roster-setup"));
        Assert.False(cut.Find("button.build-team-approve-button").HasAttribute("disabled"));
    }
    /// <summary>Opens a member's Remove menu and picks one of its items.</summary>
    private static async Task PickRemoveAsync(IRenderedComponent<ContainerFragment> cut, string member, string item)
    {
        await cut.InvokeAsync(() => cut.Find($"[aria-label='Actions for {member}']").ClickAsync());
        await cut.InvokeAsync(() => cut.Find(item).ClickAsync());
    }

    /// <summary>A role whose only suggested Name is the Human's gets a different Name: the suggestion is skipped, not offered.</summary>
    [Fact]
    public async Task Hire_RoleSuggestsOnlyTheHumansName_DraftIsNotNamedAfterTheHuman()
    {
        using Fixture fixture = new(typeCount: 3, tutorSuggestedName: "Sam");
        fixture.ExtraServices = services => services.AddSingleton<IHumanIdentity>(new AliasedHumanIdentity("Sam"));
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());

        string drafted = cut.Find(".roster-name").TextContent.Trim();
        Assert.NotEqual(string.Empty, drafted);
        Assert.NotEqual("Sam", drafted, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A role whose only suggested Name is a man's name, drawn a picture of a woman, is not named that: the Name fits the picture, and the same role with a man's picture keeps its suggestion.</summary>
    [Theory]
    [InlineData("woman", false)]
    [InlineData("man", true)]
    public async Task Hire_SuggestedNameAgainstDrawnPicture_NameFitsThePicture(string pictureGender, bool keepsSuggestion)
    {
        using Fixture fixture = new(typeCount: 3, tutorSuggestedName: "Omar");
        fixture.Library.Gender = pictureGender;
        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Tutor']").ClickAsync());

        string drafted = cut.Find(".roster-name").TextContent.Trim();
        Assert.Equal(keepsSuggestion, string.Equals("Omar", drafted, StringComparison.Ordinal));
        Assert.True(AgentNamePool.Fits(drafted, pictureGender), drafted);
    }

    /// <summary>
    /// The Human's Alias is skipped too. The pool is arranged so the Human's Alias is the only free pool Name (every
    /// other Name belongs to an Agent), which makes the draw deterministic: the unfixed draw can only return the Alias,
    /// and the fixed one falls back to a numbered Name.
    /// </summary>
    [Fact]
    public async Task Hire_OnlyFreePoolNameIsTheHumansAlias_DraftGetsANumberedName()
    {
        using Fixture fixture = new(typeCount: 3);
        string humanAlias = AgentNamePool.Names[0];
        fixture.ExtraServices = services => services.AddSingleton<IHumanIdentity>(new AliasedHumanIdentity("Zed Human", humanAlias));
        for (int i = 1; i < AgentNamePool.Names.Count; i++)
        {
            string name = AgentNamePool.Names[i];
            _ = fixture.Personas.Add(new PersonaIdentity(name, "Other", string.Create(CultureInfo.InvariantCulture, $"pool{i}"), Teams: []), "You are other.");
        }

        await using MudBunitContext ctx = fixture.NewContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));

        await cut.InvokeAsync(() => cut.Find("[aria-label='Add Bookkeeper']").ClickAsync());

        string drafted = cut.Find(".roster-name").TextContent.Trim();
        Assert.NotEqual(humanAlias, drafted, StringComparer.OrdinalIgnoreCase);
        Assert.Matches(@"^.+ \d+$", drafted);
    }

    /// <summary>Drafts one Agent per role named, on a blank Team called Garden, and returns the page.</summary>
    private static async Task<IRenderedComponent<ContainerFragment>> RenderWithDraftsAsync(MudBunitContext ctx, params string[] roles)
    {
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/teams/build?type=blank");
        IRenderedComponent<ContainerFragment> cut = Render(ctx);
        await cut.InvokeAsync(() => cut.Find(".build-team-name input").InputAsync("Garden"));
        foreach (string role in roles)
        {
            await cut.InvokeAsync(() => cut.Find($"[aria-label='Add {role}']").ClickAsync());
        }

        return cut;
    }

    /// <summary>Opens the first draft's name editor, types <paramref name="typed"/> and presses <paramref name="key"/> in the field.</summary>
    private static async Task RenameFirstAsync(IRenderedComponent<ContainerFragment> cut, string typed, string key)
    {
        await cut.InvokeAsync(() => cut.Find(".roster-name-button").ClickAsync());
        await cut.InvokeAsync(() => cut.Find(".roster-name-edit input").InputAsync(typed));
        await cut.InvokeAsync(() => cut.Find(".roster-name-edit input").KeyDownAsync(new KeyboardEventArgs { Key = key }));
    }

    /// <summary>At rest a new draft's name is a button that says "Rename"; clicking it swaps it for a field holding the name, and the avatar is a quiet button, not the Settings pair of pencil and text button.</summary>
    [Fact]
    public async Task Roster_NewDraftName_IsAButtonThatOpensAField()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        string name = cut.Find(".roster-name").TextContent.Trim();

        IElement button = cut.Find("button.roster-name");
        Assert.Equal($"Rename {name}", button.GetAttribute("aria-label"));
        Assert.Equal("Rename", button.GetAttribute("title"));
        Assert.Empty(cut.FindAll(".roster-name-edit"));
        Assert.Empty(cut.FindAll(".avatar-edit-column"));
        await cut.InvokeAsync(() => button.ClickAsync());

        Assert.Equal(name, cut.Find(".roster-name-edit input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("button.roster-name"));
    }

    /// <summary>Enter with a new name renames the draft: the card shows it and the field is gone.</summary>
    [Fact]
    public async Task Roster_RenameDraft_EnterKeepsTheNewName()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");

        await RenameFirstAsync(cut, "  Zelda Quill ", "Enter");

        Assert.Equal("Zelda Quill", cut.Find(".roster-name").TextContent.Trim());
        Assert.Equal("Rename Zelda Quill", cut.Find("button.roster-name").GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll(".roster-name-edit"));
    }

    /// <summary>Escape cancels the edit and the old name stays.</summary>
    [Fact]
    public async Task Roster_RenameDraft_EscapeRestoresTheOldName()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        string name = cut.Find(".roster-name").TextContent.Trim();

        await RenameFirstAsync(cut, "Zelda Quill", "Escape");

        Assert.Equal(name, cut.Find(".roster-name").TextContent.Trim());
        Assert.Empty(cut.FindAll(".roster-name-edit"));
    }

    /// <summary>A blur with a valid name commits it, as Enter does.</summary>
    [Fact]
    public async Task Roster_RenameDraft_BlurCommitsAValidName()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        await cut.InvokeAsync(() => cut.Find(".roster-name-button").ClickAsync());
        await cut.InvokeAsync(() => cut.Find(".roster-name-edit input").InputAsync("Zelda Quill"));

        await cut.InvokeAsync(() => cut.Find(".roster-name-edit input").BlurAsync());

        Assert.Equal("Zelda Quill", cut.Find(".roster-name").TextContent.Trim());
    }

    /// <summary>A blank name is refused on Enter with "An Agent needs a Name.", the field stays open, and a blur then puts the old name back.</summary>
    [Fact]
    public async Task Roster_RenameDraft_BlankIsRefused_AndBlurCancels()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        string name = cut.Find(".roster-name-button").TextContent.Trim();

        await RenameFirstAsync(cut, "   ", "Enter");

        Assert.Equal("An Agent needs a Name.", cut.Find(".roster-card .mud-input-helper-text").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll(".roster-name-edit"));
        await cut.InvokeAsync(() => cut.Find(".roster-name-edit input").BlurAsync());
        Assert.Equal(name, cut.Find(".roster-name").TextContent.Trim());
        Assert.Empty(cut.FindAll(".roster-name-edit"));
    }

    /// <summary>The Human's own name is refused with the Agent card's wording, and the draft keeps its name.</summary>
    [Fact]
    public async Task Roster_RenameDraft_TheHumansOwnNameIsRefused()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.ExtraServices = services => services.AddSingleton<IHumanIdentity>(new AliasedHumanIdentity("Zed Human"));
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        string name = cut.Find(".roster-name-button").TextContent.Trim();

        await RenameFirstAsync(cut, "zed human", "Enter");

        Assert.Equal("'zed human' is your own name. Choose another for this Agent.", cut.Find(".roster-card .mud-input-helper-text").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll(".roster-name-edit"));
        await cut.InvokeAsync(() => cut.Find(".roster-name-edit input").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" }));
        Assert.Equal(name, cut.Find(".roster-name").TextContent.Trim());
    }

    /// <summary>A name an existing Agent already has is refused, ignoring case.</summary>
    [Fact]
    public async Task Roster_RenameDraft_AnExistingAgentsNameIsRefused()
    {
        using Fixture fixture = new(typeCount: 3);
        _ = fixture.Personas.Add(new PersonaIdentity("Taken Name", "Other", "taken", Teams: []), "You are other.");
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        string name = cut.Find(".roster-name-button").TextContent.Trim();

        await RenameFirstAsync(cut, "TAKEN name", "Enter");

        Assert.Equal("An Agent with that Name exists.", cut.Find(".roster-card .mud-input-helper-text").TextContent.Trim());
        await cut.InvokeAsync(() => cut.Find(".roster-name-edit input").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" }));
        Assert.Equal(name, cut.Find(".roster-name").TextContent.Trim());
    }

    /// <summary>Another draft's name is refused too, so two drafts cannot end up with one name.</summary>
    [Fact]
    public async Task Roster_RenameDraft_AnotherDraftsNameIsRefused()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper", "Tutor");
        string[] names = [.. cut.FindAll("button.roster-name").Select(static button => button.TextContent.Trim())];

        await RenameFirstAsync(cut, names[1].ToUpperInvariant(), "Enter");

        Assert.Equal("An Agent with that Name exists.", cut.Find(".roster-card .mud-input-helper-text").TextContent.Trim());
        Assert.NotEmpty(cut.FindAll(".roster-name-edit"));
    }

    /// <summary>A member who already exists on the Team has no rename control: renaming a hired Agent is another operation.</summary>
    [Fact]
    public async Task Roster_ExistingMember_HasNoRenameOrAvatarControl()
    {
        using Fixture fixture = new(typeCount: 3);
        fixture.Personas.Add(new PersonaIdentity("Ada", "Lead", "ada", Teams: ["Garden"], Role: new RoleRef("t01", "tutor", "1.0.0")), "You lead.", "sonnet", "high");
        fixture.Catalog.Teams = [new TeamSummary("Garden", [], ["Ada"], true) { TeamType = new VersionedRef("t01", "1.0.0"), Manager = "Ada" }];
        fixture.Folders.UpdateResult = true;
        fixture.Folders.ReadResult = new TeamFile(new VersionedRef("t01", "1.0.0"), "Ada", null, null, string.Empty);
        await using MudBunitContext ctx = fixture.NewContext();
        AddProfiles(ctx, new FakeModelCatalog());

        IRenderedComponent<ContainerFragment> cut = RenderMembers(ctx, "Garden");

        Assert.Equal("Ada", Assert.Single(cut.FindAll(".roster-name")).TextContent.Trim());
        Assert.Empty(cut.FindAll("button.roster-name"));
        Assert.Empty(cut.FindAll(".roster-avatar-button"));
    }

    /// <summary>A new draft's avatar is a button named for the Agent that opens the avatar editor, holding what it picks until Approve.</summary>
    [Fact]
    public async Task Roster_NewDraftAvatar_OpensTheAvatarEditor()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        AvatarLibraryPickSupport.RegisterUnconfigured(ctx.Services);
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        string name = cut.Find(".roster-name").TextContent.Trim();

        IElement avatar = cut.Find("button.roster-avatar-button");
        Assert.Equal($"Change avatar for {name}", avatar.GetAttribute("aria-label"));
        Assert.Equal("Change avatar", avatar.GetAttribute("title"));
        Assert.Empty(cut.FindComponents<AvatarEditorDialog>());
        await AgentProfileCardTestSupport.ClickAsync(cut, () => cut.Find("button.roster-avatar-button"));

        cut.WaitForElement(AgentProfileCardTestSupport.EditorDialog);
        Assert.Single(cut.FindComponents<AvatarEditorDialog>());
        Assert.Equal("Written when you save the agent.", cut.Find(".avatar-editor-dialog .mud-typography-caption").TextContent.Trim());
    }

    /// <summary>Cancelling the avatar editor leaves the draft as it was.</summary>
    [Fact]
    public async Task Roster_NewDraftAvatar_CancelChangesNothing()
    {
        using Fixture fixture = new(typeCount: 3);
        await using MudBunitContext ctx = fixture.NewContext();
        AvatarLibraryPickSupport.RegisterUnconfigured(ctx.Services);
        IRenderedComponent<ContainerFragment> cut = await RenderWithDraftsAsync(ctx, "Bookkeeper");
        string before = cut.Find(".roster-card .agent-avatar, .roster-card .roster-avatar").OuterHtml;
        await AgentProfileCardTestSupport.ClickAsync(cut, () => cut.Find("button.roster-avatar-button"));
        cut.WaitForElement(AgentProfileCardTestSupport.EditorDialog);

        await AgentProfileCardTestSupport.ClickButtonAsync(cut, "Cancel");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindComponents<AvatarEditorDialog>()));
        Assert.Equal(before, cut.Find(".roster-card .agent-avatar, .roster-card .roster-avatar").OuterHtml);
    }

    private static IRenderedComponent<ContainerFragment> Render(MudBunitContext ctx)
    {
        return ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<BuildTeam>(0);
            builder.CloseComponent();
        });
    }

    /// <summary>A library of three images whose reads are recorded, so a test can tell which file a draft drew.</summary>
    private sealed class RecordingLibrary : IAvatarLibraryLoader
    {
        public List<string> Reads { get; } = [];

        /// <summary>The gender every picture of the library shows.</summary>
        public string Gender { get; set; } = "man";

        public Task<AvatarLibraryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            string[] files = ["lib-1.png", "lib-2.png", "lib-3.png"];
            AvatarCatalog catalog = new(files.Select(file => new LibraryAvatar(file, "fair", this.Gender, [])));
            return Task.FromResult(new AvatarLibraryLoadResult(catalog, 0, false));
        }

        public Task<AvatarLibraryImage?> ReadImageAsync(string fileName, CancellationToken cancellationToken)
        {
            this.Reads.Add(fileName);
            return Task.FromResult<AvatarLibraryImage?>(new AvatarLibraryImage([1, 2, 3], ".png"));
        }
    }

    /// <summary>
    /// Real stores behind the page: <c>typeCount</c> team types named "Type 01", "Type 02", … with a manager and two other roles each; Type 02 needs a project folder.
    /// With <c>filterTypes</c> two more follow whose roles differ from those and from each other: "Solo" defines only a role the hiring pool has no job for, and "Books" only the pool's Bookkeeper,
    /// and the catalog sits on the hiring pool, so each type also carries the pool jobs it does not list as Pooled roles.
    /// </summary>
    private sealed class Fixture : IDisposable
    {
        private readonly TempDataDir dir = new();

        /// <param name="typeCount">How many plain team types to make.</param>
        /// <param name="filterTypes">Whether to add the two types the role filter tests use.</param>
        /// <param name="managedJob">Whether to add Type 97, whose manager is the pool's Bookkeeper by job and which offers two processes, one with onboarding steps.</param>
        /// <param name="tutorSuggestedName">A Name the pool's Tutor suggests for itself, or <see langword="null"/> for none.</param>
        /// <param name="extraJobs">How many more pool jobs, after Tutor and Bookkeeper, to add, so the roles run past one screen.</param>
        /// <param name="twoSuggested">Whether to add Type 96, whose template defines both pool jobs, the Bookkeeper and the Tutor, as roles.</param>
        public Fixture(int typeCount, bool filterTypes = false, bool managedJob = false, string? tutorSuggestedName = null, int extraJobs = 0, bool twoSuggested = false)
        {
            string extraJobsJson = string.Concat(Enumerable.Range(1, extraJobs).Select(i => $", {{ \"id\": \"extra{i:D2}\", \"title\": \"Extra {i:D2}\", \"description\": \"Does extra work.\" }}"));
            string tutorNames = tutorSuggestedName is null ? string.Empty : $", \"suggestedNames\": [ \"{tutorSuggestedName}\" ]";
            this.Settings = this.dir.Options();
            this.Personas = this.dir.CreatePersonaStore();
            this.Catalog = new FakeTeamCatalog();
            Dictionary<string, string> builtins = new(StringComparer.Ordinal);
            for (int i = 1; i <= typeCount; i++)
            {
                string id = $"t{i:D2}";
                builtins[$"{id}/team-type.json"] = Manifest(id, $"Type {i:D2}", i);
                builtins[$"{id}/candidates/lead.md"] = "---\ntitle: Lead\nconsult_when: planning\n---\nYou lead.";
                builtins[$"{id}/candidates/dev.md"] = "---\ntitle: Developer\nconsult_when: code changes\n---\nYou build things.";
                builtins[$"{id}/candidates/qa.md"] = "---\ntitle: Tester\nconsult_when: checking\n---\nYou test.";
                builtins[$"{id}/processes/flow.md"] = "# Flow";
            }

            if (filterTypes)
            {
                builtins["t98/team-type.json"] = Manifest("t98", "Solo", 98, """{ "id": "solo", "title": "Soloist", "candidate": "candidates/solo.md", "manager": true, "required": true }""");
                builtins["t98/candidates/solo.md"] = "---\ntitle: Soloist\nconsult_when: alone\n---\nYou work alone.";
                builtins["t98/processes/flow.md"] = "# Flow";
                builtins["t99/team-type.json"] = Manifest("t99", "Books", 99, """{ "id": "bookkeeper", "title": "Bookkeeper", "candidate": "candidates/books.md", "manager": true, "required": true }""");
                builtins["t99/candidates/books.md"] = "---\ntitle: Bookkeeper\nconsult_when: receipts\n---\nYou keep books.";
                builtins["t99/processes/flow.md"] = "# Flow";
            }

            if (twoSuggested)
            {
                builtins["t96/team-type.json"] = """
                    { "schemaVersion": 1, "id": "t96", "version": "1.0.0", "displayName": "Type 96", "order": 96,
                      "workspace": { "kind": "none", "label": "None", "required": false },
                      "processes": [{ "id": "flow", "file": "processes/flow.md", "default": true }],
                      "roles": [{ "id": "bookkeeper", "job": "bookkeeper", "manager": true, "required": true }, { "id": "tutor", "job": "tutor" }] }
                    """;
                builtins["t96/processes/flow.md"] = "# Flow";

                // Type 95 lists the Bookkeeper first and makes the Tutor, listed last, its manager.
                builtins["t95/team-type.json"] = """
                    { "schemaVersion": 1, "id": "t95", "version": "1.0.0", "displayName": "Type 95", "order": 95,
                      "workspace": { "kind": "none", "label": "None", "required": false },
                      "processes": [{ "id": "flow", "file": "processes/flow.md", "default": true }],
                      "roles": [{ "id": "bookkeeper", "job": "bookkeeper" }, { "id": "tutor", "job": "tutor", "manager": true, "required": true }] }
                    """;
                builtins["t95/processes/flow.md"] = "# Flow";
            }

            if (managedJob)
            {
                builtins["t97/team-type.json"] = """
                    { "schemaVersion": 1, "id": "t97", "version": "1.0.0", "displayName": "Type 97", "order": 97,
                      "workspace": { "kind": "none", "label": "None", "required": false },
                      "processes": [{ "id": "flow", "file": "processes/flow.md", "default": true }, { "id": "other", "file": "processes/other.md" }],
                      "roles": [{ "id": "bookkeeper", "job": "bookkeeper", "manager": true, "required": true }] }
                    """;
                builtins["t97/processes/flow.md"] = "# Flow\n\n## Onboarding\n\n- Read the books.\n";
                builtins["t97/processes/other.md"] = "# Other";
            }

            this.Roles = new CustomRoleStore(this.dir.Options());
            Dictionary<string, string> poolFiles = new(StringComparer.Ordinal)
            {
                ["hiringpool.json"] ="""{ "schemaVersion": 1, "jobs": [ { "id": "tutor", "title": "Tutor", "description": "Teaches.", "requires": [ "email:read" ]""" + tutorNames + """ }, { "id": "bookkeeper", "title": "Bookkeeper", "description": "Keeps the books.", "avatars": [ "book-1.png" ] }""" + extraJobsJson + """ ] }""",
                ["rolemapping.json"] = """{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "ext-skill", "source": "acme/skills", "path": "skills/ext-skill" } ] } ] }""",
                ["personas/tutor.md"] = "---\ntitle: Tutor\nconsult_when: asked\n---\nYou teach.",
                ["personas/bookkeeper.md"] = "---\ntitle: Bookkeeper\nconsult_when: receipts\n---\nYou keep books.",
            };
            for (int i = 1; i <= extraJobs; i++)
            {
                poolFiles[$"personas/extra{i:D2}.md"] = $"---\ntitle: Extra {i:D2}\nconsult_when: asked\n---\nYou do extra work.";
            }

            this.Pool = new HiringPoolCatalog(this.dir.Options(), NullLogger<HiringPoolCatalog>.Instance, poolFiles);

            // With the pool behind it the catalog pads every type with the pool jobs it does not list, as Pooled roles,
            // which the team type filter must not count as the type's own. Left off otherwise, so the other tests keep the roles they list.
            this.Types = filterTypes || managedJob || twoSuggested
                ? new TeamTypeCatalog(this.dir.Options(), NullLogger<TeamTypeCatalog>.Instance, builtins, this.Pool)
                : new TeamTypeCatalog(this.dir.Options(), NullLogger<TeamTypeCatalog>.Instance, builtins);
            FakeSkillAvailability availability = new();
            this.Avatars = new AvatarStore(this.dir.Options(), NullLogger<AvatarStore>.Instance);
            HireLimitHarness harness = new(this.dir.Options());
            this.Availability = availability;
            this.Skills = new SkillStore(this.dir.Options(), NullLogger<SkillStore>.Instance);
            this.Hire = new HireService(
                this.Personas,
                this.Types,
                this.Avatars,
                harness.Guard,
                this.Installer,
                availability,
                this.Gate,
                NullLogger<HireService>.Instance,
                new ProcessProvisioner(this.Types, this.Folders),
                new TeamOnboarding(this.Folders, new FakePromptSource(), this.Poster));
            this.Membership = new TeamMembership(this.Personas, this.Catalog, this.Folders, this.Types);
        }

        /// <summary>The options the page reads, on this fixture's data folder, so a test can set <c>MaxAgentsPerTeam</c> before or while the page shows.</summary>
        public IOptions<TeamOptions> Settings { get; }

        /// <summary>The start gate the hire service waits on.</summary>
        public FakeStartGate Gate { get; } = new();

        /// <summary>Records the onboarding steps posted to a manager.</summary>
        public FakeOnboardingPoster Poster { get; } = new();

        /// <summary>Where <see cref="PointFoldersAtDisk"/> puts a new Team's <c>AGENTS.md</c>.</summary>
        public string AgentsMdPath => Path.Combine(this.dir.Path, TeamPaths.AgentsMdFileName);

        /// <summary>Makes the Team folder the data folder and gives the new Team a card, so a process can really be written.</summary>
        /// <param name="type">The new Team's type.</param>
        public void PointFoldersAtDisk(VersionedRef type)
        {
            LibraryRoot root = new("teams", "Teams", this.dir.Path, LibraryRootKind.Teams);
            this.Folders.TeamResult = LibraryResult<LibraryPath>.Ok(new LibraryPath(root, string.Empty, this.dir.Path, LibraryNodeRole.TeamFolder));
            this.Folders.ReadResult = new TeamFile(type, null, null, null, string.Empty);
            this.Folders.UpdateResult = true;
        }

        public AvatarStore Avatars { get; }

        public TeamMembership Membership { get; }

        /// <summary>Seeds a Team of type Type 01 with a Lead (its manager) and a Developer, as the catalog and the Agents report it.</summary>
        public void SeedGarden()
        {
            this.Personas.Add(new PersonaIdentity("Ada", "Lead", "ada", Teams: ["Garden"], Role: new RoleRef("t01", "tutor", "1.0.0")), "You lead.");
            this.Personas.Add(new PersonaIdentity("Bo", "Developer", "bo", Teams: ["Garden"], Skills: ["ext-skill"], Role: new RoleRef("t01", "dev", "1.0.0")), "You build things.");
            this.Catalog.Teams = [new TeamSummary("Garden", [], ["Ada", "Bo"], true) { TeamType = new VersionedRef("t01", "1.0.0"), Manager = "Ada", Owns = "Grows things." }];
            this.Folders.UpdateResult = true;
            this.Folders.ReadResult = new TeamFile(new VersionedRef("t01", "1.0.0"), "Ada", null, "Grows things.", string.Empty);
        }

        /// <summary>
        /// Seeds Team Orchard of type Type 95 (the Bookkeeper's role maps <c>ext-skill</c>; the Tutor manages and is left out) with one
        /// Agent per entry: a Bookkeeper holding the given Skills, or, for <see langword="null"/>, an Agent with no role.
        /// </summary>
        /// <param name="members">Each member's Name and the Skills it holds, or the Name and <see langword="null"/> for an Agent with no role.</param>
        public void SeedOrchard(params (string Name, string[]? Skills)[] members)
        {
            foreach ((string name, string[]? skills) in members)
            {
                this.Personas.Add(
                    new PersonaIdentity(name, "Bookkeeper", name.ToLowerInvariant(), Teams: ["Orchard"], Skills: skills ?? [], Role: skills is null ? null : new RoleRef("t95", "bookkeeper", "1.0.0")),
                    "You keep books.");
            }

            this.Catalog.Teams = [new TeamSummary("Orchard", [], [.. members.Select(static member => member.Name)], true) { TeamType = new VersionedRef("t95", "1.0.0"), Owns = "Grows fruit." }];
            this.Folders.UpdateResult = true;
            this.Folders.ReadResult = new TeamFile(new VersionedRef("t95", "1.0.0"), null, null, "Grows fruit.", string.Empty);
        }

        /// <summary>
        /// Seeds Team Manor of type Type 96, whose Bookkeeper manages, so its role carries the Second Brain Skills (built in) besides <c>ext-skill</c>,
        /// with one Bookkeeper holding the given Skills.
        /// </summary>
        /// <param name="name">The Agent's Name.</param>
        /// <param name="skills">The Skills its file holds.</param>
        public void SeedManor(string name, params string[] skills)
        {
            this.Personas.Add(
                new PersonaIdentity(name, "Bookkeeper", name.ToLowerInvariant(), Teams: ["Manor"], Skills: skills, Role: new RoleRef("t96", "bookkeeper", "1.0.0")),
                "You keep books.");
            this.Catalog.Teams = [new TeamSummary("Manor", [], [name], true) { TeamType = new VersionedRef("t96", "1.0.0"), Owns = "Runs the manor." }];
            this.Folders.UpdateResult = true;
            this.Folders.ReadResult = new TeamFile(new VersionedRef("t96", "1.0.0"), name, null, "Runs the manor.", string.Empty);
        }

        public string DirPath => this.dir.Path;

        /// <summary>Writes an Agent file with no Name, which does not load, and rescans so the store lists it as rejected.</summary>
        /// <returns>The file's path.</returns>
        public string WriteBrokenAgent()
        {
            AgentPaths paths = new(this.dir.Options());
            TestPersonaFiles.Write(paths, "broken", "---\nTitle: Chief of Staff\nAlias: coo\n---\nYou are the Chief of Staff.");
            this.Personas.RescanNow();
            return paths.DefinitionFile("broken");
        }

        public PersonaStore Personas { get; }

        public FakeTeamCatalog Catalog { get; }

        public TeamTypeCatalog Types { get; }

        public CustomRoleStore Roles { get; }

        public HiringPoolCatalog Pool { get; }

        public RecordingLibrary Library { get; } = new();

        public FakeTeamFolders Folders { get; } = new();

        public HireService Hire { get; }

        public FakeSkillCopier Installer { get; } = new();

        public FakeSkillAvailability Availability { get; private set; }

        public SkillStore Skills { get; private set; }

        /// <summary>Registers more services after the fixture's own, so a test can put a real registry in place.</summary>
        public Action<IServiceCollection>? ExtraServices { get; set; }

        /// <summary>Writes a role mapping that adds <paramref name="skill"/> to the Bookkeeper, and loads it.</summary>
        public async Task MapBookkeeperAsync(string skill)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(this.Pool.RoleMappingPath) ?? this.DirPath);
            await File.WriteAllTextAsync(
                this.Pool.RoleMappingPath,
                $$"""{ "schemaVersion": 1, "roles": [ { "id": "bookkeeper", "skillRefs": [ { "name": "{{skill}}", "source": "local/test" } ] } ] }""",
                Xunit.TestContext.Current.CancellationToken);
            this.Pool.Reload();
        }

        public MudBunitContext NewContext()
        {
            MudBunitContext ctx = new();
            ctx.Services.AddSingleton<IHumanIdentity>(new ConfiguredHumanIdentity("You"));
            ctx.Services.AddSingleton<ITeamCatalog>(this.Catalog);
            ctx.Services.AddSingleton(this.Types);
            ctx.Services.AddSingleton(this.Personas);
            ctx.Services.AddSingleton(this.Settings);
            ctx.Services.AddSingleton(this.Roles);
            ctx.Services.AddSingleton(this.Pool);
            ctx.Services.AddSingleton<IAvatarLibraryLoader>(this.Library);
            ctx.Services.AddSingleton<ITeamFolders>(this.Folders);
            ctx.Services.AddSingleton(this.Hire);
            ctx.Services.AddSingleton<ISkillAvailability>(this.Availability);
            this.ExtraServices?.Invoke(ctx.Services);
            ctx.Services.AddSingleton(this.Skills);
            ctx.Services.AddSingleton<IHireContext>(new RoleFixtures.Context());
            ctx.Services.AddSingleton<ITeamMembership>(this.Membership);
            ctx.Services.AddSingleton(this.Avatars);
            ctx.Services.AddSingleton<ITeamDirectory>(this.dir.CreateDirectory());
            ctx.Services.AddSingleton<IAgentGateway>(new FakeAgentGateway());
            ctx.Services.AddSingleton(new PersonaHealth(TimeProvider.System, NullLogger<PersonaHealth>.Instance));
            return ctx;
        }

        public void Dispose()
        {
            this.Personas.Dispose();
            this.dir.Dispose();
        }

        private static string Manifest(string id, string name, int order) => Manifest(id, name, order, """
            { "id": "tutor", "title": "Lead", "candidate": "candidates/lead.md", "manager": true, "required": true },
            { "id": "dev", "title": "Developer", "candidate": "candidates/dev.md" },
            { "id": "qa", "title": "Tester", "candidate": "candidates/qa.md" }
            """);

        private static string Manifest(string id, string name, int order, string roles) => $$"""
            { "schemaVersion": 1, "id": "{{id}}", "version": "1.0.0", "displayName": "{{name}}", "order": {{order}},
              "workspace": {{(order == 2 ? """{ "kind": "folder", "label": "Project folder", "required": true }""" : """{ "kind": "none", "label": "None", "required": false }""")}},
              "processes": [{ "id": "flow", "file": "processes/flow.md", "default": true }],
              "roles": [
                {{roles}}
              ] }
            """;
    }

    /// <summary>The fixture's hire context with an empty tier map: one Adapter answered, but no tier names a model, as in a default install, so a role's pick carries no Model.</summary>
    private sealed class UnmappedTierContext : IHireContext
    {
        private readonly RoleFixtures.Context inner = new();

        /// <inheritdoc />
        public IReadOnlyList<AdapterAvailability> Answered => this.inner.Answered;

        /// <inheritdoc />
        public IReadOnlyDictionary<string, IReadOnlyDictionary<ModelTier, string>> TierMap { get; } =
            new Dictionary<string, IReadOnlyDictionary<ModelTier, string>>(StringComparer.Ordinal);

        /// <inheritdoc />
        public IReadOnlyCollection<string> AvoidAdapters => this.inner.AvoidAdapters;

        /// <inheritdoc />
        public IConnectorStatus Connectors => this.inner.Connectors;
    }
}
