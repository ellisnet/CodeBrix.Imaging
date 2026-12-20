using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.PixelFormats;

//Image.LoadPixelData(RawPixelBuffer) writes 8-bit RGBA and BGRA rows straight into Rgba32 and Bgra32 images; these
//tests hold it to the bytes of the earlier implementation, kept below as the reference, for every alpha
//representation, with and without row padding
public class RawPixelConverterTests
{
    private static byte[] PixelBytes<TPixel>(Image<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var bytes = new byte[image.Width * image.Height * Unsafe.SizeOf<TPixel>()];
        image.CopyPixelDataTo(bytes);
        return bytes;
    }

    private static byte[] CreateBytes(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    [Theory]
    [InlineData(PixelAlphaRepresentation.Unassociated)]
    [InlineData(PixelAlphaRepresentation.Associated)]
    [InlineData(PixelAlphaRepresentation.None)]
    public void LoadPixelData_matches_the_reference_for_every_width_from_1_to_67(PixelAlphaRepresentation alpha)
    {
        foreach (int padding in new[] { 0, 1, 13 })
        {
            for (int width = 1; width <= 67; width++)
            {
                //Arrange: the last row carries no padding
                const int height = 3;
                int rowBytes = (width * 4) + padding;
                byte[] pixels = CreateBytes((rowBytes * (height - 1)) + (width * 4), (width * 31) + padding);
                byte[] original = (byte[])pixels.Clone();

                //Act + Assert
                CheckAgainstReference(pixels, width, height, rowBytes, alpha);
                pixels.Should().Equal(original);
            }
        }
    }

    [Theory]
    [InlineData(257)]
    [InlineData(800)]
    [InlineData(1920)]
    public void LoadPixelData_matches_the_reference_for_wide_rows(int width)
    {
        //Arrange
        const int height = 2;
        int rowBytes = (width * 4) + 13;
        byte[] pixels = CreateBytes((rowBytes * (height - 1)) + (width * 4), width);

        //Act + Assert
        foreach (PixelAlphaRepresentation alpha in Enum.GetValues<PixelAlphaRepresentation>())
        {
            CheckAgainstReference(pixels, width, height, rowBytes, alpha);
        }
    }

    [Fact]
    public void LoadPixelData_unpremultiplies_the_full_8_bit_channel_and_alpha_grid_like_the_reference()
    {
        //Arrange: pixel (channel, alpha) holds that channel in R, its complement in G, a third value in B
        const int width = 256;
        const int height = 256;
        var pixels = new byte[width * height * 4];
        for (int a = 0; a < 256; a++)
        {
            for (int c = 0; c < 256; c++)
            {
                int o = ((a * width) + c) * 4;
                pixels[o] = (byte)c;
                pixels[o + 1] = (byte)(255 - c);
                pixels[o + 2] = (byte)((c * 7) + a);
                pixels[o + 3] = (byte)a;
            }
        }

        //Act + Assert
        CheckAgainstReference(pixels, width, height, width * 4, PixelAlphaRepresentation.Associated);
    }

    [Fact]
    public void LoadPixelData_unpremultiplies_with_rounding_saturation_and_no_colour_at_zero_alpha()
    {
        //Arrange: (100 * 255 + 64) / 128 = 199; a channel above its alpha saturates; zero alpha has no colour
        var pixels = new byte[] { 100, 200, 0, 128, 9, 9, 9, 0, 255, 255, 255, 255 };
        var buffer = new RawPixelBuffer(pixels, 3, 1, 12, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Associated);

        //Act
        using Image<Rgba32> image = Image.LoadPixelData<Rgba32>(buffer);

        //Assert
        PixelBytes(image).Should().Equal(new byte[] { 199, 255, 0, 128, 0, 0, 0, 0, 255, 255, 255, 255 });
    }

    private static void CheckAgainstReference(byte[] pixels, int width, int height, int rowBytes, PixelAlphaRepresentation alpha)
    {
        var rgba = new RawPixelBuffer(pixels, width, height, rowBytes, RawPixelLayout.Rgba8888, alpha);
        var bgra = new RawPixelBuffer(pixels, width, height, rowBytes, RawPixelLayout.Bgra8888, alpha);
        string because = $"width {width}, row bytes {rowBytes}, {alpha}";

        Check<Rgba32>(rgba, because);
        Check<Bgra32>(bgra, because);
        Check<Rgba32>(bgra, because);
        Check<Bgra32>(rgba, because);
        Check<Rgb24>(rgba, because);
        Check<Rgba64>(bgra, because);
    }

    private static void Check<TPixel>(RawPixelBuffer buffer, string because)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        using Image<TPixel> actual = Image.LoadPixelData<TPixel>(buffer);
        using Image<TPixel> expected = Reference.ToImage<TPixel>(Configuration.Default, buffer);
        PixelBytes(actual).Should().Equal(PixelBytes(expected), $"{typeof(TPixel).Name} from {buffer.Layout}, {because}");
    }

