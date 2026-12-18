using System;
using System.Collections.Generic;
using System.Linq;
using Ambit.Avalonia.Controls;
using Ambit.Avalonia.Rendering;
using Ambit.Sample.Extensibility;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;

namespace Ambit.Sample.Pages.Editor;

/// <summary>
/// The main showcase: a full editor with a tool bar, undo/redo, groups, layers with visibility, a properties
/// panel, JSON/GeoJSON import and export, and a status bar. Split over several partial files:
/// Toolbar, Panel (layers and properties), Files and StatusBar.
/// </summary>
public sealed partial class EditorPage : UserControl, IDisposable
{
    private readonly RegionEditorControl _editor;
    private readonly RegionEditController _controller;
    private readonly IRegionTypeRegistry _typeRegistry;
    private readonly RegionHistory _history;
    private readonly EditorKeyBindings _shortcuts = EditorKeyBindings.Default();
    private readonly HashSet<Guid> _hidden = new();
    private readonly DispatcherTimer _statusTimer;
    private readonly double _imageAspect;
    private int _autoLabelCounter;

    public EditorPage()
    {
        Background = Tokens.PageBackground;

        // 1. Registries. Circle, DirectionIndicator and CountBadge live in samples/Ambit.Sample/Extensibility:
        //    they are registered here to show that custom shapes need no library changes.
        _imageAspect = (double)SharedAssets.SchoenbrunnSKBitmap.Width / SharedAssets.SchoenbrunnSKBitmap.Height;
        var circleFactory = new CircleRegionFactory(_imageAspect);
        _typeRegistry = new RegionTypeRegistry().RegisterBuiltInTypes();
        _typeRegistry.Register(circleFactory);
        _typeRegistry.Register(new CountBadgeDecorationFactory());
        _typeRegistry.Register(new DirectionIndicatorDecorationFactory());

        var renderRegistry = new RegionRenderRegistry().RegisterBuiltInRenderers();
        renderRegistry.Register(new CircleRegionRenderer());
        renderRegistry.Register(new CountBadgeDecorationRenderer());
        renderRegistry.Register(new DirectionIndicatorDecorationRenderer());

        _controller = new RegionEditController
        {
            RegionTypeRegistry = _typeRegistry,
            DefaultDrawStyle = DemoScene.DefaultDrawStyle,
            IsRegionVisible = region => !_hidden.Contains(region.Id),
        };
        // Registering a tool for Circle puts it in DrawingTools.TypeIds, so it gets the next number key (9).
        _controller.DrawingTools.Register(new FactoryDrawingTool(circleFactory));

        _editor = new RegionEditorControl(_controller, new RegionOverlayRenderer(renderRegistry))
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            BackgroundImage = SharedAssets.SchoenbrunnSKBitmap,
            IsPanZoomEnabled = true,
            Shortcuts = _shortcuts,
        };

        _controller.SetRegions(DemoScene.Build());

        // 2. Our RegionsChanged handler is attached before the history, so labels we give new shapes are part of
        //    the same undo step (handlers run in subscription order).
        _controller.RegionsChanged += OnRegionsChanged;
        _controller.RenderStateChanged += OnRenderStateChanged;
        _history = new RegionHistory(_controller, _typeRegistry);
        _controller.History = _history;
        _history.Changed += OnHistoryChanged;
        _editor.PanZoomChanged += OnPanZoomChanged;

        // 3. Layout: tool bar over the canvas, layers/properties on the right, status bar along the bottom.
        var toolbar = BuildToolbar();
        var canvas = Ui.CanvasFrame(_editor);
        var panel = BuildSidePanel();
        var status = BuildStatusBar();

        var center = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        toolbar.Margin = new Thickness(0, 0, 0, 14);
        Grid.SetRow(canvas, 1);
        center.Children.Add(toolbar);
        center.Children.Add(canvas);

