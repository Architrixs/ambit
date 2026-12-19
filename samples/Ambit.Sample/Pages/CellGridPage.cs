using Ambit.Avalonia.Controls;
using Ambit.Sample.Theme;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Ambit.Sample.Pages;

/// <summary>Cell painting: drag over a grid laid on the image to paint or erase cells.</summary>
public sealed class CellGridPage : UserControl
{
    private readonly RegionEditorControl _editor;
    private readonly RegionEditController _controller;
    private readonly TextBlock _selectedValue = new();
    private readonly TextBlock _gridValue = new();
    private readonly TextBlock _totalValue = new();

    public CellGridPage()
    {
        Background = Tokens.PageBackground;

        _controller = new RegionEditController
        {
            CellGrid = new CellGrid(9, 16), // 9 rows, 16 columns: the image's 16:9 shape
            IsCellPaintMode = true,
        };

        // Pan/zoom (wheel, right-drag) works alongside painting (left-drag), so Fit has something to undo.
        _editor = new RegionEditorControl(_controller, SharedAssets.CreateRenderer())
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            BackgroundImage = SharedAssets.CameraFeedSKBitmap,
            IsPanZoomEnabled = true,
        };

        var toolbar = Ui.Toolbar(
            Ui.BarButton("clear", "Clear selection", ClearCells),
            Ui.VRule(),
            Ui.IconButton("fit", "Fit image to the canvas", () => _editor.FitToCanvas()));

        var columns = new Slider { Minimum = 4, Maximum = 64, Value = 16, TickFrequency = 1, IsSnapToTickEnabled = true };
        var rows = new Slider { Minimum = 4, Maximum = 64, Value = 9, TickFrequency = 1, IsSnapToTickEnabled = true };
        void Resize()
        {
            _controller.SelectedCells.Clear();
            _controller.CellGrid = new CellGrid((int)rows.Value, (int)columns.Value);
            _controller.CancelActiveOperation();
            _editor.InvalidateVisual();
            UpdateStats();
        }
        columns.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) Resize(); };
        rows.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) Resize(); };

        var panel = Ui.PanelCards(
            Ui.InfoCard("Paint cells",
                "Hover for a live preview, then drag over cells to paint them; drag from a painted cell to erase. " +
                "Wheel zooms, right-drag pans."),
            Ui.SectionCard("Grid",
                Ui.SliderField("Columns", columns, v => $"{v:0}"),
                Ui.SliderField("Rows", rows, v => $"{v:0}")),
            Ui.SectionCard("Selection",
                Ui.StatRow("Painted cells", _selectedValue),
                Ui.StatRow("Grid", _gridValue),
                Ui.StatRow("Total cells", _totalValue)));

        Content = Ui.PageShell("Cell grid", "Paint and erase grid cells over the image.", toolbar, Ui.CanvasFrame(_editor), panel);

        _controller.CellsChanged += (_, _) => UpdateStats();
        UpdateStats();
    }

    private void ClearCells()
    {
        _controller.SelectedCells.Clear();
        _controller.CancelActiveOperation();
        _editor.InvalidateVisual();
        UpdateStats();
    }

    private void UpdateStats()
    {
        var grid = _controller.CellGrid;
        _selectedValue.Text = _controller.SelectedCells.Count.ToString("N0");
        _gridValue.Text = grid is null ? "-" : $"{grid.Columns} × {grid.Rows}";
        _totalValue.Text = grid is null ? "-" : (grid.Columns * grid.Rows).ToString("N0");
    }
}
