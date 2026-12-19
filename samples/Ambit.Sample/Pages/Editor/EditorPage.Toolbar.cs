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
        var items = new List<Control>();

        _selectTool = CreateToolButton(null, "V");
        _selectTool.IsChecked = true;
        items.Add(_selectTool);

        // Read the order from the controller: it is also the order of the number-key shortcuts.
        var typeIds = _controller.DrawingTools.TypeIds;
        for (var i = 0; i < typeIds.Count; i++)
        {
            var key = i < 9 ? (i + 1).ToString() : null;
            var button = CreateToolButton(typeIds[i], key);
            _toolButtons[typeIds[i]] = button;
            items.Add(button);
        }

        _undoButton = Ui.IconButton("undo", "Undo  (Ctrl+Z)", () => _history.Undo());
        _redoButton = Ui.IconButton("redo", "Redo  (Ctrl+Y or Ctrl+Shift+Z)", () => _history.Redo());
        var group = Ui.IconButton("group", "Group selection  (Ctrl+G)", () => _controller.GroupSelected());
        var ungroup = Ui.IconButton("ungroup", "Ungroup  (Ctrl+Shift+G)", () => _controller.UngroupSelected());
        var delete = Ui.IconButton("delete", "Delete selection  (Del)", () => _controller.DeleteSelected());
        delete.Classes.Add("danger");
        var fit = Ui.IconButton("fit", "Fit image to the canvas", () => _editor.FitToCanvas());

        // Flat list so a narrow window wraps button by button rather than in two big blocks.
        items.AddRange(new Control[] { Ui.VRule(), _undoButton, _redoButton, Ui.VRule(), group, ungroup, delete, Ui.VRule(), fit, BuildFileButton() });
        return Ui.Toolbar(items.ToArray());
    }

    private RadioButton CreateToolButton(string? typeId, string? shortcut)
    {
        var button = Ui.ToolButton(IconFor(typeId), ToolName(typeId), GroupName, shortcut);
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
