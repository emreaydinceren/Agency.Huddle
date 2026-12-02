using Agency.Huddle.App.Tasks;
using Agency.Huddle.App.Tasks.HumanGate;
using Agency.Huddle.App.Teams;
using Agency.Huddle.Tests.Acp.Fakes;
using Agency.Huddle.Tests.Tasks;
using HumanGateCopy = Agency.Huddle.App.Components.Tasks.HumanGateCopy;

namespace Agency.Huddle.Tests.Ui.Tasks;

/// <summary>Pins the decision card's two formatted lines of <c>HumanGateCopy</c> (UI copy rows 16 and 25) against full literals for every variant.</summary>
public sealed class HumanGateCopyDecisionTests
{
    private static readonly DateTimeOffset Noon = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A Proof of <paramref name="met"/> met items out of <paramref name="total"/>.</summary>
    /// <param name="met">How many items are met.</param>
    /// <param name="total">How many items there are.</param>
    private static Proof ProofOf(int met, int total) =>
        new([.. Enumerable.Range(0, total).Select(index => new ProofItem("Item " + index, index < met, null, null, ProofItemSource.Process))]);

    /// <summary>A Proof of no items says no Proof is needed, not that it is all in.</summary>
    [Fact]
    public void ProofFirstLine_NoItems_SaysNoProofIsNeeded()
    {
        Assert.Equal("No Proof is needed.", HumanGateCopy.ProofFirstLine(Proof.Empty));
    }

    /// <summary>A Proof with every item met says it is all in; one with some open counts them.</summary>
    [Fact]
    public void ProofFirstLine_ItemsMetOrOpen_SaysAllInOrCounts()
    {
        Assert.Equal("All Proof is in.", HumanGateCopy.ProofFirstLine(ProofOf(2, 2)));
        Assert.Equal("1 of 3 Proof items are in.", HumanGateCopy.ProofFirstLine(ProofOf(1, 3)));
    }

    /// <summary>An Action starting with a capital reads in lower case mid-sentence, in the Accept sentence and in the accepted line.</summary>
    [Fact]
    public void ActionSentences_CapitalisedAction_StartWithALowerCaseLetter()
    {
        Assert.Equal("Accepting lets Dana email the apology to the 212 affected customers.", HumanGateCopy.AcceptSentence("Dana", "Email the apology to the 212 affected customers"));
        Assert.Equal("Accepted by Emre. Dana can now email the apology to the 212 affected customers.", HumanGateCopy.AcceptedWithAction("Emre", "Dana", "Email the apology to the 212 affected customers"));
    }

    /// <summary>An Action whose second letter is a capital (PR, SQL) or that is not a word keeps its first letter.</summary>
    /// <param name="action">The Action.</param>
    [Theory]
    [InlineData("PR 12 goes to main")]
    [InlineData("SQL migration runs")]
    [InlineData("A")]
    [InlineData("1st draft goes out")]
    [InlineData("send it")]
    public void ActionSentences_ActionThatMustKeepItsFirstLetter_IsUnchanged(string action)
    {
        Assert.Equal($"Accepting lets Dana {action}.", HumanGateCopy.AcceptSentence("Dana", action));
        Assert.Equal($"Accepted by Emre. Dana can now {action}.", HumanGateCopy.AcceptedWithAction("Emre", "Dana", action));
    }

    /// <summary>
    /// An Action that already names who does it ("Sam spends up to $300") is said whole, never after the assignee's name, which read
    /// "Accepting lets Owen sam spends up to $300". It may name the Human or the assignee.
    /// </summary>
    [Fact]
    public void ActionSentences_ActionWithItsOwnSubject_IsSaidWhole()
    {
        Assert.Equal("Once you accept, Sam spends up to $300 on the party.", HumanGateCopy.AcceptSentence("Owen", "Sam spends up to $300 on the party", "Sam"));
        Assert.Equal("Once you accept, Owen sends the budget.", HumanGateCopy.AcceptSentence("Owen", "Owen sends the budget", "Sam"));
        Assert.Equal("Accepted by Sam. Next: Sam spends up to $300 on the party.", HumanGateCopy.AcceptedWithAction("Sam", "Owen", "Sam spends up to $300 on the party"));
        Assert.Equal("Accepted by Emre. Next: Dana sends it.", HumanGateCopy.AcceptedWithAction("Emre", "Dana", "Dana sends it"));
    }

