namespace Hm.Messaging.Abstractions;

/// <summary>Provides controlled creation of error codes owned by an external catalog.</summary>
/// <remarks>
/// <para>Derive a sealed catalog with a private constructor and static read-only <see cref="ErrorCode" />
/// properties initialized through <see cref="Create" />. Catalogs can live in external assemblies without
/// registration or changes to Core. The concrete catalog type supplies identity; callers cannot choose
/// another catalog's identity. No Core catalog members are inherited.</para>
/// <para>Use <c>{ComponentName}ErrorCodeCatalog</c> for official components; this naming convention is
/// recommended for third parties. Values should be stable English <c>UPPER_SNAKE_CASE</c> names.
/// No domain prefix, custom equality implementation, or provider base class is required.
/// Reuse <see cref="CoreErrorCodeCatalog" /> codes directly when their meanings apply.</para>
/// </remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
/// using Hm.Messaging.Abstractions;
///
/// namespace ConsumerExamples;
///
/// // Illustrative catalog in a consumer assembly, not an official provider catalog.
/// public sealed class ExampleErrorCodeCatalog : ErrorCodeCatalog
/// {
///     private ExampleErrorCodeCatalog() { }
///
///     public static ErrorCode InvalidContent { get; } =
///         new ExampleErrorCodeCatalog().Create("INVALID_CONTENT");
///
///     public static ErrorCode ProviderNotFound { get; } = CoreErrorCodeCatalog.ProviderNotFound;
/// }
/// </code>
/// </example>
/// <seealso cref="ErrorCode" />
/// <seealso cref="CoreErrorCodeCatalog" />
public abstract class ErrorCodeCatalog
{
    /// <summary>Initializes a catalog that can create codes with its concrete type as their identity.</summary>
    protected ErrorCodeCatalog() { }

    /// <summary>Creates an immutable code owned by this instance's concrete catalog type.</summary>
    /// <param name="value">A stable nonblank code string, preserved without normalization.</param>
    /// <returns>A new code equal to other codes created by the same catalog type with the same ordinal value.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value" /> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="value" /> is empty or whitespace-only.</exception>
    /// <remarks>This nonvirtual method captures catalog identity. Identical values from different catalog
    /// types remain unequal. Reusing a Core code directly preserves its Core identity.</remarks>
    protected ErrorCode Create(string value)
    {
        return ErrorCode.Create(value, GetType());
    }
}
