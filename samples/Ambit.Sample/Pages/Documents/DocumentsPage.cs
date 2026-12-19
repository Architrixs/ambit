using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Ambit.Avalonia.Controls;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SkiaSharp;

namespace Ambit.Sample.Pages.Documents;

/// <summary>
/// Annotating real PDFs: pages are rendered with PDFium (PDFtoImage) and shown as the editor's background, and
/// each page keeps its own shapes. Shapes are normalised to the page, so they stay put when the page is
/// re-rendered sharper after a zoom. Split over two files: this one (canvas, tools, pages, rendering) and Panel.
/// </summary>
public sealed partial class DocumentsPage : UserControl, IDisposable
{
    private enum Tool { Select, Highlight, Redact, Note, Arrow, Rectangle, Pen }

    private static readonly (Tool Tool, string Icon, string Name, string? TypeId, RegionStyle? Style)[] Tools =
    {
        (Tool.Select, "select", "Select and edit", null, null),
        (Tool.Highlight, "highlight", "Highlight", RectangleRegion.RectangleTypeId, DocumentScene.Highlight),
        (Tool.Redact, "redact", "Redact", RectangleRegion.RectangleTypeId, DocumentScene.Redact),
        (Tool.Note, "text", "Note (click to place, then type)", TextRegion.TextTypeId, DocumentScene.Note),
        (Tool.Arrow, "arrow", "Arrow (start on a note to attach it)", ArrowRegion.ArrowTypeId, DocumentScene.Arrow),
        (Tool.Rectangle, "rectangle", "Box", RectangleRegion.RectangleTypeId, DocumentScene.Box),
        (Tool.Pen, "polyline", "Pen (click points, double-click or Enter to finish)", PolylineRegion.PolylineTypeId, DocumentScene.Pen),
    };

    /// <summary>How far past the fitted page size a zoomed render may go, and the longest side it may have.</summary>
    private static readonly double MaxRenderZoom = OperatingSystem.IsBrowser() ? 2 : 4;
    private static readonly int MaxRenderSide = OperatingSystem.IsBrowser() ? 4000 : 8000;

    private readonly RegionEditorControl _editor;
    private readonly RegionEditController _controller;
    private readonly IRegionTypeRegistry _typeRegistry;
    private readonly Dictionary<Tool, RadioButton> _toolButtons = new();
    private readonly Dictionary<int, List<IEditableRegion>> _pages = new();
    private readonly DispatcherTimer _renderDebounce;
    private readonly Border _canvasMessage;
    private Button _prevButton = null!;
    private Button _nextButton = null!;
    private TextBlock _pageLabel = null!;
    private Tool _tool = Tool.Select;
    private bool _syncingTools;

    private PdfDocument? _document;
    private int _pageIndex;
    private int _renderGeneration;
    private bool _rendering;
    private bool _disposed;

    public DocumentsPage()
    {
        Background = Tokens.PageBackground;

        _typeRegistry = new RegionTypeRegistry().RegisterBuiltInTypes();
        _controller = new RegionEditController
        {
            RegionTypeRegistry = _typeRegistry,
            DefaultDrawStyle = DocumentScene.Highlight,
        };
        _controller.DrawingTools.Register(new DocumentNoteTool());

        // The tools here are style + shape pairs, so the number keys (which pick plain shape types) are unbound.
        var shortcuts = EditorKeyBindings.Default();
        for (var i = 1; i <= 9; i++) shortcuts.Unbind(new KeyGesture(Key.D0 + i));

        _editor = new RegionEditorControl(_controller, SharedAssets.CreateRenderer())
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsPanZoomEnabled = true,
            Shortcuts = shortcuts,
        };

        _canvasMessage = new Border
        {
            IsVisible = false,
            Background = Tokens.Paper,
            Padding = new Thickness(24),
        };
        var canvasHost = new Grid { Background = Tokens.Subtle, Children = { _editor, _canvasMessage } };

        _renderDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _renderDebounce.Tick += (_, _) =>
        {
            _renderDebounce.Stop();
            _ = RefreshRenderAsync();
        };
        _editor.PanZoomChanged += OnViewChanged;
        _editor.SizeChanged += OnViewChanged;
        _controller.RegionsChanged += OnRegionsChanged;
        _controller.RenderStateChanged += OnRenderStateChanged;

