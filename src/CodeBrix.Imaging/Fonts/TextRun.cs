// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Runtime.CompilerServices;
using CodeBrix.Imaging.Fonts.Unicode;

namespace CodeBrix.Imaging.Fonts;

//was previously: namespace SixLabors.Fonts;

/// <summary>
///     Represents a run of text spanning a series of graphemes within a string.
/// </summary>
public class TextRun
{
    /// <summary>
    ///     Gets or sets the inclusive start index of the first grapheme in this <see cref="TextRun" />.
    /// </summary>
    public int Start { get; set; }

    /// <summary>
    ///     Gets or sets the exclusive end index of the last grapheme in this <see cref="TextRun" />.
    /// </summary>
    public int End { get; set; }

    /// <summary>
    ///     Gets or sets the font for this run.
    /// </summary>
    public Font Font { get; set; }

    /// <summary>
    ///     Gets or sets the text attributes applied to this run.
    /// </summary>
    public TextAttributes TextAttributes { get; set; }

    /// <summary>
    ///     Gets or sets the text decorations applied to this run.
    /// </summary>
    public TextDecorations TextDecorations { get; set; }

    /// <summary>
    ///     Returns the slice of the given text representing this <see cref="TextRun" />.
    /// </summary>
    /// <param name="text">The text to slice.</param>
    /// <returns>The <see cref="ReadOnlySpan{Char}" />.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<char> Slice(ReadOnlySpan<char> text)
    {
        ValidateRange(Start, End);

        // Convert grapheme indices into char indices so we can slice
        var chars = 0;
        var count = 0;
        var start = 0;
        var length = 0;
        SpanGraphemeEnumerator graphemeEnumerator = new(text);
        while (graphemeEnumerator.MoveNext())
        {
            if (count == Start) start = chars;

            SpanCodePointEnumerator codePointEnumerator = new(graphemeEnumerator.Current);
            while (codePointEnumerator.MoveNext())
            {
                chars += codePointEnumerator.Current.Utf16SequenceLength;
                length = chars - start;
            }

            if (++count == End) break;
        }

        return text.Slice(start, length);
    }

    /// <summary>
    ///     Creates a shallow copy of this run, of the same runtime type, so layout can adjust a private copy
    ///     (its font or range) without changing the caller's run. Every property, including those of
    ///     derived run types, keeps its value.
    /// </summary>
    /// <returns>The copy.</returns>
    internal TextRun CopyForLayout()
    {
        return (TextRun)MemberwiseClone();
    }

    /// <summary>
    ///     Throws <see cref="ArgumentOutOfRangeException" /> when <see cref="Start" /> or <see cref="End" /> is
    ///     negative, or <see cref="End" /> is not after <see cref="Start" />.
    /// </summary>
    internal void Validate()
    {
        ValidateRange(Start, End);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"[TextRun: Start={Start}, End={End}, TextAttributes={TextAttributes}]";
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ValidateRange(int start, int end)
    {
        if (start < 0 || end < 0)
            throw new ArgumentOutOfRangeException($"Start '{start}' and End '{end}' must be greater or equal to zero.");

        if (end <= start) throw new ArgumentOutOfRangeException($"End '{end}' must be greater than Start '{start}'.");
    }
}