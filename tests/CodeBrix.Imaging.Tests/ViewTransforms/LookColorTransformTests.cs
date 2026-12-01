using System;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Film;
using CodeBrix.Imaging.ViewTransforms.Looks;
using CodeBrix.Imaging.ViewTransforms.Providers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class LookColorTransformTests
{
    private static float[] Run(IColorTransform transform, float[] pixels)
    {
        float[] copy = (float[])pixels.Clone();
        transform.Apply(copy, copy.Length / 4, 1, copy.Length);
        return copy;
    }

    private static float[] Scaled(float[] pixels, float factor)
    {
        float[] copy = (float[])pixels.Clone();
        for (int i = 0; i < copy.Length; i++)
        {
            copy[i] = (i % 4) == 3 ? copy[i] : copy[i] * factor;
        }

        return copy;
    }

    [Fact]
    public void a_pre_transform_look_grades_the_scene_linear_input_of_agx()
    {
        //Arrange
        AgxColorTransform agx = new();
        LookColorTransform looked = new(agx, ColorLook.Cdl(LookPlacement.PreTransform, slope: 2f, name: "one stop up"));
        float[] pixels = ChainTestData.RandomFilm(97, 1, 1);

        //Act
        float[] withLook = Run(looked, pixels);
        float[] doubledInput = Run(agx, Scaled(pixels, 2f));

        //Assert
        withLook.Should().Equal(doubledInput);
    }

    [Fact]
    public void a_post_transform_look_grades_the_display_encoded_output_of_a_chain()
    {
        //Arrange
        LutChain chain = ChainTestData.TypicalChain();
        LookColorTransform looked = new(chain, ColorLook.Cdl(LookPlacement.PostTransform, saturation: 0f, name: "mono"));
        float[] pixels = ChainTestData.RandomFilm(50, 1, 2);

        //Act
        float[] withLook = Run(looked, pixels);
        float[] expected = Run(new LutChain(new LutChainStage[] { chain.Stages[0], chain.Stages[1], chain.Stages[2], new CdlStage(saturation: 0f) }), pixels);

        //Assert
        withLook.Should().Equal(expected);
        withLook[0].Should().BeApproximately(withLook[1], 1e-6f);
        withLook[3].Should().Be(pixels[3]);
    }

    [Fact]
    public void pre_and_post_looks_work_with_an_external_providers_transform()
    {
        //Arrange
        ConstantColorTransform external = new("fake.external", 0.5f);
        LookColorTransform looked = new(external, ColorLook.Cdl(LookPlacement.PreTransform, slope: 3f), ColorLook.Cdl(LookPlacement.PostTransform, offset: 0.25f, name: "lift"));

        //Act
        float[] result = Run(looked, new[] { 0.1f, 0.2f, 0.3f, 0.4f });

        //Assert
        result.Should().Equal(new[] { 0.75f, 0.75f, 0.75f, 0.4f });
        looked.ProviderId.Should().Be("fake.external");
        looked.OutputEncoding.Should().Be(DisplayEncoding.Other);
    }

    [Fact]
    public void a_pre_transform_look_is_sanitized_before_the_view_transform()
    {
        //Arrange - saturation 3 pushes green and blue of a pure red far below zero
        LookColorTransform looked = new(new LutChain(), ColorLook.Cdl(LookPlacement.PreTransform, saturation: 3f));

        //Act
        float[] result = Run(looked, new[] { 1f, 0f, 0f, 1f });

        //Assert
        result[0].Should().BeGreaterThan(1f);
        result[1].Should().Be(0f);
        result[2].Should().Be(0f);
    }

    [Fact]
    public void a_log_domain_cdl_look_on_agx_becomes_its_agx_look()
    {
        //Arrange
        AgxLook punchy = AgxLook.Punchy;
        LookColorTransform looked = new(
            new AgxColorTransform(),
            ColorLook.Cdl(LookPlacement.LogDomain, punchy.Slope, punchy.Offset, punchy.Power, punchy.Saturation, "Punchy"));
        float[] pixels = ChainTestData.RandomFilm(80, 1, 3);

        //Act
        float[] withLook = Run(looked, pixels);
        float[] builtIn = Run(new AgxColorTransform(look: AgxLook.Punchy), pixels);

        //Assert
        withLook.Should().Equal(builtIn);
    }

    [Fact]
    public void a_log_domain_look_on_a_chain_runs_right_after_its_log2_shaper()
    {
        //Arrange
        LutChain chain = ChainTestData.TypicalChain();
        CdlStage grade = new(slope: 1.1f, offset: -0.05f);
        LookColorTransform looked = new(chain, new ColorLook("contrast", LookPlacement.LogDomain, new LutChainStage[] { grade }));
        LutChain byHand = new(new LutChainStage[] { chain.Stages[0], chain.Stages[1], grade, chain.Stages[2] });
        float[] pixels = ChainTestData.RandomFilm(70, 1, 4);

        //Act
        float[] withLook = Run(looked, pixels);
        float[] expected = Run(byHand, pixels);

        //Assert
        withLook.Should().Equal(expected);
    }

    [Fact]
    public void log_domain_looks_that_cannot_be_placed_are_refused()
    {
        //Arrange
        ColorLook cdl = ColorLook.Cdl(LookPlacement.LogDomain, slope: 1.2f);
        ColorLook table = ColorLook.FromLut(LookPlacement.LogDomain, ChainTestData.ToneTable(5));

        //Act
        Action agxWithLook = () => _ = new LookColorTransform(new AgxColorTransform(look: AgxLook.Punchy), cdl);
        Action agxWithTable = () => _ = new LookColorTransform(new AgxColorTransform(), table);
        Action chainWithoutShaper = () => _ = new LookColorTransform(new LutChain(new CdlStage()), cdl);
        Action external = () => _ = new LookColorTransform(new ConstantColorTransform("fake.external", 0.5f), cdl);

        //Assert
        agxWithLook.Should().Throw<NotSupportedException>().WithMessage("*already has*");
        agxWithTable.Should().Throw<NotSupportedException>().WithMessage("*CDL*");
        chainWithoutShaper.Should().Throw<NotSupportedException>().WithMessage("*log2 shaper*");
        external.Should().Throw<NotSupportedException>().WithMessage("*ColorTransformRequest.Look*");
    }

    [Fact]
    public void the_name_and_image_tag_say_which_looks_were_applied()
    {
        //Arrange
        AgxColorTransform agx = new();
        LookColorTransform looked = new(agx, ColorLook.Cdl(LookPlacement.PreTransform, slope: 1.5f, name: "warm"), ColorLook.Cdl(LookPlacement.PostTransform, saturation: 0.8f, name: "fade"));
        SceneLinearFilm film = new(new[] { 0.18f, 0.18f, 0.18f, 1f }, 1, 1);

        //Act
        using Image image = ViewTransform.Apply(film, looked);
        ColorTransformTag tag = image.Metadata.ColorTransformTag;

        //Assert
        looked.Name.Should().Be(agx.Name + " + looks warm (pre-transform), fade (post-transform)");
        tag.ProviderId.Should().Be(ColorManagement.BuiltInAgxProviderId);
        tag.TransformName.Should().Be(looked.Name);
        tag.OutputEncoding.Should().Be(DisplayEncoding.Srgb);
    }

    [Fact]
    public void a_fallback_recorded_by_resolve_survives_the_look_wrapper()
    {
        //Arrange
        ResolvedColorTransform resolved = ColorManagement.Resolve(new ColorTransformRequest { ProviderId = "not.registered.anywhere" }, ExternalProviderPolicy.PreferExternal);
        LookColorTransform looked = new(resolved, ColorLook.Cdl(LookPlacement.PostTransform, slope: 0.9f, name: "dim"));
        SceneLinearFilm film = new(new[] { 0.5f, 0.2f, 0.1f, 1f }, 1, 1);

        //Act
        using Image<Rgba32> image = (Image<Rgba32>)ViewTransform.Apply(film, looked);
        ColorTransformTag tag = image.Metadata.ColorTransformTag;

        //Assert
        tag.IsFallback.Should().BeTrue();
        tag.RequestedProviderId.Should().Be("not.registered.anywhere");
        tag.FallbackReason.Should().Contain("not registered");
        tag.TransformName.Should().EndWith("+ look dim (post-transform)");
        tag.Policy.Should().Be(ExternalProviderPolicy.PreferExternal);
    }

    [Fact]
    public void no_looks_leaves_the_transform_unchanged()
    {
        //Arrange
        LutChain chain = ChainTestData.TypicalChain();
        LookColorTransform looked = new(chain);
        float[] pixels = ChainTestData.RandomFilm(20, 1, 6);

        //Act & Assert
        Run(looked, pixels).Should().Equal(Run(chain, pixels));
        looked.Name.Should().EndWith("+ no looks");
    }
}
