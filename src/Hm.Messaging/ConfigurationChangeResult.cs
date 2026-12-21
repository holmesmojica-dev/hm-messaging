namespace Hm.Messaging;

/// <summary>Reports an immutable snapshot of one observed Core configuration change.</summary>
/// <remarks>Only dynamic registration supplies these results to an optional consumer callback.
/// Registration-time valid values are silent; registration-time normalizations are reported and invalid
/// values throw an options validation exception. The later singleton initialization baseline is always
/// silent, including normalization, and invalid initialization also throws. After initialization, observed
/// runtime changes report all three statuses after processing.
/// A result is informational and cannot alter or roll back the applied configuration.</remarks>
/// <example>
/// <code>
/// using System;
/// using Hm.Messaging;
///
/// namespace ConfigurationResultExamples;
/// public static class Diagnostics
/// {
///     public static void Report(ConfigurationChangeResult result)
///     {
///         Console.WriteLine($"{result.OptionPath}: {result.PreviousValue} -> {result.RequestedValue}");
///         Console.WriteLine($"{result.Status}: effective {result.EffectiveValue}; {result.Reason}");
///     }
/// }
/// </code>
/// </example>
/// <seealso cref="ConfigurationChangeStatus" />
/// <seealso cref="MessagingOptions.MaxConcurrentSends" />
public sealed class ConfigurationChangeResult
{
    internal ConfigurationChangeResult(string optionPath, int? previousValue, string? requestedValue,
        int effectiveValue, ConfigurationChangeStatus status, string? reason)
    {
        OptionPath = optionPath;
        PreviousValue = previousValue;
        RequestedValue = requestedValue;
        EffectiveValue = effectiveValue;
        Status = status;
        Reason = reason;
    }

    /// <summary>Gets the configuration location that produced this result.</summary>
    /// <value>The full option path for a supplied section, or the relative option key for a supplied root.</value>
    public string OptionPath { get; }

    /// <summary>Gets the effective concurrency limit before this observation.</summary>
    /// <value>The previous effective limit; null only for an initial normalization during registration.</value>
    public int? PreviousValue { get; }

    /// <summary>Gets the unmodified textual configuration value observed by Core.</summary>
    /// <value>The original text, including invalid text; null when the key is missing or has no value.</value>
    public string? RequestedValue { get; }

    /// <summary>Gets the effective limit after processing this observation.</summary>
    /// <value>An integer from one through 32; the previous limit when the observation was rejected.</value>
    public int EffectiveValue { get; }

    /// <summary>Gets whether Core accepted, normalized, or rejected the requested value.</summary>
    /// <value>The outcome of conversion, validation, and normalization.</value>
    public ConfigurationChangeStatus Status { get; }

    /// <summary>Gets the explanation of a normalization or rejection.</summary>
    /// <value>An English explanation for normalized or rejected values; it may be null for acceptance.</value>
    public string? Reason { get; }
}
