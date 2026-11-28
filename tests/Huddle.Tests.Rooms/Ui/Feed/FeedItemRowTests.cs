using Agency.Huddle.App.Components.Feed;
using Agency.Huddle.App.Avatars;
using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Library;
using Agency.Huddle.App.Profile;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Tests.Library;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Agency.Huddle.Tests.Ui;

/// <summary>Renders <see cref="FeedItemRow"/>: the summary and status line of every §7 row, chips, the clamp, dimming, grouping, dismiss and avatar clicks (Feed spec §6.12, §7).</summary>
public sealed class FeedItemRowTests
{
    private static readonly DateTimeOffset Now = FeedTestData.Now;

    private static FeedItem Item(FeedSourceType? type, FeedPayload? payload, bool notify = false, DateTimeOffset? at = null, DateTimeOffset? resolved = null, FeedActor? actor = null, long id = 1) =>
        FeedTestData.Item(type, payload, notify, at, resolved, actor, id);

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private IRenderedComponent<FeedItemRow> Render(MudBunitContext ctx, IReadOnlyList<FeedItem> items, Action<FeedItem>? onDismiss = null) =>
        ctx.Render<FeedItemRow>(parameters =>
        {
            parameters.Add(row => row.Group, new FeedGroup(items));
            if (onDismiss is not null)
            {
                parameters.Add(row => row.OnDismiss, EventCallback.Factory.Create(this, onDismiss));
            }
        });

