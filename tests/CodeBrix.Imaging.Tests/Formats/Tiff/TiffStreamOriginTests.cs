using System;
using System.IO;
using System.Linq;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.Metadata.Profiles.Exif;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//A TIFF's directory, tag value and strip offsets are counted from the first byte of its header. These tests put a TIFF
//part-way into a seekable stream (after 37 unrelated bytes, with the stream positioned at the header) and check that
//typed loads, non-generic loads and Identify give exactly what the same TIFF gives at position zero, and that saving a
//TIFF into a stream at a non-zero position writes the same bytes as saving it at position zero.
public class TiffStreamOriginTests
{
    internal const int PrefixLength = 37;

    private const int Width = 23;

    private const int Height = 17;

    public static TheoryData<string> Variants => new()
    {
        "uncompressed",
        "lzw",
        "lzw-predictor",
        "deflate",
        "packbits",
        "jpeg",
        "multi-frame",
        "exif",
        "hand-built-multi-strip",
        "bigtiff",
        "bigtiff-multi-frame",
        "jpeg-with-tables",
    };

    [Theory]
    [MemberData(nameof(Variants))]
    public void Load_typed_at_a_non_zero_stream_position_matches_the_load_at_position_zero(string variant)
    {
        //Arrange
        var tiff = CreateVariant(variant);
        using var control = Image.Load<Rgba32>(new MemoryStream(tiff, false));
        using var stream = Prefixed(tiff);

        //Act
        using var offset = Image.Load<Rgba32>(stream);

        //Assert
        AssertSameImage(control, offset);
        stream.CanRead.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void Load_non_generic_at_a_non_zero_stream_position_matches_the_load_at_position_zero(string variant)
    {
        //Arrange
        var tiff = CreateVariant(variant);
        using var controlImage = Image.Load(new MemoryStream(tiff, false));
        using var stream = Prefixed(tiff);

        //Act
        using var offsetImage = Image.Load(stream);

        //Assert
        offsetImage.GetType().Should().Be(controlImage.GetType());
        using var control = controlImage.CloneAs<Rgba32>();
        using var offset = offsetImage.CloneAs<Rgba32>();
        AssertSameImage(control, offset);
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void Identify_at_a_non_zero_stream_position_matches_identify_at_position_zero(string variant)
    {
        //Arrange
        var tiff = CreateVariant(variant);
        var control = Image.Identify(new MemoryStream(tiff, false));
        using var stream = Prefixed(tiff);

        //Act
        var offset = Image.Identify(stream);

        //Assert
        offset.Should().NotBeNull();
        offset.Width.Should().Be(control.Width);
        offset.Height.Should().Be(control.Height);
        offset.PixelType.BitsPerPixel.Should().Be(control.PixelType.BitsPerPixel);
        offset.Metadata.GetTiffMetadata().ByteOrder.Should().Be(control.Metadata.GetTiffMetadata().ByteOrder);
        offset.Metadata.GetTiffMetadata().FormatType.Should().Be(control.Metadata.GetTiffMetadata().FormatType);
        offset.Metadata.HorizontalResolution.Should().Be(control.Metadata.HorizontalResolution);
        offset.Metadata.VerticalResolution.Should().Be(control.Metadata.VerticalResolution);
        stream.CanRead.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void Load_at_a_non_zero_stream_position_leaves_the_stream_where_the_position_zero_load_leaves_it_plus_the_prefix(string variant)
    {
        //Arrange
        var tiff = CreateVariant(variant);
        using var controlStream = new MemoryStream(tiff, false);
        using (Image.Load<Rgba32>(controlStream))
        {
        }

        using var stream = Prefixed(tiff);

        //Act
        using (Image.Load<Rgba32>(stream))
        {
        }

        //Assert
        stream.Position.Should().Be(controlStream.Position + PrefixLength);
    }

    [Fact]
    public void Load_at_a_non_zero_stream_position_reads_the_bigtiff_format_type_and_the_out_of_line_description()
    {
        //Arrange
        var tiff = CreateVariant("bigtiff");
        using var stream = Prefixed(tiff);

        //Act
        using var image = Image.Load<Rgba32>(stream);

        //Assert
        image.Metadata.GetTiffMetadata().FormatType.Should().Be(TiffFormatType.BigTIFF);
        image.Frames.RootFrame.Metadata.ExifProfile.GetValue(ExifTag.ImageDescription).Value.Should().Be(BigTiffDescription);
        image[3, 2].Should().Be(new Rgba32(GraySample(3, 2), GraySample(3, 2), GraySample(3, 2), 255));
    }

    [Fact]
    public void Load_at_a_non_zero_stream_position_reads_out_of_line_exif_strings()
    {
        //Arrange
        var tiff = CreateVariant("exif");
        using var stream = Prefixed(tiff);

        //Act
        using var image = Image.Load<Rgba32>(stream);

        //Assert
        var exif = image.Frames.RootFrame.Metadata.ExifProfile;
        exif.GetValue(ExifTag.ImageDescription).Value.Should().Be(ExifDescription);
        exif.GetValue(ExifTag.Artist).Value.Should().Be("Origin Test Artist");
        exif.GetValue(ExifTag.Copyright).Value.Should().Be("Public domain test data");
    }

    [Theory]
    [InlineData(TiffCompression.None)]
    [InlineData(TiffCompression.Lzw)]
    [InlineData(TiffCompression.Deflate)]
    [InlineData(TiffCompression.PackBits)]
    [InlineData(TiffCompression.Jpeg)]
    public void Save_at_a_non_zero_stream_position_writes_the_same_bytes_as_a_save_at_position_zero(TiffCompression compression)
    {
        //Arrange
        using var image = CreatePattern(frames: 2);
        var encoder = new TiffEncoder { Compression = compression };
        using var control = new MemoryStream();
        image.Save(control, encoder);
        using var stream = new MemoryStream();
        stream.Write(new byte[PrefixLength]);

        //Act
        image.Save(stream, encoder);

        //Assert
        var written = stream.ToArray();
        written.Length.Should().Be(PrefixLength + (int)control.Length);
        written.AsSpan(PrefixLength).SequenceEqual(control.ToArray()).Should().BeTrue();
        stream.Position.Should().Be(control.Position + PrefixLength);
    }

    [Fact]
    public void Save_then_load_at_the_same_non_zero_stream_position_round_trips()
    {
        //Arrange
        using var image = CreatePattern(frames: 3);
        using var stream = new MemoryStream();
        stream.Write(new byte[PrefixLength]);
        image.Save(stream, new TiffEncoder { Compression = TiffCompression.Deflate });
        stream.Position = PrefixLength;

        //Act
        using var loaded = Image.Load<Rgba32>(stream);

        //Assert
        AssertSameImage(image, loaded);
    }

    private const string ExifDescription = "An image description long enough to be stored outside the directory entry.";

    private const string BigTiffDescription = "BigTIFF out-of-line description";

    private static byte GraySample(int x, int y) => (byte)((x * 37) + (y * 11) + 5);

    internal static Image<Rgba32> CreatePattern(int frames = 1)
    {
        var image = new Image<Rgba32>(Width, Height);
        for (var f = 0; f < frames; f++)
        {
            var frame = f == 0 ? image.Frames.RootFrame : image.Frames.CreateFrame();
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    frame[x, y] = new Rgba32((byte)((x * 11) + (f * 50)), (byte)((y * 13) + 7), (byte)((x * y) + (f * 30)), 255);
                }
            }
        }

        return image;
    }

    internal static byte[] Encode(Image<Rgba32> image, TiffEncoder encoder)
    {
        using var output = new MemoryStream();
        image.Save(output, encoder);
        return output.ToArray();
    }

    internal static byte[] CreateVariant(string variant)
    {
        switch (variant)
        {
            case "uncompressed":
                return EncodePattern(new TiffEncoder { Compression = TiffCompression.None });
            case "lzw":
                return EncodePattern(new TiffEncoder { Compression = TiffCompression.Lzw });
            case "lzw-predictor":
                return EncodePattern(new TiffEncoder { Compression = TiffCompression.Lzw, HorizontalPredictor = TiffPredictor.Horizontal });
            case "deflate":
                return EncodePattern(new TiffEncoder { Compression = TiffCompression.Deflate });
            case "packbits":
                return EncodePattern(new TiffEncoder { Compression = TiffCompression.PackBits });
            case "jpeg":
                return EncodePattern(new TiffEncoder { Compression = TiffCompression.Jpeg });
            case "multi-frame":
            {
                using var image = CreatePattern(frames: 3);
                return Encode(image, new TiffEncoder { Compression = TiffCompression.Deflate });
            }

            case "exif":
            {
                using var image = CreatePattern();
                var exif = new ExifProfile();
                exif.SetValue(ExifTag.ImageDescription, ExifDescription);
                exif.SetValue(ExifTag.Artist, "Origin Test Artist");
                exif.SetValue(ExifTag.Copyright, "Public domain test data");
                image.Frames.RootFrame.Metadata.ExifProfile = exif;
                image.Metadata.HorizontalResolution = 150;
                image.Metadata.VerticalResolution = 75;
                return Encode(image, new TiffEncoder { Compression = TiffCompression.Lzw });
            }

            case "hand-built-multi-strip":
            case "bigtiff":
            case "bigtiff-multi-frame":
            case "jpeg-with-tables":
                return TestTiffBuilder.Build(IsBigTiff(variant), CreateHandBuiltDirectories(variant));

            default:
                throw new ArgumentOutOfRangeException(nameof(variant), variant, null);
        }
    }

    //The variants written by TestTiffBuilder (independent of the library's encoder).
    public static TheoryData<string> HandBuiltVariants => new()
    {
        "hand-built-multi-strip",
        "bigtiff",
        "bigtiff-multi-frame",
        "jpeg-with-tables",
    };

    internal static bool IsBigTiff(string variant) => variant.StartsWith("bigtiff", StringComparison.Ordinal);

    internal static TestTiffBuilder.Directory[] CreateHandBuiltDirectories(string variant)
    {
        switch (variant)
        {
            case "hand-built-multi-strip":
            {
                //Four strips of four rows each, so the StripOffsets and StripByteCounts arrays are out of line.
                var directory = new TestTiffBuilder.Directory()
                    .AddLong(TestTiffBuilder.ImageWidth, 6)
                    .AddLong(TestTiffBuilder.ImageLength, 16)
                    .AddShort(TestTiffBuilder.BitsPerSample, 8)
                    .AddShort(TestTiffBuilder.Compression, 1)
                    .AddShort(TestTiffBuilder.PhotometricInterpretation, 1)
                    .AddShort(TestTiffBuilder.SamplesPerPixel, 1)
                    .AddLong(TestTiffBuilder.RowsPerStrip, 4);
                for (var strip = 0; strip < 4; strip++)
                {
                    directory.AddStrip(GraySamples(6, 4, strip * 4));
                }

                return [directory];
            }

            case "bigtiff":
                return [TestTiffBuilder.Gray8(7, 5, GraySamples(7, 5, 0)).AddAscii(TestTiffBuilder.ImageDescription, BigTiffDescription)];

            case "bigtiff-multi-frame":
                return [TestTiffBuilder.Gray8(7, 5, GraySamples(7, 5, 0)), TestTiffBuilder.Gray8(7, 5, GraySamples(7, 5, 9))];

            case "jpeg-with-tables":
                return [CreateJpegWithTablesDirectory(out _, out _)];

            default:
                throw new ArgumentOutOfRangeException(nameof(variant), variant, null);
        }
    }

    //A JPEG-compressed (Compression = 7) RGB TIFF whose strip is a JPEG stream and whose JPEGTables tag carries that
    //stream's quantization and Huffman tables, so the decoder takes the JPEGTables branch.
    internal static byte[] CreateJpegWithTablesTiff(out byte[] jpegStrip, out byte[] jpegTables)
        => TestTiffBuilder.Build(false, CreateJpegWithTablesDirectory(out jpegStrip, out jpegTables));

    private static TestTiffBuilder.Directory CreateJpegWithTablesDirectory(out byte[] jpegStrip, out byte[] jpegTables)
    {
        using var image = CreatePattern();
        using var jpeg = new MemoryStream();
        image.Save(jpeg, new CodeBrix.Imaging.Formats.Jpeg.JpegEncoder { ColorType = CodeBrix.Imaging.Formats.Jpeg.JpegColorType.Rgb });
        jpegStrip = jpeg.ToArray();
        jpegTables = TestTiffBuilder.ExtractJpegTables(jpegStrip);

        var directory = new TestTiffBuilder.Directory()
            .AddLong(TestTiffBuilder.ImageWidth, Width)
            .AddLong(TestTiffBuilder.ImageLength, Height)
            .AddShort(TestTiffBuilder.BitsPerSample, 8, 8, 8)
            .AddShort(TestTiffBuilder.Compression, 7)
            .AddShort(TestTiffBuilder.PhotometricInterpretation, 2)
            .AddShort(TestTiffBuilder.SamplesPerPixel, 3)
            .AddLong(TestTiffBuilder.RowsPerStrip, Height)
            .AddUndefined(TestTiffBuilder.JpegTables, jpegTables)
            .AddStrip(jpegStrip);
        return directory;
    }

    private static byte[] EncodePattern(TiffEncoder encoder)
    {
        using var image = CreatePattern();
        return Encode(image, encoder);
    }

    private static byte[] GraySamples(int width, int height, int firstRow)
    {
        var samples = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                samples[(y * width) + x] = GraySample(x, y + firstRow);
            }
        }

        return samples;
    }

    internal static MemoryStream Prefixed(byte[] tiff)
    {
        var bytes = new byte[PrefixLength + tiff.Length];
        for (var i = 0; i < PrefixLength; i++)
        {
            bytes[i] = (byte)(0xA5 ^ i);
        }

        tiff.CopyTo(bytes, PrefixLength);
        return new MemoryStream(bytes, false) { Position = PrefixLength };
    }

    internal static void AssertSameImage(Image<Rgba32> expected, Image<Rgba32> actual)
    {
        actual.Width.Should().Be(expected.Width);
        actual.Height.Should().Be(expected.Height);
        actual.Frames.Count.Should().Be(expected.Frames.Count);
        for (var i = 0; i < expected.Frames.Count; i++)
        {
            var expectedPixels = new Rgba32[expected.Width * expected.Height];
            var actualPixels = new Rgba32[expected.Width * expected.Height];
            expected.Frames[i].CopyPixelDataTo(expectedPixels);
            actual.Frames[i].CopyPixelDataTo(actualPixels);
            actualPixels.SequenceEqual(expectedPixels).Should().BeTrue();
        }
    }
}
