using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//Adam7-interlaced PNGs narrower or shorter than eight pixels, where some of the seven passes are empty.
//The PNG specification says an empty pass (no columns or no rows) contributes no scanlines at all, not even filter bytes.
//Decoder cases are written byte by byte from the specification here, independently of the library's Adam7 code;
//every decode runs under a time limit so a hang regression fails instead of stalling the suite.
public class PngAdam7NarrowImageTests
{
    //PNG specification, Adam7 pass table: starting column, starting row, column step, row step
    private static readonly (int X, int Y, int StepX, int StepY)[] Passes =
    {
        (0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2),
    };

    private static readonly TimeSpan DecodeTimeLimit = TimeSpan.FromSeconds(20);

    private static int Count(int start, int step, int size) => start >= size ? 0 : ((size - start - 1) / step) + 1;

    //A PNG sample format: colour type, bit depth, samples per pixel, and the samples of each pixel
    private sealed class Format
    {
        public string Name;
        public byte ColorType;
        public byte BitDepth;
        public int Channels;
        public Func<int, int, int[]> Samples;
        public byte[] Palette;
    }

    private static int Scale16(int value, int bitDepth) => (int)(value * 65535L / ((1 << bitDepth) - 1));

    private static readonly byte[] FourColorPalette = { 255, 0, 0, 0, 255, 0, 0, 0, 255, 200, 100, 50 };

    private static readonly Format[] Formats =
    {
        new()
        {
            Name = "Rgba16", ColorType = 6, BitDepth = 16, Channels = 4,
            Samples = (x, y) => new[] { ((x * 8191) + (y * 4099) + 1) & 0xFFFF, ((x * 257) ^ (y * 6553)) & 0xFFFF, (65535 - (y * 7001)) & 0xFFFF, ((x + 1) * (y + 3) * 1021) & 0xFFFF },
        },
        new()
        {
            Name = "Rgba8", ColorType = 6, BitDepth = 8, Channels = 4,
            Samples = (x, y) => new[] { ((x * 31) + 1) & 0xFF, ((y * 47) + 2) & 0xFF, ((x * y * 13) + 3) & 0xFF, (40 + (x * 20) + y) & 0xFF },
        },
        new()
        {
            Name = "Gray16", ColorType = 0, BitDepth = 16, Channels = 1,
            Samples = (x, y) => new[] { ((x * 9001) + (y * 3001) + 7) & 0xFFFF },
        },
        new()
        {
            Name = "Gray8", ColorType = 0, BitDepth = 8, Channels = 1,
            Samples = (x, y) => new[] { ((x * 29) + (y * 11) + 5) & 0xFF },
        },
        new()
        {
            Name = "Gray1", ColorType = 0, BitDepth = 1, Channels = 1,
            Samples = (x, y) => new[] { ((x * 3) + y) % 2 },
        },
        new()
        {
            Name = "Palette2", ColorType = 3, BitDepth = 2, Channels = 1, Palette = FourColorPalette,
            Samples = (x, y) => new[] { (x + (2 * y)) % 4 },
        },
    };

    private static Rgba64 ExpectedPixel(Format format, int x, int y)
    {
        int[] s = format.Samples(x, y);
        if (format.ColorType == 3)
        {
            byte[] p = format.Palette;
            int i = s[0] * 3;
            return new Rgba64((ushort)(p[i] * 257), (ushort)(p[i + 1] * 257), (ushort)(p[i + 2] * 257), 65535);
        }

        if (format.Channels == 1)
        {
            var gray = (ushort)Scale16(s[0], format.BitDepth);
            return new Rgba64(gray, gray, gray, 65535);
        }

        return new Rgba64(
            (ushort)Scale16(s[0], format.BitDepth),
            (ushort)Scale16(s[1], format.BitDepth),
            (ushort)Scale16(s[2], format.BitDepth),
            (ushort)Scale16(s[3], format.BitDepth));
    }

    //One scanline's sample bytes, packed most significant bit first and padded to a whole byte (PNG specification 7.2)
    private static byte[] PackRow(Format format, IReadOnlyList<int> columns, int y)
    {
        int bitsPerPixel = format.BitDepth * format.Channels;
        var row = new byte[((columns.Count * bitsPerPixel) + 7) / 8];
        int bit = 0;
        foreach (int x in columns)
        {
            foreach (int sample in format.Samples(x, y))
            {
                if (format.BitDepth == 16)
                {
                    row[bit / 8] = (byte)(sample >> 8);
                    row[(bit / 8) + 1] = (byte)sample;
                }
                else
                {
                    row[bit / 8] |= (byte)(sample << (8 - format.BitDepth - (bit % 8)));
                }

                bit += format.BitDepth;
            }
        }

        return row;
    }

