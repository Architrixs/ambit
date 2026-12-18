using Ambit.Avalonia.Heatmaps;
using Ambit.Avalonia.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using System;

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

    /// <inheritdoc />
    public void Dispose()
    {
        _drawingLayer.Dispose();
        _cellGridLayer.Dispose();
        _heatmapLayer.Dispose();
        _renderer.Dispose();
    }
}
