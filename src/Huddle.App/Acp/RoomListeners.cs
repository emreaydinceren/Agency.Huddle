using Agency.Huddle.App.Data;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.App.Acp;

/// <summary>
/// Which Agents hear a Room without being Mentioned: the one question every Reply Gate site asks as its
/// <c>following</c> input. An Agent hears a Room when it follows it (<see cref="RoomFollows"/>), or when the Room
/// lets Agents join in (<see cref="Room.JoinIn"/>, ADR-0116).
/// </summary>
/// <remarks>
/// The join-in set mirrors the Team Directory: <see cref="DataInitializer"/> fills it at start-up and
/// <c>ChatService</c> updates it when the Human flips the switch, so a delivery never reads SQLite. It is held apart
/// from <see cref="RoomFollows"/> because that is cleared per Agent on every reconnect, and the Human's setting must
/// not be.
/// </remarks>
/// <param name="follows">Which Agents follow which Room.</param>
internal sealed class RoomListeners(RoomFollows follows)
{
    private readonly HashSet<string> joinInRooms = new(StringComparer.Ordinal);
    private readonly Lock gate = new();

    /// <summary>Records whether a Room lets Agents join in.</summary>
    /// <param name="roomId">The Room.</param>
    /// <param name="on"><see langword="true"/> to let Agents join in.</param>
    internal void SetJoinIn(string roomId, bool on)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roomId);

        lock (this.gate)
        {
            _ = on ? this.joinInRooms.Add(roomId) : this.joinInRooms.Remove(roomId);
        }
    }

    /// <summary>Whether a Room lets Agents join in.</summary>
    /// <param name="roomId">The Room.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    internal bool IsJoinIn(string roomId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roomId);

        lock (this.gate)
        {
            return this.joinInRooms.Contains(roomId);
        }
    }

    /// <summary>Whether one Agent Member hears a Room without being Mentioned.</summary>
    /// <param name="agentId">An Agent that is a Member of the Room.</param>
    /// <param name="roomId">The Room.</param>
    /// <returns><see langword="true"/> when it follows the Room or the Room lets Agents join in.</returns>
    internal bool IsListening(string agentId, string roomId) => this.IsJoinIn(roomId) || follows.IsFollowing(agentId, roomId);

    /// <summary>The Agents that hear a Room without being Mentioned.</summary>
    /// <param name="roomId">The Room.</param>
    /// <param name="members">The Room's Members.</param>
    /// <returns>Every Agent Member when the Room lets Agents join in; otherwise the Agents following it.</returns>
    internal IReadOnlySet<string> ListenersOf(string roomId, IReadOnlyList<User> members)
    {
        ArgumentNullException.ThrowIfNull(members);

        return this.IsJoinIn(roomId)
            ? members.Where(static member => member.Kind == UserKind.Agent).Select(static member => member.Id).ToHashSet(StringComparer.Ordinal)
            : follows.FollowersOf(roomId);
    }
}
