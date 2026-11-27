using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Feed;
using Agency.Huddle.Tests.Tasks;
using Agency.Huddle.Tests.Teams;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Agency.Huddle.Tests.Ui.Teams;

/// <summary>
/// The services the Needs You level control draws and saves through (ADR-0088), registered on a bUnit context: Team Dev (member Nova, Project Site)
/// whose files are in memory, the stores under a temporary data folder, and the Feed that receives the cap question.
/// </summary>
internal sealed class NeedsYouLevelUiRig : IDisposable
{
    /// <summary>The Team the control sets.</summary>
    public const string Team = "Dev";

    /// <summary>The Project of that Team.</summary>
    public const string Project = "Site";

    private static readonly VersionedRef Type = new("development", "1.0.0");

    private readonly TempDataDir dir = new();

    /// <summary>Registers the services on <paramref name="ctx"/>.</summary>
    /// <param name="ctx">The bUnit context to register on, before anything is rendered.</param>
    /// <param name="globalLevel">The configured global level text, or <see langword="null"/> for none.</param>
    public NeedsYouLevelUiRig(MudBunitContext ctx, string? globalLevel = null)
    {
        ctx.Services.TryAddSingleton<Agency.Huddle.App.Tabs.TabService>();
        this.Catalog = new FakeTeamCatalog { Teams = [new TeamSummary(Team, [Project], ["Nova"], true) { TeamType = Type }] };
        this.Folders = new FakeTeamFolders
        {
            UpdateResult = true,
            ReadResult = new TeamFile(Type, null, null, null, string.Empty),
            TeamResult = LibraryResult<LibraryPath>.Ok(new LibraryPath(new LibraryRoot("teams", "Teams", this.dir.Path, LibraryRootKind.Teams), Team, this.dir.Path, LibraryNodeRole.TeamFolder)),
        };
        this.Feed = new RecordingFeedPublisher();
        this.Ids = new ScopeIdStore(this.dir.Options());
        NeedsYouSpendStore ledger = new(this.dir.Options());
        RoomSpendStore roomSpend = new(this.dir.Options());
        this.Caps = new NeedsYouCaps(new NeedsYouCapStore(this.dir.Options()), this.Ids, ledger, roomSpend, this.Feed);
        this.Store = new NeedsYouLevelStore(this.dir.Options());
        var options = this.dir.Options(configured => configured.NeedsYouLevel.Level = globalLevel ?? string.Empty);
        this.Levels = new NeedsYouLevels(this.Catalog, this.Store, this.Ids, new TaskScopeStore(this.dir.Options()), options, caps: this.Caps);
        this.Spend = NeedsYouSpendWiring.Attach(new PersonaSpendStore(this.dir.Options()), roomSpend, ledger, this.Ids, this.Catalog, this.Levels);

        ctx.Services.AddSingleton<ITeamFolders>(this.Folders);
        ctx.Services.AddSingleton<ITeamCatalog>(this.Catalog);
        ctx.Services.AddSingleton(options);
        ctx.Services.AddSingleton(this.Store);
        ctx.Services.AddSingleton(this.Ids);
        ctx.Services.AddSingleton(this.Caps);
        ctx.Services.AddSingleton(this.Levels);
        ctx.Services.AddSingleton(services => ProcessProvisionerFixtures.Build(this.dir, services.GetRequiredService<ITeamFolders>()));
    }

    /// <summary>
    /// Registers the level services over a Team folders fake the test already built, for a test that renders a component which draws the control
    /// and does not care about levels (the Process tab's gate tests): the stores live under <paramref name="dir"/>.
    /// </summary>
    /// <param name="ctx">The bUnit context to register on, before anything is rendered.</param>
    /// <param name="dir">The data folder the stores keep their database in.</param>
    public static void AddTo(MudBunitContext ctx, TempDataDir dir)
    {
        FakeTeamCatalog catalog = new();
        var options = dir.Options();
        NeedsYouLevelStore store = new(options);
        ScopeIdStore ids = new(options);
        NeedsYouCaps caps = new(new NeedsYouCapStore(options), ids, new NeedsYouSpendStore(options), new RoomSpendStore(options), new RecordingFeedPublisher());
        ctx.Services.TryAddSingleton(options);
        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton(ids);
        ctx.Services.AddSingleton(caps);
        ctx.Services.AddSingleton(new NeedsYouLevels(catalog, store, ids, new TaskScopeStore(options), options, caps: caps));
        ctx.Services.AddSingleton(services => ProcessProvisionerFixtures.Build(dir, services.GetRequiredService<ITeamFolders>()));
    }

    /// <summary>The Team catalog.</summary>
    public FakeTeamCatalog Catalog { get; }

    /// <summary>The in-memory Team and Project files.</summary>
    public FakeTeamFolders Folders { get; }

    /// <summary>Where spend is recorded; the ledger the cap counts is charged from it.</summary>
    public PersonaSpend Spend { get; }

    /// <summary>What the Feed was told.</summary>
    public RecordingFeedPublisher Feed { get; }

    /// <summary>The ids the levels and caps are stored under.</summary>
    public ScopeIdStore Ids { get; }

    /// <summary>The levels the scopes set.</summary>
    public NeedsYouLevelStore Store { get; }

    /// <summary>The spend cap's counting and question.</summary>
    public NeedsYouCaps Caps { get; }

    /// <summary>The levels the control reads and the Human sets.</summary>
    public NeedsYouLevels Levels { get; }

    /// <summary>Makes Dev run inside the Team with a cap of 5 USD and spends 5 USD, so the question is open.</summary>
    public void OpenTheTeamQuestion()
    {
        if (!this.Levels.SetTeam(Team, NeedsYouLevel.RunInsideTheTeam, 5m))
        {
            throw new InvalidOperationException("The Team file could not be written.");
        }

        this.Spend.Spent("Nova", 5m);
        if (!this.Levels.For(Team, null).CapReached)
        {
            throw new InvalidOperationException("The cap was not reached.");
        }
    }

    /// <inheritdoc />
    public void Dispose() => this.dir.Dispose();
}
