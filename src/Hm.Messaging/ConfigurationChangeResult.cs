namespace Hm.Messaging;

/// <summary>Reports an immutable snapshot of one observed Core configuration change.</summary>
/// <remarks>Only dynamic registration supplies these results to an optional consumer callback.
/// Registration-time valid values are silent; registration-time normalizations are reported and invalid
/// values throw an options validation exception. The later singleton initialization baseline is always
/// silent, including normalization, and invalid initialization also throws. After initialization, observed
/// runtime changes report individual statuses in one immutable collection per reload.
/// Strategy adoption is reported after the scheduler accepts configuration, without waiting for a transition.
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
    internal ConfigurationChangeResult(string optionPath, string? previousValue, string? requestedValue,
        string effectiveValue, ConfigurationChangeStatus status, string? reason)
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

    /// <summary>Gets the effective option value before this observation.</summary>
    /// <value>The previous effective value as an invariant integer or canonical strategy name; null only for registration-time normalization.</value>
    public string? PreviousValue { get; }

    /// <summary>Gets the unmodified textual configuration value observed by Core.</summary>
    /// <value>The original text, including invalid text; null when the key is missing or has no value.</value>
    public string? RequestedValue { get; }

    /// <summary>Gets the effective option value after processing this observation.</summary>
    /// <value>A culture-independent integer or canonical strategy name; the previous value when rejected.</value>
    public string EffectiveValue { get; }

    /// <summary>Gets whether Core accepted, normalized, or rejected the requested value.</summary>
    /// <value>The individual property outcome of conversion, validation, and normalization.</value>
    public ConfigurationChangeStatus Status { get; }

    /// <summary>Gets the explanation of a normalization or rejection.</summary>
    /// <value>An English explanation for normalized or rejected values; it may be null for acceptance.</value>
    public string? Reason { get; }
}
