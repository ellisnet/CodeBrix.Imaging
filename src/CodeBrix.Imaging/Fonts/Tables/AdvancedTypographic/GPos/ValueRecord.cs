// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

namespace CodeBrix.Imaging.Fonts.Tables.AdvancedTypographic.GPos;

//was previously: namespace SixLabors.Fonts.Tables.AdvancedTypographic.GPos;

/// <summary>
///     GPOS subtables use ValueRecords to describe all the variables and values used to adjust the position
///     of a glyph or set of glyphs. A ValueRecord may define any combination of X and Y values (in design units)
///     to add to (positive values) or subtract from (negative values) the placement and advance values provided in the
///     font.
///     <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/gpos#value-record" />
/// </summary>
internal readonly struct ValueRecord
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueRecord" /> struct.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="valueFormat">Defines the types of data in the ValueRecord.</param>
    public ValueRecord(BigEndianBinaryReader reader, ValueFormat valueFormat)
        : this(reader, valueFormat, -1)
    {
    }

    /// <summary>
    /// Reads a value record; with the position of its parent table (<paramref name="parentOffset"/> &gt;= 0) any
    /// VariationIndex tables its device offsets point at are resolved too, so a variation instance can add their
    /// deltas. Ordinary (hinting) Device tables are ignored, as before.
    /// </summary>
    public ValueRecord(BigEndianBinaryReader reader, ValueFormat valueFormat, long parentOffset)
    {
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | Type     | Name             | Description                                                                          |
        // +==========+==================+======================================================================================+
        // | int16    | xPlacement       | Horizontal adjustment for placement, in                                              |
        // |          |                  | design units.                                                                        |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | int16    | yPlacement       | Vertical adjustment for placement, in design                                         |
        // |          |                  | units.                                                                               |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | int16    | xAdvance         | Horizontal adjustment for advance, in design                                         |
        // |          |                  | units — only used for horizontal layout.                                             |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | int16    | yAdvance         | Vertical adjustment for advance, in design                                           |
        // |          |                  | units — only used for vertical layout.                                               |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | Offset16 | xPlaDeviceOffset | Offset to Device table (non-variable font) /                                         |
        // |          |                  | VariationIndex table (variable font) for                                             |
        // |          |                  | horizontal placement, from beginning of the                                          |
        // |          |                  | immediate parent table (SinglePos or                                                 |
        // |          |                  | PairPosFormat2 lookup subtable, PairSet table                                        |
        // |          |                  | within a PairPosFormat1 lookup subtable) — may be NULL.                              |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | Offset16 | yPlaDeviceOffset | Offset to Device table (non-variable font) /                                         |
        // |          |                  | VariationIndex table (variable font) for vertical                                    |
        // |          |                  | placement, from beginning of the immediate parent table (SinglePos or PairPosFormat2 |
        // |          |                  | lookup subtable, PairSet table within a                                              |
        // |          |                  | PairPosFormat1 lookup subtable) — may be NULL.                                       |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | Offset16 | xAdvDeviceOffset | Offset to Device table (non-variable font) /                                         |
        // |          |                  | VariationIndex table (variable font) for                                             |
        // |          |                  | horizontal advance, from beginning of the                                            |
        // |          |                  | immediate parent table (SinglePos or                                                 |
        // |          |                  | PairPosFormat2 lookup subtable, PairSet table                                        |
        // |          |                  | within a PairPosFormat1 lookup subtable) — may be NULL.                              |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        // | Offset16 | yAdvDeviceOffset | Offset to Device table (non-variable font) /                                         |
        // |          |                  | VariationIndex table (variable font) for vertical                                    |
        // |          |                  | advance, from beginning of the immediate                                             |
        // |          |                  | parent table (SinglePos or PairPosFormat2                                            |
        // |          |                  | lookup subtable, PairSet table within a                                              |
        // |          |                  | PairPosFormat1 lookup subtable) — may be NULL.                                       |
        // +----------+------------------+--------------------------------------------------------------------------------------+
        XPlacement = (valueFormat & ValueFormat.XPlacement) != 0 ? reader.ReadInt16() : (short)0;
        YPlacement = (valueFormat & ValueFormat.YPlacement) != 0 ? reader.ReadInt16() : (short)0;
        XAdvance = (valueFormat & ValueFormat.XAdvance) != 0 ? reader.ReadInt16() : (short)0;
        YAdvance = (valueFormat & ValueFormat.YAdvance) != 0 ? reader.ReadInt16() : (short)0;
        XPlacementDeviceOffset = (valueFormat & ValueFormat.XPlacementDevice) != 0 ? reader.ReadInt16() : (short)0;
        YPlacementDeviceOffset = (valueFormat & ValueFormat.YPlacementDevice) != 0 ? reader.ReadInt16() : (short)0;
        XAdvanceDeviceOffset = (valueFormat & ValueFormat.XAdvanceDevice) != 0 ? reader.ReadInt16() : (short)0;
        YAdvanceDeviceOffset = (valueFormat & ValueFormat.YAdvanceDevice) != 0 ? reader.ReadInt16() : (short)0;

        Variations = null;
        if (parentOffset >= 0
            && (XPlacementDeviceOffset != 0 || YPlacementDeviceOffset != 0 || XAdvanceDeviceOffset != 0
                || YAdvanceDeviceOffset != 0))
        {
            var xPlacement = DeviceTable.ReadVariationIndex(reader, parentOffset, (ushort)XPlacementDeviceOffset);
            var yPlacement = DeviceTable.ReadVariationIndex(reader, parentOffset, (ushort)YPlacementDeviceOffset);
            var xAdvance = DeviceTable.ReadVariationIndex(reader, parentOffset, (ushort)XAdvanceDeviceOffset);
            var yAdvance = DeviceTable.ReadVariationIndex(reader, parentOffset, (ushort)YAdvanceDeviceOffset);
            if ((xPlacement & yPlacement & xAdvance & yAdvance) != DeviceTable.NoVariationIndex)
                Variations = new ValueRecordVariations(xPlacement, yPlacement, xAdvance, yAdvance);
        }
    }

    public short XPlacement { get; }

    public short YPlacement { get; }

    public short XAdvance { get; }

    public short YAdvance { get; }

    public short XPlacementDeviceOffset { get; }

    public short YPlacementDeviceOffset { get; }

    public short XAdvanceDeviceOffset { get; }

    public short YAdvanceDeviceOffset { get; }

    /// <summary>Gets the VariationIndex of each value, or null when the record has none.</summary>
    public ValueRecordVariations Variations { get; }
}

/// <summary>The packed (outer &lt;&lt; 16 | inner) VariationIndex of each value of a <see cref="ValueRecord"/>.</summary>
internal sealed class ValueRecordVariations
{
    public ValueRecordVariations(uint xPlacement, uint yPlacement, uint xAdvance, uint yAdvance)
    {
        XPlacement = xPlacement;
        YPlacement = yPlacement;
        XAdvance = xAdvance;
        YAdvance = yAdvance;
    }

    public uint XPlacement { get; }

    public uint YPlacement { get; }

    public uint XAdvance { get; }

    public uint YAdvance { get; }
}