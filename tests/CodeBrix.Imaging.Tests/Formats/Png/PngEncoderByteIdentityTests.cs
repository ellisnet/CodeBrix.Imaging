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
public class PngEncoderByteIdentityTests
{
    [Theory]
    [InlineData("Rgba64-default", "BFE6F2C4DB83A5688C1F471560AF83D04F15EF99E2E7FEBF79ED767ECF21699B")]
    [InlineData("Rgb48-default", "F1AC48E0162810AC2992B6849E3AF8CE2E0A0BBE79D44849733CC9BCBD8BFF24")]
    [InlineData("L16-default", "3A32320E18B77C2598F720E178F80A383C99E867BC486980747D3ABDCAD3C3DB")]
    [InlineData("La32-default", "6184ECEB37F1055CC6B922133F10FAA991D84DBA2B4AA4C0C450A00B77CBDF47")]
    [InlineData("Rgba32-to-Rgba16", "A184DCB22ADB204B22DD93A15697CABC0F5CBEFB4C9E3FD6C80A178C9FCFC646")]
    [InlineData("Rgba32-to-Rgb16", "026F3D9D17141D26915966550B3F0BB07CBD2B9B2BA4F3E16B8C8043D9A1DF4D")]
    [InlineData("Rgba64-to-Gray16", "87FDC7C81F094679B053156AD9B8577219E1F48187A499F9ACBABA9FCA9F0ACF")]
    [InlineData("Rgba64-to-GrayAlpha16", "B5546FAB4BD0A6DA3CBD07F62370F6B9FC7ACC6AB819B8558B436558798F5717")]
    [InlineData("Rgba64-to-Rgb16", "5389E4A5BF91F5AB918B656C029BC1A25E1523255FF7D32109F23EF27FACEDB9")]
    [InlineData("Rgba64-to-Rgba8", "B8F957BA5A5C65B62586BF337777235E4C1A798FBCBDECF7DEDA3894A8B9C83B")]
    [InlineData("RgbaVector-default", "9485049E4A1E6469C57DCAD01ADCF82B5CF536EB327F4A570896B5B103E71CD8")]
    [InlineData("Rgba32-default-Clear", "33D145313DAE1A43E2D653AC0067B3F78DFF2D5B8FF9E223CF192E40664E638E")]
    [InlineData("Rgba32-palette", "64BC7D7C4539BB75C066165168A8F1D703974F32BC1C68636A8990CFC73D2C85")]
    [InlineData("Rgb24-default", "D742E0383F02EF0E3963D0703D609594E3A8DF1E34546724F4201FF19C5850B2")]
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
