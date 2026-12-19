using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Ambit.Sample.Theme;

/// <summary>
/// Small factories for the sample's building blocks (cards, headings, key caps, icon buttons),
/// so every page speaks the same visual language.
/// </summary>
public static class Ui
{
    /// <summary>A white card with an ink border and a hard 4,4 shadow.</summary>
    public static NeoBorder Card(Control child, double padding = 14) => new()
    {
        Background = Tokens.Surface,
        BorderBrush = Tokens.Ink,
        BorderThickness = Tokens.Border,
        CornerRadius = Tokens.CardRadius,
        Shadow = Tokens.ShadowCard,
        Padding = new Thickness(padding),
        Child = child,
    };

    /// <summary>
    /// The frame around a canvas: the outer border carries the ink edge and the shadow, the inner one clips the
    /// editor to the rounded corners (a clipping border would clip its own shadow).
    /// </summary>
    public static NeoBorder CanvasFrame(Control content, IBrush? background = null) => new()
    {
        BorderBrush = Tokens.Ink,
        BorderThickness = Tokens.Border,
        CornerRadius = Tokens.CardRadius,
        Shadow = Tokens.ShadowCard,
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
    public static NeoBorder Kbd(string key) => new()
    {
        Background = Tokens.Surface,
        BorderBrush = Tokens.Ink,
        BorderThickness = new Thickness(1.5),
        CornerRadius = new CornerRadius(3),
        Shadow = 1,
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
        Height = 26,
        Background = Tokens.Ink,
        Margin = new Thickness(4, 0),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>A vertical scroller that leaves room for the hard shadows of its content.</summary>
    public static ScrollViewer Scroll(Control content) => new()
    {
        Content = new Border { Padding = new Thickness(0, 0, 4, 4), Child = content },
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    /// <summary>Width of the right-hand panel on wide pages; it narrows on medium widths.</summary>
    public const double PanelWidth = 290;
    private const double NarrowPanelWidth = 270;

    /// <summary>Below this page width the panel moves under the canvas.</summary>
    private const double SidePanelMinWidth = 760;

    /// <summary>
    /// The layout every page shares: a one-line title row, a toolbar over the canvas (the hero), a panel of cards on
    /// the right and an optional full-width footer. Only the canvas row is star-sized, so when the window gets short
    /// the canvas shrinks and the header, toolbar and footer stay whole; the panel scrolls. On a narrow page the
    /// panel moves under the canvas.
    /// </summary>
    public static Grid PageShell(string title, string subtitle, Control toolbar, Control canvas, Control panel, Control? footer = null)
    {
        var grid = new Grid { Margin = new Thickness(18, 14, 20, 18) };

        var subtitleText = new TextBlock
        {
            Text = subtitle,
            FontSize = Tokens.FontBody,
            Foreground = Tokens.Muted,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(12, 0, 0, 2),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var titleText = new TextBlock { Text = title, FontSize = 20, FontWeight = Tokens.Heavy, Foreground = Tokens.Ink, LetterSpacing = -0.3, VerticalAlignment = VerticalAlignment.Bottom };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(titleText, Dock.Left);
        header.Children.Add(titleText);
        header.Children.Add(subtitleText);

        toolbar.Margin = new Thickness(0, 0, 0, 10);
        canvas.MinHeight = 160;
        grid.Children.Add(header);
        grid.Children.Add(toolbar);
        grid.Children.Add(canvas);
        grid.Children.Add(panel);
        if (footer is not null)
        {
            footer.Margin = new Thickness(0, 14, 4, 4);
            grid.Children.Add(footer);
        }

        bool? sideBySide = null;
        double panelWidth = 0;
        void Arrange(Size size)
        {
            var side = size.Width >= SidePanelMinWidth;
            var width = size.Width >= 1050 ? PanelWidth : NarrowPanelWidth;
            if (!side) panel.MaxHeight = Math.Max(180, size.Height * 0.4);
            if (side == sideBySide && width == panelWidth) return;
            sideBySide = side;
            panelWidth = width;

            grid.ColumnDefinitions = side ? new ColumnDefinitions($"*,{width}") : new ColumnDefinitions("*");
            grid.RowDefinitions = side ? new RowDefinitions("Auto,Auto,*,Auto") : new RowDefinitions("Auto,Auto,*,Auto,Auto");
            Grid.SetColumnSpan(header, side ? 2 : 1);
            Grid.SetRow(toolbar, 1);
            Grid.SetRow(canvas, 2);

            if (side)
            {
                panel.Margin = new Thickness(18, 0, 0, 0);
                panel.MaxHeight = double.PositiveInfinity;
                Grid.SetRow(panel, 1);
                Grid.SetRowSpan(panel, 2);
                Grid.SetColumn(panel, 1);
            }
            else
            {
                panel.Margin = new Thickness(0, 14, 0, 0);
                Grid.SetRow(panel, 3);
                Grid.SetRowSpan(panel, 1);
                Grid.SetColumn(panel, 0);
            }

            if (footer is not null)
            {
                Grid.SetRow(footer, side ? 3 : 4);
                Grid.SetColumnSpan(footer, side ? 2 : 1);
            }
        }

        Arrange(new Size(1200, 800));
        grid.SizeChanged += (_, e) => Arrange(e.NewSize);
        return grid;
    }

    /// <summary>
    /// A toolbar whose items wrap onto a second line when the window is narrow instead of being clipped.
    /// Right/bottom padding leaves room for the buttons' hard shadows.
    /// </summary>
    public static Border Toolbar(params Control[] items)
    {
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 8 };
        foreach (var item in items)
        {
            item.VerticalAlignment = VerticalAlignment.Center;
            wrap.Children.Add(item);
        }

        return new Border { Padding = new Thickness(0, 0, 4, 4), Child = wrap };
    }

    /// <summary>A vertical stack of cards for the right panel, scrollable when the window is short.</summary>
    public static ScrollViewer PanelCards(params Control[] cards)
    {
        var stack = new StackPanel { Spacing = 16 };
        foreach (var card in cards) stack.Children.Add(card);
        return Scroll(stack);
    }

    /// <summary>A card with a heading and a short paragraph.</summary>
    public static NeoBorder InfoCard(string heading, string text) =>
        Card(new StackPanel { Spacing = 6, Children = { H2(heading), Body(text) } });

    /// <summary>A card with a heading over some rows.</summary>
    public static NeoBorder SectionCard(string heading, params Control[] rows)
    {
        var stack = new StackPanel { Spacing = 10, Children = { H2(heading) } };
        foreach (var row in rows) stack.Children.Add(row);
        return Card(stack);
    }

    /// <summary>A labelled slider with its current value on the right.</summary>
    public static StackPanel SliderField(string label, Slider slider, Func<double, string> format)
    {
        var value = Mono(format(slider.Value));
        value.FontWeight = FontWeight.SemiBold;
        slider.PropertyChanged += (_, e) =>
        {
            if (e.Property == RangeBase.ValueProperty) value.Text = format(slider.Value);
        };
        var head = new DockPanel();
        DockPanel.SetDock(value, Dock.Right);
        head.Children.Add(value);
        head.Children.Add(Eyebrow(label));
        return new StackPanel { Spacing = 2, Children = { head, slider } };
    }

    /// <summary>
    /// A square tool button (a radio in <paramref name="group"/>) with a glyph and an optional shortcut in the
    /// corner. Checked = yellow.
    /// </summary>
    public static RadioButton ToolButton(string icon, string tooltip, string group, string? shortcut = null)
    {
        var face = new Grid();
        face.Children.Add(new ContentControl
        {
            Content = Icons.Create(icon),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (shortcut is not null)
        {
            face.Children.Add(new TextBlock
            {
                Text = shortcut,
                FontFamily = Tokens.Mono,
                FontSize = Tokens.FontTiny,
                FontWeight = FontWeight.Bold,
                Foreground = Tokens.Ink,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 3, 0),
                LineHeight = 12,
            });
        }

        var button = new RadioButton { GroupName = group, Content = face };
        button.Classes.Add("tool");
        ToolTip.SetTip(button, shortcut is null ? tooltip : $"{tooltip}  ({shortcut})");
        return button;
    }

    /// <summary>A square on/off button with a glyph. Checked = yellow.</summary>
    public static ToggleButton ToggleIcon(string icon, string tooltip)
    {
        var button = new ToggleButton { Content = Icons.Create(icon) };
        button.Classes.Add("icon");
        ToolTip.SetTip(button, tooltip);
        return button;
    }

    /// <summary>A text button sized for a toolbar.</summary>
    public static Button BarButton(string? icon, string text, Action onClick, string? tooltip = null)
    {
        var button = TextButton(icon, text, onClick, tooltip);
        button.Classes.Add("bar");
        return button;
    }

    /// <summary>
    /// An equal-width segmented choice that fills its container. The buttons are added to <paramref name="into"/>
    /// so the caller can set <c>IsChecked</c>; <paramref name="onPick"/> runs whenever one becomes checked.
    /// </summary>
    public static UniformGrid Segmented(IList<RadioButton> into, string[] labels, Action<int> onPick)
    {
        var group = Guid.NewGuid().ToString("N");
        // Each cell keeps 6px on its right (the gap) and 4px below (the shadow); the grid hands most of the last
        // gap back so the row lines up with the card's other content.
        var grid = new UniformGrid { Rows = 1, Columns = labels.Length, Margin = new Thickness(0, 0, -2, 0) };
        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var button = new RadioButton
            {
                GroupName = group,
                Content = labels[i],
                Margin = new Thickness(0, 0, 6, 4),
            };
            button.Classes.Add("segment");
            button.IsCheckedChanged += (_, _) =>
            {
                if (button.IsChecked == true) onPick(index);
            };
            into.Add(button);
            grid.Children.Add(button);
        }

        return grid;
    }

    /// <summary>Just the frame-and-dot mark, cropped to its ink.</summary>
    public static Image BrandMark(double size = 28) => new()
    {
        Source = new CroppedBitmap(SharedAssets.AmbitIcon, new PixelRect(48, 48, 505, 505)),
        Width = size,
        Height = size,
    };

    /// <summary>The brand lockup: the frame-and-dot mark beside the wordmark, both cropped to their ink.</summary>
    public static StackPanel Brand(double height = 26) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = Math.Round(height * 0.4),
        Children =
        {
            // Pixel boxes of the ink inside the padded, transparent PNGs (Assets/ambit_icon.png, Assets/ambit.png).
            BrandMark(height),
            new Image { Source = new CroppedBitmap(SharedAssets.AmbitText, new PixelRect(152, 54, 706, 192)), Width = height * 706 / 192, Height = height },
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
