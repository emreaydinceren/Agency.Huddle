using Agency.Huddle.App.Acp;

namespace Agency.Huddle.Tests.Conformance;

/// <summary>
/// ADR-0114: the built-in Skills of an Agent's role are on in its session although its file does not list them, driven through the real
/// <see cref="Agency.Huddle.App.Acp.DotAcpAgentHostFactory"/> against <see cref="MockAdapterFixture"/> and read from the composed system prompt.
/// </summary>
public sealed class BuiltinRoleSkillsSessionTests
{
    private const string TeamFile = "---\nteamType: 'development@1.0.0'\nmanager: 'lead'\n---\n";

    private static async Task<string> PromptAsync(string agentText, bool typedTeam, CancellationToken ct)
    {
        using TempDataDir dataDir = new();
        string teamFolder = Path.Combine(dataDir.Path, "Teams", "Alpha");
        Directory.CreateDirectory(teamFolder);
        if (typedTeam)
        {
            File.WriteAllText(Path.Combine(teamFolder, "_team.md"), TeamFile);
        }

        Dictionary<string, string?> config = new(StringComparer.Ordinal) { ["Team:DataDir"] = dataDir.Path };
        await using MockAdapterFixture fixture = await MockAdapterFixture.StartAsync(new Persona("quinn", agentText), config, cancellationToken: ct);
        return await fixture.AppendedSystemPromptAsync(ct);
    }

    /// <summary>An Agent whose role covers verify, in a Team of that type, gets <c>confirm_request</c> and the Skill in its Skill Index although its file lists no Skills.</summary>
    [Fact]
    public async Task StartAsync_RoleCoversVerify_SessionHasRequestConfirmationWithoutItInTheFile()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string text = "---\nName: Quinn\nTitle: QA\nAlias: quinn\nTeams: [Alpha]\n_role: 'development/qa-engineer@1.0.0'\n---\nYou verify.";

        string prompt = await PromptAsync(text, typedTeam: true, ct);

        // contains-ok: composed system prompt text; the tool name and the Skill Index line are the assertions.
        Assert.Contains("mcp__team__confirm_request", prompt, StringComparison.Ordinal);
        Assert.Contains("- request-confirmation: ", prompt, StringComparison.Ordinal);
    }

    /// <summary>The same Agent in a Team with no Team type holds no Skill, so it is not offered <c>confirm_request</c>.</summary>
    [Fact]
    public async Task StartAsync_RoleInUntypedTeam_SessionHasNoRequestConfirmation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string text = "---\nName: Quinn\nTitle: QA\nAlias: quinn\nTeams: [Alpha]\n_role: 'development/qa-engineer@1.0.0'\n---\nYou verify.";

        string prompt = await PromptAsync(text, typedTeam: false, ct);

        Assert.DoesNotContain("confirm_request", prompt, StringComparison.Ordinal);
    }
}
