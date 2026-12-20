using System;
using System.Text;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;

namespace CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;

//GRAY and RGB ICC profiles synthesized by the library's own JPEG XL profile synthesis (no external files), plus an
//independent reader of a profile's data colour space: the four ASCII bytes at header offset 16 (ICC.1 7.2.6).
internal static class IccColorSpaceTestProfiles
{
    //A grayscale profile with the sRGB transfer curve and D65 white ('GRAY').
    internal static readonly byte[] Gray = JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 1, WhitePoint = 1, TransferFunction = 13 });

    //A grayscale profile with a linear transfer curve ('GRAY'), different bytes from Gray.
    internal static readonly byte[] GrayLinear = JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 1, WhitePoint = 1, TransferFunction = 8 });

    //An sRGB profile ('RGB ').
    internal static readonly byte[] Srgb = JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 0, WhitePoint = 1, Primaries = 1, TransferFunction = 13 });

    //A wide gamut (Display P3) RGB profile ('RGB '), different bytes from Srgb.
    internal static readonly byte[] WideRgb = JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 0, WhitePoint = 1, Primaries = 11, TransferFunction = 13 });

    //The data colour space signature of a profile, read straight from its header bytes.
    internal static string ColorSpaceOf(byte[] profile)
    {
        if (profile.Length < 20)
        {
            throw new ArgumentException("Too short to be an ICC profile.", nameof(profile));
        }

        return Encoding.ASCII.GetString(profile, 16, 4);
    }
}
