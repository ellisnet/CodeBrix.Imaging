using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//Locks the PNG encoder's output: the expected SHA-256 values were captured from the encoder at commit e0b614b,
//before the span-based 16-bit scanline serialization, the IDAT TryGetBuffer change and the text chunk ToArray removal.
//Each configuration covers widths 1, 3, 7 and 33, Adam7 and non-interlaced, every filter method, opaque and translucent.
//The per-configuration values were re-captured once for the narrow Adam7 fix (empty passes no longer write filter bytes):
//only the Adam7 files of widths 1 and 3 changed; every non-interlaced file and every Adam7 file of width 7 or 33 is unchanged.
public class PngEncoderByteIdentityTests
{
    [Theory]
    [InlineData("Rgba64-default", "95903157618E0AB6F26FD4BFBF64AFC583BF3CBA2B48DAA8535111F8670DB900")]
    [InlineData("Rgb48-default", "98CB0AD200F837266B1BC0FF95D00FD446E04DD75D06E39D1AC0D9D07FE4571B")]
    [InlineData("L16-default", "22C23EC094263F52F36DE03BBA4122724C6A9953B731F144D37A3B604AB1AFDA")]
    [InlineData("La32-default", "A16B84E4A49122F481D2EB3FB838ABC51AA290AB7BD15835E63B5174AE35FC18")]
    [InlineData("Rgba32-to-Rgba16", "83FB1F37FF87EC6BA7C39D59DCB7E503E1035ED314EF94F0DE2C5E5593EEFCCC")]
    [InlineData("Rgba32-to-Rgb16", "91AB38243B2093FF78550779DB74B49D3EA0DCF96DA4F407258F19C71E565ECC")]
    [InlineData("Rgba64-to-Gray16", "72FB7CCB4C2034DA1B3C9B1FC83B5A15DD63FFCFDF93D8FF641490E2AD2C04E3")]
    [InlineData("Rgba64-to-GrayAlpha16", "BE93543A22026759FDB3CF330F1018AF092E129E5611EDF344DAAFFA770CBE01")]
    [InlineData("Rgba64-to-Rgb16", "2E07B3878F1425E4C59B33C0D36D2FCB8AE65505517619FD3F1C8791D307596C")]
    [InlineData("Rgba64-to-Rgba8", "45F8FD8665DC033ABCEAB24922ABE9BF64B5B0BB1DCF64B9C022AC325B411EDB")]
    [InlineData("RgbaVector-default", "0235C10D682D3CC6E47C786F7EDCF1185734767CC2E27E959F05FA7448B79498")]
    [InlineData("Rgba32-default-Clear", "118E670174410DAA7FB878417B1A6D107219BFBE36CD1AD14DA27C17DE1D4815")]
    [InlineData("Rgba32-palette", "185DD9AA300534DA9B2E42659348BB0C8CA5CE0326BD85E81AD2EEA89817B67A")]
    [InlineData("Rgb24-default", "4046DB0554DF8F24FB76F67BD8FEC818117D8CF5F4C44428FC7CE8A4F5C632A8")]
    [InlineData("big-Rgba64", "1033DC26C3A0F822BC4AC64686416F3BB223346D619CBA912C1B6422AF75D37F")]
    [InlineData("big-Rgba32-stored", "94AB64596BACE1CBC16FCE7B558BA8EAC702B41A957ABFB98D5A30A376B5C499")]
    [InlineData("text-threshold1024", "B017962221A05579E803DFB162BA6AAC11517A4CB161321CF36B8F6D0DE843E1")]
    [InlineData("text-threshold0", "136E8D676758D6C148FA1D9C6F38CAC2B989BCEC1F655C659773A7A8D86C6467")]
    public void Save_output_is_byte_identical_to_the_captured_encoder_output(string name, string expectedSha256)
    {
        //Arrange
        Config config = Configs.SingleOrDefault(c => c.Name == name);

        //Act
        string actual;
        if (config != null)
        {
            using var all = new MemoryStream();
            foreach ((string _, byte[] bytes) in EncodeConfig(config))
            {
                all.Write(BitConverter.GetBytes(bytes.Length));
                all.Write(bytes);
            }

            actual = Convert.ToHexString(SHA256.HashData(all.ToArray()));
        }
        else
        {
            actual = Convert.ToHexString(SHA256.HashData(EncodeSpecials().Single(s => s.Name == name).Bytes));
        }

        //Assert
        actual.Should().Be(expectedSha256);
    }

    private static readonly int[] Widths = { 1, 3, 7, 33 };
    private const int Height = 9;

    private static ushort Sample(int x, int y, int c, int seed)
    {
        uint h = unchecked((uint)((x * 73856093) ^ (y * 19349663) ^ (c * 83492791) ^ (seed * 668265263)));
        h ^= h >> 13;
        h = unchecked(h * 0x5bd1e995u);
        h ^= h >> 15;
        return (ushort)h;
    }

    private static Rgba64 Pixel(int x, int y, bool translucent, int seed)
    {
        ushort a = 65535;
        if (translucent)
        {
            int k = (x + (2 * y)) % 5;
            a = k == 0 ? (ushort)0 : k == 1 ? (ushort)65535 : k == 2 ? (ushort)1 : Sample(x, y, 3, seed);
        }

        return new Rgba64(Sample(x, y, 0, seed), Sample(x, y, 1, seed), Sample(x, y, 2, seed), a);
    }

