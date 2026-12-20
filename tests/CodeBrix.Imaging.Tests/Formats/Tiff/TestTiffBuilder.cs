using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//Writes little-endian classic TIFF and BigTIFF files byte by byte from the TIFF 6.0 and BigTIFF specifications, so tests
//have files that do not come from the library's own encoder (and can use features the encoder does not write, such as
//BigTIFF, JPEGTables or deliberately corrupt strips). Each directory's strips are written first, then its out-of-line
//tag values, then the directory itself; StripOffsets and StripByteCounts are added from the strips given.
internal static class TestTiffBuilder
{
    public const ushort Ascii = 2;
    public const ushort Short = 3;
    public const ushort Long = 4;
    public const ushort Rational = 5;
    public const ushort Undefined = 7;
    public const ushort Long8 = 16;

    public const ushort ImageWidth = 256;
    public const ushort ImageLength = 257;
    public const ushort BitsPerSample = 258;
    public const ushort Compression = 259;
    public const ushort PhotometricInterpretation = 262;
    public const ushort ImageDescription = 270;
    public const ushort StripOffsets = 273;
    public const ushort SamplesPerPixel = 277;
    public const ushort RowsPerStrip = 278;
    public const ushort StripByteCounts = 279;
    public const ushort JpegTables = 347;

    internal sealed record Entry(ushort Tag, ushort Type, ulong Count, byte[] Value);

    internal sealed class Directory
    {
        public List<Entry> Entries { get; } = new();

        public List<byte[]> Strips { get; } = new();

        public Directory Add(ushort tag, ushort type, ulong count, byte[] value)
        {
            this.Entries.Add(new Entry(tag, type, count, value));
            return this;
        }

        public Directory AddShort(ushort tag, params ushort[] values)
        {
            var bytes = new byte[values.Length * 2];
            for (var i = 0; i < values.Length; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), values[i]);
            }

