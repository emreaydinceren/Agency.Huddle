using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Feed;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Registers the Feed services the sidebar's Feed row reads (the store, the hub, the scope keys) for a test that renders <c>TeamsNav</c>.</summary>
public static class FeedNavServices
{
    /// <summary>
    /// Adds a real <c>FeedStore</c>, <c>FeedEvents</c>, <c>ScopeIdStore</c> and <c>FeedScopes</c> on a data folder of their own, deleted when the container is disposed,
    /// so the test never touches the default <c>App_Data</c>.
    /// </summary>
    /// <param name="services">The collection to register into.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddFeedNavServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<FeedNavData>();
        services.AddSingleton(static sp => new FeedStore(sp.GetRequiredService<FeedNavData>().Options));
        services.AddSingleton<FeedEvents>();
        services.AddSingleton(static sp => new ScopeIdStore(sp.GetRequiredService<FeedNavData>().Options));
        services.AddSingleton(static sp => new FeedScopes(sp.GetRequiredService<ScopeIdStore>()));
        return services;
    }

    /// <summary>The data folder behind the Feed services of one container.</summary>
    private sealed class FeedNavData : IDisposable
    {
        private readonly TempDataDir dir = new();

        /// <summary>The options pointing at the folder.</summary>
        public IOptions<TeamOptions> Options => field ??= this.dir.Options();

        /// <summary>Deletes the folder.</summary>
        public void Dispose() => this.dir.Dispose();
    }
}
