using System;
using System.IO;
using Ambit.Avalonia.Controls;
using Ambit.Avalonia.Heatmaps;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Ambit.Sample.Theme;

#if DESKTOP
using Avalonia.FFmpegVideoPlayer;
#endif

namespace Ambit.Sample.Pages;

public sealed class VideoPlaybackPage : UserControl, IDisposable
{
    private const double VideoWidth  = 1920;
    private const double VideoHeight = 1080;
    private const int HeatmapRows = 8;
    private const int HeatmapCols = 8;

    private readonly RegionEditorControl _editor;
    private readonly RegionEditController _controller;
    private readonly Grid _canvasContainer;
    private readonly CellGrid _cellGrid = new(12, 16);

    private readonly Slider _intensitySlider;
    private readonly Slider _opacitySlider;
    private readonly ToggleButton _cellPaintToggle;
    private readonly TextBlock _shapesValue = new();
    private readonly TextBlock _cellsValue = new();
    private Control? _tempFallbackImage;
    private Control? _tempFallbackOverlay;
    private double _heatmapPhase;
    private DispatcherTimer? _heatmapTimer;

#if DESKTOP
    private readonly VideoPlayerControl? _videoPlayer;
#endif

    public VideoPlaybackPage()
    {
        _controller = new RegionEditController();

        _editor = new RegionEditorControl(_controller, SharedAssets.CreateRenderer())
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment   = VerticalAlignment.Stretch,
            IsPanZoomEnabled    = true,
            ContentSize         = new Size(VideoWidth, VideoHeight),
        };

        // 1. Initial annotation shapes
        var zoneStyle     = new RegionStyle { StrokeColorHex = "#10B981", FillColorHex = "#10B981", FillOpacity = 0.15 };
        var tripwireStyle = new RegionStyle { StrokeColorHex = "#F59E0B", StrokeThickness = 3.0 };

        _controller.SetRegions(new IEditableRegion[]
        {
            new RectangleRegion(new NormalizedPoint(0.10, 0.40), new NormalizedPoint(0.45, 0.90), zoneStyle,     label: "Lane 1 Target Zone"),
            new RectangleRegion(new NormalizedPoint(0.55, 0.40), new NormalizedPoint(0.90, 0.90), zoneStyle,     label: "Lane 2 Target Zone"),
            new LineRegion     (new NormalizedPoint(0.15, 0.65), new NormalizedPoint(0.85, 0.65), tripwireStyle, label: "ANPR Speed Limit Gate"),
        });

        // 2. Toolbar: tools, cell painting and view actions.
        const string toolGroup = "video-tools";
        var selectMode = Ui.ToolButton("select", "Select and edit", toolGroup);
        var rectMode   = Ui.ToolButton("rectangle", "Draw a zone", toolGroup);
        var lineMode   = Ui.ToolButton("line", "Draw a tripwire line", toolGroup);
        selectMode.IsChecked = true;

        _cellPaintToggle = Ui.ToggleIcon("grid", "Paint cells: drag over the video to paint or erase grid cells");

        void PickTool(string? typeId)
        {
            _controller.ActiveDrawTypeId = typeId;
            if (typeId is not null) _cellPaintToggle.IsChecked = false;
        }
        selectMode.IsCheckedChanged += (_, _) => { if (selectMode.IsChecked == true) PickTool(null); };
        rectMode  .IsCheckedChanged += (_, _) => { if (rectMode  .IsChecked == true) PickTool(RectangleRegion.RectangleTypeId); };
        lineMode  .IsCheckedChanged += (_, _) => { if (lineMode  .IsChecked == true) PickTool(LineRegion.LineTypeId); };

        _cellPaintToggle.IsCheckedChanged += (_, _) =>
        {
            if (_cellPaintToggle.IsChecked == true)
            {
                _controller.CellGrid = _cellGrid;
                _controller.IsCellPaintMode = true;
                _controller.ActiveDrawTypeId = null;
                selectMode.IsChecked = true;
            }
            else
            {
                _controller.IsCellPaintMode = false;
            }
        };

