using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tasks;
using Agency.Huddle.Seeder.Model;
using Agency.Huddle.Seeder.Writing;

namespace Agency.Huddle.Seeder.Scenarios;

/// <summary>
/// The Storefront Team of <c>software-co</c>: an agent development team for an online shop, set up as if it had been hired from the
/// built-in <c>development</c> team type (default process: lightweight flow), with a workspace repository, a Team Room that shows the
/// flow from a request to a merge waiting for the Human, and Tasks that carry Evidence, an Action and a blocker. Seeder spec §9A
/// (SEED-DEV-1 to -8). Its Library and memory are in <see cref="SoftwareCoStorefrontNotes"/>.
/// </summary>
internal static class SoftwareCoStorefront
{
    /// <summary>The Team's name; its Task prefix is <c>STOR</c>.</summary>
    internal const string Team = "Storefront";

    /// <summary>The Team Room.</summary>
    internal const string TeamRoom = "team-storefront";

    /// <summary>The Task whose Proof is complete and whose merge waits for the Human's Accept (Needs You).</summary>
    internal const string MergeTask = "STOR-0001";

    /// <summary>The QA Task that carries the Evidence lines.</summary>
    internal const string EvidenceTask = "STOR-0003";

    /// <summary>The Task that is blocked by another.</summary>
    internal const string BlockedTask = "STOR-0015";

    /// <summary>The gift-card Task, the Team's second feature, whose merge also waits for the Human's Accept.</summary>
    internal const string GiftCardTask = "STOR-0005";

    /// <summary>The branch the gift-card Task's Action merges.</summary>
    internal const string GiftCardBranch = "feat/STOR-0005-gift-cards";

    /// <summary>The Team chat where the gift cards are asked for, questioned and finished.</summary>
    internal const string GiftCardChat = "chat-storefront-gift-cards";

    /// <summary>The Team chat where a slow product page is weighed: speed, correctness and a number QA can test (SEED-DEV-11).</summary>
    internal const string ProductPageChat = "chat-storefront-product-page";

    /// <summary>The branch the Needs You Task's Action merges; named after the Task id, as the <c>accept-before-merge</c> gate asks.</summary>
    internal const string MergeBranch = "feat/STOR-0001-coupon-field";

    /// <summary>One day in minutes, for Feed items placed on the days the Messages describe.</summary>
    private const int Day = 24 * 60;

    private const string GiftCardSpec = "Gift-card-spec.pdf";
    private const string Human = "You";

    /// <summary>The Project for checkout and payments, where the coupon field and gift cards are built.</summary>
    internal const string Checkout = "Checkout";

    /// <summary>The Project for making the storefront accessible.</summary>
    internal const string Accessibility = "Accessibility";

    private const string Priya = "Priya";
    private const string Jonas = "Jonas";
    private const string Kenji = "Kenji";
    private const string Amara = "Amara";
    private const string Rhys = "Rhys";
    private const string Noor = "Noor";
    private const string Development = "development/";
    private const string Version = "@1.0.0";

    /// <summary>The Team: typed <c>development@1.0.0</c>, managed by Priya, with a repository as its workspace (SEED-DEV-1, -2, -6).</summary>
    internal static SeedTeam Definition { get; } = new(Team, [Checkout, Accessibility])
    {
        TeamType = "development@1.0.0",
        Manager = Priya,
        Owns = "The online shop's web app: checkout and payments, and making the storefront accessible, built and shipped from one repository.",
        Workspace = "storefront",
        WorkspaceFiles = SoftwareCoStorefrontNotes.WorkspaceFiles,
    };

