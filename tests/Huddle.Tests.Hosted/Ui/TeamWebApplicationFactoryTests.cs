using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Pipes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

namespace Agency.Huddle.Tests.Ui;

/// <summary>What <see cref="TeamWebApplicationFactory"/> does with a test's <see cref="BehaviourBudget"/>.</summary>
public sealed class TeamWebApplicationFactoryTests
{
    /// <summary>
    /// Time spent booting the host is not charged to the test's budget, and the budget starts again in full once the host is up,
    /// so a slow boot on a loaded runner cannot hand the behaviour under test a cancelled token. The boot goes through a derived
    /// factory, which has to be covered too.
    /// </summary>
    [Fact]
    public async Task Boot_LongerThanTheBudget_LeavesTheBudgetWhole()
    {
        TimeSpan allowance = TimeSpan.FromSeconds(10);
        FiringTimeProvider clock = new();
        using BehaviourBudget budget = new(allowance, clock);
        await using TeamWebApplicationFactory factory = new() { Budget = budget };
        bool bootTookItsTime = false;
        await using WebApplicationFactory<Program> slowBoot = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(_ =>
            {
                clock.Advance(allowance * 2);
                bootTookItsTime = true;
            }));

        _ = slowBoot.Services;

        Assert.True(bootTookItsTime);
        Assert.False(budget.IsCancellationRequested);

        clock.Advance(allowance - TimeSpan.FromSeconds(1));
        Assert.False(budget.IsCancellationRequested);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(budget.IsCancellationRequested);
    }
}
