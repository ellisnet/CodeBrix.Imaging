using System;
using System.IO;
using CodeBrix.Imaging.IO;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.IO;

//Covers IO/BufferedReadStream.cs: positions beyond 2 GiB stay exact, and SeekOrigin.End follows the
//Stream convention (the new position is Length + offset).
public class BufferedReadStreamTests
{
    //Comfortably past int.MaxValue, so any narrowing to int shows up.
    private const long LargeLength = (5L * 1024 * 1024 * 1024) + 12345;

    private static byte ExpectedByte(long position) => (byte)((position * 7) ^ (position >> 13));

    [Fact]
    public void Constructor_keeps_a_starting_position_beyond_2_GiB()
    {
        //Arrange
        long start = 3L * 1024 * 1024 * 1024;
        using var sparse = new SparseStream(LargeLength) { Position = start };

        //Act
        using var buffered = new BufferedReadStream(Configuration.Default, sparse);
        int first = buffered.ReadByte();

        //Assert
        first.Should().Be(ExpectedByte(start));
        buffered.Position.Should().Be(start + 1);
    }

    [Fact]
    public void Read_and_ReadByte_return_the_bytes_at_positions_beyond_2_GiB()
    {
        //Arrange
        long position = (long)int.MaxValue + 1000;
        using var sparse = new SparseStream(LargeLength);
        using var buffered = new BufferedReadStream(Configuration.Default, sparse);
        var block = new byte[64];

        //Act
        buffered.Position = position;
        int read = buffered.Read(block, 0, block.Length);
        int next = buffered.ReadByte();

        //Assert
        read.Should().Be(block.Length);
        for (int i = 0; i < block.Length; i++)
        {
            block[i].Should().Be(ExpectedByte(position + i));
        }

        next.Should().Be(ExpectedByte(position + block.Length));
        buffered.Position.Should().Be(position + block.Length + 1);
    }

    [Fact]
    public void Seek_from_the_end_uses_length_plus_offset()
    {
        //Arrange
        using var sparse = new SparseStream(LargeLength);
        using var buffered = new BufferedReadStream(Configuration.Default, sparse);

        //Act
        long seekResult = buffered.Seek(-10, SeekOrigin.End);
        int value = buffered.ReadByte();
        long endResult = buffered.Seek(0, SeekOrigin.End);
        int atEnd = buffered.ReadByte();

        //Assert
        seekResult.Should().Be(LargeLength - 10);
        value.Should().Be(ExpectedByte(LargeLength - 10));
        endResult.Should().Be(LargeLength);
        atEnd.Should().Be(-1);
    }

    [Fact]
    public void Seek_from_the_end_matches_a_memory_stream_for_a_small_stream()
    {
        //Arrange
        byte[] data = new byte[100];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = (byte)i;
        }

        using var reference = new MemoryStream(data);
        using var buffered = new BufferedReadStream(Configuration.Default, new MemoryStream(data));

        //Act
        long expected = reference.Seek(-30, SeekOrigin.End);
        long actual = buffered.Seek(-30, SeekOrigin.End);

        //Assert
        actual.Should().Be(expected);
        buffered.ReadByte().Should().Be(reference.ReadByte());
    }

    [Fact]
    public void Seek_with_an_overflowing_offset_throws_instead_of_wrapping()
    {
        //Arrange
        using var sparse = new SparseStream(LargeLength);
        using var buffered = new BufferedReadStream(Configuration.Default, sparse);

        //Act
        Action fromEnd = () => buffered.Seek(long.MaxValue, SeekOrigin.End);
        Action fromCurrent = () =>
        {
            buffered.Position = 10;
            buffered.Seek(long.MaxValue, SeekOrigin.Current);
        };

        //Assert
        fromEnd.Should().Throw<OverflowException>();
        fromCurrent.Should().Throw<OverflowException>();
    }

    [Fact]
    public void Dispose_leaves_the_base_stream_at_the_reader_position_beyond_2_GiB()
    {
        //Arrange
        long position = (4L * 1024 * 1024 * 1024) + 77;
        using var sparse = new SparseStream(LargeLength);
        var buffered = new BufferedReadStream(Configuration.Default, sparse);

        //Act
        buffered.Position = position;
        buffered.ReadByte();
        buffered.Dispose();

        //Assert
        sparse.Position.Should().Be(position + 1);
    }

    //A seekable read-only stream with a huge logical length that serves synthetic bytes, never allocating its content.
    private sealed class SparseStream : Stream
    {
        private readonly long length;
        private long position;

        public SparseStream(long length) => this.length = length;

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => this.length;

        public override long Position
        {
            get => this.position;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                this.position = value;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => this.Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            long available = Math.Max(0, this.length - this.position);
            int n = (int)Math.Min(available, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                buffer[i] = ExpectedByte(this.position + i);
            }

            this.position += n;
            return n;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            this.Position = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => checked(this.position + offset),
                _ => checked(this.length + offset)
            };
            return this.position;
        }

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