    //The implementation of RawPixelConverter.ToImage before rows were written straight into the image, for the
    //8-bit layouts: copy each row to scratch, fix its alpha there, then convert it into the image
    private static class Reference
    {
        public static Image<TPixel> ToImage<TPixel>(Configuration configuration, RawPixelBuffer buffer)
            where TPixel : unmanaged, IPixel<TPixel>
        {
            var image = new Image<TPixel>(configuration, buffer.Width, buffer.Height);
            if (buffer.Layout == RawPixelLayout.Rgba8888)
            {
                CopyRows<Rgba32, TPixel>(configuration, buffer, image, FixAlpha);
            }
            else
            {
                CopyRows<Bgra32, TPixel>(configuration, buffer, image, FixAlpha);
            }

            return image;
        }

        private static void CopyRows<TSource, TPixel>(
            Configuration configuration,
            RawPixelBuffer buffer,
            Image<TPixel> image,
            Action<Span<TSource>, PixelAlphaRepresentation> fixAlpha)
            where TSource : unmanaged, IPixel<TSource>
            where TPixel : unmanaged, IPixel<TPixel>
        {
            int width = buffer.Width;
            int packedRowBytes = width * buffer.BytesPerPixel;
            bool straight = buffer.Alpha == PixelAlphaRepresentation.Unassociated;
            TSource[] scratch = straight ? null : new TSource[width];
            PixelOperations<TSource> operations = PixelOperations<TSource>.Instance;

            for (int y = 0; y < buffer.Height; y++)
            {
                var rowStart = (int)((long)y * buffer.RowBytes);
                ReadOnlySpan<TSource> row = MemoryMarshal.Cast<byte, TSource>(buffer.Pixels.AsSpan(rowStart, packedRowBytes));
                if (!straight)
                {
                    row.CopyTo(scratch);
                    fixAlpha(scratch, buffer.Alpha);
                    row = scratch;
                }

                operations.To(configuration, row, image.Frames.RootFrame.PixelBuffer.DangerousGetRowSpan(y));
            }
        }

        private static void FixAlpha(Span<Rgba32> row, PixelAlphaRepresentation alpha)
        {
            for (int i = 0; i < row.Length; i++)
            {
                ref Rgba32 p = ref row[i];
                if (alpha == PixelAlphaRepresentation.None)
                {
                    p.A = byte.MaxValue;
                }
                else
                {
                    p.R = Unpremultiply(p.R, p.A);
                    p.G = Unpremultiply(p.G, p.A);
                    p.B = Unpremultiply(p.B, p.A);
                }
            }
        }

        private static void FixAlpha(Span<Bgra32> row, PixelAlphaRepresentation alpha)
        {
            for (int i = 0; i < row.Length; i++)
            {
                ref Bgra32 p = ref row[i];
                if (alpha == PixelAlphaRepresentation.None)
                {
                    p.A = byte.MaxValue;
                }
                else
                {
                    p.R = Unpremultiply(p.R, p.A);
                    p.G = Unpremultiply(p.G, p.A);
                    p.B = Unpremultiply(p.B, p.A);
                }
            }
        }

        private static byte Unpremultiply(byte value, byte alpha)
            => alpha == 0 ? (byte)0 : (byte)Math.Min(byte.MaxValue, ((value * byte.MaxValue) + (alpha / 2)) / alpha);
    }
}
