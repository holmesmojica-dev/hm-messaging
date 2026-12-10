namespace Hm.Messaging;

/// <summary>Identifies an error by its originating catalog and exact textual value.</summary>
/// <remarks>
/// <para>Codes are immutable and cannot be constructed or inherited by consumers. Use
/// <see cref="CoreErrorCodeCatalog" /> for Core meanings or derive a catalog from
/// <see cref="Abstractions.ErrorCodeCatalog" /> in another assembly to declare independent meanings.</para>
/// <para>Equality requires the same originating catalog type and an ordinal, case-sensitive
/// <see cref="Value" />. Identical text from different catalogs is unequal, even though every code has
/// this same runtime type. Values are preserved without trimming or normalization. Prefer stable English
/// <c>UPPER_SNAKE_CASE</c> names; this convention is not a validation grammar.</para>
/// <para>Equal codes work as dictionary keys and set elements. Hashes are not persistent identifiers,
/// and <see cref="Value" /> alone does not encode catalog identity. Serialization is outside this contract.</para>
/// </remarks>
/// <example>
/// <code>
/// using System;
/// using System.Collections.Generic;
/// using Hm.Messaging;
///
/// ErrorCode code = CoreErrorCodeCatalog.ProviderNotFound;
/// Console.WriteLine(code == CoreErrorCodeCatalog.ProviderNotFound); // True
/// Console.WriteLine(code != CoreErrorCodeCatalog.ChannelMismatch); // True
/// Console.WriteLine(code.Equals(CoreErrorCodeCatalog.ProviderNotFound)); // True
/// ErrorCode? absent = null;
/// Console.WriteLine(code == absent); // False
/// Console.WriteLine(absent == null); // True
/// var descriptions = new Dictionary&lt;ErrorCode, string&gt; { [code] = "Provider not registered." };
/// Console.WriteLine(descriptions[CoreErrorCodeCatalog.ProviderNotFound]);
/// var codes = new HashSet&lt;ErrorCode&gt; { code, CoreErrorCodeCatalog.ProviderNotFound };
/// Console.WriteLine(codes.Count); // 1
/// </code>
/// </example>
/// <seealso cref="Abstractions.ErrorCodeCatalog" />
/// <seealso cref="ValidationError.Code" />
/// <seealso cref="MessageError.Code" />
/// <seealso cref="MessagingException.Code" />
public sealed class ErrorCode : IEquatable<ErrorCode>
{
    private readonly Type catalogType;

    private ErrorCode(string value, Type catalogType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        ArgumentNullException.ThrowIfNull(catalogType);
        Value = value;
        this.catalogType = catalogType;
    }

    /// <summary>Gets the textual code without trimming, case conversion, or Unicode normalization.</summary>
    /// <value>The original nonblank string; compare codes rather than strings to retain catalog identity.</value>
    public string Value { get; }

    internal static ErrorCode Create(string value, Type catalogType)
    {
        return new ErrorCode(value, catalogType);
    }

    /// <summary>Compares this code with another catalog code.</summary>
    /// <param name="other">The code to compare, or null.</param>
    /// <returns>True only for a non-null code with the same originating catalog type and ordinally equal value.</returns>
    public bool Equals(ErrorCode? other)
    {
        return other is not null && catalogType == other.catalogType &&
            string.Equals(Value, other.Value, StringComparison.Ordinal);
    }

    /// <summary>Compares an object using the equality mechanism owned by Core.</summary>
    /// <param name="obj">The object to compare, or null.</param>
    /// <returns>True only when <paramref name="obj" /> is a code with the same originating catalog and ordinal value.</returns>
    public override bool Equals(object? obj)
    {
        return obj is ErrorCode other && Equals(other);
    }

    /// <summary>Returns a hash consistent with originating-catalog and ordinal-value equality.</summary>
    /// <returns>A hash combining the catalog type and value; unequal codes may still share a hash.</returns>
    public override int GetHashCode()
    {
        return HashCode.Combine(catalogType, StringComparer.Ordinal.GetHashCode(Value));
    }

    /// <summary>Returns the textual representation for display or inspection.</summary>
    /// <returns>The exact string exposed by <see cref="Value" />.</returns>
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Compares two codes, including null references.</summary>
    /// <param name="left">The first code, or null.</param>
    /// <param name="right">The second code, or null.</param>
    /// <returns>True for two nulls or codes with equal catalog identities and values; otherwise, false.</returns>
    public static bool operator ==(ErrorCode? left, ErrorCode? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>Determines whether two codes differ by originating catalog, value, or nullness.</summary>
    /// <param name="left">The first code, or null.</param>
    /// <param name="right">The second code, or null.</param>
    /// <returns>The inverse of <c>==</c>.</returns>
    public static bool operator !=(ErrorCode? left, ErrorCode? right)
    {
        return !(left == right);
    }
}
