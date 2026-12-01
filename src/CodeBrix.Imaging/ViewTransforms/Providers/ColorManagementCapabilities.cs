using System;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.Imaging.ViewTransforms.Providers;

/// <summary>
/// A snapshot of the registered colour-management providers and their availability, from
/// <see cref="ColorManagement.GetCapabilities"/>.
/// </summary>
public sealed class ColorManagementCapabilities
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="providers">The provider entries, built-in first.</param>
    /// <exception cref="ArgumentNullException"><paramref name="providers"/> is <see langword="null"/>.</exception>
    public ColorManagementCapabilities(IReadOnlyList<ColorProviderInfo> providers)
        => this.Providers = providers ?? throw new ArgumentNullException(nameof(providers));

    /// <summary>Gets every registered provider, the built-in AgX provider first.</summary>
    public IReadOnlyList<ColorProviderInfo> Providers { get; }

    /// <summary>Gets a value indicating whether at least one external (non-built-in) provider is registered and available.</summary>
    public bool HasAvailableExternalProvider => this.Providers.Any(p => !p.IsBuiltIn && p.IsAvailable);

    /// <summary>Finds a provider entry by identifier (case-insensitive).</summary>
    /// <param name="providerId">The provider identifier.</param>
    /// <returns>The entry, or <see langword="null"/> when no such provider is registered.</returns>
    public ColorProviderInfo Find(string providerId)
        => this.Providers.FirstOrDefault(p => string.Equals(p.Id, providerId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets a value indicating whether the identified provider is registered and available.</summary>
    /// <param name="providerId">The provider identifier.</param>
    /// <returns><see langword="true"/> when the provider can currently create transforms.</returns>
    public bool IsAvailable(string providerId) => this.Find(providerId)?.IsAvailable == true;

    /// <inheritdoc/>
    public override string ToString() => "ColorManagement: " + string.Join(" | ", this.Providers);
}