        var toolbar = BuildToolbar();
        var panel = BuildPanel();
        Content = Ui.PageShell("Documents", "Mark up real PDFs: highlight, redact, add notes. Each page keeps its own shapes.",
            toolbar, Ui.CanvasFrame(canvasHost, Tokens.Subtle), panel);

        OpenBundledSample();
    }

    // ── Toolbar ──────────────────────────────────────────────────────────────

    private Control BuildToolbar()
    {
        var items = new List<Control>();
        foreach (var (tool, icon, name, _, _) in Tools)
        {
            var button = Ui.ToolButton(icon, name, "document-tools");
            var current = tool;
            button.IsCheckedChanged += (_, _) =>
            {
                if (!_syncingTools && button.IsChecked == true) SetTool(current);
            };
            _toolButtons[tool] = button;
            items.Add(button);
        }

        _toolButtons[Tool.Select].IsChecked = true;

        var delete = Ui.IconButton("delete", "Delete selection  (Del)", () => _controller.DeleteSelected());
        delete.Classes.Add("danger");

        _prevButton = Ui.IconButton("prev", "Previous page  (Page Up)", () => _ = GoToPageAsync(_pageIndex - 1));
        _nextButton = Ui.IconButton("next", "Next page  (Page Down)", () => _ = GoToPageAsync(_pageIndex + 1));
        _pageLabel = new TextBlock
        {
            FontFamily = Tokens.Mono,
            FontSize = Tokens.FontBody,
            FontWeight = FontWeight.SemiBold,
            Foreground = Tokens.Ink,
            MinWidth = 76,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var fit = Ui.IconButton("fit", "Fit the page to the canvas", () => _editor.FitToCanvas());
        var open = Ui.BarButton("open", "Open PDF", () => _ = OpenPdfAsync(), "Open a PDF from your computer");

        items.AddRange(new Control[] { Ui.VRule(), delete, Ui.VRule(), _prevButton, _pageLabel, _nextButton, Ui.VRule(), fit, open });

        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Handled || e.Source is TextBox) return;
            if (e.Key == Key.PageDown) { _ = GoToPageAsync(_pageIndex + 1); e.Handled = true; }
            else if (e.Key == Key.PageUp) { _ = GoToPageAsync(_pageIndex - 1); e.Handled = true; }
        }, global::Avalonia.Interactivity.RoutingStrategies.Bubble);

        return Ui.Toolbar(items.ToArray());
    }

    private void SetTool(Tool tool)
    {
        _tool = tool;
        var entry = Tools.First(t => t.Tool == tool);
        _controller.CancelActiveOperation();
        if (entry.Style is not null) _controller.DefaultDrawStyle = entry.Style;
        _controller.ActiveDrawTypeId = entry.TypeId;
        UpdateStatus();
    }

    /// <summary>Esc and V drop back to selecting behind the toolbar's back; follow them.</summary>
    private void OnRenderStateChanged(object? sender, EventArgs e)
    {
        if (_controller.ActiveDrawTypeId is null && _tool != Tool.Select)
        {
            _tool = Tool.Select;
            _syncingTools = true;
            try
            {
                _toolButtons[Tool.Select].IsChecked = true;
            }
            finally
            {
                _syncingTools = false;
            }
        }

        UpdateSelectionInList();
    }

    private void OnRegionsChanged(object? sender, RegionsChangedEventArgs e)
    {
        // Modified changes shapes in place; only adds, removes and resets change the page's list.
        if (e.Kind != RegionsChangeKind.Modified) _pages[_pageIndex] = _controller.Regions.ToList();
        RebuildAnnotationList();
        UpdateStatus();
    }

    // ── Documents and pages ──────────────────────────────────────────────────

    private void OpenBundledSample()
    {
        try
        {
            using var stream = SharedAssets.OpenAsset("Assets/sample.pdf");
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var document = PdfDocument.Load("sample.pdf", memory.ToArray());

            _pages.Clear();
            for (var i = 0; i < document.PageCount; i++) _pages[i] = DocumentScene.SamplePage(i);
            ShowDocument(document);
        }
        catch (Exception ex)
        {
            ShowCanvasMessage(ex);
        }
    }

    private async Task OpenPdfAsync()
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is not { CanOpen: true })
        {
            SetMessage("This platform has no file picker");
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            Title = "Open a PDF",
            FileTypeFilter = new[] { new FilePickerFileType("PDF document") { Patterns = new[] { "*.pdf" }, MimeTypes = new[] { "application/pdf" } } },
        });
        if (files.Count == 0) return;

        try
        {
            byte[] bytes;
            await using (var stream = await files[0].OpenReadAsync())
            using (var memory = new MemoryStream())
            {
                await stream.CopyToAsync(memory);
                bytes = memory.ToArray();
            }

            var document = PdfDocument.Load(files[0].Name, bytes);
            _pages.Clear();
            ShowDocument(document);
            SetMessage($"Opened {document.Name}");
        }
        catch (Exception ex)
        {
            SetMessage($"Could not open the PDF: {ex.Message}");
        }
    }

    /// <summary>Shows a newly opened document at page 1. The first render is synchronous so the page never flashes empty.</summary>
    private void ShowDocument(PdfDocument document)
    {
        _document = document;
        _pageIndex = 0;
        _renderGeneration++;
        var bitmap = RenderNow(0, InitialWidth(document, 0));
        ApplyPage(0, bitmap);
        UpdateDocumentInfo();
        ScheduleRender(immediate: true);
    }

    private async Task GoToPageAsync(int index)
    {
        if (_document is null || index < 0 || index >= _document.PageCount || index == _pageIndex) return;

        var generation = ++_renderGeneration;
        var bitmap = await RenderAsync(index, TargetWidth(index, zoom: 1));
        if (bitmap is null) return;
        if (generation != _renderGeneration || _disposed)
        {
            bitmap.Dispose();
            return;
        }

        ApplyPage(index, bitmap);
    }

    /// <summary>Swaps in a page: its bitmap, its shapes and a fitted view, all at once.</summary>
    private void ApplyPage(int index, SKBitmap? bitmap)
    {
        _controller.CancelActiveOperation();
        _controller.ClearSelection();
        _pageIndex = index;
        if (!_pages.TryGetValue(index, out var regions)) _pages[index] = regions = new List<IEditableRegion>();
        _controller.SetRegions(regions);
        _editor.ResetPanZoom();
        if (bitmap is not null) SwapBitmap(bitmap);

        _prevButton.IsEnabled = index > 0;
        _nextButton.IsEnabled = _document is not null && index < _document.PageCount - 1;
        _pageLabel.Text = _document is null ? "-" : $"{index + 1} / {_document.PageCount}";
        RebuildAnnotationList();
        UpdateDocumentInfo();
        UpdateStatus();
    }

    // ── Rendering ────────────────────────────────────────────────────────────

    private void OnViewChanged(object? sender, EventArgs e)
    {
        UpdateStatus();
        ScheduleRender(immediate: false);
    }

    private void ScheduleRender(bool immediate)
    {
        _renderDebounce.Stop();
        _renderDebounce.Interval = TimeSpan.FromMilliseconds(immediate ? 30 : 220);
        _renderDebounce.Start();
    }

    /// <summary>Re-renders the current page when the on-screen size has drifted from the bitmap's size.</summary>
    private async Task RefreshRenderAsync()
    {
        if (_document is null || _disposed) return;
        if (_rendering)
        {
            ScheduleRender(immediate: false);
            return;
        }

        var target = TargetWidth(_pageIndex, _editor.Zoom);
        var current = _editor.BackgroundImage?.Width ?? 0;
        if (current > 0 && Math.Abs(target - current) <= current * 0.12) return;

        var generation = ++_renderGeneration;
        var page = _pageIndex;
        var bitmap = await RenderAsync(page, target);
        if (bitmap is null) return;
        if (generation != _renderGeneration || page != _pageIndex || _disposed)
        {
            bitmap.Dispose();
            return;
        }

        SwapBitmap(bitmap);
        UpdateDocumentInfo();
    }

    /// <summary>
    /// Renders off the UI thread on desktop. The browser build is single-threaded, so there it yields once (to let
    /// the UI paint) and renders inline.
    /// </summary>
    private async Task<SKBitmap?> RenderAsync(int pageIndex, int width)
    {
        var document = _document;
        if (document is null) return null;
        _rendering = true;
        try
        {
            if (OperatingSystem.IsBrowser())
            {
                await Task.Yield();
                return RenderNow(pageIndex, width);
            }

            return await Task.Run(() => RenderNow(pageIndex, width, document));
        }
        catch (Exception ex)
        {
            SetMessage($"Render failed: {ex.Message}");
            return null;
        }
        finally
        {
            _rendering = false;
        }
    }

    private SKBitmap RenderNow(int pageIndex, int width, PdfDocument? document = null)
    {
        document ??= _document!;
        var watch = Stopwatch.StartNew();
        var bitmap = document.Render(pageIndex, width);
        // One line per render; the browser check greps the console for it.
        Console.WriteLine($"[Documents] page {pageIndex + 1} rendered at {bitmap.Width}x{bitmap.Height} in {watch.ElapsedMilliseconds} ms");
        return bitmap;
    }

    /// <summary>
    /// The bitmap width that maps one bitmap pixel to one device pixel at <paramref name="zoom"/>, capped at
    /// <see cref="MaxRenderZoom"/> times the fitted size and <see cref="MaxRenderSide"/> on the long side.
    /// </summary>
    private int TargetWidth(int pageIndex, double zoom)
    {
        var document = _document!;
        var (w, h) = document.PageSizes[pageIndex];
        var aspect = w / h;
        var bounds = _editor.Bounds.Size;
        if (bounds.Width < 2 || bounds.Height < 2) return InitialWidth(document, pageIndex);

        var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        var fitted = Math.Min(bounds.Width, bounds.Height * aspect) * scaling;
        var width = fitted * Math.Min(Math.Max(zoom, 1), MaxRenderZoom);
        width = Math.Min(width, Math.Min(MaxRenderSide, MaxRenderSide * aspect));
        return Math.Max(200, (int)Math.Round(width));
    }

    /// <summary>Before the canvas has a size: about 96 DPI, enough to lay out the page.</summary>
    private static int InitialWidth(PdfDocument document, int pageIndex) =>
        Math.Clamp((int)Math.Round(document.PageSizes[pageIndex].Width * 96 / 72), 200, 1600);

    /// <summary>
    /// Shows a new background bitmap. The old one may still be in use by a frame being drawn on the render thread,
    /// so it is disposed a little later rather than straight away.
    /// </summary>
    private void SwapBitmap(SKBitmap bitmap)
    {
        var old = _editor.BackgroundImage;
        _editor.BackgroundImage = bitmap;
        if (old is not null) DispatcherTimer.RunOnce(old.Dispose, TimeSpan.FromSeconds(2));
    }

    private void ShowCanvasMessage(Exception ex)
    {
        Console.WriteLine($"[Documents] PDF rendering unavailable: {ex}");
        var inner = ex;
        while (inner.InnerException is not null) inner = inner.InnerException;
        _canvasMessage.Child = new StackPanel
        {
            Spacing = 10,
            MaxWidth = 460,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Icons.Create("document", 40),
                Ui.H2(OperatingSystem.IsBrowser() ? "PDF rendering needs the desktop app" : "PDF rendering is not available"),
                Ui.Body("PDFium could not be loaded here, so pages cannot be rendered. The other pages of the showcase still work."),
                Ui.Mono($"{inner.GetType().Name}: {inner.Message}", Tokens.FontTiny),
            },
        };
        ((TextBlock)((StackPanel)_canvasMessage.Child).Children[3]).TextWrapping = TextWrapping.Wrap;
        _canvasMessage.IsVisible = true;
        _pageLabel.Text = "-";
        _prevButton.IsEnabled = _nextButton.IsEnabled = false;
    }

    public void Dispose()
    {
        _disposed = true;
        _renderDebounce.Stop();
        _editor.PanZoomChanged -= OnViewChanged;
        _editor.SizeChanged -= OnViewChanged;
        _controller.RegionsChanged -= OnRegionsChanged;
        _controller.RenderStateChanged -= OnRenderStateChanged;
        var bitmap = _editor.BackgroundImage;
        _editor.Dispose();
        if (bitmap is not null) DispatcherTimer.RunOnce(bitmap.Dispose, TimeSpan.FromSeconds(2));
    }
}
