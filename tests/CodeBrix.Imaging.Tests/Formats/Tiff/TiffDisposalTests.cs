using System;
using System.IO;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//Temporary images and frames that a TIFF save or a failed TIFF load allocates must be released through the image's own
//Configuration. A counting allocator in a cloned Configuration counts outstanding owners for just these operations.
public class TiffDisposalTests
{
    private const int Repeats = 6;

    [Fact]
    public void Save_with_jpeg_compression_releases_the_temporary_rgb_image_through_the_image_configuration()
    {
        //Arrange
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);
        using var image = new Image<Rgba32>(configuration, 21, 13, new Rgba32(10, 120, 230, 255));
        var outstandingBefore = allocator.Outstanding;

        //Act
        for (var i = 0; i < Repeats; i++)
        {
            using var output = new MemoryStream();
            image.Save(output, new TiffEncoder { Compression = TiffCompression.Jpeg });
        }

        //Assert
        allocator.TotalAllocationsOf<Rgb24>().Should().BeGreaterThanOrEqualTo(Repeats);
        allocator.OutstandingOf<Rgb24>().Should().Be(0);
        allocator.Outstanding.Should().Be(outstandingBefore);
    }

    [Fact]
    public void Load_releases_a_frame_whose_strip_fails_to_decompress()
    {
        //Arrange
        var tiff = CorruptDeflateTiff(validFirstFrame: false);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        for (var i = 0; i < Repeats; i++)
        {
            Action act = () => Image.Load<Rgba32>(configuration, new MemoryStream(tiff, false)).Dispose();
            act.Should().Throw<ImageFormatException>();
        }

        //Assert
        allocator.TotalAllocationsOf<Rgba32>().Should().BeGreaterThanOrEqualTo(Repeats);
        allocator.Outstanding.Should().Be(0);
    }

    [Fact]
    public void Load_releases_every_frame_when_a_later_frame_fails_to_decompress()
    {
        //Arrange
        var tiff = CorruptDeflateTiff(validFirstFrame: true);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        for (var i = 0; i < Repeats; i++)
        {
            Action act = () => Image.Load(configuration, new MemoryStream(tiff, false)).Dispose();
            act.Should().Throw<ImageFormatException>();
        }

        //Assert
        allocator.TotalAllocationsOf<Rgba32>().Should().BeGreaterThanOrEqualTo(2 * Repeats);
        allocator.Outstanding.Should().Be(0);
    }

    [Fact]
    public void Load_of_a_valid_multi_frame_tiff_releases_everything_once_the_image_is_disposed()
    {
        //Arrange
        var tiff = TiffStreamOriginTests.CreateVariant("multi-frame");
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        for (var i = 0; i < Repeats; i++)
        {
            using var image = Image.Load<Rgba32>(configuration, new MemoryStream(tiff, false));
            image.Frames.Count.Should().Be(3);
        }

        //Assert
        allocator.Outstanding.Should().Be(0);
    }

    //An 8-bit grayscale TIFF whose (last) frame is Deflate compressed (Compression = 8) with a strip holding a valid zlib
    //header followed by a deflate block of the reserved type 3, which every inflater must reject.
    private static byte[] CorruptDeflateTiff(bool validFirstFrame)
    {
        var corrupt = TestTiffBuilder.Gray8(5, 4, [0x78, 0x9C, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF], compression: 8);
        return validFirstFrame
            ? TestTiffBuilder.Build(false, TestTiffBuilder.Gray8(5, 4, new byte[20]), corrupt)
            : TestTiffBuilder.Build(false, corrupt);
    }
}