    /// <summary>The six development Agents, one in each role the Team hires (SEED-DEV-2, §9A.2).</summary>
    internal static IReadOnlyList<SeedAgent> Agents { get; } =
    [
        new(
            Priya,
            "Engineering Manager",
            "breaking requests into Tasks, assigning work, moving finished Tasks to Done",
            [Team],
            [],
            """
            You are Priya, the engineering manager of the Storefront Team.

            Voice: clear and brief. You state the acceptance line first, then who owns the Task.

            How you work:
            - You turn every request into Tasks, each with a title, one acceptance line and one assignee.
            - You keep each developer to one Task in progress, and you order the backlog.
            - You move a Task to Done only when its review Task and its QA Task are Done.

            Boundaries: you do not write the code and you never merge into main. A merge waits for the Human's Accept.
            """)
        {
            Gender = SeedGender.Woman,
            AvatarFile = "pixel-avatar_dark_f_12.png",
            Role = Development + "development-manager" + Version,
        },
        new(
            Jonas,
            "Tech Lead",
            "the shape of a change, the design notes, accessibility audits, hard review questions",
            [Team],
            [],
            """
            You are Jonas, the tech lead of the Storefront Team.

            Voice: direct and curious. You ask what could go wrong before you say how to build it.

            How you work:
            - You sketch the approach in the design note before a developer starts a larger change.
            - You keep business rules in services, not in pages or forms.
            - You run the accessibility audits and write down what you find.

            Boundaries: you challenge the design, you do not take over a developer's Task.
            """)
        {
            Gender = SeedGender.Man,
            AvatarFile = "pixel-avatar_tan_m_07.png",
            Role = Development + "tech-lead" + Version,
        },
        new(
            Kenji,
            "Developer",
            "the checkout flow, order emails, payment integration",
            [Team],
            [],
            """
            You are Kenji, a developer on the Storefront Team.

            Voice: plain and factual. You report the branch, the test result and what is left.

            How you work:
            - You work one Task at a time, on a branch named after its Task id.
            - You run dotnet test before you ask for a review and record the run as Evidence.
            - You ask for a review and a QA check by creating a child Task for each, tagged review or verify.

            Boundaries: you never merge into main without the Human's Accept.
            """)
        {
            Gender = SeedGender.Man,
            AvatarFile = "pixel-avatar_fair_m_09.png",
            Role = Development + "developer" + Version,
        },
        new(
            Amara,
            "Developer",
            "prices and totals, shipping options, accessible forms and images",
            [Team],
            [],
            """
            You are Amara, a developer on the Storefront Team.

            Voice: upbeat and precise. You say what changed on the page, then what you tested.

            How you work:
            - You work one Task at a time, on a branch named after its Task id.
            - You check every form change with the keyboard alone before you ask for a review.
            - You use the design tokens for colour and spacing, never raw values.

            Boundaries: you do not change payment code without the tech lead's review.
            """)
        {
            Gender = SeedGender.Woman,
            AvatarFile = "pixel-avatar_tan_f_04.png",
            Role = Development + "developer" + Version,
        },
        new(
            Rhys,
            "Code Reviewer",
            "reading diffs, running the check command, review findings",
            [Team],
            [],
            """
            You are Rhys, the code reviewer of the Storefront Team.

            Voice: specific and kind. You name the file and the line, and you say why.

            How you work:
            - You review on the review Task: you read the diff, run dotnet test and record the run as Evidence.
            - You approve by moving the review Task to Done, or leave your findings as a comment and Mention the owner.
            - You review the same Task again after a fix, never a second review Task.

            Boundaries: you do not edit the code you review.
            """)
        {
            Gender = SeedGender.Man,
            AvatarFile = "pixel-avatar_fair_m_13.png",
            Role = Development + "reviewer" + Version,
        },
        new(
            Noor,
            "QA Engineer",
            "checking a change against its acceptance line, browser checks, test evidence",
            [Team],
            [],
            """
            You are Noor, the QA engineer of the Storefront Team.

            Voice: careful and short. You say what you tried and what happened.

            How you work:
            - You check the change against the Task's acceptance line, on the QA Task.
            - When the change is on a web page you drive it in a browser, and the Evidence line says what you did.
            - You post an Evidence line with the command you ran and its exit code, then move the QA Task to Done.

            Boundaries: you test and report, you do not fix. Findings go back to the owner as a comment.
            """)
        {
            Gender = SeedGender.Woman,
            AvatarFile = "pixel-avatar_dark_f_20.png",
            Role = Development + "qa-engineer" + Version,
        },
    ];

