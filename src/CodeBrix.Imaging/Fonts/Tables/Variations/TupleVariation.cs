using System;
using System.Numerics;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// The shared pieces of the OpenType tuple-variation formats: region/tuple scalars, packed point numbers,
/// packed deltas, and the interpolation of untouched points (IUP).
/// https://learn.microsoft.com/en-us/typography/opentype/spec/otvarcommonformats
/// </summary>
internal static class TupleVariation
{
    private const byte PointsAreWords = 0x80;
    private const byte PointRunCountMask = 0x7F;
    private const byte DeltasAreZero = 0x80;
    private const byte DeltasAreWords = 0x40;
    private const byte DeltaRunCountMask = 0x3F;

    /// <summary>
    /// The scalar one axis contributes to a region or tuple. A peak of zero, or an invalid
    /// (start &gt; peak, peak &gt; end, or zero-straddling) region, makes the axis neutral (1).
    /// </summary>
    public static float AxisScalar(float start, float peak, float end, float coordinate)
    {
        if (peak == 0 || coordinate == peak) return 1F;
        if (start > peak || peak > end) return 1F;
        if (start < 0 && end > 0) return 1F;
        if (coordinate <= start || coordinate >= end) return 0F;

        return coordinate < peak
            ? (coordinate - start) / (peak - start)
            : (end - coordinate) / (end - peak);
    }

    /// <summary>
    /// The scalar of a whole tuple. With no intermediate region the implicit region runs from zero to the peak.
    /// </summary>
    public static float TupleScalar(float[] peak, float[] start, float[] end, float[] coordinates)
    {
        var scalar = 1F;
        for (var a = 0; a < peak.Length; a++)
        {
            var p = peak[a];
            if (p == 0) continue;

            var c = a < coordinates.Length ? coordinates[a] : 0F;
            float s;
            float e;
            if (start is null)
            {
                s = MathF.Min(p, 0);
                e = MathF.Max(p, 0);
            }
            else
            {
                s = start[a];
                e = end[a];
            }

            scalar *= AxisScalar(s, p, e, c);
            if (scalar == 0) return 0F;
        }

        return scalar;
    }

    /// <summary>
    /// Decodes packed point numbers. Returns null for "all points" (a count of zero).
    /// </summary>
    public static ushort[] DecodePointNumbers(byte[] data, ref int offset)
    {
        int count = VariationData.ReadUInt8(data, offset++);
        if (count == 0) return null;

        if ((count & 0x80) != 0)
        {
            count = ((count & 0x7F) << 8) | VariationData.ReadUInt8(data, offset++);
            if (count == 0) return null;
        }

        var points = new ushort[count];
        var read = 0;
        var last = 0;
        while (read < count)
        {
            var control = VariationData.ReadUInt8(data, offset++);
            var runCount = (control & PointRunCountMask) + 1;
            var words = (control & PointsAreWords) != 0;
            for (var i = 0; i < runCount && read < count; i++)
            {
                int value;
                if (words)
                {
                    value = VariationData.ReadUInt16(data, offset);
                    offset += 2;
                }
                else
                {
                    value = VariationData.ReadUInt8(data, offset++);
                }

                last += value;
                points[read++] = (ushort)last;
            }
        }

        return points;
    }

    /// <summary>Decodes <paramref name="count"/> packed deltas.</summary>
    public static int[] DecodeDeltas(byte[] data, ref int offset, int count)
    {
        var deltas = new int[count];
        var read = 0;
        while (read < count)
        {
            var control = VariationData.ReadUInt8(data, offset++);
            var runCount = (control & DeltaRunCountMask) + 1;
            var kind = control & (DeltasAreZero | DeltasAreWords);
            for (var i = 0; i < runCount && read < count; i++)
            {
                switch (kind)
                {
                    case DeltasAreZero:
                        deltas[read++] = 0;
                        break;
                    case DeltasAreWords:
                        deltas[read++] = VariationData.ReadInt16(data, offset);
                        offset += 2;
                        break;
                    case DeltasAreZero | DeltasAreWords:
                        // DELTAS_ARE_LONGS (both flags), 32-bit deltas.
                        deltas[read++] = VariationData.ReadInt32(data, offset);
                        offset += 4;
                        break;
                    default:
                        deltas[read++] = VariationData.ReadInt8(data, offset++);
                        break;
                }
            }
        }

        return deltas;
    }

    /// <summary>
    /// Infers the deltas of the points a tuple did not reference, contour by contour, from the nearest referenced
    /// points before and after them (the IUP rule of the 'gvar' specification). Points outside every contour
    /// (phantom points) keep a zero delta.
    /// </summary>
    /// <param name="original">The glyph's original point positions (contour points first).</param>
    /// <param name="endPoints">The last point index of each contour.</param>
    /// <param name="deltas">The deltas; touched entries are set on entry, untouched ones are filled in.</param>
    /// <param name="touched">Which entries of <paramref name="deltas"/> were referenced by the tuple.</param>
    public static void InterpolateUntouched(ReadOnlySpan<Vector2> original, ReadOnlySpan<ushort> endPoints,
        Span<Vector2> deltas, ReadOnlySpan<bool> touched)
    {
        var start = 0;
        for (var c = 0; c < endPoints.Length; c++)
        {
            int end = endPoints[c];
            if (end < start || end >= original.Length) break;

            InterpolateContour(original, deltas, touched, start, end);
            start = end + 1;
        }
    }

    private static void InterpolateContour(ReadOnlySpan<Vector2> original, Span<Vector2> deltas,
        ReadOnlySpan<bool> touched, int start, int end)
    {
        var firstTouched = -1;
        var touchedCount = 0;
        for (var i = start; i <= end; i++)
        {
            if (!touched[i]) continue;

            if (firstTouched < 0) firstTouched = i;
            touchedCount++;
        }

        if (touchedCount == 0 || touchedCount == end - start + 1) return;

        if (touchedCount == 1)
        {
            var d = deltas[firstTouched];
            for (var i = start; i <= end; i++)
                if (i != firstTouched) deltas[i] = d;

            return;
        }

        // Walk the contour from each touched point to the next touched point (cyclically) and fill the gap.
        var current = firstTouched;
        do
        {
            var next = current;
            do
            {
                next = next == end ? start : next + 1;
            }
            while (!touched[next]);

            var i = current == end ? start : current + 1;
            while (i != next)
            {
                deltas[i] = new Vector2(
                    InterpolateAxis(original[i].X, original[current].X, original[next].X, deltas[current].X, deltas[next].X),
                    InterpolateAxis(original[i].Y, original[current].Y, original[next].Y, deltas[current].Y, deltas[next].Y));
                i = i == end ? start : i + 1;
            }

            current = next;
        }
        while (current != firstTouched);
    }

    /// <summary>
    /// One coordinate of the IUP rule: between the two reference coordinates the delta is interpolated
    /// linearly; outside them it takes the delta of the nearer reference; equal references with different
    /// deltas give zero.
    /// </summary>
    public static float InterpolateAxis(float value, float ref1, float ref2, float delta1, float delta2)
    {
        if (ref1 == ref2) return delta1 == delta2 ? delta1 : 0F;

        if (ref1 > ref2)
        {
            (ref1, ref2) = (ref2, ref1);
            (delta1, delta2) = (delta2, delta1);
        }

        if (value <= ref1) return delta1;
        if (value >= ref2) return delta2;

        return delta1 + (value - ref1) * (delta2 - delta1) / (ref2 - ref1);
    }
}
