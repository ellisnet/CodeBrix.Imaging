using System;
using System.Buffers.Binary;
using System.IO;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//Earlier library versions wrote a TIFF saved at a non-zero stream position with offsets counted from the start of the
//stream, and read TIFFs the same way. A TIFF at a non-zero position is now read with header-relative offsets first; only
//when that read fails is it retried once with the earlier absolute interpretation, and if both fail the header-relative
//error is thrown. At position zero there is no retry.
public class TiffLegacyOriginTests
{
    private const int Repeats = 6;

    //Prefix for the dual-interpretation files: larger than one directory, so the directory found through the
    //header-relative offset and the one found through the absolute offset do not overlap.
    private const int DualPrefix = 256;

    //The first-IFD pointer stored in the dual-interpretation header. Absolute reading finds a directory at file position
    //320, header-relative reading at 256 + 320 = 576.
    private const int DualPointer = 320;

    private const int AbsoluteStripPosition = 700;

    private const int RelativeStripPosition = 800;

    [Theory]
    [MemberData(nameof(TiffStreamOriginTests.HandBuiltVariants), MemberType = typeof(TiffStreamOriginTests))]
    public void Load_of_a_legacy_absolute_offset_tiff_at_its_position_matches_the_correct_file_at_position_zero(string variant)
    {
        //Arrange
        var bigTiff = TiffStreamOriginTests.IsBigTiff(variant);
        var correct = TestTiffBuilder.Build(bigTiff, TiffStreamOriginTests.CreateHandBuiltDirectories(variant));
        var legacy = TestTiffBuilder.BuildLegacyAbsolute(TiffStreamOriginTests.PrefixLength, bigTiff, TiffStreamOriginTests.CreateHandBuiltDirectories(variant));
        using var expected = Image.Load<Rgba32>(new MemoryStream(correct, false));
        using var typedStream = TiffStreamOriginTests.Prefixed(legacy);
        using var untypedStream = TiffStreamOriginTests.Prefixed(legacy);

        //Act
        using var typed = Image.Load<Rgba32>(typedStream);
        using var untyped = Image.Load(untypedStream);

        //Assert
        TiffStreamOriginTests.AssertSameImage(expected, typed);
        using var untypedRgba = untyped.CloneAs<Rgba32>();
        TiffStreamOriginTests.AssertSameImage(expected, untypedRgba);
        typedStream.CanRead.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(TiffStreamOriginTests.HandBuiltVariants), MemberType = typeof(TiffStreamOriginTests))]
    public void Identify_of_a_legacy_absolute_offset_tiff_at_its_position_matches_the_correct_file_at_position_zero(string variant)
    {
        //Arrange
        var bigTiff = TiffStreamOriginTests.IsBigTiff(variant);
        var correct = TestTiffBuilder.Build(bigTiff, TiffStreamOriginTests.CreateHandBuiltDirectories(variant));
        var legacy = TestTiffBuilder.BuildLegacyAbsolute(TiffStreamOriginTests.PrefixLength, bigTiff, TiffStreamOriginTests.CreateHandBuiltDirectories(variant));
        var expected = Image.Identify(new MemoryStream(correct, false));
        using var stream = TiffStreamOriginTests.Prefixed(legacy);

        //Act
        var actual = Image.Identify(stream);

        //Assert
        actual.Width.Should().Be(expected.Width);
        actual.Height.Should().Be(expected.Height);
        actual.PixelType.BitsPerPixel.Should().Be(expected.PixelType.BitsPerPixel);
        actual.Metadata.GetTiffMetadata().FormatType.Should().Be(expected.Metadata.GetTiffMetadata().FormatType);
    }

    [Theory]
    [MemberData(nameof(TiffStreamOriginTests.HandBuiltVariants), MemberType = typeof(TiffStreamOriginTests))]
    public void Load_of_a_legacy_absolute_offset_tiff_releases_everything_the_failed_relative_read_allocated(string variant)
    {
        //Arrange
        var legacy = TestTiffBuilder.BuildLegacyAbsolute(
            TiffStreamOriginTests.PrefixLength,
            TiffStreamOriginTests.IsBigTiff(variant),
            TiffStreamOriginTests.CreateHandBuiltDirectories(variant));
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        for (var i = 0; i < Repeats; i++)
        {
            using var stream = TiffStreamOriginTests.Prefixed(legacy);
            using var image = Image.Load<Rgba32>(configuration, stream);
        }

        //Assert
        allocator.TotalAllocationsOf<Rgba32>().Should().BeGreaterThanOrEqualTo(Repeats);
        allocator.Outstanding.Should().Be(0);
    }

    [Fact]
    public void Load_and_identify_of_a_file_valid_under_both_interpretations_use_the_header_relative_one()
    {
        //Arrange
        var dual = DualInterpretationTiff(relativeCompression: 1, relativeHasWidth: true, absoluteValid: true);

        //Act
        using var image = Image.Load<Rgba32>(DualStream(dual));
        var info = Image.Identify(DualStream(dual));

        //Assert
        image.Width.Should().Be(4);
        image.Height.Should().Be(3);
        image[2, 1].Should().Be(Gray(RelativeSample(2, 1)));
        info.Width.Should().Be(4);
        info.Height.Should().Be(3);
    }

    [Fact]
    public void Load_of_a_new_encoder_file_at_a_non_zero_position_decodes_once_through_the_header_relative_read()
    {
        //Arrange
        var tiff = TiffStreamOriginTests.CreateVariant("multi-frame");
        var controlConfiguration = CountingMemoryAllocator.CreateConfiguration(out var controlAllocator);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);
        using var expected = Image.Load<Rgba32>(controlConfiguration, new MemoryStream(tiff, false));

        //Act
        using var actual = Image.Load<Rgba32>(configuration, TiffStreamOriginTests.Prefixed(tiff));

        //Assert
        TiffStreamOriginTests.AssertSameImage(expected, actual);
        allocator.TotalAllocationsOf<Rgba32>().Should().Be(controlAllocator.TotalAllocationsOf<Rgba32>());
        allocator.TotalAllocations.Should().Be(controlAllocator.TotalAllocations);
    }

    [Fact]
    public void Load_falls_back_to_the_absolute_interpretation_after_a_frame_fails_and_releases_that_frame()
    {
        //Arrange
        var dual = DualInterpretationTiff(relativeCompression: 8, relativeHasWidth: true, absoluteValid: true);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        for (var i = 0; i < Repeats; i++)
        {
            using var image = Image.Load<Rgba32>(configuration, DualStream(dual));
            image.Width.Should().Be(5);
            image.Height.Should().Be(2);
            image[3, 1].Should().Be(Gray(AbsoluteSample(3, 1)));
        }

        //Assert
        //Each load allocated the failed header-relative frame and then the absolute frame.
        allocator.TotalAllocationsOf<Rgba32>().Should().BeGreaterThanOrEqualTo(2 * Repeats);
        allocator.Outstanding.Should().Be(0);
    }

    [Fact]
    public void Load_of_a_file_invalid_under_both_interpretations_throws_the_header_relative_error()
    {
        //Arrange
        //Header-relative: a corrupt Deflate strip. Absolute: a directory without ImageWidth.
        var dual = DualInterpretationTiff(relativeCompression: 8, relativeHasWidth: true, absoluteValid: false);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        Action act = () => Image.Load<Rgba32>(configuration, DualStream(dual)).Dispose();

        //Assert
        var thrown = act.Should().Throw<InvalidImageContentException>().Which;
        thrown.InnerException.Should().BeOfType<InvalidDataException>();
        allocator.Outstanding.Should().Be(0);
    }

    [Fact]
    public void Identify_of_a_file_invalid_under_both_interpretations_throws_the_header_relative_error()
    {
        //Arrange
        //Header-relative: a directory without ImageWidth. Absolute: a directory without ImageLength.
        var dual = DualInterpretationTiff(relativeCompression: 1, relativeHasWidth: false, absoluteValid: true, absoluteHasLength: false);

        //Act
        Action act = () => Image.Identify(DualStream(dual));

        //Assert
        var thrown = act.Should().Throw<ImageFormatException>().Which;
        thrown.Message.Should().Contain("ImageWidth");
        thrown.Message.Should().NotContain("ImageLength");
    }

    [Fact]
    public void Load_of_a_header_whose_directory_offset_is_out_of_range_either_way_throws_the_header_relative_error()
    {
        //Arrange
        var tiff = new byte[16];
        "II"u8.CopyTo(tiff);
        BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(2), 42);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(4), 100_000);

        //Act
        Action load = () => Image.Load<Rgba32>(TiffStreamOriginTests.Prefixed(tiff)).Dispose();
        Action identify = () => Image.Identify(TiffStreamOriginTests.Prefixed(tiff));

        //Assert
        load.Should().Throw<ImageFormatException>().WithMessage("*image file directory*");
        identify.Should().Throw<ImageFormatException>().WithMessage("*image file directory*");
    }

    [Fact]
    public void Load_at_position_zero_does_not_retry_a_failed_read()
    {
        //Arrange
        var corrupt = TestTiffBuilder.Build(false, TestTiffBuilder.Gray8(5, 4, [0x78, 0x9C, 0xFF, 0xFF, 0xFF, 0xFF], compression: 8));
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        Action act = () => Image.Load<Rgba32>(configuration, new MemoryStream(corrupt, false)).Dispose();

        //Assert
        act.Should().Throw<InvalidImageContentException>();
        allocator.TotalAllocationsOf<Rgba32>().Should().Be(1);
        allocator.Outstanding.Should().Be(0);
    }

    private static byte RelativeSample(int x, int y) => (byte)(10 + (x * 20) + (y * 50));

    private static byte AbsoluteSample(int x, int y) => (byte)(200 - (x * 15) - (y * 40));

    private static Rgba32 Gray(byte value) => new(value, value, value, 255);

    private static MemoryStream DualStream(byte[] dual) => new(dual, false) { Position = DualPrefix };

    //A file whose TIFF header sits at DualPrefix and whose first-IFD pointer leads to two different directories: a 4x3
    //gray image when read header-relative and a 5x2 gray image when read with absolute offsets (the legacy reading).
    private static byte[] DualInterpretationTiff(
        ushort relativeCompression,
        bool relativeHasWidth,
        bool absoluteValid,
        bool absoluteHasLength = true)
    {
        var file = new byte[RelativeStripPosition + 64];
        for (var i = 0; i < DualPrefix; i++)
        {
            file[i] = (byte)(0x3C ^ i);
        }

        "II"u8.CopyTo(file.AsSpan(DualPrefix));
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(DualPrefix + 2), 42);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(DualPrefix + 4), DualPointer);

        //The absolute directory and strip, with offsets counted from the start of the file.
        var absoluteStrip = new byte[5 * 2];
        for (var y = 0; y < 2; y++)
        {
            for (var x = 0; x < 5; x++)
            {
                absoluteStrip[(y * 5) + x] = AbsoluteSample(x, y);
            }
        }

        absoluteStrip.CopyTo(file, AbsoluteStripPosition);
        WriteGrayDirectory(file, DualPointer, 5, 2, 1, AbsoluteStripPosition, (uint)absoluteStrip.Length, absoluteValid, absoluteHasLength);

        //The header-relative directory and strip, with offsets counted from the TIFF header.
        byte[] relativeStrip;
        if (relativeCompression == 8)
        {
            //A valid zlib header followed by a deflate block of the reserved type 3.
            relativeStrip = [0x78, 0x9C, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF];
        }
        else
        {
            relativeStrip = new byte[4 * 3];
            for (var y = 0; y < 3; y++)
            {
                for (var x = 0; x < 4; x++)
                {
                    relativeStrip[(y * 4) + x] = RelativeSample(x, y);
                }
            }
        }

        relativeStrip.CopyTo(file, RelativeStripPosition);
        WriteGrayDirectory(
            file,
            DualPrefix + DualPointer,
            4,
            3,
            relativeCompression,
            RelativeStripPosition - DualPrefix,
            (uint)relativeStrip.Length,
            relativeHasWidth,
            hasLength: true);

        return file;
    }

    //Writes a classic little-endian IFD of an 8-bit BlackIsZero image with one strip; every value fits in its entry.
    private static void WriteGrayDirectory(
        byte[] file,
        int at,
        uint width,
        uint height,
        ushort compression,
        uint stripOffset,
        uint stripByteCount,
        bool hasWidth,
        bool hasLength)
    {
        var entries = new (ushort Tag, ushort Type, uint Value)[]
        {
            (TestTiffBuilder.ImageWidth, TestTiffBuilder.Long, width),
            (TestTiffBuilder.ImageLength, TestTiffBuilder.Long, height),
            (TestTiffBuilder.BitsPerSample, TestTiffBuilder.Short, 8),
            (TestTiffBuilder.Compression, TestTiffBuilder.Short, compression),
            (TestTiffBuilder.PhotometricInterpretation, TestTiffBuilder.Short, 1),
            (TestTiffBuilder.StripOffsets, TestTiffBuilder.Long, stripOffset),
            (TestTiffBuilder.SamplesPerPixel, TestTiffBuilder.Short, 1),
            (TestTiffBuilder.RowsPerStrip, TestTiffBuilder.Long, height),
            (TestTiffBuilder.StripByteCounts, TestTiffBuilder.Long, stripByteCount),
        };

        var position = at + 2;
        ushort count = 0;
        foreach (var entry in entries)
        {
            if ((entry.Tag == TestTiffBuilder.ImageWidth && !hasWidth) || (entry.Tag == TestTiffBuilder.ImageLength && !hasLength))
            {
                continue;
            }

            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(position), entry.Tag);
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(position + 2), entry.Type);
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(position + 4), 1);
            if (entry.Type == TestTiffBuilder.Short)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(position + 8), (ushort)entry.Value);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(position + 8), entry.Value);
            }

            position += 12;
            count++;
        }

        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(at), count);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(position), 0);
    }
}
