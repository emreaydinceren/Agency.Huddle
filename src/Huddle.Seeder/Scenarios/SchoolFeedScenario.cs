using Agency.Huddle.Seeder.Model;

namespace Agency.Huddle.Seeder.Scenarios;

/// <summary>
/// The default scenario: only the two Teams the school-feed brief tells its stories with, the household Team Home and Family
/// (<see cref="SoftwareCoHome"/>) and the agent development Team Storefront (<see cref="SoftwareCoStorefront"/>), exactly as
/// <c>software-co</c> seeds them, with nothing from the other Teams of that scenario. Seeder spec §8 (SEED-SF-1 to -4).
/// </summary>
internal sealed class SchoolFeedScenario : IScenario
{
    /// <summary>The name used on the command line.</summary>
    internal const string ScenarioName = "school-feed";

    private const string ViewsJson = """
        {
          "version": 1,
          "views": [
            {
              "id": "my-open-work",
              "name": "My open work",
              "kind": "list",
              "scope": "active",
              "fields": ["team", "project", "status", "due_date"],
              "filter": { "assignees": ["@me"] },
              "grouping": [],
              "sort": [{ "field": "due_date", "direction": "ascending" }],
              "columns": []
            },
            {
              "id": "awaiting-review",
              "name": "Waiting on you",
              "kind": "list",
              "scope": "active",
              "fields": ["team", "priority", "due_date"],
              "filter": { "states": ["Needs You"] },
              "grouping": ["assignee"],
              "sort": [],
              "columns": []
            },
            {
              "id": "home-this-week",
              "name": "Home this week",
              "kind": "list",
              "scope": "active",
              "fields": ["project", "status", "assignee", "due_date", "tags"],
              "filter": { "teams": ["Home and Family"] },
              "grouping": [],
              "sort": [{ "field": "due_date", "direction": "ascending" }],
              "columns": []
            },
            {
              "id": "who-owns-what",
              "name": "Who owns what",
              "kind": "list",
              "scope": "active",
              "fields": ["project", "status", "due_date", "tags"],
              "filter": { "teams": ["Home and Family"] },
              "grouping": ["assignee"],
              "sort": [{ "field": "due_date", "direction": "ascending" }],
              "columns": []
            },
            {
              "id": "home-board",
              "name": "Home board",
              "kind": "kanban",
              "scope": "active",
              "fields": ["priority", "assignee", "due_date"],
              "filter": { "teams": ["Home and Family"] },
              "grouping": ["project"],
              "sort": [],
              "columns": [
                { "label": "Backlog", "states": ["Backlog"] },
                { "label": "To Do", "states": ["To Do"] },
                { "label": "In Progress", "states": ["In Progress"] },
                { "label": "Done", "states": ["Done"] },
                { "label": "Won't do", "states": ["Cancelled", "Duplicate", "Rejected"] }
              ]
            },
            {
              "id": "storefront-board",
              "name": "Storefront board",
              "kind": "kanban",
              "scope": "active",
              "fields": ["priority", "assignee", "due_date"],
              "filter": { "teams": ["Storefront"] },
              "grouping": ["project"],
              "sort": [],
              "columns": [
                { "label": "Backlog", "states": ["Backlog"] },
                { "label": "To Do", "states": ["To Do"] },
                { "label": "In Progress", "states": ["In Progress"] },
                { "label": "Needs You", "states": ["Needs You"] },
                { "label": "Done", "states": ["Done"] },
                { "label": "Won't do", "states": ["Cancelled", "Duplicate", "Rejected"] }
              ]
            }
          ]
        }
        """;

    /// <inheritdoc/>
    public string Name => ScenarioName;

    /// <inheritdoc/>
    public string Description => "The default. Two Teams only: the household Home and Family (school mail, Nia, the tree-nut allergy, the clash) and the agent development Team Storefront (the coupon and the gift-card merge).";

    /// <inheritdoc/>
    public SeedPlan Build(DateOnly today)
    {
        HashSet<string> agents = [.. SoftwareCoHome.Agents.Select(static a => a.Name), .. SoftwareCoStorefront.Agents.Select(static a => a.Name)];
        return new()
        {
            Scenario = this.Name,
            HumanName = "You",
            Agents = [.. SoftwareCoHome.Agents, .. SoftwareCoStorefront.Agents],
            Skills = [],
            Teams = [SoftwareCoHome.Definition, SoftwareCoStorefront.Definition],
            Tasks = [.. SoftwareCoHome.Tasks, .. SoftwareCoStorefront.Tasks],
            Files = [.. SoftwareCoHomeNotes.Documents, .. SoftwareCoHomeNotes.SchoolEmails(today), .. SoftwareCoHomeNotes.Memory, .. SoftwareCoStorefrontNotes.Documents, .. SoftwareCoStorefrontNotes.Memory],
            Rooms = [.. SoftwareCoHome.Rooms, .. SoftwareCoStorefront.Rooms],
            BinaryFiles = SoftwareCoHomeNotes.BinaryFiles,
            Uploads = SoftwareCoStorefront.Uploads,
            Feed = [.. SoftwareCoHome.Feed, .. SoftwareCoStorefront.Feed],
            DocHistory = SoftwareCoHome.DocHistory,
            Radar = [.. SoftwareCoFeed.Radar.Where(static r => r.Team is SoftwareCoHome.Team or SoftwareCoStorefront.Team)],
            Jobs = [.. SoftwareCoJobs.All(today).Where(j => j.Owner is not null && agents.Contains(j.Owner))],
            ViewsJson = ViewsJson,
            Today = today,
        };
    }
}
