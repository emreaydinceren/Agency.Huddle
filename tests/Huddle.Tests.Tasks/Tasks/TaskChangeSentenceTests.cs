using Agency.Huddle.App.Feed;
using Agency.Huddle.App.Tasks;

namespace Agency.Huddle.Tests.Tasks;

/// <summary>The plain sentence a followed Task's Worth knowing card shows under the Task's title; the card puts the actor's Name in front of it.</summary>
public sealed class TaskChangeSentenceTests
{
    private static string? Of(params FieldChange[] changes) => TaskChangeSentence.Of(changes);

    /// <summary>One added tag reads as "added the tag", several as "added the tags" in one list.</summary>
    [Fact]
    public void Of_TagsAdded_NamesThem()
    {
        Assert.Equal("added the tag onboarding", Of(new FieldChange(TaskField.Tags, "beta", "beta; onboarding")));
        Assert.Equal("added the tags a, b", Of(new FieldChange(TaskField.Tags, null, "b; a")));
    }

    /// <summary>A removed tag reads as "removed the tag".</summary>
    [Fact]
    public void Of_TagRemoved_NamesIt() =>
        Assert.Equal("removed the tag beta", Of(new FieldChange(TaskField.Tags, "beta; onboarding", "onboarding")));

    /// <summary>A save that adds one tag and removes another says both parts, joined with "and".</summary>
    [Fact]
    public void Of_TagsAddedAndRemoved_JoinsBothParts() =>
        Assert.Equal("added the tag onboarding and removed the tag beta", Of(new FieldChange(TaskField.Tags, "beta", "onboarding")));

    /// <summary>A priority change names both levels.</summary>
    [Fact]
    public void Of_Priority_NamesBothLevels() =>
        Assert.Equal("changed the priority from Medium to High", Of(new FieldChange(TaskField.Priority, "Medium", "High")));

    /// <summary>A status change reads as a move between the two states.</summary>
    [Fact]
    public void Of_Status_IsAMove() =>
        Assert.Equal("moved it from In Progress to Review", Of(new FieldChange(TaskField.Status, "In Progress", "Review")));

    /// <summary>A description edit does not quote the text.</summary>
    [Fact]
    public void Of_Description_SaysEdited() =>
        Assert.Equal("edited the description", Of(new FieldChange(TaskField.Description, null, null)));

    /// <summary>A rename names the old title, because the new one is already the card's main line.</summary>
    [Fact]
    public void Of_Title_NamesTheOldTitle() =>
        Assert.Equal("renamed it from Redesign the checklist", Of(new FieldChange(TaskField.Title, "Redesign the checklist", "Redesign the welcome checklist chip")));

    /// <summary>An assignee change says who got the Task, who lost it, or both.</summary>
    [Fact]
    public void Of_Assignee_AssignedOrUnassigned()
    {
        Assert.Equal("assigned it to Marcus", Of(new FieldChange(TaskField.Assignee, null, "Marcus")));
        Assert.Equal("unassigned Marcus", Of(new FieldChange(TaskField.Assignee, "Marcus", null)));
        Assert.Equal("reassigned it from Marcus to Owen", Of(new FieldChange(TaskField.Assignee, "Marcus", "Owen")));
    }

    /// <summary>A blocker change names the Tasks that block it or no longer do.</summary>
    [Fact]
    public void Of_BlockedBy_NamesTheBlockers()
    {
        Assert.Equal("marked it blocked by PLAT-0005", Of(new FieldChange(TaskField.BlockedBy, string.Empty, "PLAT-0005")));
        Assert.Equal("removed the block on PLAT-0005", Of(new FieldChange(TaskField.BlockedBy, "PLAT-0005", string.Empty)));
        Assert.Equal("marked it blocked by PLAT-0006", Of(new FieldChange(TaskField.BlockedBy, "PLAT-0005", "PLAT-0005; PLAT-0006")));
    }

    /// <summary>A move names the new place with spaces around the slash.</summary>
    [Fact]
    public void Of_Location_NamesTheNewPlace() =>
        Assert.Equal("moved it to Growth / Onboarding Revamp", Of(new FieldChange(TaskField.Location, "Growth", "Growth/Onboarding Revamp")));

    /// <summary>The human gate says on or off.</summary>
    [Fact]
    public void Of_HumanGate_OnOrOff()
    {
        Assert.Equal("turned the human gate on", Of(new FieldChange(TaskField.HumanGate, null, "true")));
        Assert.Equal("turned the human gate off", Of(new FieldChange(TaskField.HumanGate, "true", null)));
    }

