using Agency.Huddle.App;
using Agency.Huddle.App.Feed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Agency.Huddle.Tests;

/// <summary>What the composition root registers for the Feed: it has no off switch (ADR-0104).</summary>
public sealed class FeedRegistrationTests
{
    /// <summary>
    /// With the retired <c>Team:Feed:Enabled=false</c> still set, the services still compose: <see cref="FeedQueue"/> is the publisher,
    /// the writer and the Task reconciler are hosted services, and the options pipeline (validation included) accepts the leftover key
    /// and still binds the other Feed keys.
    /// </summary>
    [Fact]
    public async Task AddTeamServices_RetiredEnabledFalse_StillRegistersAndBindsTheOtherKeys()
    {
        using TempDataDir dataDir = new();
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Team:DataDir"] = dataDir.Path,
                ["Team:HumanName"] = "You",
                ["Team:DemoAgent:Enabled"] = "false",
                ["Team:Acp:Enabled"] = "false",
                ["Team:Feed:Enabled"] = "false",
                ["Team:Feed:PageSize"] = "9",
            })
            .Build();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<IHostApplicationLifetime>(new Agency.Huddle.Tests.Desktop.FakeLifetime());
        services.AddTeamServices(configuration);

        await using ServiceProvider provider = services.BuildServiceProvider();
        List<string> hosted = [.. provider.GetServices<IHostedService>().Select(static service => service.GetType().Name)];

        _ = Assert.IsType<FeedQueue>(provider.GetRequiredService<IFeedPublisher>());
        Assert.Contains("FeedWriter", hosted);
        Assert.Contains("TaskFeedStartup", hosted);
        Assert.Equal(9, provider.GetRequiredService<IOptions<TeamOptions>>().Value.Feed.PageSize);
    }
}
