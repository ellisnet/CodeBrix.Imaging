using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.Imaging.Fonts.Tables.General.Name;

namespace CodeBrix.Imaging.Fonts.Tables.Variations;

/// <summary>
/// The variation tables of one variable font. Loading a font only copies the raw bytes of these tables; each table
/// is parsed on first use, which happens only when a caller lists the axes or asks for an instance. A font used
/// without variation settings therefore never parses (and can never fail on) its variation data.
/// </summary>
internal sealed class FontVariationTables
{
    private const string GdefTableName = "GDEF";

    private readonly byte[] fvarData;
    private readonly byte[] avarData;
    private readonly byte[] gvarData;
    private readonly byte[] hvarData;
    private readonly byte[] vvarData;
    private readonly byte[] mvarData;
    private readonly byte[] gdefData;
    private readonly NameTable names;

    private readonly Lazy<FVarTable> fvar;
    private readonly Lazy<AVarTable> avar;
    private readonly Lazy<GVarTable> gvar;
    private readonly Lazy<MetricsVariationTable> hvar;
    private readonly Lazy<MetricsVariationTable> vvar;
    private readonly Lazy<MVarTable> mvar;
    private readonly Lazy<ItemVariationStore> gdefStore;

    private FontVariationTables(FontReader reader, NameTable names)
    {
        this.names = names;
        fvarData = ReadRaw(reader, FVarTable.TableName);
        avarData = ReadRaw(reader, AVarTable.TableName);
        gvarData = ReadRaw(reader, GVarTable.TableName);
        hvarData = ReadRaw(reader, MetricsVariationTable.HorizontalTableName);
        vvarData = ReadRaw(reader, MetricsVariationTable.VerticalTableName);
        mvarData = ReadRaw(reader, MVarTable.TableName);
        gdefData = ReadRaw(reader, GdefTableName);

        fvar = new Lazy<FVarTable>(() => FVarTable.Load(fvarData, this.names));
        avar = new Lazy<AVarTable>(() => avarData is null ? null : AVarTable.Load(avarData));
        gvar = new Lazy<GVarTable>(() => gvarData is null ? null : GVarTable.Load(gvarData));
        hvar = new Lazy<MetricsVariationTable>(() => hvarData is null ? null : MetricsVariationTable.Load(hvarData));
        vvar = new Lazy<MetricsVariationTable>(() => vvarData is null ? null : MetricsVariationTable.Load(vvarData));
        mvar = new Lazy<MVarTable>(() => mvarData is null ? null : MVarTable.Load(mvarData));
        gdefStore = new Lazy<ItemVariationStore>(LoadGdefStore);
    }

    public FVarTable FVar => fvar.Value;

    public AVarTable AVar => avar.Value;

    public GVarTable GVar => gvar.Value;

    public MetricsVariationTable HVar => hvar.Value;

    public MetricsVariationTable VVar => vvar.Value;

    public MVarTable MVar => mvar.Value;

    public ItemVariationStore GdefStore => gdefStore.Value;

    /// <summary>Creates the holder when the font has an 'fvar' table; returns null for a non-variable font.</summary>
    public static FontVariationTables TryCreate(FontReader reader, NameTable names)
        => reader.GetHeader(FVarTable.TableName) is null ? null : new FontVariationTables(reader, names);

    /// <summary>
    /// Turns user-space axis values into normalized coordinates: clamp to the axis range, map default..min to
    /// 0..-1 and default..max to 0..1, round to F2Dot14, apply avar, round again. Unknown tags are ignored and a
    /// later value for the same tag wins.
    /// </summary>
    /// <param name="settings">The requested axis values.</param>
    /// <param name="applied">The values actually used, clamped, one per requested known axis.</param>
    /// <returns>One normalized coordinate per fvar axis.</returns>
    public float[] Normalize(IEnumerable<FontVariation> settings, out FontVariation[] applied)
    {
        var axes = FVar.Axes;
        var coordinates = new float[axes.Length];
        var user = new float?[axes.Length];
        foreach (var setting in settings)
        {
            if (setting.Tag is null) continue;

            for (var i = 0; i < axes.Length; i++)
                if (string.Equals(axes[i].Tag, setting.Tag, StringComparison.Ordinal))
                    user[i] = axes[i].Clamp(setting.Value);
        }

        var appliedList = new List<FontVariation>();
        for (var i = 0; i < axes.Length; i++)
        {
            if (user[i] is not { } value) continue;

            appliedList.Add(new FontVariation(axes[i].Tag, value));
            coordinates[i] = NormalizeAxis(axes[i], value);
        }

        var map = AVar;
        if (map is not null)
            for (var i = 0; i < coordinates.Length; i++)
                coordinates[i] = Math.Clamp(VariationData.RoundToF2Dot14(map.Map(i, coordinates[i])), -1F, 1F);

        applied = appliedList.ToArray();
        return coordinates;
    }

    /// <summary>The default normalization of one user-space value on an axis, rounded to F2Dot14.</summary>
    public static float NormalizeAxis(FontVariationAxis axis, float value)
    {
        value = axis.Clamp(value);
        float normalized;
        if (value < axis.DefaultValue)
            normalized = axis.DefaultValue == axis.MinValue ? 0F : (value - axis.DefaultValue) / (axis.DefaultValue - axis.MinValue);
        else if (value > axis.DefaultValue)
            normalized = axis.MaxValue == axis.DefaultValue ? 0F : (value - axis.DefaultValue) / (axis.MaxValue - axis.DefaultValue);
        else
            normalized = 0F;

        return VariationData.RoundToF2Dot14(normalized);
    }

    private ItemVariationStore LoadGdefStore()
    {
        // GDEF 1.3: uint16 major, uint16 minor, 4 x Offset16, Offset16 markGlyphSetsDefOffset, Offset32 itemVarStoreOffset
        if (gdefData is null || gdefData.Length < 18) return null;

        var minor = VariationData.ReadUInt16(gdefData, 2);
        if (minor < 3) return null;

        var offset = (int)VariationData.ReadUInt32(gdefData, 14);
        return offset == 0 ? null : ItemVariationStore.Load(gdefData, offset);
    }

    private static byte[] ReadRaw(FontReader reader, string tag)
    {
        // Copying the bytes must never make a font fail to load that loaded before variation support existed:
        // a table that cannot be read is treated as absent, and asking for an instance reports it later.
        try
        {
            if (!reader.TryGetReaderAtTablePosition(tag, out var binaryReader, out var header)) return null;

            using (binaryReader)
            {
                return binaryReader.ReadBytes((int)header.Length);
            }
        }
        catch (Exception ex) when (ex is IOException or FontException or InvalidFontFileException or InvalidDataException)
        {
            return null;
        }
    }
}
