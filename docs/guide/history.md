# Undo and redo

Ambit doesn't keep history unless you ask. Your app might already have its own undo stack, so the controller stays out of the way by default. If you don't have one, `RegionHistory` is ready to use.

```csharp
var history = new RegionHistory(controller, registry); // the same registry you save with
controller.History = history;
```

That's it. `Ctrl+Z` undoes, `Ctrl+Shift+Z` or `Ctrl+Y` redoes. Without a history those keys do nothing, so your own shortcuts keep working.

## From your own buttons

```csharp
undoButton.IsEnabled = history.CanUndo;
history.Changed += (_, _) => { undoButton.IsEnabled = history.CanUndo; redoButton.IsEnabled = history.CanRedo; };

history.Undo(); // false if there was nothing to undo
history.Redo();
```

`controller.Execute(EditorCommand.Undo)` does the same thing.

## What counts as a step

Anything that fires `RegionsChanged` with `Added`, `Removed` or `Modified`: finishing a draw or a drag, delete, group and ungroup, a text edit, a nudge. Deleting a shape that arrows point at is one step, not two.

Calling `SetRegions` yourself (loading a file, say) fires `Reset`. That starts over: both stacks are cleared and the new regions become the baseline. Call `history.Clear()` to do the same by hand.

Undo while a drag is in progress is ignored.

## Limits

- It keeps the last 100 steps by default; pass `capacity` to change that.
- Each step is a snapshot of every region. Regions that didn't change are shared between steps, so a step only costs about what it changed.
- Selection, tool and pan/zoom aren't part of history. After an undo, selected shapes that no longer exist are dropped.
- Custom region types need to be in the registry you pass in, same as for saving.

Call `history.Dispose()` when you're done with it.
