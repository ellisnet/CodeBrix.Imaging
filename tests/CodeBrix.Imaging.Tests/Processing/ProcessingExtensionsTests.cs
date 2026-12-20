using System;
using CodeBrix.Imaging.Advanced;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Processing;
using CodeBrix.Imaging.Processing.Processors;
using CodeBrix.Imaging.Processing.Processors.Filters;
using CodeBrix.Imaging.Processing.Processors.Transforms;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Processing;

//Covers Processing/Extensions/ProcessingExtensions.cs and Processing/DefaultImageProcessorContext{TPixel}.cs:
//the configuration passed to Clone is the one the result is built with, and a Clone that fails
//releases the image it was building (never the caller's source).
public class ProcessingExtensionsTests
{
    private static Image<Rgba32> CreatePattern(Configuration configuration, int width = 16, int height = 12)
    {
        var image = new Image<Rgba32>(configuration, width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                image[x, y] = new Rgba32((byte)(x * 13), (byte)(y * 17), (byte)(x + y), 255);
            }
        }

        return image;
    }

    private static Exception CaptureException(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            return ex;
        }

        return null;
    }

    // ---- 3.5: the explicit configuration reaches the clone ----

    [Fact]
    public void Clone_with_a_sandboxed_configuration_refuses_an_empty_pipeline_like_a_plain_clone()
    {
        //Arrange
        using var source = new Image<Rgba32>(640, 480);
        Configuration sandboxed = Configuration.Default.CreateSandboxed(1);
        Exception plain = CaptureException(() => source.Clone(sandboxed).Dispose());

        //Act
        Exception typedEmpty = CaptureException(() => source.Clone(sandboxed, x => { }).Dispose());
        Exception typedInvert = CaptureException(() => source.Clone(sandboxed, x => x.Invert()).Dispose());
        Exception untypedEmpty = CaptureException(() => ((Image)source).Clone(sandboxed, x => { }).Dispose());
        Exception untypedInvert = CaptureException(() => ((Image)source).Clone(sandboxed, x => x.Invert()).Dispose());
        Exception listEmpty = CaptureException(() => source.Clone(sandboxed, Array.Empty<IImageProcessor>()).Dispose());
        Exception listInvert = CaptureException(() => source.Clone(sandboxed, new InvertProcessor(1f)).Dispose());

        //Assert
        plain.Should().BeOfType<InvalidMemoryOperationException>();
        typedEmpty.Should().BeOfType<InvalidMemoryOperationException>();
        typedInvert.Should().BeOfType<InvalidMemoryOperationException>();
        untypedEmpty.Should().BeOfType<InvalidMemoryOperationException>();
        untypedInvert.Should().BeOfType<InvalidMemoryOperationException>();
        listEmpty.Should().BeOfType<InvalidMemoryOperationException>();
        listInvert.Should().BeOfType<InvalidMemoryOperationException>();
    }

    [Fact]
    public void Clone_typed_results_carry_the_explicit_configuration()
    {
        //Arrange
        using var source = CreatePattern(Configuration.Default);
        Configuration configuration = Configuration.Default.Clone();

        //Act
        using Image<Rgba32> empty = source.Clone(configuration, x => { });
        using Image<Rgba32> inverted = source.Clone(configuration, x => x.Invert());
        using Image<Rgba32> resized = source.Clone(configuration, x => x.Resize(4, 3));
        using Image<Rgba32> resizedThenInverted = source.Clone(configuration, x => x.Resize(4, 3).Invert());

        //Assert
        empty.GetConfiguration().Should().BeSameAs(configuration);
        inverted.GetConfiguration().Should().BeSameAs(configuration);
        resized.GetConfiguration().Should().BeSameAs(configuration);
        resizedThenInverted.GetConfiguration().Should().BeSameAs(configuration);
        empty[5, 4].Should().Be(source[5, 4]);
    }

    [Fact]
    public void Clone_untyped_results_carry_the_explicit_configuration()
    {
        //Arrange
        using Image source = CreatePattern(Configuration.Default);
        Configuration configuration = Configuration.Default.Clone();

        //Act
        using Image empty = source.Clone(configuration, x => { });
        using Image inverted = source.Clone(configuration, x => x.Invert());
        using Image resized = source.Clone(configuration, x => x.Resize(4, 3));

        //Assert
        empty.GetConfiguration().Should().BeSameAs(configuration);
        inverted.GetConfiguration().Should().BeSameAs(configuration);
        resized.GetConfiguration().Should().BeSameAs(configuration);
    }

    [Fact]
    public void Clone_processor_list_results_carry_the_explicit_configuration()
    {
        //Arrange
        using var source = CreatePattern(Configuration.Default);
        Configuration configuration = Configuration.Default.Clone();
        var resize = new ResizeProcessor(new ResizeOptions { Size = new Size(4, 3) }, source.Size());

        //Act
        using Image<Rgba32> empty = source.Clone(configuration, Array.Empty<IImageProcessor>());
        using Image<Rgba32> inverted = source.Clone(configuration, new InvertProcessor(1f));
        using Image<Rgba32> resized = source.Clone(configuration, resize);

        //Assert
        empty.GetConfiguration().Should().BeSameAs(configuration);
        inverted.GetConfiguration().Should().BeSameAs(configuration);
        resized.GetConfiguration().Should().BeSameAs(configuration);
    }

    [Fact]
    public void Clone_allocates_the_result_from_the_explicit_configuration_allocator()
    {
        //Arrange
        using var source = CreatePattern(Configuration.Default);
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);

        //Act
        Image<Rgba32> inverted = source.Clone(configuration, x => x.Invert());
        int whileAlive = allocator.Outstanding;
        inverted.Dispose();

        //Assert
        whileAlive.Should().BeGreaterThan(0);
        allocator.Outstanding.Should().Be(0);
    }

    [Fact]
    public void Mutate_still_processes_the_source_in_place()
    {
        //Arrange
        using var source = CreatePattern(Configuration.Default);
        Configuration configuration = Configuration.Default.Clone();
        Rgba32 before = source[5, 4];

        //Act
        source.Mutate(configuration, x => x.Invert());
        Rgba32 inverted = source[5, 4];
        source.Mutate(configuration, x => x.Resize(4, 3));

        //Assert
        inverted.Should().Be(new Rgba32((byte)(255 - before.R), (byte)(255 - before.G), (byte)(255 - before.B), before.A));
        source.Width.Should().Be(4);
        source.Height.Should().Be(3);
        source.GetConfiguration().Should().BeSameAs(Configuration.Default);
    }

    // ---- 3.6: a failing Clone releases what it allocated ----

    [Fact]
    public void Clone_typed_whose_callback_throws_after_processing_releases_the_clone()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreatePattern(configuration);
        Rgba32 sourcePixel = source[5, 4];
        int baseline = allocator.Outstanding;

        //Act
        Action invertThenThrow = () => source.Clone(configuration, x =>
        {
            x.Invert();
            throw new InvalidOperationException("callback failed");
        });
        Action resizeThenThrow = () => source.Clone(configuration, x =>
        {
            x.Resize(4, 3).Invert();
            throw new InvalidOperationException("callback failed");
        });

        //Assert
        invertThenThrow.Should().Throw<InvalidOperationException>();
        resizeThenThrow.Should().Throw<InvalidOperationException>();
        allocator.Outstanding.Should().Be(baseline);
        source[5, 4].Should().Be(sourcePixel);
    }

    [Fact]
    public void Clone_untyped_whose_callback_throws_after_processing_releases_the_clone()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreatePattern(configuration);
        Rgba32 sourcePixel = source[5, 4];
        int baseline = allocator.Outstanding;

        //Act
        Action act = () => ((Image)source).Clone(configuration, x =>
        {
            x.Invert();
            throw new InvalidOperationException("callback failed");
        });

        //Assert
        act.Should().Throw<InvalidOperationException>();
        allocator.Outstanding.Should().Be(baseline);
        source[5, 4].Should().Be(sourcePixel);
    }

    [Fact]
    public void Clone_whose_callback_throws_before_processing_allocates_nothing_during_cleanup()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreatePattern(configuration);
        int allocationsBefore = allocator.TotalAllocations;

        //Act
        Action act = () => source.Clone(configuration, x => throw new InvalidOperationException("callback failed"));

        //Assert
        act.Should().Throw<InvalidOperationException>();
        allocator.TotalAllocations.Should().Be(allocationsBefore);
    }

    [Fact]
    public void Clone_processor_list_with_a_failing_processor_releases_the_clone()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreatePattern(configuration);
        Rgba32 sourcePixel = source[5, 4];
        int baseline = allocator.Outstanding;

        //Act
        Action act = () => source.Clone(configuration, new InvertProcessor(1f), new ThrowingProcessor());

        //Assert
        act.Should().Throw<InvalidOperationException>();
        allocator.Outstanding.Should().Be(baseline);
        source[5, 4].Should().Be(sourcePixel);
    }

    [Fact]
    public void Mutate_whose_callback_throws_leaves_the_source_alive()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreatePattern(configuration);
        int baseline = allocator.Outstanding;

        //Act
        Action act = () => source.Mutate(configuration, x =>
        {
            x.Invert();
            throw new InvalidOperationException("callback failed");
        });

        //Assert
        act.Should().Throw<InvalidOperationException>();
        allocator.Outstanding.Should().Be(baseline);
        Rgba32 readable = source[5, 4];
        readable.A.Should().Be(255);
    }

    //A processor whose pixel-specific form cannot be created.
    private sealed class ThrowingProcessor : IImageProcessor
    {
        public IImageProcessor<TPixel> CreatePixelSpecificProcessor<TPixel>(Configuration configuration, Image<TPixel> source, Rectangle sourceRectangle)
            where TPixel : unmanaged, IPixel<TPixel>
            => throw new InvalidOperationException("processor failed");
    }
}
