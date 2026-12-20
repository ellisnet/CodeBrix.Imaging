using System;
using System.IO;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.Formats.Gif;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Core;

//Covers Image.RawPixelBuffer.cs: Image.ToRawPixelBuffer, Image.LoadRawPixelBuffer and Image.LoadPixelData(RawPixelBuffer)
public class ImageRawPixelBufferTests
{
    //Odd sizes, so neither rows nor the whole image happen to fall on a convenient boundary
    private const int Width = 7;
    private const int Height = 5;

    private static Rgba32 PatternPixel(int x, int y)
        => new((byte)((x * 31) + 1), (byte)((y * 47) + 2), (byte)((x * y * 13) + 3), (byte)(40 + (x * 20) + y));

    private static Image<Rgba32> CreatePattern(Configuration configuration = null)
    {
        var image = new Image<Rgba32>(configuration ?? Configuration.Default, Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                image[x, y] = PatternPixel(x, y);
            }
        }

        return image;
    }

    [Fact]
    public void ToRawPixelBuffer_writes_Rgba8888_as_R_G_B_A_bytes_row_by_row_from_the_top()
    {
        //Arrange
        using var image = CreatePattern();

        //Act
        RawPixelBuffer buffer = image.ToRawPixelBuffer();

        //Assert
        buffer.Layout.Should().Be(RawPixelLayout.Rgba8888);
        buffer.Alpha.Should().Be(PixelAlphaRepresentation.Unassociated);
        buffer.Width.Should().Be(Width);
        buffer.Height.Should().Be(Height);
        buffer.RowBytes.Should().Be(Width * 4);
        buffer.Pixels.Length.Should().Be(Width * Height * 4);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int o = (y * buffer.RowBytes) + (x * 4);
                Rgba32 p = PatternPixel(x, y);
                buffer.Pixels[o].Should().Be(p.R);
                buffer.Pixels[o + 1].Should().Be(p.G);
                buffer.Pixels[o + 2].Should().Be(p.B);
                buffer.Pixels[o + 3].Should().Be(p.A);
            }
        }
    }

    [Fact]
    public void ToRawPixelBuffer_writes_Bgra8888_as_B_G_R_A_bytes()
    {
        //Arrange
        using var image = CreatePattern();

        //Act
        RawPixelBuffer buffer = image.ToRawPixelBuffer(RawPixelLayout.Bgra8888);

        //Assert
        Rgba32 p = PatternPixel(3, 2);
        int o = (2 * buffer.RowBytes) + (3 * 4);
        buffer.Pixels[o].Should().Be(p.B);
        buffer.Pixels[o + 1].Should().Be(p.G);
        buffer.Pixels[o + 2].Should().Be(p.R);
        buffer.Pixels[o + 3].Should().Be(p.A);
    }

    [Fact]
    public void ToRawPixelBuffer_writes_Rgba16161616_as_native_order_16_bit_channels()
    {
        //Arrange
        using var image = CreatePattern();

        //Act
        RawPixelBuffer buffer = image.ToRawPixelBuffer(RawPixelLayout.Rgba16161616);

        //Assert
        buffer.RowBytes.Should().Be(Width * 8);
        ReadOnlySpan<ushort> channels = MemoryMarshal.Cast<byte, ushort>(buffer.Pixels);
        Rgba32 p = PatternPixel(6, 4);
        int i = ((4 * Width) + 6) * 4;
        channels[i].Should().Be((ushort)(p.R * 257));
        channels[i + 1].Should().Be((ushort)(p.G * 257));
        channels[i + 2].Should().Be((ushort)(p.B * 257));
        channels[i + 3].Should().Be((ushort)(p.A * 257));
    }

    [Fact]
    public void ToRawPixelBuffer_writes_RgbaF32_as_floats_from_0_to_1()
    {
        //Arrange
        using var image = CreatePattern();

        //Act
        RawPixelBuffer buffer = image.ToRawPixelBuffer(RawPixelLayout.RgbaF32);

        //Assert
        buffer.RowBytes.Should().Be(Width * 16);
        ReadOnlySpan<float> channels = MemoryMarshal.Cast<byte, float>(buffer.Pixels);
        Rgba32 p = PatternPixel(1, 3);
        int i = ((3 * Width) + 1) * 4;
        channels[i].Should().BeApproximately(p.R / 255f, 1e-6f);
        channels[i + 1].Should().BeApproximately(p.G / 255f, 1e-6f);
        channels[i + 2].Should().BeApproximately(p.B / 255f, 1e-6f);
        channels[i + 3].Should().BeApproximately(p.A / 255f, 1e-6f);
    }

    [Fact]
    public void ToRawPixelBuffer_converts_a_pixel_type_without_alpha_to_opaque_pixels()
    {
        //Arrange
        using var image = new Image<Rgb24>(2, 1);
        image[0, 0] = new Rgb24(10, 20, 30);
        image[1, 0] = new Rgb24(200, 150, 100);

        //Act
        RawPixelBuffer buffer = image.ToRawPixelBuffer();

        //Assert
        buffer.Pixels.Should().Equal(new byte[] { 10, 20, 30, 255, 200, 150, 100, 255 });
    }

    [Fact]
    public void ToRawPixelBuffer_packs_the_rows_of_an_image_stored_in_several_buffers()
    {
        //Arrange: 16 x 8 Rgba32 = 512 bytes, stored as two 256-byte buffers
        var configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = new SmallBufferAllocator();
        using var image = new Image<Rgba32>(configuration, 16, 8);
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                image[x, y] = new Rgba32((byte)x, (byte)y, (byte)(x + y), 255);
            }
        }

        //Act
        RawPixelBuffer buffer = image.ToRawPixelBuffer();

        //Assert
        image.DangerousTryGetSinglePixelMemory(out _).Should().BeFalse();
        buffer.RowBytes.Should().Be(64);
        int o = (7 * 64) + (15 * 4);
        buffer.Pixels[o].Should().Be(15);
        buffer.Pixels[o + 1].Should().Be(7);
        buffer.Pixels[o + 2].Should().Be(22);
        buffer.Pixels[o + 3].Should().Be(255);
    }

    [Fact]
    public void ToRawPixelBuffer_carries_the_ICC_profile_bytes_or_null()
    {
        //Arrange
        var profileBytes = new byte[] { 0, 0, 0, 12, 1, 2, 3, 4, 5, 6, 7, 8 };
        using var withProfile = CreatePattern();
        withProfile.Metadata.IccProfile = new IccProfile(profileBytes);
        using var withoutProfile = CreatePattern();

        //Act
        RawPixelBuffer tagged = withProfile.ToRawPixelBuffer();
        RawPixelBuffer untagged = withoutProfile.ToRawPixelBuffer();

        //Assert
        tagged.IccProfile.Should().Equal(profileBytes);
        ReferenceEquals(tagged.IccProfile, profileBytes).Should().BeFalse();
        untagged.IccProfile.Should().BeNull();
    }

    [Fact]
    public void LoadRawPixelBuffer_carries_a_TIFF_profile_from_the_frame_metadata()
    {
        //Arrange: the TIFF decoder puts an embedded profile on the frame, not the image
        byte[] profileBytes = CodeBrix.Imaging.Formats.Jxl.Color.JxlIccSynthesis.Create(
            new CodeBrix.Imaging.Formats.Jxl.Headers.JxlColorEncoding { ColorSpace = 0, WhitePoint = 1, Primaries = 11, TransferFunction = 13 });
        using var source = CreatePattern();
        source.Metadata.IccProfile = new IccProfile(profileBytes);
        using var tiff = new MemoryStream();
        source.Save(tiff, new CodeBrix.Imaging.Formats.Tiff.TiffEncoder());
        tiff.Position = 0;

        //Act
        RawPixelBuffer buffer = Image.LoadRawPixelBuffer(tiff);

        //Assert
        buffer.IccProfile.Should().Equal(profileBytes);
    }

    [Fact]
    public void ToRawPixelBuffer_prefers_the_image_profile_over_the_frame_profile()
    {
        //Arrange
        var imageProfile = new byte[] { 0, 0, 0, 12, 1, 1, 1, 1, 1, 1, 1, 1 };
        var frameProfile = new byte[] { 0, 0, 0, 12, 2, 2, 2, 2, 2, 2, 2, 2 };
        using var withBoth = CreatePattern();
        withBoth.Metadata.IccProfile = new IccProfile(imageProfile);
        withBoth.Frames.RootFrame.Metadata.IccProfile = new IccProfile(frameProfile);
        using var frameOnly = CreatePattern();
        frameOnly.Frames.RootFrame.Metadata.IccProfile = new IccProfile(frameProfile);

        //Act
        RawPixelBuffer both = withBoth.ToRawPixelBuffer();
        RawPixelBuffer onlyFrame = frameOnly.ToRawPixelBuffer();

        //Assert
        both.IccProfile.Should().Equal(imageProfile);
        onlyFrame.IccProfile.Should().Equal(frameProfile);
    }

    [Fact]
    public void ToRawPixelBuffer_reads_the_requested_frame_of_an_animation()
    {
        //Arrange
        using var image = new Image<Rgba32>(2, 2, new Rgba32(255, 0, 0, 255));
        using (var second = new Image<Rgba32>(2, 2, new Rgba32(0, 0, 255, 255)))
        {
            image.Frames.AddFrame(second.Frames.RootFrame);
        }

        //Act
        RawPixelBuffer first = image.ToRawPixelBuffer();
        RawPixelBuffer secondFrame = image.ToRawPixelBuffer(1);
        Action outOfRange = () => image.ToRawPixelBuffer(2);

        //Assert
        first.Pixels[..4].Should().Equal(new byte[] { 255, 0, 0, 255 });
        secondFrame.Pixels[..4].Should().Equal(new byte[] { 0, 0, 255, 255 });
        outOfRange.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ToRawPixelBuffer_rejects_an_undefined_layout_and_a_disposed_image()
    {
        //Arrange
        var image = CreatePattern();

        //Act
        Action badLayout = () => image.ToRawPixelBuffer((RawPixelLayout)9);
        Action disposed = () => image.ToRawPixelBuffer();

        //Assert
        badLayout.Should().Throw<ArgumentOutOfRangeException>();
        image.Dispose();
        disposed.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void LoadRawPixelBuffer_decodes_a_stream_into_the_same_bytes_as_the_image()
    {
        //Arrange
        using var source = CreatePattern();
        using var png = new MemoryStream();
        source.Save(png, new PngEncoder());
        png.Position = 0;

        //Act
        RawPixelBuffer buffer = Image.LoadRawPixelBuffer(png);

        //Assert
        buffer.Pixels.Should().Equal(source.ToRawPixelBuffer().Pixels);
    }

    [Fact]
    public void LoadRawPixelBuffer_decodes_a_file_in_the_requested_layout()
    {
        //Arrange
        using var source = CreatePattern();
        string path = Path.Combine(Path.GetTempPath(), $"RawPixelBuffer-{Guid.NewGuid():N}.png");
        source.Save(path, new PngEncoder());

        try
        {
            //Act
            RawPixelBuffer buffer = Image.LoadRawPixelBuffer(path, RawPixelLayout.Bgra8888);

            //Assert
            buffer.Layout.Should().Be(RawPixelLayout.Bgra8888);
            buffer.Pixels.Should().Equal(source.ToRawPixelBuffer(RawPixelLayout.Bgra8888).Pixels);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(RawPixelLayout.Rgba8888)]
    [InlineData(RawPixelLayout.Bgra8888)]
    [InlineData(RawPixelLayout.Rgba16161616)]
    [InlineData(RawPixelLayout.RgbaF32)]
    public void LoadPixelData_round_trips_every_layout_exactly(RawPixelLayout layout)
    {
        //Arrange
        using var source = CreatePattern();
        RawPixelBuffer buffer = source.ToRawPixelBuffer(layout);

        //Act
        using Image<Rgba32> result = Image.LoadPixelData<Rgba32>(buffer);

        //Assert
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                result[x, y].Should().Be(PatternPixel(x, y));
            }
        }
    }

    [Fact]
    public void LoadPixelData_skips_row_padding()
    {
        //Arrange: 2 x 2 Rgba8888 with 12-byte rows (4 bytes of padding, filled with 99)
        var pixels = new byte[]
        {
            1, 2, 3, 255, 4, 5, 6, 255, 99, 99, 99, 99,
            7, 8, 9, 255, 10, 11, 12, 255,
        };
        var buffer = new RawPixelBuffer(pixels, 2, 2, 12, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);

        //Act
        using Image<Rgba32> image = Image.LoadPixelData<Rgba32>(buffer);

        //Assert
        image[1, 0].Should().Be(new Rgba32(4, 5, 6, 255));
        image[0, 1].Should().Be(new Rgba32(7, 8, 9, 255));
        image[1, 1].Should().Be(new Rgba32(10, 11, 12, 255));
    }

    [Fact]
    public void LoadPixelData_converts_premultiplied_8_bit_pixels_to_straight_alpha()
    {
        //Arrange: straight (200, 100, 50) at alpha 128 premultiplies to (100, 50, 25); alpha 0 has no colour
        var pixels = new byte[] { 100, 50, 25, 128, 0, 0, 0, 0, 30, 60, 90, 255 };
        var buffer = new RawPixelBuffer(pixels, 3, 1, 12, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Associated);

        //Act
        using Image<Rgba32> image = Image.LoadPixelData<Rgba32>(buffer);

        //Assert
        image[0, 0].Should().Be(new Rgba32(199, 100, 50, 128));
        image[1, 0].Should().Be(new Rgba32(0, 0, 0, 0));
        image[2, 0].Should().Be(new Rgba32(30, 60, 90, 255));
        pixels[0].Should().Be(100);
    }

    [Fact]
    public void LoadPixelData_converts_premultiplied_Bgra8888_16_bit_and_float_pixels()
    {
        //Arrange
        var bgra = new RawPixelBuffer(new byte[] { 25, 50, 100, 128 }, 1, 1, 4, RawPixelLayout.Bgra8888, PixelAlphaRepresentation.Associated);
        var rgba64 = new RawPixelBuffer(
            MemoryMarshal.AsBytes(new ushort[] { 16384, 8192, 0, 32768 }.AsSpan()).ToArray(),
            1, 1, 8, RawPixelLayout.Rgba16161616, PixelAlphaRepresentation.Associated);
        var rgbaF32 = new RawPixelBuffer(
            MemoryMarshal.AsBytes(new float[] { 0.25f, 0.125f, 0.5f, 0.5f }.AsSpan()).ToArray(),
            1, 1, 16, RawPixelLayout.RgbaF32, PixelAlphaRepresentation.Associated);

        //Act
        using Image<Rgba32> fromBgra = Image.LoadPixelData<Rgba32>(bgra);
        using Image<Rgba64> from64 = Image.LoadPixelData<Rgba64>(rgba64);
        using Image<RgbaVector> fromF32 = Image.LoadPixelData<RgbaVector>(rgbaF32);

        //Assert
        fromBgra[0, 0].Should().Be(new Rgba32(199, 100, 50, 128));
        from64[0, 0].Should().Be(new Rgba64(32768, 16384, 0, 32768));
        fromF32[0, 0].R.Should().BeApproximately(0.5f, 1e-6f);
        fromF32[0, 0].G.Should().BeApproximately(0.25f, 1e-6f);
        fromF32[0, 0].B.Should().BeApproximately(1f, 1e-6f);
        fromF32[0, 0].A.Should().BeApproximately(0.5f, 1e-6f);
    }

    [Fact]
    public void LoadPixelData_treats_an_alpha_less_buffer_as_opaque()
    {
        //Arrange: the stored alpha bytes (7 and 0) mean nothing
        var buffer = new RawPixelBuffer(new byte[] { 10, 20, 30, 7, 40, 50, 60, 0 }, 2, 1, 8, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.None);

        //Act
        using Image<Rgba32> image = Image.LoadPixelData<Rgba32>(buffer);

        //Assert
        image[0, 0].Should().Be(new Rgba32(10, 20, 30, 255));
        image[1, 0].Should().Be(new Rgba32(40, 50, 60, 255));
    }

    [Fact]
    public void LoadPixelData_converts_to_the_requested_pixel_type_and_keeps_profile_and_format()
    {
        //Arrange
        var profileBytes = new byte[] { 0, 0, 0, 12, 9, 8, 7, 6, 5, 4, 3, 2 };
        var buffer = new RawPixelBuffer(new byte[] { 10, 20, 30, 255 }, 1, 1, 4, RawPixelLayout.Bgra8888, PixelAlphaRepresentation.Unassociated, profileBytes);

        //Act
        using Image<Rgb24> image = Image.LoadPixelData<Rgb24>(buffer, GifFormat.Instance);

        //Assert
        image[0, 0].Should().Be(new Rgb24(30, 20, 10));
        image.Metadata.IccProfile.ToByteArray().Should().Equal(profileBytes);
        image.Metadata.ExpectedFormat.Should().BeSameAs(GifFormat.Instance);
    }

    [Fact]
    public void LoadPixelData_rejects_null_arguments()
    {
        //Arrange
        var buffer = new RawPixelBuffer(new byte[4], 1, 1, 4, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);

        //Act
        Action nullBuffer = () => Image.LoadPixelData<Rgba32>((RawPixelBuffer)null);
        Action nullConfiguration = () => Image.LoadPixelData<Rgba32>((Configuration)null, buffer);

        //Assert
        nullBuffer.Should().Throw<ArgumentNullException>();
        nullConfiguration.Should().Throw<ArgumentNullException>();
    }

    //Splits pixel storage into 256-byte buffers so a 16 x 8 Rgba32 image needs two
    private sealed class SmallBufferAllocator : CodeBrix.Imaging.Memory.MemoryAllocator
    {
        protected internal override int GetBufferCapacityInBytes() => 256;

        public override System.Buffers.IMemoryOwner<T> Allocate<T>(int length, CodeBrix.Imaging.Memory.AllocationOptions options = CodeBrix.Imaging.Memory.AllocationOptions.None)
            => new Owner<T>(new T[length]);

        private sealed class Owner<T>(T[] array) : System.Buffers.IMemoryOwner<T>
        {
            public Memory<T> Memory => array;

            public void Dispose()
            {
            }
        }
    }
}
