using System.Globalization;
using Hm.Messaging.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hm.Messaging;

/// <summary>Registers Core singletons and returns a fluent builder for external provider registrations.</summary>
/// <remarks>Registration validates configuration immediately without constructing a temporary container.
/// Provider identities are checked later when IMessaging is resolved; at least one provider is required.
/// Only one Core registration is permitted per service collection. Providers must be registered as
/// thread-safe singletons through native DI. Discovery is available; both SendAsync overloads currently
/// throw <see cref="NotSupportedException" /> and do not invoke providers.</remarks>
public static class MessagingServiceCollectionExtensions
{
    /// <summary>Registers Core with a fixed concurrency limit of one, RoundRobin admission, and no configuration subscription.</summary>
    /// <param name="services">The native collection to configure.</param>
    /// <returns>A builder exposing the same collection for fluent provider registration.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> is null.</exception>
    /// <exception cref="InvalidOperationException">IMessaging is already registered.</exception>
    /// <example>
    /// <code>
    /// using Hm.Messaging;
    /// using Microsoft.Extensions.DependencyInjection;
    /// var services = new ServiceCollection();
    /// IMessagingBuilder builder = services.AddHmMessaging();
    /// // Register at least one external singleton IMessagingProvider before resolving IMessaging.
    /// </code>
    /// </example>
    public static IMessagingBuilder AddHmMessaging(this IServiceCollection services)
    {
        EnsureUnregistered(services);
        return Register(services, 1, SchedulingStrategy.RoundRobin);
    }

