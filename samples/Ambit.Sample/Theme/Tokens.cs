using Avalonia;
using Avalonia.Media;

namespace Ambit.Sample.Theme;

/// <summary>
/// Design tokens for the sample's neobrutalist look: warm paper, black ink, hard offset shadows and one loud accent.
/// Every colour, size and font the sample uses comes from here.
/// </summary>
public static class Tokens
{
    // ── Colours ──────────────────────────────────────────────────────────────
    public static readonly Color PaperColor = Color.Parse("#FFF8E7");
    public static readonly Color SurfaceColor = Color.Parse("#FFFFFF");
    public static readonly Color InkColor = Color.Parse("#111111");
    public static readonly Color MutedColor = Color.Parse("#4B4B4B");
    public static readonly Color AccentColor = Color.Parse("#FFD93D");
    public static readonly Color BlueColor = Color.Parse("#4D96FF");
    public static readonly Color GreenColor = Color.Parse("#6BCB77");
    public static readonly Color RedColor = Color.Parse("#FF6B6B");
    public static readonly Color SubtleColor = Color.Parse("#F3ECD9");

    public static readonly IBrush Paper = new SolidColorBrush(PaperColor);
    public static readonly IBrush Surface = new SolidColorBrush(SurfaceColor);
    public static readonly IBrush Ink = new SolidColorBrush(InkColor);
    public static readonly IBrush Muted = new SolidColorBrush(MutedColor);
    public static readonly IBrush Accent = new SolidColorBrush(AccentColor);
    public static readonly IBrush Blue = new SolidColorBrush(BlueColor);
    public static readonly IBrush Green = new SolidColorBrush(GreenColor);
    public static readonly IBrush Red = new SolidColorBrush(RedColor);
    /// <summary>A barely-there paper tint for hover rows and wells.</summary>
    public static readonly IBrush Subtle = new SolidColorBrush(SubtleColor);
    public static readonly IBrush Disabled = new SolidColorBrush(Color.Parse("#9A9A9A"));

    /// <summary>Hex strings for the shapes drawn on the canvas.</summary>
    public const string AccentHex = "#FFD93D";
    public const string BlueHex = "#4D96FF";
    public const string GreenHex = "#6BCB77";
    public const string RedHex = "#FF6B6B";
    public const string InkHex = "#111111";

    /// <summary>
    /// Background behind the pages. In the browser it must stay transparent: the video page puts an HTML
    /// &lt;video&gt; element behind the Avalonia canvas, and the page itself (index.html/app.css) is painted paper.
    /// </summary>
    public static IBrush PageBackground =>
#if BROWSER
        Brushes.Transparent;
#else
        Paper;
#endif

    // ── Shape ────────────────────────────────────────────────────────────────
    public static readonly Thickness Border = new(2);
    public static readonly CornerRadius CardRadius = new(6);
    public static readonly CornerRadius ControlRadius = new(4);

    public static readonly BoxShadows ShadowCard = BoxShadows.Parse("4 4 0 0 #111111");
    public static readonly BoxShadows ShadowControl = BoxShadows.Parse("3 3 0 0 #111111");
    public static readonly BoxShadows ShadowHover = BoxShadows.Parse("4 4 0 0 #111111");
    public static readonly BoxShadows ShadowSmall = BoxShadows.Parse("2 2 0 0 #111111");
    public static readonly BoxShadows ShadowNone = default;

    // ── Type ─────────────────────────────────────────────────────────────────
    /// <summary>Inter, embedded by Avalonia.Fonts.Inter (registered with WithInterFont()).</summary>
    public static readonly FontFamily Sans = new("fonts:Inter#Inter, $Default");

    /// <summary>Numbers. The browser has no system fonts, so it falls back to Inter there.</summary>
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Menlo, fonts:Inter#Inter");

    /// <summary>The Inter package ships up to Bold, so Bold is the heaviest weight we use.</summary>
    public static readonly FontWeight Heavy = FontWeight.Bold;

    public const double FontBody = 13;
    public const double FontSmall = 12;
    public const double FontTiny = 11;
    public const double FontH1 = 22;
    public const double FontH2 = 15;
}
