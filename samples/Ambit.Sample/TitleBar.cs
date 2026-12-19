using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ambit.Sample;

/// <summary>
/// The desktop window's own title bar, drawn in the app's paper-and-ink style instead of the system's grey one:
/// the mark and name on the left, square minimize / maximize / close buttons on the right. Drag the empty area to
/// move the window, double-click it to maximize or restore.
/// </summary>
public sealed class TitleBar : Border
{
    public const double BarHeight = 40;

    private readonly Window _window;
    private readonly Button _maximize;

    public TitleBar(Window window, string subtitle)
    {
        _window = window;
        Height = BarHeight;
        Background = Tokens.Paper;
        BorderBrush = Tokens.Ink;
        BorderThickness = new Thickness(0, 0, 0, 2);

        var title = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            IsHitTestVisible = false,
            Children =
            {
                Ui.BrandMark(18),
                new TextBlock { Text = "Ambit", FontWeight = Tokens.Heavy, FontSize = Tokens.FontBody, Foreground = Tokens.Ink, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = subtitle, FontSize = Tokens.FontSmall, Foreground = Tokens.Muted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };

        var minimize = CaptionButton("minimize", "Minimize", () => _window.WindowState = WindowState.Minimized);
        _maximize = CaptionButton("maximize", "Maximize", ToggleMaximize);
        var close = CaptionButton("clear", "Close", () => _window.Close());
        close.Classes.Add("danger"); // red on hover

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 2),
            Children = { minimize, _maximize, close },
        };

        var dock = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Right);
        dock.Children.Add(buttons);
        dock.Children.Add(title);
        Child = dock;

        // Buttons handle their own presses, so this only sees presses on the empty bar.
        PointerPressed += OnPointerPressed;
        _window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty) UpdateMaximizeButton();
        };
        UpdateMaximizeButton();
    }

    private static Button CaptionButton(string icon, string tooltip, System.Action onClick)
    {
        var button = new Button
        {
            Content = Icons.Create(icon, 14),
            Width = 30,
            Height = 26,
            Padding = new Thickness(0),
            Focusable = false,
        };
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.ClickCount == 2) ToggleMaximize();
        else _window.BeginMoveDrag(e);
        e.Handled = true;
    }

    private void ToggleMaximize() =>
        _window.WindowState = _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void UpdateMaximizeButton()
    {
        var maximized = _window.WindowState == WindowState.Maximized;
        _maximize.Content = Icons.Create(maximized ? "restore" : "maximize", 14);
        ToolTip.SetTip(_maximize, maximized ? "Restore" : "Maximize");
    }
}
