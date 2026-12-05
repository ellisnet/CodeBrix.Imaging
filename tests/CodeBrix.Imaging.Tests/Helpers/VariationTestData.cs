using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.Imaging.Fonts;

namespace CodeBrix.Imaging.Tests.Helpers;

/// <summary>
/// Builds small big-endian byte arrays for the font-variation decoder tests, and loads the variable test fonts.
/// </summary>
internal sealed class VariationTestData
{
    public const string RobotoVariable = "RobotoVariable.Roboto.ttf";
    public const string SourceCodeCff2 = "SourceCodeProCff2.SourceCodeVF-Upright.otf";
    public const string SourceSerifCff2 = "SourceSerif4Cff2.SourceSerif4Variable-Roman.otf";

    private readonly List<byte> bytes = new();

    public int Length => bytes.Count;

    public VariationTestData U8(params int[] values)
    {
        foreach (var v in values) bytes.Add((byte)v);
        return this;
    }

    public VariationTestData U16(params int[] values)
    {
        foreach (var v in values)
        {
            bytes.Add((byte)(v >> 8));
            bytes.Add((byte)v);
        }

        return this;
    }

    public VariationTestData U32(params long[] values)
    {
        foreach (var v in values)
        {
            bytes.Add((byte)(v >> 24));
            bytes.Add((byte)(v >> 16));
            bytes.Add((byte)(v >> 8));
            bytes.Add((byte)v);
        }

        return this;
    }

    /// <summary>Appends F2Dot14 values.</summary>
    public VariationTestData F2Dot14(params double[] values)
    {
        foreach (var v in values) U16((int)Math.Round(v * 16384) & 0xFFFF);
        return this;
    }

    public byte[] ToArray() => bytes.ToArray();

    /// <summary>
    /// A one-axis ItemVariationStore with two regions - region 0 peaks at +1, region 1 at -1 - and one data
    /// subtable of two items: item 0 = (100, -20), item 1 = (-300, 7) (first column words, second bytes).
    /// </summary>
    public static byte[] TwoRegionStore(bool longWords = false)
    {
        var data = new VariationTestData()
            .U16(1).U32(12).U16(1).U32(28) // format, region list at 12, one data subtable at 28
            .U16(1, 2) // axisCount, regionCount
            .F2Dot14(0, 1, 1) // region 0: start, peak, end
            .F2Dot14(-1, -1, 0); // region 1
        if (data.Length != 28) throw new InvalidOperationException("Store layout is off.");

        if (longWords)
            data.U16(2, 0x8001, 2).U16(0, 1).U32(100).U16(-20 & 0xFFFF).U32(-300 & 0xFFFFFFFF).U16(7);
        else
            data.U16(2, 1, 2).U16(0, 1).U16(100).U8(-20 & 0xFF).U16(-300 & 0xFFFF).U8(7);

        return data.ToArray();
    }

    /// <summary>Loads one of the embedded variable test fonts into a new collection.</summary>
    public static FontFamily LoadFamily(string resourceName) => FontTestHelper.LoadFont(resourceName);

    /// <summary>A copy of an embedded test font's bytes.</summary>
    public static byte[] ReadFontBytes(string resourceName)
    {
        using var stream = FontTestHelper.GetFontStream(resourceName);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
