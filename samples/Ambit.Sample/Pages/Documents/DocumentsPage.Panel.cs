using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using SkiaSharp;

namespace Ambit.Sample.Pages.Documents;

public sealed partial class DocumentsPage
{
    private readonly TextBlock _fileValue = new() { TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150 };
    private readonly TextBlock _pagesValue = new();
    private readonly TextBlock _sizeValue = new();
    private readonly TextBlock _renderValue = new();
    private readonly TextBlock _zoomValue = new();
    private StackPanel _annotationList = null!;
    private TextBlock _annotationCount = null!;
    private TextBlock _message = null!;
    private string _listSelectionKey = string.Empty;

    private Control BuildPanel()
    {
        var hint = Ui.Body("Wheel zooms and the page re-renders sharper when you stop; right-drag pans. Page Up and Page Down turn pages.");
        hint.FontSize = Tokens.FontSmall;
        hint.LineHeight = 17;
        var documentCard = Ui.SectionCard("Document",
            hint,
            Ui.StatRow("File", _fileValue),
            Ui.StatRow("Pages", _pagesValue),
            Ui.StatRow("Page size", _sizeValue),
            Ui.StatRow("Rendered", _renderValue),
            Ui.StatRow("Zoom", _zoomValue));

        // Annotations on this page, topmost first, like the editor's layers.
        _annotationCount = Ui.Mono("0");
        _annotationCount.Foreground = Tokens.Muted;
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(_annotationCount, Dock.Right);
        header.Children.Add(_annotationCount);
        header.Children.Add(Ui.H2("On this page"));
        _annotationList = new StackPanel { Spacing = 2 };
        var listScroll = new ScrollViewer
        {
            Content = _annotationList,
            MaxHeight = 230,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        var annotationsCard = Ui.Card(new StackPanel { Children = { header, listScroll } }, 12);

        // Export
        var json = Ui.TextButton("export", "Annotations as JSON", () => _ = RunAsync(ExportJsonAsync), "Every page's shapes, as Ambit JSON per page");
        var png = Ui.TextButton("image", "This page as PNG", () => _ = RunAsync(ExportPngAsync), "The page at 150 DPI with the markup drawn on it");
        foreach (var button in new[] { json, png })
        {
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
        }

        _message = new TextBlock
        {
            FontSize = Tokens.FontSmall,
            FontWeight = FontWeight.SemiBold,
            Foreground = Tokens.Ink,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        };
        var exportCard = Ui.SectionCard("Export", json, png, _message);

        return Ui.PanelCards(documentCard, annotationsCard, exportCard);
    }

    private void UpdateDocumentInfo()
    {
        if (_document is not { } document)
        {
            _fileValue.Text = _pagesValue.Text = _sizeValue.Text = _renderValue.Text = "-";
            return;
        }

        _fileValue.Text = document.Name;
        ToolTip.SetTip(_fileValue, document.Name);
        _pagesValue.Text = $"{document.PageCount}  ·  {document.ByteCount / 1024.0:N0} KB";
        var (w, h) = document.PageSizes[Math.Min(_pageIndex, document.PageCount - 1)];
        _sizeValue.Text = PaperName(w, h);
        _renderValue.Text = _editor.BackgroundImage is { } bitmap ? $"{bitmap.Width} × {bitmap.Height}" : "-";
    }

    private void UpdateStatus() => _zoomValue.Text = $"{_editor.Zoom * 100:0}%";

    /// <summary>"A4 · 210 × 297 mm" for points.</summary>
    private static string PaperName(double widthPoints, double heightPoints)
    {
        var w = widthPoints * 25.4 / 72;
        var h = heightPoints * 25.4 / 72;
        bool Is(double a, double b) => (Math.Abs(w - a) < 2 && Math.Abs(h - b) < 2) || (Math.Abs(w - b) < 2 && Math.Abs(h - a) < 2);
        var name = Is(210, 297) ? "A4 · " : Is(215.9, 279.4) ? "Letter · " : Is(297, 420) ? "A3 · " : "";
        return $"{name}{w:0} × {h:0} mm";
    }

    // ── Annotation list ──────────────────────────────────────────────────────

    private void RebuildAnnotationList()
    {
        _annotationList.Children.Clear();
        var regions = _controller.Regions;
        var selected = new HashSet<Guid>(_controller.SelectedRegionIds);
        _listSelectionKey = string.Join(",", _controller.SelectedRegionIds);
        _annotationCount.Text = regions.Count.ToString();

        for (var i = regions.Count - 1; i >= 0; i--)
        {
            _annotationList.Children.Add(CreateRow(regions[i], selected.Contains(regions[i].Id)));
        }

        if (regions.Count == 0)
        {
            _annotationList.Children.Add(Ui.Body("Nothing on this page yet. Pick Highlight and drag over some text."));
        }
    }

    private void UpdateSelectionInList()
    {
        var key = string.Join(",", _controller.SelectedRegionIds);
        if (key != _listSelectionKey) RebuildAnnotationList();
    }

    /// <summary>Which document tool a shape looks like it came from, for its row in the list.</summary>
    private static (string Icon, string Name) Describe(IRegion region)
    {
        var style = region.Style;
        return region switch
        {
            TextRegion note => ("text", $"\u201C{note.Text}\u201D"),
            ArrowRegion arrow => ("arrow", arrow.TailAttachedRegionId is null ? "Arrow" : "Callout arrow"),
            PolylineRegion => ("polyline", "Pen"),
            PointRegion => ("point", "Marker"),
            RectangleRegion when style.FillOpacity >= 0.99 && style.FillColorHex is not null => ("redact", "Redaction"),
            RectangleRegion when style.FillColorHex is not null => ("highlight", "Highlight"),
            RectangleRegion => ("rectangle", "Box"),
            _ => ("rectangle", region.TypeId),
        };
    }

    private Control CreateRow(IRegion region, bool isSelected)
    {
        var id = region.Id;
        var (icon, name) = Describe(region);
        var swatchHex = region.Style.FillColorHex ?? region.Style.StrokeColorHex;
        var swatch = new Border
        {
            Width = 6,
            Height = 22,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.Parse(swatchHex)),
            BorderBrush = Tokens.Ink,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var glyph = Icons.Create(icon, 16);
        var label = new TextBlock
        {
            Text = name,
            FontSize = Tokens.FontBody,
            FontWeight = isSelected ? FontWeight.Bold : FontWeight.Medium,
            Foreground = Tokens.Ink,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), ColumnSpacing = 8 };
        row.Children.Add(swatch);
        Grid.SetColumn(glyph, 1);
        row.Children.Add(glyph);
        Grid.SetColumn(label, 2);
        row.Children.Add(label);

        var container = new Border
        {
            Padding = new Thickness(6, 4),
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
            var additive = e.KeyModifiers.HasFlag(KeyModifiers.Shift) || e.KeyModifiers.HasFlag(KeyModifiers.Control);
            if (additive) _controller.ToggleSelection(id);
            else _controller.Select(id);
        };
        return container;
    }

