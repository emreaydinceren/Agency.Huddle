using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.App.Modules;

namespace Agency.Huddle.App.Radar;

/// <summary>The wiring of the radar (Feed spec §6.15): its store and hub, and the <c>radar</c> tool every Agent is offered.</summary>
internal sealed class RadarModule : IFeatureModule
{
    /// <inheritdoc />
    public string Id => "radar";

    /// <inheritdoc />
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<RadarEvents>();
        services.AddSingleton<RadarStore>();
    }

    /// <summary>Offers <c>radar</c> to every Agent: any of them may learn something the Human should keep in mind.</summary>
    /// <param name="offer">The session being started.</param>
    /// <returns>The tool.</returns>
    public IReadOnlyList<IAppTool> OfferTools(ModuleToolOffer offer) =>
        [ActivatorUtilities.CreateInstance<RadarTool>(offer.Services, offer.Persona.Name)];
}
