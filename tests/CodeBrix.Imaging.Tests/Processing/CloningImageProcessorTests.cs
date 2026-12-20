using System;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Processing;
using CodeBrix.Imaging.Processing.Processors;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Processing;

//Covers Processing/Processors/CloningImageProcessor{TPixel}.cs: a target image allocated by
//CloneAndExecute is released when processing fails before the caller receives it.
public class CloningImageProcessorTests
{
    private static Image<Rgba32> CreateMultiFrame(Configuration configuration)
    {
        var image = new Image<Rgba32>(configuration, 10, 8, new Rgba32(10, 20, 30, 255));
        image.Frames.CreateFrame(new Rgba32(40, 50, 60, 255));
        image.Frames.CreateFrame(new Rgba32(70, 80, 90, 255));
        return image;
    }

    [Theory]
    [InlineData(FailurePoint.BeforeImageApply)]
    [InlineData(FailurePoint.OnFrameApply)]
    [InlineData(FailurePoint.AfterImageApply)]
    public void CloneAndExecute_releases_the_target_when_processing_fails(FailurePoint failurePoint)
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreateMultiFrame(configuration);
        int baseline = allocator.Outstanding;
        ICloningImageProcessor<Rgba32> processor =
            new FailingCloningProcessor(failurePoint).CreatePixelSpecificCloningProcessor(configuration, source, source.Bounds());

        //Act
        Action act = () => processor.CloneAndExecute();

        //Assert
        act.Should().Throw<InvalidOperationException>();
        allocator.Outstanding.Should().Be(baseline);
        source.Frames[1][2, 3].Should().Be(new Rgba32(40, 50, 60, 255));
    }

    [Theory]
    [InlineData(FailurePoint.BeforeImageApply)]
    [InlineData(FailurePoint.OnFrameApply)]
    [InlineData(FailurePoint.AfterImageApply)]
    public void Clone_with_a_failing_cloning_processor_releases_the_target(FailurePoint failurePoint)
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreateMultiFrame(configuration);
        int baseline = allocator.Outstanding;

        //Act
        Action act = () => source.Clone(configuration, x => x.ApplyProcessor(new FailingCloningProcessor(failurePoint)));

        //Assert
        act.Should().Throw<InvalidOperationException>();
        allocator.Outstanding.Should().Be(baseline);
    }

    [Theory]
    [InlineData(FailurePoint.BeforeImageApply)]
    [InlineData(FailurePoint.OnFrameApply)]
    [InlineData(FailurePoint.AfterImageApply)]
    public void Mutate_with_a_failing_cloning_processor_releases_the_target_and_keeps_the_source(FailurePoint failurePoint)
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreateMultiFrame(configuration);
        int baseline = allocator.Outstanding;

        //Act
        Action act = () => source.Mutate(configuration, x => x.ApplyProcessor(new FailingCloningProcessor(failurePoint)));

        //Assert
        act.Should().Throw<InvalidOperationException>();
        allocator.Outstanding.Should().Be(baseline);
        source.Width.Should().Be(10);
        source.Frames.Count.Should().Be(3);
        source.Frames[2][1, 1].Should().Be(new Rgba32(70, 80, 90, 255));
    }

    [Fact]
    public void CloneAndExecute_returns_a_target_the_caller_owns_when_processing_succeeds()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var source = CreateMultiFrame(configuration);
        int baseline = allocator.Outstanding;
        ICloningImageProcessor<Rgba32> processor =
            new FailingCloningProcessor(FailurePoint.None).CreatePixelSpecificCloningProcessor(configuration, source, source.Bounds());

        //Act
        Image<Rgba32> target = processor.CloneAndExecute();
        int whileAlive = allocator.Outstanding;
        target.Dispose();

        //Assert
        whileAlive.Should().BeGreaterThan(baseline);
        allocator.Outstanding.Should().Be(baseline);
    }

    public enum FailurePoint
    {
        None,
        BeforeImageApply,
        OnFrameApply,
        AfterImageApply
    }

    private sealed class FailingCloningProcessor : ICloningImageProcessor
    {
        private readonly FailurePoint failurePoint;

        public FailingCloningProcessor(FailurePoint failurePoint) => this.failurePoint = failurePoint;

        public ICloningImageProcessor<TPixel> CreatePixelSpecificCloningProcessor<TPixel>(Configuration configuration, Image<TPixel> source, Rectangle sourceRectangle)
            where TPixel : unmanaged, IPixel<TPixel>
            => new Processor<TPixel>(this.failurePoint, configuration, source, sourceRectangle);

        public IImageProcessor<TPixel> CreatePixelSpecificProcessor<TPixel>(Configuration configuration, Image<TPixel> source, Rectangle sourceRectangle)
            where TPixel : unmanaged, IPixel<TPixel>
            => this.CreatePixelSpecificCloningProcessor(configuration, source, sourceRectangle);

        private sealed class Processor<TPixel> : CloningImageProcessor<TPixel>
            where TPixel : unmanaged, IPixel<TPixel>
        {
            private readonly FailurePoint failurePoint;
            private int framesApplied;

            public Processor(FailurePoint failurePoint, Configuration configuration, Image<TPixel> source, Rectangle sourceRectangle)
                : base(configuration, source, sourceRectangle)
                => this.failurePoint = failurePoint;

            protected override Size GetDestinationSize() => new(6, 5);

            protected override void BeforeImageApply(Image<TPixel> destination)
            {
                if (this.failurePoint == FailurePoint.BeforeImageApply)
                {
                    throw new InvalidOperationException("BeforeImageApply failed");
                }
            }

            protected override void OnFrameApply(ImageFrame<TPixel> source, ImageFrame<TPixel> destination)
            {
                //Fail on the second frame, after the first one has been written
                if (this.failurePoint == FailurePoint.OnFrameApply && ++this.framesApplied == 2)
                {
                    throw new InvalidOperationException("OnFrameApply failed");
                }
            }

            protected override void AfterImageApply(Image<TPixel> destination)
            {
                if (this.failurePoint == FailurePoint.AfterImageApply)
                {
                    throw new InvalidOperationException("AfterImageApply failed");
                }
            }
        }
    }
}