            return this.Add(tag, Short, (ulong)values.Length, bytes);
        }

        public Directory AddLong(ushort tag, params uint[] values)
        {
            var bytes = new byte[values.Length * 4];
            for (var i = 0; i < values.Length; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
            }

            return this.Add(tag, Long, (ulong)values.Length, bytes);
        }

        public Directory AddAscii(ushort tag, string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value + "\0");
            return this.Add(tag, Ascii, (ulong)bytes.Length, bytes);
        }

        public Directory AddUndefined(ushort tag, byte[] value) => this.Add(tag, Undefined, (ulong)value.Length, value);

        public Directory AddStrip(byte[] data)
        {
            this.Strips.Add(data);
            return this;
        }
    }

    //A width x height 8-bit grayscale (BlackIsZero) directory whose single uncompressed strip holds the given samples.
    public static Directory Gray8(int width, int height, byte[] samples, ushort compression = 1)
        => new Directory()
            .AddLong(ImageWidth, (uint)width)
            .AddLong(ImageLength, (uint)height)
            .AddShort(BitsPerSample, 8)
            .AddShort(Compression, compression)
            .AddShort(PhotometricInterpretation, 1)
            .AddShort(SamplesPerPixel, 1)
            .AddLong(RowsPerStrip, (uint)height)
            .AddStrip(samples);

    public static byte[] Build(bool bigTiff, params Directory[] directories) => Build(bigTiff, 0, directories);

    //Writes the TIFF the way earlier library versions wrote a TIFF into a stream at position `origin`: the bytes are
    //meant to follow `origin` bytes of other data, and every offset in them (IFD pointers, out-of-line values, strips)
    //counts from the start of that stream instead of from the TIFF header.
    public static byte[] BuildLegacyAbsolute(long origin, bool bigTiff, params Directory[] directories)
        => Build(bigTiff, (ulong)origin, directories);

    private static byte[] Build(bool bigTiff, ulong offsetBase, Directory[] directories)
    {
        using var output = new MemoryStream();
        var buffer = new byte[8];

        output.Write("II"u8);
        long nextPointer;
        if (bigTiff)
        {
            WriteUInt16(output, 43);
            WriteUInt16(output, 8);
            WriteUInt16(output, 0);
            nextPointer = output.Position;
            output.Write(new byte[8]);
        }
        else
        {
            WriteUInt16(output, 42);
            nextPointer = output.Position;
            output.Write(new byte[4]);
        }

        var inlineSize = bigTiff ? 8 : 4;
        foreach (var directory in directories)
        {
            var stripOffsets = new List<ulong>();
            foreach (var strip in directory.Strips)
            {
                stripOffsets.Add((ulong)output.Position + offsetBase);
                output.Write(strip);
                if ((output.Position & 1) != 0)
                {
                    output.WriteByte(0);
                }
            }

            var entries = directory.Entries.ToList();
            entries.Add(OffsetsEntry(StripOffsets, bigTiff, stripOffsets));
            entries.Add(OffsetsEntry(StripByteCounts, bigTiff, directory.Strips.Select(s => (ulong)s.Length).ToList()));
            entries.Sort((a, b) => a.Tag.CompareTo(b.Tag));

            //Out-of-line values, then the directory that points at them.
            var valueOffsets = new Dictionary<Entry, ulong>();
            foreach (var entry in entries.Where(e => e.Value.Length > inlineSize))
            {
                valueOffsets[entry] = (ulong)output.Position + offsetBase;
                output.Write(entry.Value);
                if ((output.Position & 1) != 0)
                {
                    output.WriteByte(0);
                }
            }

            var directoryOffset = (ulong)output.Position;
            Patch(output, nextPointer, directoryOffset + offsetBase, bigTiff);

            if (bigTiff)
            {
                WriteUInt64(output, (ulong)entries.Count);
            }
            else
            {
                WriteUInt16(output, (ushort)entries.Count);
            }

            foreach (var entry in entries)
            {
                WriteUInt16(output, entry.Tag);
                WriteUInt16(output, entry.Type);
                if (bigTiff)
                {
                    WriteUInt64(output, entry.Count);
                }
                else
                {
                    WriteUInt32(output, (uint)entry.Count);
                }

                Array.Clear(buffer);
                if (valueOffsets.TryGetValue(entry, out var valueOffset))
                {
                    BinaryPrimitives.WriteUInt64LittleEndian(buffer, valueOffset);
                }
                else
                {
                    entry.Value.CopyTo(buffer, 0);
                }

                output.Write(buffer, 0, inlineSize);
            }

            nextPointer = output.Position;
            output.Write(new byte[inlineSize]);
        }

        return output.ToArray();
    }

    //Returns the JPEG's DQT and DHT segments wrapped in SOI ... EOI: an abbreviated table-specification stream as used by
    //the TIFF JPEGTables tag (TIFF Technical Note 2).
    public static byte[] ExtractJpegTables(byte[] jpeg)
    {
        using var tables = new MemoryStream();
        tables.Write([0xFF, 0xD8]);
        var position = 2;
        while (position + 4 <= jpeg.Length && jpeg[position] == 0xFF)
        {
            var marker = jpeg[position + 1];
            if (marker == 0xDA)
            {
                break;
            }

            var length = (jpeg[position + 2] << 8) | jpeg[position + 3];
            if (marker is 0xDB or 0xC4)
            {
                tables.Write(jpeg, position, length + 2);
            }

            position += length + 2;
        }

        tables.Write([0xFF, 0xD9]);
        return tables.ToArray();
    }

    private static Entry OffsetsEntry(ushort tag, bool bigTiff, List<ulong> values)
    {
        var size = bigTiff ? 8 : 4;
        var bytes = new byte[values.Count * size];
        for (var i = 0; i < values.Count; i++)
        {
            if (bigTiff)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(i * size), values[i]);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * size), checked((uint)values[i]));
            }
        }

        return new Entry(tag, bigTiff ? Long8 : Long, (ulong)values.Count, bytes);
    }

    private static void Patch(MemoryStream output, long at, ulong value, bool bigTiff)
    {
        var back = output.Position;
        output.Position = at;
        if (bigTiff)
        {
            WriteUInt64(output, value);
        }
        else
        {
            WriteUInt32(output, checked((uint)value));
        }

        output.Position = back;
    }

    private static void WriteUInt16(Stream stream, ushort value)
    {
        Span<byte> b = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(b, value);
        stream.Write(b);
    }

    private static void WriteUInt32(Stream stream, uint value)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, value);
        stream.Write(b);
    }

    private static void WriteUInt64(Stream stream, ulong value)
    {
        Span<byte> b = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(b, value);
        stream.Write(b);
    }
}
