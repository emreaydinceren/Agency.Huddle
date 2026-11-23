using Agency.Huddle.Tests.Css;
namespace Agency.Huddle.Tests.Ui;

/// <summary>
/// Source-text guards for the two layout defects that only showed on screen when an Agent's form was put
/// to the Human (the elicitation bridge): a Room whose Transcript was taller than the window could not
/// be scrolled at all, and a form taller than the window pushed Send and the composer out of reach.
/// Nothing in this suite renders a browser, so each property is pinned in the stylesheet or the markup
/// that carries it, the same kind of assertion <c>AppStylesheetTests</c> and
/// <c>ThemeSourceTests</c> make; the real check was looking at it in the browser pane.
/// </summary>
public sealed class RoomLayoutSourceTests
{
    /// <summary>
    /// The Room's own column may shrink below its content. A flex item's <c>min-height</c> is <c>auto</c>
    /// by default, which refuses to go under the content's height; without <c>min-height: 0</c> the column
    /// grew past the window, <c>.main-column</c> clipped its top, and <c>.message-list</c> never got a
    /// bounded height to scroll in, so the header and every earlier Message were unreachable.
    /// </summary>
    [Fact]
    public void AppCss_RoomColumn_MayShrinkSoTheMessageListScrolls()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".room-column");

        Assert.Contains("min-height: 0;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// <c>Chat.razor</c> puts the shrink class on the column that holds the header, the message list, the
    /// cards and the composer. The rule above is inert unless the element wears it.
    /// </summary>
    [Fact]
    public void ChatPage_TheRoomColumnWearsTheShrinkClass()
    {
        string markup = File.ReadAllText(CssSource.RepoPath("src", "Huddle.App", "Components", "Pages", "Chat.razor"));

        Assert.Contains("<MudStack Class=\"h-100 room-column\" Spacing=\"0\">", markup, StringComparison.Ordinal); // contains-ok: Razor source text, not rendered markup
    }

    /// <summary>
    /// The Elicitation card sits at the end of the Transcript and scrolls with it, so neither the card nor its fields is a
    /// scroll box of its own: the 50vh cap and the inner scroll belonged to the strip above the Composer, where a long
    /// form would have pushed the Composer off the page.
    /// </summary>
    [Fact]
    public void AppCss_ElicitationCard_HasNoHeightCapOrInnerScroll()
    {
        string css = CssText.StripComments(CssText.AppCss(CssNewlines.AsIs));
        string fields = CssText.RuleBody(css, ".elicitation-card-fields");

        Assert.DoesNotMatch(@"\.elicitation-card\s*\{[^}]*max-height", css);
        Assert.DoesNotContain("overflow-y", fields, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// An Elicitation card's fields are set off from each other by the same hairline as the Question card's Questions, and its
    /// Send and Dismiss are the same right-aligned strip on the Transcript's wash.
    /// </summary>
    [Fact]
    public void AppCss_ElicitationCard_HairlineBetweenFieldsAndActionStrip()
    {
        string css = CssText.AppCss(CssNewlines.AsIs);
        string actions = CssText.RuleBodyInList(css, ".elicitation-card .agent-card-actions");

        Assert.Contains("border-top: 1px solid var(--ink-line);", CssText.RuleBody(css, ".elicitation-card-field + .elicitation-card-field"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("justify-content: flex-end;", actions, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("width: 100%;", CssText.RuleBodyInList(css, ".message-list > .mud-paper.elicitation-card"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// The card has no scoped stylesheet. Its root is a <c>MudPaper</c> and its controls are Mud
    /// components, which Blazor's CSS isolation never stamps its attribute onto, so every
    /// <c>::deep</c> rule there compiled to a selector with no scoped ancestor and silently never
    /// applied. Rules for a card of Mud components live in <c>app.css</c> (see MudBlazorImplementation.md).
    /// </summary>
    [Fact]
    public void ElicitationCard_HasNoScopedStylesheetThatCouldNeverMatch()
    {
        string scoped = CssSource.RepoPath("src", "Huddle.App", "Components", "Shared", "ElicitationCard.razor.css");

        Assert.False(File.Exists(scoped), "ElicitationCard.razor.css must not exist: ::deep cannot reach a MudPaper root, so its rules never apply. Put them in app.css.");
    }

    /// <summary>
    /// A Question card's option buttons are one-line 32px rows (audit C8, the height of the Send and
    /// Dismiss buttons beside them) and keep the case the Agent wrote. The rule is global because the buttons
    /// are <c>MudButton</c>s, which Blazor's CSS isolation never stamps its attribute onto.
    /// </summary>
    [Fact]
    public void AppCss_QuestionCardOption_IsTouchSizedAndKeepsItsCase()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".mud-button-root.list-option");

        Assert.Contains("min-height: 28px;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("text-transform: none;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// An Elicitation card's radio and checkbox options are one-line 32px rows like the Question card's: a fixed
    /// 32px height, and the label and description truncate on one line instead of wrapping.
    /// </summary>
    [Fact]
    public void AppCss_ElicitationCardOption_IsAOneLine32pxRow()
    {
        string css = CssText.AppCss(CssNewlines.AsIs);
        string row = CssText.RuleBody(css, ".elicitation-card-option");
        string text = CssText.RuleBody(css, ".elicitation-card-option-text");

        Assert.Contains("height: 32px;", row, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.DoesNotContain("44px", row, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("white-space: nowrap;", text, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("text-overflow: ellipsis;", text, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>A ranking row, whose arrow buttons are <c>MudIconButton</c>s, is at least 44 pixels tall.</summary>
    [Fact]
    public void AppCss_QuestionCardRankRow_IsTouchSized()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".question-card-rank-row");

        Assert.Contains("min-height: 44px;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// The Send row sits below the last Question. Its element is a <c>MudStack</c> that is a direct child
    /// of the <c>MudPaper</c> root, so a scoped <c>::deep</c> rule had no scoped ancestor to hang from
    /// and its margin never applied.
    /// </summary>
    [Fact]
    public void AppCss_QuestionCardActions_SitBelowTheQuestions()
    {
        string body = CssText.RuleBody(CssText.AppCss(CssNewlines.AsIs), ".agent-card-actions");

        Assert.Contains("margin-top: 12px;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// The two rules that styled plain elements keep their effect after the move: each Question is set
    /// off from the one above, and a ranking row's label takes the space the arrows leave.
    /// </summary>
    [Fact]
    public void AppCss_QuestionCardPlainElements_KeepTheirSpacingAndFlex()
    {
        string css = CssText.AppCss(CssNewlines.AsIs);

        Assert.Contains("margin-top: 12px;", CssText.RuleBody(css, ".question-card-question"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("flex: 1 1 auto;", CssText.RuleBody(css, ".question-card-rank-label"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// A hairline in the Transcript's line colour separates one Question from the next, and the card, now at the end of the
    /// Transcript, fills the list's padded 760px column instead of keeping the 48px inset it has between strips.
    /// </summary>
    [Fact]
    public void AppCss_QuestionCard_HairlineBetweenQuestionsAndFullColumnInTranscript()
    {
        string css = CssText.AppCss(CssNewlines.AsIs);

        Assert.Contains("border-top: 1px solid var(--ink-line);", CssText.RuleBody(css, ".question-card-question + .question-card-question"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("width: 100%;", CssText.RuleBodyInList(css, ".message-list > .mud-paper.question-card"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// An 18px Team mark (a room row's scope, the Feed's Team chip) takes the inner radius step: the card radius is a third
    /// of its side and drew it as a circle, which reads as a person.
    /// </summary>
    [Fact]
    public void AppCss_SmallTeamAvatar_TakesTheInnerRadius()
    {
        string css = CssText.AppCss(CssNewlines.AsIs);

        Assert.Contains("border-radius: var(--hu-radius-inner);", CssText.RuleBodyInList(css, ".mud-avatar.avatar-square.room-scope-avatar:not(.avatar-sharp)"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("border-radius: var(--hu-radius-inner);", CssText.RuleBodyInList(css, ".mud-avatar.avatar-square.feed-team-avatar:not(.avatar-sharp)"), StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// An 18px Team mark (a room row's scope, the Feed's Team chip) draws its letters at half its side, 9px, the one exception to
    /// the 11px floor: it is a 24px avatar resized, and at that avatar's 11px the letters fill the square.
    /// </summary>
    /// <param name="mark">The mark's own class.</param>
    [Theory]
    [InlineData("room-scope-avatar")]
    [InlineData("feed-team-avatar")]
    public void AppCss_SmallTeamAvatar_DrawsItsLettersAtHalfItsSide(string mark)
    {
        string body = CssText.RuleBodyInList(CssText.AppCss(CssNewlines.AsIs), $".mud-avatar.avatar-square.{mark}:not(.avatar-label-len-1)");

        Assert.Contains("font-size: calc(18px * 0.5);", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>The Question card's Send and Dismiss are a right-aligned footer strip on the Transcript's wash, not a left-aligned row like the options.</summary>
    [Fact]
    public void AppCss_QuestionCardActions_AreARightAlignedTintedStrip()
    {
        string body = CssText.RuleBodyInList(CssText.AppCss(CssNewlines.AsIs), ".question-card .agent-card-actions");

        Assert.Contains("justify-content: flex-end;", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
        Assert.Contains("background: var(--ink-wash);", body, StringComparison.Ordinal); // contains-ok: stylesheet source text, not markup
    }

    /// <summary>
    /// The Question card has no scoped stylesheet. Its root is a <c>MudPaper</c> and its controls are Mud
    /// components, so a <c>::deep</c> rule there only matched what happened to sit inside the plain
    /// <c>div</c> wrapping each Question - the Send row, outside it, never matched - and reshaping that
    /// div would have broken the rest without a test failing. Rules for a card of Mud components live in
    /// <c>app.css</c> (see MudBlazorImplementation.md).
    /// </summary>
    [Fact]
    public void QuestionCard_HasNoScopedStylesheetThatCouldNeverMatch()
    {
        string scoped = CssSource.RepoPath("src", "Huddle.App", "Components", "Shared", "QuestionCard.razor.css");

        Assert.False(File.Exists(scoped), "QuestionCard.razor.css must not exist: ::deep cannot reach a MudPaper root or its Mud children, so its rules apply by accident or never. Put them in app.css.");
    }
}
