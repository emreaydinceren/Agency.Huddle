using Agency.Huddle.App.Data;

namespace Agency.Huddle.Tests.Data;

/// <summary><see cref="Room.JoinIn"/> (ADR-0116): the Room's stored "Let Agents join in" setting.</summary>
public sealed class SqliteTeamDirectoryJoinInTests
{
    /// <summary>A new Room is off; switching it on reads back through both lookups and survives a reopen, and off clears it.</summary>
    [Fact]
    public async Task SetRoomJoinIn_PersistsAcrossAReopen_AndClears()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        SqliteTeamDirectory directory = new(dir.Options());
        await directory.InitializeAsync("You", ct);
        Room room = await directory.CreateRoomAsync("Plan", [KnownIds.Human], null, false, ct: ct);
        Assert.False((await directory.GetRoomAsync(room.Id, ct))?.JoinIn);

        await directory.SetRoomJoinInAsync(room.Id, joinIn: true, ct);
        await directory.SetRoomJoinInAsync(room.Id, joinIn: true, ct);

        SqliteTeamDirectory reopened = new(dir.Options());
        await reopened.InitializeAsync("You", ct);
        Assert.True((await reopened.GetRoomAsync(room.Id, ct))?.JoinIn);
        Assert.True(Assert.Single(await reopened.GetRoomsAsync(ct), candidate => candidate.Id == room.Id).JoinIn);

        await reopened.SetRoomJoinInAsync(room.Id, joinIn: false, ct);

        Assert.False((await reopened.GetRoomAsync(room.Id, ct))?.JoinIn);
    }

    /// <summary>Deleting a Room that lets Agents join in succeeds: its row goes first, because the key references the Room.</summary>
    [Fact]
    public async Task DeleteRoom_WithJoinInOn_RemovesTheRoom()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDataDir dir = new();
        SqliteTeamDirectory directory = new(dir.Options());
        await directory.InitializeAsync("You", ct);
        Room room = await directory.CreateRoomAsync("Plan", [KnownIds.Human], null, false, ct: ct);
        await directory.SetRoomJoinInAsync(room.Id, joinIn: true, ct);

        await directory.DeleteRoomAsync(room.Id, ct);

        Assert.Null(await directory.GetRoomAsync(room.Id, ct));
    }
}
