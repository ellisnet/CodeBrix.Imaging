// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;

namespace CodeBrix.Imaging.Metadata.Profiles.Icc; //Was previously: namespace SixLabors.ImageSharp.Metadata.Profiles.Icc;

/// <summary>
/// The data of an ICC tag entry
/// </summary>
public abstract class IccTagDataEntry : IEquatable<IccTagDataEntry>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="IccTagDataEntry"/> class.
    /// TagSignature will be <see cref="IccProfileTag.Unknown"/>
    /// </summary>
    /// <param name="signature">Type Signature</param>
    protected IccTagDataEntry(IccTypeSignature signature)
        : this(signature, IccProfileTag.Unknown)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="IccTagDataEntry"/> class.
    /// </summary>
    /// <param name="signature">Type Signature</param>
    /// <param name="tagSignature">Tag Signature</param>
    protected IccTagDataEntry(IccTypeSignature signature, IccProfileTag tagSignature)
    {
        this.Signature = signature;
        this.TagSignature = tagSignature;
    }

    /// <summary>
    /// Gets the type Signature
    /// </summary>
    public IccTypeSignature Signature { get; }

    /// <summary>
    /// Gets or sets the tag Signature
    /// </summary>
    public IccProfileTag TagSignature { get; set; }

    /// <summary>
    /// Creates a shallow copy of this entry that carries another tag signature and shares this entry's data.
    /// </summary>
    /// <param name="tagSignature">The tag signature of the copy</param>
    /// <returns>The copy</returns>
    internal IccTagDataEntry WithTagSignature(IccProfileTag tagSignature)
    {
        var copy = (IccTagDataEntry)this.MemberwiseClone();
        copy.TagSignature = tagSignature;
        return copy;
    }

    /// <inheritdoc/>
    public override bool Equals(object obj)
    {
        return obj is IccTagDataEntry entry && this.Equals(entry);
    }

    /// <inheritdoc/>
    public virtual bool Equals(IccTagDataEntry other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return this.Signature == other.Signature;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => this.Signature.GetHashCode();
}