    // ── Export ───────────────────────────────────────────────────────────────

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            SetMessage($"Failed: {ex.Message}");
        }
    }

    private void SetMessage(string text)
    {
        _message.Text = text;
        _message.IsVisible = true;
    }

    /// <summary>
    /// { "document": ..., "pages": [ { "page": 1, "regions": [ Ambit JSON ] } ] }. Each page's shapes go through
    /// the library's source-generated AmbitJsonContext (reflection JSON is off in the trimmed browser build).
    /// </summary>
    private Task ExportJsonAsync()
    {
        if (_document is null) return Task.CompletedTask;

        var total = 0;
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("document", _document.Name);
            writer.WriteNumber("pageCount", _document.PageCount);
            writer.WriteStartArray("pages");
            foreach (var (index, regions) in _pages.OrderBy(p => p.Key))
            {
                if (regions.Count == 0) continue;
                var dtos = regions.Select(r => _typeRegistry.ToDto(r)).ToList();
                total += dtos.Count;
                writer.WriteStartObject();
                writer.WriteNumber("page", index + 1);
                writer.WritePropertyName("regions");
                JsonSerializer.Serialize(writer, dtos, AmbitJsonContext.Default.ListRegionDto);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        var name = Path.GetFileNameWithoutExtension(_document.Name) + ".annotations.json";
        return SaveAsync(buffer.ToArray(), name, "Ambit JSON", "*.json", $"{total} shapes as JSON", text: true);
    }

    /// <summary>The current page at 150 DPI with its markup drawn by the same renderer the canvas uses.</summary>
    private async Task ExportPngAsync()
    {
        if (_document is null) return;
        var document = _document;
        var page = _pageIndex;
        var width = (int)Math.Round(document.PageSizes[page].Width * 150 / 72);

        using var bitmap = await RenderAsync(page, width);
        if (bitmap is null) return;
        using (var canvas = new SKCanvas(bitmap))
        using (var renderer = SharedAssets.CreateRenderer())
        {
            renderer.EnableViewportCulling = false;
            renderer.Render(canvas, _controller.Regions, new RegionRenderState(), new PageTransform(bitmap.Width, bitmap.Height));
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var name = $"{Path.GetFileNameWithoutExtension(document.Name)}-page{page + 1}.png";
        await SaveAsync(data.ToArray(), name, "PNG image", "*.png", $"page {page + 1} as PNG", text: false);
    }

    private async Task SaveAsync(byte[] bytes, string fileName, string typeName, string pattern, string what, bool text)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider is { CanSave: true } storage)
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = fileName,
                FileTypeChoices = new[] { new FilePickerFileType(typeName) { Patterns = new[] { pattern } } },
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(bytes);
            SetMessage($"Saved {what}");
            return;
        }

        if (text && topLevel?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(System.Text.Encoding.UTF8.GetString(bytes));
            SetMessage($"Copied {what} to the clipboard");
            return;
        }

        SetMessage("No file picker here, so nothing was saved");
    }

    /// <summary>Maps normalised page coordinates onto a bitmap of the page.</summary>
    private sealed class PageTransform(double width, double height) : ICoordinateTransform
    {
        public ControlPoint ToControlSpace(NormalizedPoint point) => new(point.X * width, point.Y * height);

        public NormalizedPoint ToNormalizedSpace(ControlPoint point) => new(point.X / width, point.Y / height);
    }
}
