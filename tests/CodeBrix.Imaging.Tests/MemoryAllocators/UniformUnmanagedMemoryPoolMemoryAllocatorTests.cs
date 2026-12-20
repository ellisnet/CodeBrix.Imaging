using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.MemoryAllocators;

//A clean allocation must be all zero on every route of the default allocator (shared array pool up to 1 MiB, one
//pool block up to 4 MiB, several pool blocks above that, unpooled memory when the pool is exhausted), also when the
//memory it hands out was filled with other data and returned to the pool just before
public class UniformUnmanagedMemoryPoolMemoryAllocatorTests
{
    private const int OneMegabyte = 1 << 20;
    private const byte Dirt = 0xA5;

    //Allocator sizes in bytes on each side of the 1 MiB and 4 MiB route boundaries
    public static TheoryData<int> SizesInBytes => new()
    {
        1024,
        OneMegabyte - 4,
        OneMegabyte,
        OneMegabyte + 4,
        2 * OneMegabyte,
        (4 * OneMegabyte) - 4,
        4 * OneMegabyte,
        (4 * OneMegabyte) + 4,
        (9 * OneMegabyte) + 12,
    };

    //A private allocator, so pooled blocks are not shared with tests running in parallel
    private static MemoryAllocator CreateAllocator(int maximumPoolSizeMegabytes)
        => MemoryAllocator.Create(new MemoryAllocatorOptions { MaximumPoolSizeMegabytes = maximumPoolSizeMegabytes });

    private static void Fill<T>(MemoryGroup<T> group, byte value)
        where T : struct
    {
        foreach (Memory<T> memory in group)
        {
            MemoryMarshal.AsBytes(memory.Span).Fill(value);
        }
    }

    private static void ShouldBeAllZero<T>(IEnumerable<Memory<T>> group)
        where T : struct
    {
        foreach (Memory<T> memory in group)
        {
            MemoryMarshal.AsBytes(memory.Span).IndexOfAnyExcept((byte)0).Should().Be(-1);
        }
    }

    [Theory]
    [MemberData(nameof(SizesInBytes))]
    public void AllocateGroup_clean_is_all_zero_after_dirty_memory_went_back_to_the_pool(int sizeInBytes)
    {
        //Arrange
        MemoryAllocator allocator = CreateAllocator(64);
        int length = sizeInBytes / 4;
        using (MemoryGroup<Rgba32> dirty = allocator.AllocateGroup<Rgba32>(length, 256))
        {
            Fill(dirty, Dirt);
        }

        //Act
        using MemoryGroup<Rgba32> clean = allocator.AllocateGroup<Rgba32>(length, 256, AllocationOptions.Clean);

        //Assert
        clean.TotalLength.Should().Be(length);
        ShouldBeAllZero(clean);
    }

    [Theory]
    [MemberData(nameof(SizesInBytes))]
    public void Allocate_clean_is_all_zero_after_dirty_memory_went_back_to_the_pool(int sizeInBytes)
    {
        //Arrange
        MemoryAllocator allocator = CreateAllocator(64);
        using (IMemoryOwner<byte> dirty = allocator.Allocate<byte>(sizeInBytes))
        {
            dirty.Memory.Span.Fill(Dirt);
        }

        //Act
        using IMemoryOwner<byte> clean = allocator.Allocate<byte>(sizeInBytes, AllocationOptions.Clean);

        //Assert
        clean.Memory.Length.Should().Be(sizeInBytes);
        ShouldBeAllZero(new[] { clean.Memory });
    }

    [Theory]
    [InlineData(2 * OneMegabyte)]
    [InlineData(4 * OneMegabyte)]
    [InlineData(9 * OneMegabyte)]
    public void AllocateGroup_clean_is_all_zero_when_the_pool_is_exhausted(int sizeInBytes)
    {
        //Arrange: the pool holds one 4 MiB block, which a dirty group keeps rented
        MemoryAllocator allocator = CreateAllocator(4);
        using MemoryGroup<byte> holder = allocator.AllocateGroup<byte>(4 * OneMegabyte, 1024);
        Fill(holder, Dirt);

        //Act
        using MemoryGroup<byte> clean = allocator.AllocateGroup<byte>(sizeInBytes, 1024, AllocationOptions.Clean);

        //Assert
        clean.TotalLength.Should().Be(sizeInBytes);
        ShouldBeAllZero(clean);
    }
}
