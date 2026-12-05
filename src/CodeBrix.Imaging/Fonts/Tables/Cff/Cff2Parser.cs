using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CodeBrix.Imaging.Fonts.Tables.Variations;

namespace CodeBrix.Imaging.Fonts.Tables.Cff;

/// <summary>
/// Reads a 'CFF2' table: header, Top DICT, global subroutines, CharStrings, Font DICTs with their Private DICTs
/// and local subroutines, FDSelect, and the variation store that charstring blends refer to.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/cff2
/// </summary>
internal static class Cff2Parser
{
    private const int OpCharStrings = 17;
    private const int OpPrivate = 18;
    private const int OpSubrs = 19;
    private const int OpVsIndex = 22;
    private const int OpBlend = 23;
    private const int OpVStore = 24;
    private const int OpFDArray = (12 << 8) | 36;
    private const int OpFDSelect = (12 << 8) | 37;

    public static Cff2Table Parse(byte[] data)
    {
        // uint8 majorVersion (2), uint8 minorVersion, uint8 headerSize, uint16 topDICTSize
        var major = VariationData.ReadUInt8(data, 0);
        if (major != 2) throw new InvalidFontFileException($"Unsupported CFF2 major version {major}.");

        int headerSize = VariationData.ReadUInt8(data, 2);
        int topDictSize = VariationData.ReadUInt16(data, 3);

        var top = ReadDict(data, headerSize, topDictSize, null);
        var charStringsOffset = GetInt(top, OpCharStrings, 0);
        var fdArrayOffset = GetInt(top, OpFDArray, 0);
        var fdSelectOffset = GetInt(top, OpFDSelect, 0);
        var vstoreOffset = GetInt(top, OpVStore, 0);
        if (charStringsOffset <= 0) throw new InvalidFontFileException("CFF2 table has no CharStrings.");

        var globalSubrs = ReadIndex(data, headerSize + topDictSize, out _);

        ItemVariationStore store = null;
        if (vstoreOffset > 0)
        {
            // uint16 length, then the ItemVariationStore itself.
            store = ItemVariationStore.Load(data, vstoreOffset + 2);
        }

        var charStrings = ReadIndex(data, charStringsOffset, out _);
        var glyphCount = charStrings.Length;

        // Font DICTs (the FDArray is required in CFF2) and their Private DICTs.
        var localSubrs = new List<byte[][]>();
        var vsIndexes = new List<int>();
        if (fdArrayOffset > 0)
        {
            var fontDicts = ReadIndexRanges(data, fdArrayOffset);
            foreach (var (start, length) in fontDicts)
            {
                var fontDict = ReadDict(data, start, length, store);
                byte[][] subrs = Array.Empty<byte[]>();
                var vsIndex = 0;
                if (fontDict.TryGetValue(OpPrivate, out var privateOperands) && privateOperands.Count >= 2)
                {
                    var privateSize = (int)privateOperands[0];
                    var privateOffset = (int)privateOperands[1];
                    var privateDict = ReadDict(data, privateOffset, privateSize, store);
                    vsIndex = GetInt(privateDict, OpVsIndex, 0);
                    var subrsOffset = GetInt(privateDict, OpSubrs, 0);
                    if (subrsOffset > 0) subrs = ReadIndex(data, privateOffset + subrsOffset, out _);
                }

                localSubrs.Add(subrs);
                vsIndexes.Add(vsIndex);
            }
        }

        if (localSubrs.Count == 0)
        {
            localSubrs.Add(Array.Empty<byte[]>());
            vsIndexes.Add(0);
        }

        var fdSelect = fdSelectOffset > 0 ? ReadFDSelect(data, fdSelectOffset, glyphCount) : null;

        var glyphs = new CffGlyphData[glyphCount];
        for (var i = 0; i < glyphCount; i++)
        {
            var fd = fdSelect is null ? 0 : fdSelect[i];
            if (fd >= localSubrs.Count) fd = 0;

            glyphs[i] = new CffGlyphData((ushort)i, globalSubrs, localSubrs[fd], charStrings[i], store, vsIndexes[fd],
                null);
        }

        return new Cff2Table(glyphs, store);
    }

    private static int GetInt(Dictionary<int, List<double>> dict, int op, int fallback)
        => dict.TryGetValue(op, out var operands) && operands.Count > 0 ? (int)operands[operands.Count - 1] : fallback;

    /// <summary>Reads a CFF2 INDEX (uint32 count) and returns its objects.</summary>
    internal static byte[][] ReadIndex(byte[] data, int offset, out int end)
    {
        var ranges = ReadIndexRanges(data, offset, out end);
        var result = new byte[ranges.Count][];
        for (var i = 0; i < ranges.Count; i++)
        {
            var (start, length) = ranges[i];
            VariationData.Check(data, start, length);
            result[i] = data.AsSpan(start, length).ToArray();
        }

        return result;
    }

    private static List<(int Start, int Length)> ReadIndexRanges(byte[] data, int offset)
        => ReadIndexRanges(data, offset, out _);

    private static List<(int Start, int Length)> ReadIndexRanges(byte[] data, int offset, out int end)
    {
        // uint32 count, uint8 offSize, Offset offset[count + 1], uint8 data[]
        var count = (int)VariationData.ReadUInt32(data, offset);
        var ranges = new List<(int, int)>(count);
        if (count == 0)
        {
            end = offset + 4;
            return ranges;
        }

        int offSize = VariationData.ReadUInt8(data, offset + 4);
        if (offSize is < 1 or > 4) throw new InvalidFontFileException("Invalid CFF2 INDEX offset size.");

        var offsetsStart = offset + 5;
        var dataStart = offsetsStart + (count + 1) * offSize - 1;
        var previous = ReadOffset(data, offsetsStart, offSize);
        for (var i = 1; i <= count; i++)
        {
            var next = ReadOffset(data, offsetsStart + i * offSize, offSize);
            if (next < previous) throw new InvalidFontFileException("Invalid CFF2 INDEX offsets.");

            ranges.Add((dataStart + previous, next - previous));
            previous = next;
        }

        end = dataStart + previous;
        return ranges;
    }

