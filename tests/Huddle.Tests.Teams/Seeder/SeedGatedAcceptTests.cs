using Microsoft.Extensions.Logging.Abstractions;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Tasks.HumanGate;
using Agency.Huddle.Seeder.Scenarios;
using Agency.Huddle.Tests.Tasks;
using Agency.Huddle.Tests.Tasks.HumanGate;

namespace Agency.Huddle.Tests.Seeder;

/// <summary>
/// SEED-INV-15: a seeded Task that waits in Needs You behind the Human gate can be accepted. Huddle reads a Task as
/// accepted only after an entry that moved it into Needs You, so a seed that only sets the status leaves an Accept
/// card that the app refuses to honour.
/// </summary>
public sealed class SeedGatedAcceptTests
{
    /// <summary>SEED-INV-15: every gated Task a scenario seeds in Needs You accepts through <see cref="TaskService"/>, and the file on disk shows it.</summary>
    [Fact]
    public async Task EverySeededGatedNeedsYouTask_Accepts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        int checkedTasks = 0;
        foreach (IScenario scenario in ScenarioCatalog.All)
        {
            using SeededFolder seed = await SeededFolder.CreateAsync(scenario.Name, ct);
            var options = seed.Options();
            using PersonaStore personas = new(new AgentPaths(options), new PersonaModelStore(options), new PersonaEffortStore(options), new PersonaWorkModeStore(options), NullLogger<PersonaStore>.Instance);
            List<TaskId> waiting;
            using (TaskStore store = new(options, personas, TimeProvider.System, NullLogger<TaskStore>.Instance))
            {
                waiting = [.. store.All.Where(t => t.Status == TaskState.NeedsYou && t.IsGated).Select(t => t.Id)];
                TaskService service = new(store, new TaskIdAllocator(options), new TaskEvents(), personas, new EmptySprintCatalog(), options, TimeProvider.System, NullLogger<TaskService>.Instance, proof: new FixedProofSource(FixedProofSource.Complete));
                foreach (TaskId id in waiting)
                {
                    TaskItem task = Assert.IsType<TaskItem>(store.Get(id));
                    TaskResult result = service.Decide(id, TaskDecision.Accept, null, task.Version, TaskActors.Human(options.Value));

                    if (result is not TaskResult.Saved)
                    {
                        Assert.Fail($"{scenario.Name} {id} was not accepted: {result}");
                    }
                }
            }

            using TaskStore reread = new(options, personas, TimeProvider.System, NullLogger<TaskStore>.Instance);
            foreach (TaskId id in waiting)
            {
                TaskItem after = Assert.IsType<TaskItem>(reread.Get(id));
                if (after.Action is null)
                {
                    Assert.Equal(TaskState.Done, after.Status);
                }
                else
                {
                    Assert.Equal(AcceptanceState.Valid, Acceptance.Of(after).State);
                }

                checkedTasks++;
            }
        }

        Assert.True(checkedTasks >= 3, $"Expected at least the three seeded gated Needs You Tasks, saw {checkedTasks}.");
    }
}
