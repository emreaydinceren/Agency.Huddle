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

    /// <summary>
    /// SEED-INV-16: a seeded Task that leaves the Team once accepted names that Action (spec §1.1), with the <c>action set</c> entry the app writes,
    /// placed before the move into Needs You. Accepting it leaves it in Needs You with a valid acceptance, for its assignee to carry out.
    /// </summary>
    [Fact]
    public async Task SeededTasksThatLeaveTheTeam_NameTheirAction_AndStayInNeedsYouAfterAccept()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Dictionary<string, string> expected = new(StringComparer.Ordinal)
        {
            ["GROW-0017"] = "Publish the pricing page",
            ["SUPP-0012"] = "Email the apology to the 212 affected customers",
        };
        int seen = 0;
        foreach (IScenario scenario in ScenarioCatalog.All)
        {
            using SeededFolder seed = await SeededFolder.CreateAsync(scenario.Name, ct);
            var options = seed.Options();
            using PersonaStore personas = new(new AgentPaths(options), new PersonaModelStore(options), new PersonaEffortStore(options), new PersonaWorkModeStore(options), NullLogger<PersonaStore>.Instance);
            using TaskStore store = new(options, personas, TimeProvider.System, NullLogger<TaskStore>.Instance);
            TaskService service = new(store, new TaskIdAllocator(options), new TaskEvents(), personas, new EmptySprintCatalog(), options, TimeProvider.System, NullLogger<TaskService>.Instance, proof: new FixedProofSource(FixedProofSource.Complete));
            foreach ((string id, string action) in expected)
            {
                if (!TaskId.TryParse(id, out TaskId taskId) || store.Get(taskId) is not { } task)
                {
                    continue;
                }

                List<string> log = [.. task.ChangeLog.Select(static entry => entry.Summary)];
                int set = log.IndexOf("action set: " + action);
                Assert.Equal(action, task.Action);
                Assert.True(set >= 0 && set < log.IndexOf("status: In Progress → Needs You"), $"{id} must log 'action set: {action}' before its move into Needs You.");

                TaskResult result = service.Decide(taskId, TaskDecision.Accept, null, task.Version, TaskActors.Human(options.Value));

                Assert.IsType<TaskResult.Saved>(result);
                TaskItem after = Assert.IsType<TaskItem>(store.Get(taskId));
                Assert.Equal(TaskState.NeedsYou, after.Status);
                Assert.Equal(AcceptanceState.Valid, Acceptance.Of(after).State);
                seen++;
            }
        }

        Assert.Equal(expected.Count, seen);
    }
}