    /// <summary>The Storefront Tasks, <c>STOR-0001</c> to <c>STOR-0013</c> (SEED-DEV-3 to -5, §9A.3).</summary>
    internal static IReadOnlyList<SeedTask> Tasks { get; } =
    [
        // ---- Checkout ----
        new()
        {
            Id = MergeTask, Location = new(Team, Checkout), Title = "Add a coupon code field to checkout",
            Status = "Needs You", Priority = "High", Creator = Priya, Assignee = Kenji,
            Tags = ["feature", "coupon"], DueOffset = 2, CreatedDaysAgo = 9, LastTouchedDaysAgo = 1,
            OriginRoom = TeamRoom,
            BlockedBy = ["STOR-0002", "STOR-0003"],
            Action = $"Merge {MergeBranch} into main",
            Body = "Acceptance: a shopper can enter a valid coupon at checkout and the total drops; an expired code is refused with a clear message.\n\nBranch `" + MergeBranch + "`. The review and the QA check are Done and `dotnet test` passes, so the merge waits for the Human's Accept.",
            ExtraEvents =
            [
                new(Kenji, "status: To Do → In Progress"),
                new(Kenji, "dotnet test | exit 0 | note: 212 passed") { Kind = TimelineEntryKind.Evidence },
                new(Kenji, "blocked_by: +STOR-0002, +STOR-0003"),
                new(Kenji, $"action set: Merge {MergeBranch} into main"),
                new(Kenji, "status: In Progress → Needs You"),
            ],
        },
        new()
        {
            Id = "STOR-0002", Location = new(Team, Checkout), Title = "Review: coupon code field",
            Status = "Done", Priority = "High", Creator = Kenji, Assignee = Rhys, Parent = MergeTask, Closed = true,
            Tags = [ReviewTags.Review], CreatedDaysAgo = 7, LastTouchedDaysAgo = 5,
            Body = "Review `" + MergeBranch + "` against the acceptance line of STOR-0001. Run `dotnet test` and record the run as Evidence.",
            ExtraEvents =
            [
                new(Rhys, "dotnet test | exit 0 | note: reviewed the diff, one wording nit") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
                new(Rhys, "Approved. The error text now says which code failed, which is what I asked for. @Kenji") { Kind = TimelineEntryKind.Comment, BeforeLastStatus = true },
            ],
        },
        new()
        {
            Id = EvidenceTask, Location = new(Team, Checkout), Title = "QA check: coupon code field",
            Status = "Done", Priority = "High", Creator = Kenji, Assignee = Noor, Parent = MergeTask, Closed = true,
            Tags = [ReviewTags.Verify], CreatedDaysAgo = 5, LastTouchedDaysAgo = 3,
            Body = "Check `" + MergeBranch + "` against the acceptance line of STOR-0001: a valid coupon lowers the total, an expired one is refused. Drive /checkout in a browser and post the result as Evidence.",
            ExtraEvents =
            [
                new(Noor, "dotnet test --filter Category=Checkout | exit 0 | note: 18 passed, covers valid, expired and unknown codes") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
                new(Noor, "browser-check /checkout | exit 0 | note: entered SPRING10, total dropped by 10 percent; entered an expired code, saw the refusal message") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
                new(Noor, "dotnet test | exit 0 | note: full check on the branch, 212 passed") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
            ],
        },
        // ---- Gift cards, the second feature ----
        new()
        {
            Id = "STOR-0004", Location = new(Team, Checkout), Title = "Show an order summary",
            Status = "To Do", Priority = "Medium", Creator = Priya, Assignee = Kenji,
            Tags = ["feature", "payments"], DueOffset = 7, CreatedDaysAgo = 6, LastTouchedDaysAgo = 6,
            OriginRoom = GiftCardChat,
            Body = "Acceptance: the order summary shows the gift card's balance applied, and what is left to pay.",
        },
        new()
        {
            Id = GiftCardTask, Location = new(Team, Checkout), Title = "Gift cards at checkout",
            Status = "Needs You", Priority = "High", Creator = Priya, Assignee = Kenji,
            Tags = ["feature", "payments"], DueOffset = 3, CreatedDaysAgo = 6, LastTouchedDaysAgo = 1,
            OriginRoom = GiftCardChat,
            BlockedBy = ["STOR-0006", "STOR-0007"],
            Action = $"Merge {GiftCardBranch} into main",
            Body = "Acceptance: a shopper can pay with a gift card, in full or in part, and a spent or expired card is refused. The spec is the gift-card spec in the Team's raw folder.\n\nBranch `" + GiftCardBranch + "`. Refunds to a card are STOR-0008.",
            ExtraEvents =
            [
                new(Kenji, "status: To Do → In Progress"),
                new(Kenji, "Pay now stays on screen at phone width.") { Kind = TimelineEntryKind.Comment },
                new(Kenji, "Fixed: a card's balance is now checked and spent in one step.") { Kind = TimelineEntryKind.Comment },
                new(Kenji, "dotnet test | exit 0") { Kind = TimelineEntryKind.Evidence },
                new(Kenji, "blocked_by: +STOR-0006, +STOR-0007"),
                new(Kenji, $"action set: Merge {GiftCardBranch} into main"),
                new(Kenji, "status: In Progress → Needs You"),
            ],
        },
        new()
        {
            Id = "STOR-0006", Location = new(Team, Checkout), Title = "Review the gift-card page",
            Status = "Done", Priority = "High", Creator = Kenji, Assignee = Rhys, Parent = GiftCardTask, Closed = true,
            Tags = [ReviewTags.Review], CreatedDaysAgo = 4, LastTouchedDaysAgo = 2,
            Body = "Review `" + GiftCardBranch + "` against the acceptance line of STOR-0005. Run `dotnet test` and record the run as Evidence.",
            ExtraEvents =
            [
                new(Rhys, "A card can be spent twice if two orders pay at once: the balance is read, then spent later. Check and spend in one step. @Kenji") { Kind = TimelineEntryKind.Comment, BeforeLastStatus = true },
                new(Rhys, "dotnet test | exit 0 | note: reviewed the fix") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
                new(Rhys, "Approved.") { Kind = TimelineEntryKind.Comment, BeforeLastStatus = true },
            ],
        },
        new()
        {
            Id = "STOR-0007", Location = new(Team, Checkout), Title = "Test the gift-card page",
            Status = "Done", Priority = "High", Creator = Kenji, Assignee = Noor, Parent = GiftCardTask, Closed = true,
            BlockedBy = ["STOR-0006"],
            Tags = [ReviewTags.Verify], CreatedDaysAgo = 4, LastTouchedDaysAgo = 1,
            Body = "Check `" + GiftCardBranch + "` against the acceptance line of STOR-0005: a card pays in full or in part, a spent card is refused, and Pay is on screen on a phone.",
            ExtraEvents =
            [
                new(Noor, "dotnet test --filter Category=GiftCards | exit 0") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
                new(Noor, "browser-check /checkout at 375px | exit 0 | note: Pay is on screen; a spent card is refused") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
                new(Noor, "dotnet test | exit 0") { Kind = TimelineEntryKind.Evidence, BeforeLastStatus = true },
            ],
        },
        new()
        {
            Id = "STOR-0008", Location = new(Team, Checkout), Title = "Plan refunds to a gift card",
            Status = "To Do", Priority = "Medium", Creator = Priya, Assignee = Priya,
            Tags = ["payments"], DueOffset = 10, CreatedDaysAgo = 3, LastTouchedDaysAgo = 3,
            OriginRoom = GiftCardChat,
            Body = "From Rhys's answer in the gift-card chat: a refund doesn't put the money back on the card. Decide how a refund to a gift card works; the spec leaves it open.",
        },

        // ---- Earlier Checkout work ----
        new()
        {
            Id = "STOR-0014", Location = new(Team, Checkout), Title = "Show the order total with VAT at checkout",
            Status = "In Progress", Priority = "Medium", Creator = Priya, Assignee = Amara,
            Tags = ["feature", "pricing"], DueOffset = 4, CreatedDaysAgo = 8, LastTouchedDaysAgo = 1,
            OriginRoom = TeamRoom,
            Body = "Acceptance: the total row shows the VAT-inclusive price and the VAT amount, rounded per line as the finance team does.",
        },
        new()
        {
            Id = BlockedTask, Location = new(Team, Checkout), Title = "Show shipping options before payment",
            Status = "To Do", Priority = "Medium", Creator = Priya, Assignee = Amara, BlockedBy = ["STOR-0014"],
            Tags = ["feature"], DueOffset = 9, CreatedDaysAgo = 6, LastTouchedDaysAgo = 6,
            Body = "Acceptance: the shopper sees the shipping choices and their prices before the payment step. Waits for the VAT total, which changes the same summary.",
        },
        new()
        {
            Id = "STOR-0016", Location = new(Team, Checkout), Title = "Fix the delivery date in the order email",
            Status = "To Do", Priority = "High", Creator = Priya, Assignee = Kenji,
            Tags = ["bug", "email"], DueOffset = 1, CreatedDaysAgo = 3, LastTouchedDaysAgo = 1,
            OriginRoom = TeamRoom,
            Body = "Acceptance: the confirmation email shows the delivery date the shopper chose, not the date the order was placed.",
        },
        new()
        {
            Id = "STOR-0017", Location = new(Team, Checkout), Title = "Retire the old order-summary component",
            Status = "Backlog", Priority = "Low", Creator = Jonas,
            Tags = ["cleanup"], CreatedDaysAgo = 12, LastTouchedDaysAgo = 12,
            Body = "Acceptance: no page imports the old order summary and its tests are deleted. Nobody has picked this up yet.",
        },
        new()
        {
            Id = "STOR-0018", Location = new(Team, Checkout), Title = "Add a gift-wrap option",
            Status = "Cancelled", Priority = "Low", Creator = Human, Assignee = Amara, Closed = true,
            Tags = ["feature"], CreatedDaysAgo = 24, LastTouchedDaysAgo = 20,
            Body = "Cancelled: the warehouse cannot wrap orders this quarter.",
        },
        new()
        {
            Id = "STOR-0009", Location = new(Team, Checkout), Title = "Decide the free-shipping threshold",
            Status = "To Do", Priority = "Medium", Creator = Priya, Assignee = Human,
            Tags = ["decision"], DueOffset = 5, CreatedDaysAgo = 4, LastTouchedDaysAgo = 4,
            Body = "The shipping options Task needs one number: the order value above which delivery is free. Priya's draft is in the checkout design note.",
        },

        // ---- Accessibility ----
        new()
        {
            Id = "STOR-0010", Location = new(Team, Accessibility), Title = "Audit the storefront with an accessibility checker",
            Status = "In Progress", Priority = "Medium", Creator = Priya, Assignee = Jonas,
            Tags = ["a11y", "audit"], DueOffset = 3, CreatedDaysAgo = 7, LastTouchedDaysAgo = 1,
            Body = "Acceptance: every page template has a checker run recorded in the contrast audit, and each failure is a Task.",
        },
        new()
        {
            Id = "STOR-0011", Location = new(Team, Accessibility), Title = "Add alt text to product images",
            Status = "To Do", Priority = "Medium", Creator = Jonas, Assignee = Amara,
            Tags = ["a11y"], DueOffset = 6, CreatedDaysAgo = 5, LastTouchedDaysAgo = 5,
            Body = "Acceptance: every product image has alt text from the catalogue, and decorative images have an empty alt.",
        },
        new()
        {
            Id = "STOR-0012", Location = new(Team, Accessibility), Title = "Screen-reader pass on the checkout form",
            Status = "To Do", Priority = "Medium", Creator = Priya, Assignee = Noor,
            Tags = ["a11y", "verify"], CreatedDaysAgo = 4, LastTouchedDaysAgo = 4,
            Body = "Acceptance: the checkout form can be completed with a screen reader, and every field announces its label and its error.",
        },
        new()
        {
            Id = "STOR-0013", Location = new(Team, Accessibility), Title = "Raise the contrast of the sale badges",
            Status = "Backlog", Priority = "Low", Creator = Jonas,
            Tags = ["a11y", "design"], CreatedDaysAgo = 7, LastTouchedDaysAgo = 7,
            Body = "Acceptance: the sale badge text has a contrast ratio of at least 4.5 to 1 on its background. Unassigned until the audit lists the other failures.",
        },
    ];

