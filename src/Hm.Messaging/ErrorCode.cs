namespace Hm.Messaging;

/// <summary>Provides an immutable error identity owned by a concrete error-code catalog.</summary>
/// <remarks>
/// <para>Derive a sealed catalog with a private constructor and static, read-only properties of that
/// concrete type. No registration or modification of Core is needed. Values should be stable English
/// <c>UPPER_SNAKE_CASE</c> names; that convention is not a validation grammar.</para>
/// <para>Equality requires the same concrete runtime type and ordinal, case-sensitive value. Values are
/// preserved without normalization. Identical strings in different catalogs are different codes.
/// Equal codes work as dictionary keys and set elements; hash codes are not persistent identifiers.</para>
/// </remarks>
/// <example>
/// <code>
/// using System;
/// using Hm.Messaging;
///
/// namespace ErrorCodeExamples;
///
/// public static class CodeExample
/// {
///     public static void Inspect()
///     {
///         ErrorCode code = ExampleErrorCode.InvalidContent;
///         Console.WriteLine(code == ExampleErrorCode.InvalidContent); // True
///         Console.WriteLine(code != MessagingErrorCode.NullRequest); // True
///         Console.WriteLine(code.Value); // INVALID_CONTENT
///     }
/// }
///
/// // Illustrative extension, not an official provider catalog.
/// public sealed class ExampleErrorCode : ErrorCode
/// {
///     private ExampleErrorCode(string value) : base(value) { }
///     public static ExampleErrorCode InvalidContent { get; } = new("INVALID_CONTENT");
/// }
/// </code>
/// </example>
/// <seealso cref="MessagingErrorCode" />
/// <seealso cref="ValidationError.Code" />
/// <seealso cref="MessageError.Code" />
public abstract class ErrorCode : IEquatable<ErrorCode>
{
    /// <summary>Initializes a code while retaining its exact textual value.</summary>
    /// <param name="value">A stable, nonblank code owned by the derived catalog.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="value" /> is empty or whitespace-only.</exception>
    protected ErrorCode(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>Gets the textual code without trimming, case conversion, or Unicode normalization.</summary>
    /// <value>The original, nonblank code string.</value>
    public string Value { get; }

    /// <summary>Compares this code with another catalog code.</summary>
    /// <param name="other">The code to compare, or null.</param>
    /// <returns>True only for a non-null code with the same runtime type and ordinally equal value.</returns>
    public bool Equals(ErrorCode? other)
    {
        return other is not null && GetType() == other.GetType() &&
            string.Equals(Value, other.Value, StringComparison.Ordinal);
    }

    /// <summary>Compares an object using the equality mechanism owned by Core.</summary>
    /// <param name="obj">The object to compare, or null.</param>
    /// <returns>True only when <paramref name="obj" /> is an equal code of the same concrete type.</returns>
    public sealed override bool Equals(object? obj)
    {
        return obj is ErrorCode other && Equals(other);
    }

    /// <summary>Returns a hash consistent with concrete-type and ordinal-value equality.</summary>
    /// <returns>A hash combining the runtime type and value; unequal codes may still share a hash.</returns>
    public sealed override int GetHashCode()
    {
        return HashCode.Combine(GetType(), StringComparer.Ordinal.GetHashCode(Value));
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
    /// <returns>True for two nulls or equal codes of the same concrete type; otherwise, false.</returns>
    public static bool operator ==(ErrorCode? left, ErrorCode? right)
    {
        return left is null ? right is null : left.Equals(right);
    }

    /// <summary>Determines whether two codes differ by concrete type, value, or nullness.</summary>
    /// <param name="left">The first code, or null.</param>
    /// <param name="right">The second code, or null.</param>
    /// <returns>The inverse of <c>==</c>.</returns>
    public static bool operator !=(ErrorCode? left, ErrorCode? right)
    {
        return !(left == right);
    }
}
