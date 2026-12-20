using System;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.Metadata.Profiles.Icc;

namespace CodeBrix.Imaging.ViewTransforms.Internal;

/// <summary>
/// The ICC profiles that describe the display encodings a view transform can produce, so an image carries an accurate
/// description of its pixels. sRGB gets no profile (a missing profile means sRGB throughout the library) and
/// <see cref="DisplayEncoding.Other"/> gets none because the library does not know what it is.
/// </summary>
internal static class DisplayEncodingIccProfiles
{
    // JPEG XL enumerated encoding: RGB, D65 white (1), P3 primaries (11), sRGB transfer function (13). The synthesized
    // profile is an ICC v4.4 RGB display profile with D50-adapted (Bradford) colorants, a chad tag and the
    // parametric sRGB curve.
    private static readonly Lazy<byte[]> DisplayP3 = new(() => JxlIccSynthesis.Create(
        new JxlColorEncoding
        {
            ColorSpace = 0,
            WhitePoint = 1,
            Primaries = 11,
            TransferFunction = 13,
        },
        "Display P3"));

    /// <summary>Returns a new copy of the ICC profile bytes describing an encoding, or <see langword="null"/> for sRGB and unknown encodings.</summary>
    internal static byte[] Create(DisplayEncoding encoding)
        => encoding == DisplayEncoding.DisplayP3 ? (byte[])DisplayP3.Value.Clone() : null;

    /// <summary>
    /// Sets the profile describing <paramref name="encoding"/> on <paramref name="metadata"/> unless the metadata
    /// already has a profile (an explicit profile always wins). Pixels are never touched.
    /// </summary>
    internal static void AttachTo(ImageMetadata metadata, DisplayEncoding encoding)
    {
        if (metadata.IccProfile is not null)
        {
            return;
        }

        byte[] profile = Create(encoding);
        if (profile is not null)
        {
            metadata.IccProfile = new IccProfile(profile);
        }
    }
}
