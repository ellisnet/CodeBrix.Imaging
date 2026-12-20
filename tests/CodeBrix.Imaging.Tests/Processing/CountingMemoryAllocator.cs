using System;
using System.Buffers;
using System.Threading;
using CodeBrix.Imaging.Memory;

namespace CodeBrix.Imaging.Tests.Processing;

//A test allocator that counts the buffers it hands out and the ones still undisposed.
//Each test builds its own instance (inside a cloned Configuration), so tests running in parallel
//cannot disturb the counts the way the process-wide MemoryDiagnostics would.
internal sealed class CountingMemoryAllocator : MemoryAllocator
{
    private readonly MemoryAllocator inner = new SimpleGcMemoryAllocator();
    private int outstanding;
    private int totalAllocations;

    public int Outstanding => Volatile.Read(ref this.outstanding);

    public int TotalAllocations => Volatile.Read(ref this.totalAllocations);

    public static Configuration CreateConfiguration(out CountingMemoryAllocator allocator)
    {
        allocator = new CountingMemoryAllocator();
        Configuration configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = allocator;
        return configuration;
    }

    protected internal override int GetBufferCapacityInBytes() => int.MaxValue;

    public override IMemoryOwner<T> Allocate<T>(int length, AllocationOptions options = AllocationOptions.None)
    {
        IMemoryOwner<T> buffer = this.inner.Allocate<T>(length, options);
        Interlocked.Increment(ref this.totalAllocations);
        Interlocked.Increment(ref this.outstanding);
        return new CountedOwner<T>(this, buffer);
    }

    private sealed class CountedOwner<T> : IMemoryOwner<T>
    {
        private readonly CountingMemoryAllocator allocator;
        private IMemoryOwner<T> buffer;

        public CountedOwner(CountingMemoryAllocator allocator, IMemoryOwner<T> buffer)
        {
            this.allocator = allocator;
            this.buffer = buffer;
        }

        public Memory<T> Memory
        {
            get
            {
                ObjectDisposedException.ThrowIf(this.buffer is null, this);
                return this.buffer.Memory;
            }
        }

        public void Dispose()
        {
            IMemoryOwner<T> owned = Interlocked.Exchange(ref this.buffer, null);
            if (owned is null)
            {
                return;
            }

            owned.Dispose();
            Interlocked.Decrement(ref this.allocator.outstanding);
        }
    }
}
