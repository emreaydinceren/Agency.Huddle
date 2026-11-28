using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Helpers;
using Agency.Huddle.Seeder.Model;
using Agency.Huddle.Seeder.Scenarios;

namespace Agency.Huddle.Tests.Seeder;

/// <summary>Pins the <c>school-feed</c> scenario: the default, holding only the brief's two Teams. Seeder spec §8 (SEED-SF-1 to -4).</summary>
public sealed class SchoolFeedScenarioTests
{
    private static SeedPlan Plan() => new SchoolFeedScenario().Build(SeededFolder.Today);

    /// <summary>SEED-SF-1: With no scenario named, the seeder builds <c>school-feed</c>, and help lists it first.</summary>
    [Fact]
    public void Catalog_DefaultsToSchoolFeed()
    {
        Assert.Equal("school-feed", ScenarioCatalog.DefaultName);
        Assert.Equal("school-feed", ScenarioCatalog.All[0].Name);
        Assert.NotNull(ScenarioCatalog.Find("software-co"));
        Assert.Equal(
            "The default. Two Teams only: the household Home and Family (school mail, Nia, the tree-nut allergy, the clash) and the agent development Team Storefront (the coupon and the gift-card merge).",
            ScenarioCatalog.All[0].Description);
    }

    /// <summary>SEED-SF-2: The live Teams are Home and Family and Storefront, nothing is archived, and every Agent belongs to one of the two.</summary>
    [Fact]
    public void Plan_HoldsOnlyTheTwoTeams()
    {
        SeedPlan plan = Plan();
        string[] teams = [SoftwareCoHome.Team, SoftwareCoStorefront.Team];

        Assert.Equal(teams, plan.Teams.Select(static t => t.Name));
        Assert.Empty(plan.ArchivedTeams);
        Assert.Equal(11, plan.Agents.Count);
        Assert.All(plan.Agents, a => Assert.Single(a.Teams, t => teams.Contains(t, StringComparer.Ordinal)));
        Assert.All(plan.Tasks, t => Assert.Contains(t.Location.Team, teams));
        Assert.All(plan.Rooms, r => Assert.Contains(r.Team, teams));
        Assert.All(plan.Radar, r => Assert.Contains(r.Team, teams));
    }

    /// <summary>SEED-SF-3: Every name the plan uses is an Agent it seeds or the Human, so no Room, Feed item, radar item or Job points at a software-co Agent.</summary>
    [Fact]
    public void Plan_NamesOnlyItsOwnCast()
    {
        SeedPlan plan = Plan();
        HashSet<string> cast = [.. plan.Agents.Select(static a => a.Name), plan.HumanName];

        Assert.All(plan.Rooms.SelectMany(static r => r.Members), m => Assert.Contains(m, cast));
        Assert.All(plan.Rooms.SelectMany(static r => r.Messages), m => Assert.Contains(m.Sender, cast));
        Assert.All(plan.Feed.Where(static f => f.ActorKind == FeedActorKind.Agent), f => Assert.Contains(f.Actor, cast));
        Assert.All(plan.Radar, r => Assert.Contains(r.Agent, cast));
        Assert.NotEmpty(plan.Jobs);
        Assert.All(plan.Jobs, j => Assert.Contains(j.Owner ?? string.Empty, cast));
    }

    /// <summary>SEED-SF-4: The scenario seeds end to end, and its Feed tells no Helper story, so the Needs Human Helper starts with no runs and no failures.</summary>
    [Fact]
    public async Task Seed_LeavesTheHelperClean()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using SeededFolder seed = await SeededFolder.CreateAsync(SchoolFeedScenario.ScenarioName, ct);

        HelperStatus status = new HelperStatusStore(seed.Options()).Get(new HelperId(SoftwareCoFeed.HelperId));

        Assert.Equal(HelperStatus.None, status);
        Assert.Equal(2, seed.Summary.Plan.Teams.Count);
    }
}
