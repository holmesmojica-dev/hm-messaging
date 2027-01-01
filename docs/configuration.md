# Configuration

Use this guide to register Core and manage its concurrency and scheduling options. Examples reference Core
and the native DI/configuration packages supplied by the application. See [providers](providers.md) for a
complete provider and [architecture](architecture.md#configuration-state-and-monitoring) for implementation details.

## Registration

Core provides registration, provider identity validation, immutable discovery, and fixed or dynamic
configuration through native .NET DI. All public APIs in this section are in `Hm.Messaging`.
`IMessagingBuilder.Services` exposes the original `IServiceCollection` for provider extensions.

`AddHmMessaging` has three overloads, each returning `IMessagingBuilder`:

- `AddHmMessaging(IServiceCollection services)`: fixed default limit of one and RoundRobin admission.
- `AddHmMessaging(IServiceCollection services, Action<MessagingOptions> configureOptions)`: a fixed normalized copy.
- `AddHmMessaging(IServiceCollection services, IConfiguration configuration, Action<IReadOnlyList<ConfigurationChangeResult>>? onConfigurationChangeResult = null)`:
  an initially validated value and optional reload monitoring supplied by the configuration source.

The extension syntax supplies the first parameter through `services`. A null collection, action, or configuration
throws `ArgumentNullException`; a null callback is supported. A pre-existing `IMessaging` registration causes
`InvalidOperationException` immediately for every overload. Use a different service collection for another
independent Core instance.

Register at least one external singleton provider before resolving IMessaging; see [provider registration](providers.md#provider-identity-and-registration).

The built-in `IMessaging` currently implements `GetProviders()` only. Both `SendAsync` overloads throw
`NotSupportedException` immediately and invoke no provider. See [the messaging interface](providers.md#messaging-interface) before attempting to send.

### Default configuration

```csharp
using Hm.Messaging;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
IMessagingBuilder builder = services.AddHmMessaging(); // Fixed at 1; no subscription.
```

### Fixed configuration

Host applications normally supply the native DI and configuration packages. Standalone consumers need
`Microsoft.Extensions.DependencyInjection`; examples constructing a configuration root also need
`Microsoft.Extensions.Configuration`. Core depends on their abstractions and on native options/primitives.

```csharp
using Hm.Messaging;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
MessagingOptions? captured = null;
IMessagingBuilder builder = services.AddHmMessaging(options =>
{
    options.MaxConcurrentSends = 50; // Normalized to 32 before service registration.
    options.SchedulingStrategy = SchedulingStrategy.Sequential;
    captured = options;
});
captured!.MaxConcurrentSends = 7; // Core retains its fixed copy of 32.
```

`MessagingOptions` is sealed, with mutable `int MaxConcurrentSends` (initially one) and
`SchedulingStrategy SchedulingStrategy` (initially RoundRobin). Assignment itself does not validate or update Core.
The action runs once during registration; an exception it throws propagates unchanged without adding partial
Core descriptors. The normalized copy is fixed, even if the action reads from an `IConfiguration`.
See the rules below for option validation.

### Conversion, validation, and normalization

The concurrency option uses these rules at registration, singleton initialization, and runtime:

| Requested value | Outcome |
| --- | --- |
| Integer 1 through 32 | Accepted without adjustment. |
| 0 | Normalized to 1. |
| Positive integer greater than 32, up to `int.MaxValue` | Normalized to 32. |
| Negative integer | Rejected. |
| Missing/null, empty/whitespace, noninteger text, decimal text, or overflow beyond `int` | Rejected. |

Text uses invariant-culture `int.TryParse` with integer styles. Surrounding whitespace and a leading sign are
accepted when an integer can be parsed, but raw text is retained for comparison and reporting. Core never
rewrites the configuration source. The default of one applies only to the default/action overloads, never as
a fallback for missing `IConfiguration` values.

During `AddHmMessaging`, any invalid option causes `OptionsValidationException` identifying its path, before
adding Core services or invoking callbacks, even if another option would normalize. Valid initial values are
silent. Initial normalization invokes the optional callback once before adding services, with
`PreviousValue = null`; a callback exception also prevents partial registration. See
[callback error handling](#configuration-results-callbacks-exceptions-and-disposal).

### Strategy configuration

The default/action overloads use RoundRobin unless a defined strategy is assigned. For IConfiguration,
MaxConcurrentSends is mandatory initially. A missing SchedulingStrategy defaults to RoundRobin; a supplied
value must exactly name `RoundRobin` or `Sequential`, ignoring case. Empty text, surrounding whitespace,
numeric strings such as `"0"` or `"1"`, combined names, and unknown values are invalid. Typed options must
contain a defined enum value. Strategy values are never normalized.

An explicit null strategy is invalid when the provider exposes its key through `IConfiguration.GetChildren()`.
If the provider hides the key and returns null, the abstraction cannot distinguish it from absence, so the
initial default applies. Runtime presence changes follow the reload rules below.

```json
{
  "MaxConcurrentSends": 4,
  "SchedulingStrategy": "Sequential"
}
```

### Dynamic configuration, chosen sections, and recovery

Pass any root or section; Core reads the relative `MaxConcurrentSends` and `SchedulingStrategy` keys. No section name or hierarchy
is reserved. Only the `IConfiguration` overload monitors reloads, including when the callback is omitted.
The source must actually emit reload notifications. Editing a value without a notification does not promise
an update, and source-level errors such as malformed JSON can prevent any notification from reaching Core.

These examples accept configuration owned by the application and are independent of any particular host:

```csharp
using Hm.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicRegistrationExamples;
public static class Registration
{
    public static IMessagingBuilder WithoutNotifications(IServiceCollection services, IConfiguration root)
    {
        return services.AddHmMessaging(root.GetSection("Application:Messaging"));
    }

    public static IMessagingBuilder WithNotifications(IServiceCollection services, IConfiguration root)
    {
        return services.AddHmMessaging(root.GetSection("Application:Messaging"), ConsumerDiagnostics.Report);
    }
}

public static class ConsumerDiagnostics
{
    public static void Report(System.Collections.Generic.IReadOnlyList<ConfigurationChangeResult> results)
    {
        try
        {
            // Diagnostics belong to the consumer; Core has no internal logging dependency.
            foreach (ConfigurationChangeResult result in results)
            {
                System.Console.WriteLine($"{result.OptionPath}: {result.PreviousValue} -> {result.RequestedValue}; " +
                    $"{result.Status}, effective {result.EffectiveValue}, {result.Reason}");
            }
        }
        catch (System.Exception failure)
        {
            // The consumer chooses how to handle its own diagnostic failures.
            System.Console.Error.WriteLine(failure.Message);
        }
    }
}
```

Dynamic monitoring starts when `IMessaging` is first resolved. Core subscribes before reading a fresh
initialization baseline, which may differ from registration-time values. That baseline is silent, including
normalization; changes before initialization are not replayed. Invalid baseline values throw
`OptionsValidationException` from `GetRequiredService<IMessaging>()`. Core releases the failed subscription
and caches no partial monitor or scheduler, so correcting configuration permits another resolution attempt
without duplicate subscriptions or callbacks. Core does not terminate the application itself.

After initialization, reloads follow these rules, whether or not a callback is supplied:

- Compare each option's raw text ordinally before conversion, validation, and normalization. Strategy comparison
  also includes observable key presence. Unchanged observations do nothing, including no scheduler update or notification.
- Validate changed properties independently. Apply valid changes while retaining the last valid effective value
  for invalid, null, or removed properties, including section removal. Rejection reports `Rejected` rather than
  throwing `OptionsValidationException`; monitoring stays active and a later valid value recovers normally.
- Observe strategy changes even if that key was initially absent. Introducing a visible null key, or removing
  it again, reports `Rejected` despite both requested values being null. Repeating the same presence and text does not notify.
- Adopt changed effective values through one synchronized scheduler update, preventing an intermediate
  limit/strategy combination. Different raw text can notify without updating the scheduler: `40` to `50`
  reports Normalized at 32; `0` to `1` reports Accepted at 1; `Sequential` to `sequential` reports Accepted as Sequential.

Repeated invalid text or absence does not notify when unrelated sections reload. A different invalid value
produces a new rejection. To restore a limit of one, explicitly set 1 (or 0, which normalizes to 1).
[Configuration results](#configuration-results-callbacks-exceptions-and-disposal) describe the grouped notifications.

The following method demonstrates runtime recovery using an application-owned root built exclusively with
an in-memory configuration provider and an external provider factory. Reloading this root preserves the
values assigned in memory. The provider is used only for registration/discovery; no sends are attempted:

```csharp
using System;
using Hm.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConfigurationRecoveryExamples;
public static class Recovery
{
    public static void Inspect(Func<IServiceProvider, IMessagingProvider> createProvider)
    {
        IConfigurationRoot root = new ConfigurationBuilder()
            .AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>
            {
                ["MaxConcurrentSends"] = "10"
            }).Build();
        using IDisposable rootLifetime = (IDisposable)root;
        var services = new ServiceCollection();
        services.AddHmMessaging(root, results =>
        {
            foreach (ConfigurationChangeResult result in results)
            {
                Console.WriteLine($"{result.OptionPath}: {result.Status}, effective {result.EffectiveValue}");
            }
        });
        services.AddSingleton(createProvider);
        using ServiceProvider container = services.BuildServiceProvider();
        IMessaging messaging = container.GetRequiredService<IMessaging>();
        Console.WriteLine(messaging.GetProviders().Count);

        root["MaxConcurrentSends"] = "invalid";
        root.Reload(); // Rejected; retain 10.
        root["MaxConcurrentSends"] = null;
        root.Reload(); // Rejected; retain 10 and keep observing.
        root["MaxConcurrentSends"] = "20";
        root["SchedulingStrategy"] = "Sequential";
        root.Reload(); // One callback containing both changed properties; concurrency 20 and Sequential.
        root["MaxConcurrentSends"] = "50";
        root.Reload(); // Normalized; effective 32.
    } // Container disposal unsubscribes the internal monitor.
}
```

Assigning through an arbitrary `IConfigurationRoot` does not guarantee persistence to its underlying source
or preservation across reloads. File-based providers can replace in-memory assignments when reloaded. For file-based recovery,
update the actual source and wait for the provider to deliver its corrected value; see the JSON example below.

### Initialization errors and real JSON reload sources

For standalone file-based configuration, the consumer also references
`Microsoft.Extensions.Configuration.Json`. The source owns its file-watching behavior; Core only uses
`IConfiguration` reload tokens. The following example accepts an external singleton provider factory and a
path to an application-owned JSON file containing `MaxConcurrentSends` at the root:

```csharp
using System;
using Hm.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JsonConfigurationExamples;
public static class Application
{
    public static void Inspect(string appsettingsPath, Func<IServiceProvider, IMessagingProvider> createProvider)
    {
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .AddJsonFile(appsettingsPath, optional: false, reloadOnChange: true).Build();
        try
        {
            var services = new ServiceCollection();
            try
            {
                services.AddHmMessaging(configuration); // Registration-time Fail Fast validation.
            }
            catch (OptionsValidationException failure)
            {
                Console.Error.WriteLine($"Invalid registration configuration: {failure.Message}");
                throw;
            }
            services.AddSingleton(createProvider);
            using ServiceProvider container = services.BuildServiceProvider();
            IMessaging messaging;
            try
            {
                messaging = container.GetRequiredService<IMessaging>(); // Fresh initialization baseline.
            }
            catch (OptionsValidationException failure)
            {
                Console.Error.WriteLine($"Invalid initialization baseline: {failure.Message}");
                // The consumer chooses whether/how to correct configuration and retry.
                configuration["MaxConcurrentSends"] = "10";
                configuration["SchedulingStrategy"] = "RoundRobin";
                messaging = container.GetRequiredService<IMessaging>(); // Retry with a valid baseline.
            }
            Console.WriteLine(messaging.GetProviders().Count); // Discovery only; sending remains unavailable.
        }
        finally { (configuration as IDisposable)?.Dispose(); }
    }
}
```

This illustrative correction sets the consumer-owned configuration value in memory; it does not persist an
edit to JSON. For a persistent correction, update the file and wait for the source to load it before retrying.
The same initialization and runtime rules apply to all sources that deliver reload notifications.

### Configuration results, callbacks, exceptions, and disposal

`ConfigurationChangeResult` is sealed and immutable, with exactly these read-only properties:

| Property | Meaning |
| --- | --- |
| `string OptionPath` | Full path for a supplied section, or the relative key for a root. |
| `string? PreviousValue` | Previous effective value as an invariant integer or canonical strategy name; null only for normalization during registration. |
| `string? RequestedValue` | Unmodified observed text; null for a missing key or null value. |
| `string EffectiveValue` | Adopted configuration: an invariant integer from 1 through 32 or canonical strategy name. It does not mean a scheduling transition has finished. |
| `ConfigurationChangeStatus Status` | Accepted without adjustment, Normalized into range, or Rejected while retaining the last valid effective value. |
| `string? Reason` | English normalization/rejection explanation; optional for Accepted. |

The optional `Action<IReadOnlyList<ConfigurationChangeResult>>` receives one immutable list per reload with
observed changes, containing one immutable result per changed property. Unchanged properties are excluded;
MaxConcurrentSends precedes SchedulingStrategy when both change. The [reload rules](#dynamic-configuration-chosen-sections-and-recovery)
define which observations produce results. Initial normalization uses the same collection-based contract.

Effective state is adopted before notifications. Callbacks execute serially in FIFO processing order outside
Core locks and may inspect Core state or trigger another reload. A blocked callback does not prevent
independently delivered root notifications from updating state and queueing results.

However, synchronous source notification chains can delay later reloads. With Microsoft's JSON file provider
and `reloadOnChange`, a blocked callback can hold the chain while a second physical file-change token fires
without the new value being loaded or delivered. Core cannot apply undelivered changes and supplies no polling,
timers, background workers, or asynchronous dispatch workaround. Sources may also group writes: FIFO orders
observed results, not file writes. Keep callbacks brief and handle consumer failures locally.

Callback exceptions are wrapped in `MessagingException` with `CoreErrorCodeCatalog.UnexpectedFailure`, the
original `InnerException`, and `onConfigurationChangeResult` identified in the English message. Applied state
is not rolled back. A runtime failure interrupts the drain and discards pending notices without retries or
replaying them; later changes can still be processed if the application continues.

Registration-time callback failures propagate from `AddHmMessaging`. Runtime failures propagate on the reload
or queue-drain context and configuration infrastructure may wrap them further, for example in `AggregateException`.
A catch around registration cannot catch later failures. Core supplies no global exception handler or process
termination guarantee; consumers must handle callback failures where they occur. Without a callback there is
no notification work. Handle initial validation and callback failures as follows:

```csharp
using System;
using Hm.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ConfigurationFailureExamples;
public static class Registration
{
    public static IMessagingBuilder Configure(IServiceCollection services, IConfiguration configuration)
    {
        try
        {
            return services.AddHmMessaging(configuration, results =>
            {
                foreach (ConfigurationChangeResult result in results) { Console.WriteLine(result.Status); }
            });
        }
        catch (OptionsValidationException failure)
        {
            Console.Error.WriteLine(failure.Message); // Missing or invalid initial option.
            throw;
        }
        catch (MessagingException failure)
        {
            Console.Error.WriteLine(failure.InnerException?.Message); // Initial normalization callback failed.
            throw;
        }
    }
}
```

DI owns the dynamic monitor. Disposing the container cancels its subscription, discards queued notices, and
prevents further observations, limit updates, and callback claims. A callback already claimed for execution
may complete after disposal; disposal does not wait for it. Repeated disposal is safe. The supplied
configuration root remains consumer-owned.

## Concurrency and scheduling

`MessagingOptions.MaxConcurrentSends` controls one shared capacity pool within a DI container. Choose a limit
suitable for your providers: the supported maximum of 32 does not guarantee their capacity. These options
configure internal scheduling; they do not enable the registered Core service's unsupported send methods.

| SchedulingStrategy | Admission guarantee |
| --- | --- |
| RoundRobin (default) | Eligible logical calls receive turns and use all available capacity. New calls join the end; remaining operations requeue. There is no cross-call execution or completion ordering guarantee. |
| Sequential | Calls are selected FIFO by original arrival. Only one call runs operations at a time, with concurrency up to the shared limit inside that call. The next call waits until all operations of the current call terminate, including faulted operations. |

Call ordering is not operation completion ordering: operations within the selected Sequential call may finish
in any order. Individual faults do not stop later eligible operations or calls. Decreasing capacity preserves
active reservations and blocks new admission until capacity is available; increasing it exposes more capacity.

Changing RoundRobin to Sequential suspends new admission until all already admitted operations reach terminal
states. Pending operations, completed outcomes, and tokens are retained; scheduling then resumes by original
call arrival. Changing Sequential to RoundRobin applies immediately without waiting for active operations.
The latest valid strategy prevails: switching back to RoundRobin during a drain cancels only the transition,
never the operations. Changes require no restart. `ConfigurationChangeResult.EffectiveValue` reports strategy
adoption, not completion of this transition.

External providers must be thread-safe singletons and cooperate with the cancellation tokens passed directly
to their own `SendAsync`. Acceptance cannot be rolled back. No automatic retries, idempotency, or deduplication
are supplied. See [scheduler architecture](architecture.md#send-scheduler) for internal operation cancellation and
[provider cancellation](providers.md#provider-responsibilities-and-direct-calls) for direct provider calls.
