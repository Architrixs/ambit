using System;
using Ambit.Avalonia;
using Avalonia;
using FFmpegVideoPlayer.Core;

namespace Ambit.Sample;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        FFmpegInitializer.StatusChanged += (msg) => 
        {
            Console.WriteLine($"[FFmpeg Status] {msg}");
            System.Diagnostics.Debug.WriteLine($"[FFmpeg Status] {msg}");
        };

        try
        {
            Console.WriteLine("[FFmpeg] Initializing...");
            FFmpegInitializer.Initialize();
            Console.WriteLine("[FFmpeg] Initialization completed successfully.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FFmpeg Error] Initialization failed: {ex}");
            System.Diagnostics.Debug.WriteLine($"[FFmpeg Error] Initialization failed: {ex}");
        }

        // --page N opens page N (0-based) directly; handy for screenshots.
        var pageIndex = Array.IndexOf(args, "--page");
        if (pageIndex >= 0 && pageIndex + 1 < args.Length && int.TryParse(args[pageIndex + 1], out var page))
        {
            App.StartPage = page;
        }

        // --size WxH opens the window at that logical size; handy for checking small layouts.
        var sizeIndex = Array.IndexOf(args, "--size");
        if (sizeIndex >= 0 && sizeIndex + 1 < args.Length)
        {
            var parts = args[sizeIndex + 1].Split('x', 'X');
            if (parts.Length == 2 && double.TryParse(parts[0], out var w) && double.TryParse(parts[1], out var h))
            {
                App.StartSize = new Size(w, h);
            }
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
