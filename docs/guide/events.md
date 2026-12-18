# When things happen

Ambit is quiet until you do something. Here's what fires and when.

## Controller events

| Event | When it fires | What to do with it |
|---|---|---|
| `RegionsChanged` | User finishes a drag, finishes drawing, or clicks a toggle decoration. Never during the drag, only on mouse up. | Save to your database or config. `e.Kind` (Added, Removed, Modified, Reset) and `e.RegionIds` tell you what changed, handy for undo. `SetRegions` fires `Reset`. |
| `RenderStateChanged` | Hover changes, selection changes, or anything that needs a redraw. Can fire a lot while moving the mouse. | Just redraw. The sample listens and calls `InvalidateVisual()`. |
| `CellsChanged` | User paints grid cells. | Update your cell selection storage. |
| `CursorChanged` | Hover moves from a handle to a body to background. Gives you an `EditorCursor` like `Hand`, `Cross`, `SizeAll`. | Set the cursor. `RegionDrawingLayer` already does this. |
| `PanZoomChanged` | User pans (right-drag) or zooms (wheel). | Sync a video player or update an overlay if you keep your own transform. |

### Clicking outside to deselect

If you click empty canvas and no shape is under the cursor, Ambit clears the selection (`SelectedRegionIds`) and fires `RenderStateChanged`, not `RegionsChanged`. That's intentional: selection is UI state, not saved data. The sample's sidebar updates on `RenderStateChanged` so it clears right away.

```csharp
controller.RegionsChanged += (_, _) => Save(controller.Regions); // save
controller.RenderStateChanged += (_, _) => UpdateUi(controller.SelectedRegionIds); // select
controller.CellsChanged += (_, _) => SaveGrid(controller.SelectedCells);
```

### Selecting and grouping

Shift or Ctrl click adds a shape to the selection (or removes it). Drag on empty canvas to rubber-band select; hold Shift or Ctrl to add to what's already selected. Esc cancels the drag. Hidden regions (`IsRegionVisible`) are never picked up.

`GroupSelected()` ties two or more selected shapes together under one `GroupId`. Selecting, moving or deleting any member does the same to all of them. `UngroupSelected()` breaks the group up. Both fire `RegionsChanged` with `Modified`, since the group id is saved data. `SelectAll()` selects every visible shape. When several shapes are selected, only the primary one shows handles.

## Viewer events

`AmbitViewer.PanZoomChanged` also fires on zoom/pan. The controller's `CoordinateTransform` is updated automatically, you usually don't need to set it yourself.

## Keyboard shortcuts

These work while the editor has focus (clicking it gives it focus). Nothing is global.

| Key | Does |
|---|---|
| `Delete` | Delete the selection |
| `Esc` | Cancel the current drag or draw, or clear the selection if nothing is going on |
| `Enter` | Finish the shape you're drawing (polygons, polylines) |
| `Ctrl+A` | Select all |
| `Ctrl+G` / `Ctrl+Shift+G` | Group / ungroup the selection |
| `Ctrl+Z` / `Ctrl+Y` | Undo / redo, once you set a [history](./history) (`Ctrl+Shift+Z` redoes too) |
| `V` | Back to selecting (leave draw mode) |
| `L` / `F2` | Edit the selected text note, or the label of any other shape |
| `1`-`9` | Pick a drawing tool: rectangle, ellipse, polygon, polyline, line, point (registration order) |
| Arrows | Nudge the selection about one pixel; hold `Shift` for ten times that |

A key is only marked handled if it actually did something, so your own shortcuts still work. Undo and redo only act if you've set a `RegionHistory`, otherwise the keys stay yours.

To change them, edit the bindings:

```csharp
editor.Shortcuts.Bind(new KeyGesture(Key.Back), EditorCommand.Delete); // Backspace deletes too
editor.Shortcuts.Unbind(new KeyGesture(Key.V));
editor.Shortcuts = null; // no shortcuts at all
```

`controller.Execute(EditorCommand.Delete)` runs the same commands from your own buttons. `controller.NudgeStep` sets the nudge distance in normalized units.
