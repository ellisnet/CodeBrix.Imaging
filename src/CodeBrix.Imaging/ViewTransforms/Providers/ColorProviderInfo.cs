namespace CodeBrix.Imaging.ViewTransforms.Providers;

/// <summary>
/// One entry of a <see cref="ColorManagementCapabilities"/> report: a registered provider and its state.
/// </summary>
public sealed class ColorProviderInfo
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="id">The provider identifier.</param>
    /// <param name="name">The provider name.</param>
    /// <param name="isBuiltIn">Whether this is the built-in provider.</param>
    /// <param name="isAvailable">Whether the provider can currently create transforms.</param>
    /// <param name="detail">The provider's state description; may be <see langword="null"/>.</param>
    public ColorProviderInfo(string id, string name, bool isBuiltIn, bool isAvailable, string detail)
    {
        this.Id = id;
        this.Name = name;
        this.IsBuiltIn = isBuiltIn;
        this.IsAvailable = isAvailable;
        this.Detail = detail;
    }

    /// <summary>Gets the provider identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the provider name.</summary>
    public string Name { get; }

    /// <summary>Gets a value indicating whether this is the built-in provider.</summary>
    public bool IsBuiltIn { get; }

    /// <summary>Gets a value indicating whether the provider could create transforms when the report was taken.</summary>
    public bool IsAvailable { get; }

    /// <summary>Gets the provider's state description, or <see langword="null"/>.</summary>
    public string Detail { get; }

    /// <inheritdoc/>
    public override string ToString()
        => $"{this.Id} ({(this.IsBuiltIn ? "built-in" : this.IsAvailable ? "available" : "unavailable")}{(string.IsNullOrEmpty(this.Detail) ? string.Empty : ": " + this.Detail)})";
}
