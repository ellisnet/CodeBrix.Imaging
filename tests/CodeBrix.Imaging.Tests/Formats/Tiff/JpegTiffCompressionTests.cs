using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using CodeBrix.Imaging.Advanced;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Formats.Tiff.Compression.Decompressors;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.IO;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//The JPEG decode nested inside a JPEG-compressed TIFF strip must use the TIFF decode's Configuration (and therefore its
//allocator) and its cancellation token, and must start at the strip's offset whatever the Configuration's ReadOrigin.
public class JpegTiffCompressionTests
{
    //Bytes in front of the strip, so a decode that seeks back to the start of the stream reads the wrong data.
    private const int StripOffset = 29;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Decompress_allocates_the_nested_jpeg_decode_through_the_configured_allocator(bool withTables)
    {
        //Arrange
        TiffStreamOriginTests.CreateJpegWithTablesTiff(out var jpeg, out var tables);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);
        var buffer = new byte[23 * 17 * 3];
        using var stream = StripStream(jpeg);
        using var decompressor = CreateDecompressor(configuration, withTables ? tables : null);

        //Act
        decompressor.Decompress(stream, StripOffset, (ulong)jpeg.Length, 17, buffer, TestContext.Current.CancellationToken);

        //Assert
        allocator.TotalAllocations.Should().BeGreaterThan(0);
        allocator.Outstanding.Should().Be(0);
        buffer.SequenceEqual(ExpectedRgb(jpeg)).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Decompress_with_a_canceled_token_cancels_the_nested_jpeg_decode(bool withTables)
    {
        //Arrange
        TiffStreamOriginTests.CreateJpegWithTablesTiff(out var jpeg, out var tables);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);
        var buffer = new byte[23 * 17 * 3];
        using var stream = StripStream(jpeg);
        using var decompressor = CreateDecompressor(configuration, withTables ? tables : null);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        //Act
        Action act = () => decompressor.Decompress(stream, StripOffset, (ulong)jpeg.Length, 17, buffer, cancellation.Token);

        //Assert
        act.Should().Throw<OperationCanceledException>();
        allocator.Outstanding.Should().Be(0);
    }

    [Theory]
    [InlineData("jpeg")]
    [InlineData("jpeg-with-tables")]
    public void Load_with_ReadOrigin_Begin_decodes_the_strip_from_its_own_offset(string variant)
    {
        //Arrange
        var tiff = TiffStreamOriginTests.CreateVariant(variant);
        using var expected = Image.Load<Rgba32>(new MemoryStream(tiff, false));
        var configuration = Configuration.Default.Clone();
        configuration.ReadOrigin = ReadOrigin.Begin;

        //Act
        using var actual = Image.Load<Rgba32>(configuration, new MemoryStream(tiff, false));

        //Assert
        TiffStreamOriginTests.AssertSameImage(expected, actual);
    }

    [Theory]
    [InlineData("jpeg")]
    [InlineData("jpeg-with-tables")]
    public void Load_with_a_counting_allocator_releases_every_buffer_once_the_image_is_disposed(string variant)
    {
        //Arrange
        var tiff = TiffStreamOriginTests.CreateVariant(variant);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        using (var image = Image.Load<Rgba32>(configuration, new MemoryStream(tiff, false)))
        {
            image.GetConfiguration().Should().BeSameAs(configuration);
        }

        //Assert
        allocator.TotalAllocations.Should().BeGreaterThan(0);
        allocator.Outstanding.Should().Be(0);
    }

    private static JpegTiffCompression CreateDecompressor(Configuration configuration, byte[] tables)
        => new(
            configuration,
            new SimpleGcMemoryAllocator(),
            23,
            24,
            tables,
            TiffPhotometricInterpretation.Rgb);

    private static BufferedReadStream StripStream(byte[] jpeg)
    {
        var bytes = new byte[StripOffset + jpeg.Length];
        bytes.AsSpan(0, StripOffset).Fill(0x5A);
        jpeg.CopyTo(bytes, StripOffset);
        return new BufferedReadStream(Configuration.Default, new MemoryStream(bytes, false));
    }

    private static byte[] ExpectedRgb(byte[] jpeg)
    {
        using var image = Image.Load<Rgb24>(jpeg);
        var pixels = new Rgb24[image.Width * image.Height];
        image.CopyPixelDataTo(pixels);
        return MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray();
    }
}
