using System;
using System.Buffers.Binary;
using System.IO;
using CodeBrix.Imaging.Formats.Jxl;
using CodeBrix.Imaging.Formats.Pbm;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Core;

//Image.LoadRawPixelBuffer with a 16-bit or float layout must keep every bit the file holds: it decodes at high
//precision instead of going through the 8-bit pixel type a format's default decode picks
public class ImageRawPixelBufferPrecisionTests
{
    private const int Width = 3;
    private const int Height = 2;

    //Samples whose low 8 bits are not a copy of the high 8 bits, so an 8-bit round trip cannot reproduce them
    private static Rgba64 PatternSample(int x, int y)
        => new(
            (ushort)(4660 + (x * 7919) + (y * 13)),
            (ushort)(22136 + (x * 311) + (y * 4099)),
            (ushort)(39612 + (x * 17) + (y * 1021)),
            (ushort)(65535 - (x * 3) - (y * 257)));

    private static Image<Rgba64> CreatePattern()
    {
        var image = new Image<Rgba64>(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                image[x, y] = PatternSample(x, y);
            }
        }

        return image;
    }

    private static byte[] Encode(Action<Stream> save)
    {
        using var stream = new MemoryStream();
        save(stream);
        return stream.ToArray();
    }

    //Loads the encoded bytes through the stream overload and the path overload, both with an explicit configuration
    //and with the default one, and checks each result against the typed high-precision decode
    private static RawPixelBuffer LoadThroughEveryOverload(byte[] encoded, string extension, RawPixelLayout layout, byte[] expected)
    {
        string path = Path.Combine(Path.GetTempPath(), $"RawPixelBufferPrecision-{Guid.NewGuid():N}{extension}");
        File.WriteAllBytes(path, encoded);
        try
        {
            RawPixelBuffer fromStream;
            using (var stream = new MemoryStream(encoded))
            {
                fromStream = Image.LoadRawPixelBuffer(Configuration.Default.Clone(), stream, layout);
            }

            RawPixelBuffer fromDefaultStream;
            using (var stream = new MemoryStream(encoded))
            {
                fromDefaultStream = Image.LoadRawPixelBuffer(stream, layout);
            }

            RawPixelBuffer fromPath = Image.LoadRawPixelBuffer(Configuration.Default.Clone(), path, layout);
            RawPixelBuffer fromDefaultPath = Image.LoadRawPixelBuffer(path, layout);

            fromStream.Layout.Should().Be(layout);
            fromStream.Pixels.Should().Equal(expected);
            fromDefaultStream.Pixels.Should().Equal(expected);
            fromPath.Pixels.Should().Equal(expected);
            fromDefaultPath.Pixels.Should().Equal(expected);
            return fromStream;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static byte[] TypedRgba64(byte[] encoded)
    {
        using Image<Rgba64> typed = Image.Load<Rgba64>(encoded);
        return typed.ToRawPixelBuffer(RawPixelLayout.Rgba16161616).Pixels;
    }

    private static byte[] TypedRgbaVector(byte[] encoded)
    {
        using Image<RgbaVector> typed = Image.Load<RgbaVector>(encoded);
        return typed.ToRawPixelBuffer(RawPixelLayout.RgbaF32).Pixels;
    }

    private static byte[] PatternAsRgba16161616()
    {
        using Image<Rgba64> source = CreatePattern();
        return source.ToRawPixelBuffer(RawPixelLayout.Rgba16161616).Pixels;
    }

    //A 3 x 2, 16 bits per sample, uncompressed RGBA (unassociated alpha) baseline TIFF written straight from the
    //TIFF 6.0 specification (little-endian), independent of the library's encoder, which writes 8-bit samples only
    private static byte[] CreateRgba16Tiff()
    {
        const int entryCount = 11;
        const int ifdOffset = 8;
        const int bitsPerSampleOffset = ifdOffset + 2 + (entryCount * 12) + 4;
        const int pixelOffset = bitsPerSampleOffset + 8;
        const int pixelBytes = Width * Height * 8;
        var tiff = new byte[pixelOffset + pixelBytes];
        tiff[0] = (byte)'I';
        tiff[1] = (byte)'I';
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(2), 42);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(4), ifdOffset);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(ifdOffset), entryCount);

        int entry = ifdOffset + 2;
        void Write(ushort tag, ushort type, uint count, uint value)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(entry), tag);
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(entry + 2), type);
            BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(entry + 4), count);
            if (type == 3 && count == 1)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(entry + 8), (ushort)value);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(entry + 8), value);
            }

            entry += 12;
        }

        const ushort shortType = 3;
        const ushort longType = 4;
        Write(256, shortType, 1, Width); //ImageWidth
        Write(257, shortType, 1, Height); //ImageLength
        Write(258, shortType, 4, bitsPerSampleOffset); //BitsPerSample = 16, 16, 16, 16
        Write(259, shortType, 1, 1); //Compression = none
        Write(262, shortType, 1, 2); //PhotometricInterpretation = RGB
        Write(273, longType, 1, pixelOffset); //StripOffsets
        Write(277, shortType, 1, 4); //SamplesPerPixel
        Write(278, shortType, 1, Height); //RowsPerStrip
        Write(279, longType, 1, pixelBytes); //StripByteCounts
        Write(284, shortType, 1, 1); //PlanarConfiguration = chunky
        Write(338, shortType, 1, 2); //ExtraSamples = unassociated alpha
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(entry), 0); //no next IFD

        for (int i = 0; i < 4; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(bitsPerSampleOffset + (i * 2)), 16);
        }

        int o = pixelOffset;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Rgba64 p = PatternSample(x, y);
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(o), p.R);
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(o + 2), p.G);
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(o + 4), p.B);
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(o + 6), p.A);
                o += 8;
            }
        }

        return tiff;
    }

    [Fact]
    public void LoadRawPixelBuffer_keeps_every_bit_of_a_lossless_16_bit_JPEG_XL()
    {
        //Arrange
        byte[] jxl;
        using (Image<Rgba64> source = CreatePattern())
        {
            jxl = Encode(s => source.Save(s, new JxlEncoder { Lossless = true }));
        }

        byte[] typed = TypedRgba64(jxl);

        //Act
        RawPixelBuffer buffer = LoadThroughEveryOverload(jxl, ".jxl", RawPixelLayout.Rgba16161616, typed);

        //Assert: the typed decode is itself lossless, so the raw buffer holds the original samples
        typed.Should().Equal(PatternAsRgba16161616());
        buffer.Width.Should().Be(Width);
        buffer.Height.Should().Be(Height);
    }

    [Fact]
    public void LoadRawPixelBuffer_reads_a_JPEG_XL_as_floats_like_the_typed_RgbaVector_decode()
    {
        //Arrange
        byte[] jxl;
        using (Image<Rgba64> source = CreatePattern())
        {
            jxl = Encode(s => source.Save(s, new JxlEncoder { Lossless = true }));
        }

        //Act + Assert
        LoadThroughEveryOverload(jxl, ".jxl", RawPixelLayout.RgbaF32, TypedRgbaVector(jxl));
    }

    [Fact]
    public void LoadRawPixelBuffer_keeps_every_bit_of_a_16_bit_TIFF()
    {
        //Arrange
        byte[] tiff = CreateRgba16Tiff();
        byte[] typed = TypedRgba64(tiff);

        //Act
        LoadThroughEveryOverload(tiff, ".tiff", RawPixelLayout.Rgba16161616, typed);

        //Assert: the samples written into the file, straight from the specification
        typed.Should().Equal(PatternAsRgba16161616());
    }

    [Fact]
    public void LoadRawPixelBuffer_reads_a_16_bit_TIFF_as_floats_like_the_typed_RgbaVector_decode()
    {
        //Arrange
        byte[] tiff = CreateRgba16Tiff();

        //Act + Assert
        LoadThroughEveryOverload(tiff, ".tiff", RawPixelLayout.RgbaF32, TypedRgbaVector(tiff));
    }

    [Fact]
    public void LoadRawPixelBuffer_keeps_every_bit_of_a_16_bit_PNG()
    {
        //Arrange
        byte[] png;
        using (Image<Rgba64> source = CreatePattern())
        {
            png = Encode(s => source.Save(s, new PngEncoder { BitDepth = PngBitDepth.Bit16, ColorType = PngColorType.RgbWithAlpha }));
        }

        byte[] typed = TypedRgba64(png);

        //Act
        LoadThroughEveryOverload(png, ".png", RawPixelLayout.Rgba16161616, typed);
        LoadThroughEveryOverload(png, ".png", RawPixelLayout.RgbaF32, TypedRgbaVector(png));

        //Assert
        typed.Should().Equal(PatternAsRgba16161616());
    }

    [Fact]
    public void LoadRawPixelBuffer_reads_a_16_bit_PBM_like_the_typed_decode()
    {
        //Arrange: only typed-versus-raw equality; the PBM sample byte order is handled elsewhere
        byte[] ppm;
        using (Image<Rgba64> source = CreatePattern())
        {
            ppm = Encode(s => source.Save(s, new PbmEncoder
            {
                ColorType = PbmColorType.Rgb,
                ComponentType = PbmComponentType.Short,
                Encoding = PbmEncoding.Binary,
            }));
        }

        //Act + Assert
        LoadThroughEveryOverload(ppm, ".ppm", RawPixelLayout.Rgba16161616, TypedRgba64(ppm));
        LoadThroughEveryOverload(ppm, ".ppm", RawPixelLayout.RgbaF32, TypedRgbaVector(ppm));
    }

    [Theory]
    [InlineData(RawPixelLayout.Rgba8888)]
    [InlineData(RawPixelLayout.Bgra8888)]
    public void LoadRawPixelBuffer_8_bit_layouts_still_use_the_format_s_default_decode(RawPixelLayout layout)
    {
        //Arrange
        byte[] jxl;
        using (Image<Rgba64> source = CreatePattern())
        {
            jxl = Encode(s => source.Save(s, new JxlEncoder { Lossless = true }));
        }

        byte[] expected;
        using (Image image = Image.Load(jxl))
        {
            expected = image.ToRawPixelBuffer(layout).Pixels;
        }

        //Act + Assert
        LoadThroughEveryOverload(jxl, ".jxl", layout, expected);
    }
}