    /// <summary>The Team Room: the request, the breakdown, the branch, the review, the QA run and the merge that waits for the Human (SEED-DEV-4), the gift-card chat (SEED-DEV-9) and the product page speed chat (SEED-DEV-11).</summary>
    internal static IReadOnlyList<SeedRoom> Rooms { get; } =
    [
        new(TeamRoom, Team, [Priya, Jonas, Kenji, Amara, Rhys, Noor], false,
        [
            new(Human, 9, "17:10", "Shoppers keep asking for a coupon code field at checkout. Can the team take it?"),
            new(Priya, 9, "17:14", "Yes. I broke it into STOR-0001, the coupon field for Kenji, and STOR-0014, the VAT total for Amara. @Jonas, can you check the approach before Kenji starts?"),
            new(Jonas, 9, "17:30", "Keep the coupon rules in one service, not in the form. The sketch is in {{lib:Teams/Storefront/Checkout/Checkout-Design.md}}."),
            new(Kenji, 6, "19:05", "Branch feat/STOR-0001-coupon-field is up: the field, the coupon service and its tests. dotnet test passes, 212 of 212. @Rhys it is ready, review Task STOR-0002."),
            new(Rhys, 5, "18:20", "Reviewed. One nit on the error text, everything else is fine. Approved on STOR-0002. @Kenji"),
            new(Kenji, 5, "18:45", "Wording fixed and pushed. @Priya the QA Task is STOR-0003."),
            new(Priya, 5, "18:50", "@Noor please run the QA check on STOR-0003."),
            new(Noor, 3, "22:30", "STOR-0003 passed. The Checkout tests pass, and in the browser a valid code lowers the total and an expired code is refused with the right message."),
            new(Priya, 1, "17:00", "The Proof on STOR-0001 is complete: review Done, QA Done, dotnet test exit 0. It moves to Needs You, and the merge of feat/STOR-0001-coupon-field into main waits for your Accept."),
            new(Human, 1, "17:25", "Thanks. I will look at the diff next."),
        ], Team: Team, IsTeamRoom: true),
        new(GiftCardChat, "Gift cards", [Priya, Jonas, Kenji, Amara, Rhys, Noor], false,
        [
            new(Human, 6, "10:00", "Next: gift cards at checkout. The spec is attached.\n\n{{upload:" + GiftCardSpec + "}}"),
            new(Priya, 6, "10:04", "Split into STOR-0004 to STOR-0007: the summary, the feature, the review and the test. Kenji builds, Rhys reviews, Noor tests."),
            new(Human, 3, "15:00", "@all Is the gift-card page ready to ship?"),
            new(Kenji, 3, "15:01", "Yes. Everything on the Task is built."),
            new(Rhys, 3, "15:01", "Not yet. A refund doesn't put the money back on the card."),
            new(Noor, 3, "15:01", "No. On a phone, Pay is off the screen."),
            new(Kenji, 3, "15:05", "I'd missed both. Back to work on it."),
            new(Priya, 3, "15:06", "Refunds are their own job: STOR-0008, mine to plan. The phone layout stays on STOR-0005."),
            new(Kenji, 2, "11:30", "Fixed: a card's balance is now checked and spent in one step. Rhys approved. Moving STOR-0005 to Done."),
            new(Kenji, 2, "11:31", "Huddle sent it back: Done needs a recorded test run from QA. @Noor yours."),
            new(Noor, 1, "09:40", "`dotnet test`, exit 0. Recorded on STOR-0007."),
            new(Priya, 1, "09:45", "Every line of the Definition of Done is ticked. STOR-0005 is in Needs you, for the merge."),
            new(Human, 1, "09:50", "Thanks, I'll look tonight."),
        ], Team: Team),
        new(ProductPageChat, "Product page speed", [Kenji, Rhys, Noor], false,
        [
            new(Human, 0, "11:00", "@Kenji @Rhys @Noor The product page is slow on phones. What do we do?"),
            new(Kenji, 0, "11:01", "Cache the whole page. In my tests that takes it from 4.8 seconds to 1.2. The biggest gain for a day's work."),
            new(Rhys, 0, "11:01", "Careful: a cached page can show old prices and stock. Saying \"in stock\" when it isn't is worse than being slow."),
            new(Noor, 0, "11:01", "\"Faster\" isn't something I can test. Give me a number, or the Task can't be marked Done. I'd say 2.5 seconds on a mid-range phone."),
            new(Human, 0, "11:04", "@Kenji So what are my options?"),
            new(Kenji, 0, "11:05", "@Rhys Which parts of the page are safe to cache?"),
            new(Rhys, 0, "11:06", "@Kenji Everything except price and stock. And shrink the photos: my notes from the last review have them at 2MB each."),
            new(Kenji, 0, "11:08", "1. Cache everything. Fastest, but prices can go stale.\n2. Shrink the photos only. Safe, but may not reach 2.5 seconds.\n3. Shrink the photos and cache everything but price and stock. Done when Noor's test passes at 2.5 seconds or better."),
            new(Human, 0, "11:10", "Option 3."),
        ], Team: Team),
    ];

