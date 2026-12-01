namespace CodeBrix.Imaging.ViewTransforms.Providers;

/// <summary>
/// What happens when a requested provider is not registered, is unavailable, or fails to create the transform.
/// </summary>
public enum ExternalProviderPolicy
{
    /// <summary>
    /// Fall back to the built-in AgX transform. The fallback is never silent: the resolved transform's
    /// <see cref="ColorTransformTag"/> (and the tag on every image it produces) records it and the reason.
    /// </summary>
    PreferExternal = 0,

    /// <summary>Throw a <see cref="ColorManagementException"/>; a substitute transform is never used.</summary>
    RequireExternal = 1,
}