    /// <summary>Every source type of §7 reads as its summary, with the trailing context, and a Notification adds its status line.</summary>
    [Fact]
    public async Task Row_EachSpecRow_RendersSummaryAndStatusLine()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        string root = library.CreatePinnedRoot("Notes");
        _ = library.Resolve(root, "plan.md");
        FeedActor huddle = FeedActor.Huddle;
        (FeedItem Item, string Summary, string? Status)[] rows =
        [
            (Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-41", "Draft the pricing page", "Growth", null)), "GRO-41 Draft the pricing page · Nova created it · in Growth", null),
            (Item(FeedSourceType.TaskGateOn, new TaskGatePayload("GRO-1", "T", "Growth", null)), "GRO-1 T · Nova turned on Requires your acceptance · in Growth", null),
            (Item(FeedSourceType.TaskGateOn, new TaskGatePayload("GRO-1", "T", "Growth", "Publish")), "GRO-1 T · Nova set the Action \"Publish\" · in Growth", null),
            (Item(FeedSourceType.TaskNeedsYou, new TaskNeedsYouPayload("GRO-2", "T", "Growth", 3, 3), notify: true), "GRO-2 T · Nova stopped to wait for your approval · in Growth", "Asked 12:00 · proof 3/3 · waiting for you"),
            (Item(FeedSourceType.TaskAssignedToYou, new TaskAssignedPayload("GRO-3", "T", "Growth", null), notify: true), "GRO-3 T · Nova assigned it to you", "Asked 12:00 · waiting for you"),
            (Item(FeedSourceType.RequestAwaitsYou, new RequestAwaitsPayload("GRO-4", "T", "Growth", "Design", "request"), notify: true), "GRO-4 T · Nova finished the Request from Design: only you can confirm it", "Asked 12:00 · waiting for you"),
            (Item(FeedSourceType.GateDecisionDue, new GateDecisionPayload("GRO-5", "T", "Growth", "g1", "Needs a human", "Review", "Done"), notify: true), "GRO-5 T · Nova was stopped by a gate moving it to Done: Needs a human", "Asked 12:00 · only you can move it anyway"),
            (Item(FeedSourceType.RoomMention, new RoomWaitPayload("r1", "Backend", null), notify: true), "Backend · Nova mentioned you", "Asked 12:00 · waiting for you"),
            (Item(FeedSourceType.RoomQuestion, new RoomWaitPayload("r1", "Backend", null), notify: true), "Backend · Nova asked you a Question", "Asked 12:00 · waiting for you"),
            (Item(FeedSourceType.RoomForm, new RoomWaitPayload("r1", "Backend", null), notify: true), "Backend · Nova is waiting for you to fill in a Form", "Asked 12:00 · waiting for you"),
            (Item(FeedSourceType.RoomBudget, new RoomWaitPayload("r1", "Backend", null), notify: true, actor: huddle), "Backend · It reached its Budget", "Paused 12:00 · waiting for you to continue or wrap up"),
            (Item(FeedSourceType.RoomCreated, new RoomCreatedPayload("r1", "Backend", null, ["Nova", "Kai", "Vera"])), "Backend · Nova created it with 2 Agents", null),
            (Item(FeedSourceType.RoomJoined, new RoomJoinedPayload("r1", "Backend", null, "Kai")), "Backend · Kai joined", null),
            (Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null)), "Backend · Nova archived it", null),
            (Item(FeedSourceType.DocumentChanged, new DocumentChangedPayload(Path.Combine(root, "plan.md"), "Notes", "plan.md", "edited", "Reworded the intro")), "plan.md · Nova edited: Reworded the intro", null),
            (Item(FeedSourceType.TaskGateOn, new TaskGatePayload("GRO-1", "T", "Growth", null, "Sends a document outside the Team"), notify: true, actor: new FeedActor(FeedActorKind.Helper, "Needs Human (Helper)")), "GRO-1 T · Needs Human (Helper) turned on Requires your acceptance: Sends a document outside the Team · in Growth", "Asked 12:00 · you can turn it off on the Task"),
            (Item(FeedSourceType.HelperPaused, new HelperPausedPayload("NeedsHuman", "Needs Human", 50, 0), notify: true, actor: huddle), "Needs Human · Paused: its daily cap of 50 calls is reached. Agents' Tasks are not judged until you continue or the day ends", "Paused 12:00 · Continue is on the Helper's card"),
            (Item(FeedSourceType.HelperFailing, new HelperFailingPayload("NeedsHuman", "Needs Human", 3, "The adapter isn't signed in"), notify: true, actor: huddle), "Needs Human · Failed 3 times in a row: The adapter isn't signed in", "Since 12:00 · Tasks are not being judged"),
        ];

        foreach ((FeedItem item, string summary, string? status) in rows)
        {
            await using MudBunitContext ctx = FeedTestData.NewContext(library);
            IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [item]);

            Assert.Equal(summary, Words(cut.Find(".feed-row-summary").TextContent));
            if (status is null)
            {
                Assert.Empty(cut.FindAll(".feed-row-status"));
            }
            else
            {
                Assert.Equal(status, Words(cut.Find(".feed-row-status").TextContent));
            }
        }
    }

    /// <summary>An item this build cannot read says only "Something happened", with no actor and no status line.</summary>
    [Fact]
    public async Task Row_UnreadableItem_SaysSomethingHappened()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [Item(null, null)]);

        Assert.Equal("Something happened", Words(cut.Find(".feed-row-summary").TextContent));
        Assert.Empty(cut.FindAll(".feed-row-status"));
    }

    /// <summary>The Task chip opens the Task, the Room chip the Room and the Document chip the Library address of the file.</summary>
    [Fact]
    public async Task Chips_LinkToTheirOwnTargets()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        string root = library.CreatePinnedRoot("Notes");
        LibraryPath note = library.Resolve(root, "plan.md");
        FakeTaskReferenceResolver tasks = new();
        tasks.Add(new TaskReference(new TaskId("GRO", 41), "Draft the pricing page", false, TaskState.InProgress));
        await using MudBunitContext ctx = FeedTestData.NewContext(library, tasks);

        IRenderedComponent<FeedItemRow> task = this.Render(ctx, [Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-41", "Draft the pricing page", "Growth", null))]);
        IRenderedComponent<FeedItemRow> room = this.Render(ctx, [Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null))]);
        IRenderedComponent<FeedItemRow> document = this.Render(ctx, [Item(FeedSourceType.DocumentChanged, new DocumentChangedPayload(note.FullPath, "Notes", "plan.md", "edited", string.Empty))]);

        Assert.Equal("/tasks/item/GRO-41", task.Find(".feed-chip-task a").GetAttribute("href"));
        Assert.Equal("GRO-41", task.Find(".feed-chip-task .feed-chip-id").TextContent);
        Assert.NotEmpty(task.FindAll(".feed-chip-task .task-state-dot"));
        Assert.Equal("/rooms/r1", room.Find(".feed-chip-room a").GetAttribute("href"));
        Assert.Equal(LibraryLinkQuery.BuildPageUri(note), document.Find(".feed-chip-document a").GetAttribute("href"));
    }

    /// <summary>A spend cap row, which names no reference chip, opens the Feed's Needs you list (Feed spec §13.3).</summary>
    [Fact]
    public async Task SpendCapRow_OpensTheNeedsYouList()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        FeedItem cap = Item(FeedSourceType.SpendCapReached, new SpendCapReachedPayload("global", null, 5m, "Huddle has spent 5.00 USD."), notify: true, actor: FeedActor.Huddle) with { TargetKey = "global" };
        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [cap]);

        cut.Find(".feed-row").Click();

        Assert.Equal("feed?category=needs-you", navigation.ToBaseRelativePath(navigation.Uri));
    }

    /// <summary>The summary carries the three-line clamp class.</summary>
    [Fact]
    public async Task Summary_HasTheThreeLineClamp()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null))]);

        Assert.Contains("feed-clamp-3", cut.Find(".feed-row-summary").ClassList);
    }

    /// <summary>An unresolved Notification has the Accent dot and an Accent age; a resolved one is dimmed and shows the check.</summary>
    [Fact]
    public async Task Notification_ResolvedIsDimmedWithCheck_UnresolvedHasDot()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem open = Item(FeedSourceType.RoomMention, new RoomWaitPayload("r1", "Backend", null), notify: true);
        FeedItem done = open with { ResolvedAt = Now.AddMinutes(-1) };

        IRenderedComponent<FeedItemRow> openRow = this.Render(ctx, [open]);
        IRenderedComponent<FeedItemRow> doneRow = this.Render(ctx, [done]);

        Assert.Single(openRow.FindAll(".feed-row-status .feed-dot"));
        Assert.Empty(openRow.FindAll(".feed-row-status .feed-check"));
        Assert.Contains("feed-row-unresolved", openRow.Find(".feed-row-time").ClassList);
        Assert.DoesNotContain("feed-row-resolved", openRow.Find(".feed-row").ClassList);
        Assert.Single(doneRow.FindAll(".feed-row-status .feed-check"));
        Assert.Empty(doneRow.FindAll(".feed-row-status .feed-dot"));
        Assert.Contains("feed-row-resolved", doneRow.Find(".feed-row").ClassList);
        Assert.DoesNotContain("feed-row-unresolved", doneRow.Find(".feed-row-time").ClassList);
    }

    /// <summary>The age is compact, and its tooltip holds the full date.</summary>
    [Fact]
    public async Task Time_ShowsTheCompactAgeWithTheFullDateInItsTooltip()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null), at: Now.AddMinutes(-19))]);

        Assert.Equal("19m", cut.Find(".feed-row-time").TextContent.Trim());
        Assert.Equal("Tue, Oct 20, 2026 11:41", cut.Find(".feed-row-time").GetAttribute("title"));
    }

    /// <summary>Neighbouring items draw as one line with "and N more Tasks", and the button expands the group into its rows.</summary>
    [Fact]
    public async Task Group_MoreButtonExpandsIntoMemberRows()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem[] items =
        [
            Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-3", "C", "Growth", null), at: Now, id: 3),
            Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-2", "B", "Growth", null), at: Now.AddMinutes(-2), id: 2),
            Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-1", "A", "Growth", null), at: Now.AddMinutes(-4), id: 1),
        ];
        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, items);

        Assert.Single(cut.FindAll(".feed-row-summary"));
        Assert.Equal("and 2 more Tasks", cut.Find("button.feed-row-more").TextContent.Trim());

        await cut.InvokeAsync(() => cut.Find("button.feed-row-more").ClickAsync());

        Assert.Equal(3, cut.FindAll(".feed-row-summary").Count);
        Assert.Empty(cut.FindAll("button.feed-row-more"));
    }

    /// <summary>Room waits of one Team read as one sentence naming the Team and the count.</summary>
    [Fact]
    public async Task Group_RoomWaitsInOneTeam_ReadAsOneSentence()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem[] items =
        [
            Item(FeedSourceType.RoomBudget, new RoomWaitPayload("r3", "C", "Growth"), notify: true, actor: FeedActor.Huddle, id: 3),
            Item(FeedSourceType.RoomBudget, new RoomWaitPayload("r2", "B", "Growth"), notify: true, actor: FeedActor.Huddle, at: Now.AddMinutes(-1), id: 2),
            Item(FeedSourceType.RoomBudget, new RoomWaitPayload("r1", "A", "Growth"), notify: true, actor: FeedActor.Huddle, at: Now.AddMinutes(-2), id: 1),
        ];

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, items);

        Assert.Equal("In Growth, 3 Rooms stopped to wait for you", Words(cut.Find(".feed-row-summary").TextContent));
    }

    /// <summary>The dismiss x exists only on a Notification, only when a callback is given, and calls it with the item.</summary>
    [Fact]
    public async Task Dismiss_OnlyWhenCallbackSetAndNotification_CallsIt()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem notification = Item(FeedSourceType.RoomMention, new RoomWaitPayload("r1", "Backend", null), notify: true, id: 7);
        FeedItem activity = Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null), id: 8);
        List<FeedItem> dismissed = [];

        IRenderedComponent<FeedItemRow> without = this.Render(ctx, [notification]);
        IRenderedComponent<FeedItemRow> activityRow = this.Render(ctx, [activity], onDismiss: dismissed.Add);
        IRenderedComponent<FeedItemRow> with = this.Render(ctx, [notification], onDismiss: dismissed.Add);
        await with.InvokeAsync(() => with.Find("button.feed-row-dismiss").ClickAsync());

        Assert.Empty(without.FindAll("button.feed-row-dismiss"));
        Assert.Empty(activityRow.FindAll("button.feed-row-dismiss"));
        Assert.Contains("hover-reveal-row", with.Find(".feed-row").ClassList);
        Assert.Equal([notification], dismissed);
    }

    /// <summary>An Agent's avatar is the profile button that opens their profile; Huddle and the Human have no such button.</summary>
    [Fact]
    public void Avatar_AgentIsTheProfileButton_NotHuddleOrHuman()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem agent = Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null));
        FeedItem huddle = agent with { Actor = FeedActor.Huddle };
        FeedItem human = agent with { Actor = new FeedActor(FeedActorKind.Human, "Emre") };

        IRenderedComponent<FeedItemRow> agentRow = this.Render(ctx, [agent]);
        IRenderedComponent<FeedItemRow> huddleRow = this.Render(ctx, [huddle]);
        IRenderedComponent<FeedItemRow> humanRow = this.Render(ctx, [human]);

        Assert.Equal("Show Nova's profile", agentRow.Find(".feed-row-avatar button.profile-avatar-button").GetAttribute("aria-label"));
        Assert.Empty(huddleRow.FindAll("button.profile-avatar-button"));
        Assert.Empty(humanRow.FindAll("button.profile-avatar-button"));
        Assert.Equal("Backend · You archived it", Words(humanRow.Find(".feed-row-summary").TextContent));
    }

    private static FeedItem RoomItem(FeedActor actor) =>
        FeedTestData.Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null), actor: actor);

    /// <summary>The Human's row avatar is monogrammed from the Human's Name, not from the word "You" the row's text uses.</summary>
    [Fact]
    public void Avatar_HumanActor_MonogramsTheHumansName()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        ctx.Services.AddSingleton<IHumanIdentity>(new AliasedHumanIdentity("Emre"));

        IRenderedComponent<FeedItemRow> row = this.Render(ctx, [RoomItem(new FeedActor(FeedActorKind.Human, "You"))]);

        Assert.Equal("EM", row.Find(".feed-row-avatar .mud-avatar").TextContent.Trim());
        Assert.Empty(row.FindAll("button.profile-avatar-button"));
        Assert.Equal("Backend · You archived it", Words(row.Find(".feed-row-summary").TextContent));
    }

    /// <summary>The Human's row avatar is the face the Human chose, stored under the Human's Name (the 24px row draws a label, never a picture).</summary>
    [Fact]
    public void Avatar_HumanActorWithChosenAvatar_DrawsIt()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        ctx.Services.AddSingleton<IHumanIdentity>(new AliasedHumanIdentity("Emre"));
        ctx.Services.GetRequiredService<AvatarStore>().Save("Emre", new Avatar(Label: "ME", Image: null, Background: null));

        IRenderedComponent<FeedItemRow> row = this.Render(ctx, [RoomItem(new FeedActor(FeedActorKind.Human, "You"))]);

        Assert.Equal("ME", row.Find(".feed-row-avatar .mud-avatar").TextContent.Trim());
    }

    /// <summary>An Agent's row avatar is the label the Agent chose, and it stays the profile button. The 24px row never draws a picture, so a label is what a row can show.</summary>
    [Fact]
    public void Avatar_AgentWithChosenAvatar_DrawsIt()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        ctx.Services.GetRequiredService<AvatarStore>().Save("Nova", new Avatar(Label: "NV", Image: null, Background: null));

        IRenderedComponent<FeedItemRow> row = this.Render(ctx, [RoomItem(new FeedActor(FeedActorKind.Agent, "Nova"))]);

        Assert.Equal("NV", row.Find(".feed-row-avatar button.profile-avatar-button .mud-avatar").TextContent.Trim());
    }

    /// <summary>A goldfish actor wears the Agent's own stored avatar: the stamp is display, not identity.</summary>
    [Fact]
    public void Avatar_GoldfishActor_DrawsTheAgentsOwnAvatar()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        ctx.Services.GetRequiredService<AvatarStore>().Save("Nova", new Avatar(Label: "NV", Image: null, Background: null));

        IRenderedComponent<FeedItemRow> row = this.Render(ctx, [RoomItem(new FeedActor(FeedActorKind.Agent, "Nova · goldfish"))]);

        Assert.Equal("NV", row.Find(".feed-row-avatar .mud-avatar").TextContent.Trim());
    }

    /// <summary>A group of two says "and 1 more Task", with the noun in the singular.</summary>
    [Fact]
    public void Group_OfTwo_SaysAndOneMoreTask()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem[] items =
        [
            Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-2", "B", "Growth", null), at: Now, id: 2),
            Item(FeedSourceType.TaskCreated, new TaskCreatedPayload("GRO-1", "A", "Growth", null), at: Now.AddMinutes(-2), id: 1),
        ];

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, items);

        Assert.Equal("and 1 more Task", cut.Find("button.feed-row-more").TextContent.Trim());
    }

    /// <summary>A followed Task's change row reads title, then the sentence, then the Team, and the actor's Name appears once.</summary>
    [Fact]
    public void Row_TaskChangedWithSentence_SentenceComesBeforeTheTeam()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem item = Item(FeedSourceType.TaskChanged, new TaskChangedPayload("GRO-1", "Pay the invoice", "Growth", "tags: +onboarding", "added the tag onboarding"), at: Now);

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [item]);

        string text = Words(cut.Find(".feed-row-summary").TextContent);
        Assert.Equal("GRO-1 Pay the invoice · Nova added the tag onboarding · in Growth", text);
        Assert.Equal(1, text.Split("Nova").Length - 1);
    }

    /// <summary>A followed Task's comment row reads title, then the actor's Name and the first line, then the Team, and the Name appears once.</summary>
    [Fact]
    public void Row_TaskCommented_CommentLineComesBeforeTheTeam()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem item = Item(FeedSourceType.TaskCommented, new TaskCommentedPayload("GRO-1", "Pay the invoice", "Growth", "Invoice of Nov 20"), at: Now);

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [item]);

        string text = Words(cut.Find(".feed-row-summary").TextContent);
        Assert.Equal("GRO-1 Pay the invoice · Nova commented: Invoice of Nov 20 · in Growth", text);
        Assert.Equal(1, text.Split("Nova").Length - 1);
    }

    /// <summary>A followed note's row reads the document, then the actor's Name, verb and summary, and the Name appears once.</summary>
    [Fact]
    public void Row_NoteChanged_DocumentThenNameVerbSummary()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem item = Item(FeedSourceType.NoteChanged, new NoteChangedPayload("C:/lib/a.md", "lib", "Platform/API v2/Rate-Limiting.md", "edited", "Documented the burst size", []), at: Now);

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [item]);

        string text = Words(cut.Find(".feed-row-summary").TextContent);
        Assert.Equal("Platform/API v2/Rate-Limiting.md · Nova edited: Documented the burst size", text);
        Assert.Equal(1, text.Split("Nova").Length - 1);
    }

    /// <summary>A change row stored before the sentence existed still reads with its terse line.</summary>
    [Fact]
    public void Row_TaskChangedWithoutSentence_ReadsTheTerseLine()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        using MudBunitContext ctx = FeedTestData.NewContext(library);
        FeedItem item = Item(FeedSourceType.TaskChanged, new TaskChangedPayload("GRO-1", "Pay the invoice", "Growth", "tags: +onboarding"), at: Now);

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [item]);

        Assert.Equal("GRO-1 Pay the invoice · Nova changed it: tags: +onboarding · in Growth", Words(cut.Find(".feed-row-summary").TextContent));
    }

    /// <summary>Clicking the row outside a chip opens the item's target.</summary>
    [Fact]
    public async Task RowClick_OpensTheItemsTarget()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);
        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [Item(FeedSourceType.RoomArchived, new RoomArchivedPayload("r1", "Backend", null))]);

        await cut.InvokeAsync(() => cut.Find(".feed-row-time").ClickAsync());

        Assert.Equal("http://localhost/rooms/r1", ctx.Services.GetRequiredService<NavigationManager>().Uri);
    }

    /// <summary>A Helper's row wears the Helper mark instead of an Agent's avatar, its chip links to the Helper's card, and the row opens it.</summary>
    [Fact]
    public async Task Row_HelperItem_DrawsTheMarkAndOpensTheHelperCard()
    {
        using LibraryFileServiceFixture library = LibraryFileServiceFixture.Build();
        await using MudBunitContext ctx = FeedTestData.NewContext(library);
        NavigationManager navigation = ctx.Services.GetRequiredService<NavigationManager>();
        FeedItem failing = Item(FeedSourceType.HelperFailing, new HelperFailingPayload("NeedsHuman", "Needs Human", 3, "x"), notify: true, actor: new FeedActor(FeedActorKind.Helper, "Needs Human (Helper)"));

        IRenderedComponent<FeedItemRow> cut = this.Render(ctx, [failing]);

        Assert.Empty(cut.FindAll(".mud-avatar"));
        Assert.NotNull(cut.Find(".feed-row-mark .mud-icon-root"));
        Assert.Equal("/settings/helpers#helper-NeedsHuman", cut.Find(".feed-chip-helper a").GetAttribute("href"));

        cut.Find(".feed-row").Click();

        Assert.Equal("settings/helpers#helper-NeedsHuman", navigation.ToBaseRelativePath(navigation.Uri));
    }
}
