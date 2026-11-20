namespace Agency.Huddle.App.Components.Shared;

/// <summary>Where the chat image preview is drawn (ChatImages spec 6.7): in a pane inside the chat panel, or in front of the page as a dialog.</summary>
internal enum ChatImagePreviewMode
{
    /// <summary>A pane to the right of the Messages and the Composer, inside the chat panel.</summary>
    Side,

    /// <summary>The modal dialog.</summary>
    Front,
}
