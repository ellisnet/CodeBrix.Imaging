namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// The 'avar' (axis variations) table: per-axis piecewise-linear maps applied to normalized coordinates.
/// Only the version 1 segment maps are applied; the extra mapping that version 2 appends is not read.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/avar
/// </summary>
internal sealed class AVarTable
{
    internal const string TableName = "avar";

    private readonly float[][] fromCoordinates;
    private readonly float[][] toCoordinates;

    internal AVarTable(float[][] fromCoordinates, float[][] toCoordinates)
    {
        this.fromCoordinates = fromCoordinates;
        this.toCoordinates = toCoordinates;
    }

    public int AxisCount => fromCoordinates.Length;

    public static AVarTable Load(byte[] data)
    {
        // uint16 majorVersion, uint16 minorVersion, uint16 reserved, uint16 axisCount, SegmentMaps[axisCount]
        var majorVersion = VariationData.ReadUInt16(data, 0);
        if (majorVersion is not 1 and not 2)
            throw new InvalidFontFileException($"Unsupported avar table version {majorVersion}.");

        int axisCount = VariationData.ReadUInt16(data, 6);
        var from = new float[axisCount][];
        var to = new float[axisCount][];
        var at = 8;
        for (var i = 0; i < axisCount; i++)
        {
            // uint16 positionMapCount, AxisValueMap[positionMapCount] { F2DOT14 fromCoordinate, F2DOT14 toCoordinate }
            int count = VariationData.ReadUInt16(data, at);
            at += 2;
            from[i] = new float[count];
            to[i] = new float[count];
            for (var j = 0; j < count; j++)
            {
                from[i][j] = VariationData.ReadF2Dot14(data, at);
                to[i][j] = VariationData.ReadF2Dot14(data, at + 2);
                at += 4;
            }
        }

        return new AVarTable(from, to);
    }

    /// <summary>Maps one normalized coordinate on the given axis through that axis's segment map.</summary>
    public float Map(int axisIndex, float value)
    {
        if (axisIndex >= fromCoordinates.Length) return value;

        var from = fromCoordinates[axisIndex];
        var to = toCoordinates[axisIndex];
        var count = from.Length;
        if (count == 0) return value;

        if (value <= from[0]) return to[0] + (value - from[0]);

        for (var i = 1; i < count; i++)
        {
            if (value > from[i]) continue;
            if (value == from[i]) return to[i];

            var span = from[i] - from[i - 1];
            if (span <= 0) return to[i];

            return to[i - 1] + (to[i] - to[i - 1]) * (value - from[i - 1]) / span;
        }

        return to[count - 1] + (value - from[count - 1]);
    }
}
