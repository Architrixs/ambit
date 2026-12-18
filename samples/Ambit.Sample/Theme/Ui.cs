using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ambit.Sample.Theme;

/// <summary>
/// Small factories for the sample's building blocks (cards, headings, key caps, icon buttons),
/// so every page speaks the same visual language.
/// </summary>
public static class Ui
{
    /// <summary>A white card with an ink border and a hard 4,4 shadow.</summary>
    public static Border Card(Control child, double padding = 14) => new()
    {
        Background = Tokens.Surface,
        BorderBrush = Tokens.Ink,
        BorderThickness = Tokens.Border,
        CornerRadius = Tokens.CardRadius,
        BoxShadow = Tokens.ShadowCard,
        Padding = new Thickness(padding),
        Child = child,
    };

    /// <summary>
    /// The frame around a canvas: the outer border carries the ink edge and the shadow, the inner one clips the
    /// editor to the rounded corners (a clipping border would clip its own shadow).
    /// </summary>
    public static Border CanvasFrame(Control content, IBrush? background = null) => new()
    {
        BorderBrush = Tokens.Ink,
        BorderThickness = Tokens.Border,
        CornerRadius = Tokens.CardRadius,
        BoxShadow = Tokens.ShadowCard,
        Background = background ?? Tokens.Ink,
        Child = new Border
        {
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Child = content,
        },
    };

    public static TextBlock H1(string text) => new()
    {
        Text = text,
        FontSize = Tokens.FontH1,
        FontWeight = Tokens.Heavy,
        Foreground = Tokens.Ink,
        LetterSpacing = -0.4,
    };

    public static TextBlock H2(string text) => new()
    {
        Text = text,
        FontSize = Tokens.FontH2,
        FontWeight = Tokens.Heavy,
        Foreground = Tokens.Ink,
    };

    /// <summary>A small uppercase section label.</summary>
    public static TextBlock Eyebrow(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        FontSize = Tokens.FontTiny,
        FontWeight = Tokens.Heavy,
        LetterSpacing = 0.8,
        Foreground = Tokens.Ink,
    };

    public static TextBlock Body(string text, IBrush? brush = null) => new()
    {
        Text = text,
        FontSize = Tokens.FontBody,
        Foreground = brush ?? Tokens.Muted,
        TextWrapping = TextWrapping.Wrap,
        LineHeight = 19,
    };

    public static TextBlock Mono(string text, double size = Tokens.FontSmall) => new()
    {
        Text = text,
        FontFamily = Tokens.Mono,
        FontSize = size,
        Foreground = Tokens.Ink,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>A key cap, e.g. for shortcut hints.</summary>
    public static Border Kbd(string key) => new()
    {
        Background = Tokens.Surface,
        BorderBrush = Tokens.Ink,
        BorderThickness = new Thickness(1.5),
        CornerRadius = new CornerRadius(3),
        BoxShadow = BoxShadows.Parse("1 1 0 0 #111111"),
        Padding = new Thickness(5, 1),
        MinWidth = 20,
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = key,
            FontFamily = Tokens.Mono,
            FontSize = Tokens.FontTiny,
            FontWeight = FontWeight.SemiBold,
            Foreground = Tokens.Ink,
            HorizontalAlignment = HorizontalAlignment.Center,
        },
    };

    /// <summary>A pill used for small status values.</summary>
    public static Border Pill(Control child, IBrush? background = null) => new()
    {
        Background = background ?? Tokens.Surface,
        BorderBrush = Tokens.Ink,
        BorderThickness = new Thickness(1.5),
        CornerRadius = new CornerRadius(999),
        Padding = new Thickness(8, 2),
        VerticalAlignment = VerticalAlignment.Center,
        Child = child,
    };

    /// <summary>A square button that shows a glyph and a tooltip.</summary>
    public static Button IconButton(string icon, string tooltip, Action onClick)
    {
        var button = new Button { Content = Icons.Create(icon) };
        button.Classes.Add("icon");
        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    /// <summary>A button with a glyph and a short label.</summary>
    public static Button TextButton(string? icon, string text, Action onClick, string? tooltip = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        if (icon is not null) row.Children.Add(Icons.Create(icon, 16));
        row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var button = new Button { Content = row };
        if (tooltip is not null) ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => onClick();
        return button;
    }

    /// <summary>A label above a control.</summary>
    public static StackPanel Field(string label, Control control) => new()
    {
        Spacing = 6,
        Children = { Eyebrow(label), control },
    };

    /// <summary>A 2px ink rule.</summary>
    public static Border Rule() => new()
    {
        Height = 2,
        Background = Tokens.Ink,
        Margin = new Thickness(0, 4),
    };

    /// <summary>A vertical 2px divider for toolbars.</summary>
    public static Border VRule() => new()
    {
        Width = 2,
        Background = Tokens.Ink,
        Margin = new Thickness(4, 6),
        VerticalAlignment = VerticalAlignment.Stretch,
    };

    /// <summary>
    /// The two-column layout most pages share: a fixed side panel and a canvas that takes the rest.
    /// </summary>
    public static Grid SidePanelLayout(Control side, Control main, double sideWidth = 260)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"{sideWidth},*"),
            Margin = new Thickness(18, 18, 20, 20),
        };
        side.Margin = new Thickness(0, 0, 18, 0);
        Grid.SetColumn(side, 0);
        Grid.SetColumn(main, 1);
        grid.Children.Add(side);
        grid.Children.Add(main);
        return grid;
    }

    /// <summary>A vertical scroller that leaves room for the hard shadows of its content.</summary>
    public static ScrollViewer Scroll(Control content) => new()
    {
        Content = new Border { Padding = new Thickness(0, 0, 8, 8), Child = content },
        VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
    };

    /// <summary>A title block: eyebrow, heading and a short description.</summary>
    public static StackPanel PageHeader(string eyebrow, string title, string description) => new()
    {
        Spacing = 6,
        Children =
        {
            Eyebrow(eyebrow),
            H1(title),
            Body(description),
        },
    };

    /// <summary>A label/value row for stats.</summary>
    public static Grid StatRow(string label, TextBlock value)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var l = new TextBlock { Text = label, FontSize = Tokens.FontBody, Foreground = Tokens.Muted, VerticalAlignment = VerticalAlignment.Center };
        value.FontFamily = Tokens.Mono;
        value.FontSize = Tokens.FontBody;
        value.FontWeight = FontWeight.SemiBold;
        value.Foreground = Tokens.Ink;
        value.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(value, 1);
        grid.Children.Add(l);
        grid.Children.Add(value);
        return grid;
    }
}
