using System;
using System.Linq;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Film;
using CodeBrix.Imaging.ViewTransforms.Providers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

/// <summary>
/// Registry and policy tests. The registry is process-wide, so every test uses its own provider identifiers and
/// unregisters what it registered.
/// </summary>
public class ColorManagementTests
{
    private static ColorTransformRequest RequestFor(string providerId) => new()
    {
        ProviderId = providerId,
        Source = "/path/to/config",
        Display = "sRGB",
        View = "AgX",
        Look = "Punchy",
    };

    [Fact]
    public void BuiltInAgx_is_always_registered_first_and_available()
    {
        //Act
        ColorManagementCapabilities capabilities = ColorManagement.GetCapabilities();

        //Assert
        ColorManagement.Providers[0].Should().BeSameAs(ColorManagement.BuiltInAgx);
        capabilities.Providers[0].Id.Should().Be(ColorManagement.BuiltInAgxProviderId);
        capabilities.Providers[0].IsBuiltIn.Should().BeTrue();
        capabilities.IsAvailable(ColorManagement.BuiltInAgxProviderId).Should().BeTrue();
    }

    [Fact]
    public void Register_adds_an_external_provider_to_the_capability_report()
    {
        //Arrange
        FakeExternalProvider provider = new();

        try
        {
            //Act
            ColorManagement.Register(provider);
            ColorManagementCapabilities capabilities = ColorManagement.GetCapabilities();

            //Assert
            ColorManagement.TryGetProvider(provider.Id.ToUpperInvariant(), out IColorManagementProvider found).Should().BeTrue();
            found.Should().BeSameAs(provider);
            capabilities.Find(provider.Id).IsBuiltIn.Should().BeFalse();
            capabilities.Find(provider.Id).Detail.Should().Be("fake 1.0");
            capabilities.HasAvailableExternalProvider.Should().BeTrue();
            capabilities.ToString().Should().Contain(provider.Id);
        }
        finally
        {
            ColorManagement.Unregister(provider.Id);
        }
    }

    [Fact]
    public void Register_is_idempotent_for_the_same_instance_and_rejects_duplicate_ids()
    {
        //Arrange
        FakeExternalProvider provider = new();
        FakeExternalProvider impostor = new(provider.Id);

        try
        {
            //Act
            ColorManagement.Register(provider);
            ColorManagement.Register(provider);
            Action duplicate = () => ColorManagement.Register(impostor);

            //Assert
            duplicate.Should().Throw<ArgumentException>();
            ColorManagement.Providers.Count(p => p.Id == provider.Id).Should().Be(1);
        }
        finally
        {
            ColorManagement.Unregister(provider.Id);
        }
    }

