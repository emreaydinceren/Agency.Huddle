using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Agents;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Questions;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Skills;
using Agency.Huddle.App.SkillSources;
using Agency.Huddle.App.Tabs;
using Agency.Huddle.Tests.Factories;
using Agency.Huddle.Tests.SkillPacks.RegistryService;
using Agency.Huddle.Tests.Teams;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Registers what Settings › Skills and the Settings page's section badge inject (Skill Packs spec §6.9), so a bUnit
/// context that renders them resolves either the live factory's instances or a <see cref="RegistryHost"/>'s.</summary>
internal static class SkillsTestServices
{
    /// <summary>The registry, its settings, the hidden store, the prompt builder and the path choice, from a live factory.</summary>
    public static void AddFromFactory(IServiceCollection services, TeamWebApplicationFactory factory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);
        services.AddSingleton(factory.Services.GetRequiredService<SkillRegistry>());
        services.AddSingleton(factory.Services.GetRequiredService<SkillSourcesSettings>());
        services.AddSingleton(factory.Services.GetRequiredService<HiddenStore>());
        services.AddSingleton(factory.Services.GetRequiredService<RoleLister>());
        services.AddSingleton(factory.Services.GetRequiredService<SkillSourcesRemover>());
        services.AddSingleton(factory.Services.GetRequiredService<SkillUpdater>());
        services.AddSingleton(factory.Services.GetRequiredService<SkillPromptBuilder>());
        services.AddSingleton(factory.Services.GetRequiredService<PersonaStore>());
        services.AddSingleton(factory.Services.GetRequiredService<ChatService>());
        services.AddSingleton(factory.Services.GetRequiredService<ITeamDirectory>());
        services.TryAddSingleton<TabService>();
    }

    /// <summary>The same services over a <see cref="RegistryHost"/>'s temporary folders, plus its Skill store.</summary>
    public static void AddFromHost(IServiceCollection services, RegistryHost host, IInstallFileLocation? installFile = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(host);
        services.AddSingleton(host.Registry);
        services.AddSingleton(host.Settings);
        services.AddSingleton(host.Hidden);
        services.AddSingleton(host.Roles);
        services.AddSingleton(host.Remover);
        services.AddSingleton(host.Personas);
        services.AddSingleton(new SkillUpdater(host.Registry, new SkillCopier(host.Registry, host.Settings, host.Log, Microsoft.Extensions.Logging.Abstractions.NullLogger<SkillCopier>.Instance, host.Clock), host.Log));
        services.AddSingleton<SkillStore>(host.Skills);
        services.AddSingleton(new SkillPromptBuilder(new Agency.Huddle.Tests.SkillPacks.Prompts.RecordingPromptSource(), installFile ?? new FixedInstallFile(Path.Combine(host.Settings.DataDir, "InstallSkillPack.md"))));
        AddChat(services, host);
        services.TryAddSingleton<TabService>();
    }

    /// <summary>The real chat stores over the host's data folder, built only when something resolves them: what the
    /// Get more section posts through. The directory is not initialised.</summary>
    private static void AddChat(IServiceCollection services, RegistryHost host)
    {
        services.AddSingleton(_ => host.Options.CreateDirectory());
        services.AddSingleton<ITeamDirectory>(static provider => provider.GetRequiredService<SqliteTeamDirectory>());
        services.AddSingleton<IChatStore>(_ => new FileChatStore(host.Options, NullLogger<FileChatStore>.Instance));
        services.AddSingleton(static provider =>
        {
            RoomEvents events = new(NullLogger<RoomEvents>.Instance);
            return new ChatService(
                provider.GetRequiredService<ITeamDirectory>(),
                provider.GetRequiredService<IChatStore>(),
                events,
                new FakeMentionAliasSource(),
                TestOptions.Create(),
                new ProposalStore(events),
                new QuestionStore(events),
                NullLogger<ChatService>.Instance)
            {
                TeamCatalog = new FakeTeamCatalog(),
            };
        });
    }

    /// <summary>An install file at a fixed path.</summary>
    /// <param name="path">The full path of <c>InstallSkillPack.md</c>.</param>
    private sealed class FixedInstallFile(string path) : IInstallFileLocation
    {
        /// <inheritdoc/>
        public string InstallFilePath => path;
    }
}