        var clearButton = Ui.IconButton("clear", "Clear zones and cells", () =>
        {
            _controller.SetRegions(Array.Empty<IEditableRegion>());
            _controller.SelectedCells.Clear();
            _controller.CancelActiveOperation();
            UpdateStats();
        });
        clearButton.Classes.Add("danger");

        var toolbar = Ui.Toolbar(
            selectMode, rectMode, lineMode,
            Ui.VRule(),
            _cellPaintToggle,
            Ui.VRule(),
            Ui.IconButton("fit", "Fit video to the canvas", () => _editor.FitToCanvas()),
            clearButton);

        // Right panel: what this shows, the heatmap controls and live counts.
        _intensitySlider = new Slider { Minimum = 0, Maximum = 255, Value = 180 };
        _intensitySlider.ValueChanged += (_, _) => UpdateHeatmap();
        _opacitySlider = new Slider { Minimum = 0, Maximum = 1, Value = 0.65 };
        _opacitySlider.ValueChanged += (_, _) => UpdateHeatmap();

        var panel = Ui.PanelCards(
            Ui.InfoCard("Live overlay",
                "Zones, a tripwire and painted cells sit over playing video and follow it through pan and zoom. " +
                "Wheel zooms, right-drag pans."),
            Ui.SectionCard("Heatmap",
                Ui.SliderField("Intensity", _intensitySlider, v => $"{v:0}"),
                Ui.SliderField("Opacity", _opacitySlider, v => $"{v:P0}")),
            Ui.SectionCard("Overlay",
                Ui.StatRow("Shapes", _shapesValue),
                Ui.StatRow("Painted cells", _cellsValue)));

        _controller.RegionsChanged += (_, _) => UpdateStats();
        _controller.CellsChanged += (_, _) => UpdateStats();
        UpdateStats();

        // 3. Right canvas: video layer + editor overlay
        _canvasContainer = new Grid
        {
#if BROWSER
            Background  = Brushes.Transparent,
#else
            Background  = Tokens.Ink,
#endif
            ClipToBounds = true,
        };

        _editor.BackgroundImage = SharedAssets.CameraFeedSKBitmap;

#if DESKTOP
        var videoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "ANPR.mp4");
        Console.WriteLine($"[VideoPlayback] Loading video from path: {videoPath}");
        Console.WriteLine($"[VideoPlayback] File exists: {File.Exists(videoPath)}");
        if (File.Exists(videoPath))
        {
            _videoPlayer = new VideoPlayerControl
            {
                Volume              = 0,
                ShowControls        = false,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment   = VerticalAlignment.Stretch,
                RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            };
            _canvasContainer.Children.Insert(0, _videoPlayer);

            _editor.PanZoomChanged += SyncDesktopVideoTransform;
            _editor.LayoutUpdated  += OnDesktopLayoutUpdated;

            this.Loaded += (_, _) =>
            {
                global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try
                    {
                        Console.WriteLine($"[VideoPlayback] Attaching Source on Loaded UIThread: {videoPath}");
                        if (_videoPlayer != null)
                        {
                            _videoPlayer.Source = videoPath;
                            _videoPlayer.AutoPlay = true;
                            _videoPlayer.Play();
                            _editor.BackgroundImage = null; // Clear static background so live video shows through
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[VideoPlayback] Play error: {ex.Message}");
                        _editor.BackgroundImage = SharedAssets.CameraFeedSKBitmap;
                    }
                }, global::Avalonia.Threading.DispatcherPriority.Loaded);
            };
        }
        else
        {
            AddStaticFallback($"'Assets/ANPR.mp4' not found.\n{videoPath}");
        }

