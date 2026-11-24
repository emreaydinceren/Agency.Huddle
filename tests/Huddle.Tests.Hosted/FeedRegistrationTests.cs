using Agency.Huddle.App;
using Agency.Huddle.App.Feed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Agency.Huddle.Tests;

/// <summary>What the composition root registers for the Feed: it has no off switch (ADR-0104).</summary>
public sealed class FeedRegistrationTests
{
    /// <summary>
    /// The Feed is always registered: <see cref="FeedQueue"/> is the publisher, and the writer and the Task reconciler are hosted services.
    /// </summary>
    [Fact]
    public async Task AddTeamServices_RegistersTheFeedQueueWriterAndStartup()
    {
        using TempDataDir dataDir = new();
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Team:DataDir"] = dataDir.Path,
                ["Team:HumanName"] = "You",
                ["Team:DemoAgent:Enabled"] = "false",
                ["Team:Acp:Enabled"] = "false",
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
    }
}
