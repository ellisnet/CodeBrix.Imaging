using System;
using System.Collections.Generic;
using System.Runtime.Intrinsics;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.PixelFormats.Utils;
using CodeBrix.Imaging.Tests.MemoryAllocators;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.PixelFormats;

//The BGRA <-> RGBA byte shuffle runs whole 32-byte or 16-byte blocks through the portable vector shuffle where the
//hardware accelerates it, and the scalar shuffle for the rest; every width, start offset and route must give the
//bytes of a plain one-pixel-at-a-time swap
public class PixelConverterTests
{
    private readonly ITestOutputHelper output;

    public PixelConverterTests(ITestOutputHelper output) => this.output = output;

    public static IEnumerable<int> Widths()
    {
        for (int width = 1; width <= 67; width++)
        {
            yield return width;
        }

        yield return 257;
        yield return 800;
    }

    private static byte[] CreateBytes(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);

        //Some pixels fully transparent: their colour bytes must still move
        for (int i = 3; i < bytes.Length; i += 28)
        {
            bytes[i] = 0;
        }

        return bytes;
    }

    private static byte[] SwapFirstAndThird(ReadOnlySpan<byte> source)
    {
        var result = new byte[source.Length];
        for (int i = 0; i < source.Length; i += 4)
        {
            result[i] = source[i + 2];
            result[i + 1] = source[i + 1];
            result[i + 2] = source[i];
            result[i + 3] = source[i + 3];
        }

        return result;
    }

    [Fact]
    public void FromBgra32_ToRgba32_and_FromRgba32_ToBgra32_match_the_scalar_swap_at_every_width_and_offset()
    {
        //Arrange
        this.output.WriteLine(
            $"Vector256 accelerated: {Vector256.IsHardwareAccelerated}, Vector128 accelerated: {Vector128.IsHardwareAccelerated}");

        foreach (int width in Widths())
        {
            int length = width * 4;
            for (int sourceOffset = 0; sourceOffset < 4; sourceOffset++)
            {
                for (int destOffset = 0; destOffset < 6; destOffset += 5)
                {
                    byte[] source = CreateBytes(length + sourceOffset + 3, (width * 8) + sourceOffset);
                    byte[] expected = SwapFirstAndThird(source.AsSpan(sourceOffset, length));
                    var toRgba = new byte[length + destOffset + 7];
                    var toBgra = new byte[length + destOffset + 7];
                    toRgba.AsSpan().Fill(0xEE);
                    toBgra.AsSpan().Fill(0xEE);

                    //Act
                    PixelConverter.FromBgra32.ToRgba32(source.AsSpan(sourceOffset, length), toRgba.AsSpan(destOffset, length));
                    PixelConverter.FromRgba32.ToBgra32(source.AsSpan(sourceOffset, length), toBgra.AsSpan(destOffset, length));

                    //Assert: the converted bytes, and nothing written outside the destination
                    string because = $"width {width}, source offset {sourceOffset}, destination offset {destOffset}";
                    toRgba.AsSpan(destOffset, length).ToArray().Should().Equal(expected, because);
                    toBgra.AsSpan(destOffset, length).ToArray().Should().Equal(expected, because);
                    toRgba.AsSpan(0, destOffset).IndexOfAnyExcept((byte)0xEE).Should().Be(-1, because);
                    toRgba.AsSpan(destOffset + length).IndexOfAnyExcept((byte)0xEE).Should().Be(-1, because);
                    toBgra.AsSpan(destOffset + length).IndexOfAnyExcept((byte)0xEE).Should().Be(-1, because);
                }
            }
        }
    }

    [Fact]
    public void ToRgba32_matches_the_existing_scalar_shuffle_byte_for_byte()
    {
        foreach (int width in Widths())
        {
            //Arrange
            byte[] source = CreateBytes(width * 4, width);
            var scalar = new byte[source.Length];
            var converted = new byte[source.Length];

            //Act
            default(ZYXWShuffle4).RunFallbackShuffle(source, scalar);
            PixelConverter.FromBgra32.ToRgba32(source, converted);

            //Assert
            converted.Should().Equal(scalar, $"width {width}");
        }
    }

    [Fact]
    public void Shuffle4SwapFirstAndThirdReduce_leaves_only_less_than_one_vector_or_everything_for_the_scalar_tail()
    {
        //Arrange
        byte[] source = CreateBytes((800 * 4) + 12, 1);
        var dest = new byte[source.Length];
        ReadOnlySpan<byte> remainingSource = source;
        Span<byte> remainingDest = dest;

        //Act
        SimdUtils.Shuffle4SwapFirstAndThirdReduce(ref remainingSource, ref remainingDest);

        //Assert
        remainingSource.Length.Should().Be(remainingDest.Length);
        if (Vector128.IsHardwareAccelerated)
        {
            remainingSource.Length.Should().BeLessThan(Vector128<byte>.Count);
            int done = source.Length - remainingSource.Length;
            dest.AsSpan(0, done).ToArray().Should().Equal(SwapFirstAndThird(source.AsSpan(0, done)));
        }
        else
        {
            remainingSource.Length.Should().Be(source.Length);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(67)]
    [InlineData(257)]
    public void LoadPixelDataFromBgra_matches_the_scalar_swap_over_an_image_split_into_many_buffers(int width)
    {
        //Arrange: rows spread over 2 KiB buffers (or one row per buffer when a row is longer)
        const int height = 9;
        byte[] bgra = CreateBytes(width * height * 4, width);
        Configuration configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = new DirtyMemoryAllocator(0xCD, Math.Max(2048, width * 4));

        //Act
        using Image<Rgba32> image = Image.LoadPixelDataFromBgra(configuration, bgra, width, height, null);

        //Assert
        var actual = new byte[bgra.Length];
        image.CopyPixelDataTo(actual);
        actual.Should().Equal(SwapFirstAndThird(bgra));
        if (width * height * 4 > 2048)
        {
            image.DangerousTryGetSinglePixelMemory(out _).Should().BeFalse();
        }
    }
}
