using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Ambit.Sample;

public sealed class App : Application
{
    /// <summary>The page to open first (desktop: <c>--page N</c>, 0-based).</summary>
    public static int StartPage { get; set; }

    /// <summary>A fixed window size in logical px (desktop: <c>--size WxH</c>), for checking small layouts.</summary>
    public static global::Avalonia.Size? StartSize { get; set; }

    public override void Initialize()
    {
        // Fluent is a neutral base; NeoTheme reshapes and recolours it.
        Resources.MergedDictionaries.Add(NeoTheme.CreateResources());
        Styles.Add(new FluentTheme());
        Styles.Add(new NeoTheme());
        RequestedThemeVariant = ThemeVariant.Light;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = new MainView();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
