using System;

namespace CodeBrix.Imaging.PixelFormats;

/// <summary>
/// Pixels as a plain byte array plus everything needed to read them correctly: size, row length, channel layout,
/// alpha representation and colour profile. It is the hand-over format between CodeBrix.Imaging and native graphics
/// libraries (Skia, CodeBrix.GraphicsCore, SkiaSharp, GPU texture uploads): <see cref="Image.ToRawPixelBuffer(RawPixelLayout)"/>
/// and <see cref="Image.LoadRawPixelBuffer(string, RawPixelLayout)"/> produce one, and
/// <see cref="Image.LoadPixelData{TPixel}(RawPixelBuffer, Formats.IImageFormat)"/> turns one back into an image.
/// </summary>
/// <remarks>
/// Row <c>y</c> starts at byte <c>y * RowBytes</c>; the first row is the top of the image. A buffer made by
/// CodeBrix.Imaging always has tightly packed rows (<see cref="RowBytes"/> = <see cref="Width"/> *
/// <see cref="BytesPerPixel"/>), straight alpha (<see cref="PixelAlphaRepresentation.Unassociated"/>) and the image's
/// ICC profile, if it has one. The pixel samples are in the encoding of that profile, or sRGB when there is none.
/// </remarks>
public sealed class RawPixelBuffer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RawPixelBuffer"/> class over existing pixel bytes, for example
    /// pixels read back from a native graphics library. The arrays are used as given, not copied.
    /// </summary>
    /// <param name="pixels">The pixel bytes, laid out as <paramref name="layout"/> describes.</param>
    /// <param name="width">The width in pixels; greater than zero.</param>
    /// <param name="height">The height in pixels; greater than zero.</param>
    /// <param name="rowBytes">The distance in bytes from the start of one row to the start of the next; at least
    /// <paramref name="width"/> times the layout's bytes per pixel, so rows may carry padding.</param>
    /// <param name="layout">The channel order and channel size of the pixels.</param>
    /// <param name="alpha">How the alpha channel relates to the colour channels:
    /// <see cref="PixelAlphaRepresentation.Unassociated"/> (straight), <see cref="PixelAlphaRepresentation.Associated"/>
    /// (premultiplied) or <see cref="PixelAlphaRepresentation.None"/> (every pixel opaque; the stored alpha is ignored).</param>
    /// <param name="iccProfile">The ICC profile the pixel samples are encoded in, or <c>null</c> for sRGB.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pixels"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or <paramref name="height"/> is not
    /// positive, <paramref name="rowBytes"/> is shorter than a row, or <paramref name="layout"/> or
    /// <paramref name="alpha"/> is not a defined value.</exception>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is too short for the given size and row length.</exception>
    public RawPixelBuffer(
        byte[] pixels,
        int width,
        int height,
        int rowBytes,
        RawPixelLayout layout,
        PixelAlphaRepresentation alpha,
        byte[] iccProfile = null)
    {
        Guard.NotNull(pixels, nameof(pixels));
        Guard.MustBeGreaterThan(width, 0, nameof(width));
        Guard.MustBeGreaterThan(height, 0, nameof(height));
        if (!Enum.IsDefined(layout))
        {
            throw new ArgumentOutOfRangeException(nameof(layout), layout, "Not a defined RawPixelLayout value.");
        }

        if (!Enum.IsDefined(alpha))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha), alpha, "Not a defined PixelAlphaRepresentation value.");
        }

        int bytesPerPixel = GetBytesPerPixel(layout);
        long packedRowBytes = (long)width * bytesPerPixel;
        if (rowBytes < packedRowBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rowBytes),
                rowBytes,
                $"A row of {width} pixels in {layout} needs at least {packedRowBytes} bytes.");
        }

        long requiredLength = ((long)rowBytes * (height - 1)) + packedRowBytes;
        Guard.IsTrue(
            pixels.LongLength >= requiredLength,
            nameof(pixels),
            $"{width} x {height} pixels with {rowBytes} bytes per row need at least {requiredLength} bytes; the array has {pixels.LongLength}.");

        this.Pixels = pixels;
        this.Width = width;
        this.Height = height;
        this.RowBytes = rowBytes;
        this.Layout = layout;
        this.Alpha = alpha;
        this.IccProfile = iccProfile;
    }

    /// <summary>
    /// Gets the pixel bytes, laid out as <see cref="Layout"/> describes, rows <see cref="RowBytes"/> apart.
    /// </summary>
    public byte[] Pixels { get; }

    /// <summary>
    /// Gets the width in pixels.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the height in pixels.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the distance in bytes from the start of one row to the start of the next (the stride).
    /// </summary>
    public int RowBytes { get; }

    /// <summary>
    /// Gets the size of one pixel in bytes: 4, 8 or 16, depending on <see cref="Layout"/>.
    /// </summary>
    public int BytesPerPixel => GetBytesPerPixel(this.Layout);

    /// <summary>
    /// Gets the channel order and channel size of the pixels.
    /// </summary>
    public RawPixelLayout Layout { get; }

    /// <summary>
    /// Gets how the alpha channel relates to the colour channels. Buffers made by CodeBrix.Imaging are always
    /// <see cref="PixelAlphaRepresentation.Unassociated"/> (straight alpha).
    /// </summary>
    public PixelAlphaRepresentation Alpha { get; }

    /// <summary>
    /// Gets the bytes of the ICC profile the pixel samples are encoded in, or <c>null</c> when the samples are sRGB.
    /// </summary>
    public byte[] IccProfile { get; }

    /// <summary>
    /// Gets the size of one pixel in bytes for a layout.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <returns>4 for <see cref="RawPixelLayout.Rgba8888"/> and <see cref="RawPixelLayout.Bgra8888"/>, 8 for
    /// <see cref="RawPixelLayout.Rgba16161616"/>, 16 for <see cref="RawPixelLayout.RgbaF32"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="layout"/> is not a defined value.</exception>
    public static int GetBytesPerPixel(RawPixelLayout layout) => layout switch
    {
        RawPixelLayout.Rgba8888 => 4,
        RawPixelLayout.Bgra8888 => 4,
        RawPixelLayout.Rgba16161616 => 8,
        RawPixelLayout.RgbaF32 => 16,
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, "Not a defined RawPixelLayout value."),
    };
}
