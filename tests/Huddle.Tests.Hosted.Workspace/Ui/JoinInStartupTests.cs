using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Profile;

namespace Agency.Huddle.Tests.Ui;

/// <summary>ADR-0116: after a restart the Reply Gate still knows which Rooms let Agents join in.</summary>
public sealed class JoinInStartupTests
{
    /// <summary>The initializer loads the stored setting into the in-memory set the Reply Gate reads.</summary>
    [Fact]
    public async Task DataInitializer_Start_LoadsTheStoredJoinInRooms()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var factory = new TeamWebApplicationFactory();
        ITeamDirectory directory = factory.Services.GetRequiredService<ITeamDirectory>();
        Room on = await directory.CreateRoomAsync("On", [KnownIds.Human], null, false, ct: ct);
        Room off = await directory.CreateRoomAsync("Off", [KnownIds.Human], null, false, ct: ct);
        await directory.SetRoomJoinInAsync(on.Id, joinIn: true, ct);

        // A fresh set stands in for the one a restarted process starts with.
        RoomListeners listeners = new(new RoomFollows());
        DataInitializer initializer = new(
            directory,
            factory.Services.GetRequiredService<IOptions<TeamOptions>>(),
            factory.Services.GetRequiredService<IHumanIdentity>(),
            factory.Services.GetRequiredService<HumanRenameCascade>(),
            listeners);
        await initializer.StartAsync(ct);

        Assert.True(listeners.IsJoinIn(on.Id));
        Assert.False(listeners.IsJoinIn(off.Id));
    }
}
