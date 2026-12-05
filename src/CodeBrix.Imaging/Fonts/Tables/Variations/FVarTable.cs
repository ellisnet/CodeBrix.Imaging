using System;
using System.Collections.Generic;
using System.Globalization;
using CodeBrix.Imaging.Fonts.Tables.General.Name;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// The 'fvar' (font variations) table: the variation axes of a variable font and its named instances.
/// https://learn.microsoft.com/en-us/typography/opentype/spec/fvar
/// </summary>
internal sealed class FVarTable
{
    internal const string TableName = "fvar";

    private FVarTable(FontVariationAxis[] axes, FontNamedInstance[] instances)
    {
        Axes = axes;
        NamedInstances = instances;
    }

    public FontVariationAxis[] Axes { get; }

    public FontNamedInstance[] NamedInstances { get; }

    public static FVarTable Load(byte[] data, NameTable names)
    {
        // uint16 majorVersion, uint16 minorVersion, Offset16 axesArrayOffset, uint16 reserved,
        // uint16 axisCount, uint16 axisSize, uint16 instanceCount, uint16 instanceSize
        var majorVersion = VariationData.ReadUInt16(data, 0);
        if (majorVersion != 1) throw new InvalidFontFileException($"Unsupported fvar table version {majorVersion}.");

        int axesArrayOffset = VariationData.ReadUInt16(data, 4);
        int axisCount = VariationData.ReadUInt16(data, 8);
        int axisSize = VariationData.ReadUInt16(data, 10);
        int instanceCount = VariationData.ReadUInt16(data, 12);
        int instanceSize = VariationData.ReadUInt16(data, 14);
        if (axisSize < 20) throw new InvalidFontFileException("Invalid fvar axis record size.");

        var axes = new FontVariationAxis[axisCount];
        for (var i = 0; i < axisCount; i++)
        {
            // Tag axisTag, Fixed minValue, Fixed defaultValue, Fixed maxValue, uint16 flags, uint16 axisNameID
            var at = axesArrayOffset + i * axisSize;
            var tag = VariationData.ReadTag(data, at);
            var min = VariationData.ReadFixed(data, at + 4);
            var def = VariationData.ReadFixed(data, at + 8);
            var max = VariationData.ReadFixed(data, at + 12);
            var flags = VariationData.ReadUInt16(data, at + 16);
            var nameId = VariationData.ReadUInt16(data, at + 18);

            // The specification requires min <= default <= max; repair a font that breaks it the way
            // other engines do, by pulling the bounds out to the default.
            min = MathF.Min(min, def);
            max = MathF.Max(max, def);

            axes[i] = new FontVariationAxis(tag, LookupName(names, nameId) ?? tag, min, def, max,
                (flags & 0x0001) != 0);
        }

        var instances = new List<FontNamedInstance>(instanceCount);
        var instancesOffset = axesArrayOffset + axisCount * axisSize;
        var hasPostScriptName = instanceSize >= axisCount * 4 + 6;
        if (instanceSize >= axisCount * 4 + 4)
        {
            for (var i = 0; i < instanceCount; i++)
            {
                // uint16 subfamilyNameID, uint16 flags, UserTuple coordinates, [uint16 postScriptNameID]
                var at = instancesOffset + i * instanceSize;
                var subfamilyNameId = VariationData.ReadUInt16(data, at);
                var coordinates = new FontVariation[axisCount];
                for (var a = 0; a < axisCount; a++)
                    coordinates[a] = new FontVariation(axes[a].Tag, VariationData.ReadFixed(data, at + 4 + a * 4));

                string postScriptName = null;
                if (hasPostScriptName)
                {
                    var postScriptNameId = VariationData.ReadUInt16(data, at + 4 + axisCount * 4);
                    if (postScriptNameId != 0xFFFF) postScriptName = LookupName(names, postScriptNameId);
                }

                instances.Add(new FontNamedInstance(LookupName(names, subfamilyNameId) ?? string.Empty,
                    postScriptName, coordinates));
            }
        }

        return new FVarTable(axes, instances.ToArray());
    }

    private static string LookupName(NameTable names, ushort nameId)
    {
        if (names is null) return null;

        var value = names.GetNameById(CultureInfo.InvariantCulture, nameId);
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