    [Fact]
    public void Register_rejects_the_built_in_identifier()
    {
        //Arrange
        Action act = () => ColorManagement.Register(new FakeExternalProvider(ColorManagement.BuiltInAgxProviderId));

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Unregister_removes_a_provider_but_never_the_built_in_one()
    {
        //Arrange
        FakeExternalProvider provider = new();
        ColorManagement.Register(provider);
        Action removeBuiltIn = () => ColorManagement.Unregister(ColorManagement.BuiltInAgxProviderId);

        //Act
        bool removed = ColorManagement.Unregister(provider.Id);

        //Assert
        removed.Should().BeTrue();
        ColorManagement.Unregister(provider.Id).Should().BeFalse();
        ColorManagement.TryGetProvider(provider.Id, out _).Should().BeFalse();
        removeBuiltIn.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Resolve_uses_a_registered_external_provider_and_passes_the_request_through()
    {
        //Arrange
        FakeExternalProvider provider = new();
        ColorManagement.Register(provider);
        ColorTransformRequest request = RequestFor(provider.Id);

        try
        {
            //Act
            ResolvedColorTransform resolved = ColorManagement.Resolve(request, ExternalProviderPolicy.RequireExternal);

            //Assert
            resolved.IsFallback.Should().BeFalse();
            resolved.ProviderId.Should().Be(provider.Id);
            resolved.Tag.RequestedProviderId.Should().Be(provider.Id);
            resolved.Tag.Policy.Should().Be(ExternalProviderPolicy.RequireExternal);
            provider.LastRequest.Should().BeSameAs(request);
        }
        finally
        {
            ColorManagement.Unregister(provider.Id);
        }
    }

    [Fact]
    public void Resolve_prefer_falls_back_visibly_when_the_provider_is_not_registered()
    {
        //Act
        ResolvedColorTransform resolved = ColorManagement.Resolve(RequestFor("not.registered.provider"), ExternalProviderPolicy.PreferExternal);

        //Assert
        resolved.IsFallback.Should().BeTrue();
        resolved.Transform.Should().BeOfType<AgxColorTransform>();
        resolved.Tag.ProviderId.Should().Be(ColorManagement.BuiltInAgxProviderId);
        resolved.Tag.RequestedProviderId.Should().Be("not.registered.provider");
        resolved.Tag.FallbackReason.Should().Contain("not registered");
        resolved.Tag.ToString().Should().Contain("FALLBACK");
    }

    [Fact]
    public void Resolve_require_throws_when_the_provider_is_not_registered()
    {
        //Arrange
        Action act = () => ColorManagement.Resolve(RequestFor("not.registered.provider"), ExternalProviderPolicy.RequireExternal);

        //Assert
        act.Should().Throw<ColorManagementException>().And.ProviderId.Should().Be("not.registered.provider");
    }

    [Theory]
    [InlineData(false, false, "not available")]
    [InlineData(true, false, "failed to create")]
    [InlineData(true, true, "returned no transform")]
    public void Resolve_prefer_falls_back_when_the_provider_cannot_deliver(bool available, bool returnNull, string reason)
    {
        //Arrange
        FakeExternalProvider provider = new(isAvailable: available, throwOnCreate: available && !returnNull, returnNull: returnNull);
        ColorManagement.Register(provider);

        try
        {
            //Act
            ResolvedColorTransform resolved = ColorManagement.Resolve(
                RequestFor(provider.Id),
                ExternalProviderPolicy.PreferExternal,
                new AgxOptions { Display = DisplayEncoding.DisplayP3 });

            //Assert
            resolved.IsFallback.Should().BeTrue();
            resolved.Tag.FallbackReason.Should().Contain(reason);
            resolved.OutputEncoding.Should().Be(DisplayEncoding.DisplayP3);
        }
        finally
        {
            ColorManagement.Unregister(provider.Id);
        }
    }

    [Fact]
    public void Resolve_require_throws_with_the_provider_error_when_creation_fails()
    {
        //Arrange
        FakeExternalProvider provider = new(throwOnCreate: true);
        ColorManagement.Register(provider);
        Action act = () => ColorManagement.Resolve(RequestFor(provider.Id), ExternalProviderPolicy.RequireExternal);

        try
        {
            //Assert
            act.Should().Throw<ColorManagementException>().And.InnerException.Should().BeOfType<InvalidOperationException>();
        }
        finally
        {
            ColorManagement.Unregister(provider.Id);
        }
    }

    [Fact]
    public void Resolve_built_in_provider_honours_display_and_look_names()
    {
        //Arrange
        ColorTransformRequest request = new() { ProviderId = "CodeBrix.AgX", Display = "Display P3", Look = "punchy" };

        //Act
        ResolvedColorTransform resolved = ColorManagement.Resolve(request, ExternalProviderPolicy.RequireExternal);

        //Assert
        resolved.IsFallback.Should().BeFalse();
        resolved.OutputEncoding.Should().Be(DisplayEncoding.DisplayP3);
        ((AgxColorTransform)resolved.Transform).Look.Should().BeSameAs(AgxLook.Punchy);
    }

    [Fact]
    public void Resolve_rejects_a_request_without_provider()
    {
        //Arrange
        Action act = () => ColorManagement.Resolve(new ColorTransformRequest());

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Apply_with_request_tags_the_image_with_the_external_provider()
    {
        //Arrange
        FakeExternalProvider provider = new();
        ColorManagement.Register(provider);
        SceneLinearFilm film = new(new[] { 1f, 1f, 1f, 1f }, 1, 1);

        try
        {
            //Act
            using Image<Rgba32> image = (Image<Rgba32>)ViewTransform.Apply(film, RequestFor(provider.Id), ExternalProviderPolicy.RequireExternal, new AgxOptions { Dither = false });

            //Assert
            image[0, 0].R.Should().Be(128);
            image.Metadata.ColorTransformTag.ProviderId.Should().Be(provider.Id);
            image.Metadata.ColorTransformTag.IsFallback.Should().BeFalse();
        }
        finally
        {
            ColorManagement.Unregister(provider.Id);
        }
    }

    [Fact]
    public void Apply_with_request_records_a_fallback_in_the_image_tag()
    {
        //Arrange
        SceneLinearFilm film = new(new[] { 0.18f, 0.18f, 0.18f, 1f }, 1, 1);

        //Act
        using Image image = ViewTransform.Apply(film, RequestFor("missing.provider"), ExternalProviderPolicy.PreferExternal);

        //Assert
        image.Metadata.ColorTransformTag.IsFallback.Should().BeTrue();
        image.Metadata.ColorTransformTag.RequestedProviderId.Should().Be("missing.provider");
        image.Metadata.ColorTransformTag.ProviderId.Should().Be(ColorManagement.BuiltInAgxProviderId);
    }

    [Fact]
    public void Apply_with_request_under_require_policy_never_substitutes()
    {
        //Arrange
        SceneLinearFilm film = new(new[] { 0.18f, 0.18f, 0.18f, 1f }, 1, 1);
        Action act = () => ViewTransform.Apply(film, RequestFor("missing.provider"), ExternalProviderPolicy.RequireExternal);

        //Assert
        act.Should().Throw<ColorManagementException>();
    }
}
