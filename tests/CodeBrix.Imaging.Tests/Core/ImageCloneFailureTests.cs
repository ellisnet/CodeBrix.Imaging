using System;
using System.Buffers;
using System.Threading;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Core;

//Image.Clone and Image.CloneAs must release every frame they already cloned when a later frame cannot be cloned
//(for example when the allocator refuses memory for frame 2 of 3), and must never dispose the source image
public class ImageCloneFailureTests
{
    private const int FrameCount = 3;

    private static Image<Rgba32> CreateSource()
    {
        var image = new Image<Rgba32>(8, 6, new Rgba32(10, 20, 30, 255));
        for (int i = 1; i < FrameCount; i++)
        {
            using var frame = new Image<Rgba32>(8, 6, new Rgba32((byte)(40 * i), 50, 60, 255));
            image.Frames.AddFrame(frame.Frames.RootFrame);
        }

        return image;
    }

    private static Configuration CreateConfiguration(FailingAllocator allocator)
    {
        Configuration configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = allocator;
        configuration.PreferContiguousImageBuffers = false;
        return configuration;
    }

    //Fails the Nth allocation and every allocation after it, and counts buffers handed out but not yet disposed
    private sealed class FailingAllocator : MemoryAllocator
    {
        private readonly int failingAllocation;
        private int allocations;
        private int outstanding;

        public FailingAllocator(int failingAllocation) => this.failingAllocation = failingAllocation;

        public int Outstanding => Volatile.Read(ref this.outstanding);

        protected internal override int GetBufferCapacityInBytes() => 1 << 20;

        public override IMemoryOwner<T> Allocate<T>(int length, AllocationOptions options = AllocationOptions.None)
        {
            if (Interlocked.Increment(ref this.allocations) >= this.failingAllocation)
            {
                throw new InvalidMemoryOperationException($"Allocation {this.failingAllocation} refused by the test.");
            }

            Interlocked.Increment(ref this.outstanding);
            return new Owner<T>(new T[length], this);
        }

        private sealed class Owner<T>(T[] array, FailingAllocator allocator) : IMemoryOwner<T>
        {
            private int disposed;

            public Memory<T> Memory => array;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref this.disposed, 1) == 0)
                {
                    Interlocked.Decrement(ref allocator.outstanding);
                }
            }
        }
    }

    [Fact]
    public void Clone_releases_the_frames_it_already_cloned_when_a_later_frame_fails()
    {
        using Image<Rgba32> source = CreateSource();
        for (int failing = 2; failing <= FrameCount; failing++)
        {
            //Arrange
            var allocator = new FailingAllocator(failing);
            Configuration configuration = CreateConfiguration(allocator);

            //Act
            Action clone = () => source.Clone(configuration);

            //Assert
            clone.Should().Throw<InvalidMemoryOperationException>();
            allocator.Outstanding.Should().Be(0, $"allocation {failing} failed");
            source[0, 0].Should().Be(new Rgba32(10, 20, 30, 255));
            source.Frames[FrameCount - 1][7, 5].Should().Be(new Rgba32((byte)(40 * (FrameCount - 1)), 50, 60, 255));
        }
    }

    [Fact]
    public void CloneAs_releases_the_frames_it_already_converted_when_a_later_frame_fails()
    {
        using Image<Rgba32> source = CreateSource();
        for (int failing = 2; failing <= FrameCount; failing++)
        {
            //Arrange
            var allocator = new FailingAllocator(failing);
            Configuration configuration = CreateConfiguration(allocator);

            //Act
            Action cloneAs = () => source.CloneAs<Rgba64>(configuration);
            Action cloneAsSame = () => source.CloneAs<Rgba32>(configuration);

            //Assert
            cloneAs.Should().Throw<InvalidMemoryOperationException>();
            allocator.Outstanding.Should().Be(0, $"allocation {failing} failed");
            var sameTypeAllocator = new FailingAllocator(failing);
            configuration.MemoryAllocator = sameTypeAllocator;
            cloneAsSame.Should().Throw<InvalidMemoryOperationException>();
            sameTypeAllocator.Outstanding.Should().Be(0, $"allocation {failing} failed");
            source[0, 0].Should().Be(new Rgba32(10, 20, 30, 255));
        }
    }

    [Fact]
    public void Clone_and_CloneAs_hold_exactly_their_frames_when_nothing_fails()
    {
        //Arrange
        using Image<Rgba32> source = CreateSource();
        var allocator = new FailingAllocator(int.MaxValue);
        Configuration configuration = CreateConfiguration(allocator);

        //Act
        Image<Rgba32> clone = source.Clone(configuration);
        Image<Rgba64> converted = source.CloneAs<Rgba64>(configuration);

        //Assert
        allocator.Outstanding.Should().Be(2 * FrameCount);
        clone.Frames.Count.Should().Be(FrameCount);
        converted.Frames.Count.Should().Be(FrameCount);
        clone.Dispose();
        converted.Dispose();
        allocator.Outstanding.Should().Be(0);
    }
}
