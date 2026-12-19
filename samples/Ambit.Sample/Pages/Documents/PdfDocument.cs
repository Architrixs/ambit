using System;
using System.Collections.Generic;
using System.Linq;
using PDFtoImage;
using SkiaSharp;

namespace Ambit.Sample.Pages.Documents;

/// <summary>
/// A PDF held in memory and rasterised page by page with PDFtoImage (PDFium). Shapes are stored in normalised
/// page coordinates, so the same annotations fit any render size.
/// </summary>
/// <remarks>
/// PDFtoImage marks its API as Windows/Linux/macOS/Android only, but its WebAssembly package links PDFium into
/// dotnet.native.wasm, so it works in the browser too. CA1416 is silenced for the calls in this file only.
/// PDFium is not thread-safe: renders are serialised with a lock.
/// </remarks>
#pragma warning disable CA1416
internal sealed class PdfDocument
{
    private static readonly object RenderLock = new();
    private readonly byte[] _bytes;

    private PdfDocument(string name, byte[] bytes, IReadOnlyList<(double Width, double Height)> pageSizes)
    {
        Name = name;
        _bytes = bytes;
        PageSizes = pageSizes;
    }

    /// <summary>Gets the file name shown in the panel.</summary>
    public string Name { get; }

    /// <summary>Gets each page's size in PDF points (1/72 inch).</summary>
    public IReadOnlyList<(double Width, double Height)> PageSizes { get; }

    public int PageCount => PageSizes.Count;

    public long ByteCount => _bytes.LongLength;

    /// <summary>Opens a PDF from its bytes. Throws when PDFium cannot read it (not a PDF, or password protected).</summary>
    public static PdfDocument Load(string name, byte[] bytes)
    {
        lock (RenderLock)
        {
            var sizes = Conversion.GetPageSizes(bytes, null)
                .Select(s => ((double)s.Width, (double)s.Height))
                .ToList();
            if (sizes.Count == 0) throw new InvalidOperationException("The PDF has no pages.");
            return new PdfDocument(name, bytes, sizes);
        }
    }

    /// <summary>Renders one page to a bitmap <paramref name="widthPixels"/> wide, on a white background.</summary>
    public SKBitmap Render(int pageIndex, int widthPixels)
    {
        var (width, height) = PageSizes[pageIndex];
        var heightPixels = Math.Max(1, (int)Math.Round(widthPixels * height / width));
        lock (RenderLock)
        {
            return Conversion.ToImage(_bytes, pageIndex, null, new RenderOptions
            {
                Width = widthPixels,
                Height = heightPixels,
                WithAnnotations = true,
                BackgroundColor = SKColors.White,
            });
        }
    }
}
#pragma warning restore CA1416
