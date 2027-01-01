# Contracts

Use these immutable contracts to describe message identity, payloads, targeting criteria, validation problems,
and recorded outcomes. Construction validates structural invariants; it does not send messages or resolve
providers. See [provider contracts](providers.md) for validating and submitting through an external provider.

## Identifiers and message contracts

These five public types live in `Hm.Messaging`. They model identity and request addressing criteria;
they do not register providers, discover instances, route, or send messages. XML documentation ships with
the assembly for IntelliSense. See [provider discovery](providers.md#provider-discovery) and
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

| Factory | Targeting data stored in the request |
| --- | --- |
| `MessageRequest.Create(payload)` | Payload channel; ProviderId and TransportId are null. |
| `MessageRequest.Create(payload, providerId)` | Payload channel and the supplied provider instance identity; TransportId is null. |
| `MessageRequest.Create(payload, transportId)` | Payload channel and the supplied channel-relative transport identity; ProviderId is null. |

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
compatibility, payload type compatibility, or provider-specific content. Validate compatibility through the [provider contract](providers.md#provider-responsibilities-and-direct-calls);
request construction does not establish that an operation can be sent.

### Create and reuse addressed requests

This complete console example references `src/Hm.Messaging/Hm.Messaging.csproj` and defines an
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

The request stores criteria only. It does not resolve registered providers, parse namespaces, or send.
Channel-only, provider-targeted, and transport-targeted requests can reuse the same immutable payload.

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

`==`, `!=`, typed `Equals`, and object `Equals` agree. The operators handle null operands: a non-null code
differs from null, and two null references compare equal. A non-null code's `Equals(null)` returns false.
Equal codes have equal hashes; unequal codes can collide. Hashes support in-process collections, not persistent IDs.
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

The catalog supplies the following stable meanings. A code is data: declaring or comparing it runs no validation, routing, or exception handling:

| `CoreErrorCodeCatalog` property | Exact `Value` | Meaning |
| --- | --- | --- |
| `ProviderNotFound` | `PROVIDER_NOT_FOUND` | The addressed provider instance is not registered; an unattempted routing result. |
| `ChannelNotRegistered` | `CHANNEL_NOT_REGISTERED` | The payload channel has no registered providers; an unattempted routing result. |
| `ChannelMismatch` | `CHANNEL_MISMATCH` | The addressed provider has a different channel; an unattempted routing result. |
| `TransportNotFound` | `TRANSPORT_NOT_FOUND` | No provider has the selected transport within the payload channel; an unattempted routing result. |
| `NullRequest` | `NULL_REQUEST` | A request, request sequence, or element is null. |
| `EmptyRequests` | `EMPTY_REQUESTS` | A message-submission batch contains no requests. |
| `DuplicateRequestId` | `DUPLICATE_REQUEST_ID` | A message-submission batch repeats request IDs. |
| `UnexpectedFailure` | `UNEXPECTED_FAILURE` | An unexpected failure; Core uses this code when wrapping configuration callback exceptions. |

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

ValidationError and MessageError are separate data contracts. Convert them explicitly when recording
validation outcomes; Core does not perform automatic validation or error conversion. See
[message results](#message-results) for constructing individual and aggregate records.

### Returned errors, captured exceptions, and thrown exceptions

Expected failures are represented as returned errors. A `MessageError` may retain a controlled
`MessagingException`; inspect `Exception.InnerException` for the original cause when available. Error
properties are read-only, but the original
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

// Demonstrate the exception contract directly; no provider is invoked.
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

Core wraps configuration callback failures in MessagingException with CoreErrorCodeCatalog.UnexpectedFailure
and the original cause. See
[configuration error handling](configuration.md#configuration-results-callbacks-exceptions-and-disposal).

### Extending error codes as a provider developer

In a consumer or provider assembly, derive a sealed catalog from `Hm.Messaging.Abstractions.ErrorCodeCatalog`
with a private constructor and static read-only properties of type `ErrorCode`. Initialize independent codes
through the inherited protected instance `Create(string value)` method, which assigns the concrete catalog
type as identity. Consumers cannot construct or inherit `ErrorCode` or supply another catalog's identity.
The base exposes no state and no Core code members.

Use `{ComponentName}ErrorCodeCatalog` for official components; this naming convention is recommended for
third-party catalogs. Reuse `CoreErrorCodeCatalog` directly when an existing meaning applies: the original
Core identity is retained. Creating a new code with the same text in an external catalog produces a different
identity. Renaming or moving a catalog to a different type changes that identity; keep catalog types and
meanings stable. No registration, scanning, shared provider base, or custom comparison logic is required.
Keep values stable and in English `UPPER_SNAKE_CASE`; no domain prefix is required. `Create` validates
nonblank strings, not that convention. Core supplies no error-code serialization contract.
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
registration, scheduling, cancellation handling, logging, or recovery.

## Provider send results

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

## Message results

Core defines `MessageStatus`, `MessageResult`, `MessagingStatus`, `MessagingResult`, and `IMessaging`
in `Hm.Messaging`. Result factories construct immutable data and calculate aggregate status. Core supplies an `IMessaging` singleton with provider discovery. Its two `SendAsync` overloads throw
`NotSupportedException`; result factories record supplied facts without executing provider operations.

| `MessageStatus` | Individual outcome |
| --- | --- |
| `Accepted` | The provider accepted the operation; recipient delivery is not guaranteed. |
| `ValidationFailed` | Provider-specific payload validation failed, preventing that provider's send. |
| `SendFailed` | The provider reported an expected operational failure during the send attempt. |
| `NotAttempted` | Routing could not resolve a compatible provider operation; no send was attempted for this outcome. |
| `UnexpectedFailure` | Records an unexpected operation failure; supplied errors can retain a controlled exception. |

| `MessagingStatus` | Aggregate meaning for a nonempty collection of individual outcomes |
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
| `MessageResult.NotAttempted(MessageRequest request, IEnumerable<MessageError> errors)` | Records a routing failure using the requested metadata below; it performs no provider lookup or selection. |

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

### Routing-failure metadata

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
several provider outcomes; the aggregate does not deduplicate or execute requests.
Neither this collection nor its aggregate status can change after construction.

All accepted outcomes produce Success; acceptance mixed with any non-accepted outcome produces PartialSuccess;
no acceptance produces Failure. These are acceptance semantics, never a guarantee of delivery.

The following example constructs data for two provider outcomes with the same original request ID. Its
illustrative error catalog belongs to consumer code. No validation, sending, or automatic error conversion
is performed by these factories. The caller supplies each MessageError explicitly, including its code,
message, affected element, and transient indication.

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
automatically generated messaging outcomes. No factories perform registration, routing,
payload validation, sending, scheduling, cancellation handling, exception isolation, or automatic recovery.
