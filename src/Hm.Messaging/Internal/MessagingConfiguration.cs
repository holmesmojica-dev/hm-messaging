using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Hm.Messaging.Internal;

internal static class MessagingConfiguration
{
    internal const string Key = nameof(MessagingOptions.MaxConcurrentSends);

    internal static string OptionPath(IConfiguration configuration)
    {
        return configuration is IConfigurationSection section ? ConfigurationPath.Combine(section.Path, Key) : Key;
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

    internal static void Notify(Action<ConfigurationChangeResult> callback, ConfigurationChangeResult result)
    {
        try
        {
            callback(result);
        }
        catch (Exception exception)
        {
            throw new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure,
                "The onConfigurationChangeResult callback failed.", exception);
        }
    }
}
