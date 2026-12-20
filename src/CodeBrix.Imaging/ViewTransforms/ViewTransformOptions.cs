using CodeBrix.Imaging.Metadata.Profiles.Icc;

namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// Settings shared by every view transform: the exposure applied to the scene-linear input and the way the
/// display-encoded result is quantized into an image. <see cref="Agx.AgxOptions"/> extends these with the
/// settings of the built-in AgX transform.
/// </summary>
public class ViewTransformOptions
{
    /// <summary>
    /// Gets or sets the exposure adjustment in stops. The scene-linear colour is multiplied by 2^Exposure before the
    /// view transform. The default is 0.
    /// </summary>
    public float Exposure { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether triangular (TPDF) dither is added before quantizing the colour channels.
    /// The dither is computed from the pixel coordinates and <see cref="DitherSeed"/>, so the same input and seed always
    /// give the same output. Values within half a quantization step of black or white are not dithered, so pure black and
    /// white stay clean. The default is <see langword="true"/>.
    /// </summary>
    public bool Dither { get; set; } = true;

    /// <summary>
    /// Gets or sets the seed of the deterministic dither pattern. Different seeds give different, equally valid
    /// patterns. The default is 0.
    /// </summary>
    public int DitherSeed { get; set; }

    /// <summary>
    /// Gets or sets the precision of the produced image: <see cref="OutputBitDepth.Bits8"/> gives an
    /// <c>Image&lt;Rgba32&gt;</c> and <see cref="OutputBitDepth.Bits16"/> an <c>Image&lt;Rgba64&gt;</c>.
    /// The default is <see cref="OutputBitDepth.Bits8"/>.
    /// </summary>
    public OutputBitDepth BitDepth { get; set; } = OutputBitDepth.Bits8;

    /// <summary>
    /// Gets or sets how alpha is represented in the produced image. The default is <see cref="AlphaOutput.Straight"/>.
    /// <see cref="AlphaOutput.Premultiplied"/> pixels are not marked as premultiplied anywhere in the image; see
    /// <see cref="AlphaOutput.Premultiplied"/> for how to hand them to a graphics library as a
    /// <see cref="PixelFormats.RawPixelBuffer"/> with <see cref="PixelFormats.PixelAlphaRepresentation.Associated"/>
    /// rather than through <see cref="Image.ToRawPixelBuffer(PixelFormats.RawPixelLayout)"/>, which labels its
    /// output straight alpha.
    /// </summary>
    public AlphaOutput Alpha { get; set; } = AlphaOutput.Straight;

    /// <summary>
    /// Gets or sets the configuration that supplies the memory allocator for the produced image and the maximum degree
    /// of parallelism. <see langword="null"/> (the default) means <see cref="Configuration.Default"/>.
    /// </summary>
    public Configuration Configuration { get; set; }

    /// <summary>
    /// Gets or sets an ICC profile that describes the produced image's pixels, for an output encoding the library does
    /// not describe itself (for example <see cref="DisplayEncoding.Other"/>) or to replace the profile it would attach.
    /// When set, the produced image's <see cref="Metadata.ImageMetadata.IccProfile"/> is a copy of this profile.
    /// When <see langword="null"/> (the default), the library attaches a Display P3 profile to
    /// <see cref="DisplayEncoding.DisplayP3"/> output and no profile to sRGB and <see cref="DisplayEncoding.Other"/>
    /// output (a missing profile means sRGB). The profile is metadata only; it never changes the pixels.
    /// </summary>
    public IccProfile IccProfile { get; set; }
}
