using System;
using System.Buffers;
using System.Collections.Generic;
using System.Threading;
using CodeBrix.Imaging.Memory;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//A test allocator that counts every owner it hands out and every owner that is disposed, so a test can prove that an
//operation released everything it allocated through its own Configuration (without the process-wide MemoryDiagnostics,
//which other tests running in parallel would disturb).
internal sealed class CountingMemoryAllocator : MemoryAllocator
{
    private int outstanding;

    private int total;

    private readonly Dictionary<Type, (int Total, int Outstanding)> byElementType = new();

    //Owners allocated and not yet disposed.
    public int Outstanding => Volatile.Read(ref this.outstanding);

    //Owners allocated since construction (disposed or not).
    public int TotalAllocations => Volatile.Read(ref this.total);

    //Owners of T elements allocated since construction.
    public int TotalAllocationsOf<T>()
    {
        lock (this.byElementType)
        {
            return this.byElementType.TryGetValue(typeof(T), out var counts) ? counts.Total : 0;
        }
    }

    //Owners of T elements allocated and not yet disposed.
    public int OutstandingOf<T>()
    {
        lock (this.byElementType)
        {
            return this.byElementType.TryGetValue(typeof(T), out var counts) ? counts.Outstanding : 0;
        }
    }

    //Creates a clone of the default configuration that allocates through a new counting allocator.
    public static Configuration CreateConfiguration(out CountingMemoryAllocator allocator)
    {
        allocator = new CountingMemoryAllocator();
        var configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = allocator;
        return configuration;
    }

    protected internal override int GetBufferCapacityInBytes() => 1 << 22;

    public override IMemoryOwner<T> Allocate<T>(int length, AllocationOptions options = AllocationOptions.None)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        Interlocked.Increment(ref this.outstanding);
        Interlocked.Increment(ref this.total);
        this.Track(typeof(T), 1, 1);
        return new Owner<T>(this, new T[length]);
    }

    private void Track(Type elementType, int totalChange, int outstandingChange)
    {
        lock (this.byElementType)
        {
            this.byElementType.TryGetValue(elementType, out var counts);
            this.byElementType[elementType] = (counts.Total + totalChange, counts.Outstanding + outstandingChange);
        }
    }

    private sealed class Owner<T>(CountingMemoryAllocator allocator, T[] array) : IMemoryOwner<T>
    {
        private T[] buffer = array;

        public Memory<T> Memory => this.buffer ?? throw new ObjectDisposedException(nameof(Owner<T>));

        public void Dispose()
        {
            if (Interlocked.Exchange(ref this.buffer, null) != null)
            {
                Interlocked.Decrement(ref allocator.outstanding);
                allocator.Track(typeof(T), 0, -1);
            }
        }
    }
}