#elif BROWSER
        // Keep fallback visible until video is confirmed — ensures something shows even if JS fails
        AddStaticFallback("Loading video...", isTemporary: true);
        this.Loaded += async (_, _) =>
        {
            try
            {
                await BrowserVideoInterop.EnsureInitialisedAsync();
                // Try a few paths so it works both locally and on GitHub Pages (/ambit/)
                var tried = false;
                foreach (var src in new[] { "./Assets/ANPR.mp4", "Assets/ANPR.mp4", "/ambit/Assets/ANPR.mp4", "/Assets/ANPR.mp4" })
                {
                    try
                    {
                        BrowserVideoInterop.CreateVideo(src, VideoWidth, VideoHeight);
                        tried = true;
                        break;
                    }
                    catch { }
                }
                if (!tried) throw new InvalidOperationException("Video create failed");

                // Video element created — clear the temporary fallback background so video shows through
                _editor.BackgroundImage = null;
                _canvasContainer.Background = Brushes.Transparent;
                // Remove the temporary fallback overlay if it exists
                RemoveTemporaryFallback();

                SyncBrowserVideoTransform();
                _editor.PanZoomChanged += OnBrowserPanZoomOrLayoutChanged;
                _editor.LayoutUpdated  += OnBrowserPanZoomOrLayoutChanged;

                // If video fails to load within 1.5s, restore fallback
                await System.Threading.Tasks.Task.Delay(1500);
                if (!BrowserVideoInterop.IsVideoReady())
                {
                    AddStaticFallback("Video not available.\nShowing static fallback.");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VideoPlaybackPage] JS interop error: {ex.Message}");
                AddStaticFallback("Video interop unavailable.\nShowing static fallback.");
            }
        };
#else
        AddStaticFallback("Video playback is only available\non Desktop and Browser builds.");
#endif

        if (!_canvasContainer.Children.Contains(_editor))
            _canvasContainer.Children.Add(_editor);

#if BROWSER
        // Transparent so the HTML <video> behind the Avalonia canvas shows through.
        var rightBorder = Ui.CanvasFrame(_canvasContainer, Brushes.Transparent);
#else
        var rightBorder = Ui.CanvasFrame(_canvasContainer);
