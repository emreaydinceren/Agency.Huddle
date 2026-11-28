namespace Agency.Huddle.App.Radar;

/// <summary>
/// One thing an Agent put on the Human's radar (Feed spec §6.15): either a dated item that is <em>coming up</em>, or an undated
/// <em>heads-up</em>. Unlike a Feed item it is edited in place, by the Agents that keep it true.
/// </summary>
/// <param name="Id">The store's id, which Agents name it by.</param>
/// <param name="Scope">The Feed scope key it was posted in (<c>global</c>, a Team's or a Project's), as <c>FeedScopes.KeyOf</c> gives it.</param>
/// <param name="Team">The Team's name as it was given, or <see langword="null"/> for the global scope; shown, never filtered on.</param>
/// <param name="Project">The Project's name as it was given, or <see langword="null"/>.</param>
/// <param name="Title">The one line the Human reads.</param>
/// <param name="Detail">More words under the title, or <see langword="null"/>.</param>
/// <param name="On">The day it happens; <see langword="null"/> makes it a heads-up.</param>
/// <param name="CreatedBy">The Agent that added it.</param>
/// <param name="CreatedAt">When it was added.</param>
/// <param name="UpdatedBy">The Agent that last changed it, or <see langword="null"/>.</param>
/// <param name="UpdatedAt">When it last changed, or <see langword="null"/>.</param>
/// <param name="ClosedAt">When an Agent took it off the radar, or <see langword="null"/>.</param>
/// <param name="DismissedAt">When the Human dismissed it, or <see langword="null"/>.</param>
internal sealed record RadarItem(
    long Id,
    string Scope,
    string? Team,
    string? Project,
    string Title,
    string? Detail,
    DateOnly? On,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? UpdatedBy,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? DismissedAt)
{
    /// <summary>Whether the item has no day: a heads-up, which stays until it is dismissed or closed.</summary>
    public bool IsHeadsUp => this.On is null;
}
