# Hm.Messaging

<p align="center">
  <img src="https://raw.githubusercontent.com/holmesmojica-dev/hm-messaging/main/icon.png" alt="HM Messaging logo" width="128" height="128" />
</p>

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=holmesmojica-dev_hm-messaging-core&metric=alert_status&branch=main)](https://sonarcloud.io/summary/overall?id=holmesmojica-dev_hm-messaging-core&branch=main)
[![Code Coverage](https://sonarcloud.io/api/project_badges/measure?project=holmesmojica-dev_hm-messaging-core&metric=coverage&branch=main)](https://sonarcloud.io/summary/overall?id=holmesmojica-dev_hm-messaging-core&branch=main)
[![License](https://img.shields.io/badge/license-MIT-green.svg)](https://github.com/holmesmojica-dev/hm-messaging/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)

HM Messaging Core is a channel-agnostic .NET library for immutable messaging contracts, provider registration,
configuration, and provider discovery. Concrete channels, transports, and providers belong in external packages.
Public sending orchestration is unavailable: both built-in `IMessaging.SendAsync` overloads throw `NotSupportedException`.

## Requirements and package identity

The library targets .NET 10 and uses C# 14. The assembly and root namespace are `Hm.Messaging`;
the NuGet package identity is `HDev.Hm.Messaging.Core`. `HDev` is only part of the package name.
There is no released package to install. To use the source in a .NET 10 project, reference
`src/Hm.Messaging/Hm.Messaging.csproj` from your checkout. See the
[development setup](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/development-setup.md) for building locally.

## Getting started

Register Core once in a native .NET service collection. The default concurrency limit is one and the default strategy is RoundRobin:

```csharp
using Hm.Messaging;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
IMessagingBuilder builder = services.AddHmMessaging(); // Fixed at 1; no subscription.
```

This registers Core, not a provider. Before resolving `IMessaging`, register at least one external
`IMessagingProvider` as a singleton. The complete [provider example](#developing-and-registering-an-external-provider)
shows fluent registration, direct DI registration, container ownership, and working provider discovery.
Use `GetProviders()` to inspect immutable metadata; do not call Core `SendAsync` expecting delivery.

### Guide

- [Registration and configuration](#provider-registration-and-configuration)
- [Identifiers and requests](#identifiers-and-message-contracts)
- [Provider discovery](#provider-discovery)
- [Validation and errors](#validation-and-error-contracts)
- [Message results](#message-results)
- [Concurrency and cancellation](#concurrency-and-cancellation)
- [Provider development](#provider-contracts)
- [Current limitations](#current-functionality-and-limitations)

## Provider registration and configuration

Core provides registration, provider identity validation, immutable discovery, and fixed or dynamic
configuration through native .NET DI. All public APIs in this section are in `Hm.Messaging`.
`IMessagingBuilder.Services` exposes the original `IServiceCollection`; its implementation is internal.

`AddHmMessaging` has three overloads, each returning `IMessagingBuilder`:

- `AddHmMessaging(IServiceCollection services)`: fixed default limit of one and RoundRobin admission.
- `AddHmMessaging(IServiceCollection services, Action<MessagingOptions> configureOptions)`: a fixed normalized copy.
- `AddHmMessaging(IServiceCollection services, IConfiguration configuration, Action<IReadOnlyList<ConfigurationChangeResult>>? onConfigurationChangeResult = null)`:
  an initially validated value and optional reload monitoring supplied by the configuration source.

The extension syntax supplies the first parameter through `services`. A null collection, action, or configuration
throws `ArgumentNullException`; a null callback is supported. A pre-existing `IMessaging` registration causes
`InvalidOperationException` immediately for every overload. Use a different service collection for another
independent Core instance. No temporary `ServiceProvider` is built while registering.

At least one `IMessagingProvider` must be registered before resolving `IMessaging`. Core validates the provider
collection at singleton construction: a null collection throws `ArgumentNullException`; an empty collection,
null provider, missing identity, or duplicate ProviderId value throws `InvalidOperationException`. Channel and
transport identities must also be non-null. Duplicate identity detection is independent of provider type.
A nonempty explicit GUID can be preserved using `ProviderId.Create(Guid)`; `Guid.Empty` is rejected at creation.
Use separate configured instances with distinct IDs, even when their type, channel, and transport are identical.
Retain the ID supplied to registration for later request addressing; registration extensions return the builder,
not an ID. Provider IDs are neither assigned nor replaced by Core.

Core and its internal configuration and scheduling services are singletons registered by factories.
Register providers and their dependencies as thread-safe singletons as well. Native DI owns objects
created by its factories and disposes them with the container; consumers retain responsibility for instances
registered directly with `AddSingleton(instance)` and for configuration roots they supply. The monitor never
owns or disposes the consumer's `IConfiguration`. Independent containers have independent Core state.

The built-in `IMessaging` currently implements `GetProviders()` only. Both `SendAsync` overloads throw
`NotSupportedException` immediately and invoke no provider. Routing and public request orchestration are deferred. See [current limitations](#current-functionality-and-limitations) before attempting to send.

### Fixed configuration

The fixed-options example registers Core; add at least one external singleton provider before resolving
`IMessaging` (see the complete [external provider example](#developing-and-registering-an-external-provider)).
Native host applications normally supply the standard DI and configuration packages. Standalone consumers need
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
Undefined enum values cause `OptionsValidationException` during registration. Omitting assignment in the action retains one. The action runs once during
registration; an exception it throws propagates unchanged and Core adds no partial service descriptors.
Fixed configuration never subscribes, even if the action reads values from an `IConfiguration`.

### Conversion, validation, and normalization

Initial and dynamic configuration share the same conversion and normalization rules:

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

Invalid initial values cause `OptionsValidationException` in `AddHmMessaging` before adding Core services,
without calling the callback. The failures identify the option path. Initial valid values do not notify the
consumer. An initial normalization invokes the optional callback once before adding services; its snapshot
has `PreviousValue = null`. An exception from that callback prevents partial registration as described below.

### Strategy configuration

The default/action overloads use RoundRobin unless a defined strategy is assigned. For IConfiguration,
MaxConcurrentSends is mandatory initially. A missing SchedulingStrategy defaults to RoundRobin; a supplied
value must exactly name `RoundRobin` or `Sequential`, ignoring case. Empty text, surrounding whitespace,
numeric strings such as `"0"` or `"1"`, combined names, and unknown values are rejected with
`OptionsValidationException`. Strategy values are not normalized. An invalid initial property prevents all
Core registration and callbacks, even when another initial property would normalize.

An explicitly configured null strategy is also invalid when the provider exposes its key, as .NET 10's
in-memory and JSON providers do. Core distinguishes that visible key from an absent property through
IConfiguration child sections. If a provider hides the key and returns null, the abstraction cannot distinguish
that value from absence, so the initial default applies. At runtime, introducing a visible null key after initial
absence reports Rejected and preserves the last valid strategy. Removal also preserves that strategy.

```json
{
  "MaxConcurrentSends": 4,
  "SchedulingStrategy": "Sequential"
}
```

Initial valid configuration is silent. Initial concurrency normalization notifies once with an immutable
single-result collection and PreviousValue null. First singleton resolution revalidates both properties as
a fresh silent baseline; normalization there never invokes the callback. See the recovery examples below.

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

Registration and singleton initialization are separate Fail Fast boundaries. `AddHmMessaging` validates
registration-time configuration and preserves its normalization-notification behavior. Dynamic monitoring
becomes active when `IMessaging` is first resolved; the monitor subscribes before reading both values outside internal locks and synchronizing
validation and baseline publication. This current value is a fresh initialization baseline, not a replay of
runtime changes. A valid or normalized baseline initializes the scheduler's effective limit and strategy silently,
including when values changed since registration. Earlier changes are not replayed and initialization alone never
invokes the callback.

An invalid initialization baseline propagates `OptionsValidationException` from `GetRequiredService<IMessaging>()`.
Core releases the failed monitor's subscription and does not cache a partially initialized monitor or scheduler.
If the consumer handles the exception, corrects configuration, and resolves again, initialization can succeed
without duplicate subscriptions or callbacks. Core does not explicitly terminate the application. Once
initialization succeeds, an invalid runtime change instead produces Rejected and retains the last valid
effective concurrency limit; it does not throw `OptionsValidationException`. Consumers must distinguish
and handle these boundaries.

Each reload reads both properties outside internal locks and compares their raw text ordinally under
synchronization, including invalid or missing values. Strategy comparison also includes observable key presence.
Unchanged text and strategy-key presence cause no conversion, validation,
normalization, state update, scheduler call, or notification. Distinct text produces a result when a callback
exists even if the effective option stays the same: 40 -> 50 reports Normalized at 32; 0 -> 1 reports Accepted
at 1; Sequential -> sequential reports Accepted with canonical text Sequential. Only changed effective limits
or strategies reach the scheduler, atomically when both change. A presence change between absent and explicit
null reports Rejected even though RequestedValue remains null; repeated unchanged absence or null does not notify.

At runtime an invalid value, deletion of a key/section, or null value retains the last valid effective
value for that property and reports Rejected; monitoring continues. Repeated invalid text or absence does not generate repeated notices
when unrelated sections reload. A different invalid value generates a new rejection. A later valid value
recovers normally. Set 1 explicitly to return to one (0 also normalizes to one).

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
                messaging = container.GetRequiredService<IMessaging>(); // Successful retry is supported.
            }
            Console.WriteLine(messaging.GetProviders().Count); // Discovery only; sending remains unavailable.
        }
        finally { (configuration as IDisposable)?.Dispose(); }
    }
}
```

This illustrative correction sets the consumer-owned configuration value in memory; it does not persist an
edit to JSON. Consumers that update the file must wait for their configuration source to load the corrected
value before retrying. Reload notifications received after successful initialization follow the runtime rules
above. Initial normalization during registration still notifies when a callback was supplied, but normalizing
the later singleton baseline is silent.

### Configuration results, callbacks, exceptions, and disposal

`ConfigurationChangeResult` is sealed and immutable, with exactly these read-only properties:

| Property | Meaning |
| --- | --- |
| `string OptionPath` | Full path for a supplied section, or the relative key for a root. |
| `string? PreviousValue` | Previous effective option value; null only for normalization during registration. |
| `string? RequestedValue` | Unmodified observed text; null for a missing key or null value. |
| `string EffectiveValue` | Adopted configuration: an invariant integer from 1 through 32 or canonical strategy name. It does not mean a scheduling transition has finished. |
| `ConfigurationChangeStatus Status` | Accepted without adjustment, Normalized into range, or Rejected while retaining the limit. |
| `string? Reason` | English normalization/rejection explanation; optional for Accepted. |

The callback is `Action<IReadOnlyList<ConfigurationChangeResult>>`. It receives one immutable collection per
reload with observed raw changes or changed strategy-key presence, containing one immutable result per changed property; unchanged properties
are excluded. Results list MaxConcurrentSends before SchedulingStrategy when both change. No callback runs
when neither raw values nor strategy-key presence changed. Previous and effective values use culture-independent canonical text;
requested values retain the original text. Internal validation and scheduler configuration remain strongly typed.

Both properties are validated independently. Valid changes apply even when the other property is rejected.
Rejected or removed runtime values retain their last valid effective values, including when a section disappears.
A strategy absent at initialization is still monitored and can be introduced later. Different raw text can notify
without changing effective state. The scheduler is updated only for effective changes, with both valid changes
from a reload applied in one synchronized update. A strategy notice reports adoption without waiting for a transition.

State is applied before grouped results are queued. One executor drains informative callbacks
in FIFO processing order outside internal locks; two callbacks never run simultaneously for one monitor.
A blocked callback does not hold Core's locks: independently delivered root notifications can still update
the effective limit and enqueue later notices. However, an upstream synchronous source can delay those
notifications. With Microsoft's JSON file provider and `reloadOnChange` enabled, a blocked consumer callback
holds its current provider notification chain: a second physical file-change token may fire while the provider
has not yet loaded or delivered the new value. Once the callback
returns, the provider can continue and Core processes the next observed value. Core's root-token adaptation
does not make the upstream file provider asynchronous.

Keep callbacks brief and handle consumer failures locally. The current design does not add background
workers, polling, timers, or asynchronous callback dispatch to circumvent this source limitation. Sources may
also group reloads; FIFO applies to observed results and does not promise one result per file write.
Callback code may inspect Core state or trigger another reload without running under an internal lock.

If the consumer callback throws, Core wraps it in `MessagingException` using
`CoreErrorCodeCatalog.UnexpectedFailure`, preserves the original `InnerException`, and identifies
`onConfigurationChangeResult` in the English message. The exception propagates; applied changes are not
rolled back. Runtime failure interrupts the current drain, discards all pending notices, and releases the
executor. It does not retry the failed callback or automatically recover discarded notices. If the application
continues, new changes can still be processed and notified. Without a callback there is no notification work.

Registration-time normalization callback failures propagate directly from registration. Initialization
validation failures propagate separately from first singleton resolution. Later callback exceptions originate on
a reload or queue-drain context and may be wrapped further by configuration infrastructure (for example in
`AggregateException`). A try/catch around `AddHmMessaging` does not catch later failures, and Core neither
guarantees process termination nor supplies a global exception handler. Consumers must control exceptions
inside their callbacks and decide how to log or report them. For initial validation and callback failures:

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
may complete after disposal; disposal does not wait for it. Repeated disposal is safe. Core never invokes
consumer code while holding its state/scheduler locks and does not hold locks while external sends execute.
The internal scheduler executes controlled operations without holding its lock; public provider sends remain unavailable.

The effective limit is shared within one DI instance. Increasing it makes capacity available; reducing it
limits new admission without cancelling active operations. The maximum of 32 does not guarantee any provider's
capacity; choose a value suitable for your providers. See [concurrency and cancellation](#concurrency-and-cancellation)
for the boundary between implemented internal scheduling and unavailable public sending.

## Identifiers and message contracts

These five public types live in `Hm.Messaging`. They model identity and request addressing criteria;
they do not register providers, discover instances, route, or send messages. XML documentation ships with
the assembly for IntelliSense. See [provider discovery](#provider-discovery) and
[message results](#message-results) for related contracts.

### Identifier factories and equality

| Contract | Responsibility and result |
| --- | --- |
| `ChannelId.Create(string value)` | Returns an immutable communication-channel identity with the exact supplied string in read-only `Value`. |
| `TransportId.Create(string value)` | Returns an immutable transport value relative to a channel, retaining the exact string in read-only `Value`. Logical identity is the pair of ChannelId and TransportId; multiple instances may share that pair. |
| `ProviderId.Create()` | Returns a new provider-instance identity with a generated, nonempty GUID in read-only `Value`. Retain the object for registration and addressing. |
| `ProviderId.Create(Guid value)` | Returns an immutable provider identity preserving a supplied nonempty GUID; use this for stable addressing across executions. |

All three are sealed classes with private constructors, `IEquatable<T>`, object equality, consistent
`GetHashCode`, `==`, and `!=`. `ProviderId.Create()` generates a new identity; `ProviderId.Create(Guid)`
preserves an explicit one and rejects `Guid.Empty` with `ArgumentException` (`value`). Reading or reusing an
identifier preserves it. Provider packages generate an ID once per configured instance when the consumer
omits one; Core does not overwrite identities declared by external providers. Duplicate values across
registered instances are rejected when the Core singleton is resolved, regardless of provider type.

Channel and transport values use ordinal, case-sensitive equality with no trimming, case conversion, or
Unicode normalization. Nonblank strings containing leading/trailing whitespace are preserved exactly.
Equal values of the same identifier type have equal hash codes and work as dictionary/set keys; unequal
values can still have hash collisions. Hash codes are for in-process collections, not persistent identities.
`default(ChannelId)`, `default(TransportId)`, and `default(ProviderId)` are null references, not usable instances.
An identifier differs from null; two null references compare equal with `==`.

Reverse-domain naming is recommended for ChannelId to minimize accidental collisions, for example
`com.example.channels.alpha`. TransportId is relative to that channel: values such as `primary` or `secondary`
require neither a reverse-domain prefix nor global uniqueness. Logical transport identity is the combination
of ChannelId and TransportId. Equal transport values in different channels do not denote one global transport;
`TransportId.Equals` itself still compares only its exact string value. Compare the channel as well when
identifying a logical transport. Multiple provider instances may share both channel and transport identifiers.
These values are invented, neutral examples, not predefined identifiers or a grammar enforced by Core.
Concrete identifiers and provider-specific usage belong in the corresponding packages. ChannelId and
TransportId remain separate types: text establishes no hierarchy, inheritance, or prefix-based routing.
Transport values are supplied explicitly and are never randomly generated.

### Payload and request contracts

`IMessagePayload` exposes only `ChannelId ChannelId { get; }`. It identifies the communication channel and
carries channel-specific information in consumer-owned implementations. Transport and provider selection
belong to MessageRequest so the same immutable payload can be reused with different addressing criteria.
Implementations must be immutable, including referenced state, and expose a stable, non-null channel.
The interface cannot enforce deep immutability; the request retains the original payload without copying it.

MessageRequest has a private constructor and four read-only properties: `Guid RequestId`,
`IMessagePayload Payload`, `ProviderId? ProviderId`, and `TransportId? TransportId`. It exposes no setters or
init accessors. The following are the only supported construction paths:

| Factory | Stored addressing criteria | Approved future routing semantics |
| --- | --- | --- |
| `MessageRequest.Create(payload)` | ProviderId and TransportId are null. | All registered providers matching the payload's ChannelId. |
| `MessageRequest.Create(payload, providerId)` | Supplied ProviderId; TransportId is null. | That specific provider, provided its ChannelId matches the payload's ChannelId. |
| `MessageRequest.Create(payload, transportId)` | Supplied TransportId; ProviderId is null. | All providers matching both the payload's ChannelId and the supplied TransportId. |

Every factory returns a new request with a generated nonempty RequestId and the original payload reference.
Reusing a request preserves RequestId; creating another request generates a new one even when sharing the
payload. Request identity provides neither idempotency nor deduplication and is not a delivery receipt.
There is no factory accepting both addressing identifiers, and no public assignment can combine them.

### Construction validation and exceptions

| Invalid input | Exact exception |
| --- | --- |
| Null `value` to ChannelId.Create or TransportId.Create | `ArgumentNullException`, parameter `value`. |
| Empty or whitespace-only channel/transport value | `ArgumentException`, parameter `value`. |
| Null payload to any MessageRequest.Create overload | `ArgumentNullException`, parameter `payload` (when any explicit identifier is valid). |
| Payload returning a null ChannelId | `ArgumentException`, parameter `payload`. |
| Typed null ProviderId passed to its overload | `ArgumentNullException`, parameter `providerId`. |
| Typed null TransportId passed to its overload | `ArgumentNullException`, parameter `transportId`. |

`MessageRequest.Create(payload, null)` is ambiguous at compile time because ProviderId and TransportId
are unrelated reference types. Casting null to either type selects an overload but still throws; use the
single-argument overload for channel addressing. Explicit identifier null guards run before common payload
validation in the two-argument overloads.

Construction validation checks structural invariants only. It does not check registration, provider/channel
compatibility, payload type compatibility, or provider-specific content. Those checks belong to future
routing and each selected provider's validation; construction success is not a sending guarantee.

### Create and reuse addressed requests

This complete .NET 10 console example references `src/Hm.Messaging/Hm.Messaging.csproj` and defines an
illustrative consumer-owned immutable payload. Core includes no concrete production payload or provider.
The generated provider identity can be retained for registration; no provider is registered by this code.

```csharp
using System;
using ConsumerExamples;
using Hm.Messaging;

var channel = ChannelId.Create("com.example.channels.alpha");
var primaryTransport = TransportId.Create("primary");
var secondaryTransport = TransportId.Create("secondary");
var providerA = ProviderId.Create();
IMessagePayload payload = new ExamplePayload(channel, "Sample content");

var allForChannel = MessageRequest.Create(payload);
var oneProvider = MessageRequest.Create(payload, providerA);
var viaPrimary = MessageRequest.Create(payload, primaryTransport);
var viaSecondary = MessageRequest.Create(payload, secondaryTransport);
MessageRequest reused = viaPrimary;
Console.WriteLine(reused.RequestId == viaPrimary.RequestId); // True
Console.WriteLine(oneProvider.ProviderId!.Value); // Retained provider identity.
Console.WriteLine(allForChannel.Payload.ChannelId.Value); // com.example.channels.alpha
Console.WriteLine(viaSecondary.TransportId!.Value); // secondary

namespace ConsumerExamples
{
    public sealed class ExamplePayload : IMessagePayload
    {
        public ExamplePayload(ChannelId channelId, string content)
        {
            ArgumentNullException.ThrowIfNull(channelId);
            ArgumentNullException.ThrowIfNull(content);
            ChannelId = channelId;
            Content = content;
        }

        public ChannelId ChannelId { get; }
        public string Content { get; }
    }
}
```

Consider the following registrations using neutral instance labels and illustrative values.
These labels do not denote concrete implementations or predefined identifiers:

| Provider instance | ChannelId | TransportId |
| --- | --- | --- |
| Instance A (the retained `providerA`) | `com.example.channels.alpha` | `primary` |
| Instance B (a separate ProviderId) | `com.example.channels.alpha` | `primary` |
| Instance C (a separate ProviderId) | `com.example.channels.alpha` | `secondary` |
| Instance D (a separate ProviderId) | `com.example.channels.alpha` | `secondary` |
| Instance E (a separate ProviderId) | `com.example.channels.alpha` | `tertiary` |

With the approved future routing semantics, `allForChannel` would select all five; `oneProvider` only Instance A;
`viaPrimary` Instances A and B; and `viaSecondary` Instances C and D. A request constructed with
`TransportId.Create("tertiary")` would select Instance E. None of these selections is
executed today: MessageRequest only records criteria and does not inspect concrete implementation types.

### Compare independent identifiers

```csharp
using System;
using Hm.Messaging;

var channel = ChannelId.Create("com.example.channels.alpha");
Console.WriteLine(channel == ChannelId.Create("com.example.channels.alpha")); // True
Console.WriteLine(channel == ChannelId.Create("com.example.channels.Alpha")); // False
Console.WriteLine(channel == ChannelId.Create("com.example.channels.alpha.variant")); // False; no prefix matching.
Console.WriteLine(channel == ChannelId.Create(" com.example.channels.alpha ")); // False; no trimming.
var transport = TransportId.Create("primary");
Console.WriteLine(transport == TransportId.Create("primary")); // True
Console.WriteLine(transport == TransportId.Create("primary.variant")); // False
var provider = ProviderId.Create();
ProviderId retained = provider;
Console.WriteLine(provider == retained); // True
```

## Provider discovery

`ProviderInfo` retains its three identifier references. Its constructor rejects any null identifier with
`ArgumentNullException`, naming `providerId`, `channelId`, or `transportId`. Identifier factories already
validate their values. Metadata construction neither registers an instance nor checks global uniqueness.
Descriptors expose no provider objects, implementation types, credentials, or configuration. The
registered `IMessaging` singleton implements `GetProviders()` synchronously and returns an immutable
snapshot. Consumers filter with LINQ; a logical transport query must include both ChannelId and TransportId.
Register at least one provider before resolving the singleton. The following array illustrates filtering
metadata constructed directly; the [external provider example](#developing-and-registering-an-external-provider)
shows discovery from the container:

```csharp
using System;
using System.Linq;
using Hm.Messaging;

var alpha = ChannelId.Create("com.example.channels.alpha");
var beta = ChannelId.Create("com.example.channels.beta");
var primary = TransportId.Create("primary");
ProviderInfo[] descriptors =
[
    new(ProviderId.Create(), alpha, primary),
    new(ProviderId.Create(), alpha, TransportId.Create("primary")),
    new(ProviderId.Create(), beta, primary)
];
ProviderInfo[] sameLogicalTransport = descriptors
    .Where(info => info.ChannelId == alpha && info.TransportId == primary).ToArray();
Console.WriteLine(sameLogicalTransport.Length); // 2; the beta descriptor has a different logical transport.
```

### Discovery extension methods

`MessagingDiscoveryExtensions` queries the existing parameterless GetProviders contract; it adds no abstract
members, provider state, registry, or cache. All queries are synchronous and use exact identifier equality.

| Extension signature | Return value |
| --- | --- |
| `ProviderInfo? GetProvider(this IMessaging messaging, ProviderId providerId)` | Matching immutable descriptor, or null if absent. |
| `IReadOnlyList<ProviderInfo> GetProviders(this IMessaging messaging, ChannelId channelId)` | Immutable snapshot of matching channels in original discovery order; empty if none. |
| `IReadOnlyList<ProviderInfo> GetProviders(this IMessaging messaging, TransportId transportId)` | Immutable snapshot of matching transport values across all channels, in discovery order; empty if none. |

All required arguments reject null with ArgumentNullException, naming `messaging`, `providerId`, `channelId`,
or `transportId`. A transport-only query does not assert global transport uniqueness. Filter by channel as well
when you need one logical channel/transport pair. These are metadata queries, not routing.

```csharp
using System;
using Hm.Messaging;
namespace DiscoveryConsumerExamples;
public static class Queries
{
    public static void Inspect(IMessaging messaging, ProviderId id, ChannelId channel, TransportId transport)
    {
        ProviderInfo? provider = messaging.GetProvider(id);
        Console.WriteLine(provider?.ProviderId.Value);
        foreach (ProviderInfo info in messaging.GetProviders(channel)) { Console.WriteLine(info.ProviderId.Value); }
        foreach (ProviderInfo info in messaging.GetProviders(transport))
        {
            // The same transport value may occur in different channels.
            Console.WriteLine($"{info.ChannelId.Value}: {info.ProviderId.Value}");
        }
    }
}
```

### Messaging interface

`IMessaging` exposes these three members:

| Public signature | Current behavior |
| --- | --- |
| `IReadOnlyList<ProviderInfo> GetProviders()` | Returns the configured immutable metadata snapshot synchronously. |
| `Task<MessagingResult> SendAsync(MessageRequest request, CancellationToken cancellationToken = default)` | Throws `NotSupportedException` synchronously; no task or result is returned. |
| `Task<MessagingResult> SendAsync(IEnumerable<MessageRequest> requests, CancellationToken cancellationToken = default)` | Throws `NotSupportedException` synchronously; no batch is executed. |

Both send overloads throw even for invalid or cancelled input. Their declared result and cancellation contracts
apply to approved future orchestration; they do not provide an operational send path today.

## Validation and error contracts

The contracts below are implemented in `Hm.Messaging`, with the external catalog base in
`Hm.Messaging.Abstractions`. They let consumers inspect failures and
provider developers describe validation problems without depending on a concrete channel or transport.
They do not implement sending, routing, error conversion, or recovery orchestration.
XML documentation is generated alongside the assembly for IntelliSense and NuGet packaging.

| Public API | Purpose and result |
| --- | --- |
| `sealed ErrorCode` | Holds a nonblank immutable `Value` and internal catalog identity; implements `IEquatable<ErrorCode>`, typed/object equality, hashing, `==`, `!=`, and `ToString()`. Consumers obtain codes from Core or custom catalogs; direct construction is unavailable. |
| `static CoreErrorCodeCatalog` | Exposes the eight Core codes below as static read-only `ErrorCode` properties. It is independent of the external catalog base and uses its own type as catalog identity. |
| `abstract Hm.Messaging.Abstractions.ErrorCodeCatalog` | Provides a protected parameterless constructor and protected nonvirtual instance method `ErrorCode Create(string value)`. It captures the concrete catalog type without exposing state or inheriting Core members. |
| `new ValidationError(ErrorCode code, string message, string? affectedElement = null)` | Creates a read-only validation problem with `Code`, `Message`, and optional `AffectedElement`. |
| `ValidationResult.Success()` | Returns a valid result with an empty, unmodifiable `IReadOnlyList<ValidationError> Errors`. |
| `ValidationResult.Failure(IEnumerable<ValidationError> errors)` | Returns an invalid result containing an immutable snapshot of one or more errors. Construction is private and `IsValid` is computed from `Errors.Count == 0`. |
| `new MessageError(ErrorCode code, string message, bool isTransient = false, string? affectedElement = null, MessagingException? exception = null)` | Creates a returned error with read-only `Code`, `Message`, `IsTransient`, `AffectedElement`, and `Exception`. |
| `new MessagingException(ErrorCode code, string message, Exception? innerException = null)` | Creates an exception with the supplied message/cause and only one additional domain property, read-only `Code`. |

### Inspecting and comparing codes

An error's identity is its **originating catalog type plus its exact ordinal string value**. Comparisons
are case-sensitive and do not trim or normalize strings. Independently created codes from the same catalog
type with equal values compare equal. Identical text from different catalog types does not. Every code has
the same sealed `ErrorCode` runtime type; its originating catalog type is retained internally. Core owns
all equality and hashing behavior; external catalogs neither inherit `ErrorCode` nor implement comparison logic.

`==`, `!=`, typed `Equals`, and object `Equals` agree. A non-null code differs from null, and two null references
compare equal with `==`. An instance call such as `code.Equals(other)` is valid C# syntax, although nullable
analysis may warn if `code` could be null. If `code` is null, the direct call throws `NullReferenceException`
at runtime. Passing null as `other` to a non-null code's `Equals` instead returns false. The equality operators
handle null operands safely. Equal codes have equal hashes; unequal codes can collide. Hashes support
in-process collections and are not persistent IDs.
`Value` and `ToString()` expose the original text, not a localized message or serialized polymorphic identity.

```csharp
using System;
using System.Collections.Generic;
using Hm.Messaging;

ErrorCode code = CoreErrorCodeCatalog.ProviderNotFound;
Console.WriteLine(code.Value); // PROVIDER_NOT_FOUND
Console.WriteLine(code == CoreErrorCodeCatalog.ProviderNotFound); // True
Console.WriteLine(code != CoreErrorCodeCatalog.ChannelMismatch); // True
Console.WriteLine(code.Equals(CoreErrorCodeCatalog.ProviderNotFound)); // True
ErrorCode? absent = null;
Console.WriteLine(code == absent); // False
Console.WriteLine(absent == null); // True

var explanations = new Dictionary<ErrorCode, string>
{
    [CoreErrorCodeCatalog.ProviderNotFound] = "Review the selected provider instance."
};
Console.WriteLine(explanations[code]);
var distinctCodes = new HashSet<ErrorCode> { code, CoreErrorCodeCatalog.ProviderNotFound };
Console.WriteLine(distinctCodes.Count); // 1
```

The initial catalog defines meanings for future orchestration; declaring a code does not implement that behavior:

| `CoreErrorCodeCatalog` property | Exact `Value` | Meaning and planned context |
| --- | --- | --- |
| `ProviderNotFound` | `PROVIDER_NOT_FOUND` | The addressed provider instance is not registered; an unattempted routing result. |
| `ChannelNotRegistered` | `CHANNEL_NOT_REGISTERED` | The payload channel has no registered providers; an unattempted routing result. |
| `ChannelMismatch` | `CHANNEL_MISMATCH` | The addressed provider has a different channel; an unattempted routing result. |
| `TransportNotFound` | `TRANSPORT_NOT_FOUND` | No provider has the selected transport within the payload channel; an unattempted routing result. |
| `NullRequest` | `NULL_REQUEST` | A request, request sequence, or element is null at the send boundary; a thrown `MessagingException`. |
| `EmptyRequests` | `EMPTY_REQUESTS` | A send call has no requests; a thrown `MessagingException`. |
| `DuplicateRequestId` | `DUPLICATE_REQUEST_ID` | One send call contains repeated request IDs; a thrown `MessagingException`. |
| `UnexpectedFailure` | `UNEXPECTED_FAILURE` | An unexpected isolated failure retained in an error, or a critical failure thrown to the consumer. |

### Inspecting validation results

Use one `ValidationError` per problem and preserve element context when it helps the consumer. Affected-element
strings have no Core-defined syntax. The optional value is retained exactly, including null or blank strings.
`ValidationResult.Success()` has no errors. `Failure(errors)` requires a nonempty, non-null sequence without
null elements and enumerates it once. It preserves order, repeated errors, and original error references.
An array or list supplied by the caller can change later without changing the result. Consumers cannot mutate
the result through a cast to a collection interface. `IsValid` cannot contradict `Errors`.

```csharp
using System;
using System.Collections.Generic;
using Hm.Messaging;

ValidationResult valid = ValidationResult.Success();
Console.WriteLine(valid.IsValid); // True
var input = new List<ValidationError>
{
    new(CoreErrorCodeCatalog.ChannelMismatch, "The payload channel is incompatible.", "ChannelId")
};
ValidationResult invalid = ValidationResult.Failure(input);
input.Clear(); // The snapshot in invalid is unaffected.
Console.WriteLine(invalid.IsValid); // False
foreach (ValidationError error in invalid.Errors)
{
    Console.WriteLine($"{error.Code.Value}: {error.Message} ({error.AffectedElement})");
}
```

Future Core orchestration will map **each** `ValidationError` to an independent `MessageError`, preserving
its code, message, and affected element and setting `IsTransient` to false. Those errors will remain grouped
within the corresponding send result. Validation failure will prevent only that provider's send; independent
operations will continue. This conversion and send execution remain unimplemented; explicit construction
of individual outcomes and their aggregate is available through the [messaging result contracts](#message-results).

### Returned errors, captured exceptions, and thrown exceptions

Expected failures are represented as returned errors. A `MessageError` may retain a controlled
`MessagingException`; inspect `Exception.InnerException` for the original cause when available. Merely
constructing or retaining the exception does not throw it. Error properties are read-only, but the original
exception reference is not cloned or frozen; consumers remain responsible for inherited mutable exception state.
The error code, optional exception code, affected element, and transient flag are independently supplied.

`IsTransient` defaults to false. True means only that the failure may be temporary: it neither guarantees
recovery nor authorizes an automatic retry. Core supplies no retry mechanism or deduplication guarantee.

```csharp
using System;
using Hm.Messaging;

var original = new InvalidOperationException("An operation failed unexpectedly.");
var captured = new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure,
    "The operation could not complete.", original);
var error = new MessageError(captured.Code, captured.Message, exception: captured);
Console.WriteLine(error.Exception?.Code.Value); // UNEXPECTED_FAILURE
Console.WriteLine(error.Exception?.InnerException?.Message); // Original cause
Console.WriteLine(error.IsTransient); // False

// Demonstrate the exception contract directly; no sending API is implemented yet.
try
{
    throw new MessagingException(CoreErrorCodeCatalog.NullRequest, "A request is required.");
}
catch (MessagingException failure)
{
    if (failure.Code == CoreErrorCodeCatalog.NullRequest)
    {
        Console.WriteLine(failure.Message);
    }
}
```

In planned orchestration, unexpected isolated exceptions from validation or sending will be wrapped and
returned through `MessageError.Exception`, retaining their original `InnerException` while independent operations
continue. Globally invalid requests or critical failures that prevent safe continuation will instead require
throwing `MessagingException` before sending or when safe continuation is impossible. Consumer-requested
cancellation will remain `OperationCanceledException`, unwrapped. Core does not yet implement that handling.
Construction/configuration failures retain appropriate standard .NET exceptions rather than orchestration errors.

### Extending error codes as a provider developer

In a consumer or provider assembly, derive a sealed catalog from `Hm.Messaging.Abstractions.ErrorCodeCatalog`
with a private constructor and static read-only properties of type `ErrorCode`. Initialize independent codes
through the inherited protected instance `Create(string value)` method. It captures `GetType()` and delegates
to Core's internal factory. Consumers cannot construct or inherit `ErrorCode`, call its internal factory,
or supply another catalog's identity. The base exposes no state and no Core code members.

Use `{ComponentName}ErrorCodeCatalog` for official components; this naming convention is recommended for
third-party catalogs. Reuse `CoreErrorCodeCatalog` directly when an existing meaning applies: the original
Core identity is retained. Creating a new code with the same text in an external catalog produces a different
identity. Renaming or moving a catalog to a different type changes that identity; keep catalog types and
meanings stable. No registration, scanning, shared provider base, or custom comparison logic is required.
Keep values stable and in English `UPPER_SNAKE_CASE`; no domain prefix is required. `Create` validates
nonblank strings, not that convention. Serialization infrastructure is outside the current scope.
The following catalogs are illustrative consumer code, not official channel, transport, or provider catalogs:

```csharp
using System;
using Hm.Messaging;
using Hm.Messaging.Abstractions;

namespace ProviderDeveloperExamples;

public static class CatalogExample
{
    public static void Inspect()
    {
        ErrorCode reusedCoreCode = CoreErrorCodeCatalog.ProviderNotFound;
        var error = new ValidationError(ExampleErrorCodeCatalog.InvalidContent,
            "Content is invalid.", "Content");
        Console.WriteLine(error.Code == ExampleErrorCodeCatalog.InvalidContent); // True
        Console.WriteLine(error.Code.Equals(ExampleErrorCodeCatalog.InvalidContent)); // True
        Console.WriteLine(error.Code == OtherExampleErrorCodeCatalog.InvalidContent); // False: different catalog
        Console.WriteLine(error.Code != OtherExampleErrorCodeCatalog.InvalidContent); // True
        Console.WriteLine(reusedCoreCode.Value); // PROVIDER_NOT_FOUND
    }
}

public sealed class ExampleErrorCodeCatalog : ErrorCodeCatalog
{
    private ExampleErrorCodeCatalog() { }
    public static ErrorCode InvalidContent { get; } = new ExampleErrorCodeCatalog().Create("INVALID_CONTENT");
}

public sealed class OtherExampleErrorCodeCatalog : ErrorCodeCatalog
{
    private OtherExampleErrorCodeCatalog() { }
    public static ErrorCode InvalidContent { get; } = new OtherExampleErrorCodeCatalog().Create("INVALID_CONTENT");
}
```

### Construction exceptions and limitations

| API/argument | Exact exception and condition |
| --- | --- |
| Protected `ErrorCodeCatalog.Create(value)` | `ArgumentNullException` for null `value`; `ArgumentException` for empty or whitespace-only `value`. |
| `ValidationError`, `MessageError`, `MessagingException` | `ArgumentNullException` for null `code` or `message`; `ArgumentException` for empty or whitespace-only `message`. |
| `ValidationResult.Failure(errors)` | `ArgumentNullException` for a null sequence; `ArgumentException` for an empty sequence or any null element. Exceptions from the sequence's enumerator propagate unchanged. |

Required strings are preserved without normalization. Optional element context and optional exceptions do not
introduce additional restrictions. These contracts perform no provider/network validation, sending, routing,
registration, scheduling, cancellation handling, logging, or recovery. See [routing and isolation](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/architecture.md#routing-and-isolation)
for the boundary between these data contracts and future orchestration.

## Message results

Core defines `MessageStatus`, `MessageResult`, `MessagingStatus`, `MessagingResult`, and `IMessaging`
in `Hm.Messaging`. Result factories construct immutable data and calculate aggregate status. The interface
defines the approved service behavior. Core supplies an `IMessaging` singleton with provider discovery;
sending orchestration remains deferred, and both `SendAsync` overloads currently throw `NotSupportedException`.

| `MessageStatus` | Individual outcome |
| --- | --- |
| `Accepted` | The provider accepted the operation; recipient delivery is not guaranteed. |
| `ValidationFailed` | Provider-specific payload validation failed, preventing that provider's send. |
| `SendFailed` | The provider reported an expected operational failure during the send attempt. |
| `NotAttempted` | Routing could not resolve a compatible provider operation; no send was attempted for this outcome. |
| `UnexpectedFailure` | An unexpected exception affected an isolated operation; planned results retain its controlled exception. |

| `MessagingStatus` | Approved aggregate meaning for a nonempty collection of individual outcomes |
| --- | --- |
| `Success` | All individual results are accepted. |
| `PartialSuccess` | At least one result is accepted and at least one is not. |
| `Failure` | No individual result is accepted. |

### Recording individual outcomes

`MessageResult` is sealed, with private construction and exactly six read-only properties:
`Guid RequestId`, `ProviderId? ProviderId`, `ChannelId ChannelId`, `TransportId? TransportId`,
`MessageStatus Status`, and `IReadOnlyList<MessageError> Errors`.

| Factory | Purpose |
| --- | --- |
| `MessageResult.Accepted(MessageRequest request, ProviderInfo provider)` | Records provider acceptance with no errors and all selected provider identifiers. |
| `MessageResult.ValidationFailed(MessageRequest request, ProviderInfo provider, IEnumerable<MessageError> errors)` | Records supplied validation errors that prevented that provider's send. It runs no validator and performs no conversion. |
| `MessageResult.SendFailed(MessageRequest request, ProviderInfo provider, IEnumerable<MessageError> errors)` | Records expected operational errors from the selected provider's send attempt. |
| `MessageResult.UnexpectedFailure(MessageRequest request, ProviderInfo provider, IEnumerable<MessageError> errors)` | Records already-controlled unexpected errors, retaining optional wrapped causes. It does not catch or wrap exceptions. |
| `MessageResult.NotAttempted(MessageRequest request, IEnumerable<MessageError> errors)` | Records a routing failure using the approved requested metadata below; it performs no provider lookup or selection. |

Factories preserve `request.RequestId`, including when the request is reused across outcomes or calls.
`ChannelId` always retains the payload channel. For the four provider-operation statuses, provider metadata
is mandatory, its channel must equal the payload channel, and its ProviderId and TransportId are retained.
If the request specifies a ProviderId, it must equal the supplied provider's identifier. If it specifies a
TransportId, it must equal the supplied provider's transport using the existing ordinal, case-sensitive
value equality. With neither criterion, matching the payload channel is sufficient. Every provider-outcome
factory enforces these checks and rejects mismatches with `ArgumentException`, naming `provider`.
These checks compare supplied arguments only; they do not select providers or perform routing.
Metadata does not prove registration or successful routing; the caller supplies the selected provider context.
For example, an incompatible provider cannot be recorded as an accepted operation; its routing failure uses
`NotAttempted` and `CoreErrorCodeCatalog.ChannelMismatch` instead.

Accepted results cannot be constructed with errors. Other statuses require a non-null, nonempty sequence
without null elements. Factories copy it once into an unmodifiable collection, preserving order, repetitions,
and each original error reference. Enumerator exceptions propagate unchanged. Input mutations and collection
casts cannot alter the result. Errors stay associated with this individual outcome, rather than being flattened
across providers. Captured exception references retain their inherited mutable state.

### Approved routing metadata

`NotAttempted` retains requested criteria rather than inventing selected-provider metadata:

| Core routing error | ProviderId | ChannelId | TransportId |
| --- | --- | --- | --- |
| `PROVIDER_NOT_FOUND` | Requested provider, required | Payload channel | null |
| `CHANNEL_NOT_REGISTERED` | null | Payload channel | Requested transport, if supplied |
| `CHANNEL_MISMATCH` | Requested provider, required | Payload channel | null |
| `TRANSPORT_NOT_FOUND` | null | Payload channel | Requested transport, required |

In particular, channel mismatch does not attach an incompatible provider's transport to the payload channel.
All routing errors must be non-transient and use these Core catalog codes, compared by originating catalog type and value rather
than text. The request must supply any identifier required by a row. Multiple errors are retained only when
all permit the same metadata, regardless of their order. The factory checks this construction invariant;
it does not determine which routing error actually occurred.

```csharp
using System;
using Hm.Messaging;

namespace RoutingMetadataExamples;

public static class RecordedRoutingFailure
{
    public static MessageResult MissingProvider(IMessagePayload payload, ProviderId requestedProvider)
    {
        MessageRequest request = MessageRequest.Create(payload, requestedProvider);
        MessageResult result = MessageResult.NotAttempted(request,
            [new MessageError(CoreErrorCodeCatalog.ProviderNotFound, "The requested provider is not registered.")]);
        Console.WriteLine(result.ProviderId == requestedProvider); // True, without implying registration.
        Console.WriteLine(result.ChannelId == payload.ChannelId); // True
        Console.WriteLine(result.TransportId is null); // True
        return result;
    }
}
```

### Aggregating results and inspecting errors

`MessagingResult.Create(IEnumerable<MessageResult> results)` is the only public construction path. The sealed
aggregate exposes exactly `IReadOnlyList<MessageResult> Results` and calculated `MessagingStatus Status`.
It rejects null, empty, or null-element sequences and takes an immutable defensive snapshot. Order, repeated
results, and repeated request IDs are preserved. Repeated IDs are valid here because one request may produce
several provider outcomes; the future send boundary instead rejects duplicate request IDs in its input batch.
Neither this collection nor its aggregate status can change after construction.

All accepted outcomes produce Success; acceptance mixed with any non-accepted outcome produces PartialSuccess;
no acceptance produces Failure. These are acceptance semantics, never a guarantee of delivery.

The following example constructs data for two provider outcomes with the same original request ID. Its
illustrative error catalog belongs to consumer code. No validation, sending, or automatic error conversion
is performed by these factories. Future orchestration will map each ValidationError independently, preserving
its code, message and affected element with IsTransient false, and group those errors in the affected outcome.

```csharp
using System;
using Hm.Messaging;
using Hm.Messaging.Abstractions;

namespace MessagingOutcomeExamples;

public static class RecordedPartialSuccess
{
    public static MessagingResult Create(MessageRequest request, ProviderInfo first, ProviderInfo second)
    {
        MessageResult accepted = MessageResult.Accepted(request, first);
        MessageResult rejected = MessageResult.ValidationFailed(request, second,
        [
            new MessageError(ExampleErrorCodeCatalog.InvalidContent, "First element is invalid.", affectedElement: "Items[0]"),
            new MessageError(ExampleErrorCodeCatalog.InvalidContent, "Second element is invalid.", affectedElement: "Items[1]")
        ]);
        MessagingResult aggregate = MessagingResult.Create([accepted, rejected]);
        Console.WriteLine(aggregate.Status); // PartialSuccess
        Console.WriteLine(accepted.RequestId == rejected.RequestId); // True
        foreach (MessageResult result in aggregate.Results)
        {
            foreach (MessageError error in result.Errors)
            {
                Console.WriteLine($"{result.RequestId}: {error.Code.Value}: {error.Message} ({error.AffectedElement})");
            }
        }
        return aggregate;
    }
}

public sealed class ExampleErrorCodeCatalog : ErrorCodeCatalog
{
    private ExampleErrorCodeCatalog() { }
    public static ErrorCode InvalidContent { get; } = new ExampleErrorCodeCatalog().Create("INVALID_CONTENT");
}
```

### Result construction exceptions

| API | Exact exception conditions |
| --- | --- |
| Provider-outcome factories | `ArgumentNullException` for a null request/provider or, for failures, a null error sequence. `ArgumentException` for a null payload channel, a provider that mismatches the payload channel or requested provider/transport identity (parameter `provider`), empty errors, or null elements. |
| `MessageResult.NotAttempted` | `ArgumentNullException` for a null request or error sequence. `ArgumentException` for a null payload channel, empty/null-element errors, unsupported routing codes, transient routing errors, missing required requested identifiers, or mutually incompatible metadata. |
| `MessagingResult.Create` | `ArgumentNullException` for a null sequence; `ArgumentException` for an empty sequence or any null element. |

Enumerator exceptions propagate unchanged. These construction errors are standard argument exceptions, not
the MessagingException errors of a future send boundary. No factories perform registration, routing,
payload validation, sending, scheduling, cancellation handling, exception isolation, or automatic recovery.

## Concurrency and cancellation

`MessagingOptions.MaxConcurrentSends` configures shared capacity within one DI container, with an effective
range of 1 through 32. Both strategies use the same internal scheduler and capacity pool, across calls and
result types. Internal scheduling is not connected to public sending: both `IMessaging.SendAsync` overloads
throw `NotSupportedException` immediately, including for cancelled input.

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
never the operations. Runtime strategy changes require no restart. Notifications report the adopted strategy,
which may still be waiting for its transition to finish.

Consumer cancellation removes only that call's pending operations and retains capacity for active operations
until they actually terminate. The internal call then propagates cancellation with its original token and
no partial outcome collection; cancellation takes precedence over individual faults. These internal guarantees
and execution-context isolation do not imply that public sending is operational.

External providers must be thread-safe singletons and cooperate with the cancellation tokens passed directly
to their own `SendAsync`. Acceptance cannot be rolled back. No automatic retries, idempotency, or deduplication
are supplied. See [scheduler architecture](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/architecture.md#send-scheduler)
and [approved future sending behavior](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/architecture.md#public-sending-boundary)
for the distinction between internal guarantees and unavailable orchestration.

## Provider contracts

External packages implement `IMessagingProvider`; Core supplies the contracts and registration boundary.
See [validation and error contracts](#validation-and-error-contracts) for shared errors.
Routing and public sending orchestration are unavailable; directly invoking an external provider is a separate API.

| Public API | Responsibility |
| --- | --- |
| `IMessagingProvider` | Non-generic provider boundary with read-only `ProviderId`, `ChannelId`, and `TransportId`; `ValidationResult ValidatePayload(IMessagePayload payload)`; `Task<ProviderSendResult> SendAsync(IMessagePayload payload, CancellationToken cancellationToken = default)`. |
| `ProviderSendResult.Accepted()` | Returns an immutable result with `IsAccepted == true` and no errors. |
| `ProviderSendResult.Failed(IEnumerable<MessageError> errors)` | Returns an immutable result with `IsAccepted == false` and a nonempty snapshot in `IReadOnlyList<MessageError> Errors`. Construction is private. |
| `new ProviderInfo(ProviderId providerId, ChannelId channelId, TransportId transportId)` | Creates metadata exposing only the three supplied identifiers through read-only properties. |

### Provider responsibilities and direct calls

Each implementation declares stable, non-null identities. ProviderId distinguishes configured instances;
ChannelId identifies the supported payload channel; TransportId identifies a transport within that channel.
Implementations intended for singleton use must support concurrent validation and send calls and manage
the thread safety, lifetime, and timeouts of their resources. Reusable immutable payloads must not be mutated.
The interface supplies no synchronization, DI registration, or concrete implementation.

`ValidatePayload` is synchronous, checks payload type compatibility and provider-specific content requirements,
performs no network operations, and reports all detected problems through a non-null `ValidationResult`.
Expected incompatibility is a validation result, not an unexpected exception. Validation success is neither
an acceptance nor a delivery guarantee. Validate before sending; providers must also preserve essential
invariants when called directly. Future Core orchestration will validate per selected provider, skip only
that provider when validation fails, and allow independent operations to continue. That orchestration is absent.

`SendAsync` returns a non-null `ProviderSendResult` through its task. Expected operational failures belong in
its errors. Unexpected exceptions can propagate; Core does not yet provide an orchestration isolation wrapper. Implementations
must reject null payloads with `ArgumentNullException` and cooperate with caller cancellation before and during
external operations, forwarding the token to cancellable APIs. Consumer cancellation remains an unwrapped
`OperationCanceledException`. Providers own external-operation timeouts. Cancellation cannot undo acceptance;
an uncertain outcome may cause duplicate sends if the consumer retries. Core performs no automatic retries.

The following consumer example uses an already-owned provider. It implements no provider, discovery, validation
pipeline, or fanout. The send method requires an already-compatible, previously validated payload:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Hm.Messaging;

namespace ProviderConsumerExamples;

public static class ProviderUse
{
    public static ValidationResult InspectPayload(IMessagingProvider provider, IMessagePayload payload)
    {
        return provider.ValidatePayload(payload); // Synchronous; no network operation.
    }

    public static async Task InspectSendAsync(IMessagingProvider provider,
        IMessagePayload previouslyValidatedPayload, CancellationToken cancellationToken = default)
    {
        ProviderSendResult result = await provider.SendAsync(previouslyValidatedPayload,
            cancellationToken).ConfigureAwait(false);
        Console.WriteLine(result.IsAccepted); // Acceptance, not final recipient delivery.
        foreach (MessageError error in result.Errors)
        {
            Console.WriteLine($"{error.Code.Value}: {error.Message}");
        }
    }
}
```

### Acceptance and failure invariants

`IsAccepted` is calculated from the absence of errors. Acceptance contains none; failure requires at least
one non-null `MessageError`. `Failed` rejects a null sequence with `ArgumentNullException` and an empty sequence
or any null element with `ArgumentException`, all naming `errors`. It enumerates once; enumeration exceptions
propagate unchanged. Order, repeated errors, and original error references are preserved. Subsequent input
collection changes cannot alter the snapshot; collection casts cannot make it writable. Captured exceptions
retain their original references and inherited mutable state, as described for [MessageError](#returned-errors-captured-exceptions-and-thrown-exceptions).

```csharp
using System;
using System.Collections.Generic;
using Hm.Messaging;

ProviderSendResult accepted = ProviderSendResult.Accepted();
Console.WriteLine(accepted.IsAccepted); // True; this does not prove delivery.
var errors = new List<MessageError>
{
    new(CoreErrorCodeCatalog.UnexpectedFailure, "The operation was not accepted.")
};
ProviderSendResult failed = ProviderSendResult.Failed(errors);
errors.Clear(); // The result retains its error.
Console.WriteLine(failed.IsAccepted); // False
Console.WriteLine(failed.Errors.Count); // 1
```

### Developing and registering an external provider

Provider packages expose `AddMessaging{ProviderName}(this IMessagingBuilder ...)`, use `builder.Services`
to register `IMessagingProvider` singleton factories and dependencies, and return the same builder. A single
type may have multiple configured instances. There is no adapter/base provider requirement. Identity,
validation, singleton thread safety, cancellation, resource ownership, and acceptance semantics remain
provider responsibilities; see [provider contracts](#provider-contracts).

This complete consumer-assembly example uses neutral illustrative identifiers and a consumer-owned transport
delegate. It is not an official channel/transport catalog or provider package. The sample delegate simply
illustrates the acceptance contract and performs no actual delivery. Replace it with thread-safe transport
work in the external package. Discovery works now; Core sending remains explicitly unavailable.

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Hm.Messaging;
using Hm.Messaging.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ExternalProviderExamples;

public sealed class ExamplePayload(string content) : IMessagePayload
{
    public ChannelId ChannelId { get; } = ChannelId.Create("dev.example.channel");
    public string Content { get; } = content;
}

public sealed class ExampleErrorCodeCatalog : ErrorCodeCatalog
{
    private ExampleErrorCodeCatalog() { }
    public static ErrorCode InvalidPayload { get; } = new ExampleErrorCodeCatalog().Create("INVALID_PAYLOAD");
}

public sealed class ExampleClient(Func<ExamplePayload, CancellationToken, Task<ProviderSendResult>> submit)
{
    // The supplied transport delegate must itself support concurrent calls and cancellation.
    public Task<ProviderSendResult> SubmitAsync(ExamplePayload payload, CancellationToken cancellationToken)
        => submit(payload, cancellationToken);
}

public sealed class ExampleProvider : IMessagingProvider
{
    private readonly ExampleClient client;
    public ExampleProvider(ExampleClient client, ProviderId? providerId = null)
    {
        this.client = client;
        ProviderId = providerId ?? ProviderId.Create(); // Generate exactly once for this instance.
    }
    public ProviderId ProviderId { get; }
    public ChannelId ChannelId { get; } = ChannelId.Create("dev.example.channel");
    public TransportId TransportId { get; } = TransportId.Create("primary");

    public ValidationResult ValidatePayload(IMessagePayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return payload is ExamplePayload example && !string.IsNullOrWhiteSpace(example.Content)
            ? ValidationResult.Success()
            : ValidationResult.Failure([new ValidationError(ExampleErrorCodeCatalog.InvalidPayload,
                "A compatible payload with nonblank content is required.", "Content")]);
    }

    public Task<ProviderSendResult> SendAsync(IMessagePayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        cancellationToken.ThrowIfCancellationRequested();
        ValidationResult validation = ValidatePayload(payload); // Preserve invariants on direct calls too.
        if (!validation.IsValid)
        {
            return Task.FromResult(ProviderSendResult.Failed([new MessageError(
                validation.Errors[0].Code, validation.Errors[0].Message, affectedElement: "Content")]));
        }
        return client.SubmitAsync((ExamplePayload)payload, cancellationToken);
    }
}

public static class ExampleProviderExtensions
{
    public static IMessagingBuilder AddMessagingExample(this IMessagingBuilder builder, ProviderId? providerId = null)
    {
        builder.Services.AddSingleton<IMessagingProvider>(services =>
            new ExampleProvider(services.GetRequiredService<ExampleClient>(), providerId));
        return builder;
    }
}

public static class Application
{
    public static void Inspect()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_ => new ExampleClient((payload, token) =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(ProviderSendResult.Accepted()); // Illustrative acceptance, not delivery.
        }));
        var stableId = ProviderId.Create(Guid.Parse("8a903dd2-4d88-4ff3-980a-b59c6564eedd"));
        services.AddHmMessaging(options => options.MaxConcurrentSends = 10)
            .AddMessagingExample(stableId)
            .AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        IMessaging messaging = container.GetRequiredService<IMessaging>();
        foreach (ProviderInfo info in messaging.GetProviders())
        {
            Console.WriteLine($"{info.ProviderId.Value}: {info.ChannelId.Value}/{info.TransportId.Value}");
        }
    }
}
```

Direct DI remains supported, with the same identities and lifetime requirements. It ends the fluent builder
chain; return to the native collection to add descriptors. For example, an application-owned factory can be
registered without the fluent extension:

```csharp
using System;
using Hm.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace DirectProviderRegistrationExamples;
public static class Registration
{
    public static IServiceCollection Configure(Func<IServiceProvider, IMessagingProvider> createProvider)
    {
        var services = new ServiceCollection();
        services.AddHmMessaging();
        services.AddSingleton(createProvider); // Factory-created provider; owned by native DI.
        return services;
    }
}
```

## Current functionality and limitations

Available functionality includes immutable identifiers, payload and request contracts, error catalogs,
validation and result models, native DI registration, fixed/dynamic configuration, and read-only provider
discovery. An internal scheduler manages independent delegates; it is not a public sending service.

Both public `IMessaging.SendAsync` overloads throw `NotSupportedException` immediately. Core does not yet execute
routing, provider validation/send orchestration, or public cancellation orchestration. Result factories record
supplied facts; they do not execute operations. Addressing rules describe approved future routing.

Core includes no concrete payloads, channels, transports, or providers, no official identifier catalogs,
no automatic retries, persistent queues, delivery tracking, idempotency, or deduplication.
The [JSON reload limitation](#initialization-errors-and-real-json-reload-sources) applies to dynamic configuration.

## Additional documentation

- [Architecture and internal responsibilities](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/architecture.md)
- [Development environment and local validation](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/development-setup.md)
- [CI quality, SonarQube Cloud, and coverage](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/ci-quality.md)
- [Contributing and authoritative engineering standards](https://github.com/holmesmojica-dev/hm-messaging/blob/main/CONTRIBUTING.md)

## License

This project is licensed under the [MIT License](https://github.com/holmesmojica-dev/hm-messaging/blob/main/LICENSE).
