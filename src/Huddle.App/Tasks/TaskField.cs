namespace Agency.Huddle.App.Tasks;

/// <summary>The fields that can change in a Task.</summary>
public enum TaskField
{
    /// <summary>The Task's title.</summary>
    Title,

    /// <summary>The Task's state.</summary>
    Status,

    /// <summary>The Task's priority level.</summary>
    Priority,

    /// <summary>Who the Task is assigned to.</summary>
    Assignee,

    /// <summary>The Room in which the Task was created.</summary>
    Origin,

    /// <summary>The parent Task.</summary>
    Parent,

    /// <summary>Tasks that block this Task.</summary>
    BlockedBy,

    /// <summary>The Task this Task is a duplicate of.</summary>
    DuplicateOf,

    /// <summary>The Task's labels.</summary>
    Tags,

    /// <summary>The start date for the Task.</summary>
    StartDate,

    /// <summary>The due date for the Task.</summary>
    DueDate,

    /// <summary>The Sprint the Task belongs to.</summary>
    Sprint,

    /// <summary>The Task's place in its Team's backlog order (<c>rank</c>); 1 is first, none sorts last.</summary>
    Rank,

    /// <summary>Whether the Task waits for the Human (<c>human_gate</c>).</summary>
    HumanGate,

    /// <summary>Whether the Task is shown in the Feed (<c>feed</c>).</summary>
    Feed,

    /// <summary>The one-line outward action the Task will take (<c>action</c>).</summary>
    Action,

    /// <summary>The Task's description.</summary>
    Description,

    /// <summary>Where the Task lives in the folder structure.</summary>
    Location,

    /// <summary>A field that the parser did not recognize.</summary>
    Unknown,
}
