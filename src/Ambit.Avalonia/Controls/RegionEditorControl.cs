using Ambit.Avalonia.Heatmaps;
using Ambit.Avalonia.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Linq;

namespace Ambit.Avalonia.Controls;

/// <summary>
/// An interactive Avalonia control that bridges pointer events to a <see cref="RegionEditController"/>
/// and renders the region collection using a layer-based <see cref="AmbitViewer"/> architecture.
/// </summary>
public sealed class RegionEditorControl : AmbitViewer, IDisposable
{
    private readonly RegionEditController _controller;
    private readonly RegionOverlayRenderer _renderer;
    private readonly RegionDrawingLayer _drawingLayer;
    private readonly CellGridLayer _cellGridLayer;
    private readonly HeatmapOverlayLayer _heatmapLayer;
    private TextBox? _textEditor;
    private Guid _textEditId;

    /// <summary>
    /// Gets the duration of the last render pass in milliseconds.
    /// </summary>
    public double LastRenderTimeMs => _renderer.LastRenderTimeMs;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegionEditorControl"/> class.
    /// </summary>
    /// <param name="controller">The interaction controller to drive.</param>
    /// <param name="renderer">An optional pre-configured renderer.</param>
    public RegionEditorControl(RegionEditController controller, RegionOverlayRenderer? renderer = null)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _controller = controller;

        _renderer = renderer ?? new RegionOverlayRenderer();

        // Visibility is set once, on the controller; the renderer follows it (and any filter it already had).
        var rendererFilter = _renderer.IsVisible;
        _renderer.IsVisible = region =>
            (_controller.IsRegionVisible?.Invoke(region) ?? true) && (rendererFilter?.Invoke(region) ?? true);
        _heatmapLayer = new HeatmapOverlayLayer(_renderer, ownsRenderer: false);
        _cellGridLayer = new CellGridLayer(_controller, _renderer, ownsRenderer: false);
        _drawingLayer = new RegionDrawingLayer(_controller, _renderer, ownsRenderer: false);

        // Add layers in Z-order: Heatmap -> CellGrid -> RegionDrawing
        Children.Add(_heatmapLayer);
        Children.Add(_cellGridLayer);
        Children.Add(_drawingLayer);

        // Real font metrics for text notes; the controller and the renderer share one measurer so bounds match drawing.
        _controller.TextMeasurer = _renderer.TextMeasurer;
        _controller.TextEditRequested += OnTextEditRequested;
    }

    /// <summary>
    /// Gets the interaction controller managed by this control.
    /// </summary>
    public RegionEditController Controller => _controller;

    /// <summary>
    /// Gets or sets the heatmap layer rendered over the editor canvas.
    /// </summary>
    public HeatmapLayer? Heatmap
    {
        get => _heatmapLayer.Heatmap;
        set => _heatmapLayer.Heatmap = value;
    }

    /// <summary>
    /// Gets or sets the keyboard shortcuts, active while the editor has focus. Defaults to <see cref="EditorKeyBindings.Default"/>;
    /// set <see langword="null"/> or an empty map to turn shortcuts off.
    /// </summary>
    public EditorKeyBindings? Shortcuts
    {
        get => _drawingLayer.Shortcuts;
        set => _drawingLayer.Shortcuts = value;
    }

    private void OnTextEditRequested(object? sender, TextEditRequestedEventArgs e)
    {
        var transform = _controller.CoordinateTransform;
        if (transform is null) return;

        EndTextEdit(commit: true);

        var topLeft = transform.ToControlSpace(new NormalizedPoint(e.Bounds.Left, e.Bounds.Top));
        var bottomRight = transform.ToControlSpace(new NormalizedPoint(e.Bounds.Right, e.Bounds.Bottom));
        var origin = transform.ToControlSpace(new NormalizedPoint(0d, 0d));
        var unit = transform.ToControlSpace(new NormalizedPoint(1d, 1d));
        var region = _controller.Regions.FirstOrDefault(r => r.Id == e.RegionId);
        var note = region as TextRegion;

        var fontSize = note is null ? 14d : Math.Max(8d, note.FontSize * Math.Abs(unit.Y - origin.Y));
        var width = note?.MaxWidth is { } wrap
            ? wrap * Math.Abs(unit.X - origin.X)
            : Math.Max(Math.Abs(bottomRight.X - topLeft.X) + fontSize, 120d);

        // Type in the note's own colours, so the editor looks like the note it replaces.
        var background = new SolidColorBrush(Color.Parse(note?.BackgroundColorHex ?? "#E61E293B"));
        var foreground = new SolidColorBrush(Color.Parse(note is not null && note.BackgroundColorHex is not null ? note.TextColorHex : "#FFFFFF"));
        var editor = new TextBox
        {
            Text = e.CurrentText,
            AcceptsReturn = true,
            TextWrapping = note?.MaxWidth is null && note is not null ? TextWrapping.NoWrap : TextWrapping.Wrap,
            FontSize = fontSize,
            Padding = new Thickness(2),
            MinWidth = width,
            MaxWidth = note?.MaxWidth is not null ? width : double.PositiveInfinity,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(Math.Min(topLeft.X, bottomRight.X) - 3d, Math.Min(topLeft.Y, bottomRight.Y) - 3d, 0d, 0d),
            Background = background,
            Foreground = foreground,
            CaretBrush = foreground,
            BorderThickness = new Thickness(1),
            BorderBrush = foreground,
        };
        editor.Classes.Add("ambit-text-editor");
        // Themes restyle a focused or hovered TextBox through these resources, which would win over the brushes above
        // (Fluent turns the box light while typing, hiding light text). Pin them to the note's colours.
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused" })
            editor.Resources[key] = background;
        foreach (var key in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
            editor.Resources[key] = foreground;
        foreach (var key in new[] { "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused" })
            editor.Resources[key] = foreground;
        // Tunnel so Enter and Esc are ours before the TextBox consumes them; the editor's shortcuts never see these keys.
        editor.AddHandler(KeyDownEvent, OnTextEditorKeyDown, RoutingStrategies.Tunnel);
        editor.LostFocus += OnTextEditorLostFocus;

        _textEditId = e.RegionId;
        _textEditor = editor;
        Children.Add(editor);
        Dispatcher.UIThread.Post(() =>
        {
            if (_textEditor != editor) return;
            editor.Focus();
            editor.SelectAll();
        }, DispatcherPriority.Input);
    }

    private void OnTextEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            EndTextEdit(commit: false);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            EndTextEdit(commit: true);
            e.Handled = true;
        }
    }

    private void OnTextEditorLostFocus(object? sender, RoutedEventArgs e) => EndTextEdit(commit: true);

    private void EndTextEdit(bool commit)
    {
        var editor = _textEditor;
        if (editor is null) return;

        _textEditor = null;
        var text = editor.Text;
        editor.LostFocus -= OnTextEditorLostFocus;
        editor.RemoveHandler(KeyDownEvent, OnTextEditorKeyDown);
        Children.Remove(editor);
        _drawingLayer.Focus();
        if (commit) _controller.CommitText(_textEditId, text);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _controller.TextEditRequested -= OnTextEditRequested;
        _drawingLayer.Dispose();
        _cellGridLayer.Dispose();
        _heatmapLayer.Dispose();
        _renderer.Dispose();
    }
}
