using System;
using CodeBrix.Imaging.Fonts.Tables.Cff;
using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.Cff;

/// <summary>
/// CFF2 blend and vsindex on hand-built charstrings. Numbers are Type 2 one-byte operands (value + 139).
/// </summary>
public class CffGlyphDataTests
{
    private const byte Blend = 16;
    private const byte VsIndex = 15;
    private const byte RMoveTo = 21;
    private const byte RLineTo = 5;

    private static byte N(int value) => (byte)(value + 139);

    // A 50x50 square whose start point (10, 20) is blended with deltas (30, 40):
    // 10 20 30 40 2 blend rmoveto 50 0 rlineto 0 50 rlineto -50 0 rlineto
    private static readonly byte[] BlendedSquare =
    {
        N(10), N(20), N(30), N(40), N(2), Blend, RMoveTo,
        N(50), N(0), RLineTo, N(0), N(50), RLineTo, N(-50), N(0), RLineTo
    };

    private static CffGlyphData Glyph(byte[] charString, ItemVariationStore store, float[][] scalars)
        => new(1, Array.Empty<byte[]>(), Array.Empty<byte[]>(), charString, store, 0, scalars);

    private static ItemVariationStore OneRegionStore()
        => ItemVariationStore.Load(new VariationTestData()
            .U16(1).U32(12).U16(1).U32(22)
            .U16(1, 1).F2Dot14(0, 1, 1)
            .U16(0, 0, 1).U16(0) // an empty data subtable with one region
            .ToArray(), 0);

    [Fact]
    public void GetBounds_keeps_blend_defaults_at_the_default_instance()
    {
        //Arrange
        var glyph = Glyph(BlendedSquare, OneRegionStore(), null);

        //Act
        var bounds = glyph.GetBounds();

        //Assert
        bounds.Min.X.Should().Be(10f);
        bounds.Min.Y.Should().Be(20f);
        bounds.Max.X.Should().Be(60f);
        bounds.Max.Y.Should().Be(70f);
    }

    [Fact]
    public void GetBounds_adds_scalar_weighted_blend_deltas()
    {
        //Arrange
        var glyph = Glyph(BlendedSquare, OneRegionStore(), new[] { new[] { 0.5f } });

        //Act
        var bounds = glyph.GetBounds();

        //Assert
        bounds.Min.X.Should().Be(25f);
        bounds.Min.Y.Should().Be(40f);
        bounds.Max.X.Should().Be(75f);
        bounds.Max.Y.Should().Be(90f);
    }

    [Fact]
    public void WithBlendScalars_equals_explicit_zero_scalars_at_the_default()
    {
        //Arrange
        var store = OneRegionStore();
        var defaultGlyph = Glyph(BlendedSquare, store, null);

        //Act
        var zero = defaultGlyph.WithBlendScalars(new[] { new[] { 0f } }).GetBounds();

        //Assert
        zero.Should().Be(defaultGlyph.GetBounds());
    }

    [Fact]
    public void GetBounds_uses_the_region_count_of_the_vsindex_subtable()
    {
        //Arrange: subtable 1 has two regions, so the blend reads two deltas per value.
        var store = ItemVariationStore.Load(new VariationTestData()
            .U16(1).U32(16).U16(2).U32(32, 40)
            .U16(1, 2).F2Dot14(0, 1, 1).F2Dot14(-1, -1, 0)
            .U16(0, 0, 1).U16(0)
            .U16(0, 0, 2).U16(0, 1)
            .ToArray(), 0);

        // 1 vsindex 10 20 | dx: 2 4 | dy: 6 8 | 2 blend rmoveto 50 0 rlineto 0 50 rlineto -50 0 rlineto
        byte[] charString =
        {
            N(1), VsIndex, N(10), N(20), N(2), N(4), N(6), N(8), N(2), Blend, RMoveTo,
            N(50), N(0), RLineTo, N(0), N(50), RLineTo, N(-50), N(0), RLineTo
        };
        var glyph = Glyph(charString, store, new[] { new[] { 1f }, new[] { 0.5f, 0.25f } });

        //Act
        var bounds = glyph.GetBounds();

        //Assert: x = 10 + 2*0.5 + 4*0.25 = 12, y = 20 + 6*0.5 + 8*0.25 = 25
        bounds.Min.X.Should().Be(12f);
        bounds.Min.Y.Should().Be(25f);
    }
}
