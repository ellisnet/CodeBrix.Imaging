using System;
using System.Buffers.Binary;

namespace CodeBrix.Imaging.Metadata.Profiles.Icc;

/// <summary>
/// Reads the data colour space of an ICC profile (header bytes 16 to 19, ICC.1 7.2.6) straight from its bytes,
/// without parsing the rest of the profile. Encoders and decoders use it to check that a profile describes the
/// samples it travels with: a GRAY profile for one-channel grayscale, an RGB profile for three-channel colour.
/// </summary>
internal static class IccDataColorSpace
{
    /// <summary>
    /// The offset of the data colour space field in the profile header.
    /// </summary>
    private const int Offset = 16;

    /// <summary>
    /// Gets a value indicating whether the profile's data colour space is the given one.
    /// </summary>
    /// <param name="profile">The profile bytes.</param>
    /// <param name="colorSpace">The colour space to test for.</param>
    /// <returns><see langword="true"/> when the profile is long enough to hold the field and the field matches.</returns>
    internal static bool Is(ReadOnlySpan<byte> profile, IccColorSpaceType colorSpace)
        => profile.Length >= Offset + 4 && BinaryPrimitives.ReadUInt32BigEndian(profile.Slice(Offset, 4)) == (uint)colorSpace;

    /// <summary>
    /// Gets a value indicating whether the profile's data colour space suits samples with the given number of
    /// colour channels (alpha not counted): GRAY for one channel, RGB for three. Any other channel count, or a
    /// profile too short to hold the field, does not match.
    /// </summary>
    /// <param name="profile">The profile bytes.</param>
    /// <param name="colorChannels">The number of colour channels the samples have.</param>
    /// <returns><see langword="true"/> when the profile suits the samples.</returns>
    internal static bool Matches(ReadOnlySpan<byte> profile, int colorChannels) => colorChannels switch
    {
        1 => Is(profile, IccColorSpaceType.Gray),
        3 => Is(profile, IccColorSpaceType.Rgb),
        _ => false,
    };
}
