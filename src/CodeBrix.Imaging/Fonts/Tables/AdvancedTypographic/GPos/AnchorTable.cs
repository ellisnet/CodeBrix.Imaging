// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics;
using System.IO;
using CodeBrix.Imaging.Fonts.Tables.TrueType;

namespace CodeBrix.Imaging.Fonts.Tables.AdvancedTypographic.GPos;

//was previously: namespace SixLabors.Fonts.Tables.AdvancedTypographic.GPos;

[DebuggerDisplay("X: {XCoordinate}, Y: {YCoordinate}")]
internal abstract class AnchorTable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="AnchorTable" /> class.
    /// </summary>
    /// <param name="xCoordinate">The horizontal value, in design units.</param>
    /// <param name="yCoordinate">The vertical value, in design units.</param>
    protected AnchorTable(short xCoordinate, short yCoordinate)
    {
        XCoordinate = xCoordinate;
        YCoordinate = yCoordinate;
    }

    /// <summary>
    ///     Gets the horizontal value, in design units.
    /// </summary>
    protected short XCoordinate { get; }

    /// <summary>
    ///     Gets the vertical value, in design units.
    /// </summary>
    protected short YCoordinate { get; }

    public abstract AnchorXY GetAnchor(FontMetrics fontMetrics, GlyphShapingData data,
        GlyphPositioningCollection collection);

    /// <summary>
    ///     Loads the anchor table.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">The offset to the beginning of the anchor table.</param>
    /// <returns>The anchor table.</returns>
    public static AnchorTable Load(BigEndianBinaryReader reader, long offset)
    {
        reader.Seek(offset, SeekOrigin.Begin);
        var anchorFormat = reader.ReadUInt16();

        return anchorFormat switch
        {
            1 => AnchorFormat1.Load(reader),
            2 => AnchorFormat2.Load(reader),
            3 => AnchorFormat3.LoadWithDevices(reader, offset),
            _ => throw new InvalidFontFileException(
                $"anchorFormat identifier {anchorFormat} is invalid. Should be '1', '2' or '3'.")
        };
    }

    internal sealed class AnchorFormat1 : AnchorTable
    {
        public AnchorFormat1(short xCoordinate, short yCoordinate)
            : base(xCoordinate, yCoordinate) { }

        public static AnchorFormat1 Load(BigEndianBinaryReader reader)
        {
            // +--------------+------------------------+------------------------------------------------+
            // | Type         | Name                   | Description                                    |
            // +==============+========================+================================================+
            // | uint16       | anchorFormat           | Format identifier, = 1                         |
            // +--------------+------------------------+------------------------------------------------+
            // | int16        | xCoordinate            | Horizontal value, in design units.             |
            // +--------------+------------------------+------------------------------------------------+
            // | int16        | yCoordinate            | Vertical value, in design units.               |
            // +--------------+------------------------+------------------------------------------------+
            var xCoordinate = reader.ReadInt16();
            var yCoordinate = reader.ReadInt16();
            return new AnchorFormat1(xCoordinate, yCoordinate);
        }

        public override AnchorXY GetAnchor(FontMetrics fontMetrics, GlyphShapingData data,
            GlyphPositioningCollection collection)
        {
            return new AnchorXY(XCoordinate, YCoordinate);
        }
    }

    internal sealed class AnchorFormat2 : AnchorTable
    {
        private readonly ushort anchorPointIndex;

        public AnchorFormat2(short xCoordinate, short yCoordinate, ushort anchorPointIndex)
            : base(xCoordinate, yCoordinate)
        {
            this.anchorPointIndex = anchorPointIndex;
        }

        public static AnchorFormat2 Load(BigEndianBinaryReader reader)
        {
            // +--------------+------------------------+------------------------------------------------+
            // | Type         | Name                   | Description                                    |
            // +==============+========================+================================================+
            // | uint16       | anchorFormat           | Format identifier, = 2                         |
            // +--------------+------------------------+------------------------------------------------+
            // | int16        | xCoordinate            | Horizontal value, in design units.             |
            // +--------------+------------------------+------------------------------------------------+
            // | int16        | yCoordinate            | Vertical value, in design units.               |
            // +--------------+------------------------+------------------------------------------------+
            // | uint16       + anchorPoint            | Index to glyph contour point.                  +
            // +--------------+------------------------+------------------------------------------------+
            var xCoordinate = reader.ReadInt16();
            var yCoordinate = reader.ReadInt16();
            var anchorPointIndex = reader.ReadUInt16();
            return new AnchorFormat2(xCoordinate, yCoordinate, anchorPointIndex);
        }

        public override AnchorXY GetAnchor(FontMetrics fontMetrics, GlyphShapingData data,
            GlyphPositioningCollection collection)
        {
            if (collection.TextOptions.HintingMode != HintingMode.None)
                // CodeBrix: the anchor point belongs to the positioned glyph, so look it up by glyph id (upstream
                // used the code point, which names a different glyph after any substitution).
                foreach (var metric in fontMetrics.GetGlyphMetrics(data.CodePoint, data.GlyphId,
                             ColorFontSupport.None))
                {
                    // TODO: What does HarfBuzz do here?
                    if (metric is not TrueTypeGlyphMetrics ttmetric) break;

                    var points = ttmetric.GetOutline().ControlPoints;
                    if (anchorPointIndex < points.Length)
                    {
                        var point = points.Span[anchorPointIndex];
                        return new AnchorXY((short)point.X, (short)point.Y);
                    }
                }

            return new AnchorXY(XCoordinate, YCoordinate);
        }
    }

    internal sealed class AnchorFormat3 : AnchorTable
    {
        // CodeBrix: the device offsets are resolved to VariationIndex values (hinting Device tables are not used).
        private readonly uint xVariationIndex;
        private readonly uint yVariationIndex;

        public AnchorFormat3(short xCoordinate, short yCoordinate, uint xVariationIndex, uint yVariationIndex)
            : base(xCoordinate, yCoordinate)
        {
            this.xVariationIndex = xVariationIndex;
            this.yVariationIndex = yVariationIndex;
        }

        public static AnchorFormat3 LoadWithDevices(BigEndianBinaryReader reader, long offset)
        {
            // +--------------+------------------------+-----------------------------------------------------------+
            // | Type         | Name                   | Description                                               |
            // +==============+========================+===========================================================+
            // | uint16       | anchorFormat           | Format identifier, = 3                                    |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | int16        | xCoordinate            | Horizontal value, in design units.                        |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | int16        | yCoordinate            | Vertical value, in design units.                          |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | uint16       + anchorPoint            | Index to glyph contour point.                             +
            // +--------------+------------------------+-----------------------------------------------------------+
            // | Offset16     | xDeviceOffset          + Offset to Device table (non-variable font) /              |
            // |              |                        | VariationIndex table (variable font) for X coordinate,    |
            // |              |                        | from beginning of Anchor table (may be NULL)              |
            // +--------------+------------------------+-----------------------------------------------------------+
            // | Offset16     | yDeviceOffset          + Offset to Device table (non-variable font) /              |
            // |              |                        | VariationIndex table (variable font) for Y coordinate,    |
            // |              |                        | from beginning of Anchor table (may be NULL)              |
            // +--------------+------------------------+-----------------------------------------------------------+
            var xCoordinate = reader.ReadInt16();
            var yCoordinate = reader.ReadInt16();
            var xDeviceOffset = reader.ReadOffset16();
            var yDeviceOffset = reader.ReadOffset16();
            return new AnchorFormat3(
                xCoordinate,
                yCoordinate,
                DeviceTable.ReadVariationIndex(reader, offset, xDeviceOffset),
                DeviceTable.ReadVariationIndex(reader, offset, yDeviceOffset));
        }

        public override AnchorXY GetAnchor(FontMetrics fontMetrics, GlyphShapingData data,
            GlyphPositioningCollection collection)
        {
            if (xVariationIndex == DeviceTable.NoVariationIndex && yVariationIndex == DeviceTable.NoVariationIndex)
                return new AnchorXY(XCoordinate, YCoordinate);

            // CodeBrix: VariationIndex deltas (zero unless the font is a variation instance).
            return new AnchorXY(
                (short)(XCoordinate + AdvancedTypographicUtils.VariationDelta(fontMetrics, xVariationIndex)),
                (short)(YCoordinate + AdvancedTypographicUtils.VariationDelta(fontMetrics, yVariationIndex)));
        }
    }
}