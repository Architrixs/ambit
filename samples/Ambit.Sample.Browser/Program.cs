using System.Runtime.Versioning;
using System.Threading.Tasks;
using Ambit.Avalonia;
using Avalonia;
using Avalonia.Browser;
using Ambit.Sample;

[assembly: SupportedOSPlatform("browser")]

internal sealed partial class Program
{
    private static Task Main(string[] args)
    {
        // main.js passes the page URL; ?page=N opens page N (0-based), like --page on desktop.
        if (args.Length > 0 && Uri.TryCreate(args[0], UriKind.Absolute, out var url))
        {
            foreach (var pair in url.Query.TrimStart('?').Split('&'))
            {
                var parts = pair.Split('=', 2);
                if (parts.Length == 2 && parts[0] == "page" && int.TryParse(parts[1], out var page)) App.StartPage = page;
            }
        }

        return BuildAvaloniaApp().StartBrowserAppAsync("out");
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .WithInterFont();
}
