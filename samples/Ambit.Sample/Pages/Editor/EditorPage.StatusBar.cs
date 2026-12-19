using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ambit.Sample.Pages.Editor;

public sealed partial class EditorPage
{
    private TextBlock _statusTool = null!;
    private TextBlock _statusSelected = null!;
    private TextBlock _statusShapes = null!;
    private TextBlock _statusZoom = null!;
    private TextBlock _statusRender = null!;
    private TextBlock _statusMessage = null!;
    private DateTime _messageUntil;

    private Control BuildStatusBar()
    {
        _statusTool = Value();
        _statusSelected = Value();
        _statusShapes = Value();
        _statusZoom = Value();
        _statusRender = Value();
        _statusMessage = new TextBlock
        {
            FontSize = Tokens.FontSmall,
            FontWeight = FontWeight.SemiBold,
            Foreground = Tokens.Ink,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var help = new Button
        {
            Content = new TextBlock { Text = "?", FontWeight = FontWeight.Bold, FontSize = Tokens.FontBody },
            Width = 30,
            Height = 26,
            Padding = new Thickness(0),
            Flyout = new Flyout { Content = BuildCheatSheet(), Placement = PlacementMode.TopEdgeAlignedRight },
        };
        ToolTip.SetTip(help, "Keyboard and mouse shortcuts");

        var items = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 18,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Item("Tool", _statusTool),
                Item("Selected", _statusSelected),
                Item("Shapes", _statusShapes),
                Item("Zoom", _statusZoom),
                Item("Last render", _statusRender),
            },
        };

        var dock = new DockPanel();
        DockPanel.SetDock(help, Dock.Right);
        DockPanel.SetDock(items, Dock.Left);
        _statusMessage.Margin = new Thickness(18, 0, 12, 0);
        _statusMessage.HorizontalAlignment = HorizontalAlignment.Right;
        dock.Children.Add(help);
        dock.Children.Add(items);
        dock.Children.Add(_statusMessage);

        return new NeoBorder
        {
            Background = Tokens.Surface,
            BorderBrush = Tokens.Ink,
            BorderThickness = Tokens.Border,
            CornerRadius = Tokens.ControlRadius,
            Shadow = Tokens.ShadowControl,
            Padding = new Thickness(12, 5, 6, 5),
            Margin = new Thickness(0, 0, 4, 4),
            Child = dock,
        };

        static TextBlock Value() => new()
        {
            FontFamily = Tokens.Mono,
            FontSize = Tokens.FontSmall,
            FontWeight = FontWeight.Bold,
            Foreground = Tokens.Ink,
            VerticalAlignment = VerticalAlignment.Center,
        };

