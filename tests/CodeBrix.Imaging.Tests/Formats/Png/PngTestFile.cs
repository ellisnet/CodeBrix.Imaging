using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//Builds and parses PNG files byte by byte from the PNG specification (W3C PNG, third edition),
//independently of the library's own PNG code: signature, chunk layout, CRC-32 and zlib streams
internal static class PngTestFile
{
    public static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static readonly uint[] CrcTable = CreateCrcTable();

    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }

    public static uint Crc(ReadOnlySpan<byte> data)
    {
        uint c = 0xFFFFFFFFu;
        foreach (byte b in data)
        {
            c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        }

        return c ^ 0xFFFFFFFFu;
    }

    public static byte[] Chunk(string type, byte[] data)
    {
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), Crc(chunk.AsSpan(4, 4 + data.Length)));
        return chunk;
    }

    public static byte[] Ihdr(int width, int height, byte bitDepth, byte colorType, byte interlace = 0)
    {
        var data = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(data, width);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4), height);
        data[8] = bitDepth;
        data[9] = colorType;
        data[12] = interlace;
        return Chunk("IHDR", data);
    }

    public static byte[] Zlib(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    public static byte[] Inflate(byte[] zlibData)
    {
        using var input = new MemoryStream(zlibData);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    //IDAT for unfiltered (filter type 0) rows of raw sample bytes
    public static byte[] Idat(params byte[][] rows)
    {
        using var raw = new MemoryStream();
        foreach (byte[] row in rows)
        {
            raw.WriteByte(0);
            raw.Write(row);
        }

        return Chunk("IDAT", Zlib(raw.ToArray()));
    }

    public static byte[] Iend() => Chunk("IEND", Array.Empty<byte>());

    public static byte[] Iccp(string keyword, byte compressionMethod, byte[] compressedProfile)
    {
        byte[] name = Encoding.Latin1.GetBytes(keyword);
        var data = new byte[name.Length + 2 + compressedProfile.Length];
        name.CopyTo(data, 0);
        data[name.Length] = 0;
        data[name.Length + 1] = compressionMethod;
        compressedProfile.CopyTo(data, name.Length + 2);
        return Chunk("iCCP", data);
    }

    public static byte[] Build(params byte[][] chunks)
    {
        using var file = new MemoryStream();
        file.Write(Signature);
        foreach (byte[] chunk in chunks)
        {
            file.Write(chunk);
        }

        return file.ToArray();
    }

    //A 2 x 2 8-bit RGB image with the given chunks placed between IHDR and IDAT
    public static byte[] Rgb2x2(params byte[][] beforeIdat)
    {
        var chunks = new List<byte[]> { Ihdr(2, 2, 8, 2) };
        chunks.AddRange(beforeIdat);
        chunks.Add(Idat(new byte[] { 255, 0, 0, 0, 255, 0 }, new byte[] { 0, 0, 255, 10, 20, 30 }));
        chunks.Add(Iend());
        return Build(chunks.ToArray());
    }

    public static List<(string Type, byte[] Data)> ParseChunks(byte[] png)
    {
        if (!png.AsSpan(0, 8).SequenceEqual(Signature))
        {
            throw new InvalidDataException("Not a PNG signature.");
        }

        var chunks = new List<(string Type, byte[] Data)>();
        int offset = 8;
        while (offset < png.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            string type = Encoding.ASCII.GetString(png, offset + 4, 4);
            byte[] data = png.AsSpan(offset + 8, length).ToArray();
            uint crc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length));
            if (crc != Crc(png.AsSpan(offset + 4, 4 + length)))
            {
                throw new InvalidDataException($"Bad CRC on {type}.");
            }

            chunks.Add((type, data));
            offset += 12 + length;
        }

        return chunks;
    }
}
