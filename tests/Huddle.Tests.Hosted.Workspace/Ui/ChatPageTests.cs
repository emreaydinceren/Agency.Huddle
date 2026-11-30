using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Agency.Huddle.App;
using Agency.Huddle.App.Acp;
using Agency.Huddle.App.Circuits;
using Agency.Huddle.App.Components.Pages;
using Agency.Huddle.App.Components.Shared;
using Agency.Huddle.App.Data;
using Agency.Huddle.App.Elicitation;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Services;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Contracts;
using Agency.Huddle.Tests.Library;
using Agency.Huddle.Tests.Css;
using Agency.Huddle.Tests.Pipes;

namespace Agency.Huddle.Tests.Ui;

/// <summary>
/// Renders the Room page (<c>Chat.razor</c>) over a real, fully-composed application via
/// <see cref="TeamWebApplicationFactory"/>, the same way <c>AppHostTests</c> does. Each test
/// writes straight into the <see cref="Drafts"/> singleton the running app resolves - the same store
/// <c>AgentConnection</c> writes into off the pipe - so a Draft shows up exactly as it would for a
/// real streaming Turn, without needing a live circuit or a real Agent connection.
/// </summary>
public sealed class ChatPageTests
{
    /// <summary>A Draft's text and sender render on the Room page as it streams in, before any Message exists for it.</summary>
    [Fact]
    public async Task ChatPage_RendersADraft()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        drafts.Append(Guid.CreateVersion7().ToString("N"), room.Id, agent.Id, agent.Name, "Still thinking this through");

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.Contains("Still thinking this through", html, StringComparison.Ordinal);
        Assert.Contains("streaming", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Once the real Message has arrived and its Draft is completed, the reply's text appears exactly
    /// once on the page - not once as a Draft and again as the Message.
    /// </summary>
    [Fact]
    public async Task ChatPage_ReplacesTheDraftWhenTheMessageArrives()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        var messageId = Guid.CreateVersion7().ToString("N");
        const string replyText = "The reply, now fully arrived";

        drafts.Append(messageId, room.Id, agent.Id, agent.Name, replyText);

        // The two steps AgentConnection performs when a real PostMessage with this id arrives: the
        // Message is persisted, and only then is the Draft that led up to it removed.
        await chat.PostAsync(room.Id, agent.Id, replyText, messageId, ct);
        drafts.Complete(messageId);

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.Equal(1, CssText.CountOccurrences(html, replyText));
    }

    /// <summary>A Stop button renders beside a live Draft, and nowhere on the page when there is no Draft.</summary>
    [Fact]
    public async Task ChatPage_ShowsStopWhileADraftIsLive_AndNotOtherwise()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        using var client = factory.CreateClient();

        var withoutDraft = await client.GetStringAsync($"/rooms/{room.Id}", ct);
        Assert.DoesNotContain("draft-stop", withoutDraft, StringComparison.Ordinal);

        drafts.Append(Guid.CreateVersion7().ToString("N"), room.Id, agent.Id, agent.Name, "Working on it");

        var withDraft = await client.GetStringAsync($"/rooms/{room.Id}", ct);
        Assert.Contains("draft-stop", withDraft, StringComparison.Ordinal);

