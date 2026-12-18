using Avalonia.Input;
using System.Collections.Generic;

namespace Ambit.Avalonia.Controls;

/// <summary>
/// Maps key gestures to editor actions. Start from <see cref="Default"/> and tweak it, or build your own from scratch.
/// </summary>
public sealed class EditorKeyBindings
{
    private readonly Dictionary<KeyGesture, EditorAction> _map = [];

    /// <summary>
    /// Gets the number of bindings.
    /// </summary>
    public int Count => _map.Count;

    /// <summary>
    /// Gets the bound gestures and their actions.
    /// </summary>
    public IReadOnlyDictionary<KeyGesture, EditorAction> Bindings => _map;

    /// <summary>
    /// Creates the default map: Delete, Esc, Enter, Ctrl+A, Ctrl+G, Ctrl+Shift+G, V, L or F2 (edit text), digits 1-9 for tools, arrows to nudge (Shift for large).
    /// Ctrl+Z, Ctrl+Shift+Z and Ctrl+Y undo and redo, but only when the controller has a <see cref="RegionHistory"/>. Backspace is not bound.
    /// </summary>
    /// <returns>A new, independent map.</returns>
    public static EditorKeyBindings Default()
    {
        var b = new EditorKeyBindings();
        b.Bind(new KeyGesture(Key.Delete), EditorCommand.Delete);
        b.Bind(new KeyGesture(Key.Escape), EditorCommand.Cancel);
        b.Bind(new KeyGesture(Key.Enter), EditorCommand.CommitDrawing);
        b.Bind(new KeyGesture(Key.A, KeyModifiers.Control), EditorCommand.SelectAll);
        b.Bind(new KeyGesture(Key.G, KeyModifiers.Control), EditorCommand.Group);
        b.Bind(new KeyGesture(Key.G, KeyModifiers.Control | KeyModifiers.Shift), EditorCommand.Ungroup);
        b.Bind(new KeyGesture(Key.Z, KeyModifiers.Control), EditorCommand.Undo);
        b.Bind(new KeyGesture(Key.Z, KeyModifiers.Control | KeyModifiers.Shift), EditorCommand.Redo);
        b.Bind(new KeyGesture(Key.Y, KeyModifiers.Control), EditorCommand.Redo);
        b.Bind(new KeyGesture(Key.V), EditorCommand.SelectTool);
        b.Bind(new KeyGesture(Key.L), EditorCommand.EditText);
        b.Bind(new KeyGesture(Key.F2), EditorCommand.EditText);
        for (var i = 1; i <= 9; i++)
        {
            b.Bind(new KeyGesture(Key.D0 + i), new EditorAction(EditorCommand.ActivateTool, i));
        }

        b.Bind(new KeyGesture(Key.Left), EditorCommand.NudgeLeft);
        b.Bind(new KeyGesture(Key.Right), EditorCommand.NudgeRight);
        b.Bind(new KeyGesture(Key.Up), EditorCommand.NudgeUp);
        b.Bind(new KeyGesture(Key.Down), EditorCommand.NudgeDown);
        b.Bind(new KeyGesture(Key.Left, KeyModifiers.Shift), EditorCommand.NudgeLeftLarge);
        b.Bind(new KeyGesture(Key.Right, KeyModifiers.Shift), EditorCommand.NudgeRightLarge);
        b.Bind(new KeyGesture(Key.Up, KeyModifiers.Shift), EditorCommand.NudgeUpLarge);
        b.Bind(new KeyGesture(Key.Down, KeyModifiers.Shift), EditorCommand.NudgeDownLarge);
        return b;
    }

    /// <summary>
    /// Binds a gesture to an action, replacing any existing binding for that gesture.
    /// </summary>
    /// <param name="gesture">The key gesture.</param>
    /// <param name="action">The action to run.</param>
    public void Bind(KeyGesture gesture, EditorAction action)
    {
        System.ArgumentNullException.ThrowIfNull(gesture);
        _map[gesture] = action;
    }

    /// <summary>
    /// Removes the binding for a gesture.
    /// </summary>
    /// <param name="gesture">The key gesture.</param>
    /// <returns><see langword="true"/> if a binding was removed.</returns>
    public bool Unbind(KeyGesture gesture) => gesture is not null && _map.Remove(gesture);

    /// <summary>
    /// Removes every binding.
    /// </summary>
    public void Clear() => _map.Clear();

    /// <summary>
    /// Looks up the action for a gesture.
    /// </summary>
    /// <param name="gesture">The key gesture.</param>
    /// <param name="action">The bound action, if any.</param>
    /// <returns><see langword="true"/> if the gesture is bound.</returns>
    public bool TryGet(KeyGesture gesture, out EditorAction action) => _map.TryGetValue(gesture, out action);

    /// <summary>
    /// Looks up the action for a key event. Matches the key and modifiers exactly, so an unbound Alt or Meta combo never matches.
    /// </summary>
    /// <param name="e">The key event.</param>
    /// <param name="action">The bound action, if any.</param>
    /// <returns><see langword="true"/> if the event matches a binding.</returns>
    public bool TryGet(KeyEventArgs e, out EditorAction action)
    {
        System.ArgumentNullException.ThrowIfNull(e);
        foreach (var pair in _map)
        {
            if (pair.Key.Key == e.Key && pair.Key.KeyModifiers == e.KeyModifiers && pair.Key.Matches(e))
            {
                action = pair.Value;
                return true;
            }
        }

        action = default;
        return false;
    }
}
