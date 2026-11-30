using Agency.Huddle.App.TeamTypes;

namespace Agency.Huddle.App.Teams;

/// <summary>Resolves every default on a hire card and decides Ready or Needs setup (HR-6, HR-7).</summary>
internal static class CardResolver
{
    /// <summary>The <see cref="SkillRef.Source"/> every resolved Skill carries: Skills resolve by name through the registry,
    /// so a ref's own source and path are ignored (Skill Packs spec §6.10.2).</summary>
    public const string RegistrySource = "registry";

    /// <summary>Resolves a role's card. Needs setup when a default is missing (a name conflict, no adapter for the tier) or a
    /// Skill is not ready to hire. A connector that is not connected is listed in <see cref="CardState.Unconnected"/>
    /// and never blocks.</summary>
    /// <param name="role">The role being hired.</param>
    /// <param name="namesInUse">The Agent names already taken, compared without case.</param>
    /// <param name="answered">The adapters that answered their model probe.</param>
    /// <param name="tierMap">Configured model ids by adapter id, then tier.</param>
    /// <param name="avoidAdapters">Adapter ids to avoid when another adapter answered.</param>
    /// <param name="skills">The registry: which Skills are ready.</param>
    /// <param name="connectors">The connector status.</param>
    /// <param name="chosenName">A name the user chose, or <see langword="null"/> to take the first free suggestion.</param>
    /// <param name="logger">Receives one warning per mapped Skill left off the card.</param>
    /// <returns>The resolved card.</returns>
    public static CardState Resolve(RoleSpec role, IReadOnlyCollection<string> namesInUse, IReadOnlyList<AdapterAvailability> answered,
        IReadOnlyDictionary<string, IReadOnlyDictionary<ModelTier, string>> tierMap, IReadOnlyCollection<string> avoidAdapters,
        ISkillAvailability skills, IConnectorStatus connectors, string? chosenName = null, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(role);
        ArgumentNullException.ThrowIfNull(namesInUse);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(connectors);

        List<string> reasons = [];

        string name = CardResolver.ChooseName(role, namesInUse, chosenName, reasons);

        ModelPick? pick = TierModelPicker.Pick(role.Model.Tier, answered, tierMap, avoidAdapters);
        if (pick is null)
        {
            reasons.Add($"no logged-in adapter for tier {role.Model.Tier}");
        }

        List<string> unconnected = [.. role.Requires.Where(connector => !connectors.IsConnected(connector))];

        IReadOnlyList<SkillSetupItem> setup = CardResolver.SkillSetupOf(role, skills);
        reasons.AddRange(setup.Select(SkillSetupText.Reason));
        CardResolver.LogLeftOff(role, skills, logger);
        IReadOnlyList<SkillRef> distinctSkills =
        [
            .. MappedSkills.Usable(role.Skills, skills)
                .DistinctBy(static skill => skill.Name, StringComparer.Ordinal)
                .Select(static skill => new SkillRef(skill.Name, RegistrySource, null) { Mapped = skill.Mapped }),
        ];
        CardReadiness readiness = reasons.Count == 0 ? CardReadiness.Ready : CardReadiness.NeedsSetup;
        return new CardState(role.Id, name, pick, distinctSkills, readiness, reasons, setup, unconnected);
    }

    /// <summary>What a role needs set up before it can be hired: the one rule <see cref="Resolve"/> and the Candidate check share.</summary>
    /// <param name="role">The role being hired.</param>
    /// <param name="skills">The registry: which Skills are ready.</param>
    /// <returns>One item per Skill that is not ready; empty when the role is ready. A skipped mapped Skill (see
    /// <see cref="MappedSkills"/>) is never one of them.</returns>
    public static IReadOnlyList<SkillSetupItem> SkillSetupOf(RoleSpec role, ISkillAvailability skills)
    {
        ArgumentNullException.ThrowIfNull(role);
        ArgumentNullException.ThrowIfNull(skills);

        return SkillSetupCheck.For([.. MappedSkills.Usable(role.Skills, skills).Select(static skill => skill.Name)], skills);
    }

    /// <summary>Logs each mapped Skill a card leaves off. Only <see cref="Resolve"/> calls it, once per card, so a page that
    /// redraws or rechecks does not repeat the line.</summary>
    /// <param name="role">The role being hired.</param>
    /// <param name="skills">The registry: which Skills are ready.</param>
    /// <param name="logger">Receives the warnings, or <see langword="null"/>.</param>
    private static void LogLeftOff(RoleSpec role, ISkillAvailability skills, ILogger? logger)
    {
        foreach (string skill in role.Skills.Where(static skill => skill.Mapped).Select(static skill => skill.Name).Distinct(StringComparer.Ordinal))
        {
            if (MappedSkills.SkipReason(skill, skills) is { } why)
            {
                logger?.LogWarning("A card for role {Role} leaves off a mapped Skill: {Reason}", role.Id, why);
            }
        }
    }

    /// <summary>Picks the card's name: the chosen one, else the first free suggestion, else the first suggestion.</summary>
    /// <param name="role">The role being hired.</param>
    /// <param name="namesInUse">The Agent names already taken, compared without case.</param>
    /// <param name="chosenName">A name the user chose, or <see langword="null"/> to take the first free suggestion.</param>
    /// <param name="reasons">Receives "name conflict" when the name is taken.</param>
    /// <returns>The name for the card.</returns>
    private static string ChooseName(RoleSpec role, IReadOnlyCollection<string> namesInUse, string? chosenName, List<string> reasons)
    {
        string name;
        if (chosenName is not null)
        {
            name = chosenName;
            if (CardResolver.InUse(namesInUse, name))
            {
                reasons.Add("name conflict");
            }
        }
        else
        {
            string? free = role.SuggestedNames.FirstOrDefault(suggested => !CardResolver.InUse(namesInUse, suggested));
            name = free ?? (role.SuggestedNames.Count > 0 ? role.SuggestedNames[0] : string.Empty);
            if (free is null)
            {
                reasons.Add("name conflict");
            }
        }

        return name;
    }

    /// <summary>Tells whether <paramref name="name"/> is in <paramref name="namesInUse"/>, without regard to case.</summary>
    private static bool InUse(IReadOnlyCollection<string> namesInUse, string name)
    {
        return namesInUse.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
}
