using Agency.Huddle.App.Agents;

namespace Agency.Huddle.Tests.Agents;

/// <summary>Tests for <see cref="HireRefusalText"/>, the one place a hire refusal is worded.</summary>
public sealed class HireRefusalTextTests
{
    /// <summary>A Team with no members yet reads as a limit, not as "0 of 8", and says what the hire would make.</summary>
    [Fact]
    public void Describe_NewTeam_NamesTheLimitAndWhatTheHireWouldMake()
    {
        HireRefusal refusal = new(HireLimitKind.PerTeam, "Home", 0, 8, 9);

        Assert.Equal("Team 'Home' holds at most 8 Agents; hiring 9 would make 9.", HireRefusalText.Describe(refusal));
    }

    /// <summary>A Team that already has members reads as used of limit, then the total the hire would reach.</summary>
    [Fact]
    public void Describe_ExistingTeam_NamesUsedOfLimitAndTheTotal()
    {
        HireRefusal refusal = new(HireLimitKind.PerTeam, "X", 6, 8, 3);

        Assert.Equal("Team 'X' has 6 of 8 Agents; hiring 3 would make 9.", HireRefusalText.Describe(refusal));
    }

    /// <summary>The live-process refusal keeps its meaning and gains the requested count.</summary>
    [Fact]
    public void Describe_LiveProcesses_NamesRunningOfLimit()
    {
        HireRefusal refusal = new(HireLimitKind.LiveProcesses, null, 14, 16, 3);

        Assert.Equal("14 of 16 agent processes are running; hiring 3 would make 17.", HireRefusalText.Describe(refusal));
    }

    /// <summary>The guard carries the requested count into the refusal it returns, so the text names the whole batch.</summary>
    [Fact]
    public void Check_PerTeamRefusal_CarriesTheRequestedCount()
    {
        Microsoft.Extensions.Options.IOptions<Agency.Huddle.App.TeamOptions> options = Microsoft.Extensions.Options.Options.Create(new Agency.Huddle.App.TeamOptions());
        HireLimitHarness harness = new(options);
        List<Candidate> nine = [.. Enumerable.Range(1, 9).Select(static i => new Candidate($"A{i}", $"a{i}", "Role", "Text", ["Home"], null))];

        HireRefusal? refusal = harness.Guard.Check(nine);

        Assert.NotNull(refusal);
        Assert.Equal("Team 'Home' holds at most 8 Agents; hiring 9 would make 9.", HireRefusalText.Describe(refusal));
    }
}
