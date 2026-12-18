using System;
using System.Collections.Generic;
using Ambit.Avalonia.Controls;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace Ambit.Sample.Pages;

public sealed class PerformanceBenchmarkPage : UserControl, IDisposable
{
    private static readonly int[] Counts = { 50, 200, 1000, 2500, 5000 };

    private readonly RegionEditorControl _editor;
    private readonly RegionEditController _controller;
    private readonly ComboBox _countBox;
    private readonly CheckBox _animateBox;
    private readonly TextBlock _shapesValue = new();
    private readonly TextBlock _fpsValue = new();
    private readonly TextBlock _renderValue = new();
    private readonly TextBlock _allocValue = new();
    private readonly DispatcherTimer _timer;
    private long _lastAllocated;
    private DateTime _lastTick;
    private int _frames;
    private double _phase;
    private bool _disposed;

    public PerformanceBenchmarkPage()
    {
        Background = Tokens.PageBackground;

        _controller = new RegionEditController();
        _editor = new RegionEditorControl(_controller)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            BackgroundImage = SharedAssets.SchoenbrunnSKBitmap,
            IsPanZoomEnabled = true,
        };

        _countBox = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = Array.ConvertAll(Counts, c => $"{c:N0} shapes"),
            SelectedIndex = 1,
        };

        var generate = Ui.TextButton("play", "Generate", GenerateRegions);
        generate.Classes.Add("primary");
        generate.HorizontalAlignment = HorizontalAlignment.Stretch;
        var clear = Ui.TextButton("clear", "Clear", ResetCanvas);
        clear.HorizontalAlignment = HorizontalAlignment.Stretch;

        _animateBox = new CheckBox { Content = "Animate zoom (stress)" };
        _animateBox.IsCheckedChanged += (_, _) =>
        {
            if (_animateBox.IsChecked == true) RequestFrame();
            else _editor.FitToCanvas();
        };

        var stats = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Ui.StatRow("Shapes", _shapesValue),
                Ui.StatRow("Frames / s", _fpsValue),
                Ui.StatRow("Last render", _renderValue),
                Ui.StatRow("Allocated / s", _allocValue),
            },
        };

        var side = new StackPanel
        {
            Spacing = 16,
            Children =
            {
                Ui.PageHeader("Benchmark", "Stress test", "Fill the canvas with shapes, then pan, zoom or animate and watch the numbers."),
                Ui.Card(new StackPanel
                {
                    Spacing = 10,
                    Children = { Ui.Field("How many", _countBox), generate, clear, _animateBox },
                }),
                Ui.Card(new StackPanel { Spacing = 10, Children = { Ui.H2("Live numbers"), stats } }),
                Ui.Body("Frames / s counts UI frames only while 'Animate zoom' runs; an idle canvas does not redraw. " +
                        "Allocated / s is the whole process (GC.GetTotalAllocatedBytes), including this readout, so it is never exactly 0."),
            },
        };

        Content = Ui.SidePanelLayout(Ui.Scroll(side), Ui.CanvasFrame(_editor), 280);

        _lastAllocated = GC.GetTotalAllocatedBytes(false);
        _lastTick = DateTime.UtcNow;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateStats();
        _timer.Start();

        GenerateRegions();
    }

    private void RequestFrame()
    {
        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ =>
        {
            if (_disposed || _animateBox.IsChecked != true) return;
            _frames++;
            _phase += 0.03;
            _editor.Zoom = 1.6 + Math.Sin(_phase) * 0.55;
            RequestFrame();
        });
    }

    private void UpdateStats()
    {
        var now = DateTime.UtcNow;
        var seconds = Math.Max(0.001, (now - _lastTick).TotalSeconds);
        var allocated = GC.GetTotalAllocatedBytes(false);
        var perSecond = (allocated - _lastAllocated) / seconds;
        _lastAllocated = allocated;
        _lastTick = now;

        _shapesValue.Text = _controller.Regions.Count.ToString("N0");
        _fpsValue.Text = _animateBox.IsChecked == true ? $"{_frames / seconds:0}" : "idle";
        _renderValue.Text = $"{_editor.LastRenderTimeMs:0.00} ms";
        _allocValue.Text = perSecond >= 1024 * 1024 ? $"{perSecond / (1024 * 1024):0.0} MB" : $"{perSecond / 1024:0.0} KB";
        _frames = 0;
    }

    private void ResetCanvas()
    {
        _controller.SetRegions(Array.Empty<IEditableRegion>());
        _editor.InvalidateVisual();
        UpdateStats();
    }

    private void GenerateRegions()
    {
        var random = new Random(1337);
        var count = Counts[Math.Clamp(_countBox.SelectedIndex, 0, Counts.Length - 1)];
        var hexColors = new[] { Tokens.BlueHex, Tokens.GreenHex, Tokens.RedHex, Tokens.AccentHex, Tokens.InkHex };
        var newRegions = new List<IEditableRegion>(count);

        for (var i = 0; i < count; i++)
        {
            var shapeType = random.Next(4);
            var cx = 0.02 + random.NextDouble() * 0.85;
            var cy = 0.02 + random.NextDouble() * 0.85;
            var w = 0.02 + random.NextDouble() * 0.1;
            var h = 0.02 + random.NextDouble() * 0.1;
            var color = hexColors[random.Next(hexColors.Length)];
            var style = new RegionStyle { StrokeColorHex = color, StrokeThickness = 2.0, FillColorHex = color, FillOpacity = 0.15 };
            var label = $"Shape {i + 1}";
            IEditableRegion region = shapeType switch
            {
                0 => new RectangleRegion(new NormalizedPoint(cx, cy), new NormalizedPoint(cx + w, cy + h), style, label: label),
                1 => new EllipseRegion(new NormalizedPoint(cx, cy), new NormalizedPoint(cx + w, cy + h), style, label: label),
                2 => new LineRegion(new NormalizedPoint(cx, cy), new NormalizedPoint(cx + w, cy + h), style, label: label),
                _ => new PolygonRegion(new[] { new NormalizedPoint(cx, cy), new NormalizedPoint(cx + w, cy), new NormalizedPoint(cx + w / 2d, cy + h) }, style, label: label),
            };
            newRegions.Add(region);
        }

        _controller.SetRegions(newRegions);
        _editor.FitToCanvas();
        _editor.InvalidateVisual();
        _shapesValue.Text = count.ToString("N0");
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Stop();
        _editor.Dispose();
    }
}
