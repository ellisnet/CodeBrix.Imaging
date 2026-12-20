using System;
using System.IO;

namespace CodeBrix.Imaging.Formats.Tiff.Utils;

/// <summary>
/// A seekable view of another stream whose logical position zero is a fixed position (the origin) of the
/// wrapped stream. TIFF offsets (directory, out-of-line tag value and strip offsets) are relative to the start
/// of the TIFF header, so a TIFF that starts part-way into a caller's stream is read and written through this
/// window, which makes every absolute TIFF offset land at the right place in the wrapped stream.
/// </summary>
/// <remarks>
/// The window does not own the wrapped stream: disposing the window leaves the wrapped stream open.
/// </remarks>
internal sealed class TiffStreamWindow : Stream
{
    private readonly Stream inner;

    private readonly long origin;

    /// <summary>
    /// Initializes a new instance of the <see cref="TiffStreamWindow"/> class.
    /// </summary>
    /// <param name="inner">The seekable stream to view.</param>
    /// <param name="origin">The position in <paramref name="inner"/> that becomes logical position zero.</param>
    public TiffStreamWindow(Stream inner, long origin)
    {
        Guard.NotNull(inner, nameof(inner));
        Guard.IsTrue(inner.CanSeek, nameof(inner), "Stream must be seekable.");
        Guard.MustBeGreaterThanOrEqualTo(origin, 0, nameof(origin));

        this.inner = inner;
        this.origin = origin;
    }

    /// <summary>
    /// Creates a window at the current position of <paramref name="stream"/> when that position is not zero,
    /// otherwise returns <see langword="null"/> (the stream can then be used as it is).
    /// </summary>
    /// <param name="stream">The stream positioned at the first byte of the TIFF header.</param>
    /// <returns>The window, or <see langword="null"/> when no window is needed.</returns>
    public static TiffStreamWindow CreateIfOffset(Stream stream)
    {
        if (!stream.CanSeek)
        {
            return null;
        }

        var position = stream.Position;
        return position == 0 ? null : new TiffStreamWindow(stream, position);
    }

    /// <inheritdoc/>
    public override bool CanRead => this.inner.CanRead;

    /// <inheritdoc/>
    public override bool CanSeek => true;

    /// <inheritdoc/>
    public override bool CanWrite => this.inner.CanWrite;

    /// <inheritdoc/>
    public override long Length => Math.Max(0, this.inner.Length - this.origin);

    /// <inheritdoc/>
    public override long Position
    {
        get => this.inner.Position - this.origin;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "The position must not be negative.");
            }

            this.inner.Position = checked(value + this.origin);
        }
    }

    /// <inheritdoc/>
    public override void Flush() => this.inner.Flush();

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => this.inner.Read(buffer, offset, count);

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer) => this.inner.Read(buffer);

    /// <inheritdoc/>
    public override int ReadByte() => this.inner.ReadByte();

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(this.Position + offset),
            SeekOrigin.End => checked(this.Length + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin)),
        };

        this.Position = target;
        return target;
    }

    /// <inheritdoc/>
    public override void SetLength(long value) => this.inner.SetLength(checked(value + this.origin));

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => this.inner.Write(buffer, offset, count);

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<byte> buffer) => this.inner.Write(buffer);

    /// <inheritdoc/>
    public override void WriteByte(byte value) => this.inner.WriteByte(value);
}
