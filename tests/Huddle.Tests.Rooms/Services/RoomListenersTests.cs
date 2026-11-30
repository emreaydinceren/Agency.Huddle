using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.Tests.Services;

/// <summary><see cref="RoomListeners"/>: who hears a Room without a Mention (ADR-0116).</summary>
public sealed class RoomListenersTests
{
    private const string RoomId = "room-1";
    private static readonly IReadOnlyList<User> Members =
    [
        new(KnownIds.Human, "You", UserKind.Human, null),
        new("nova", "Nova", UserKind.Agent, null),
        new("kai", "Kai", UserKind.Agent, null),
    ];

    /// <summary>An Agent reconnecting clears what it follows, and must not clear the Human's join-in switch.</summary>
    [Fact]
    public void IsListening_JoinInRoomAfterClearAgent_StillListens()
    {
        RoomFollows follows = new();
        RoomListeners listeners = new(follows);
        listeners.SetJoinIn(RoomId, true);

        follows.ClearAgent("nova");

        Assert.True(listeners.IsListening("nova", RoomId));
    }

    /// <summary>Switching off goes back to the follow list, not to nobody.</summary>
    [Fact]
    public void ListenersOf_SwitchedOff_ReturnsTheFollowersAgain()
    {
        RoomFollows follows = new();
        _ = follows.Follow("kai", RoomId);
        RoomListeners listeners = new(follows);
        listeners.SetJoinIn(RoomId, true);
        IReadOnlySet<string> whileOn = listeners.ListenersOf(RoomId, Members);

        listeners.SetJoinIn(RoomId, false);

        Assert.Equal(["kai", "nova"], whileOn.Order(StringComparer.Ordinal));
        Assert.Equal(["kai"], listeners.ListenersOf(RoomId, Members));
        Assert.False(listeners.IsListening("nova", RoomId));
    }
}