    //The uncompressed Adam7 image data: every non-empty pass, each scanline led by filter type 0 (None)
    private static byte[] InterlacedImageData(Format format, int width, int height)
    {
        using var raw = new MemoryStream();
        foreach ((int x0, int y0, int stepX, int stepY) in Passes)
        {
            var columns = Enumerable.Range(0, Count(x0, stepX, width)).Select(i => x0 + (i * stepX)).ToArray();
            if (columns.Length == 0)
            {
                continue;
            }

            for (int y = y0; y < height; y += stepY)
            {
                raw.WriteByte(0);
                raw.Write(PackRow(format, columns, y));
            }
        }

        return raw.ToArray();
    }

    private static byte[] BuildPng(Format format, int width, int height, byte[] imageData, byte interlace = 1)
    {
        var chunks = new List<byte[]> { PngTestFile.Ihdr(width, height, format.BitDepth, format.ColorType, interlace) };
        if (format.Palette != null)
        {
            chunks.Add(PngTestFile.Chunk("PLTE", format.Palette));
        }

        chunks.Add(PngTestFile.Chunk("IDAT", PngTestFile.Zlib(imageData)));
        chunks.Add(PngTestFile.Iend());
        return PngTestFile.Build(chunks.ToArray());
    }

    //Decodes on a worker task and fails, rather than hanging, if the decode does not finish in time
    private static async Task<Image<Rgba64>> LoadWithinTimeLimit(byte[] png)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var load = Task.Run(() => Image.Load<Rgba64>(new MemoryStream(png, false)), cancellationToken);
        var first = await Task.WhenAny(load, Task.Delay(DecodeTimeLimit, cancellationToken));
        first.Should().BeSameAs(load, "decoding must finish within {0}", DecodeTimeLimit);
        return await load;
    }

    public static TheoryData<string> FormatNames() => new(Formats.Select(f => f.Name));

    [Fact]
    public async Task Load_of_a_1x9_16_bit_rgba_Adam7_png_finishes_with_the_exact_pixels()
    {
        //Arrange
        Format format = Formats.Single(f => f.Name == "Rgba16");
        byte[] imageData = InterlacedImageData(format, 1, 9);
        byte[] png = BuildPng(format, 1, 9, imageData);

        //Act
        using Image<Rgba64> image = await LoadWithinTimeLimit(png);

        //Assert
        imageData.Length.Should().Be(81);
        for (int y = 0; y < 9; y++)
        {
            image[0, y].Should().Be(ExpectedPixel(format, 0, y), "row {0}", y);
        }
    }

    [Theory]
    [MemberData(nameof(FormatNames))]
    public async Task Load_of_independently_encoded_narrow_Adam7_pngs_gives_the_exact_pixels(string formatName)
    {
        //Arrange
        Format format = Formats.Single(f => f.Name == formatName);

        for (int width = 1; width <= 8; width++)
        {
            for (int height = 1; height <= 9; height++)
            {
                byte[] png = BuildPng(format, width, height, InterlacedImageData(format, width, height));

                //Act
                using Image<Rgba64> image = await LoadWithinTimeLimit(png);

                //Assert
                image.Width.Should().Be(width);
                image.Height.Should().Be(height);
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        image[x, y].Should().Be(ExpectedPixel(format, x, y), "{0} {1}x{2} pixel ({3}, {4})", formatName, width, height, x, y);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(1, 9)]
    [InlineData(3, 9)]
    [InlineData(8, 8)]
    [InlineData(13, 11)]
    public async Task Load_of_an_Adam7_png_whose_image_data_ends_at_a_pass_boundary_finishes_and_keeps_the_complete_passes(int width, int height)
    {
        //Arrange: drop the whole of the last pass (the odd rows)
        Format format = Formats.Single(f => f.Name == "Rgba8");
        byte[] imageData = InterlacedImageData(format, width, height);
        int lastPassLength = (height / 2) * (1 + (width * 4));
        byte[] png = BuildPng(format, width, height, imageData.AsSpan(0, imageData.Length - lastPassLength).ToArray());

        //Act
        using Image<Rgba64> image = await LoadWithinTimeLimit(png);

        //Assert
        for (int y = 0; y < height; y += 2)
        {
            for (int x = 0; x < width; x++)
            {
                image[x, y].Should().Be(ExpectedPixel(format, x, y), "pixel ({0}, {1})", x, y);
            }
        }
    }

    [Theory]
    [MemberData(nameof(FormatNames))]
    public async Task Load_of_an_Adam7_png_whose_image_data_ends_part_way_through_a_scanline_finishes(string formatName)
    {
        //Arrange
        Format format = Formats.Single(f => f.Name == formatName);

        for (int width = 1; width <= 9; width++)
        {
            for (int height = 1; height <= 9; height++)
            {
                byte[] imageData = InterlacedImageData(format, width, height);

                //From one byte up: zlib-compressing no bytes at all gives an empty IDAT chunk, which is not an interlacing case
                for (int length = 1; length < imageData.Length; length += Math.Max(1, imageData.Length / 7))
                {
                    byte[] png = BuildPng(format, width, height, imageData.AsSpan(0, length).ToArray());

                    //Act
                    using Image<Rgba64> image = await LoadWithinTimeLimit(png);

                    //Assert
                    image.Width.Should().Be(width);
                    image.Height.Should().Be(height);
                }
            }
        }
    }

    //Encoder side: narrow images written with Adam7 must hold exactly the scanlines the specification calls for

    private sealed class EncodeCase
    {
        public string Name;
        public Func<int, int, Image> Create;
        public PngColorType? ColorType;
        public PngBitDepth? BitDepth;
    }

    private static Image<TPixel> CreateImage<TPixel>(int width, int height, Func<int, int, Rgba64> pixel)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var image = new Image<TPixel>(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                TPixel p = default;
                p.FromRgba64(pixel(x, y));
                image[x, y] = p;
            }
        }

        return image;
    }

    private static Rgba64 Color16(int x, int y) =>
        new((ushort)((x * 8191) + (y * 4099) + 1), (ushort)((x * 257) ^ (y * 6553)), (ushort)(65535 - (y * 7001)), (ushort)((x + 1) * (y + 3) * 1021));

    private static Rgba64 Gray16(int x, int y)
    {
        var v = (ushort)((x * 9001) + (y * 3001) + 7);
        return new Rgba64(v, v, v, (ushort)(65535 - (x * 3000) - (y * 500)));
    }

    private static Rgba64 FourColors(int x, int y)
    {
        int i = ((x + (2 * y)) % 4) * 3;
        return new Rgba64((ushort)(FourColorPalette[i] * 257), (ushort)(FourColorPalette[i + 1] * 257), (ushort)(FourColorPalette[i + 2] * 257), 65535);
    }

    private static Rgba64 BlackAndWhite(int x, int y) => ((x * 3) + y) % 2 == 0 ? new Rgba64(0, 0, 0, 65535) : new Rgba64(65535, 65535, 65535, 65535);

    private static readonly EncodeCase[] EncodeCases =
    {
        new() { Name = "Rgba64", Create = (w, h) => CreateImage<Rgba64>(w, h, Color16) },
        new() { Name = "Rgba32", Create = (w, h) => CreateImage<Rgba32>(w, h, Color16) },
        new() { Name = "Rgb48", Create = (w, h) => CreateImage<Rgb48>(w, h, Color16) },
        new() { Name = "Rgb24", Create = (w, h) => CreateImage<Rgb24>(w, h, Color16) },
        new() { Name = "L16", Create = (w, h) => CreateImage<L16>(w, h, Gray16) },
        new() { Name = "L8", Create = (w, h) => CreateImage<L8>(w, h, Gray16) },
        new() { Name = "La32", Create = (w, h) => CreateImage<La32>(w, h, Gray16) },
        new() { Name = "La16", Create = (w, h) => CreateImage<La16>(w, h, Gray16) },
        new() { Name = "Rgba32-to-Rgba16", Create = (w, h) => CreateImage<Rgba32>(w, h, Color16), ColorType = PngColorType.RgbWithAlpha, BitDepth = PngBitDepth.Bit16 },
        new() { Name = "Palette8", Create = (w, h) => CreateImage<Rgba32>(w, h, FourColors), ColorType = PngColorType.Palette, BitDepth = PngBitDepth.Bit8 },
        new() { Name = "Palette2", Create = (w, h) => CreateImage<Rgba32>(w, h, FourColors), ColorType = PngColorType.Palette, BitDepth = PngBitDepth.Bit2 },
        new() { Name = "Gray1", Create = (w, h) => CreateImage<L8>(w, h, BlackAndWhite), ColorType = PngColorType.Grayscale, BitDepth = PngBitDepth.Bit1 },
    };

    public static TheoryData<string> EncodeCaseNames() => new(EncodeCases.Select(c => c.Name));

    private static readonly PngFilterMethod[] FilterMethods =
    {
        PngFilterMethod.None, PngFilterMethod.Sub, PngFilterMethod.Up, PngFilterMethod.Average, PngFilterMethod.Paeth, PngFilterMethod.Adaptive,
    };

    private static int ChannelCount(byte colorType) => colorType switch
    {
        0 => 1,
        2 => 3,
        3 => 1,
        4 => 2,
        6 => 4,
        _ => throw new InvalidDataException($"Colour type {colorType}."),
    };

    //Checks the inflated IDAT stream against the specification's layout and returns its length
    private static int CheckInterlacedLayout(byte[] png, string label)
    {
        List<(string Type, byte[] Data)> chunks = PngTestFile.ParseChunks(png);
        byte[] ihdr = chunks.Single(c => c.Type == "IHDR").Data;
        int width = (ihdr[0] << 24) | (ihdr[1] << 16) | (ihdr[2] << 8) | ihdr[3];
        int height = (ihdr[4] << 24) | (ihdr[5] << 16) | (ihdr[6] << 8) | ihdr[7];
        int bitsPerPixel = ihdr[8] * ChannelCount(ihdr[9]);
        ihdr[12].Should().Be((byte)1, "{0} interlace method", label);

        byte[] inflated = PngTestFile.Inflate(chunks.Where(c => c.Type == "IDAT").SelectMany(c => c.Data).ToArray());

        int expectedLength = 0;
        int offset = 0;
        foreach ((int x0, int y0, int stepX, int stepY) in Passes)
        {
            int columns = Count(x0, stepX, width);
            int rows = Count(y0, stepY, height);
            if (columns == 0 || rows == 0)
            {
                continue;
            }

            int scanlineLength = 1 + (((columns * bitsPerPixel) + 7) / 8);
            expectedLength += rows * scanlineLength;
            for (int r = 0; r < rows && offset < inflated.Length; r++, offset += scanlineLength)
            {
                inflated[offset].Should().BeLessThanOrEqualTo((byte)4, "{0} filter byte at offset {1}", label, offset);
            }
        }

        inflated.Length.Should().Be(expectedLength, "{0} inflated image data length", label);
        return inflated.Length;
    }

    [Fact]
    public void Save_of_a_1x9_16_bit_rgba_image_with_Adam7_writes_81_bytes_of_image_data()
    {
        //Arrange
        using Image<Rgba64> image = CreateImage<Rgba64>(1, 9, Color16);
        using var ms = new MemoryStream();

        //Act
        image.Save(ms, new PngEncoder { InterlaceMethod = PngInterlaceMode.Adam7 });

        //Assert
        CheckInterlacedLayout(ms.ToArray(), "1x9 Rgba64").Should().Be(81);
    }

    [Theory]
    [MemberData(nameof(EncodeCaseNames))]
    public async Task Save_of_narrow_images_with_Adam7_writes_only_non_empty_passes_and_round_trips(string caseName)
    {
        //Arrange
        EncodeCase encodeCase = EncodeCases.Single(c => c.Name == caseName);

        for (int width = 1; width <= 8; width++)
        {
            for (int height = 1; height <= 9; height++)
            {
                using Image source = encodeCase.Create(width, height);
                using Image<Rgba64> expected = source.CloneAs<Rgba64>();
                foreach (PngFilterMethod filter in FilterMethods)
                {
                    string label = $"{caseName} {width}x{height} {filter}";
                    using var ms = new MemoryStream();

                    //Act
                    source.Save(ms, new PngEncoder
                    {
                        ColorType = encodeCase.ColorType,
                        BitDepth = encodeCase.BitDepth,
                        FilterMethod = filter,
                        InterlaceMethod = PngInterlaceMode.Adam7,
                    });
                    byte[] png = ms.ToArray();

                    //Assert
                    CheckInterlacedLayout(png, label);
                    using Image<Rgba64> decoded = await LoadWithinTimeLimit(png);
                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            decoded[x, y].Should().Be(expected[x, y], "{0} pixel ({1}, {2})", label, x, y);
                        }
                    }
                }
            }
        }
    }
}
