// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using CodeBrix.Imaging.IO;

namespace CodeBrix.Imaging.Formats.Pbm; //Was previously: namespace SixLabors.ImageSharp.Formats.Pbm;

/// <summary>
/// Extensions methods for <see cref="BufferedReadStream"/>.
/// </summary>
internal static class BufferedReadStreamExtensions
{
    /// <summary>
    /// Gets a value indicating whether the byte is Netpbm whitespace (blank, TAB, CR or LF).
    /// </summary>
    /// <param name="value">The byte value, or -1 for end of stream.</param>
    /// <returns><see langword="true"/> if the value is whitespace; <see langword="false"/> otherwise.</returns>
    public static bool IsPbmWhitespace(int value) => value is 0x09 or 0x0a or 0x0d or 0x20;

    /// <summary>
    /// Skip over any whitespace or any comments and signal if EOF has been reached.
    /// A comment runs from '#' through the next carriage return or line feed.
    /// On return the stream is positioned at the first byte that is neither whitespace nor part of a comment.
    /// </summary>
    /// <param name="stream">The buffered read stream.</param>
    /// <returns><see langword="false"/> if EOF has been reached while reading the stream; <see langword="true"/> otherwise.</returns>
    public static bool SkipWhitespaceAndComments(this BufferedReadStream stream)
    {
        while (true)
        {
            var val = stream.ReadByte();
            if (val < 0)
            {
                return false;
            }

            // Comments start with '#' and end at the next carriage return or new-line.
            if (val == 0x23)
            {
                do
                {
                    val = stream.ReadByte();
                    if (val < 0)
                    {
                        return false;
                    }
                }
                while (val is not 0x0a and not 0x0d);

                continue;
            }

            if (!IsPbmWhitespace(val))
            {
                stream.Seek(-1, SeekOrigin.Current);
                return true;
            }
        }
    }

    /// <summary>
    /// Read a decimal text value at the current position. The byte that ends the number is left unread.
    /// </summary>
    /// <param name="stream">The buffered read stream.</param>
    /// <param name="value">The read value, saturated at <see cref="int.MaxValue"/>.</param>
    /// <returns>
    /// <see langword="true"/> if at least one decimal digit was read; <see langword="false"/> if the stream is at EOF
    /// or the byte at the current position is not a decimal digit (that byte is left unread).
    /// </returns>
    public static bool ReadDecimal(this BufferedReadStream stream, out int value)
    {
        value = 0;
        var digits = 0;
        while (true)
        {
            var current = stream.ReadByte();
            if (current < 0)
            {
                break;
            }

            current -= 0x30;
            if ((uint)current > 9)
            {
                stream.Seek(-1, SeekOrigin.Current);
                break;
            }

            digits++;
            value = value > (int.MaxValue - 9) / 10 ? int.MaxValue : (value * 10) + current;
        }

        return digits > 0;
    }

    /// <summary>
    /// Lenient handling kept from earlier versions: if the byte at the current position is not whitespace, a comment
    /// start ('#'), a decimal digit or EOF, it is consumed and ignored. Earlier versions always consumed the byte that
    /// ended a number, so text such as "12x 5" reads as 12 then 5.
    /// </summary>
    /// <param name="stream">The buffered read stream.</param>
    public static void SkipStrayTerminator(this BufferedReadStream stream)
    {
        var val = stream.ReadByte();
        if (val < 0)
        {
            return;
        }

        if (IsPbmWhitespace(val) || val == 0x23 || (uint)(val - 0x30) <= 9)
        {
            stream.Seek(-1, SeekOrigin.Current);
        }
    }

    /// <summary>
    /// Fill the whole buffer from the stream.
    /// </summary>
    /// <param name="stream">The buffered read stream.</param>
    /// <param name="buffer">The buffer to fill.</param>
    /// <returns><see langword="true"/> if the buffer was filled; <see langword="false"/> if EOF was reached first.</returns>
    public static bool TryReadExactly(this BufferedReadStream stream, Span<byte> buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = stream.Read(buffer.Slice(total));
            if (read <= 0)
            {
                return false;
            }

            total += read;
        }

        return true;
    }
}
