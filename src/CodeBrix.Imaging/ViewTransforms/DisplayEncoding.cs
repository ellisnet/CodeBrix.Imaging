namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// Identifies the display encoding (primaries plus transfer function) of the values a view transform produces.
/// </summary>
public enum DisplayEncoding
{
    /// <summary>sRGB: Rec.709 primaries, D65 white and the piecewise sRGB transfer function (IEC 61966-2-1).</summary>
    Srgb = 0,

    /// <summary>Display P3: P3 primaries, D65 white and the piecewise sRGB transfer function.</summary>
    DisplayP3 = 1,

    /// <summary>Any other encoding, reported by a transform whose output is not one of the encodings above.</summary>
    Other = 2,
}
