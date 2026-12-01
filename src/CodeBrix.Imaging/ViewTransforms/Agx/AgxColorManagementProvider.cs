using System;
using CodeBrix.Imaging.ViewTransforms.Providers;

namespace CodeBrix.Imaging.ViewTransforms.Agx;

/// <summary>
/// The built-in colour-management provider: creates <see cref="AgxColorTransform"/> instances. It is always registered
/// (as <see cref="ColorManagement.BuiltInAgx"/>), is always available and is the fallback for
/// <see cref="ExternalProviderPolicy.PreferExternal"/>.
/// </summary>
public sealed class AgxColorManagementProvider : IColorManagementProvider
{
    internal AgxColorManagementProvider()
    {
    }

    /// <inheritdoc/>
    public string Id => ColorManagement.BuiltInAgxProviderId;

    /// <inheritdoc/>
    public string Name => "CodeBrix built-in AgX";

    /// <inheritdoc/>
    public bool IsAvailable => true;

    /// <inheritdoc/>
    public string Detail => "clean-room AgX evaluated from parameters; no third-party LUTs";

    /// <summary>
    /// Creates an AgX transform for a request. <see cref="ColorTransformRequest.Display"/> may be "sRGB" (or
    /// <see langword="null"/>) or "Display P3"; <see cref="ColorTransformRequest.View"/> may be "AgX" or
    /// <see langword="null"/>; <see cref="ColorTransformRequest.Look"/> may be "None", "Punchy" or
    /// <see langword="null"/>. All names are case-insensitive. The default parameters are used.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The transform.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException"><see cref="ColorTransformRequest.Source"/> is set; the built-in provider reads no definitions.</exception>
    /// <exception cref="ArgumentException">The display, view or look name is not one listed above.</exception>
    public IColorTransform CreateTransform(ColorTransformRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (!string.IsNullOrEmpty(request.Source))
        {
            throw new NotSupportedException("The built-in AgX provider does not read transform definitions; leave ColorTransformRequest.Source null.");
        }

        if (!string.IsNullOrEmpty(request.View) && !Is(request.View, "AgX"))
        {
            throw new ArgumentException($"The built-in provider offers only the AgX view, not '{request.View}'.", nameof(request));
        }

        DisplayEncoding display = string.IsNullOrEmpty(request.Display) || Is(request.Display, "sRGB")
            ? DisplayEncoding.Srgb
            : Is(request.Display, "Display P3") || Is(request.Display, "DisplayP3")
                ? DisplayEncoding.DisplayP3
                : throw new ArgumentException($"The built-in provider supports the displays 'sRGB' and 'Display P3', not '{request.Display}'.", nameof(request));

        AgxLook look = string.IsNullOrEmpty(request.Look) || Is(request.Look, "None")
            ? AgxLook.None
            : Is(request.Look, "Punchy")
                ? AgxLook.Punchy
                : throw new ArgumentException($"The built-in provider supports the looks 'None' and 'Punchy', not '{request.Look}'.", nameof(request));

        return new AgxColorTransform(AgxParameters.Default, look, display);
    }

    /// <summary>Creates an AgX transform from options.</summary>
    /// <param name="options">The options; <see langword="null"/> means defaults.</param>
    /// <returns>The transform.</returns>
    public IColorTransform CreateTransform(AgxOptions options) => new AgxColorTransform(options);

    private static bool Is(string value, string name) => string.Equals(value.Trim(), name, StringComparison.OrdinalIgnoreCase);
}