    /// <summary>The action is quoted when set and named as cleared when not.</summary>
    [Fact]
    public void Of_Action_SetOrCleared()
    {
        Assert.Equal("set the action: Send the invoice", Of(new FieldChange(TaskField.Action, null, "Send the invoice")));
        Assert.Equal("cleared the action", Of(new FieldChange(TaskField.Action, "Send the invoice", null)));
    }

    /// <summary>A due date is set, moved or cleared in plain words.</summary>
    [Fact]
    public void Of_DueDate_SetMovedCleared()
    {
        Assert.Equal("set the due date to 2026-12-01", Of(new FieldChange(TaskField.DueDate, null, "2026-12-01")));
        Assert.Equal("changed the due date from 2026-12-01 to 2026-12-08", Of(new FieldChange(TaskField.DueDate, "2026-12-01", "2026-12-08")));
        Assert.Equal("cleared the due date", Of(new FieldChange(TaskField.DueDate, "2026-12-01", null)));
    }

    /// <summary>A field with no wording of its own is named by its label; a field the parser did not know is named by its key.</summary>
    [Fact]
    public void Of_OtherFields_UseTheLabel()
    {
        Assert.Equal("set the sprint to S-1", Of(new FieldChange(TaskField.Sprint, null, "S-1")));
        Assert.Equal("edited mood", Of(new FieldChange(TaskField.Unknown, "mood", null)));
    }

    /// <summary>With several changes the sentence is the first in a fixed order, then "and N more changes".</summary>
    [Fact]
    public void Of_SeveralChanges_FirstSentenceThenCount()
    {
        FieldChange description = new(TaskField.Description, null, null);
        FieldChange priority = new(TaskField.Priority, "Medium", "High");
        FieldChange status = new(TaskField.Status, "To Do", "In Progress");

        Assert.Equal("moved it from To Do to In Progress and 2 more changes", Of(description, priority, status));
        Assert.Equal("moved it from To Do to In Progress and 1 more change", Of(priority, status));
    }

    /// <summary>The "Show in Feed" change is left out, whether alone or beside another change.</summary>
    [Fact]
    public void Of_FeedChange_IsLeftOut()
    {
        FieldChange feed = new(TaskField.Feed, null, "true");

        Assert.Null(Of(feed));
        Assert.Equal("edited the description", Of(feed, new FieldChange(TaskField.Description, null, null)));
    }

    /// <summary>A duplicate mark names the original Task, and clearing it says so.</summary>
    [Fact]
    public void Of_DuplicateOf_SetOrCleared()
    {
        Assert.Equal("marked it a duplicate of PLAT-0005", Of(new FieldChange(TaskField.DuplicateOf, null, "PLAT-0005")));
        Assert.Equal("cleared the duplicate mark", Of(new FieldChange(TaskField.DuplicateOf, "PLAT-0005", null)));
    }

    /// <summary>A rank change never shows the number.</summary>
    [Fact]
    public void Of_Rank_SaysMovedInTheOrder() =>
        Assert.Equal("moved it in the order", Of(new FieldChange(TaskField.Rank, "2", "5")));

    /// <summary>An origin change never shows the raw Room id.</summary>
    [Fact]
    public void Of_Origin_NeverShowsTheRoomId() =>
        Assert.Equal("changed where it came from", Of(new FieldChange(TaskField.Origin, "room-abc", "room-xyz")));

    /// <summary>A tag change that adds and removes, followed by a count, joins its two parts with a comma so the sentence has one "and".</summary>
    [Fact]
    public void Of_TagsAddedAndRemovedWithMore_JoinsWithAComma() =>
        Assert.Equal(
            "added the tag x, removed the tag y and 2 more changes",
            Of(new FieldChange(TaskField.Tags, "y", "x"), new FieldChange(TaskField.Description, null, null), new FieldChange(TaskField.DueDate, null, "2026-12-01")));

    /// <summary>An empty assignee counts as none, as it does in the timeline.</summary>
    [Fact]
    public void Of_AssigneeEmptyString_CountsAsNone()
    {
        Assert.Equal("assigned it to Marcus", Of(new FieldChange(TaskField.Assignee, string.Empty, "Marcus")));
        Assert.Equal("unassigned Marcus", Of(new FieldChange(TaskField.Assignee, "Marcus", string.Empty)));
    }

    /// <summary>An empty action counts as cleared.</summary>
    [Fact]
    public void Of_ActionEmptyString_CountsAsCleared() =>
        Assert.Equal("cleared the action", Of(new FieldChange(TaskField.Action, "Send it", string.Empty)));
}
