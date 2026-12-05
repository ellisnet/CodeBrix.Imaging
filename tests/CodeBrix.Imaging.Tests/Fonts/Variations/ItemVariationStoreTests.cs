using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.Variations;

public class ItemVariationStoreTests
{
    [Fact]
    public void ComputeRegionScalars_evaluates_each_region()
    {
        //Arrange
        var store = ItemVariationStore.Load(VariationTestData.TwoRegionStore(), 0);

        //Act
        var positive = store.ComputeRegionScalars(new[] { 0.5f });
        var negative = store.ComputeRegionScalars(new[] { -0.25f });

        //Assert
        positive.Should().Equal(0.5f, 0f);
        negative.Should().Equal(0f, 0.25f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetDelta_sums_scalar_weighted_deltas_for_word_byte_and_long_rows(bool longWords)
    {
        //Arrange
        var store = ItemVariationStore.Load(VariationTestData.TwoRegionStore(longWords), 0);
        var atHalf = store.ComputeRegionScalars(new[] { 0.5f });
        var atMinusQuarter = store.ComputeRegionScalars(new[] { -0.25f });

        //Act
        var item0AtHalf = store.GetDelta(0, 0, atHalf);
        var item1AtHalf = store.GetDelta(0, 1, atHalf);
        var item0AtMinusQuarter = store.GetDelta(0, 0, atMinusQuarter);
        var item1AtMinusQuarter = store.GetDelta(1u, atMinusQuarter);

        //Assert
        item0AtHalf.Should().BeApproximately(50f, 1e-5f);
        item1AtHalf.Should().BeApproximately(-150f, 1e-5f);
        item0AtMinusQuarter.Should().BeApproximately(-5f, 1e-5f);
        item1AtMinusQuarter.Should().BeApproximately(1.75f, 1e-5f);
    }

    [Fact]
    public void GetDelta_is_zero_for_no_variation_and_out_of_range_indexes()
    {
        //Arrange
        var store = ItemVariationStore.Load(VariationTestData.TwoRegionStore(), 0);
        var scalars = store.ComputeRegionScalars(new[] { 1f });

        //Act + Assert
        store.GetDelta(ItemVariationStore.NoVariationIndex, scalars).Should().Be(0f);
        store.GetDelta(3, 0, scalars).Should().Be(0f);
        store.GetDelta(0, 9, scalars).Should().Be(0f);
    }

    [Fact]
    public void GetSubtableScalars_orders_scalars_by_the_subtables_region_indexes()
    {
        //Arrange
        var store = ItemVariationStore.Load(VariationTestData.TwoRegionStore(), 0);

        //Act
        var scalars = store.GetSubtableScalars(0, store.ComputeRegionScalars(new[] { -0.5f }));

        //Assert
        store.GetRegionIndexCount(0).Should().Be(2);
        scalars.Should().Equal(0f, 0.5f);
    }
}