        var body = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,290"),
            RowDefinitions = new RowDefinitions("*,Auto"),
            Margin = new Thickness(18, 16, 20, 18),
        };
        panel.Margin = new Thickness(18, 0, 0, 0);
        status.Margin = new Thickness(0, 14, 0, 0);
        Grid.SetColumn(panel, 1);
        Grid.SetRow(status, 1);
        Grid.SetColumnSpan(status, 2);
        body.Children.Add(center);
        body.Children.Add(panel);
        body.Children.Add(status);
        Content = body;

        // Shortcuts work page-wide, not only while the canvas has focus (e.g. after clicking a tool button).
        AddHandler(KeyDownEvent, OnPageKeyDown, RoutingStrategies.Bubble);

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _statusTimer.Tick += (_, _) => UpdateStatus();
        _statusTimer.Start();

        RebuildLayers();
        UpdateSelectionUi(force: true);
        UpdateHistoryButtons();
        UpdateStatus();
    }

    private void OnPageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Source is TextBox) return;
        if (_shortcuts.TryGet(e, out var action) && _controller.Execute(action)) e.Handled = true;
    }

    private void OnRegionsChanged(object? sender, RegionsChangedEventArgs e)
    {
        if (e.Kind == RegionsChangeKind.Added) LabelNewZones(e.RegionIds);
        RebuildLayers();
        UpdateSelectionUi(force: true);
        UpdateStatus();
    }

    /// <summary>New closed shapes get a "Zone N" label. TrySetLabel changes the region in place, without a reset.</summary>
    private void LabelNewZones(IReadOnlyList<Guid> ids)
    {
        foreach (var id in ids)
        {
            var region = _controller.Regions.FirstOrDefault(r => r.Id == id);
            if (region is null || !string.IsNullOrEmpty(region.Label)) continue;
            if (region.TypeId is RectangleRegion.RectangleTypeId or EllipseRegion.EllipseTypeId
                or PolygonRegion.PolygonTypeId or CircleRegion.CircleTypeId)
            {
                region.TrySetLabel($"Zone {++_autoLabelCounter}");
            }
        }
    }

    private void OnRenderStateChanged(object? sender, EventArgs e)
    {
        SyncToolButtons();
        UpdateSelectionUi(force: false);
        UpdateStatus();
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => UpdateHistoryButtons();

    private void OnPanZoomChanged(object? sender, EventArgs e) => UpdateStatus();

    private IEditableRegion? FindRegion(Guid id) => _controller.Regions.FirstOrDefault(r => r.Id == id);

    /// <summary>
    /// Rebuilds the given regions with a new style. Style is immutable on a region and the controller has no
    /// "replace one region" call, so this goes through SetRegions; that is a Reset, which starts a new undo history.
    /// </summary>
    private void RestyleRegions(IEnumerable<Guid> ids, Func<RegionStyle, IEditableRegion, RegionStyle> restyle)
    {
        var targets = new HashSet<Guid>(ids);
        if (targets.Count == 0) return;

        var selection = _controller.SelectedRegionIds.ToList();
        var regions = _controller.Regions.Select(region =>
        {
            if (!targets.Contains(region.Id)) return region;
            var dto = _typeRegistry.ToDto(region);
            return _typeRegistry.CreateRegion(new RegionDto
            {
                Id = dto.Id,
                TypeId = dto.TypeId,
                Vertices = dto.Vertices,
                Decorations = dto.Decorations,
                Style = restyle(dto.Style, region),
                Label = dto.Label,
                Properties = dto.Properties,
                GroupId = dto.GroupId,
                SchemaVersion = dto.SchemaVersion,
            });
        }).ToList();

        _controller.SetRegions(regions);
        foreach (var id in selection) _controller.Select(id, additive: true);
    }

    public void Dispose()
    {
        _statusTimer.Stop();
        RemoveHandler(KeyDownEvent, OnPageKeyDown);
        _editor.PanZoomChanged -= OnPanZoomChanged;
        _history.Changed -= OnHistoryChanged;
        _history.Dispose();
        _controller.RegionsChanged -= OnRegionsChanged;
        _controller.RenderStateChanged -= OnRenderStateChanged;
        _editor.Dispose();
    }
}
