using Ambit.Avalonia.Controls;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Styling;

namespace Ambit.Sample.Theme;

/// <summary>
/// The sample's neobrutalist skin, layered over Avalonia's FluentTheme.
/// Buttons, toggles, tool buttons and nav items get their own template (a Border that can carry a hard shadow);
/// everything else keeps Fluent's template and is recoloured through Fluent's resource keys in <see cref="CreateResources"/>.
/// </summary>
public sealed class NeoTheme : Styles
{
    private static readonly ITransform NoOffset = TransformOperations.Parse("translate(0px, 0px)");
    private static readonly ITransform PressOffset = TransformOperations.Parse("translate(3px, 3px)");

    public NeoTheme()
    {
        AddFocusVisuals();
        AddChunky<Button>();
        AddChunky<ToggleButton>();
        AddToolButtons();
        AddSegments();
        AddVariants();
        AddNavItems();
        AddFormControls();
        AddEditorTextBox();
    }

    /// <summary>
    /// Fluent resource overrides. Add to <c>Application.Resources</c> so they win over the theme's own dictionaries.
    /// </summary>
    public static ResourceDictionary CreateResources()
    {
        var ink = Tokens.Ink;
        var surface = Tokens.Surface;
        var accent = Tokens.Accent;
        var subtle = Tokens.Subtle;
        var two = new Thickness(2);

        var r = new ResourceDictionary
        {
            ["ContentControlThemeFontFamily"] = Tokens.Sans,
            ["ControlContentThemeFontSize"] = Tokens.FontBody,
            ["ControlCornerRadius"] = Tokens.ControlRadius,
            ["OverlayCornerRadius"] = Tokens.ControlRadius,

            // TextBox
            ["TextControlBackground"] = surface,
            ["TextControlBackgroundPointerOver"] = surface,
            ["TextControlBackgroundFocused"] = surface,
            ["TextControlBorderBrush"] = ink,
            ["TextControlBorderBrushPointerOver"] = ink,
            ["TextControlBorderBrushFocused"] = ink,
            ["TextControlBorderThemeThickness"] = two,
            ["TextControlBorderThemeThicknessFocused"] = two,
            ["TextControlForeground"] = ink,
            ["TextControlForegroundPointerOver"] = ink,
            ["TextControlForegroundFocused"] = ink,
            ["TextControlPlaceholderForeground"] = Tokens.Muted,
            ["TextControlPlaceholderForegroundPointerOver"] = Tokens.Muted,
            ["TextControlPlaceholderForegroundFocused"] = Tokens.Muted,
            ["TextControlSelectionHighlightColor"] = accent,

            // ComboBox
            ["ComboBoxBackground"] = surface,
            ["ComboBoxBackgroundPointerOver"] = surface,
            ["ComboBoxBackgroundPressed"] = subtle,
            ["ComboBoxBackgroundUnfocused"] = surface,
            ["ComboBoxBackgroundBorderBrushFocused"] = ink,
            ["ComboBoxBackgroundBorderBrushUnfocused"] = ink,
            ["ComboBoxBorderBrush"] = ink,
            ["ComboBoxBorderBrushPointerOver"] = ink,
            ["ComboBoxBorderBrushPressed"] = ink,
            ["ComboBoxBorderThemeThickness"] = two,
            ["ComboBoxForeground"] = ink,
            ["ComboBoxForegroundFocused"] = ink,
            ["ComboBoxForegroundFocusedPressed"] = ink,
            ["ComboBoxPlaceHolderForeground"] = Tokens.Muted,
            ["ComboBoxDropDownGlyphForeground"] = ink,
            ["ComboBoxDropDownGlyphForegroundFocused"] = ink,
            ["ComboBoxDropDownGlyphForegroundFocusedPressed"] = ink,
            ["ComboBoxDropDownBackground"] = surface,
            ["ComboBoxDropDownBorderBrush"] = ink,
            ["ComboBoxDropdownBorderThickness"] = two,
            ["ComboBoxItemBackgroundPointerOver"] = subtle,
            ["ComboBoxItemBackgroundPressed"] = accent,
            ["ComboBoxItemBackgroundSelected"] = accent,
            ["ComboBoxItemBackgroundSelectedPointerOver"] = accent,
            ["ComboBoxItemBackgroundSelectedPressed"] = accent,
            ["ComboBoxItemForeground"] = ink,
            ["ComboBoxItemForegroundPointerOver"] = ink,
            ["ComboBoxItemForegroundPressed"] = ink,
            ["ComboBoxItemForegroundSelected"] = ink,
            ["ComboBoxItemForegroundSelectedPointerOver"] = ink,
            ["ComboBoxItemForegroundSelectedPressed"] = ink,

            // CheckBox
            ["CheckBoxForegroundUnchecked"] = ink,
            ["CheckBoxForegroundUncheckedPointerOver"] = ink,
            ["CheckBoxForegroundUncheckedPressed"] = ink,
            ["CheckBoxForegroundChecked"] = ink,
            ["CheckBoxForegroundCheckedPointerOver"] = ink,
            ["CheckBoxForegroundCheckedPressed"] = ink,
            ["CheckBoxCheckBackgroundStrokeUnchecked"] = ink,
            ["CheckBoxCheckBackgroundStrokeUncheckedPointerOver"] = ink,
            ["CheckBoxCheckBackgroundStrokeUncheckedPressed"] = ink,
            ["CheckBoxCheckBackgroundStrokeChecked"] = ink,
            ["CheckBoxCheckBackgroundStrokeCheckedPointerOver"] = ink,
            ["CheckBoxCheckBackgroundStrokeCheckedPressed"] = ink,
            ["CheckBoxCheckBackgroundFillUnchecked"] = surface,
            ["CheckBoxCheckBackgroundFillUncheckedPointerOver"] = surface,
            ["CheckBoxCheckBackgroundFillUncheckedPressed"] = subtle,
            ["CheckBoxCheckBackgroundFillChecked"] = accent,
            ["CheckBoxCheckBackgroundFillCheckedPointerOver"] = accent,
            ["CheckBoxCheckBackgroundFillCheckedPressed"] = accent,
            ["CheckBoxCheckGlyphForegroundChecked"] = ink,
            ["CheckBoxCheckGlyphForegroundCheckedPointerOver"] = ink,
            ["CheckBoxCheckGlyphForegroundCheckedPressed"] = ink,

            // Slider
            ["SliderTrackFill"] = new SolidColorBrush(Color.Parse("#E2D8BE")),
            ["SliderTrackFillPointerOver"] = new SolidColorBrush(Color.Parse("#E2D8BE")),
            ["SliderTrackFillPressed"] = new SolidColorBrush(Color.Parse("#E2D8BE")),
            ["SliderTrackValueFill"] = ink,
            ["SliderTrackValueFillPointerOver"] = ink,
            ["SliderTrackValueFillPressed"] = ink,
            ["SliderThumbBackground"] = accent,
            ["SliderThumbBackgroundPointerOver"] = accent,
            ["SliderThumbBackgroundPressed"] = accent,
            ["SliderThumbCornerRadius"] = new CornerRadius(3),
            ["SliderContainerBackground"] = Brushes.Transparent,
            ["SliderContainerBackgroundPointerOver"] = Brushes.Transparent,
            ["SliderContainerBackgroundPressed"] = Brushes.Transparent,

            // ToolTip: an ink slab with paper text.
            ["ToolTipBackground"] = ink,
            ["ToolTipForeground"] = Tokens.Paper,
            ["ToolTipBorderBrush"] = ink,
            ["ToolTipBorderThemeThickness"] = new Thickness(0),
            ["ToolTipContentThemeFontSize"] = Tokens.FontSmall,

            // ScrollBar: thin ink thumb.
            ["ScrollBarThumbBackgroundColor"] = Tokens.InkColor,
            ["ScrollBarPanningThumbBackgroundColor"] = Tokens.InkColor,
            ["ScrollBarPanningThumbBackground"] = ink,
            ["ScrollBarThumbFillPointerOver"] = ink,
            ["ScrollBarThumbFillPressed"] = ink,
            ["ScrollBarTrackFill"] = Brushes.Transparent,
            ["ScrollBarTrackFillPointerOver"] = Tokens.Subtle,

            // ListBoxItem (default lists)
            ["SystemControlHighlightListLowBrush"] = subtle,
            ["SystemControlHighlightListMediumBrush"] = subtle,
            ["SystemControlHighlightListAccentLowBrush"] = accent,
            ["SystemControlHighlightListAccentMediumBrush"] = accent,
            ["SystemControlHighlightListAccentHighBrush"] = accent,
        };
        return r;
    }

