using System.IO;

namespace CodeBrix.Imaging.Fonts.Tables.AdvancedTypographic;

/// <summary>
/// Reads the VariationIndex form of a Device table (deltaFormat 0x8000), which points a GPOS or GDEF value at a
/// delta set in the GDEF ItemVariationStore. The hinting form (deltaFormat 1-3) is not used by this library.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/chapter2#device-and-variationindex-tables
/// </summary>
internal static class DeviceTable
{
    /// <summary>The packed index meaning "no variation".</summary>
    public const uint NoVariationIndex = 0xFFFFFFFF;

    private const ushort VariationIndexFormat = 0x8000;

    /// <summary>
    /// Returns the packed (outer &lt;&lt; 16 | inner) VariationIndex at <paramref name="parentOffset"/> +
    /// <paramref name="deviceOffset"/>, or <see cref="NoVariationIndex"/> when the offset is null, the table is a
    /// hinting Device table, or it lies outside the data. The reader's position is restored.
    /// </summary>
    public static uint ReadVariationIndex(BigEndianBinaryReader reader, long parentOffset, ushort deviceOffset)
    {
        if (deviceOffset == 0) return NoVariationIndex;

        var stream = reader.BaseStream;
        var saved = stream.Position;
        try
        {
            reader.Seek(parentOffset + deviceOffset, SeekOrigin.Begin);
            if (stream.Position + 6 > stream.Length) return NoVariationIndex;

            // uint16 deltaSetOuterIndex (startSize), uint16 deltaSetInnerIndex (endSize), uint16 deltaFormat
            uint outer = reader.ReadUInt16();
            uint inner = reader.ReadUInt16();
            var format = reader.ReadUInt16();
            return format == VariationIndexFormat ? (outer << 16) | inner : NoVariationIndex;
        }
        finally
        {
            stream.Position = saved;
        }
    }
}
