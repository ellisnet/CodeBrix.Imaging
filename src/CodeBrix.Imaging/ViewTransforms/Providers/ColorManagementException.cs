using System;

namespace CodeBrix.Imaging.ViewTransforms.Providers;

/// <summary>
/// Thrown when a requested colour-management provider cannot supply the requested transform and the policy is
/// <see cref="ExternalProviderPolicy.RequireExternal"/>.
/// </summary>
public sealed class ColorManagementException : Exception
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="providerId">The identifier of the requested provider.</param>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The provider's own exception, if any.</param>
    public ColorManagementException(string providerId, string message, Exception innerException = null)
        : base(message, innerException)
        => this.ProviderId = providerId;

    /// <summary>Gets the identifier of the requested provider.</summary>
    public string ProviderId { get; }
}
