using System;
using System.Collections.Generic;
using System.Reflection;
using Ambit.Sample.Pages;
using Ambit.Sample.Pages.Documents;
using Ambit.Sample.Pages.Editor;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ambit.Sample;

/// <summary>
/// The app shell: the nav (logo, pages, version) and the active page. Works for both the desktop window and the
/// browser single-view lifetime. The nav follows the width: a full sidebar when wide, an icon rail at medium
/// widths, and a top bar when narrow.
/// </summary>
public sealed class MainView : UserControl
{
    private enum NavMode { Sidebar, Rail, TopBar }

    private const double SidebarMinWidth = 1300;
    private const double RailMinWidth = 1000;

    private static readonly (string Title, string Short, string Hint, string Icon, Func<Control> Create)[] PageList =
    {
        ("Editor", "Editor", "Draw, edit, undo", "polygon", () => new EditorPage()),
        ("Cell grid", "Cells", "Paint grid cells", "grid", () => new CellGridPage()),
        ("Video & heatmap", "Video", "Overlay on live video", "play", () => new VideoPlaybackPage()),
        ("Benchmark", "Bench", "Thousands of shapes", "zoom", () => new PerformanceBenchmarkPage()),
        ("Documents", "Docs", "Mark up real PDFs", "document", () => new DocumentsPage()),
    };

    private readonly ContentControl _contentArea;
    private readonly List<RadioButton> _navItems = new();
    private readonly Border _navBorder;
    private readonly Grid _root;
    private NavMode? _mode;

    public MainView()
    {
        FontFamily = Tokens.Sans;
        Background = Tokens.PageBackground;

        for (var i = 0; i < PageList.Length; i++)
        {
            var index = i;
            var item = new RadioButton { GroupName = "nav" };
            item.Classes.Add("nav");
            ToolTip.SetTip(item, PageList[i].Title);
            item.IsCheckedChanged += (_, _) => { if (item.IsChecked == true) ShowPage(index); };
            _navItems.Add(item);
        }

        _navBorder = new Border { Background = Tokens.Paper, BorderBrush = Tokens.Ink };
        _contentArea = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        _root = new Grid { Children = { _navBorder, _contentArea } };
        Content = _root;

        ApplyMode(NavMode.Sidebar);
        SizeChanged += (_, e) => ApplyMode(ModeFor(e.NewSize.Width));

        _navItems[Math.Clamp(App.StartPage, 0, PageList.Length - 1)].IsChecked = true;
    }

    private static NavMode ModeFor(double width) =>
        width >= SidebarMinWidth ? NavMode.Sidebar : width >= RailMinWidth ? NavMode.Rail : NavMode.TopBar;

    private void ApplyMode(NavMode mode)
    {
        if (_mode == mode) return;
        _mode = mode;

        // Detach the nav items from the previous layout before re-parenting them.
        foreach (var item in _navItems)
        {
            if (item.Parent is Panel parent) parent.Children.Remove(item);
        }

        for (var i = 0; i < _navItems.Count; i++) _navItems[i].Content = NavContent(PageList[i], mode);

        _root.ColumnDefinitions.Clear();
        _root.RowDefinitions.Clear();
        switch (mode)
        {
            case NavMode.Sidebar:
                _root.ColumnDefinitions = new ColumnDefinitions("200,*");
                _navBorder.BorderThickness = new Thickness(0, 0, 2, 0);
                _navBorder.Child = Sidebar(full: true);
                break;
            case NavMode.Rail:
                _root.ColumnDefinitions = new ColumnDefinitions("84,*");
                _navBorder.BorderThickness = new Thickness(0, 0, 2, 0);
                _navBorder.Child = Sidebar(full: false);
                break;
            default:
                _root.RowDefinitions = new RowDefinitions("Auto,*");
                _navBorder.BorderThickness = new Thickness(0, 0, 0, 2);
                _navBorder.Child = TopBar();
                break;
        }

        var horizontal = mode != NavMode.TopBar;
        Grid.SetColumn(_contentArea, horizontal ? 1 : 0);
        Grid.SetRow(_contentArea, horizontal ? 0 : 1);
    }

