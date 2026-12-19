using Ambit.Avalonia.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;
using System;
using System.Collections.Generic;

namespace Ambit.Avalonia.Controls;

/// <summary>
/// An interactive layer that renders regions, decorations, labels, and selection handles,
/// while bridging pointer events to a <see cref="RegionEditController"/>.
/// </summary>
public class RegionDrawingLayer : AmbitLayer, IDisposable
{
    private readonly RegionEditController _controller;
    private readonly RegionOverlayRenderer _renderer;
    private readonly DrawOperation _drawOperation;
    private readonly bool _ownsRenderer;
    private int _contentVersion;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegionDrawingLayer"/> class.
    /// </summary>
    /// <param name="controller">The interaction controller to drive.</param>
    /// <param name="renderer">An optional pre-configured renderer.</param>
    public RegionDrawingLayer(RegionEditController controller, RegionOverlayRenderer? renderer = null, bool ownsRenderer = true)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _controller = controller;
        _renderer = renderer ?? new RegionOverlayRenderer();
        _ownsRenderer = renderer is null || ownsRenderer;
        _drawOperation = new DrawOperation(this);
        Focusable = true;

        _controller.RenderStateChanged += OnControllerRenderStateChanged;
        // SetRegions, undo/redo and other host-driven changes only raise RegionsChanged, so redraw on that too.
        _controller.RegionsChanged += OnControllerRenderStateChanged;
        _controller.CursorChanged += OnControllerCursorChanged;
        this.DoubleTapped += OnDoubleTappedEvent;
    }

    /// <summary>
    /// Gets the interaction controller managed by this layer.
    /// </summary>
    public RegionEditController Controller => _controller;

    /// <inheritdoc />
    public override void OnViewerTransformChanged(ICoordinateTransform transform)
    {
        base.OnViewerTransformChanged(transform);
        _controller.CoordinateTransform = transform;
        _controller.ContentAspectRatio = RenderingUtilities.GetContentAspectRatio(transform);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.Custom(_drawOperation);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var point = e.GetPosition(this);
        var properties = e.GetCurrentPoint(this).Properties;
        var isRightOrMiddle = properties.IsRightButtonPressed || properties.IsMiddleButtonPressed;

        if (isRightOrMiddle)
        {
            base.OnPointerPressed(e);
            return;
        }

        // Take keyboard focus on click so shortcuts reach OnKeyDown.
        Focus();

        // Always let the controller decide — it handles deselection when clicking background
        // with no hover target (background press clears the selection).
        _controller.OnPointerPressed(new ControlPoint(point.X, point.Y), ToKind(e.Pointer.Type), ToModifiers(e.KeyModifiers));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var point = e.GetPosition(this);
        _controller.OnPointerMoved(new ControlPoint(point.X, point.Y), ToKind(e.Pointer.Type));
        base.OnPointerMoved(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var point = e.GetPosition(this);
        _controller.OnPointerReleased(new ControlPoint(point.X, point.Y), ToKind(e.Pointer.Type));
        base.OnPointerReleased(e);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (!e.Handled && Parent is AmbitViewer viewer)
        {
            viewer.RaiseEvent(e);
        }
    }

    private void OnDoubleTappedEvent(object? sender, TappedEventArgs e)
    {
        var point = e.GetPosition(this);
        _controller.OnPointerDoubleTapped(new ControlPoint(point.X, point.Y), ToKind(e.Pointer?.Type ?? PointerType.Mouse));
        e.Handled = true;
    }

    /// <summary>
    /// Gets or sets the keyboard shortcut map. <see langword="null"/> or an empty map turns shortcuts off.
    /// </summary>
    public EditorKeyBindings? Shortcuts { get; set; } = EditorKeyBindings.Default();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Shortcuts is not { Count: > 0 } bindings) return;

        if (bindings.TryGet(e, out var action) && _controller.Execute(action))
        {
            e.Handled = true;
        }
    }

    private void OnControllerRenderStateChanged(object? sender, EventArgs e)
    {
        _contentVersion++;
        InvalidateVisual();
    }

    private static InputModifiers ToModifiers(KeyModifiers keys)
    {
        var result = InputModifiers.None;
        if (keys.HasFlag(KeyModifiers.Shift)) result |= InputModifiers.Shift;
        if (keys.HasFlag(KeyModifiers.Control) || keys.HasFlag(KeyModifiers.Meta)) result |= InputModifiers.Ctrl;
        if (keys.HasFlag(KeyModifiers.Alt)) result |= InputModifiers.Alt;
        return result;
    }

    private static PointerKind ToKind(PointerType type) => type switch
    {
        PointerType.Touch => PointerKind.Touch,
        PointerType.Pen => PointerKind.Pen,
        _ => PointerKind.Mouse,
    };

    private void OnControllerCursorChanged(object? sender, EditorCursor cursor)
    {
        Cursor = cursor switch
        {
            EditorCursor.SizeAll => new Cursor(StandardCursorType.SizeAll),
            EditorCursor.Hand => new Cursor(StandardCursorType.Hand),
            EditorCursor.Cross => new Cursor(StandardCursorType.Cross),
            EditorCursor.SizeNorthSouth => new Cursor(StandardCursorType.SizeNorthSouth),
            EditorCursor.SizeWestEast => new Cursor(StandardCursorType.SizeWestEast),
            EditorCursor.SizeNorthwestSoutheast => new Cursor(StandardCursorType.TopLeftCorner),
            EditorCursor.SizeNortheastSouthwest => new Cursor(StandardCursorType.TopRightCorner),
            EditorCursor.Arrow => new Cursor(StandardCursorType.Arrow),
            _ => Cursor.Default,
        };
    }

    public void Dispose()
    {
        _controller.RenderStateChanged -= OnControllerRenderStateChanged;
        _controller.RegionsChanged -= OnControllerRenderStateChanged;
        _controller.CursorChanged -= OnControllerCursorChanged;
        this.DoubleTapped -= OnDoubleTappedEvent;
        if (_ownsRenderer)
        {
            _renderer.Dispose();
        }
    }

    // Reused buffer to avoid per-frame List<IRegion> alloc during drawing.
    private IRegion[] _drawBuffer = Array.Empty<IRegion>();
    private IReadOnlyList<IRegion> GetRegionsWithDrawing(IRegion? drawing, IReadOnlyList<IEditableRegion> regions)
    {
        if (drawing is null) return regions;
        if (_drawBuffer.Length != regions.Count + 1) _drawBuffer = new IRegion[regions.Count + 1];
        for (var i = 0; i < regions.Count; i++) _drawBuffer[i] = regions[i];
        _drawBuffer[regions.Count] = drawing;
        return new ArraySegment<IRegion>(_drawBuffer, 0, regions.Count + 1);
    }

    private sealed class DrawOperation : ICustomDrawOperation
    {
        private readonly RegionDrawingLayer _layer;

        public DrawOperation(RegionDrawingLayer layer)
        {
            _layer = layer;
        }

        public Rect Bounds => new(_layer.Bounds.Size);
        public void Dispose() { }
        public bool Equals(ICustomDrawOperation? other) => false;
        public bool HitTest(Point p) => Bounds.Contains(p);

        public void Render(ImmediateDrawingContext context)
        {
            var transform = _layer.Transform ?? _layer._controller.CoordinateTransform;
            if (transform == null) return;

            var leaseFeature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (leaseFeature == null) return;

            using var lease = leaseFeature.Lease();
            var canvas = lease.SkCanvas;
            canvas.Save();

            var regions = _layer.GetRegionsWithDrawing(_layer._controller.DrawingRegion, _layer._controller.Regions);
            var state = _layer._controller.BuildRenderState();
            // The full layer bounds, not the (possibly dirty-rect) clip, so cached layers stay complete.
            _layer._renderer.Render(canvas, regions, state, transform, new SKRect(0f, 0f, (float)Bounds.Width, (float)Bounds.Height));

            canvas.Restore();
        }
    }
}
