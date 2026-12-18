namespace Ambit;

/// <summary>
/// A command the editor can run, usually from a keyboard shortcut. See <see cref="RegionEditController.Execute(EditorAction)"/>.
/// </summary>
public enum EditorCommand
{
    /// <summary>Delete the selected regions.</summary>
    Delete,

    /// <summary>Cancel the active drag or draw; if nothing is active, clear the selection.</summary>
    Cancel,

    /// <summary>Finish the shape being drawn (for example a polygon).</summary>
    CommitDrawing,

    /// <summary>Select every visible region.</summary>
    SelectAll,

    /// <summary>Clear the selection.</summary>
    ClearSelection,

    /// <summary>Group the selected regions.</summary>
    Group,

    /// <summary>Ungroup the selected regions.</summary>
    Ungroup,

    /// <summary>Leave draw mode and go back to selecting.</summary>
    SelectTool,

    /// <summary>Activate a drawing tool; <see cref="EditorAction.Argument"/> is its 1-based position in <see cref="DrawingToolRegistry.TypeIds"/>.</summary>
    ActivateTool,

    /// <summary>Edit the selected text note, or the label of any other selected region.</summary>
    EditText,

    /// <summary>Nudge the selection left by one step.</summary>
    NudgeLeft,

    /// <summary>Nudge the selection right by one step.</summary>
    NudgeRight,

    /// <summary>Nudge the selection up by one step.</summary>
    NudgeUp,

    /// <summary>Nudge the selection down by one step.</summary>
    NudgeDown,

    /// <summary>Nudge the selection left by ten steps.</summary>
    NudgeLeftLarge,

    /// <summary>Nudge the selection right by ten steps.</summary>
    NudgeRightLarge,

    /// <summary>Nudge the selection up by ten steps.</summary>
    NudgeUpLarge,

    /// <summary>Nudge the selection down by ten steps.</summary>
    NudgeDownLarge,

    /// <summary>Undo the last change. Does nothing unless <see cref="RegionEditController.History"/> is set.</summary>
    Undo,

    /// <summary>Redo the last undone change. Does nothing unless <see cref="RegionEditController.History"/> is set.</summary>
    Redo,
}

/// <summary>
/// A command plus its optional argument.
/// </summary>
/// <param name="Command">The command to run.</param>
/// <param name="Argument">Command argument; the tool number for <see cref="EditorCommand.ActivateTool"/>.</param>
public readonly record struct EditorAction(EditorCommand Command, int Argument = 0)
{
    /// <summary>
    /// Converts a bare command to an action with no argument.
    /// </summary>
    /// <param name="command">The command.</param>
    public static implicit operator EditorAction(EditorCommand command) => new(command);
}