    private static Image<TPixel> Create<TPixel>(int width, int height, bool translucent, int seed)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var image = new Image<TPixel>(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                TPixel p = default;
                p.FromRgba64(Pixel(x, y, translucent, seed));
                image[x, y] = p;
            }
        }

        return image;
    }

    private sealed class Config
    {
        public string Name;
        public Func<int, int, bool, Image> Create;
        public PngColorType? ColorType;
        public PngBitDepth? BitDepth;
        public PngTransparentColorMode Mode;
    }

    private static readonly Config[] Configs =
    {
        new() { Name = "Rgba64-default", Create = (w, h, t) => Create<Rgba64>(w, h, t, 1) },
        new() { Name = "Rgb48-default", Create = (w, h, t) => Create<Rgb48>(w, h, t, 2) },
        new() { Name = "L16-default", Create = (w, h, t) => Create<L16>(w, h, t, 3) },
        new() { Name = "La32-default", Create = (w, h, t) => Create<La32>(w, h, t, 4) },
        new() { Name = "Rgba32-to-Rgba16", Create = (w, h, t) => Create<Rgba32>(w, h, t, 5), ColorType = PngColorType.RgbWithAlpha, BitDepth = PngBitDepth.Bit16 },
        new() { Name = "Rgba32-to-Rgb16", Create = (w, h, t) => Create<Rgba32>(w, h, t, 6), ColorType = PngColorType.Rgb, BitDepth = PngBitDepth.Bit16 },
        new() { Name = "Rgba64-to-Gray16", Create = (w, h, t) => Create<Rgba64>(w, h, t, 7), ColorType = PngColorType.Grayscale, BitDepth = PngBitDepth.Bit16 },
        new() { Name = "Rgba64-to-GrayAlpha16", Create = (w, h, t) => Create<Rgba64>(w, h, t, 8), ColorType = PngColorType.GrayscaleWithAlpha, BitDepth = PngBitDepth.Bit16 },
        new() { Name = "Rgba64-to-Rgb16", Create = (w, h, t) => Create<Rgba64>(w, h, t, 9), ColorType = PngColorType.Rgb, BitDepth = PngBitDepth.Bit16 },
        new() { Name = "Rgba64-to-Rgba8", Create = (w, h, t) => Create<Rgba64>(w, h, t, 10), ColorType = PngColorType.RgbWithAlpha, BitDepth = PngBitDepth.Bit8 },
        new() { Name = "RgbaVector-default", Create = (w, h, t) => Create<RgbaVector>(w, h, t, 11) },
        new() { Name = "Rgba32-default-Clear", Create = (w, h, t) => Create<Rgba32>(w, h, t, 12), Mode = PngTransparentColorMode.Clear },
        new() { Name = "Rgba32-palette", Create = (w, h, t) => Create<Rgba32>(w, h, t, 13), ColorType = PngColorType.Palette },
        new() { Name = "Rgb24-default", Create = (w, h, t) => Create<Rgb24>(w, h, t, 14) },
    };

    private static readonly PngFilterMethod[] Filters =
    {
        PngFilterMethod.None, PngFilterMethod.Sub, PngFilterMethod.Up, PngFilterMethod.Average, PngFilterMethod.Paeth, PngFilterMethod.Adaptive,
    };

    private static IEnumerable<(string Name, byte[] Bytes)> EncodeConfig(Config config)
    {
        foreach (int width in Widths)
        {
            foreach (PngInterlaceMode interlace in new[] { PngInterlaceMode.None, PngInterlaceMode.Adam7 })
            {
                foreach (PngFilterMethod filter in Filters)
                {
                    foreach (bool translucent in new[] { false, true })
                    {
                        using Image image = config.Create(width, Height, translucent);
                        var encoder = new PngEncoder
                        {
                            ColorType = config.ColorType,
                            BitDepth = config.BitDepth,
                            FilterMethod = filter,
                            InterlaceMethod = interlace,
                            TransparentColorMode = config.Mode,
                        };
                        using var ms = new MemoryStream();
                        image.Save(ms, encoder);
                        yield return ($"{config.Name}_w{width}_{interlace}_{filter}_{(translucent ? "translucent" : "opaque")}", ms.ToArray());
                    }
                }
            }
        }
    }

    private static IEnumerable<(string Name, byte[] Bytes)> EncodeSpecials()
    {
        //Multi-IDAT payloads (more than one 65535-byte IDAT chunk)
        using (Image big64 = Create<Rgba64>(301, 203, true, 21))
        {
            using var ms = new MemoryStream();
            big64.Save(ms, new PngEncoder());
            yield return ("big-Rgba64", ms.ToArray());
        }

        using (Image big32 = Create<Rgba32>(311, 207, true, 22))
        {
            using var ms = new MemoryStream();
            big32.Save(ms, new PngEncoder { CompressionLevel = PngCompressionLevel.NoCompression });
            yield return ("big-Rgba32-stored", ms.ToArray());
        }

        //Text chunks: tEXt, zTXt, iTXt (plain, compressed, with language tag / translated keyword)
        foreach (int threshold in new[] { 1024, 0 })
        {
            using Image<Rgba32> text = Create<Rgba32>(7, 5, true, 23);
            PngMetadata meta = text.Metadata.GetPngMetadata();
            meta.TextData.Add(new PngTextData("Title", "Short latin title", string.Empty, string.Empty));
            meta.TextData.Add(new PngTextData("Comment", new string('x', 3000) + "end", string.Empty, string.Empty));
            meta.TextData.Add(new PngTextData("Author", "日本語のテキスト", string.Empty, string.Empty));
            meta.TextData.Add(new PngTextData("Description", string.Concat(Enumerable.Repeat("Grüße 日本語 ", 400)), "de", "Beschreibung"));
            meta.TextData.Add(new PngTextData("Software", "plain", "en-GB", "Logiciel"));
            using var ms = new MemoryStream();
            text.Save(ms, new PngEncoder { TextCompressionThreshold = threshold });
            yield return ($"text-threshold{threshold}", ms.ToArray());
        }
    }
}
