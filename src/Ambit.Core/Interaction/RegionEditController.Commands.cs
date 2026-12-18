namespace Ambit;

public sealed partial class RegionEditController
{
    private const double FallbackNudgeStep = 0.002;
    private const int LargeNudgeFactor = 10;

    /// <summary>
    /// Gets or sets the normalized distance of one small nudge. <see langword="null"/> (the default) means about one control
    /// pixel when <see cref="CoordinateTransform"/> is set, otherwise 0.002. Large nudges are ten times this.
    /// </summary>
    public double? NudgeStep { get; set; }

    /// <summary>
    /// Runs an editor command, the same way a keyboard shortcut would.
    /// </summary>
    /// <param name="action">The command and its argument.</param>
    /// <returns><see langword="true"/> if something happened; <see langword="false"/> if the command had nothing to act on.</returns>
    public bool Execute(EditorAction action)
    {
        switch (action.Command)
        {
            case EditorCommand.Delete:
                return DeleteSelected();

            case EditorCommand.Cancel:
                if (_drawing is not null || State is RegionEditState.DraggingHandle or RegionEditState.DraggingRegion
                    or RegionEditState.DrawingNewRegion or RegionEditState.PaintingCells or RegionEditState.MarqueeSelecting)
                {
                    CancelActiveOperation();
                    return true;
                }

                return ClearSelectionIfAny();

            case EditorCommand.CommitDrawing:
                if (_drawing is null) return false;
                CommitDrawing();
                return true;

            case EditorCommand.SelectAll:
                SelectAll();
                return true;

            case EditorCommand.ClearSelection:
                return ClearSelectionIfAny();

            case EditorCommand.Group:
                return GroupSelected();

            case EditorCommand.Ungroup:
                return UngroupSelected();

            case EditorCommand.SelectTool:
                if (ActiveDrawTypeId is null) return false;
                ActiveDrawTypeId = null;
                return true;

            case EditorCommand.ActivateTool:
                var ids = DrawingTools.TypeIds;
                if (action.Argument < 1 || action.Argument > ids.Count) return false;
                ActiveDrawTypeId = ids[action.Argument - 1];
                return true;

            case EditorCommand.Undo:
                return History?.Undo() ?? false;

            case EditorCommand.Redo:
                return History?.Redo() ?? false;

            case EditorCommand.EditText:
                return BeginTextEdit();

            case EditorCommand.NudgeLeft: return Nudge(-1, 0, 1);
            case EditorCommand.NudgeRight: return Nudge(1, 0, 1);
            case EditorCommand.NudgeUp: return Nudge(0, -1, 1);
            case EditorCommand.NudgeDown: return Nudge(0, 1, 1);
            case EditorCommand.NudgeLeftLarge: return Nudge(-1, 0, LargeNudgeFactor);
            case EditorCommand.NudgeRightLarge: return Nudge(1, 0, LargeNudgeFactor);
            case EditorCommand.NudgeUpLarge: return Nudge(0, -1, LargeNudgeFactor);
            case EditorCommand.NudgeDownLarge: return Nudge(0, 1, LargeNudgeFactor);

            default:
                return false;
        }
    }

    private bool ClearSelectionIfAny()
    {
        if (_selection.Ids.Count == 0) return false;
        ClearSelection();
        return true;
    }

    private bool Nudge(int dx, int dy, int factor)
    {
        if (State is not (RegionEditState.Idle or RegionEditState.Hover)) return false;

        var ids = _selection.Ids;
        if (ids.Count == 0) return false;

        var step = ResolveNudgeStep() * factor;
        var delta = new NormalizedVector(dx * step, dy * step);
        var moved = new List<Guid>();
        foreach (var region in _regions)
        {
            if (!_selection.Contains(region.Id)) continue;
            region.Translate(delta);
            moved.Add(region.Id);
        }

        if (moved.Count == 0) return false;
        ResolveAttachments();
        OnRegionsChanged(RegionsChangeKind.Modified, moved.Union(TakeAttachmentChanges()).ToArray());
        OnRenderStateChanged();
        return true;
    }

    private double ResolveNudgeStep()
    {
        if (NudgeStep is { } step and > 0) return step;
        if (CoordinateTransform is { } transform)
        {
            var a = transform.ToNormalizedSpace(new ControlPoint(0, 0));
            var b = transform.ToNormalizedSpace(new ControlPoint(1, 0));
            var pixel = Math.Abs(b.X - a.X);
            if (pixel > 0) return pixel;
        }

        return FallbackNudgeStep;
    }
}