    /// <summary>A name that is only the start of a word, or in another case, is not a subject: the Action still follows the assignee.</summary>
    [Fact]
    public void ActionSentences_NameOnlyAsTheStartOfAWord_KeepsTheAssignee()
    {
        Assert.Equal("Accepting lets Dana sample the soup.", HumanGateCopy.AcceptSentence("Dana", "Sample the soup", "Sam"));
        Assert.Equal("Accepted by Will. Dana can now will the estate.", HumanGateCopy.AcceptedWithAction("Will", "Dana", "will the estate"));
    }

    /// <summary>The moment line of an Accept that took the Task straight to Done.</summary>
    [Fact]
    public void YouAccepted_NamesTheMoment()
    {
        Assert.Equal("You accepted this today 14:31.", HumanGateCopy.YouAccepted("today 14:31"));
    }

    /// <summary>A gated Task accepted straight into Done reports "You accepted this" with the moment in the Human's words.</summary>
    [Fact]
    public void AcceptedResult_AcceptedIntoDone_NamesTheMoment()
    {
        ManualTimeProvider clock = new(Noon.AddHours(2), TimeZoneInfo.Utc);
        TaskItem done = TestTasks.Make(id: "PLAT-0001", status: TaskState.Done, changeLog:
        [
            TestTasks.Entry("2026-10-19T12:00:00Z", "Emre", "accepted 8c33e45542d5"),
            TestTasks.Entry("2026-10-19T12:00:00Z", "Emre", "status: Needs You → Done"),
        ]) with { HumanGate = true };

        Assert.Equal("You accepted this today 12:00.", HumanGateCopy.AcceptedResult(done, clock));
    }

    /// <summary>A Task with no acceptance, or one that is only waiting, has no accepted result.</summary>
    [Fact]
    public void AcceptedResult_NothingAccepted_IsNull()
    {
        ManualTimeProvider clock = new(Noon, TimeZoneInfo.Utc);
        TaskItem waiting = TestTasks.Make(id: "PLAT-0001", status: TaskState.NeedsYou, changeLog: [TestTasks.Entry("2026-10-19T09:00:00Z", "Nova", "status: In Progress → Needs You")]) with { HumanGate = true };

        Assert.Null(HumanGateCopy.AcceptedResult(waiting, clock));
    }

    /// <summary>The locked notice names the open item with its owner and detail.</summary>
    [Fact]
    public void LockedNotice_OwnerAndDetail_NamesBoth()
    {
        Assert.Equal(
            "Proof 3/4 — citation check still open (Ruth, 19 of 23 in #RSH-209). Accept unlocks when it's in.",
            HumanGateCopy.LockedNotice(3, 4, "citation check", "Ruth", "19 of 23 in #RSH-209"));
    }

    /// <summary>The locked notice with only an owner or only a detail shows that one in the parentheses.</summary>
    [Fact]
    public void LockedNotice_OneOfOwnerAndDetail_ShowsThatOne()
    {
        Assert.Equal("Proof 1/2 — tone still open (Ruth). Accept unlocks when it's in.", HumanGateCopy.LockedNotice(1, 2, "tone", "Ruth", null));
        Assert.Equal("Proof 1/2 — tone still open (due Friday). Accept unlocks when it's in.", HumanGateCopy.LockedNotice(1, 2, "tone", " ", "due Friday"));
    }

    /// <summary>The locked notice with neither owner nor detail drops the parentheses.</summary>
    [Fact]
    public void LockedNotice_NeitherOwnerNorDetail_DropsTheParentheses()
    {
        Assert.Equal("Proof 0/2 — tone still open. Accept unlocks when it's in.", HumanGateCopy.LockedNotice(0, 2, "tone", null, null));
    }

    /// <summary>The trail with no other checkers reads drafted by and tracked as only.</summary>
    [Fact]
    public void Trail_NoCheckers_OmitsTheCheckedByPart()
    {
        Assert.Equal("Drafted by Nova · Tracked as PLAT-0001", HumanGateCopy.Trail("Nova", [], "PLAT-0001"));
    }

    /// <summary>The trail lists every checker, comma-joined in the order given.</summary>
    [Fact]
    public void Trail_WithCheckers_ListsThemInOrder()
    {
        Assert.Equal("Drafted by Nova · Checked by Ruth · Tracked as PLAT-0001", HumanGateCopy.Trail("Nova", ["Ruth"], "PLAT-0001"));
        Assert.Equal("Drafted by Nova · Checked by Ruth, Kai · Tracked as PLAT-0001", HumanGateCopy.Trail("Nova", ["Ruth", "Kai"], "PLAT-0001"));
    }
}
