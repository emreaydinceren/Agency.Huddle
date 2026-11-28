namespace Agency.Huddle.Seeder.Model;

/// <summary>One item on Worth knowing's radar, as an Agent would add it with the <c>radar</c> tool (Feed spec §6.15, ADR-0109).</summary>
/// <param name="Team">The Team it is about, or <see langword="null"/> for the Human's own radar (the global scope).</param>
/// <param name="Title">The one line the Human reads.</param>
/// <param name="Detail">The line under it, or <see langword="null"/>.</param>
/// <param name="DaysFromToday">Its day counted from the seed's today, or <see langword="null"/> for a heads-up with no day.</param>
/// <param name="Agent">The Agent that added it.</param>
/// <param name="Project">The Project of <paramref name="Team"/> it is about, or <see langword="null"/> for the Team itself.</param>
internal sealed record SeedRadarItem(string? Team, string Title, string? Detail, int? DaysFromToday, string Agent, string? Project = null);
