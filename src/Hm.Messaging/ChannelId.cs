namespace Hm.Messaging;

/// <summary>Identifies a messaging channel by an immutable, nonblank string.</summary>
/// <remarks>
/// Equality is ordinal and case-sensitive. Accepted values are preserved without trimming,
/// case conversion, or Unicode normalization. This type does not register or define channels.
/// Reverse-domain namespace names such as <c>com.example.channels.alpha</c> are recommended to reduce
/// accidental collisions, but are not a validation rule. Dots establish no hierarchy or prefix matching.
/// Example values are illustrative only; Core defines no channel identifiers. Concrete identifiers and
/// their usage examples belong to their corresponding packages.
/// As a reference type, its default value is <see langword="null" />, not an invalid identifier instance.
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
///
/// var first = ChannelId.Create("com.example.channels.alpha");
/// var second = ChannelId.Create("com.example.channels.alpha");
/// bool sameChannel = first == second; // true
/// string channelName = first.Value; // "com.example.channels.alpha"
/// </code>
/// </example>
/// <seealso cref="IMessagePayload.ChannelId" />
public sealed class ChannelId : IEquatable<ChannelId>
{
    private ChannelId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>Creates a channel identifier while preserving the supplied string exactly.</summary>
    /// <param name="value">A nonempty string containing at least one non-whitespace character.</param>
    /// <returns>A channel identifier whose <see cref="Value" /> equals the supplied string.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value" /> is <see langword="null" />.</exception>
    /// <exception cref="ArgumentException"><paramref name="value" /> is empty or contains only whitespace.</exception>
    public static ChannelId Create(string value)
    {
        return new ChannelId(value);
    }

    /// <summary>Gets the channel name supplied to <see cref="Create" />.</summary>
    /// <value>The original, nonblank string, without normalization.</value>
    public string Value { get; }

    /// <summary>Compares this identifier with another channel identifier.</summary>
    /// <param name="other">The identifier to compare, or <see langword="null" />.</param>
    /// <returns><see langword="true" /> when both values are ordinally equal; otherwise, <see langword="false" />.</returns>
    public bool Equals(ChannelId? other)
    {
        return other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return obj is ChannelId other && Equals(other);
    }

    /// <summary>Returns a hash code consistent with ordinal, case-sensitive equality.</summary>
    /// <returns>A hash code for <see cref="Value" />; equal identifiers produce equal hash codes.</returns>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(Value);
    }

    /// <summary>Compares two channel identifiers by value, including nullable references.</summary>
    /// <param name="left">The first identifier, or <see langword="null" />.</param>
    /// <param name="right">The second identifier, or <see langword="null" />.</param>
    /// <returns><see langword="true" /> for two null references or ordinally equal values; otherwise, <see langword="false" />.</returns>
    public static bool operator ==(ChannelId? left, ChannelId? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>Determines whether two channel identifiers differ by value or nullness.</summary>
    /// <param name="left">The first identifier, or <see langword="null" />.</param>
    /// <param name="right">The second identifier, or <see langword="null" />.</param>
    /// <returns>The inverse of equality: <see langword="true" /> when the identifiers differ.</returns>
    public static bool operator !=(ChannelId? left, ChannelId? right)
    {
        return !(left == right);
    }
}
