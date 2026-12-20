namespace CodeBrix.Imaging.PixelFormats;

/// <summary>
/// The memory layout of the pixels in a <see cref="RawPixelBuffer"/>: the order of the channels and the size of each
/// channel. Every layout has four channels in the order its name gives. Multi-byte channels are stored in the
/// machine's native byte order, as native graphics libraries expect them. The member names are the names Skia (and
/// so CodeBrix.GraphicsCore and SkiaSharp) gives the same layouts in its <c>SKColorType</c> enumeration.
/// </summary>
public enum RawPixelLayout
{
    /// <summary>
    /// Four bytes per pixel in the order R, G, B, A; each channel 0 to 255. The layout of <see cref="Rgba32"/>.
    /// </summary>
    Rgba8888,

    /// <summary>
    /// Four bytes per pixel in the order B, G, R, A; each channel 0 to 255. The layout of <see cref="Bgra32"/>.
    /// </summary>
    Bgra8888,

    /// <summary>
    /// Eight bytes per pixel: four unsigned 16-bit channels in the order R, G, B, A; each channel 0 to 65535. The
    /// layout of <see cref="Rgba64"/>.
    /// </summary>
    Rgba16161616,

    /// <summary>
    /// Sixteen bytes per pixel: four 32-bit floating-point channels in the order R, G, B, A; 0 to 1 is the normal
    /// range. The layout of <see cref="RgbaVector"/>.
    /// </summary>
    RgbaF32,
}