#endif
        Background = Tokens.PageBackground;
        Content = Ui.PageShell("Video & heatmap", "Shapes, cells and a live heatmap over playing video.", toolbar, rightBorder, panel);

        this.Unloaded += (_, _) => Dispose();

        // Apply initial heatmap and start subtle animation for multiple crowd zones
        UpdateHeatmap();
        _heatmapTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _heatmapTimer.Tick += (_, _) => { _heatmapPhase += 0.25; UpdateHeatmap(); };
        _heatmapTimer.Start();
    }

    private void UpdateStats()
    {
        _shapesValue.Text = _controller.Regions.Count.ToString("N0");
        _cellsValue.Text = _controller.SelectedCells.Count.ToString("N0");
    }

    private void UpdateHeatmap()
    {
        var baseIntensity = (byte)_intensitySlider.Value;
        var opacity = (float)_opacitySlider.Value;

        var intensities = new byte[HeatmapRows * HeatmapCols];
        // 3 moving hot spots to mimic crowd heat zones on video
        var spots = new[]
        {
            (cx: HeatmapCols * 0.30 + Math.Sin(_heatmapPhase) * HeatmapCols * 0.18,
             cy: HeatmapRows * 0.35 + Math.Cos(_heatmapPhase * 0.9) * HeatmapRows * 0.15, w: 0.9),
            (cx: HeatmapCols * 0.70 + Math.Cos(_heatmapPhase * 0.7) * HeatmapCols * 0.15,
             cy: HeatmapRows * 0.60 + Math.Sin(_heatmapPhase * 1.1) * HeatmapRows * 0.18, w: 1.0),
            (cx: HeatmapCols * 0.50 + Math.Sin(_heatmapPhase * 0.5) * HeatmapCols * 0.10,
             cy: HeatmapRows * 0.75 + Math.Cos(_heatmapPhase) * HeatmapRows * 0.10, w: 0.7),
        };
        for (var r = 0; r < HeatmapRows; r++)
        {
            for (var c = 0; c < HeatmapCols; c++)
            {
                double best = 0;
                foreach (var s in spots)
                {
                    var dx = c - s.cx;
                    var dy = r - s.cy;
                    var dist = Math.Sqrt(dx * dx + dy * dy);
                    var v = Math.Max(0, 1.0 - (dist / 3.2)) * baseIntensity * s.w;
                    if (v > best) best = v;
                }
                intensities[(r * HeatmapCols) + c] = (byte)Math.Clamp(best, 0, 255);
            }
        }

        var heatmap = new HeatmapLayer
        {
            Rows = HeatmapRows,
            Columns = HeatmapCols,
            Intensities = intensities,
            Opacity = opacity,
        };

        _editor.Heatmap = heatmap;
    }

    public void Dispose()
    {
        _heatmapTimer?.Stop();
        _heatmapTimer = null;
#if DESKTOP
        if (_videoPlayer is not null)
        {
            _editor.PanZoomChanged -= SyncDesktopVideoTransform;
            _editor.LayoutUpdated  -= OnDesktopLayoutUpdated;
            _videoPlayer.Stop();
        }
#elif BROWSER
        _editor.PanZoomChanged -= OnBrowserPanZoomOrLayoutChanged;
        _editor.LayoutUpdated  -= OnBrowserPanZoomOrLayoutChanged;
        BrowserVideoInterop.DestroyVideo();
#endif
        _editor.Dispose();
    }

    private void AddStaticFallback(string message, bool isTemporary = false)
    {
        _editor.BackgroundImage = SharedAssets.CameraFeedSKBitmap;

        var fallbackImage = new Image
        {
            Source              = SharedAssets.BackgroundImage,
            Stretch             = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment   = VerticalAlignment.Stretch,
        };
        // Insert behind the editor so editor stays on top
        var editorIndex = _canvasContainer.Children.IndexOf(_editor);
        if (editorIndex >= 0) _canvasContainer.Children.Insert(editorIndex, fallbackImage);
        else _canvasContainer.Children.Insert(0, fallbackImage);

        var overlay = new Border
        {
            Background      = new SolidColorBrush(Color.Parse("#CC0B0F19")),
            CornerRadius    = new CornerRadius(4),
            Padding         = new Thickness(12, 6),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment   = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text            = message,
                Foreground      = new SolidColorBrush(Color.Parse("#10B981")),
                FontWeight      = FontWeight.Bold,
                FontSize        = 14,
                TextAlignment   = TextAlignment.Center,
                TextWrapping    = TextWrapping.Wrap,
            },
        };
        _canvasContainer.Children.Add(overlay);

        if (isTemporary)
        {
            _tempFallbackImage = fallbackImage;
            _tempFallbackOverlay = overlay;
        }
    }

    private void RemoveTemporaryFallback()
    {
        if (_tempFallbackImage != null) { _canvasContainer.Children.Remove(_tempFallbackImage); _tempFallbackImage = null; }
        if (_tempFallbackOverlay != null) { _canvasContainer.Children.Remove(_tempFallbackOverlay); _tempFallbackOverlay = null; }
    }

#if DESKTOP
    private void OnDesktopLayoutUpdated(object? sender, EventArgs e) => SyncDesktopVideoTransform(null, EventArgs.Empty);

    private void SyncDesktopVideoTransform(object? sender, EventArgs e)
    {
        if (_videoPlayer is null) return;

        _videoPlayer.RenderTransform = new TransformGroup
        {
            Children =
            [
                new ScaleTransform(_editor.Zoom, _editor.Zoom),
                new TranslateTransform(_editor.PanX, _editor.PanY),
            ],
        };
    }
#endif

#if BROWSER
    private void OnBrowserPanZoomOrLayoutChanged(object? sender, EventArgs e) => SyncBrowserVideoTransform();

    private void SyncBrowserVideoTransform()
    {
        var bounds = _canvasContainer.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        var topLevel = global::Avalonia.Controls.TopLevel.GetTopLevel(_canvasContainer);
        var pt = topLevel != null ? _canvasContainer.TranslatePoint(new Point(0, 0), topLevel) ?? new Point(0, 0) : new Point(0, 0);

        BrowserVideoInterop.SetTransform(
            _editor.Zoom,
            _editor.PanX,
            _editor.PanY,
            bounds.Width,
            bounds.Height,
            pt.X,
            pt.Y);
    }
#endif
}
