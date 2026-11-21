namespace Agency.Huddle.App.Agents;

/// <summary>Words a <see cref="HireRefusal"/> once, so the Hire step, the Proposal approval and the propose tool agree.</summary>
internal static class HireRefusalText
{
    /// <summary>Words the refusal: which limit, what is used and what the hire would make.</summary>
    /// <param name="refusal">The refusal <see cref="HireLimitGuard"/> returned.</param>
    /// <returns>One sentence, ending in a full stop.</returns>
    public static string Describe(HireRefusal refusal)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        int would = refusal.Used + refusal.Requested;
        if (refusal.Kind != HireLimitKind.PerTeam)
        {
            return $"{refusal.Used} of {refusal.Limit} agent processes are running; hiring {refusal.Requested} would make {would}.";
        }

        return refusal.Used == 0
            ? $"Team '{refusal.Team}' holds at most {refusal.Limit} Agents; hiring {refusal.Requested} would make {would}."
            : $"Team '{refusal.Team}' has {refusal.Used} of {refusal.Limit} Agents; hiring {refusal.Requested} would make {would}.";
    }
}
