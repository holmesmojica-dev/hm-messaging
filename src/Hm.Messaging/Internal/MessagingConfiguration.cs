using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Hm.Messaging.Internal;

internal static class MessagingConfiguration
{
    internal const string Key = nameof(MessagingOptions.MaxConcurrentSends);
    internal const string StrategyKey = nameof(MessagingOptions.SchedulingStrategy);

    internal static string OptionPath(IConfiguration configuration, string key = Key)
    {
        return configuration is IConfigurationSection section ? ConfigurationPath.Combine(section.Path, key) : key;
    }

    internal static (ConfigurationChangeStatus Status, int? Value, string? Reason) Evaluate(string? requested)
    {
        if (!int.TryParse(requested, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
        {
            return (ConfigurationChangeStatus.Rejected, null, "The value must be a nonempty, convertible 32-bit integer.");
        }

        if (value < 0)
        {
            return (ConfigurationChangeStatus.Rejected, null, "The concurrency limit cannot be negative.");
        }

        int effective = Math.Clamp(value, 1, 32);
        return effective == value
            ? (ConfigurationChangeStatus.Accepted, effective, null)
            : (ConfigurationChangeStatus.Normalized, effective, "The concurrency limit was normalized to the supported range of 1 through 32.");
    }

    internal static (ConfigurationChangeStatus Status, int Value, string? Reason) InitialValue(string? requested, string path)
    {
        (ConfigurationChangeStatus status, int? value, string? reason) = Evaluate(requested);
        return value is int effective ? (status, effective, reason)
            : throw new OptionsValidationException(Options.DefaultName, typeof(MessagingOptions), [$"{path}: {reason}"]);
    }

    internal static (ConfigurationChangeStatus Status, SchedulingStrategy? Value, string? Reason) EvaluateStrategy(string? requested)
    {
        SchedulingStrategy? match = Enum.GetValues<SchedulingStrategy>()
            .Select(value => (SchedulingStrategy?)value)
            .FirstOrDefault(value => string.Equals(requested, value.ToString(), StringComparison.OrdinalIgnoreCase));
        return match is SchedulingStrategy strategy
            ? (ConfigurationChangeStatus.Accepted, strategy, null)
            : (ConfigurationChangeStatus.Rejected, null, "The value must be RoundRobin or Sequential; numeric representations are not supported.");
    }

    internal static (string? Value, bool Present) ReadStrategy(IConfiguration configuration)
    {
        string? value = configuration[StrategyKey];
        bool present = value is not null || configuration.GetChildren()
            .Any(section => string.Equals(section.Key, StrategyKey, StringComparison.OrdinalIgnoreCase));
        return (value, present);
    }

    internal static SchedulingStrategy InitialStrategy(string? requested, bool present, string path)
    {
        if (!present) { return SchedulingStrategy.RoundRobin; }
        (_, SchedulingStrategy? value, string? reason) = EvaluateStrategy(requested);
        return value ?? throw new OptionsValidationException(Options.DefaultName, typeof(MessagingOptions), [$"{path}: {reason}"]);
    }

    internal static SchedulingStrategy ValidateStrategy(SchedulingStrategy strategy)
    {
        return Enum.IsDefined(strategy) ? strategy
            : throw new OptionsValidationException(Options.DefaultName, typeof(MessagingOptions), [$"{StrategyKey}: The strategy must be a defined SchedulingStrategy value."]);
    }

    internal static string Text(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    internal static void Notify(Action<IReadOnlyList<ConfigurationChangeResult>> callback, IReadOnlyList<ConfigurationChangeResult> results)
    {
        try
        {
            callback(results);
        }
        catch (Exception exception)
        {
            throw new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure,
                "The onConfigurationChangeResult callback failed.", exception);
        }
    }
}
