using System;
using Ambit.Sample.Theme;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Ambit.Sample;

public sealed class MainWindow : Window
{
    public MainWindow()
    {
        Title = "Ambit: shapes and annotations over images and video";
        Width = 1440;
        Height = 900;
        MinWidth = 1100;
        MinHeight = 700;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Tokens.Paper;
        FontFamily = Tokens.Sans;
        try
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Ambit.Sample/Assets/ambit_icon.png")));
        }
        catch { }
        Content = new MainView();
    }
}
