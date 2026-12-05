using System;
using System.Buffers.Binary;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// Big-endian reads at absolute offsets inside one font table's raw bytes. Every read is bounds-checked and a
/// read past the end throws <see cref="InvalidFontFileException"/>, so a damaged variation table fails loudly
/// (and only when a caller asked for variations) instead of reading garbage.
/// </summary>
internal static class VariationData
{
    public const float F2Dot14Scale = 16384F;

    public static byte ReadUInt8(byte[] data, int offset)
    {
        Check(data, offset, 1);
        return data[offset];
    }

    public static sbyte ReadInt8(byte[] data, int offset)
    {
        Check(data, offset, 1);
        return unchecked((sbyte)data[offset]);
    }

    public static ushort ReadUInt16(byte[] data, int offset)
    {
        Check(data, offset, 2);
        return BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset, 2));
    }

    public static short ReadInt16(byte[] data, int offset)
    {
        Check(data, offset, 2);
        return BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(offset, 2));
    }

    public static uint ReadUInt24(byte[] data, int offset)
    {
        Check(data, offset, 3);
        return (uint)((data[offset] << 16) | (data[offset + 1] << 8) | data[offset + 2]);
    }

    public static uint ReadUInt32(byte[] data, int offset)
    {
        Check(data, offset, 4);
        return BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset, 4));
    }

    public static int ReadInt32(byte[] data, int offset)
    {
        Check(data, offset, 4);
        return BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(offset, 4));
    }

    public static float ReadF2Dot14(byte[] data, int offset) => ReadInt16(data, offset) / F2Dot14Scale;

    public static float ReadFixed(byte[] data, int offset) => ReadInt32(data, offset) / 65536F;

    public static string ReadTag(byte[] data, int offset)
    {
        Check(data, offset, 4);
        return new string(new[] { (char)data[offset], (char)data[offset + 1], (char)data[offset + 2], (char)data[offset + 3] });
    }

    /// <summary>Rounds a normalized coordinate to the F2Dot14 grid, as the OpenType specification requires.</summary>
    public static float RoundToF2Dot14(float value) => MathF.Round(value * F2Dot14Scale) / F2Dot14Scale;

    public static void Check(byte[] data, int offset, int length)
    {
        if (offset < 0 || length < 0 || offset > data.Length - length)
            throw new InvalidFontFileException("Font variation data is truncated or has an offset out of range.");
    }
}