        // Not the literal text "Stop": the button is an icon now, and a MudTooltip's own text only
        // materialises against MudPopoverProvider, so it is not reliably present in prerendered HTML.
        // aria-label is the reliable, accessible handle - see docs/engineering/testing.md.
        Assert.Contains("aria-label=\"Stop\"", withDraft, StringComparison.Ordinal);
    }

    /// <summary>
    /// A waiting Turn is an empty Draft (no text yet, as RoomSession opens it while Before hooks wait): the Room shows the
    /// Stop control for it, and pressing it asks the gateway to stop that Agent's Turn in this Room (O-12).
    /// </summary>
    [Fact]
    public async Task Chat_WaitingTurn_ShowsStop_AndPressingItStops()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);
        drafts.Append(Guid.CreateVersion7().ToString("N"), room.Id, agent.Id, agent.Name, string.Empty);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        await cut.InvokeAsync(() => cut.Find("button.draft-stop").ClickAsync());

        cut.WaitForAssertion(() => Assert.Equal((agent.Id, room.Id), Assert.Single(factory.FakeAgentGateway.StopTurnCalls)), TimeSpan.FromSeconds(10));
    }

    /// <summary>Turn Queue spec §5.9: the Draft's Stop goes through <see cref="TurnControl"/>, so the Agent's waiting rows in the Room close as stopped as well.</summary>
    [Fact]
    public async Task Chat_DraftStop_AlsoClosesTheAgentsWaitingTurnQueueRows()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);
        drafts.Append(Guid.CreateVersion7().ToString("N"), room.Id, agent.Id, agent.Name, string.Empty);
        App.Data.TurnQueueStore queue = factory.Services.GetRequiredService<App.Data.TurnQueueStore>();
        queue.Subscribe(agent.Id);
        _ = queue.Record(agent.Id, "waiting-1", room.Id, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        await cut.InvokeAsync(() => cut.Find("button.draft-stop").ClickAsync());

        cut.WaitForAssertion(() => Assert.Empty(queue.Open(agent.Id)), TimeSpan.FromSeconds(10));
    }

    /// <summary>Turn Queue spec §5.9: the Room passes the Agents with a Draft to the waiting notice, so that Agent's row shows the count and no Don't answer.</summary>
    [Fact]
    public async Task Chat_WaitingNotice_WithADraft_ShowsTheCountWithoutDontAnswer()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);
        drafts.Append(Guid.CreateVersion7().ToString("N"), room.Id, agent.Id, agent.Name, "Working on it");
        App.Data.TurnQueueStore queue = factory.Services.GetRequiredService<App.Data.TurnQueueStore>();
        queue.Subscribe(agent.Id);
        _ = queue.Record(agent.Id, "waiting-1", room.Id, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        cut.WaitForAssertion(() => Assert.Equal("Waiting for echo: 1 Message", cut.Find(".waiting-notice-text").TextContent.Trim()), TimeSpan.FromSeconds(10));
        Assert.Empty(cut.FindAll(".waiting-notice button"));
    }

    /// <summary>Turn Queue spec §5.9: with no Draft in the Room the waiting notice offers Don't answer for the Agent.</summary>
    [Fact]
    public async Task Chat_WaitingNotice_WithoutADraft_OffersDontAnswer()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);
        App.Data.TurnQueueStore queue = factory.Services.GetRequiredService<App.Data.TurnQueueStore>();
        queue.Subscribe(agent.Id);
        _ = queue.Record(agent.Id, "waiting-1", room.Id, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        cut.WaitForAssertion(() => Assert.Equal("Don't answer", Assert.Single(cut.FindAll(".waiting-notice button")).TextContent.Trim()), TimeSpan.FromSeconds(10));
    }

    /// <summary>
    /// The Room header offers a Rename control seeded from the Room's current name. Rendered through
    /// <see cref="MudBunitContext"/> rather than a plain HTTP GET: the control sits behind a click
    /// (the Edit icon button), which is absent from a prerender - see <c>docs/engineering/testing.md</c>.
    /// </summary>
    [Fact]
    public async Task ChatPage_RoomHeader_OffersARenameControlSeededFromTheRoomName()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        Assert.Contains("aria-label=\"Rename room\"", cut.Markup, StringComparison.Ordinal);

        await cut.InvokeAsync(() => cut.Find("button[aria-label=\"Rename room\"]").ClickAsync());

        var input = ChatPageTests.FindRoomNameInput(cut);
        Assert.Equal(room.Name, input.GetAttribute("value"));
    }

    /// <summary>
    /// DS-11: renaming a Room swaps the h1 for a field at the title's own size, with no floating label and only
    /// an outline, so the header does not jump; the field is named for assistive technology by its aria-label.
    /// </summary>
    [Fact]
    public async Task ChatPage_Rename_FieldUsesTheTitleTypographyWithNoFloatingLabel()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        await cut.InvokeAsync(() => cut.Find("button[aria-label=\"Rename room\"]").ClickAsync());

        var control = cut.Find("div.title-inline-edit");
        Assert.Empty(control.QuerySelectorAll("label"));
        Assert.NotNull(control.QuerySelector(".mud-input-outlined"));
        Assert.NotNull(control.QuerySelector("input[aria-label=\"Room name\"]"));
    }

    /// <summary>A Room with no Agent member (a Job's Room) reads "Just you", has no "Group" chip, and its Composer placeholder does not repeat the name's leading emoji (#718).</summary>
    [Fact]
    public async Task ChatPage_RoomWithNoAgents_SaysJustYou_HasNoGroupChip_AndNoEmojiInThePlaceholder()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, _, _) = ChatPageTests.Services(factory);
        Room room = await directory.CreateRoomAsync("⏰ Daily plan", [KnownIds.Human], null, false, ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        cut.WaitForAssertion(() => Assert.Equal("Just you", cut.Find(".room-members-label").TextContent.Trim()));
        Assert.Empty(cut.FindAll(".room-kind-chip"));
        Assert.Equal("Message Daily plan… (/invite @Agent)", cut.Find("textarea").GetAttribute("placeholder"));
    }

    /// <summary>T10a: a Team's Team Room is named after its Team, so its header offers no Rename pencil.</summary>
    [Fact]
    public async Task ChatPage_RoomHeader_TeamRoom_HasNoRenamePencil()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, _, _) = ChatPageTests.Services(factory);
        Room teamRoom = await directory.CreateRoomAsync("Marketing", [KnownIds.Human], "Marketing", true, ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, teamRoom.Id);

        cut.WaitForAssertion(() => Assert.Equal("Marketing", cut.Find("h1").TextContent.Trim()));
        Assert.Empty(cut.FindAll("button[aria-label=\"Rename room\"]"));
    }

    /// <summary>T10a: a Room scoped to a Team that is not its Team Room keeps the Rename pencil.</summary>
    [Fact]
    public async Task ChatPage_RoomHeader_OtherTeamScopedRoom_KeepsTheRenamePencil()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, _, _) = ChatPageTests.Services(factory);
        _ = await directory.CreateRoomAsync("Marketing", [KnownIds.Human], "Marketing", true, ct: ct);
        Room other = await directory.CreateRoomAsync("Launch plan", [KnownIds.Human], "Marketing", false, ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, other.Id);

        cut.WaitForAssertion(() => Assert.Equal("Launch plan", cut.Find("h1").TextContent.Trim()));
        Assert.Single(cut.FindAll("button[aria-label=\"Rename room\"]"));
    }

    /// <summary>#635: a Team one-to-one's header reads "Name · Team" with the Team avatar, and renaming edits the stored name; the root one-to-one stays plain.</summary>
    [Fact]
    public async Task ChatPage_RoomHeader_TeamOneToOne_ShowsTheTeamScope_AndRootOneStaysPlain()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("rhea", null, ct);
        Assert.NotNull(agent);
        Room root = await chat.EnsureRoomForAsync(agent, ct);
        Room scoped = await directory.CreateRoomAsync(root.Name, [KnownIds.Human, agent.Id], "Development Team", false, null, ct);
        _ = Directory.CreateDirectory(Path.Combine(factory.TasksDirPath, "Development Team"));

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var scopedCut = ChatPageTests.RenderChatPage(ctx, scoped.Id);

        scopedCut.WaitForAssertion(() => Assert.Equal($"{root.Name} · Development Team", scopedCut.Find("h1").TextContent.Trim()));
        Assert.NotNull(scopedCut.Find(".room-team-avatar"));
        await scopedCut.InvokeAsync(() => scopedCut.Find("button[aria-label=\"Rename room\"]").ClickAsync());
        scopedCut.WaitForAssertion(() => Assert.Equal(root.Name, scopedCut.Find("input[aria-label=\"Room name\"]").GetAttribute("value")));

        await using MudBunitContext rootCtx = ChatPageTests.NewContext(factory);
        var rootCut = ChatPageTests.RenderChatPage(rootCtx, root.Id);

        rootCut.WaitForAssertion(() => Assert.Equal(root.Name, rootCut.Find("h1").TextContent.Trim()));
        Assert.Empty(rootCut.FindAll(".room-team-avatar"));
    }

    /// <summary>#635: a one-to-one of a Team that is not in the catalog has no scope label in its header: a plain h1 and no Team avatar.</summary>
    [Fact]
    public async Task ChatPage_RoomHeader_VanishedTeamOneToOne_HasNoScopeLabel()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, _, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("rhea", null, ct);
        Assert.NotNull(agent);
        Room orphan = await directory.CreateRoomAsync("rhea", [KnownIds.Human, agent.Id], "Gone Team", false, null, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, orphan.Id);

        cut.WaitForAssertion(() => Assert.Equal("rhea", cut.Find("h1").TextContent.Trim()));
        Assert.Empty(cut.FindAll(".room-team-avatar"));
    }

    /// <summary>Pressing Enter in the Rename control commits the typed name through <see cref="ChatService.RenameRoomAsync"/>.</summary>
    [Fact]
    public async Task ChatPage_Rename_EnterCommitsTheTypedNameThroughChatService()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await cut.InvokeAsync(() => cut.Find("button[aria-label=\"Rename room\"]").ClickAsync());
        var input = ChatPageTests.FindRoomNameInput(cut);
        await input.InputAsync("Pricing follow-up");
        await input.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        // The fact that matters is what ChatService actually wrote, not merely what the control shows -
        // a rename that only updated local component state would pass a markup-only assertion here.
        var renamed = await directory.GetRoomAsync(room.Id, ct);
        Assert.NotNull(renamed);
        Assert.Equal("Pricing follow-up", renamed.Name);

        // RenameRoomAsync publishes RoomsChanged, and Chat.razor's own subscriber reloads the Room off
        // that event rather than the commit handler re-fetching it itself - proving that path actually
        // repaints rather than merely trusting it does.
        while (!cut.Markup.Contains("Pricing follow-up", StringComparison.Ordinal))
        {
            await Task.Delay(20, ct);
        }

        Assert.Contains("Pricing follow-up", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>Escape leaves the Room's name untouched, both on screen and in the store.</summary>
    [Fact]
    public async Task ChatPage_Rename_EscapeLeavesTheNameUntouched()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await cut.InvokeAsync(() => cut.Find("button[aria-label=\"Rename room\"]").ClickAsync());
        var input = ChatPageTests.FindRoomNameInput(cut);
        await input.InputAsync("Something else entirely");
        await input.KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        var untouched = await directory.GetRoomAsync(room.Id, ct);
        Assert.NotNull(untouched);
        Assert.Equal(room.Name, untouched.Name);

        Assert.Contains($">{room.Name}<", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Something else entirely", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>A <see cref="ChatException"/> from the rename call surfaces as a visible, announced alert - never silently.</summary>
    [Fact]
    public async Task ChatPage_Rename_AChatExceptionSurfacesAsAVisibleAlert()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await cut.InvokeAsync(() => cut.Find("button[aria-label=\"Rename room\"]").ClickAsync());
        var input = ChatPageTests.FindRoomNameInput(cut);

        // ChatService.RenameRoomAsync rejects a blank name with ErrorCodes.BadMessage - the same
        // ChatException every other door into this page already surfaces via ex.Message.
        await input.InputAsync("   ");
        await input.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        while (!cut.Markup.Contains("role=\"alert\"", StringComparison.Ordinal))
        {
            await Task.Delay(20, ct);
        }

        Assert.Contains("role=\"alert\"", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("A room name cannot be blank.", cut.Markup, StringComparison.Ordinal);

        var unchanged = await directory.GetRoomAsync(room.Id, ct);
        Assert.NotNull(unchanged);
        Assert.Equal(room.Name, unchanged.Name);
    }

    /// <summary>
    /// A tab opened mid-Turn must show the whole Draft rather than an orphaned suffix - Chat.razor
    /// reads <c>Drafts.ForRoom</c> in <c>LoadRoomAsync</c> for exactly this reason, rather than
    /// relying only on the live <c>DraftChanged</c> event a fresh page load never witnessed.
    /// </summary>
    [Fact]
    public async Task ChatPage_LoadsDraftsThatWereAlreadyInFlight()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        // Written before any request for the page is ever made, and with no DraftChanged
        // subscriber alive to have witnessed it - the only way this text can reach the page is
        // LoadRoomAsync reading the store directly.
        drafts.Append(Guid.CreateVersion7().ToString("N"), room.Id, agent.Id, agent.Name, "Already halfway through a long answer");

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.Contains("Already halfway through a long answer", html, StringComparison.Ordinal);
    }

    /// <summary>A Stop is one of three normal ways a Turn ends, never a fault - the page must show no alert or error styling once one has happened.</summary>
    [Fact]
    public async Task ChatPage_ShowsNoAlertAfterAStop()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        var messageId = Guid.CreateVersion7().ToString("N");

        // Otherwise this Agent is offline by the same default AgentsPageTests relies on (nothing
        // ever registers a real pipe connection), and the member-health strip (a separate, correct
        // alert) would fire for the wrong reason and make this assertion meaningless.
        factory.FakeAgentGateway.SetOnline(agent.Id);

        drafts.Append(messageId, room.Id, agent.Id, agent.Name, "Cut off partway through");

        // What a Stop looks like from this Room's point of view: the terminator arrives and the
        // Draft is gone, with no Message ever posted for it - IAgentGateway.StopTurnAsync itself
        // only asks the Agent's own connection to stop; the actual removal happens here, exactly
        // as it does for an ordinary completion.
        drafts.Complete(messageId);

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        // Both the health strip and the budget prompt render through MudAlert now, so a bare
        // role="alert" check would no longer prove either is absent - it would also match one that
        // fired for an unrelated reason. Asserting on each strip's own class is the specific check. A
        // Stop is one of three normal ways a Turn ends - alongside an ordinary reply and a spent
        // Budget - and none of the three may earn a strip a Stop then wrongly acquires too: reply-note
        // and continue-note are the other two strips this Room could otherwise show, and a Stop must
        // produce neither.
        Assert.DoesNotContain("member-health-alert", html, StringComparison.Ordinal);
        Assert.DoesNotContain("composer-error", html, StringComparison.Ordinal);
        Assert.DoesNotContain("budget-prompt", html, StringComparison.Ordinal);
        Assert.DoesNotContain("reply-note", html, StringComparison.Ordinal);
        Assert.DoesNotContain("continue-note", html, StringComparison.Ordinal);
    }

    /// <summary>Every tool call a Draft has recorded renders as its own row in the Room, not just the newest one.</summary>
    [Fact]
    public async Task ChatPage_RendersEachToolCallAsARow()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        var messageId = Guid.CreateVersion7().ToString("N");

        drafts.Activity(messageId, "call-1", room.Id, agent.Id, agent.Name, "Reading Persona.cs", ToolActivityStatus.Completed);
        drafts.Activity(messageId, "call-2", room.Id, agent.Id, agent.Name, "Editing Persona.cs", ToolActivityStatus.InProgress);

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.Equal(2, CssText.CountOccurrences(html, "class=\"turn-detail-row\""));
        Assert.Contains("Reading Persona.cs", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
        Assert.Contains("Editing Persona.cs", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
    }

    /// <summary>A tab opened mid-Turn shows the Turn detail already gathered, by the same read of <c>Drafts.ForRoom</c> that gives it the text.</summary>
    [Fact]
    public async Task ChatPage_LoadsInFlightToolCallsOnEntry()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        var messageId = Guid.CreateVersion7().ToString("N");

        // Written before any request for the page is made, with no DraftChanged subscriber alive to
        // have witnessed it, so the only way it reaches the page is LoadRoomAsync reading the store.
        drafts.Activity(messageId, "call-1", room.Id, agent.Id, agent.Name, "Edit notes.md", ToolActivityStatus.Completed, "E:\\work\\notes.md", 4, new EditChange("one", "two"));

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.Contains("aria-label=\"Show change to notes.md\"", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
        Assert.Contains("line 4", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
    }

    /// <summary>The newest tool call the Agent is using renders as a row inside its Draft, with its title and mark.</summary>
    [Fact]
    public async Task ChatPage_RendersToolActivity()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        var messageId = Guid.CreateVersion7().ToString("N");

        drafts.Activity(
            messageId, "call-1", room.Id, agent.Id, agent.Name, "Reading Persona.cs", ToolActivityStatus.InProgress);

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.Contains("turn-detail-row", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
        Assert.Contains("tool-activity", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
        Assert.Contains("Reading Persona.cs", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
        Assert.Contains("aria-label=\"Running\"", html, StringComparison.Ordinal); // contains-ok: whole-page server HTML; the row markup is asserted exactly in MessageListTests
    }

    /// <summary>
    /// An Agent that is simply not running - no health report of any kind - produces no strip. This
    /// is the stock configuration, not an edge case: Team:Acp:Enabled is false by default, so no
    /// Persona has ever started and every Agent resolves to Offline. Listing those would put a
    /// permanent alert in every Room saying nothing the Agent tile does not already show, and an
    /// alert that is always on is one nobody reads.
    /// </summary>
    [Fact]
    public async Task ChatPage_ShowsNoStripForAnAgentThatSimplyNeverStarted()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        // Deliberately no PersonaHealth.Report: the Agent is offline because nothing ever started
        // it, which is absence, not failure.
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.DoesNotContain("member-health-alert", html, StringComparison.Ordinal);
    }

    /// <summary>An Offline Member's reason renders in the strip between the transcript and the composer, as an alert.</summary>
    [Fact]
    public async Task ChatPage_ShowsAStripForAnOfflineMember()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        // PersonaHealth is keyed by Persona Name, which - for an Agent backed by a real Persona -
        // is the same string as the Agent's own Name, exactly the mapping Agents.razor already
        // relies on for the tile and card.
        var health = factory.Services.GetRequiredService<PersonaHealth>();
        health.Report(agent.Name, PersonaState.Offline, "The Adapter needs authentication.");

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.Contains("role=\"alert\"", html, StringComparison.Ordinal);
        Assert.Contains(agent.Name, html, StringComparison.Ordinal);
        Assert.Contains("The Adapter needs authentication.", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// The Offline notice sits in the Transcript's centred 760px column (the <c>room-notice-column</c> class), between the
    /// Transcript and the Composer, so the three share one left edge instead of the notice spanning the whole pane.
    /// </summary>
    [Fact]
    public async Task ChatPage_OfflineNotice_SitsInTheColumnBetweenTranscriptAndComposer()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        var health = factory.Services.GetRequiredService<PersonaHealth>();
        health.Report(agent.Name, PersonaState.Offline, "The Adapter needs authentication.");

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        IDocument document = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html);
        IElement alert = Assert.Single(document.QuerySelectorAll(".member-health-alert"));
        Assert.Contains("room-notice-column", alert.ClassList);
        IElement transcript = Assert.Single(document.QuerySelectorAll(".message-list"));
        IElement composer = Assert.Single(document.QuerySelectorAll(".composer"));
        IElement parent = Assert.IsAssignableFrom<IElement>(transcript.ParentElement);
        Assert.Same(parent, alert.ParentElement);
        Assert.Same(parent, composer.ParentElement);
        List<IElement> siblings = [.. parent.Children];
        Assert.True(siblings.IndexOf(transcript) < siblings.IndexOf(alert));
        Assert.True(siblings.IndexOf(alert) < siblings.IndexOf(composer));
    }

    /// <summary>Every Member online and reporting no health problem shows no strip at all - the same rule the budget prompt already follows for a Stop and a spent Budget, neither of which may ever land here either.</summary>
    [Fact]
    public async Task ChatPage_ShowsNoStripWhenEveryMemberIsHealthy()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        factory.FakeAgentGateway.SetOnline(agent.Id);

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        // The health strip is the only alert this scenario could wrongly produce (the Budget is
        // untouched, so budget-prompt cannot fire either) - asserting on its own class is the
        // specific check; a bare role="alert" would also match an unrelated MudAlert elsewhere on
        // the page and prove nothing about this strip.
        Assert.DoesNotContain("member-health-alert", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// A plain Message from the Human in a group Room, addressing no agent by name, renders the
    /// context-only note - and announces it as role="status" rather than role="alert", proving the
    /// Notice's default kind for an Info survived: MudAlert itself emits no role at all.
    /// </summary>
    [Fact]
    public async Task ChatPage_WhenNoAgentIsMentionedInAGroupRoom_SaysTheMessageWasContextOnly()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        factory.FakeAgentGateway.SetOnline(first.Id);
        factory.FakeAgentGateway.SetOnline(second.Id);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, "hello team, just checking in", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "reply-note", ct);

        Assert.Contains("reply-note", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("role=\"status\"", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>A Message that @-mentions an agent says nothing: a reply is expected, so there is nothing to explain.</summary>
    [Fact]
    public async Task ChatPage_WhenAMentionAddressesAAgent_SaysNothing()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, _) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        factory.FakeAgentGateway.SetOnline(first.Id);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, $"@{first.Name} can you take this one", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "can you take this one", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// An Agent's own plain reply in a group Room never triggers the note, even though it too addresses
    /// no agent: a reply that ends a thread without an @-mention is the ordinary end of almost every
    /// thread, and putting the note under nearly every final reply would make it the always-on strip
    /// ADR-0008 already rejected. The note answers "why did MY message get no reply", so it belongs only
    /// to the Human's own Message - Chat.razor's OnMessagePosted only resolves it for a Human sender.
    /// </summary>
    [Fact]
    public async Task ChatPage_AfterAnAgentReplyInAGroupRoom_SaysNothing()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        factory.FakeAgentGateway.SetOnline(first.Id);
        factory.FakeAgentGateway.SetOnline(second.Id);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, first.Id, "here is what I found", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "here is what I found", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>An Agent's own plain reply in a direct Room never triggers the note either - the sender-is-Human check is what gates it, not the Room's size.</summary>
    [Fact]
    public async Task ChatPage_AfterAnAgentReplyInADirectRoom_SaysNothing()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", null, ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, agent.Id, "all done here", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "all done here", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// A live Draft suppresses the note even when the Human's Message would otherwise resolve to
    /// ContextOnly: an agent is visibly typing from an earlier Mention, and stacking "name one to ask
    /// for a reply" beside a streaming row would be a worse lie than saying nothing.
    /// </summary>
    [Fact]
    public async Task ChatPage_WhileADraftIsOpen_SaysNothing()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, drafts) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        factory.FakeAgentGateway.SetOnline(first.Id);
        factory.FakeAgentGateway.SetOnline(second.Id);

        // Written before the render, matching testing.md's note about a Draft already in flight when a
        // tab opens: LoadRoomAsync reads Drafts.ForRoom directly at load time, and Drafts.Append raises
        // no event a component already on screen could react to.
        drafts.Append(Guid.CreateVersion7().ToString("N"), room.Id, first.Id, first.Name, "Still drafting a reply");

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        Assert.Contains("Still drafting a reply", cut.Markup, StringComparison.Ordinal);

        await chat.PostAsync(room.Id, KnownIds.Human, "another plain message", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "another plain message", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>Every agent Offline resolves to NoRecipients rather than ContextOnly, so the note - which only ever fires for ContextOnly - stays silent.</summary>
    [Fact]
    public async Task ChatPage_WhenEveryAgentIsOffline_SaysNothing()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, _, _) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        // Deliberately no SetOnline call: both agents stay at FakeAgentGateway's default, offline.
        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, "anybody around", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "anybody around", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// Mentioning an offline agent resolves to MentionedUnreachable, which - like every outcome
    /// besides ContextOnly - renders nothing here: the Room must not claim no agent was mentioned
    /// when one plainly was, so it says nothing rather than something false. Explaining this outcome to
    /// the Human is the deferred half of ADR-0012.
    /// </summary>
    [Fact]
    public async Task ChatPage_WhenAMentionedAgentIsOffline_SaysNothing()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        // Only "first" comes online - "second" is the Mentioned agent below, and stays offline.
        factory.FakeAgentGateway.SetOnline(first.Id);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, $"@{second.Name} are you there", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "are you there", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>A paused Room shows ADR-0006's budget prompt and never the context-only note, which would otherwise repeat the same fact under a different name.</summary>
    [Fact]
    public async Task ChatPage_WhenTheRoomIsPaused_ShowsTheBudgetPromptAndNotTheContextOnlyNote()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { AgentMessageBudget = 2, Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        factory.FakeAgentGateway.SetOnline(first.Id);
        factory.FakeAgentGateway.SetOnline(second.Id);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, first.Id, "reply one", ct: ct);
        await chat.PostAsync(room.Id, first.Id, "reply two", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "budget-prompt", ct);

        Assert.Contains("budget-prompt", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>The next Message supersedes the note: a Message means the Room moved, and an earlier answer describes a delivery that is no longer the last one.</summary>
    [Fact]
    public async Task ChatPage_ContextOnlyNote_ClearsOnTheNextMessage()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        factory.FakeAgentGateway.SetOnline(first.Id);
        factory.FakeAgentGateway.SetOnline(second.Id);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, "first plain message", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "reply-note", ct);
        Assert.Contains("reply-note", cut.Markup, StringComparison.Ordinal);

        await chat.PostAsync(room.Id, KnownIds.Human, $"@{first.Name} now I need you specifically", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "now I need you specifically", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>The note is never re-derived from scrollback: a Room loaded fresh shows nothing even when its history's last Message named no agent.</summary>
    [Fact]
    public async Task ChatPage_ContextOnlyNote_IsAbsentFromAPlainLoad()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        factory.FakeAgentGateway.SetOnline(first.Id);
        factory.FakeAgentGateway.SetOnline(second.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, "message from before this tab ever opened", ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        // FileChatStore does real (if fast) file I/O, so LoadRoomAsync's read of history posted before
        // this render ever happened genuinely completes after the first render rather than inside it -
        // polling here is waiting out that read, not any live event.
        await ChatPageTests.WaitForMarkupAsync(cut, "message from before this tab ever opened", ct);

        Assert.Contains("message from before this tab ever opened", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// Said before the click, not after: with the Room's last Message the Agent's own reply, Continue
    /// could never wake anybody, and ContinueWouldWakeNobody is computed from the Room's current state
    /// on every render - so the warning is already there on first load, with nothing clicked yet.
    /// </summary>
    [Fact]
    public async Task ChatPage_BudgetPrompt_WarnsBeforeTheClickWhenTheLastMessageIsTheAgentsOwn()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { AgentMessageBudget = 1, Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", null, ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, "a question", ct: ct);
        await chat.PostAsync(room.Id, agent.Id, "the agent's own reply", ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        // FileChatStore does real (if fast) file I/O, so LoadRoomAsync's read of the Room's history -
        // both Messages posted before this render ever happened - genuinely completes after the first
        // render rather than inside it, unlike the in-memory Team Directory lookups the rename tests
        // above rely on. Polling here is waiting out that same read, not the button click.
        await ChatPageTests.WaitForMarkupAsync(cut, "budget-prompt", ct);

        Assert.Contains("budget-prompt", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("budget-prompt-warning", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>Clicking Continue when the last Message is the Agent's own delivers it again to nobody, and the Room says so through the continue-note.</summary>
    [Fact]
    public async Task ChatPage_Continue_WhenTheLastMessageIsTheAgentsOwn_SaysNobodyWasWoken()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { AgentMessageBudget = 1, Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", null, ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);

        await chat.PostAsync(room.Id, KnownIds.Human, "a question", ct: ct);
        await chat.PostAsync(room.Id, agent.Id, "the agent's own reply", ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        // See the note on ChatPage_BudgetPrompt_WarnsBeforeTheClickWhenTheLastMessageIsTheAgentsOwn:
        // FileChatStore's history read completes after this first render, so the Continue button is
        // not there to click until it does.
        await ChatPageTests.WaitForMarkupAsync(cut, "budget-prompt", ct);

        await cut.InvokeAsync(() => ChatPageTests.FindButtonByText(cut, "Continue").ClickAsync());

        // ExtendBudgetAsync itself re-reads the Room's history through FileChatStore before it
        // re-delivers anything, so - like the initial load above - the click's own effect lands after
        // this method returns rather than inside it.
        await ChatPageTests.WaitForMarkupAsync(cut, "continue-note", ct);

        Assert.Contains("continue-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// Continue re-delivers the last Message on RoomEvents.MessageRedelivered, which RoomEvents' own doc
    /// says no Blazor component may subscribe to - a component that handled it would render the Message
    /// a second time. This proves Chat.razor obeys that rule: the reply's text still appears exactly once
    /// after Continue, not twice.
    /// </summary>
    [Fact]
    public async Task ChatPage_Continue_DoesNotRenderTheRedeliveredMessageTwice()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { AgentMessageBudget = 1, Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var agent = await directory.UpsertAgentUserAsync("echo", null, ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        factory.FakeAgentGateway.SetOnline(agent.Id);

        const string replyText = "the agent's own reply, once only";
        await chat.PostAsync(room.Id, KnownIds.Human, "a question", ct: ct);
        await chat.PostAsync(room.Id, agent.Id, replyText, ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        // See the note on ChatPage_BudgetPrompt_WarnsBeforeTheClickWhenTheLastMessageIsTheAgentsOwn:
        // FileChatStore's history read completes after this first render, so the Continue button is
        // not there to click until it does.
        await ChatPageTests.WaitForMarkupAsync(cut, "budget-prompt", ct);

        Assert.Equal(1, CssText.CountOccurrences(cut.Markup, replyText));

        await cut.InvokeAsync(() => ChatPageTests.FindButtonByText(cut, "Continue").ClickAsync());

        // ExtendBudgetAsync itself re-reads the Room's history through FileChatStore before it
        // re-delivers anything, so - like the initial load above - the click's own effect lands after
        // this method returns rather than inside it.
        await ChatPageTests.WaitForMarkupAsync(cut, "continue-note", ct);

        Assert.Equal(1, CssText.CountOccurrences(cut.Markup, replyText));
    }

    /// <summary>
    /// Reproduces the bug in the task brief: the Composer's own status line is Component state that
    /// Chat.razor renders with no <c>@@key</c>, so navigating between Rooms reuses the same instance.
    /// Before the fix, <c>Composer.razor</c> only ever cleared <c>infoText</c>/<c>errorText</c> at the
    /// top of <c>SendAsync</c> - never on a Room change - so a confirmation from one Room stayed on
    /// screen in the next. Renders <see cref="Composer"/> directly through <see cref="MudBunitContext"/>
    /// (the same split <c>AgentsPageTests</c> uses) and drives the Room switch the same way
    /// <c>InviteAgentTests</c> drives its own state reset: a bUnit
    /// <c>SetParametersAndRender</c> with a new <c>RoomId</c>, exactly what Chat.razor does when the
    /// user navigates from one Room's page to another's.
    /// </summary>
    [Fact]
    public async Task Composer_StatusLine_DoesNotFollowARoomSwitch()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);

        var alpha = await directory.UpsertAgentUserAsync("alpha", null, ct);
        var echo = await directory.UpsertAgentUserAsync("echo", null, ct);
        var gamma = await directory.UpsertAgentUserAsync("gamma", null, ct);
        Assert.NotNull(alpha);
        Assert.NotNull(echo);
        Assert.NotNull(gamma);

        var roomAlphaEcho = await chat.CreateRoomForAsync([alpha.Id, echo.Id], ct);
        var roomGamma = await chat.EnsureRoomForAsync(gamma, ct);

        await using MudBunitContext ctx = new();
        ctx.Services.AddSingleton(chat);

        // Composer now injects these for the # picker (Task 15.3) - needed even though this test
        // never opens it.
        ctx.Services.AddSingleton(factory.Services.GetRequiredService<TaskStore>());
        ctx.Services.AddSingleton(factory.Services.GetRequiredService<IOptions<TeamOptions>>());

        var cut = ctx.Render<Composer>(parameters => parameters.Add(p => p.RoomId, roomAlphaEcho.Id));

        // Same command the manual repro uses: inviting a real, uninvited agent into the current Room
        // produces the green confirmation line.
        await cut.InvokeAsync(() => cut.Instance.SendAsync("/invite @gamma"));

        Assert.Contains("composer-info", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("Invited gamma.", cut.Markup, StringComparison.Ordinal);

        // The switch itself: Chat.razor changes the same Composer instance's RoomId parameter, with
        // no @key forcing a fresh one.
        cut.Render(parameters => parameters.Add(p => p.RoomId, roomGamma.Id));

        Assert.DoesNotContain("composer-info", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Invited gamma.", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// The Room page hosts <see cref="ElicitationCard"/> for its own Room: a form waiting there is shown
    /// under its asker's name, which also proves the page passes the Room's real id and not the literal
    /// text a missing leading @ would pass.
    /// </summary>
    [Fact]
    public async Task ChatPage_ShowsTheRoomsWaitingForm()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", null, ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);
        ElicitationForm form = Agency.Huddle.Tests.Elicitation.ElicitationTestSupport.FormOf(Agency.Huddle.Tests.Elicitation.ElicitationTestSupport.TwoQuestionSchema, "Which database?");
        _ = factory.Services.GetRequiredService<ElicitationStore>().Add(room.Id, agent.Id, agent.Name, form);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        await ChatPageTests.WaitForMarkupAsync(cut, "elicitation-card-title", ct);

        Assert.Equal("echo is asking", cut.Find(".elicitation-card-title").TextContent.Trim());
        Assert.Equal("Which database?", cut.Find(".elicitation-card-message").TextContent.Trim());
    }

    /// <summary>
    /// The Room header's Members (C3) open each member's profile: the first four avatars are profile
    /// buttons and the rest are counted in one "+N" avatar. MudAvatarGroup's own Max is not used, because
    /// it hides an avatar by emptying it, which would leave an empty profile button.
    /// </summary>
    [Fact]
    public async Task ChatPage_Members_FirstFourOpenProfiles_RestCountedInPlusN()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        List<string> ids = [];
        foreach (string name in new[] { "ann", "bob", "cy", "dee", "eve", "fay" })
        {
            User? agent = await directory.UpsertAgentUserAsync(name, null, ct);
            Assert.NotNull(agent);
            ids.Add(agent.Id);
        }

        Room room = await chat.CreateRoomForAsync(ids, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        IElement group = cut.Find(".room-members .mud-avatar-group");
        Assert.Equal(
            ["Show ann's profile", "Show bob's profile", "Show cy's profile", "Show dee's profile"],
            group.QuerySelectorAll("button.profile-avatar-button").Select(static button => button.GetAttribute("aria-label")));
        IElement more = Assert.Single(group.QuerySelectorAll(".room-members-more"));
        Assert.Equal("+2", more.TextContent.Trim());
        Assert.Equal("2 more members", more.GetAttribute("aria-label"));
        Assert.Equal(5, group.Children.Length);
    }

    /// <summary>Four or fewer members draw no "+N" avatar, and every member opens a profile.</summary>
    [Fact]
    public async Task ChatPage_Members_FourOrFewer_HaveNoPlusN()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, _, _) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);

        IElement group = cut.Find(".room-members .mud-avatar-group");
        Assert.Equal(2, group.QuerySelectorAll("button.profile-avatar-button").Length);
        Assert.Empty(group.QuerySelectorAll(".room-members-more"));
    }

    /// <summary>Creates a Room of the Human plus two named Agents ("alpha" and "beta") - the shape most of the context-only note tests need.</summary>
    private static async Task<(Room Room, User First, User Second)> CreateGroupRoomAsync(
        ITeamDirectory directory, ChatService chat, CancellationToken ct)
    {
        var first = await directory.UpsertAgentUserAsync("alpha", null, ct);
        var second = await directory.UpsertAgentUserAsync("beta", null, ct);
        Assert.NotNull(first);
        Assert.NotNull(second);
        var room = await chat.CreateRoomForAsync([first.Id, second.Id], ct);
        return (room, first, second);
    }

    /// <summary>
    /// Polls <paramref name="cut"/>'s markup until it contains <paramref name="text"/>, the same idiom
    /// the rename tests already use to wait for an event-driven update to land.
    /// </summary>
    private static async Task WaitForMarkupAsync(IRenderedComponent<ContainerFragment> cut, string text, CancellationToken ct)
    {
        while (!cut.Markup.Contains(text, StringComparison.Ordinal))
        {
            await Task.Delay(20, ct);
        }
    }

    /// <summary>The first rendered button whose trimmed text equals <paramref name="text"/> - the same pattern <c>AgentProfileCardTests</c> uses to find a MudButton by its visible label.</summary>
    private static IElement FindButtonByText(IRenderedComponent<ContainerFragment> cut, string text) =>
        cut.FindAll("button").First(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));

    /// <summary>Archiving the Room being viewed moves the Human off it: while the client is connected the page navigates to the empty state, here "/" because no other Room remains.</summary>
    [Fact]
    public async Task ChatPage_TheViewedRoomIsArchived_WhenConnected_NavigatesAway()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        Microsoft.AspNetCore.Components.NavigationManager navigation = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        navigation.NavigateTo($"/rooms/{room.Id}");
        _ = ChatPageTests.RenderChatPage(ctx, room.Id);

        _ = await chat.SetRoomArchivedAsync(room.Id, archived: true, ct);

        while (!string.Equals(new Uri(navigation.Uri).AbsolutePath, "/", StringComparison.Ordinal))
        {
            await Task.Delay(20, ct);
        }

        Assert.Equal("/", new Uri(navigation.Uri).AbsolutePath);
    }

    /// <summary>
    /// The same archive after the client is gone (a closed or reloaded browser whose circuit is still retained) leaves the
    /// address alone: the Rooms event ran, but the navigation it would make is not issued, because the framework would fail
    /// and log it as two errors. Nothing signals that the handler has finished, so this lets it run for as long as the
    /// connected twin above needs several times over before checking; the twin is what proves the navigation does happen.
    /// </summary>
    [Fact]
    public async Task ChatPage_TheViewedRoomIsArchived_WhenTheClientIsGone_DoesNotNavigate()
    {
        using BehaviourBudget cts = new(TimeSpan.FromSeconds(60));
        var ct = cts.Token;

        await using var factory = new TeamWebApplicationFactory { Budget = cts };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        Microsoft.AspNetCore.Components.NavigationManager navigation = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        navigation.NavigateTo($"/rooms/{room.Id}");
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        ((FakeCircuitConnection)ctx.Services.GetRequiredService<ICircuitConnection>()).IsConnected = false;

        _ = await chat.SetRoomArchivedAsync(room.Id, archived: true, ct);
        for (int settle = 0; settle < 15; settle++)
        {
            await cut.InvokeAsync(static () => { });
            await Task.Delay(40, ct);
        }

        Assert.Equal($"/rooms/{room.Id}", new Uri(navigation.Uri).AbsolutePath);
    }

    /// <summary>ADR-0116: a Room of two has no join-in switch, because it answers every Message already.</summary>
    [Fact]
    public async Task Chat_RoomOfTwo_HasNoJoinInSwitch()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await using var factory = new TeamWebApplicationFactory();
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var agent = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        Assert.NotNull(agent);
        var room = await chat.EnsureRoomForAsync(agent, ct);

        using var client = factory.CreateClient();
        var html = await client.GetStringAsync($"/rooms/{room.Id}", ct);

        Assert.DoesNotContain("Let Agents join in", html, StringComparison.Ordinal);
    }

    /// <summary>ADR-0116: a group Room's switch starts off, and turning it on stores it and tells the Reply Gate.</summary>
    [Fact]
    public async Task Chat_GroupRoom_JoinInSwitchStartsOffAndStoresTheChoice()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await using var factory = new TeamWebApplicationFactory();
        var (directory, _, _) = ChatPageTests.Services(factory);
        var first = await directory.UpsertAgentUserAsync("echo", "test agent", ct);
        var second = await directory.UpsertAgentUserAsync("kai", "test agent", ct);
        Assert.NotNull(first);
        Assert.NotNull(second);
        var room = await directory.CreateRoomAsync("Plan", [KnownIds.Human, first.Id, second.Id], null, false, ct: ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        cut.WaitForElement(".room-join-in input", TimeSpan.FromSeconds(10));
        Assert.False(cut.Find(".room-join-in input").HasAttribute("checked"));

        await cut.InvokeAsync(() => cut.Find(".room-join-in input").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true }));

        cut.WaitForAssertion(() => Assert.True(cut.Find(".room-join-in input").HasAttribute("checked")), TimeSpan.FromSeconds(10));
        Assert.True((await directory.GetRoomAsync(room.Id, ct))?.JoinIn);
        Assert.True(factory.Services.GetRequiredService<RoomListeners>().IsJoinIn(room.Id));
    }

    /// <summary>ADR-0116: in a join-in Room every Agent hears an un-mentioned Message, so the Room must not say none was Mentioned.</summary>
    [Fact]
    public async Task Chat_JoinInRoom_UnmentionedMessageShowsNoQuietNote()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await using var factory = new TeamWebApplicationFactory();
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, second) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);
        factory.FakeAgentGateway.SetOnline(first.Id);
        factory.FakeAgentGateway.SetOnline(second.Id);
        await chat.SetRoomJoinInAsync(room.Id, on: true, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        await chat.PostAsync(room.Id, KnownIds.Human, "which flight home", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "which flight home", ct);

        Assert.DoesNotContain("reply-note", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>Flipping the join-in switch reloads the Room, and must not bring back a Budget prompt the Human chose to leave paused.</summary>
    [Fact]
    public async Task Chat_PausedRoomLeftPaused_StaysDismissedWhenTheJoinInSwitchFlips()
    {
        CancellationToken ct = Xunit.TestContext.Current.CancellationToken;
        await using var factory = new TeamWebApplicationFactory { AgentMessageBudget = 2 };
        var (directory, chat, _) = ChatPageTests.Services(factory);
        var (room, first, _) = await ChatPageTests.CreateGroupRoomAsync(directory, chat, ct);

        await using MudBunitContext ctx = ChatPageTests.NewContext(factory);
        var cut = ChatPageTests.RenderChatPage(ctx, room.Id);
        await chat.PostAsync(room.Id, first.Id, "reply one", ct: ct);
        await chat.PostAsync(room.Id, first.Id, "reply two", ct: ct);
        await ChatPageTests.WaitForMarkupAsync(cut, "budget-prompt", ct);
        await cut.InvokeAsync(() => cut.FindAll("button").Single(b => b.TextContent.Contains("Leave paused", StringComparison.Ordinal)).ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));

        await chat.SetRoomJoinInAsync(room.Id, on: true, ct);
        cut.WaitForAssertion(() => Assert.True(cut.Find(".room-join-in input").HasAttribute("checked")), TimeSpan.FromSeconds(10));

        Assert.DoesNotContain("budget-prompt", cut.Markup, StringComparison.Ordinal);
    }

    private static (ITeamDirectory Directory, ChatService Chat, Drafts Drafts) Services(TeamWebApplicationFactory factory)
    {
        return (
            factory.Services.GetRequiredService<ITeamDirectory>(),
            factory.Services.GetRequiredService<ChatService>(),
            factory.Services.GetRequiredService<Drafts>());
    }

    /// <summary>Registers this factory's real Room services into a fresh <see cref="MudBunitContext"/>, the same pattern <c>AgentsPageTests</c> uses for <c>Agents</c>.</summary>
    private static MudBunitContext NewContext(TeamWebApplicationFactory factory)
    {
        MudBunitContext ctx = UiTestHost.Create(services => services.CopyFrom(factory.Services, ServicePresets.Chat));

        // Chat.razor's MessageList child now injects ITaskReferenceResolver (Task 15.1) to link Task
        // ids - needed even though these tests never resolve one.
        ctx.Services.AddSingleton<ITaskReferenceResolver>(new FakeTaskReferenceResolver());

        // Chat.razor's MessageList child now injects ILibraryReferenceResolver (Task 9.4) to link
        // Library paths - needed even though these tests never resolve one.
        ctx.Services.AddSingleton<ILibraryReferenceResolver>(new FakeLibraryNoteResolver());

        // Chat.razor navigates through ServerNavigator when a Rooms event, not the Human, moves the Human off a Room.
        ctx.Services.AddFakeCircuitConnection();
        return ctx;
    }
    /// <summary>
    /// Renders the real <see cref="Chat"/> page for <paramref name="roomId"/>, with the popover
    /// provider <see cref="MudBunitContext.RenderWithPopovers"/> supplies so the Rename button's
    /// <c>MudTooltip</c> has somewhere to paint its content.
    /// </summary>
    private static IRenderedComponent<ContainerFragment> RenderChatPage(MudBunitContext ctx, string roomId) =>
        ctx.RenderWithPopovers(builder =>
        {
            builder.OpenComponent<Chat>(0);
            builder.AddAttribute(1, nameof(Chat.RoomId), roomId);
            builder.CloseComponent();
        });

    /// <summary>The <c>&lt;input&gt;</c> under the Rename control's <c>MudTextField</c>, found by its aria-label, since an inline title edit has no floating label.</summary>
    private static IElement FindRoomNameInput(IRenderedComponent<ContainerFragment> cut) =>
        cut.Find("input[aria-label=\"Room name\"]");
}
