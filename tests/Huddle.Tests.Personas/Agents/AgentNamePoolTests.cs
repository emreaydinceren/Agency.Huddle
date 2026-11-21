using Agency.Huddle.App.Agents;
using Agency.Huddle.Contracts;

namespace Agency.Huddle.Tests.Agents;

/// <summary>
/// <see cref="AgentNamePool"/>: the names a new Agent's Name box starts with, and the draw that skips the ones
/// already taken.
/// </summary>
public sealed class AgentNamePoolTests
{
    /// <summary>The pool is the 121 names it ships with.</summary>
    [Fact]
    public void Names_HoldsTheShippedPool()
    {
        Assert.Equal(121,AgentNamePool.Names.Count);
    }

    /// <summary>No name appears twice, ignoring case, so every name is as likely as any other.</summary>
    [Fact]
    public void Names_HaveNoDuplicates()
    {
        Assert.Equal(AgentNamePool.Names.Count, AgentNamePool.Names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    /// <summary>Every name passes the Agent name rules, so a suggestion can be saved without editing it.</summary>
    [Fact]
    public void Names_AllSatisfyTheNameRules()
    {
        Assert.All(AgentNamePool.Names, static name => Assert.True(NameRules.IsValidAgentName(name), name));
    }

    /// <summary>The same seed draws the same name.</summary>
    [Fact]
    public void Pick_SameSeed_ReturnsTheSameName()
    {
        Assert.Equal(
            AgentNamePool.Pick(new Random(7), []),
            AgentNamePool.Pick(new Random(7), []));
    }

    /// <summary>Across seeds the draw returns many different names.</summary>
    [Fact]
    public void Pick_AcrossSeeds_Varies()
    {
        HashSet<string> seen = [.. Enumerable.Range(0, 40).Select(static seed => AgentNamePool.Pick(new Random(seed), []))];

        Assert.True(seen.Count > 10);
    }

    /// <summary>A name an existing Agent has is never drawn, whatever its case.</summary>
    [Fact]
    public void Pick_SkipsTakenNames()
    {
        string[] taken = [.. AgentNamePool.Names.Skip(1).Select(static name => name.ToUpperInvariant())];

        for (int seed = 0; seed < 20; seed++)
        {
            Assert.Equal(AgentNamePool.Names[0], AgentNamePool.Pick(new Random(seed), taken));
        }
    }

    /// <summary>Asking again never returns the name now showing while another is free.</summary>
    [Fact]
    public void Pick_WithCurrent_NeverReturnsIt()
    {
        string current = AgentNamePool.Names[0];

        for (int seed = 0; seed < 200; seed++)
        {
            Assert.NotEqual(current, AgentNamePool.Pick(new Random(seed), [], current));
        }
    }

    /// <summary>Names that belong to the opposite gender of <paramref name="gender"/> in the shipped data and fit only that one.</summary>
    private static string[] OtherGendersNames(string gender) =>
        string.Equals(gender, "man", StringComparison.Ordinal)
            ? ["Ada", "Aiko", "Agnes", "Aaliyah", "Aileen"]
            : ["Omar", "Aarav", "Abdi", "Abel", "Anton"];

    /// <summary>A woman's name does not fit a man's picture, nor a man's name a woman's; an either name fits both; the check ignores case.</summary>
    [Theory]
    [InlineData("Ada", "man", false)]
    [InlineData("Ada", "woman", true)]
    [InlineData("ADA", "WOMAN", true)]
    [InlineData("Omar", "woman", false)]
    [InlineData("Omar", "man", true)]
    [InlineData("Deniz", "man", true)]
    [InlineData("Deniz", "woman", true)]
    public void Fits_ClassifiedName_FollowsItsGroup(string name, string gender, bool expected)
    {
        Assert.Equal(expected, AgentNamePool.Fits(name, gender));
    }

    /// <summary>Any name fits when the gender is missing, blank or not man or woman, and a name in no group fits every picture.</summary>
    [Theory]
    [InlineData("Ada", null)]
    [InlineData("Ada", "")]
    [InlineData("Ada", "  ")]
    [InlineData("Ada", "nonbinary")]
    [InlineData("Zzyzx", "man")]
    [InlineData("Zzyzx", "woman")]
    public void Fits_UnknownGenderOrUnclassifiedName_IsTrue(string name, string? gender)
    {
        Assert.True(AgentNamePool.Fits(name, gender));
    }

    /// <summary>With a gender the draw only returns names that fit it, across many seeds.</summary>
    [Theory]
    [InlineData("man")]
    [InlineData("woman")]
    public void Pick_WithGender_OnlyReturnsFittingNames(string gender)
    {
        string[] picks = [.. Enumerable.Range(0, 1000).Select(seed => AgentNamePool.Pick(new Random(seed), [], null, gender))];

        Assert.All(picks, pick => Assert.True(AgentNamePool.Fits(pick, gender), pick));
        Assert.Empty(picks.Intersect(OtherGendersNames(gender), StringComparer.Ordinal));
    }

    /// <summary>When every fitting name is taken the numbered fallback is built on a fitting name, never on one of the other gender.</summary>
    [Theory]
    [InlineData("man")]
    [InlineData("woman")]
    public void Pick_AllFittingNamesTaken_NumbersAFittingName(string gender)
    {
        string[] taken = [.. AgentNamePool.Names.Where(name => AgentNamePool.Fits(name, gender))];

        string[] picks = [.. Enumerable.Range(0, 1000).Select(seed => AgentNamePool.Pick(new Random(seed), taken, null, gender))];
        string[] baseNames = [.. picks.Select(static pick => pick[..pick.LastIndexOf(' ')])];

        Assert.All(picks, pick => Assert.DoesNotContain(pick, AgentNamePool.Names));
        Assert.All(baseNames, baseName => Assert.True(AgentNamePool.Fits(baseName, gender), baseName));
        Assert.Empty(baseNames.Intersect(OtherGendersNames(gender), StringComparer.Ordinal));
    }

    /// <summary>With every pool name taken the draw falls back to a numbered name that is still valid and free.</summary>
    [Fact]
    public void Pick_EveryNameTaken_ReturnsAValidNumberedName()
    {
        string name = AgentNamePool.Pick(new Random(1), AgentNamePool.Names);

        Assert.DoesNotContain(name, AgentNamePool.Names);
        Assert.True(NameRules.IsValidAgentName(name), name);
    }
}
