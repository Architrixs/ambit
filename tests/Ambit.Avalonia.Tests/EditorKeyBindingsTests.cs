using Ambit.Avalonia.Controls;
using Avalonia.Input;
using FluentAssertions;
using Xunit;

namespace Ambit.Avalonia.Tests;

public class EditorKeyBindingsTests
{
    [Fact]
    public void Default_HasExpectedBindings()
    {
        var b = EditorKeyBindings.Default();
        b.TryGet(new KeyGesture(Key.Delete), out var del).Should().BeTrue();
        del.Command.Should().Be(EditorCommand.Delete);
        b.TryGet(new KeyGesture(Key.Escape), out var esc).Should().BeTrue();
        esc.Command.Should().Be(EditorCommand.Cancel);
        b.TryGet(new KeyGesture(Key.A, KeyModifiers.Control), out var all).Should().BeTrue();
        all.Command.Should().Be(EditorCommand.SelectAll);
        b.TryGet(new KeyGesture(Key.G, KeyModifiers.Control | KeyModifiers.Shift), out var ungroup).Should().BeTrue();
        ungroup.Command.Should().Be(EditorCommand.Ungroup);
        b.TryGet(new KeyGesture(Key.D3), out var tool).Should().BeTrue();
        tool.Should().Be(new EditorAction(EditorCommand.ActivateTool, 3));
        b.TryGet(new KeyGesture(Key.Left, KeyModifiers.Shift), out var big).Should().BeTrue();
        big.Command.Should().Be(EditorCommand.NudgeLeftLarge);
    }

    [Fact]
    public void Default_DoesNotBindBackspace()
    {
        EditorKeyBindings.Default().TryGet(new KeyGesture(Key.Back), out _).Should().BeFalse();
    }

    [Fact]
    public void Default_BindsUndoAndRedo()
    {
        var b = EditorKeyBindings.Default();
        b.TryGet(new KeyGesture(Key.Z, KeyModifiers.Control), out var undo).Should().BeTrue();
        undo.Command.Should().Be(EditorCommand.Undo);
        b.TryGet(new KeyGesture(Key.Z, KeyModifiers.Control | KeyModifiers.Shift), out var redo).Should().BeTrue();
        redo.Command.Should().Be(EditorCommand.Redo);
        b.TryGet(new KeyGesture(Key.Y, KeyModifiers.Control), out var redo2).Should().BeTrue();
        redo2.Command.Should().Be(EditorCommand.Redo);
    }

    [Fact]
    public void BindUnbindClear_Work()
    {
        var b = EditorKeyBindings.Default();
        b.Bind(new KeyGesture(Key.Back), EditorCommand.Delete);
        b.TryGet(new KeyGesture(Key.Back), out var a).Should().BeTrue();
        a.Command.Should().Be(EditorCommand.Delete);

        b.Unbind(new KeyGesture(Key.Back)).Should().BeTrue();
        b.Unbind(new KeyGesture(Key.Back)).Should().BeFalse();

        b.Bind(new KeyGesture(Key.Delete), EditorCommand.ClearSelection); // rebinding replaces
        b.TryGet(new KeyGesture(Key.Delete), out var re).Should().BeTrue();
        re.Command.Should().Be(EditorCommand.ClearSelection);

        b.Clear();
        b.Count.Should().Be(0);
    }

    [Fact]
    public void Default_ReturnsIndependentInstances()
    {
        var a = EditorKeyBindings.Default();
        a.Clear();
        EditorKeyBindings.Default().Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TryGet_KeyEvent_MatchesKeyAndModifiersExactly()
    {
        var b = EditorKeyBindings.Default();
        Event(Key.Delete, KeyModifiers.None, b).Should().BeTrue();
        Event(Key.A, KeyModifiers.Control, b).Should().BeTrue();
        Event(Key.A, KeyModifiers.None, b).Should().BeFalse();
        Event(Key.Delete, KeyModifiers.Alt, b).Should().BeFalse();
        Event(Key.Left, KeyModifiers.Meta, b).Should().BeFalse();
    }

    private static bool Event(Key key, KeyModifiers mods, EditorKeyBindings b)
    {
        var e = new KeyEventArgs { Key = key, KeyModifiers = mods };
        return b.TryGet(e, out _);
    }
}
