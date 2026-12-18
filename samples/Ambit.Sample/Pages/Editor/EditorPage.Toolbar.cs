using System.Collections.Generic;
using Ambit.Sample.Extensibility;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ambit.Sample.Pages.Editor;

public sealed partial class EditorPage
{
    private const string GroupName = "editor-tools";
    private readonly Dictionary<string, RadioButton> _toolButtons = new();
    private RadioButton _selectTool = null!;
    private Button _undoButton = null!;
    private Button _redoButton = null!;
    private bool _syncingTools;

    /// <summary>Display names for tool type ids; anything unknown is title-cased.</summary>
    internal static string ToolName(string? typeId) => typeId switch
    {
        null => "Select",
        RectangleRegion.RectangleTypeId => "Rectangle",
        EllipseRegion.EllipseTypeId => "Ellipse",
        PolygonRegion.PolygonTypeId => "Polygon",
        PolylineRegion.PolylineTypeId => "Polyline",
        LineRegion.LineTypeId => "Line",
        PointRegion.PointTypeId => "Point",
        ArrowRegion.ArrowTypeId => "Arrow",
        TextRegion.TextTypeId => "Text note",
        CircleRegion.CircleTypeId => "Circle (custom)",
        _ => typeId.Length > 0 ? char.ToUpperInvariant(typeId[0]) + typeId[1..] : typeId,
    };

    internal static string IconFor(string? typeId) =>
        typeId is null ? "select" : Icons.Has(typeId) ? typeId : "rectangle";

    private Control BuildToolbar()
    {
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };

        _selectTool = CreateToolButton(null, "V");
        _selectTool.IsChecked = true;
        tools.Children.Add(_selectTool);

        // Read the order from the controller: it is also the order of the number-key shortcuts.
        var typeIds = _controller.DrawingTools.TypeIds;
        for (var i = 0; i < typeIds.Count; i++)
        {
            var key = i < 9 ? (i + 1).ToString() : null;
            var button = CreateToolButton(typeIds[i], key);
            _toolButtons[typeIds[i]] = button;
            tools.Children.Add(button);
        }

        _undoButton = Ui.IconButton("undo", "Undo  (Ctrl+Z)", () => _history.Undo());
        _redoButton = Ui.IconButton("redo", "Redo  (Ctrl+Y or Ctrl+Shift+Z)", () => _history.Redo());
        var group = Ui.IconButton("group", "Group selection  (Ctrl+G)", () => _controller.GroupSelected());
        var ungroup = Ui.IconButton("ungroup", "Ungroup  (Ctrl+Shift+G)", () => _controller.UngroupSelected());
        var delete = Ui.IconButton("delete", "Delete selection  (Del)", () => _controller.DeleteSelected());
        delete.Classes.Add("danger");
        var fit = Ui.IconButton("fit", "Fit image to the canvas", () => _editor.FitToCanvas());

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { _undoButton, _redoButton, Ui.VRule(), group, ungroup, delete, Ui.VRule(), fit, BuildFileButton() },
        };

        var wrap = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 10 };
        wrap.Children.Add(tools);
        wrap.Children.Add(Ui.VRule());
        wrap.Children.Add(actions);
        foreach (var child in wrap.Children) child.VerticalAlignment = VerticalAlignment.Center;

        // Bottom/right padding leaves room for the buttons' hard shadows.
        return new Border { Padding = new Thickness(0, 0, 4, 4), Child = wrap };
    }

    private RadioButton CreateToolButton(string? typeId, string? shortcut)
    {
        var face = new Grid();
        face.Children.Add(new ContentControl
        {
            Content = Icons.Create(IconFor(typeId)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (shortcut is not null)
        {
            face.Children.Add(new TextBlock
            {
                Text = shortcut,
                FontFamily = Tokens.Mono,
                FontSize = Tokens.FontTiny,
                FontWeight = FontWeight.Bold,
                Foreground = Tokens.Ink,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 3, 0),
                LineHeight = 12,
            });
        }

        var button = new RadioButton { GroupName = GroupName, Content = face };
        button.Classes.Add("tool");
        ToolTip.SetTip(button, shortcut is null ? ToolName(typeId) : $"{ToolName(typeId)}  ({shortcut})");
        button.IsCheckedChanged += (_, _) =>
        {
            if (_syncingTools || button.IsChecked != true) return;
            _controller.ActiveDrawTypeId = typeId;
            UpdateStatus();
        };
        return button;
    }

    /// <summary>Number keys, V and Esc change the tool behind the UI's back; follow them.</summary>
    private void SyncToolButtons()
    {
        var active = _controller.ActiveDrawTypeId;
        var target = active is not null && _toolButtons.TryGetValue(active, out var b) ? b : _selectTool;
        if (target.IsChecked == true) return;
        _syncingTools = true;
        try
        {
            target.IsChecked = true;
        }
        finally
        {
            _syncingTools = false;
        }
    }

    private void UpdateHistoryButtons()
    {
        _undoButton.IsEnabled = _history.CanUndo;
        _redoButton.IsEnabled = _history.CanRedo;
    }
}
