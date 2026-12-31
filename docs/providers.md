# Providers

Implement a provider in an application or external package to validate payloads and submit operations through
its transport. Core supplies contracts, registration, and immutable discovery metadata; it supplies no concrete
provider or identifier catalog. For Core setup and options, see [configuration](configuration.md).

## Provider identity and registration

At least one `IMessagingProvider` must be registered before resolving `IMessaging`. Core validates registrations when its singleton is resolved: an empty collection,
null provider, missing identity, or duplicate ProviderId value throws `InvalidOperationException`. Channel and
transport identities must also be non-null. Duplicate identity detection is independent of provider type.
A nonempty explicit GUID can be preserved using `ProviderId.Create(Guid)`; `Guid.Empty` is rejected at creation.
Use separate configured instances with distinct IDs, even when their type, channel, and transport are identical.
Retain the ID supplied to registration for later request addressing; registration extensions return the builder,
not an ID. Provider IDs are neither assigned nor replaced by Core.

Register providers and dependencies as thread-safe singletons. Native DI owns objects created by its
factories and disposes them with the container. Consumers own instances registered directly with
`AddSingleton(instance)`; the container does not dispose those instances. Configuration roots supplied to
Core also remain consumer-owned. A provider should not dispose a shared DI-owned dependency itself.

## Provider contracts

