using System;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Ambit.Sample;

public sealed class MainWindow : Window
{
    private const double PreferredWidth = 1440;
    private const double PreferredHeight = 900;
    private const double MinComfortWidth = 900;
    private const double MinComfortHeight = 600;

    public MainWindow()
    {
        Title = "Ambit: shapes and annotations over images and video";
        Background = Tokens.Paper;
        FontFamily = Tokens.Sans;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Ambit.Sample/Assets/ambit_icon.png")));
        }
        catch { }

        FitToScreen(Screens.Primary);

        var view = new MainView();
        if (OperatingSystem.IsWindows())
        {
            // Our own paper-and-ink title bar. The system frame stays (SystemDecorations.Full), so edges still
            // resize and Windows snapping keeps working; only the grey caption is replaced.
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaTitleBarHeightHint = TitleBar.BarHeight;
            // Avalonia 12 draws its own title and caption buttons in the extended area; ours replace them.
            global::Avalonia.Controls.Chrome.WindowDrawnDecorations.SetTitleBarDecorations(this, global::Avalonia.Controls.Chrome.TitleBarDecorations.None);

            var titleBar = new TitleBar(this, "shapes and annotations over images and video");
            var root = new DockPanel();
            DockPanel.SetDock(titleBar, Dock.Top);
            root.Children.Add(titleBar);
            root.Children.Add(view);
            Content = root;

            // A maximized window hangs over the screen edge by the frame width; pad it back in.
            PropertyChanged += (_, e) =>
            {
                if (e.Property == WindowStateProperty || e.Property == OffScreenMarginProperty)
                {
                    Padding = WindowState == WindowState.Maximized ? OffScreenMargin : default;
                }
            };
        }
        else
        {
            Content = view;
        }
    }

    /// <summary>
    /// Sizes the window to the screen it opens on: the preferred size, or 92% of the work area when that is smaller,
    /// and maximized when the work area cannot hold a comfortable layout. Min size never exceeds the work area.
    /// </summary>
    private void FitToScreen(Screen? screen)
    {
        if (App.StartSize is { } forced)
        {
            // --size WxH (testing): exact logical size, no clamping.
            MinWidth = Math.Min(MinComfortWidth, forced.Width);
            MinHeight = Math.Min(MinComfortHeight, forced.Height);
            Width = forced.Width;
            Height = forced.Height;
            return;
        }

        if (screen is null)
        {
            Width = PreferredWidth;
            Height = PreferredHeight;
            MinWidth = MinComfortWidth;
            MinHeight = MinComfortHeight;
            return;
        }

        var scaling = screen.Scaling > 0 ? screen.Scaling : 1;
        var workWidth = screen.WorkingArea.Width / scaling;
        var workHeight = screen.WorkingArea.Height / scaling;

        MinWidth = Math.Min(MinComfortWidth, workWidth);
        MinHeight = Math.Min(MinComfortHeight, workHeight);
        Width = Math.Min(PreferredWidth, Math.Floor(workWidth * 0.92));
        Height = Math.Min(PreferredHeight, Math.Floor(workHeight * 0.92));

        if (workWidth < 1200 || workHeight < 760) WindowState = WindowState.Maximized;
    }
}