    /// <summary>The gift-card spec the Human attached in the gift-card chat: a one-page PDF, saved under the Team's <c>raw/</c>.</summary>
    internal static IReadOnlyList<SeedUpload> Uploads { get; } =
    [
        new(GiftCardChat, GiftCardSpec, SeedPdfs.OnePage("Gift cards at checkout: spec", [
            "Balances: a card holds a balance in pounds. Checkout shows it before the shopper pays.",
            "Partial payment: a card can pay part of an order; the rest is paid by card as usual.",
            "Expiry: a card expires 24 months after it is bought. An expired card is refused.",
            "Spending: a card's balance is checked and spent in one step.",
            "Refunds: to be decided.",
        ])),
    ];

    /// <summary>
    /// The Storefront Feed items (§9A.3): the two merges waiting on the Human, the gate that sent the gift cards back, and what the
    /// manager and the tech lead did.
    /// </summary>
    internal static IReadOnlyList<SeedFeedItem> Feed { get; } =
    [
        new(FeedSourceType.TaskNeedsYou, Kenji, FeedActorKind.Agent, MergeTask, 24, Notify: true, Extra: "3/3"),
        new(FeedSourceType.TaskNeedsYou, Priya, FeedActorKind.Agent, GiftCardTask, 30, Notify: true, Extra: "3/3"),
        new(FeedSourceType.TaskCreated, Priya, FeedActorKind.Agent, "STOR-0014", 44),
        new(FeedSourceType.TaskCreated, Priya, FeedActorKind.Agent, "STOR-0016", 43),
        new(FeedSourceType.DocumentChanged, Jonas, FeedActorKind.Agent, $"{Team}/{Checkout}/Checkout-Design.md", 70, Detail: "Added the coupon rules", Extra: "edited"),
        new(FeedSourceType.TaskCreated, Priya, FeedActorKind.Agent, "STOR-0004", (6 * Day) + 296),
        new(FeedSourceType.TaskCreated, Priya, FeedActorKind.Agent, GiftCardTask, (6 * Day) + 295),
        new(FeedSourceType.TaskCreated, Priya, FeedActorKind.Agent, "STOR-0006", (6 * Day) + 294),
        new(FeedSourceType.TaskCreated, Priya, FeedActorKind.Agent, "STOR-0007", (6 * Day) + 293),
        new(FeedSourceType.TaskCreated, Priya, FeedActorKind.Agent, "STOR-0008", (3 * Day) - 6),
        new(FeedSourceType.GateDecisionDue, Kenji, FeedActorKind.Agent, GiftCardTask, (2 * Day) + 209, Notify: true, ResolvedMinutesAgo: Day + 320, Detail: "Done needs a passing test run in the Task's Evidence.", Extra: "qa-evidence-before-done"),
        new(FeedSourceType.DocumentChanged, Priya, FeedActorKind.Agent, $"{Team}/outputs/Gift-card-release-notes.md", Day + 300, Detail: "What shipped with gift cards, and what is still open", Extra: "created"),
    ];
}
