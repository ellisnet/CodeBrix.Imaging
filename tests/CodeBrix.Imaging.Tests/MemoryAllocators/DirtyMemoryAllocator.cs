using System;
using System.Buffers;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.Memory;

namespace CodeBrix.Imaging.Tests.MemoryAllocators;

/// <summary>
/// A test allocator that hands out memory full of a marker byte unless clean memory is asked for, the worst case a
/// pooled allocator may return. Any pixel an import does not write shows up as the marker.
/// </summary>
internal sealed class DirtyMemoryAllocator : MemoryAllocator
{
    private readonly int bufferCapacityInBytes;

    /// <summary>
    /// Initializes a new instance of the <see cref="DirtyMemoryAllocator"/> class.
    /// </summary>
    /// <param name="marker">The byte every uncleaned allocation is filled with.</param>
    /// <param name="bufferCapacityInBytes">The largest buffer in a group; small values split images into several buffers.</param>
    public DirtyMemoryAllocator(byte marker, int bufferCapacityInBytes = 1 << 24)
    {
        this.Marker = marker;
        this.bufferCapacityInBytes = bufferCapacityInBytes;
    }

    /// <summary>
    /// Gets the byte every uncleaned allocation is filled with.
    /// </summary>
    public byte Marker { get; }

    /// <summary>
    /// Gets the number of buffers allocated so far.
    /// </summary>
    public int AllocationCount { get; private set; }

    /// <inheritdoc/>
    protected internal override int GetBufferCapacityInBytes() => this.bufferCapacityInBytes;

    /// <inheritdoc/>
    public override IMemoryOwner<T> Allocate<T>(int length, AllocationOptions options = AllocationOptions.None)
    {
        this.AllocationCount++;
        var array = new T[length];
        if ((options & AllocationOptions.Clean) == 0)
        {
            MemoryMarshal.AsBytes(array.AsSpan()).Fill(this.Marker);
        }

        return new Owner<T>(array);
    }

    private sealed class Owner<T>(T[] array) : IMemoryOwner<T>
    {
        public Memory<T> Memory => array;

        public void Dispose()
        {
        }
    }
}
