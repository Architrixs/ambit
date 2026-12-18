using System;
using System.Collections.Generic;
using System.Linq;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Ambit.Sample.Pages.Editor;

public sealed partial class EditorPage
{
    private static readonly (string Name, string Hex)[] Palette =
    {
        ("Blue", Tokens.BlueHex),
        ("Green", Tokens.GreenHex),
        ("Red", Tokens.RedHex),
        ("Yellow", Tokens.AccentHex),
        ("Ink", Tokens.InkHex),
        ("White", "#FFFFFF"),
    };

    private static readonly double[] Thicknesses = { 1.5, 2.5, 4, 6 };

    private StackPanel _layerList = null!;
    private TextBlock _layerCount = null!;
    private TextBlock _propertiesTitle = null!;
    private TextBlock _propertiesHint = null!;
    private StackPanel _labelSection = null!;
    private TextBox _labelBox = null!;
    private readonly List<Border> _swatches = new();
    private readonly List<RadioButton> _thicknessButtons = new();
    private CheckBox _dashedBox = null!;
    private CheckBox _lockAspectBox = null!;
    private StackPanel _arrowSection = null!;
    private readonly List<RadioButton> _arrowHeadButtons = new();
    private StackPanel _pointSection = null!;
    private readonly List<RadioButton> _markerButtons = new();
    private string _selectionKey = string.Empty;
    private bool _populating;

