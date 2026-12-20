using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.Advanced;
using CodeBrix.Imaging.Formats.Gif;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.MemoryAllocators;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Core;

//Covers Image.LoadPixelData*, Image.LoadPixelDataFromBgra, ImageFrameCollection.AddFrame (ImageFrame.LoadPixelData)
//and Image.LoadPixelData(RawPixelBuffer). These imports write every pixel, so they skip clearing the new image's
//memory first; these tests make sure no byte of earlier memory contents ever shows through, and that sizes and
//lengths are checked before any memory is allocated
public class ImageLoadPixelDataTests
{
    private const byte Marker = 0xCD;

    //Bytes that never equal the marker, so a pixel the import skipped cannot pass for a written one
    private static byte[] CreateBytes(int length, int seed)
    {
        var random = new Random(seed);
        var bytes = new byte[length];
        random.NextBytes(bytes);
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == Marker)
            {
                bytes[i] = 0x5A;
            }
        }

        return bytes;
    }

    private static Configuration CreateConfiguration(MemoryAllocator allocator, bool preferContiguous)
    {
        Configuration configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = allocator;
        configuration.PreferContiguousImageBuffers = preferContiguous;
        return configuration;
    }

    private static byte[] PixelBytes<TPixel>(Image<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var bytes = new byte[image.Width * image.Height * Unsafe.SizeOf<TPixel>()];
        image.CopyPixelDataTo(bytes);
        return bytes;
    }

    private static byte[] PixelBytes<TPixel>(ImageFrame<TPixel> frame)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var bytes = new byte[frame.Width * frame.Height * Unsafe.SizeOf<TPixel>()];
        frame.CopyPixelDataTo(bytes);
        return bytes;
    }

    //The same BGRA bytes reordered to RGBA one pixel at a time
    private static byte[] BgraToRgba(byte[] bgra)
    {
        var rgba = new byte[bgra.Length];
        for (int i = 0; i < bgra.Length; i += 4)
        {
            rgba[i] = bgra[i + 2];
            rgba[i + 1] = bgra[i + 1];
            rgba[i + 2] = bgra[i];
            rgba[i + 3] = bgra[i + 3];
        }

        return rgba;
    }

    public static TheoryData<int, bool> AllocatorShapes => new()
    {
        //A single contiguous buffer, and rows spread over many 256-byte buffers
        { 1 << 24, true },
        { 1 << 24, false },
        { 256, false },
    };

    [Theory]
    [MemberData(nameof(AllocatorShapes))]
    public void LoadPixelData_overloads_write_every_pixel_over_dirty_memory(int bufferCapacity, bool preferContiguous)
    {
        //Arrange: 13 x 7 Rgba32, so rows never fill a 256-byte buffer exactly
        const int width = 13;
        const int height = 7;
        byte[] bytes = CreateBytes(width * height * 4, 1);
        Rgba32[] pixels = MemoryMarshal.Cast<byte, Rgba32>(bytes).ToArray();
        var allocator = new DirtyMemoryAllocator(Marker, bufferCapacity);
        Configuration configuration = CreateConfiguration(allocator, preferContiguous);

        //Act
        var images = new List<Image<Rgba32>>
        {
            Image.LoadPixelData<Rgba32>(configuration, bytes, width, height, GifFormat.Instance),
            Image.LoadPixelData<Rgba32>(configuration, new ReadOnlySpan<byte>(bytes), width, height, GifFormat.Instance),
            Image.LoadPixelData(configuration, pixels, width, height, GifFormat.Instance),
            Image.LoadPixelData(configuration, new ReadOnlySpan<Rgba32>(pixels), width, height, GifFormat.Instance),
        };

        //Assert
        allocator.AllocationCount.Should().BeGreaterThan(0);
        foreach (Image<Rgba32> image in images)
        {
            using (image)
            {
                PixelBytes(image).Should().Equal(bytes);
                image.Metadata.ExpectedFormat.Should().BeSameAs(GifFormat.Instance);
                image.GetConfiguration().Should().BeSameAs(configuration);
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllocatorShapes))]
    public void LoadPixelDataFromBgra_writes_every_pixel_over_dirty_memory(int bufferCapacity, bool preferContiguous)
    {
        //Arrange
        const int width = 13;
        const int height = 7;
        byte[] bgra = CreateBytes(width * height * 4, 2);
        Configuration configuration = CreateConfiguration(new DirtyMemoryAllocator(Marker, bufferCapacity), preferContiguous);

        //Act
        using Image<Rgba32> fromArray = Image.LoadPixelDataFromBgra(configuration, bgra, width, height, GifFormat.Instance);
        using Image<Rgba32> fromSpan = Image.LoadPixelDataFromBgra(configuration, new ReadOnlySpan<byte>(bgra), width, height, null);

        //Assert
        byte[] expected = BgraToRgba(bgra);
        PixelBytes(fromArray).Should().Equal(expected);
        PixelBytes(fromSpan).Should().Equal(expected);
        fromArray.Metadata.ExpectedFormat.Should().BeSameAs(GifFormat.Instance);
        using (var blank = new Image<Rgba32>(1, 1))
        {
            fromSpan.Metadata.ExpectedFormat.Should().BeSameAs(blank.Metadata.ExpectedFormat);
        }

        fromArray.GetConfiguration().Should().BeSameAs(configuration);
    }

    [Theory]
    [MemberData(nameof(AllocatorShapes))]
    public void AddFrame_writes_every_pixel_of_the_new_frame_over_dirty_memory(int bufferCapacity, bool preferContiguous)
    {
        //Arrange
        const int width = 13;
        const int height = 7;
        byte[] bytes = CreateBytes(width * height * 4, 3);
        Rgba32[] pixels = MemoryMarshal.Cast<byte, Rgba32>(bytes).ToArray();
        Configuration configuration = CreateConfiguration(new DirtyMemoryAllocator(Marker, bufferCapacity), preferContiguous);
        using var image = new Image<Rgba32>(configuration, width, height);

        //Act
        ImageFrame<Rgba32> fromSpan = image.Frames.AddFrame(new ReadOnlySpan<Rgba32>(pixels));
        ImageFrame<Rgba32> fromArray = image.Frames.AddFrame(pixels);

        //Assert
        PixelBytes(fromSpan).Should().Equal(bytes);
        PixelBytes(fromArray).Should().Equal(bytes);
        PixelBytes(image.Frames.RootFrame).Should().OnlyContain(b => b == 0);
    }

    [Fact]
    public void LoadPixelData_default_configuration_overloads_produce_the_given_pixels()
    {
        //Arrange
        const int width = 5;
        const int height = 3;
        byte[] bytes = CreateBytes(width * height * 4, 4);
        Rgba32[] pixels = MemoryMarshal.Cast<byte, Rgba32>(bytes).ToArray();

        //Act
        using Image<Rgba32> a = Image.LoadPixelData<Rgba32>(bytes, width, height, null);
        using Image<Rgba32> b = Image.LoadPixelData<Rgba32>(new ReadOnlySpan<byte>(bytes), width, height, null);
        using Image<Rgba32> c = Image.LoadPixelData(pixels, width, height, null);
        using Image<Rgba32> d = Image.LoadPixelData(new ReadOnlySpan<Rgba32>(pixels), width, height, null);
        using Image<Rgba32> e = Image.LoadPixelDataFromBgra(BgraToRgba(bytes), width, height, null);
        using Image<Rgba32> f = Image.LoadPixelDataFromBgra(new ReadOnlySpan<byte>(BgraToRgba(bytes)), width, height, null);

        //Assert
        foreach (Image<Rgba32> image in new[] { a, b, c, d, e, f })
        {
            PixelBytes(image).Should().Equal(bytes);
        }
    }

    [Fact]
    public void Imports_into_a_pooled_allocator_never_show_a_disposed_image_s_bytes()
    {
        //Arrange: a private pooling allocator; a 300 x 300 Rgba32 image (360,000 bytes per frame) is dirtied, disposed
        //and its memory goes back to the pool for the imports to reuse
        const int width = 300;
        const int height = 300;
        MemoryAllocator allocator = MemoryAllocator.Create(new MemoryAllocatorOptions { MaximumPoolSizeMegabytes = 64 });
        Configuration configuration = CreateConfiguration(allocator, false);
        byte[] bytes = CreateBytes(width * height * 4, 5);
        var raw = new RawPixelBuffer(bytes, width, height, width * 4, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);

        void Dirty()
        {
            using var dirty = new Image<Rgba32>(configuration, width, height);
            dirty.ProcessPixelRows(accessor =>
            {
                for (int y = 0; y < accessor.Height; y++)
                {
                    MemoryMarshal.AsBytes(accessor.GetRowSpan(y)).Fill(Marker);
                }
            });
        }

        //Act + Assert
        Dirty();
        using (Image<Rgba32> image = Image.LoadPixelData<Rgba32>(configuration, bytes, width, height, null))
        {
            PixelBytes(image).Should().Equal(bytes);
        }

        Dirty();
        using (Image<Rgba32> image = Image.LoadPixelDataFromBgra(configuration, BgraToRgba(bytes), width, height, null))
        {
            PixelBytes(image).Should().Equal(bytes);
        }

        Dirty();
        using (Image<Rgba32> image = Image.LoadPixelData<Rgba32>(configuration, raw))
        {
            PixelBytes(image).Should().Equal(bytes);
        }

        Dirty();
        using (var image = new Image<Rgba32>(configuration, width, height))
        {
            PixelBytes(image).Should().OnlyContain(b => b == 0);
        }
    }

    [Fact]
    public void Imports_check_size_and_length_before_allocating_any_memory()
    {
        //Arrange
        var allocator = new DirtyMemoryAllocator(Marker);
        Configuration configuration = CreateConfiguration(allocator, false);
        var wide = new byte[65536 * 4];
        var tooWideRaw = new RawPixelBuffer(wide, 65536, 1, 65536 * 4, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);

        //Act
        Action tooWide = () => Image.LoadPixelData<Rgba32>(configuration, wide, 65536, 1, null);
        Action tooTall = () => Image.LoadPixelData<Rgba32>(configuration, wide, 1, 65536, null);
        Action zeroWidth = () => Image.LoadPixelData<Rgba32>(configuration, wide, 0, 1, null);
        Action tooShort = () => Image.LoadPixelData<Rgba32>(configuration, new byte[15], 2, 2, null);
        Action bgraTooWide = () => Image.LoadPixelDataFromBgra(configuration, wide, 65536, 1, null);
        Action bgraTooShort = () => Image.LoadPixelDataFromBgra(configuration, new byte[15], 2, 2, null);
        Action rawTooWide = () => Image.LoadPixelData<Rgba32>(configuration, tooWideRaw);

        //Assert
        tooWide.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("width");
        tooTall.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("height");
        zeroWidth.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("width");
        tooShort.Should().Throw<ArgumentException>();
        bgraTooWide.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("width");
        bgraTooShort.Should().Throw<ArgumentException>();
        rawTooWide.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("width");
        allocator.AllocationCount.Should().Be(0);
    }

    //Every built-in pixel type, every layout and every alpha representation: importing over dirty memory gives the
    //same bytes as importing over zeroed memory, so every byte of every pixel is written
    private static IEnumerable<Type> BuiltInPixelTypes()
        => typeof(Rgba32).Assembly.GetTypes()
            .Where(t => t.IsValueType && t.IsPublic && !t.IsGenericTypeDefinition
                && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IPixel<>)))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);

    [Fact]
    public void LoadPixelData_from_a_raw_buffer_writes_every_byte_of_every_built_in_pixel_type()
    {
        //Arrange
        MethodInfo check = typeof(ImageLoadPixelDataTests).GetMethod(nameof(RawImportWritesEveryByte), BindingFlags.NonPublic | BindingFlags.Static);
        List<Type> types = BuiltInPixelTypes().ToList();

        //Act + Assert
        types.Count.Should().BeGreaterThan(20);
        foreach (Type type in types)
        {
            check.MakeGenericMethod(type).Invoke(null, null);
        }
    }

    private static void RawImportWritesEveryByte<TPixel>()
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int width = 9;
        const int height = 4;
        foreach (RawPixelLayout layout in Enum.GetValues<RawPixelLayout>())
        {
            int bytesPerPixel = RawPixelBuffer.GetBytesPerPixel(layout);
            int rowBytes = (width * bytesPerPixel) + 12;
            byte[] pixels = CreateBytes(rowBytes * height, (int)layout);
            if (layout == RawPixelLayout.RgbaF32)
            {
                //Finite floats from 0 to 1, so the conversions see ordinary samples
                Span<float> samples = MemoryMarshal.Cast<byte, float>(pixels.AsSpan());
                for (int i = 0; i < samples.Length; i++)
                {
                    samples[i] = (i % 97) / 96f;
                }
            }

            foreach (PixelAlphaRepresentation alpha in Enum.GetValues<PixelAlphaRepresentation>())
            {
                var buffer = new RawPixelBuffer(pixels, width, height, rowBytes, layout, alpha);
                Configuration dirty = CreateConfiguration(new DirtyMemoryAllocator(Marker, 256), false);
                Configuration zeroed = CreateConfiguration(new DirtyMemoryAllocator(0, 256), false);

                using Image<TPixel> overDirty = Image.LoadPixelData<TPixel>(dirty, buffer);
                using Image<TPixel> overZeroed = Image.LoadPixelData<TPixel>(zeroed, buffer);

                PixelBytes(overDirty).Should().Equal(PixelBytes(overZeroed), $"{typeof(TPixel).Name} from {layout} {alpha}");
            }
        }
    }
}
