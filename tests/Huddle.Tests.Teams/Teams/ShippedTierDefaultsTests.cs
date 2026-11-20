using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.TeamTypes;
using Agency.Huddle.App.Teams;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.Tests.Teams;

/// <summary>Tests that the shipped <c>appsettings.json</c> maps each model tier to a model for the Claude Adapter.</summary>
public sealed class ShippedTierDefaultsTests
{
    private sealed class NoConnectors : IConnectorStatus
    {
        /// <inheritdoc />
        public bool IsConnected(string connector) => false;
    }

    private static HireContext ContextFor(params KeyValuePair<string, string?>[] overrides)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddJsonFile(RepoPaths.App("appsettings.json"), optional: false)
            .AddInMemoryCollection(overrides)
            .Build();
        TeamOptions teamOptions = configuration.GetSection("Team").Get<TeamOptions>() ?? new TeamOptions();
        IOptions<TeamOptions> options = Options.Create(teamOptions);
        return new HireContext(new AdapterCatalog(options), options, new NoConnectors());
    }

    private static ModelPick? PickFor(HireContext context, ModelTier tier) =>
        TierModelPicker.Pick(tier, context.Answered, context.TierMap, context.AvoidAdapters);

    /// <summary>With the shipped configuration a hire for each tier resolves to the Claude Adapter and its mapped model.</summary>
    /// <param name="tier">The tier a role asks for.</param>
    /// <param name="model">The model the shipped defaults map it to.</param>
    [Theory]
    [InlineData(ModelTier.Strongest, "opus")]
    [InlineData(ModelTier.Balanced, "sonnet")]
    [InlineData(ModelTier.Fast, "haiku")]
    public void Pick_ShippedDefaults_ResolvesEachTierToItsModel(ModelTier tier, string model)
    {
        ModelPick? pick = ShippedTierDefaultsTests.PickFor(ShippedTierDefaultsTests.ContextFor(), tier);

        Assert.NotNull(pick);
        Assert.Equal("claude", pick.AdapterId);
        Assert.Equal(model, pick.Model);
    }

    /// <summary>A Human's own <c>Team:Teams:Tiers</c> entry replaces the shipped model for that tier and leaves the others.</summary>
    [Fact]
    public void Pick_HumanOverridesOneTier_ThatTierChangesAndOthersKeepDefaults()
    {
        HireContext context = ShippedTierDefaultsTests.ContextFor(new KeyValuePair<string, string?>("Team:Teams:Tiers:claude:fast", "sonnet"));

        Assert.Equal("sonnet", ShippedTierDefaultsTests.PickFor(context, ModelTier.Fast)?.Model);
        Assert.Equal("opus", ShippedTierDefaultsTests.PickFor(context, ModelTier.Strongest)?.Model);
    }
}