    private Control BuildSidePanel()
    {
        // Layers
        _layerCount = Ui.Mono("0");
        _layerCount.Foreground = Tokens.Muted;
        var layersHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(_layerCount, Dock.Right);
        layersHeader.Children.Add(_layerCount);
        layersHeader.Children.Add(Ui.H2("Layers"));

        _layerList = new StackPanel { Spacing = 2 };
        var layerScroll = new ScrollViewer
        {
            Content = _layerList,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        var layersBody = new DockPanel();
        DockPanel.SetDock(layersHeader, Dock.Top);
        layersBody.Children.Add(layersHeader);
        layersBody.Children.Add(layerScroll);
        var layersCard = Ui.Card(layersBody, 12);

        // Properties
        var propertiesCard = Ui.Card(BuildProperties(), 14);
        propertiesCard.Margin = new Thickness(0, 16, 0, 0);

        var grid = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        Grid.SetRow(propertiesCard, 1);
        grid.Children.Add(layersCard);
        grid.Children.Add(propertiesCard);
        layersCard.MinHeight = 140;
        return new Border { Padding = new Thickness(0, 0, 4, 4), Child = grid };
    }

    // ── Layers ───────────────────────────────────────────────────────────────

    private void RebuildLayers()
    {
        _layerList.Children.Clear();
        var regions = _controller.Regions;
        var selected = new HashSet<Guid>(_controller.SelectedRegionIds);
        _layerCount.Text = regions.Count.ToString();

        // Topmost first, like a drawing app.
        for (var i = regions.Count - 1; i >= 0; i--)
        {
            _layerList.Children.Add(CreateLayerRow(regions[i], selected.Contains(regions[i].Id)));
        }

        if (regions.Count == 0)
        {
            _layerList.Children.Add(Ui.Body("No shapes. Pick a tool and draw on the image."));
        }
    }

    private static string DisplayName(IRegion region) => region switch
    {
        _ when !string.IsNullOrWhiteSpace(region.Label) => region.Label!,
        TextRegion note => $"\u201C{note.Text}\u201D",
        _ => ToolName(region.TypeId),
    };

    private Control CreateLayerRow(IEditableRegion region, bool isSelected)
    {
        var id = region.Id;
        var hidden = _hidden.Contains(id);

        var swatch = new Border
        {
            Width = 6,
            Height = 22,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.Parse(region.Style.StrokeColorHex)),
            BorderBrush = Tokens.Ink,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var glyph = Icons.Create(IconFor(region.TypeId), 16);
        glyph.Opacity = hidden ? 0.4 : 1;
        var name = new TextBlock
        {
            Text = DisplayName(region),
            FontSize = Tokens.FontBody,
            FontWeight = isSelected ? FontWeight.Bold : FontWeight.Medium,
            Foreground = hidden ? Tokens.Muted : Tokens.Ink,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        row.Children.Add(swatch);
        Grid.SetColumn(glyph, 1);
        row.Children.Add(glyph);
        Grid.SetColumn(name, 2);
        row.Children.Add(name);

        if (region.GroupId is not null)
        {
            var badge = new Border
            {
                Background = Tokens.Surface,
                BorderBrush = Tokens.Ink,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "GRP", FontSize = Tokens.FontTiny, FontWeight = FontWeight.Bold, FontFamily = Tokens.Mono },
            };
            ToolTip.SetTip(badge, "Part of a group: selects and moves together");
            Grid.SetColumn(badge, 3);
            row.Children.Add(badge);
        }

        var eye = new ToggleButton { Content = Icons.Create(hidden ? "eye-off" : "eye", 16), IsChecked = !hidden };
        eye.Classes.Add("flat");
        ToolTip.SetTip(eye, hidden ? "Show" : "Hide");
        eye.Click += (_, _) =>
        {
            if (!_hidden.Remove(id)) _hidden.Add(id);
            _controller.InvalidateVisibility();
            RebuildLayers();
        };
        Grid.SetColumn(eye, 4);
        row.Children.Add(eye);

        var container = new Border
        {
            Padding = new Thickness(6, 3, 3, 3),
            CornerRadius = Tokens.ControlRadius,
            BorderThickness = Tokens.Border,
            BorderBrush = isSelected ? Tokens.Ink : Brushes.Transparent,
            Background = isSelected ? Tokens.Accent : Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = row,
        };
        container.PointerEntered += (_, _) => { if (!isSelected) container.Background = Tokens.Subtle; };
        container.PointerExited += (_, _) => { if (!isSelected) container.Background = Brushes.Transparent; };
        container.PointerPressed += (_, e) =>
        {
            if (e.Source is Visual v && IsInside(v, eye)) return;
            if (hidden) return; // hidden shapes cannot be selected
            var additive = e.KeyModifiers.HasFlag(KeyModifiers.Shift) || e.KeyModifiers.HasFlag(KeyModifiers.Control);
            if (additive) _controller.ToggleSelection(id);
            else _controller.Select(id);
        };
        return container;
    }

    private static bool IsInside(Visual visual, Visual ancestor)
    {
        for (Visual? v = visual; v is not null; v = v.GetVisualParent())
        {
            if (ReferenceEquals(v, ancestor)) return true;
        }

        return false;
    }

    // ── Properties ───────────────────────────────────────────────────────────

    private Control BuildProperties()
    {
        _propertiesTitle = Ui.H2("New shapes");
        _propertiesHint = Ui.Body("Nothing selected: these settings apply to the next shape you draw.");
        _propertiesHint.FontSize = Tokens.FontSmall;
        _propertiesHint.LineHeight = 17;

        // Label / text
        _labelBox = new TextBox { Watermark = "Label" };
        _labelBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { CommitLabel(); e.Handled = true; }
        };
        _labelBox.LostFocus += (_, _) => CommitLabel();
        var editOnCanvas = Ui.IconButton("text", "Edit on the canvas  (F2)", () => _controller.BeginTextEdit());
        var labelRow = new DockPanel();
        DockPanel.SetDock(editOnCanvas, Dock.Right);
        editOnCanvas.Margin = new Thickness(8, 0, 0, 0);
        labelRow.Children.Add(editOnCanvas);
        labelRow.Children.Add(_labelBox);
        _labelSection = Ui.Field("Label", labelRow);

        // Colour
        var swatchRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var (colorName, hex) in Palette)
        {
            var swatch = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = Tokens.ControlRadius,
                Background = new SolidColorBrush(Color.Parse(hex)),
                BorderBrush = Tokens.Ink,
                BorderThickness = Tokens.Border,
                Cursor = new Cursor(StandardCursorType.Hand),
                Tag = hex,
            };
            ToolTip.SetTip(swatch, colorName);
            swatch.PointerPressed += (_, _) => ApplyColor(hex);
            _swatches.Add(swatch);
            swatchRow.Children.Add(swatch);
        }

        // Stroke
        var thicknessRow = Segmented(_thicknessButtons, "thickness", Thicknesses.Select(t => t.ToString("0.#")).ToArray(), index =>
            ApplyStyle((s, _) => s.With(strokeThickness: Thicknesses[index])));

        _dashedBox = new CheckBox { Content = "Dashed" };
        _dashedBox.IsCheckedChanged += (_, _) =>
        {
            if (_populating) return;
            var dashed = _dashedBox.IsChecked == true;
            ApplyStyle((s, _) => s.With(strokeDashPattern: dashed ? new[] { 8.0, 5.0 } : null, clearStrokeDashPattern: !dashed));
        };
        _lockAspectBox = new CheckBox { Content = "Lock aspect" };
        _lockAspectBox.IsCheckedChanged += (_, _) => { if (!_populating) ApplyAspectLock(_lockAspectBox.IsChecked == true); };
        ToolTip.SetTip(_lockAspectBox, "Rectangles and ellipses keep their proportions while resizing");
        var checks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Children = { _dashedBox, _lockAspectBox } };

        // Arrow head
        var arrowRow = Segmented(_arrowHeadButtons, "arrowhead", new[] { "None", "Open", "Filled" }, index =>
            ApplyStyle((s, r) => r is ArrowRegion || _controller.SelectedRegionIds.Count == 0 ? s.With(arrowHeadStyle: (ArrowHeadStyle)index) : s));
        _arrowSection = Ui.Field("Arrow head", arrowRow);

        // Point marker
        var markerRow = Segmented(_markerButtons, "marker", new[] { "Dot", "Ring", "Cross", "Pin" }, index =>
            ApplyStyle((s, r) => r is PointRegion || _controller.SelectedRegionIds.Count == 0 ? s.With(pointMarkerShape: (PointMarkerShape)index) : s));
        _pointSection = Ui.Field("Point marker", markerRow);

        var note = new TextBlock
        {
            Text = "Colour and stroke edits rebuild the shape, which starts a new undo history.",
            FontSize = Tokens.FontTiny,
            Foreground = Tokens.Muted,
            TextWrapping = TextWrapping.Wrap,
        };

        return new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel { Spacing = 4, Children = { _propertiesTitle, _propertiesHint } },
                _labelSection,
                Ui.Field("Colour", swatchRow),
                Ui.Field("Stroke", thicknessRow),
                checks,
                _arrowSection,
                _pointSection,
                note,
            },
        };
    }

    private Control Segmented(List<RadioButton> into, string group, string[] labels, Action<int> onPick)
    {
        var grid = new UniformGrid { Rows = 1, Columns = labels.Length };
        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var button = new RadioButton
            {
                GroupName = $"{group}-{GetHashCode()}",
                Content = new TextBlock { Text = labels[i], FontSize = Tokens.FontSmall, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                Width = double.NaN,
                Height = 30,
                Margin = new Thickness(0, 0, i == labels.Length - 1 ? 3 : 6, 3),
            };
            button.Classes.Add("tool");
            button.IsCheckedChanged += (_, _) =>
            {
                if (!_populating && button.IsChecked == true) onPick(index);
            };
            into.Add(button);
            grid.Children.Add(button);
        }

        return grid;
    }

    /// <summary>
    /// Refreshes the properties panel. RenderStateChanged fires on hover and drag too, so unless forced this only
    /// does work when the selection actually changed.
    /// </summary>
    private void UpdateSelectionUi(bool force)
    {
        var ids = _controller.SelectedRegionIds;
        var key = string.Join(",", ids);
        if (!force && key == _selectionKey) return;
        var selectionChanged = key != _selectionKey;
        _selectionKey = key;
        if (selectionChanged && !force) RebuildLayers();

        var primary = _controller.SelectedRegionId is { } id ? FindRegion(id) : null;
        var style = primary?.Style ?? _controller.DefaultDrawStyle;

        _populating = true;
        try
        {
            if (primary is null)
            {
                _propertiesTitle.Text = "New shapes";
                _propertiesHint.Text = "Nothing selected: these settings apply to the next shape you draw.";
            }
            else
            {
                _propertiesTitle.Text = DisplayName(primary);
                _propertiesHint.Text = ids.Count > 1
                    ? $"{ToolName(primary.TypeId)} and {ids.Count - 1} more selected"
                    : ToolName(primary.TypeId);
            }

            _labelSection.IsVisible = primary is not null;
            if (primary is not null && !_labelBox.IsFocused)
            {
                ((TextBlock)((StackPanel)_labelSection).Children[0]).Text = primary is TextRegion ? "TEXT" : "LABEL";
                _labelBox.Text = primary is TextRegion t ? t.Text : primary.Label ?? string.Empty;
            }

            foreach (var swatch in _swatches)
            {
                var isCurrent = string.Equals((string)swatch.Tag!, style.StrokeColorHex, StringComparison.OrdinalIgnoreCase);
                swatch.BoxShadow = isCurrent ? Tokens.ShadowSmall : Tokens.ShadowNone;
                swatch.BorderThickness = isCurrent ? new Thickness(3) : Tokens.Border;
            }

            var nearest = Array.IndexOf(Thicknesses, Thicknesses.OrderBy(t => Math.Abs(t - style.StrokeThickness)).First());
            for (var i = 0; i < _thicknessButtons.Count; i++) _thicknessButtons[i].IsChecked = i == nearest;
            _dashedBox.IsChecked = style.StrokeDashPattern is { Length: > 0 };

            var aspectTargets = AspectTargets().ToList();
            _lockAspectBox.IsVisible = aspectTargets.Count > 0;
            _lockAspectBox.IsChecked = aspectTargets.Count > 0 && aspectTargets.All(r => r switch
            {
                RectangleRegion rect => rect.LockAspectRatio,
                EllipseRegion ellipse => ellipse.LockAspectRatio,
                _ => false,
            });

            _arrowSection.IsVisible = primary is null || primary is ArrowRegion;
            for (var i = 0; i < _arrowHeadButtons.Count; i++) _arrowHeadButtons[i].IsChecked = i == (int)style.ArrowHeadStyle;
            _pointSection.IsVisible = primary is null || primary is PointRegion;
            for (var i = 0; i < _markerButtons.Count; i++) _markerButtons[i].IsChecked = i == (int)style.PointMarkerShape;
        }
        finally
        {
            _populating = false;
        }
    }

    private IEnumerable<IEditableRegion> AspectTargets() =>
        _controller.SelectedRegionIds.Select(FindRegion).Where(r => r is RectangleRegion or EllipseRegion)!;

    private void CommitLabel()
    {
        if (_populating || _controller.SelectedRegionId is not { } id) return;
        // CommitText raises Modified (not Reset), so label edits are undoable.
        _controller.CommitText(id, _labelBox.Text);
    }

    private void ApplyColor(string hex) =>
        ApplyStyle((s, r) => r is TextRegion
            // A note's colour is its background; keep the text readable on it.
            ? s.With(strokeColorHex: hex, labelStyle: (s.LabelStyle ?? new LabelStyle { TextColorHex = Tokens.InkHex })
                .With(backgroundColorHex: hex, textColorHex: hex is Tokens.InkHex ? "#FFFFFF" : Tokens.InkHex))
            : s.With(strokeColorHex: hex, fillColorHex: hex));

    /// <summary>Applies a style change to the selection, or to the default draw style when nothing is selected.</summary>
    private void ApplyStyle(Func<RegionStyle, IEditableRegion?, RegionStyle> change)
    {
        if (_populating) return;
        if (_controller.SelectedRegionIds.Count == 0)
        {
            _controller.DefaultDrawStyle = change(_controller.DefaultDrawStyle, null);
            UpdateSelectionUi(force: true);
            return;
        }

        RestyleRegions(_controller.SelectedRegionIds, (style, region) => change(style, region));
    }

    private void ApplyAspectLock(bool locked)
    {
        foreach (var region in AspectTargets())
        {
            if (region is RectangleRegion rect) rect.LockAspectRatio = locked;
            else if (region is EllipseRegion ellipse) ellipse.LockAspectRatio = locked;
        }
    }
}