        static Control Item(string label, TextBlock value) => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = label, FontSize = Tokens.FontSmall, Foreground = Tokens.Muted, VerticalAlignment = VerticalAlignment.Center },
                value,
            },
        };
    }

    private void UpdateStatus()
    {
        if (_statusTool is null) return; // still building the page
        _statusTool.Text = ToolName(_controller.ActiveDrawTypeId);
        _statusSelected.Text = _controller.SelectedRegionIds.Count.ToString(CultureInfo.InvariantCulture);
        _statusShapes.Text = _controller.Regions.Count.ToString(CultureInfo.InvariantCulture);
        _statusZoom.Text = $"{_editor.Zoom * 100:0}%";
        _statusRender.Text = $"{_editor.LastRenderTimeMs:0.00} ms";
        if (_statusMessage.Text is { Length: > 0 } && DateTime.UtcNow > _messageUntil) _statusMessage.Text = string.Empty;
    }

    private void ShowMessage(string message)
    {
        _statusMessage.Text = message;
        _messageUntil = DateTime.UtcNow.AddSeconds(5);
    }

    // ── Cheat sheet ──────────────────────────────────────────────────────────

    /// <summary>Built from EditorKeyBindings.Default(), so it always matches what the editor really does.</summary>
    private Control BuildCheatSheet()
    {
        var rows = new List<(string Action, List<string> Keys)>();
        void AddKey(string action, string key)
        {
            var row = rows.FirstOrDefault(r => r.Action == action);
            if (row.Keys is null) rows.Add((action, new List<string> { key }));
            else if (!row.Keys.Contains(key)) row.Keys.Add(key);
        }

        foreach (var (gesture, action) in _shortcuts.Bindings)
        {
            var key = FormatGesture(gesture);
            switch (action.Command)
            {
                case EditorCommand.ActivateTool:
                    AddKey("Drawing tool (toolbar order)", "1-9");
                    break;
                case EditorCommand.NudgeLeft or EditorCommand.NudgeRight or EditorCommand.NudgeUp or EditorCommand.NudgeDown:
                    AddKey("Nudge selection", "Arrows");
                    break;
                case EditorCommand.NudgeLeftLarge or EditorCommand.NudgeRightLarge or EditorCommand.NudgeUpLarge or EditorCommand.NudgeDownLarge:
                    AddKey("Nudge x10", "Shift+Arrows");
                    break;
                default:
                    AddKey(CommandName(action.Command), key);
                    break;
            }
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowSpacing = 6, ColumnSpacing = 18 };
        var r = 0;
        void AddRow(string action, IEnumerable<string> keys)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock { Text = action, FontSize = Tokens.FontSmall, Foreground = Tokens.Ink, VerticalAlignment = VerticalAlignment.Center };
            var caps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Right };
            foreach (var k in keys) caps.Children.Add(Ui.Kbd(k));
            Grid.SetRow(label, r);
            Grid.SetRow(caps, r);
            Grid.SetColumn(caps, 1);
            grid.Children.Add(label);
            grid.Children.Add(caps);
            r++;
        }

        foreach (var (action, keys) in rows) AddRow(action, keys);

        var mouse = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowSpacing = 6, ColumnSpacing = 18 };
        var mouseRows = new[]
        {
            ("Zoom", "Wheel"),
            ("Pan", "Right-drag"),
            ("Add to selection", "Shift+Click"),
            ("Marquee select", "Drag empty area"),
            ("Finish polygon / polyline", "Double-click"),
            ("Edit text or label", "Double-click"),
        };
        for (var i = 0; i < mouseRows.Length; i++)
        {
            mouse.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock { Text = mouseRows[i].Item1, FontSize = Tokens.FontSmall, VerticalAlignment = VerticalAlignment.Center };
            var cap = Ui.Kbd(mouseRows[i].Item2);
            cap.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetRow(label, i);
            Grid.SetRow(cap, i);
            Grid.SetColumn(cap, 1);
            mouse.Children.Add(label);
            mouse.Children.Add(cap);
        }

        return new StackPanel
        {
            Spacing = 10,
            Width = 340,
            Children =
            {
                Ui.H2("Shortcuts"),
                Ui.Body("Read from EditorKeyBindings.Default(). They work while the editor page is focused."),
                grid,
                Ui.Rule(),
                Ui.Eyebrow("Mouse"),
                mouse,
            },
        };
    }

    private static string CommandName(EditorCommand command) => command switch
    {
        EditorCommand.Delete => "Delete selection",
        EditorCommand.Cancel => "Cancel / clear selection",
        EditorCommand.CommitDrawing => "Finish shape",
        EditorCommand.SelectAll => "Select all",
        EditorCommand.ClearSelection => "Clear selection",
        EditorCommand.Group => "Group",
        EditorCommand.Ungroup => "Ungroup",
        EditorCommand.SelectTool => "Select tool",
        EditorCommand.EditText => "Edit text or label",
        EditorCommand.Undo => "Undo",
        EditorCommand.Redo => "Redo",
        _ => command.ToString(),
    };

    private static string FormatGesture(KeyGesture gesture)
    {
        var parts = new List<string>();
        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        if (gesture.KeyModifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
        parts.Add(gesture.Key switch
        {
            Key.Escape => "Esc",
            Key.Delete => "Del",
            >= Key.D0 and <= Key.D9 => ((int)(gesture.Key - Key.D0)).ToString(CultureInfo.InvariantCulture),
            _ => gesture.Key.ToString(),
        });
        return string.Join("+", parts);
    }
}
