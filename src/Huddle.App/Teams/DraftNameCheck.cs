using Agency.Huddle.App.Profile;

namespace Agency.Huddle.App.Teams;

/// <summary>
/// The one check a new Agent's Name passes before a draft keeps it: it is not blank, it is not the Human's own Name
/// or Alias, and no existing Agent or other draft already has it (ignoring case). The Agent card's Save and the
/// roster's rename in place both ask it, so the two cannot word a refusal differently.
/// </summary>
internal static class DraftNameCheck
{
    /// <summary>Why <paramref name="name"/> cannot be a draft's Name, or <see langword="null"/> when it can.</summary>
    /// <param name="name">The Name typed; it is trimmed before it is judged.</param>
    /// <param name="human">The Human's identity, whose Name and Alias an Agent may not take.</param>
    /// <param name="takenNames">The Names already in use: every existing Agent and every other draft.</param>
    public static string? Refusal(string? name, IHumanIdentity human, IEnumerable<string> takenNames)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return "An Agent needs a Name.";
        }

        if (human.Matches(trimmed))
        {
            return $"'{trimmed}' is your own name. Choose another for this Agent.";
        }

        return takenNames.Any(existing => string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase))
            ? "An Agent with that Name exists."
            : null;
    }
}
