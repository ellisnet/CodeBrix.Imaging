namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// Selects how alpha is represented in the image a view transform produces.
/// </summary>
public enum AlphaOutput
{
    /// <summary>
    /// Straight (unassociated) alpha: the colour channels hold the display-encoded colour and are not scaled by alpha.
    /// This is the representation every <see cref="Image"/> in this library assumes.
    /// </summary>
    Straight = 0,

    /// <summary>
    /// Premultiplied (associated) alpha: each display-encoded colour channel is multiplied by alpha before quantizing.
    /// </summary>
    /// <remarks>
    /// The image does not record that its pixels are premultiplied: every other part of the library (processing,
    /// encoders, <see cref="Image.ToRawPixelBuffer(PixelFormats.RawPixelLayout)"/>, which labels its output
    /// <see cref="PixelFormats.PixelAlphaRepresentation.Unassociated"/>) treats them as straight alpha. Use this
    /// output only to hand the pixels to something that expects premultiplied alpha, and build the
    /// <see cref="PixelFormats.RawPixelBuffer"/> yourself with
    /// <see cref="PixelFormats.PixelAlphaRepresentation.Associated"/>, for example
    /// <c>image.CopyPixelDataTo(bytes)</c> followed by <c>new RawPixelBuffer(bytes, width, height, width * 4,
    /// RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Associated, image.Metadata.IccProfile?.ToByteArray())</c>
    /// for an <c>Image&lt;Rgba32&gt;</c> (<c>width * 8</c> and <see cref="PixelFormats.RawPixelLayout.Rgba16161616"/>
    /// for an <c>Image&lt;Rgba64&gt;</c>). To save or further process the image, ask for
    /// <see cref="Straight"/> instead.
    /// </remarks>
    Premultiplied = 1,
}