External packages implement `IMessagingProvider`; Core supplies the contracts and registration boundary.
See [validation and error contracts](contracts.md#validation-and-error-contracts) for shared errors.
Routing and public sending orchestration are unavailable; directly invoking an external provider is a separate API.

| Public API | Responsibility |
| --- | --- |
| `IMessagingProvider` | Non-generic provider boundary with read-only `ProviderId`, `ChannelId`, and `TransportId`; `ValidationResult ValidatePayload(IMessagePayload payload)`; `Task<ProviderSendResult> SendAsync(IMessagePayload payload, CancellationToken cancellationToken = default)`. |
| `ProviderSendResult.Accepted()` | Returns an immutable result with `IsAccepted == true` and no errors. |
| `ProviderSendResult.Failed(IEnumerable<MessageError> errors)` | Returns an immutable result with `IsAccepted == false` and a nonempty snapshot in `IReadOnlyList<MessageError> Errors`. Construction is private. |
| `new ProviderInfo(ProviderId providerId, ChannelId channelId, TransportId transportId)` | Creates metadata exposing only the three supplied identifiers through read-only properties. |

### Payload design

Implement IMessagePayload as immutable channel-specific data with a stable, non-null ChannelId. Validate
constructor invariants and avoid exposing mutable referenced state. Keep provider and transport selection
out of the payload; MessageRequest owns those criteria. The [payload/request contracts](contracts.md#payload-and-request-contracts)
explain reusability and construction constraints. The full example below defines its payload in consumer code.

### Provider responsibilities and direct calls

Each implementation declares stable, non-null identities. ProviderId distinguishes configured instances;
ChannelId identifies the supported payload channel; TransportId identifies a transport within that channel.
Implementations intended for singleton use must support concurrent validation and send calls and manage
the thread safety, lifetime, and timeouts of their resources. Reusable immutable payloads must not be mutated.
The interface supplies no synchronization, DI registration, or concrete implementation.

`ValidatePayload` is synchronous, checks payload type compatibility and provider-specific content requirements,
performs no network operations, and reports all detected problems through a non-null `ValidationResult`.
Expected incompatibility is a validation result, not an unexpected exception. Validation success is neither
an acceptance nor a delivery guarantee. Validate before sending; providers also preserve essential invariants on direct calls.

`SendAsync` returns a non-null `ProviderSendResult` through its task. Expected operational failures belong in
its errors. Unexpected exceptions propagate to the direct caller; Core does not wrap provider calls. Implementations
must reject null payloads with `ArgumentNullException` and cooperate with caller cancellation before and during
external operations, forwarding the token to cancellable APIs. Consumer cancellation remains an unwrapped
`OperationCanceledException`. Providers own external-operation timeouts. Cancellation cannot undo acceptance;
an uncertain outcome may cause duplicate sends if the consumer retries. Core performs no automatic retries.

The following consumer example validates through an already-owned provider and sends only on success.
It prints validation problems without attempting a send, or inspects acceptance and returned send errors.
This direct invocation uses the external provider's implementation, not the registered `IMessaging` service:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Hm.Messaging;

namespace ProviderConsumerExamples;

public static class ProviderUse
{
    public static async Task ValidateAndSendAsync(IMessagingProvider provider,
        IMessagePayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(payload);
        ValidationResult validation = provider.ValidatePayload(payload); // Synchronous; no network operation.
        if (!validation.IsValid)
        {
            foreach (ValidationError error in validation.Errors)
            {
                Console.WriteLine($"Validation: {error.Code.Value}: {error.Message} ({error.AffectedElement})");
            }
            return;
        }

        ProviderSendResult result = await provider.SendAsync(payload, cancellationToken).ConfigureAwait(false);
        Console.WriteLine($"Accepted: {result.IsAccepted}"); // Acceptance, not final recipient delivery.
        foreach (MessageError error in result.Errors)
        {
            Console.WriteLine($"Send: {error.Code.Value}: {error.Message} ({error.AffectedElement}); transient: {error.IsTransient}");
        }
    }
}
```

Cancellation and unexpected provider exceptions propagate to this method's caller. Expected validation and
send failures are inspected as returned data; no retry or exception-isolation policy is added.

ProviderSendResult separates acceptance from expected operational failure. Acceptance contains no errors;
failure contains an immutable error snapshot. See [provider send results](contracts.md#provider-send-results)
for construction constraints and examples.

## Complete custom provider example

Provider packages expose `AddMessaging{ProviderName}(this IMessagingBuilder ...)`, use `builder.Services`
to register `IMessagingProvider` singleton factories and dependencies, and return the same builder. A single
type may have multiple configured instances. There is no adapter/base provider requirement. Identity,
validation, singleton thread safety, cancellation, resource ownership, and acceptance semantics remain
provider responsibilities; see [provider contracts](#provider-contracts).

This complete consumer-assembly example uses neutral illustrative identifiers and a consumer-owned transport
delegate. It is not an official channel/transport catalog or provider package. The sample delegate simply
illustrates the acceptance contract and performs no actual delivery. Replace it with thread-safe transport
work in the external package. The example registers providers for discovery; Core sending is unsupported.

```csharp
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hm.Messaging;
using Hm.Messaging.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace ExternalProviderExamples;

public sealed class ExamplePayload : IMessagePayload
{
    public ExamplePayload(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Content = content;
    }
    public ChannelId ChannelId { get; } = ChannelId.Create("dev.example.channel");
    public string Content { get; }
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
        ArgumentNullException.ThrowIfNull(client);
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
            return Task.FromResult(ProviderSendResult.Failed(validation.Errors.Select(error =>
                new MessageError(error.Code, error.Message, affectedElement: error.AffectedElement))));
        }
        return client.SubmitAsync((ExamplePayload)payload, cancellationToken);
    }
}

public static class ExampleProviderExtensions
{
    public static IMessagingBuilder AddMessagingExample(this IMessagingBuilder builder, ProviderId? providerId = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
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

## Provider discovery

`ProviderInfo` retains its three identifier references. Its constructor rejects any null identifier with
`ArgumentNullException`, naming `providerId`, `channelId`, or `transportId`. Identifier factories already
validate their values. Metadata construction neither registers an instance nor checks global uniqueness.
Descriptors expose no provider objects, implementation types, credentials, or configuration. The
registered `IMessaging` singleton implements `GetProviders()` synchronously and returns an immutable
snapshot. Consumers filter with LINQ; a logical transport query must include both ChannelId and TransportId.
Register at least one provider before resolving the singleton. The following array illustrates filtering
metadata constructed directly; the [external provider example](providers.md#complete-custom-provider-example)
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

Both Core send overloads throw even for invalid or cancelled input and return no task. Direct calls to an
external IMessagingProvider are separate from this registered service and use that provider's implementation.
