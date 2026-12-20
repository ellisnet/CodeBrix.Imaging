namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// Identifies the display encoding (primaries plus transfer function) of the values a view transform produces.
/// </summary>
public enum DisplayEncoding
{
    /// <summary>
    /// sRGB: Rec.709 primaries, D65 white and the piecewise sRGB transfer function (IEC 61966-2-1). An image a view
    /// transform produces in this encoding carries no ICC profile, which in this library means sRGB.
    /// </summary>
    Srgb = 0,

    /// <summary>
    /// Display P3: P3 primaries, D65 white and the piecewise sRGB transfer function. An image a view transform produces
    /// in this encoding carries an ICC profile describing Display P3 in
    /// <see cref="Metadata.ImageMetadata.IccProfile"/> (an ICC v4 RGB display profile), so encoders and
    /// <see cref="Image.ToRawPixelBuffer(PixelFormats.RawPixelLayout)"/> pass the encoding on.
    /// </summary>
    DisplayP3 = 1,

    /// <summary>
    /// Any other encoding, reported by a transform whose output is not one of the encodings above. The library does not
    /// know what this encoding is, so the image a view transform produces carries no ICC profile; because a missing
    /// profile is read as sRGB everywhere else, supply a profile that describes the transform's output through
    /// <see cref="ViewTransformOptions.IccProfile"/> (or set <see cref="Metadata.ImageMetadata.IccProfile"/> on the
    /// result) before saving the image or handing it to a graphics library.
    /// </summary>
    Other = 2,
}