    // ── Focus ────────────────────────────────────────────────────────────────

    private void AddFocusVisuals()
    {
        // Keyboard focus: a 2px ink outline sitting just outside the control (shown only for keyboard focus).
        var outline = new FuncTemplate<Control>(() => new Border
        {
            BorderBrush = Tokens.Ink,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(-4),
        });
        Add(new Style(x => x.Is<TemplatedControl>())
        {
            Setters = { new Setter(Control.FocusAdornerProperty, outline) },
        });
        // TextBox already shows focus with its caret and border.
        Add(new Style(x => x.OfType<TextBox>())
        {
            Setters = { new Setter(Control.FocusAdornerProperty, null) },
        });
    }

    // ── Buttons ──────────────────────────────────────────────────────────────

    private static FuncControlTemplate<T> ChunkyTemplate<T>() where T : ContentControl =>
        new((control, scope) =>
        {
            var presenter = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [!ContentPresenter.ContentProperty] = control[!ContentControl.ContentProperty],
                [!ContentPresenter.ContentTemplateProperty] = control[!ContentControl.ContentTemplateProperty],
                [!ContentPresenter.HorizontalContentAlignmentProperty] = control[!ContentControl.HorizontalContentAlignmentProperty],
                [!ContentPresenter.VerticalContentAlignmentProperty] = control[!ContentControl.VerticalContentAlignmentProperty],
                [!ContentPresenter.PaddingProperty] = control[!TemplatedControl.PaddingProperty],
                [!ContentPresenter.ForegroundProperty] = control[!TemplatedControl.ForegroundProperty],
            };
            presenter.RegisterInNameScope(scope);

            var border = new NeoBorder
            {
                Name = "PART_Border",
                Child = presenter,
                [!Border.BackgroundProperty] = control[!TemplatedControl.BackgroundProperty],
                [!Border.BorderBrushProperty] = control[!TemplatedControl.BorderBrushProperty],
                [!Border.BorderThicknessProperty] = control[!TemplatedControl.BorderThicknessProperty],
                [!Border.CornerRadiusProperty] = control[!TemplatedControl.CornerRadiusProperty],
            };
            border.RegisterInNameScope(scope);
            return border;
        });

    private void AddChunky<T>() where T : ContentControl
    {
        Add(new Style(x => x.OfType<T>())
        {
            Setters =
            {
                new Setter(Visual.ClipToBoundsProperty, false),
                new Setter(TemplatedControl.TemplateProperty, ChunkyTemplate<T>()),
                new Setter(TemplatedControl.BackgroundProperty, Tokens.Surface),
                new Setter(TemplatedControl.ForegroundProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderThicknessProperty, Tokens.Border),
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.ControlRadius),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 7)),
                new Setter(TemplatedControl.FontSizeProperty, Tokens.FontBody),
                new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold),
                new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
                new Setter(ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center),
                new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)),
            },
        });
        AddShadowStates(x => x.OfType<T>());
        Add(new Style(x => x.OfType<T>().Class(":checked"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, Tokens.Accent) },
        });

        // Fluent paints the presenter itself on hover/press/checked (that is where the blue "checked" fill came
        // from). Our Border carries the state, so keep the presenter clear and in the control's ink.
        foreach (var state in new[] { ":pointerover", ":pressed", ":checked", ":disabled" })
        {
            Add(new Style(x => x.OfType<T>().Class(state).Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
            {
                Setters =
                {
                    new Setter(ContentPresenter.BackgroundProperty, Brushes.Transparent),
                    new Setter(ContentPresenter.ForegroundProperty, new TemplateBinding(TemplatedControl.ForegroundProperty)),
                },
            });
        }
    }

    private void AddShadowStates(System.Func<Selector?, Selector> owner)
    {
        Add(new Style(x => owner(x).Template().OfType<NeoBorder>().Name("PART_Border"))
        {
            Setters =
            {
                new Setter(NeoBorder.ShadowProperty, Tokens.ShadowControl),
                new Setter(Visual.RenderTransformProperty, NoOffset),
            },
        });
        Add(new Style(x => owner(x).Class(":pointerover").Template().OfType<NeoBorder>().Name("PART_Border"))
        {
            Setters = { new Setter(NeoBorder.ShadowProperty, Tokens.ShadowHover) },
        });
        Add(new Style(x => owner(x).Class(":pressed").Template().OfType<NeoBorder>().Name("PART_Border"))
        {
            Setters =
            {
                new Setter(NeoBorder.ShadowProperty, Tokens.ShadowNone),
                new Setter(Visual.RenderTransformProperty, PressOffset),
            },
        });
        Add(new Style(x => owner(x).Class(":disabled"))
        {
            Setters =
            {
                new Setter(TemplatedControl.ForegroundProperty, Tokens.Disabled),
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Disabled),
            },
        });
        Add(new Style(x => owner(x).Class(":disabled").Template().OfType<NeoBorder>().Name("PART_Border"))
        {
            Setters = { new Setter(NeoBorder.ShadowProperty, Tokens.ShadowNone) },
        });
    }

    private void AddToolButtons()
    {
        // RadioButton.tool: a square segmented tool button (toolbar). Checked = yellow.
        Add(new Style(x => x.OfType<RadioButton>().Class("tool"))
        {
            Setters =
            {
                new Setter(Visual.ClipToBoundsProperty, false),
                new Setter(TemplatedControl.TemplateProperty, ChunkyTemplate<RadioButton>()),
                new Setter(TemplatedControl.BackgroundProperty, Tokens.Surface),
                new Setter(TemplatedControl.ForegroundProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderThicknessProperty, Tokens.Border),
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.ControlRadius),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
                new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
                new Setter(ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Stretch),
                new Setter(Layoutable.WidthProperty, 38d),
                new Setter(Layoutable.HeightProperty, 38d),
                new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)),
            },
        });
        AddShadowStates(x => x.OfType<RadioButton>().Class("tool"));
        Add(new Style(x => x.OfType<RadioButton>().Class("tool").Class(":checked"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, Tokens.Accent) },
        });
    }

    private void AddSegments()
    {
        // RadioButton.segment: one cell of an equal-width segmented group (see Ui.Segmented). Stretches to its cell.
        Add(new Style(x => x.OfType<RadioButton>().Class("segment"))
        {
            Setters =
            {
                new Setter(Visual.ClipToBoundsProperty, false),
                new Setter(TemplatedControl.TemplateProperty, ChunkyTemplate<RadioButton>()),
                new Setter(TemplatedControl.BackgroundProperty, Tokens.Surface),
                new Setter(TemplatedControl.ForegroundProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderThicknessProperty, Tokens.Border),
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.ControlRadius),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(4, 0)),
                new Setter(TemplatedControl.FontSizeProperty, Tokens.FontSmall),
                new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold),
                new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
                new Setter(ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center),
                new Setter(Layoutable.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
                new Setter(Layoutable.MinWidthProperty, 0d),
                new Setter(Layoutable.HeightProperty, 32d),
                new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)),
            },
        });
        AddShadowStates(x => x.OfType<RadioButton>().Class("segment"));
        Add(new Style(x => x.OfType<RadioButton>().Class("segment").Class(":checked"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, Tokens.Accent) },
        });
    }

    private void AddVariants()
    {
        // .primary: the one yellow call to action.
        Add(new Style(x => x.OfType<Button>().Class("primary"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, Tokens.Accent) },
        });
        // .danger turns red on hover only, so the page stays calm.
        Add(new Style(x => x.OfType<Button>().Class("danger").Class(":pointerover"))
        {
            Setters = { new Setter(TemplatedControl.BackgroundProperty, Tokens.Red) },
        });
        foreach (var kind in new[] { typeof(Button), typeof(ToggleButton) })
        {
            // .icon: a square button (or toggle) that holds a glyph, as tall as the tool buttons.
            Add(new Style(x => x.OfType(kind).Class("icon"))
            {
                Setters =
                {
                    new Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
                    new Setter(Layoutable.WidthProperty, 38d),
                    new Setter(Layoutable.HeightProperty, 38d),
                },
            });
            // .bar: a text button sitting in a toolbar.
            Add(new Style(x => x.OfType(kind).Class("bar"))
            {
                Setters =
                {
                    new Setter(Layoutable.HeightProperty, 38d),
                    new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 0)),
                },
            });
        }
        // .flat: no box until hovered (used inside list rows).
        foreach (var kind in new[] { typeof(Button), typeof(ToggleButton) })
        {
            Add(new Style(x => x.OfType(kind).Class("flat"))
            {
                Setters =
                {
                    new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                    new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent),
                    new Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
                    new Setter(Layoutable.WidthProperty, 28d),
                    new Setter(Layoutable.HeightProperty, 28d),
                },
            });
            Add(new Style(x => x.OfType(kind).Class("flat").Template().OfType<NeoBorder>().Name("PART_Border"))
            {
                Setters = { new Setter(NeoBorder.ShadowProperty, Tokens.ShadowNone) },
            });
            Add(new Style(x => x.OfType(kind).Class("flat").Class(":pointerover"))
            {
                Setters =
                {
                    new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
                    new Setter(TemplatedControl.BackgroundProperty, Tokens.Surface),
                },
            });
            Add(new Style(x => x.OfType(kind).Class("flat").Class(":checked"))
            {
                Setters = { new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent) },
            });
        }
    }

    // ── Nav (RadioButton.nav) ────────────────────────────────────────────────

    // Plain radios in a StackPanel rather than a ListBox: a ListBox hosts its items in a clipping ScrollViewer,
    // which cut the selected item's hard shadow.
    private void AddNavItems()
    {
        Add(new Style(x => x.OfType<RadioButton>().Class("nav"))
        {
            Setters =
            {
                new Setter(Visual.ClipToBoundsProperty, false),
                new Setter(TemplatedControl.TemplateProperty, ChunkyTemplate<RadioButton>()),
                new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
                new Setter(TemplatedControl.ForegroundProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent),
                new Setter(TemplatedControl.BorderThicknessProperty, Tokens.Border),
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.ControlRadius),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 8)),
                new Setter(TemplatedControl.FontSizeProperty, Tokens.FontBody),
                new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
                new Setter(ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center),
                new Setter(Layoutable.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
                new Setter(Layoutable.MinWidthProperty, 0d),
                new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)),
            },
        });
        Add(new Style(x => x.OfType<RadioButton>().Class("nav").Class(":pointerover"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, Tokens.Surface),
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
            },
        });
        Add(new Style(x => x.OfType<RadioButton>().Class("nav").Class(":checked"))
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, Tokens.Accent),
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
            },
        });
        Add(new Style(x => x.OfType<RadioButton>().Class("nav").Class(":checked").Template().OfType<NeoBorder>().Name("PART_Border"))
        {
            Setters = { new Setter(NeoBorder.ShadowProperty, Tokens.ShadowControl) },
        });
    }

    // ── Fluent controls we only reshape ──────────────────────────────────────

    private void AddFormControls()
    {
        Add(new Style(x => x.OfType<CheckBox>())
        {
            Setters =
            {
                new Setter(TemplatedControl.FontSizeProperty, Tokens.FontBody),
                new Setter(TemplatedControl.ForegroundProperty, Tokens.Ink),
                new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)),
            },
        });
        Add(new Style(x => x.OfType<CheckBox>().Template().OfType<Border>().Name("NormalRectangle"))
        {
            Setters =
            {
                new Setter(Border.BorderThicknessProperty, Tokens.Border),
                new Setter(Border.CornerRadiusProperty, new CornerRadius(3)),
            },
        });

        Add(new Style(x => x.OfType<ComboBox>())
        {
            Setters =
            {
                new Setter(TemplatedControl.FontSizeProperty, Tokens.FontBody),
                new Setter(TemplatedControl.BorderThicknessProperty, Tokens.Border),
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.ControlRadius),
                new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)),
            },
        });

        Add(new Style(x => x.OfType<TextBox>())
        {
            Setters =
            {
                new Setter(TemplatedControl.FontSizeProperty, Tokens.FontBody),
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.ControlRadius),
            },
        });

        Add(new Style(x => x.OfType<Slider>().Template().OfType<Thumb>())
        {
            Setters =
            {
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderThicknessProperty, Tokens.Border),
            },
        });

        Add(new Style(x => x.OfType<ToolTip>())
        {
            Setters =
            {
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.ControlRadius),
                new Setter(TemplatedControl.FontSizeProperty, Tokens.FontSmall),
                new Setter(TemplatedControl.FontWeightProperty, FontWeight.Medium),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(8, 5)),
            },
        });

        Add(new Style(x => x.OfType<FlyoutPresenter>())
        {
            Setters =
            {
                new Setter(TemplatedControl.BackgroundProperty, Tokens.Surface),
                new Setter(TemplatedControl.BorderBrushProperty, Tokens.Ink),
                new Setter(TemplatedControl.BorderThicknessProperty, Tokens.Border),
                new Setter(TemplatedControl.CornerRadiusProperty, Tokens.CardRadius),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(14)),
            },
        });
    }

    // The library's inline text editor sets a dark background and white text locally; keep Fluent's focus/hover
    // styles (which we turned white) from painting over it.
    private void AddEditorTextBox()
    {
        var dark = new SolidColorBrush(Color.Parse("#E6111111"));
        Add(new Style(x => x.Is<RegionEditorControl>().Child().OfType<TextBox>().Template().OfType<Border>().Name("PART_BorderElement"))
        {
            Setters =
            {
                new Setter(Border.BackgroundProperty, dark),
                new Setter(Border.BorderBrushProperty, Tokens.Accent),
            },
        });
        Add(new Style(x => x.Is<RegionEditorControl>().Child().OfType<TextBox>())
        {
            Setters =
            {
                new Setter(TemplatedControl.ForegroundProperty, Brushes.White),
                new Setter(TextBox.CaretBrushProperty, Brushes.White),
            },
        });
    }
}