    /// <summary>Registers Core using a normalized copy of fixed consumer options.</summary>
    /// <param name="services">The native collection to configure.</param>
    /// <param name="configureOptions">An action executed once before any Core descriptors are added.</param>
    /// <returns>A fluent builder; later mutations of the supplied options object have no effect on Core.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> or <paramref name="configureOptions" /> is null.</exception>
    /// <exception cref="InvalidOperationException">IMessaging is already registered.</exception>
    /// <exception cref="OptionsValidationException">The requested concurrency limit is negative or the scheduling strategy is undefined.</exception>
    /// <remarks>Zero normalizes to one; values above 32 normalize to 32. The default is one if the action
    /// does not assign a value. RoundRobin is the default strategy; undefined enum values are rejected. No configuration is monitored. Exceptions raised by the action propagate
    /// unchanged, and Core adds no service descriptors if configuration fails.</remarks>
    /// <example>
    /// <code>
    /// using Hm.Messaging;
    /// using Microsoft.Extensions.DependencyInjection;
    /// var services = new ServiceCollection();
    /// IMessagingBuilder builder = services.AddHmMessaging(options => options.MaxConcurrentSends = 10);
    /// </code>
    /// </example>
    public static IMessagingBuilder AddHmMessaging(this IServiceCollection services, Action<MessagingOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureOptions);
        EnsureUnregistered(services);
        var options = new MessagingOptions();
        configureOptions(options);
        (_, int value, _) = MessagingConfiguration.InitialValue(
            options.MaxConcurrentSends.ToString(CultureInfo.InvariantCulture), MessagingConfiguration.Key);
        return Register(services, value, MessagingConfiguration.ValidateStrategy(options.SchedulingStrategy));
    }

    /// <summary>Registers Core with initial validation and optional dynamic configuration result notifications.</summary>
    /// <param name="services">The native collection to configure.</param>
    /// <param name="configuration">Any configuration root or section containing MaxConcurrentSends and an optional SchedulingStrategy.
    /// Dynamic changes require the source to emit reload notifications.</param>
    /// <param name="onConfigurationChangeResult">An optional consumer callback receiving an immutable list of immutable results once per observed reload
    /// with changed raw values or observable strategy-key presence. Only changed properties are included. Initial registration normalization
    /// sends a single-result list; singleton initialization is silent.
    /// Null disables notifications, not monitoring.</param>
    /// <returns>A fluent builder using the same collection; its dynamic monitor is owned and disposed by DI.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> or <paramref name="configuration" /> is null.</exception>
    /// <exception cref="InvalidOperationException">IMessaging is already registered.</exception>
    /// <exception cref="OptionsValidationException">The registration-time value is missing, null, blank,
    /// nonconvertible, outside the signed integer range, or negative. No callback or partial Core registration
    /// occurs. A supplied strategy must be a case-insensitive RoundRobin or Sequential name, not numeric text
    /// or a null value whose key is exposed by the configuration provider.</exception>
    /// <exception cref="MessagingException">The initial normalization callback throws. The code is
    /// <see cref="CoreErrorCodeCatalog.UnexpectedFailure" /> and InnerException preserves the original cause.</exception>
    /// <remarks>
    /// <para>MaxConcurrentSends and SchedulingStrategy are read relative to the supplied configuration. Zero normalizes to one;
    /// positive integers above 32 normalize to 32. Initial valid values are silent. Initial normalization
    /// is reported before registering services with PreviousValue null. Missing concurrency never uses a default.
    /// Missing initial strategy uses RoundRobin; a provider-visible strategy key with a null value is invalid.
    /// Presence is determined through IConfiguration.GetChildren when the value is null. A provider that hides
    /// the key and returns null cannot be distinguished from an absent property through this abstraction.</para>
    /// <para>Registration and singleton initialization are separate validation boundaries. On first IMessaging
    /// resolution, the monitor subscribes and validates current values as a fresh, silent baseline before
    /// publishing its scheduler. Valid or normalized baseline values initialize the effective limit without
    /// callback or replay of earlier changes. A reload racing baseline reads requires a fresh baseline. An invalid baseline throws OptionsValidationException and releases
    /// the subscription. The supplied configuration remains consumer-owned and is never disposed by Core.
    /// The consumer may correct configuration and retry resolution; no application termination
    /// is requested by Core.</para>
    /// <para>After initialization, each reload reads configuration outside internal locks and compares raw values
    /// before conversion. Strategy comparison also includes observable key presence, so introducing an explicit
    /// null after initial absence reports rejection while retaining the last valid strategy. Repeated unchanged
    /// text and presence are ignored. Each changed property is validated independently;
    /// invalid or removed runtime properties retain their last valid effective values and report rejection,
    /// while other valid changes still apply. An initially absent strategy is monitored for later introduction.
    /// Effective changes are adopted atomically through one synchronized scheduler update; unchanged effective
    /// state causes no scheduler update. Notifications use invariant text while internal configuration remains typed.
    /// EffectiveValue records adoption, not completion of an ongoing strategy transition; later valid values recover normally. Unlike invalid initialization, rejection does not throw an options validation exception.
    /// Core never rewrites configuration and cannot repair source-level reload failures.</para>
    /// <para>State is applied before grouped FIFO callbacks, which run one at a time outside internal locks.
    /// A blocked callback does not hold Core locks, but synchronous source notification chains can still delay
    /// delivery of later reloads, including with Microsoft's JSON file provider. Keep callbacks brief.
    /// Core cannot apply changes the source has not delivered. Consumer exceptions are wrapped as above
    /// and propagated on the reload/drain context; pending notices are discarded without rollback or retries.
    /// Later changes can still be processed. Configuration infrastructure may wrap the propagated exception.
    /// Consumers must handle their own callback exceptions; a catch around registration does not catch later failures.</para>
    /// <para>Disposal unsubscribes and discards pending notices without waiting for a callback already claimed
    /// for execution, which may finish afterwards. No later callbacks or configuration updates are admitted. Internal scheduling supports RoundRobin and Sequential
    /// admission, dynamic strategy transitions, and per-call cancellation; the registered Core service does not execute public sending or provider routing.</para>
    /// </remarks>
    /// <example>
    /// <code>
    /// using System;
    /// using Hm.Messaging;
    /// using Microsoft.Extensions.Configuration;
    /// using Microsoft.Extensions.DependencyInjection;
    ///
    /// namespace ConfigurationExamples;
    /// public static class Registration
    /// {
    ///     public static IMessagingBuilder Configure(IServiceCollection services, IConfiguration configuration)
    ///     {
    ///         return services.AddHmMessaging(configuration.GetSection("Application:Messaging"),
    ///             results =>
    ///             {
    ///                 foreach (ConfigurationChangeResult result in results)
    ///                 {
    ///                     Console.WriteLine($"{result.OptionPath}: {result.Status}, effective {result.EffectiveValue}");
    ///                 }
    ///             });
    ///     }
    /// }
    /// </code>
    /// </example>
    public static IMessagingBuilder AddHmMessaging(this IServiceCollection services, IConfiguration configuration,
        Action<IReadOnlyList<ConfigurationChangeResult>>? onConfigurationChangeResult = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        EnsureUnregistered(services);
        string? requested = configuration[MessagingConfiguration.Key];
        string path = MessagingConfiguration.OptionPath(configuration);
        (ConfigurationChangeStatus status, int value, string? reason) = MessagingConfiguration.InitialValue(requested, path);
        (string? requestedStrategy, bool strategyPresent) = MessagingConfiguration.ReadStrategy(configuration);
        SchedulingStrategy strategy = MessagingConfiguration.InitialStrategy(requestedStrategy, strategyPresent,
            MessagingConfiguration.OptionPath(configuration, MessagingConfiguration.StrategyKey));
        if (status == ConfigurationChangeStatus.Normalized && onConfigurationChangeResult is not null)
        {
            MessagingConfiguration.Notify(onConfigurationChangeResult,
                Array.AsReadOnly([new ConfigurationChangeResult(path, null, requested, MessagingConfiguration.Text(value), status, reason)]));
        }
        return Register(services, value, strategy, configuration, onConfigurationChangeResult);
    }

    private static void EnsureUnregistered(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IMessaging)))
        {
            throw new InvalidOperationException("HM Messaging has already been registered in this service collection.");
        }
    }

    private static MessagingBuilder Register(IServiceCollection services, int initialValue, SchedulingStrategy strategy,
        IConfiguration? configuration = null, Action<IReadOnlyList<ConfigurationChangeResult>>? callback = null)
    {
        EnsureUnregistered(services);
        if (configuration is null)
        {
            _ = services.AddSingleton(_ => new SendScheduler(initialValue, strategy));
        }
        else
        {
            _ = services.AddSingleton(_ => new MessagingConfigurationMonitor(configuration, callback));
            _ = services.AddSingleton(provider => provider.GetRequiredService<MessagingConfigurationMonitor>().Scheduler);
        }
        _ = services.AddSingleton<IMessaging>(provider =>
        {
            var messaging = new Internal.Messaging(provider.GetServices<IMessagingProvider>());
            // Dynamic limit resolution first completes monitor initialization; neither is cached on failure.
            _ = provider.GetRequiredService<SendScheduler>();
            return messaging;
        });
        return new MessagingBuilder(services);
    }
}
