using System.Collections.Generic;

namespace CodeBrix.Imaging.ViewTransforms.Providers;

/// <summary>
/// Asks a provider for a view transform. Only <see cref="ProviderId"/> is required; what the other values mean is up
/// to the provider (for example, a provider backed by a colour-management configuration file reads the file path from
/// <see cref="Source"/> and selects a display, view and look by name).
/// </summary>
public sealed record ColorTransformRequest
{
    /// <summary>Gets the identifier of the provider that should create the transform (see <see cref="IColorManagementProvider.Id"/>).</summary>
    public string ProviderId { get; init; }

    /// <summary>Gets where the provider finds its transform definition, such as a configuration file or folder path; may be <see langword="null"/>.</summary>
    public string Source { get; init; }

    /// <summary>Gets the name of the target display (for example "sRGB" or "Display P3"); may be <see langword="null"/> for the provider's default.</summary>
    public string Display { get; init; }

    /// <summary>Gets the name of the view (for example "AgX"); may be <see langword="null"/> for the provider's default.</summary>
    public string View { get; init; }

    /// <summary>Gets the name of an optional look (for example "Punchy"); <see langword="null"/> for none.</summary>
    public string Look { get; init; }

    /// <summary>Gets provider-specific extra settings; may be <see langword="null"/>.</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; }

    /// <inheritdoc/>
    public override string ToString()
        => $"{this.ProviderId}: source={this.Source ?? "(default)"}, display={this.Display ?? "(default)"}, view={this.View ?? "(default)"}, look={this.Look ?? "(none)"}";
}
