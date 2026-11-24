using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;

namespace Agency.Huddle.Tests.WelcomePrefs;

/// <summary>A web server that only reports the addresses it was given, for a test of what the app says its own address is.</summary>
internal sealed class StubServer : IServer
{
    /// <summary>Creates the stub with the addresses it reports as bound.</summary>
    /// <param name="addresses">The addresses, as Kestrel reports them.</param>
    public StubServer(params string[] addresses)
    {
        ServerAddressesFeature feature = new();
        foreach (string address in addresses)
        {
            feature.Addresses.Add(address);
        }

        this.Features.Set<IServerAddressesFeature>(feature);
    }

    /// <inheritdoc/>
    public IFeatureCollection Features { get; } = new FeatureCollection();

    /// <inheritdoc/>
    public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
        where TContext : notnull => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public void Dispose()
    {
        // Nothing to release.
    }
}
