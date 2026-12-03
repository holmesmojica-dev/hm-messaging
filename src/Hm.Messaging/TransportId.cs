namespace Hm.Messaging;

/// <summary>Identifies a messaging transport by an immutable, nonblank string.</summary>
/// <remarks>
/// Values are caller-supplied, never randomly generated. Equality is ordinal and case-sensitive.
/// Accepted values are preserved without trimming,
/// case conversion, or Unicode normalization. Multiple provider instances of one transport may share this identity; no transports are predefined.
/// Reverse-domain namespace names such as <c>org.example.transports.primary</c> are recommended to reduce
/// accidental collisions, but are not a validation rule. Names are independent of <see cref="ChannelId" />;
/// dots establish no hierarchy or prefix matching.
/// Example values are illustrative only; concrete transport identifiers and provider-specific examples
/// belong to their corresponding packages. No relationship is inferred from channel or transport names.
/// As a reference type, its default value is <see langword="null" />, not an invalid identifier instance.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// var first = TransportId.Create("org.example.transports.primary");
/// var second = TransportId.Create("org.example.transports.primary");
/// bool sameTransport = first == second; // true
/// string transportName = first.Value; // "org.example.transports.primary"
/// </code>
/// </example>
/// <seealso cref="MessageRequest.TransportId" />
public sealed class TransportId : IEquatable<TransportId>
{
    private TransportId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>Creates a transport identifier while preserving the supplied string exactly.</summary>
    /// <param name="value">A nonempty string containing at least one non-whitespace character.</param>
    /// <returns>A transport identifier whose <see cref="Value" /> equals the supplied string.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value" /> is <see langword="null" />.</exception>
    /// <exception cref="ArgumentException"><paramref name="value" /> is empty or contains only whitespace.</exception>
    public static TransportId Create(string value)
    {
        return new TransportId(value);
    }

    /// <summary>Gets the transport name supplied to <see cref="Create" />.</summary>
    /// <value>The original, nonblank string, without normalization.</value>
    public string Value { get; }

    /// <summary>Compares this identifier with another transport identifier.</summary>
    /// <param name="other">The identifier to compare, or <see langword="null" />.</param>
    /// <returns><see langword="true" /> when both values are ordinally equal; otherwise, <see langword="false" />.</returns>
    public bool Equals(TransportId? other)
    {
        return other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return obj is TransportId other && Equals(other);
    }

    /// <summary>Returns a hash code consistent with ordinal, case-sensitive equality.</summary>
    /// <returns>A hash code for <see cref="Value" />; equal identifiers produce equal hash codes.</returns>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(Value);
    }

    /// <summary>Compares two transport identifiers by value, including nullable references.</summary>
    /// <param name="left">The first identifier, or <see langword="null" />.</param>
    /// <param name="right">The second identifier, or <see langword="null" />.</param>
    /// <returns><see langword="true" /> for two null references or ordinally equal values; otherwise, <see langword="false" />.</returns>
    public static bool operator ==(TransportId? left, TransportId? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>Determines whether two transport identifiers differ by value or nullness.</summary>
    /// <param name="left">The first identifier, or <see langword="null" />.</param>
    /// <param name="right">The second identifier, or <see langword="null" />.</param>
    /// <returns>The inverse of equality: <see langword="true" /> when the identifiers differ.</returns>
    public static bool operator !=(TransportId? left, TransportId? right)
    {
        return !(left == right);
    }
}