    private static int ReadOffset(byte[] data, int at, int size)
    {
        VariationData.Check(data, at, size);
        var value = 0;
        for (var i = 0; i < size; i++) value = (value << 8) | data[at + i];

        return value;
    }

    private static int[] ReadFDSelect(byte[] data, int offset, int glyphCount)
    {
        var map = new int[glyphCount];
        var format = VariationData.ReadUInt8(data, offset);
        switch (format)
        {
            case 0:
                for (var i = 0; i < glyphCount; i++) map[i] = VariationData.ReadUInt8(data, offset + 1 + i);
                break;
            case 3:
            {
                // uint16 nRanges, { uint16 first, uint8 fd }[nRanges], uint16 sentinel
                int nRanges = VariationData.ReadUInt16(data, offset + 1);
                for (var r = 0; r < nRanges; r++)
                {
                    var at = offset + 3 + r * 3;
                    int first = VariationData.ReadUInt16(data, at);
                    int fd = VariationData.ReadUInt8(data, at + 2);
                    int next = VariationData.ReadUInt16(data, at + 3);
                    for (var g = first; g < next && g < glyphCount; g++) map[g] = fd;
                }

                break;
            }

            case 4:
            {
                // uint32 nRanges, { uint32 first, uint16 fd }[nRanges], uint32 sentinel
                var nRanges = (int)VariationData.ReadUInt32(data, offset + 1);
                for (var r = 0; r < nRanges; r++)
                {
                    var at = offset + 5 + r * 6;
                    var first = (int)VariationData.ReadUInt32(data, at);
                    int fd = VariationData.ReadUInt16(data, at + 4);
                    var next = (int)VariationData.ReadUInt32(data, at + 6);
                    for (var g = first; g < next && g < glyphCount; g++) map[g] = fd;
                }

                break;
            }

            default:
                throw new InvalidFontFileException($"Unsupported CFF2 FDSelect format {format}.");
        }

        return map;
    }

    /// <summary>
    /// Reads a CFF2 DICT into operator -> operands. A blend inside a DICT keeps its default values (the DICT
    /// entries this reader uses - offsets, sizes and vsindex - never vary).
    /// </summary>
    private static Dictionary<int, List<double>> ReadDict(byte[] data, int offset, int length,
        ItemVariationStore store)
    {
        VariationData.Check(data, offset, length);
        var result = new Dictionary<int, List<double>>();
        var operands = new List<double>();
        var vsIndex = 0;
        var at = offset;
        var end = offset + length;
        while (at < end)
        {
            int b0 = data[at++];
            if (b0 <= 24 || b0 == 12)
            {
                var op = b0;
                if (b0 == 12)
                {
                    if (at >= end) throw new InvalidFontFileException("Truncated CFF2 DICT operator.");
                    op = (12 << 8) | data[at++];
                }

                if (op == OpBlend)
                {
                    if (operands.Count == 0) throw new InvalidFontFileException("Invalid CFF2 DICT blend.");

                    var n = (int)operands[operands.Count - 1];
                    operands.RemoveAt(operands.Count - 1);
                    var k = store?.GetRegionIndexCount(vsIndex) ?? 0;
                    var deltaCount = n * k;
                    if (n < 0 || deltaCount > operands.Count)
                        throw new InvalidFontFileException("Invalid CFF2 DICT blend operand count.");

                    operands.RemoveRange(operands.Count - deltaCount, deltaCount);
                    continue;
                }

                if (op == OpVsIndex && operands.Count > 0) vsIndex = (int)operands[operands.Count - 1];

                result[op] = operands;
                operands = new List<double>();
                continue;
            }

            operands.Add(ReadOperand(data, ref at, b0));
        }

        return result;
    }

    private static double ReadOperand(byte[] data, ref int at, int b0)
    {
        switch (b0)
        {
            case 28:
                var shortValue = VariationData.ReadInt16(data, at);
                at += 2;
                return shortValue;
            case 29:
                var intValue = VariationData.ReadInt32(data, at);
                at += 4;
                return intValue;
            case 30:
                return ReadReal(data, ref at);
            case >= 32 and <= 246:
                return b0 - 139;
            case >= 247 and <= 250:
                return (b0 - 247) * 256 + VariationData.ReadUInt8(data, at++) + 108;
            case >= 251 and <= 254:
                return -(b0 - 251) * 256 - VariationData.ReadUInt8(data, at++) - 108;
            default:
                throw new InvalidFontFileException($"Invalid CFF2 DICT byte {b0}.");
        }
    }

    private static double ReadReal(byte[] data, ref int at)
    {
        var text = new StringBuilder();
        while (true)
        {
            int b = VariationData.ReadUInt8(data, at++);
            for (var shift = 4; shift >= 0; shift -= 4)
            {
                var nibble = (b >> shift) & 0xF;
                switch (nibble)
                {
                    case <= 9:
                        text.Append((char)('0' + nibble));
                        break;
                    case 0xA:
                        text.Append('.');
                        break;
                    case 0xB:
                        text.Append('E');
                        break;
                    case 0xC:
                        text.Append("E-");
                        break;
                    case 0xE:
                        text.Append('-');
                        break;
                    case 0xF:
                        return double.TryParse(text.ToString(), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out var value)
                            ? value
                            : 0D;
                }
            }
        }
    }
}
