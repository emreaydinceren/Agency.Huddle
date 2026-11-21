using System.Globalization;
using System.Text.Json;

namespace Agency.Huddle.App.Agents;

/// <summary>
/// The pool of first names a new Agent's Name box starts with. The names ship embedded in the assembly and
/// satisfy the Agent name rules, so a suggestion can be saved as it stands.
/// </summary>
internal static class AgentNamePool
{
    private const string ResourceName = "Agents/AgentNames.json";
    private const string GendersResourceName = "Agents/NameGenders.json";
    private const string EitherGroup = "either";

    private static readonly Dictionary<string, string> Groups = AgentNamePool.ReadGroups();

    /// <summary>Every name of the pool, in file order.</summary>
    internal static IReadOnlyList<string> Names { get; } = AgentNamePool.ReadBuiltIn();

    /// <summary>
    /// Picks a name at random. Names in <paramref name="taken"/> are skipped, ignoring case, and so is
    /// <paramref name="current"/> while another name is free, so asking again always shows a different name. When
    /// every name is taken, a pool name with a number after it is returned instead. The result depends on nothing
    /// but the arguments, so a caller that is tested hands in a seeded <see cref="Random"/>.
    /// </summary>
    /// <param name="random">The source of the choice.</param>
    /// <param name="taken">The names of the Agents that already exist.</param>
    /// <param name="current">The name now showing, or <see langword="null"/> when none is.</param>
    /// <param name="gender">The gender of the picture the name goes with (<c>man</c> or <c>woman</c>), or <see langword="null"/> for any name; only names that <see cref="Fits"/> it are drawn, numbered ones included.</param>
    /// <returns>A name no existing Agent has.</returns>
    internal static string Pick(Random random, IEnumerable<string> taken, string? current = null, string? gender = null)
    {
        HashSet<string> used = new(taken, StringComparer.OrdinalIgnoreCase);
        List<string> fitting = [.. AgentNamePool.Names.Where(name => AgentNamePool.Fits(name, gender))];
        if (fitting.Count == 0)
        {
            fitting = [.. AgentNamePool.Names];
        }

        List<string> free = [.. fitting.Where(name => !used.Contains(name))];

        if (free.Count > 1 && current is not null)
        {
            _ = free.RemoveAll(name => string.Equals(name, current, StringComparison.OrdinalIgnoreCase));
        }

        if (free.Count > 0)
        {
            return free[random.Next(free.Count)];
        }

        string baseName = fitting[random.Next(fitting.Count)];
        for (int suffix = 2; ; suffix++)
        {
            string candidate = string.Create(CultureInfo.InvariantCulture, $"{baseName} {suffix}");
            if (!used.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>
    /// Tells whether <paramref name="name"/> suits a picture of the given gender. It always does when the gender is
    /// not <c>man</c> or <c>woman</c>, when the name is in none of the groups, or when the name is in the
    /// <c>either</c> group.
    /// </summary>
    /// <param name="name">The first name.</param>
    /// <param name="gender">The picture's gender word, or <see langword="null"/> when there is no picture or it is unknown.</param>
    /// <returns><see langword="true"/> when the name may go with the picture.</returns>
    internal static bool Fits(string name, string? gender)
    {
        string? wanted = AgentNamePool.Normalise(gender);
        if (wanted is null || !AgentNamePool.Groups.TryGetValue(name, out string? group))
        {
            return true;
        }

        return string.Equals(group, wanted, StringComparison.Ordinal)
            || string.Equals(group, EitherGroup, StringComparison.Ordinal);
    }

    private static string? Normalise(string? gender)
    {
        string trimmed = gender?.Trim() ?? string.Empty;
        if (string.Equals(trimmed, "man", StringComparison.OrdinalIgnoreCase))
        {
            return "man";
        }

        return string.Equals(trimmed, "woman", StringComparison.OrdinalIgnoreCase) ? "woman" : null;
    }

    /// <summary>Reads the embedded name-to-group map, each name once, keyed ignoring case.</summary>
    /// <returns>The group (<c>woman</c>, <c>man</c> or <c>either</c>) of every classified name.</returns>
    /// <exception cref="InvalidOperationException">The resource is missing or does not parse.</exception>
    private static Dictionary<string, string> ReadGroups()
    {
        using Stream stream = EmbeddedResources.Open(typeof(AgentNamePool).Assembly, AgentNamePool.GendersResourceName);
        Dictionary<string, List<string>> file = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(stream)
            ?? throw new InvalidOperationException($"Embedded resource '{AgentNamePool.GendersResourceName}' is malformed.");
        Dictionary<string, string> groups = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string group, List<string> names) in file)
        {
            foreach (string name in names)
            {
                _ = groups.TryAdd(name, group.ToLowerInvariant());
            }
        }

        return groups;
    }

    /// <summary>Reads the embedded name list.</summary>
    /// <returns>The names.</returns>
    /// <exception cref="InvalidOperationException">The resource is missing or does not parse.</exception>
    private static List<string> ReadBuiltIn()
    {
        using Stream stream = EmbeddedResources.Open(typeof(AgentNamePool).Assembly, AgentNamePool.ResourceName);
        return JsonSerializer.Deserialize<List<string>>(stream)
            ?? throw new InvalidOperationException($"Embedded resource '{AgentNamePool.ResourceName}' is malformed.");
    }
}