    private static Control NavContent((string Title, string Short, string Hint, string Icon, Func<Control> Create) page, NavMode mode) => mode switch
    {
        NavMode.Sidebar => new StackPanel
        {
            Spacing = 1,
            Children =
            {
                new TextBlock { Text = page.Title, FontWeight = FontWeight.Bold, FontSize = Tokens.FontBody },
                new TextBlock { Text = page.Hint, FontSize = Tokens.FontTiny, Foreground = Tokens.Muted },
            },
        },
        NavMode.Rail => new StackPanel
        {
            Spacing = 3,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new ContentControl { Content = Icons.Create(page.Icon, 20), HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { Text = page.Short, FontWeight = FontWeight.Bold, FontSize = Tokens.FontTiny, HorizontalAlignment = HorizontalAlignment.Center },
            },
        },
        _ => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                Icons.Create(page.Icon, 16),
                new TextBlock { Text = page.Short, FontWeight = FontWeight.Bold, FontSize = Tokens.FontSmall, VerticalAlignment = VerticalAlignment.Center },
            },
        },
    };

    private Control Sidebar(bool full)
    {
        Control logo = full ? Ui.Brand(26) : Ui.BrandMark(30);
        logo.Margin = full ? new Thickness(4, 4, 0, 0) : new Thickness(0, 4, 0, 0);
        logo.HorizontalAlignment = full ? HorizontalAlignment.Left : HorizontalAlignment.Center;

        // Right/bottom margins leave room for the selected item's hard shadow.
        var navigation = new StackPanel { Spacing = 8, Margin = new Thickness(0, 22, 4, 4) };
        foreach (var item in _navItems)
        {
            item.Padding = full ? new Thickness(10, 8) : new Thickness(2, 8);
            item.HorizontalAlignment = HorizontalAlignment.Stretch;
            navigation.Children.Add(item);
        }

        var version = Ui.Pill(new TextBlock
        {
            Text = $"v{GetLibraryVersion()}",
            FontFamily = Tokens.Mono,
            FontSize = Tokens.FontTiny,
            FontWeight = FontWeight.Bold,
        }, Tokens.Accent);
        version.HorizontalAlignment = full ? HorizontalAlignment.Left : HorizontalAlignment.Center;

        var footer = new StackPanel { Spacing = 4, Children = { version } };
        if (full)
        {
            footer.Children.Add(new TextBlock { Text = ".NET 10 · Avalonia 12", FontSize = Tokens.FontTiny, Foreground = Tokens.Muted, Margin = new Thickness(0, 4, 0, 0) });
            footer.Children.Add(new TextBlock
            {
                Text = "github.com/Architrixs/ambit",
                FontSize = Tokens.FontTiny,
                FontWeight = FontWeight.SemiBold,
                Foreground = Tokens.Ink,
                TextDecorations = TextDecorations.Underline,
            });
        }

        var dock = new DockPanel { Margin = full ? new Thickness(16, 18, 14, 16) : new Thickness(10, 18, 8, 16) };
        DockPanel.SetDock(logo, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        dock.Children.Add(logo);
        dock.Children.Add(footer);
        // The nav scrolls when the window is short; the padding keeps the shadows inside the scroll area.
        dock.Children.Add(Ui.Scroll(navigation));
        return dock;
    }

    private Control TopBar()
    {
        var logo = Ui.Brand(22);
        logo.VerticalAlignment = VerticalAlignment.Center;
        logo.Margin = new Thickness(0, 0, 10, 0);

        var navigation = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6, Margin = new Thickness(0, 0, 4, 4) };
        foreach (var item in _navItems)
        {
            item.Padding = new Thickness(10, 6);
            item.HorizontalAlignment = HorizontalAlignment.Left;
            navigation.Children.Add(item);
        }

        var dock = new DockPanel { Margin = new Thickness(14, 10, 14, 8) };
        DockPanel.SetDock(logo, Dock.Left);
        dock.Children.Add(logo);
        dock.Children.Add(navigation);
        return dock;
    }

    private void ShowPage(int index)
    {
        if (_contentArea.Content is IDisposable disposable) disposable.Dispose();
        _contentArea.Content = index >= 0 && index < PageList.Length ? PageList[index].Create() : null;
    }

    /// <summary>The Ambit.Core version, without the "+commit" build suffix.</summary>
    private static string GetLibraryVersion()
    {
        var assembly = typeof(RegionEditController).Assembly;
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? assembly.GetName().Version?.ToString(3)
                   ?? "?";
        var plus = info.IndexOf('+');
        return plus >= 0 ? info[..plus] : info;
    }
}
