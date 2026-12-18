namespace Ambit;

public sealed partial class RegionEditController
{
    /// <summary>
    /// Gets or sets the undo/redo history, if the host wants one. <see langword="null"/> (the default) means
    /// <see cref="EditorCommand.Undo"/> and <see cref="EditorCommand.Redo"/> do nothing and the keys stay free for the host.
    /// </summary>
    public RegionHistory? History { get; set; }

    // Runs one user action's worth of events as a single undo step.
    private void InBatch(Action action)
    {
        var history = History;
        history?.BeginBatch();
        try
        {
            action();
        }
        finally
        {
            history?.EndBatch();
        }
    }
}
