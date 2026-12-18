using System;
using System.Reflection;
using Ambit.Sample.Pages;
using Ambit.Sample.Pages.Editor;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ambit.Sample;

/// <summary>
/// The app shell: a compact left nav (logo, pages, version) and the active page.
/// Works for both the desktop window and the browser single-view lifetime.
/// </summary>
public sealed class MainView : UserControl
{
    private static readonly (string Title, string Hint, Func<Control> Create)[] PageList =
    {
        ("Editor", "Draw, edit, undo", () => new EditorPage()),
        ("Cell grid", "Paint grid cells", () => new CellGridPage()),
        ("Video & heatmap", "Overlay on live video", () => new VideoPlaybackPage()),
        ("Benchmark", "Thousands of shapes", () => new PerformanceBenchmarkPage()),
    };

    private readonly ContentControl _contentArea;
    private readonly ListBox _navigation;

    public MainView()
    {
        FontFamily = Tokens.Sans;
        Background = Tokens.PageBackground;

        var logo = new Image
        {
            Source = SharedAssets.AmbitLogo,
            Stretch = Stretch.Uniform,
            Height = 34,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(-6, 0, 0, 0),
        };

        _navigation = new ListBox { Margin = new Thickness(0, 8, 0, 0) };
        _navigation.Classes.Add("nav");
        foreach (var page in PageList)
        {
            _navigation.Items.Add(new ListBoxItem
            {
                Content = new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock { Text = page.Title, FontWeight = FontWeight.Bold, FontSize = Tokens.FontBody },
                        new TextBlock { Text = page.Hint, FontWeight = FontWeight.Normal, FontSize = Tokens.FontTiny, Foreground = Tokens.Muted },
                    },
                },
            });
        }
        _navigation.SelectionChanged += (_, _) => ShowPage(_navigation.SelectedIndex);

        var footer = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                Ui.Pill(new TextBlock
                {
                    Text = $"v{GetLibraryVersion()}",
                    FontFamily = Tokens.Mono,
                    FontSize = Tokens.FontTiny,
                    FontWeight = FontWeight.Bold,
                }, Tokens.Accent),
                new TextBlock { Text = ".NET 10 · Avalonia 11", FontSize = Tokens.FontTiny, Foreground = Tokens.Muted, Margin = new Thickness(0, 4, 0, 0) },
                new TextBlock
                {
                    Text = "github.com/Architrixs/ambit",
                    FontSize = Tokens.FontTiny,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Tokens.Ink,
                    TextDecorations = TextDecorations.Underline,
                },
            },
        };
        footer.Children[0].HorizontalAlignment = HorizontalAlignment.Left;

        var sidebar = new DockPanel { Margin = new Thickness(16, 18, 12, 16) };
        DockPanel.SetDock(logo, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        sidebar.Children.Add(logo);
        sidebar.Children.Add(footer);
        sidebar.Children.Add(_navigation);

        var sidebarBorder = new Border
        {
            Background = Tokens.Paper,
            BorderBrush = Tokens.Ink,
            BorderThickness = new Thickness(0, 0, 2, 0),
            Child = sidebar,
        };

        _contentArea = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("200,*") };
        Grid.SetColumn(sidebarBorder, 0);
        Grid.SetColumn(_contentArea, 1);
        grid.Children.Add(sidebarBorder);
        grid.Children.Add(_contentArea);
        Content = grid;

        _navigation.SelectedIndex = Math.Clamp(App.StartPage, 0, PageList.Length - 1);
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
