# Hm.Messaging

<p align="center">
  <img src="https://raw.githubusercontent.com/holmesmojica-dev/hm-messaging/main/icon.png" alt="HM Messaging logo" width="128" height="128" />
</p>

[![License](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)

HM Messaging is a modular, channel-agnostic .NET messaging library under development.
Its planned scope includes provider orchestration, controlled concurrency, and structured results.

## Development status

Phase 1.1 establishes the solution, library and test project foundation, shared build settings,
and NuGet package metadata. Phase 1.2 adds reusable local quality scripts, testing and coverage
commands, and a repository-managed pre-commit hook.
Phase 1.3 adds PR/Main CI quality and SonarQube Cloud integration. The owner confirms external SonarQube
Cloud configuration and GitHub repository secrets/variables are complete. After PR #1's initial failed run
and coverage-scope correction, the owner reports a passing SonarQube Quality Gate with 1.2% new-code duplication.
The assertion-helper refactor targets zero duplication and awaits a new remote analysis to confirm its metrics.
Dependency Graph has been enabled. Required status-check configuration
still awaits verification of actual names and the providing GitHub App. See the [CI quality guide](docs/ci-quality.md).
Phase 2.1 implements channel, transport, and provider identifier factories, the payload interface,
and immutable message requests with three addressing modes and unit tests.
The Validation & Error Contracts milestone adds sealed `ErrorCode`, static `CoreErrorCodeCatalog`,
`Hm.Messaging.Abstractions.ErrorCodeCatalog`, `ValidationError`,
`ValidationResult`, `MessageError`, and `MessagingException`. These are data contracts, not sending behavior.
Phase 2.2 adds the provider interface, per-provider acceptance results, and immutable provider metadata.
Phase 2.3 adds individual and aggregate message results, their status enums, and the messaging interface.
Milestone 2.4 adds native DI registration, immutable provider discovery, explicit provider IDs, fixed and
reloadable configuration, and serialized configuration-result callbacks. Milestone 2.5 implements the internal, domain-agnostic scheduler with shared capacity, Round Robin admission,
and per-call cancellation. Routing and public send orchestration remain planned functionality. Both built-in `IMessaging.SendAsync` overloads currently throw
`NotSupportedException`; registration and discovery do not imply sending support. Concrete providers remain
external to Core.
There is no released package to install from this setup.

The library assembly and namespace are `Hm.Messaging`. Its NuGet package identity is
`HDev.Hm.Messaging.Core`; `HDev` is used only for package identification.

## Repository structure

```text
hm-messaging/
├── .config/
│   └── dotnet-tools.json
├── .github/
│   └── workflows/
│       └── quality.yml
├── docs/
│   └── ci-quality.md
├── src/
│   └── Hm.Messaging/
│       ├── Abstractions/
│       │   └── ErrorCodeCatalog.cs
│       ├── Internal/
│       │   ├── Messaging.cs
│       │   ├── MessagingBuilder.cs
│       │   ├── MessagingConfiguration.cs
│       │   ├── MessagingConfigurationMonitor.cs
│       │   └── SendScheduler.cs
│       ├── ConfigurationChangeResult.cs
│       ├── ConfigurationChangeStatus.cs
│       ├── IMessagingBuilder.cs
│       ├── MessagingOptions.cs
│       ├── MessagingServiceCollectionExtensions.cs
│       ├── ChannelId.cs
│       ├── ErrorCode.cs
│       ├── IMessagePayload.cs
│       ├── IMessagingProvider.cs
│       ├── IMessaging.cs
│       ├── MessageError.cs
│       ├── MessageRequest.cs
│       ├── MessageResult.cs
│       ├── MessageStatus.cs
│       ├── CoreErrorCodeCatalog.cs
│       ├── MessagingException.cs
│       ├── MessagingResult.cs
│       ├── MessagingStatus.cs
│       ├── ProviderId.cs
│       ├── ProviderInfo.cs
│       ├── ProviderSendResult.cs
│       ├── TransportId.cs
│       ├── ValidationError.cs
│       ├── ValidationResult.cs
│       └── Hm.Messaging.csproj
├── tests/
│   ├── SonarVerification.Tests.ps1
│   ├── CiQuality.Tests.ps1
│   ├── LocalQuality.Tests.ps1
│   ├── PlatformQuality.Tests.ps1
│   ├── DiagnosticQuality.Tests.ps1
│   ├── Support/
│   │   └── Assertions.ps1
│   └── Hm.Messaging.Tests/
│       ├── Contracts/
│       │   ├── Errors/
│       │   │   ├── ErrorCodeTests.cs
│       │   │   ├── ErrorCodeCatalogTests.cs
│       │   │   ├── CoreErrorCodeCatalogTests.cs
│       │   │   ├── ValidationErrorTests.cs
│       │   │   ├── ValidationResultTests.cs
│       │   │   ├── MessageErrorTests.cs
│       │   │   ├── MessagingExceptionTests.cs
│       │   │   └── TestErrorCodeCatalog.cs
│       │   ├── Providers/
│       │   │   ├── ProviderInfoTests.cs
│       │   │   └── ProviderSendResultTests.cs
│       │   ├── Messaging/
│       │   │   ├── MessageResultTests.cs
│       │   │   ├── MessageRoutingResultTests.cs
│       │   │   ├── MessagingResultTests.cs
│       │   │   └── ResultSamples.cs
│       │   └── MessageRequestTests.cs
│       ├── Registration/
│       │   ├── ConfigurationConcurrencyTests.cs
│       │   ├── ConfigurationInitializationTests.cs
│       │   ├── JsonConfigurationFixture.cs
│       │   ├── JsonConfigurationIntegrationTests.cs
│       │   ├── TrackingConfiguration.cs
│       │   ├── DynamicConfigurationTests.cs
│       │   ├── InitialConfigurationTests.cs
│       │   ├── ProviderRegistrationTests.cs
│       │   └── RegistrationSamples.cs
│       ├── Identifiers/
│       │   ├── ChannelIdTests.cs
│       │   ├── ProviderIdTests.cs
│       │   └── TransportIdTests.cs
│       └── Hm.Messaging.Tests.csproj
├── hooks/
│   └── pre-commit
├── scripts/
│   ├── CiQuality.psm1
│   ├── Quality.psm1
│   ├── check-dependencies.ps1
│   ├── check-source.ps1
│   ├── check-staged-content.ps1
│   ├── ci.ps1
│   ├── code-coverage.settings.xml
│   ├── install-hooks.ps1
│   ├── test.ps1
│   └── validate.ps1
├── Hm.Messaging.slnx
├── AGENTS.md
├── Directory.Build.props
├── Directory.Build.targets
├── Directory.Packages.props
├── global.json
├── NuGet.Config
├── .editorconfig
├── .gitattributes
├── .gitignore
├── icon.png
├── LICENSE
└── README.md
```

The test project references the library and uses xUnit v3, Microsoft Testing Platform,
and Microsoft Code Coverage. No placeholder tests are included.
Release tooling will be introduced in the Delivery phase.

## Identifiers and message contracts

These five public types live in `Hm.Messaging`. They model identity and request addressing criteria;
they do not register providers, discover instances, route, or send messages. XML documentation ships with
the assembly for IntelliSense. See also [tests and coverage](#tests-and-coverage),
[future architecture](#planned-provider-discovery-routing-and-isolation), and [CI quality](docs/ci-quality.md).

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
The generated provider identity is retained for future registration; no provider is registered by this code.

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

Imagine the following future registrations using neutral instance labels and illustrative values.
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

### Planned provider discovery, routing, and isolation

Provider discovery is implemented in milestone 2.4. Routing and per-provider isolation remain approved
future behavior:

- `IMessaging.GetProviders()` is the single parameterless discovery contract, returning a read-only collection of
  immutable `ProviderInfo` descriptors containing exclusively ProviderId, ChannelId, and TransportId. Consumers will filter
  with LINQ. Discovery is implemented; no additional discovery overloads, concrete instances/types, credentials, or configuration are exposed.
- Core will match exact identifier equality without namespace parsing, hierarchy, prefixes, or concrete-type inspection.
- Each selected provider's `ValidatePayload` will check payload type compatibility and provider-specific content
  before that provider sends. Failure prevents sending only through that provider; other selected providers
  continue independently. There will be no all-or-nothing validation barrier.

## Validation and error contracts

The contracts below are implemented in `Hm.Messaging`, with the external catalog base in
`Hm.Messaging.Abstractions`. They let consumers inspect failures and
provider developers describe validation problems without depending on a concrete channel or transport.
They do not implement sending, routing, error conversion, or recovery orchestration.
XML documentation is generated alongside the assembly for IntelliSense and NuGet packaging.

| Public API | Purpose and result |
| --- | --- |
| `sealed ErrorCode` | Holds a nonblank immutable `Value` and internal catalog identity; implements `IEquatable<ErrorCode>`, typed/object equality, hashing, `==`, `!=`, and `ToString()`. Construction is private; the only factory is internal `Create(string value, Type catalogType)`. |
| `static CoreErrorCodeCatalog` | Exposes the eight Core codes below as static read-only `ErrorCode` properties. It is independent of the external catalog base and uses its own type as catalog identity. |
| `abstract Hm.Messaging.Abstractions.ErrorCodeCatalog` | Provides a protected parameterless constructor and protected nonvirtual instance method `ErrorCode Create(string value)`. It captures the concrete catalog type and delegates creation to Core, without exposing state or Core members. |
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
of individual outcomes and their aggregate is available through the [messaging result contracts](#messaging-outcome-statuses).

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
cancellation will remain `OperationCanceledException`, unwrapped. This phase implements none of that handling.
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
registration, scheduling, cancellation handling, logging, or recovery. See [planned routing and isolation](#planned-provider-discovery-routing-and-isolation),
[tests and coverage](#tests-and-coverage), and [engineering standards](#engineering-standards).

## Provider contracts

Phase 2.2 implements three contracts in `Hm.Messaging`. Milestone 2.4 adds registration and provider
discovery; milestone 2.5 adds internal scheduling. Concrete providers, routing, and public messaging orchestration remain deferred.
Defining an interface does not supply a network implementation. See [validation and error contracts](#validation-and-error-contracts) for error handling
and [planned discovery and routing](#planned-provider-discovery-routing-and-isolation) for deferred behavior.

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
its errors. Unexpected exceptions can propagate; this milestone provides no isolation wrapper. Implementations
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

### Provider metadata and channel-relative transports

`ProviderInfo` retains its three identifier references. Its constructor rejects any null identifier with
`ArgumentNullException`, naming `providerId`, `channelId`, or `transportId`. Identifier factories already
validate their values. Metadata construction neither registers an instance nor checks global uniqueness.
Descriptors expose no provider objects, implementation types, credentials, or configuration. The
`IMessaging.GetProviders()` contract is defined, but its runtime implementation remains planned; the following
array is constructed directly, not discovered from Core:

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

## Provider registration and configuration

Milestone 2.4 implements registration, provider identity validation, immutable discovery, and fixed or dynamic
configuration through native .NET DI. All public APIs in this section are in `Hm.Messaging`.
`IMessagingBuilder.Services` exposes the original `IServiceCollection`; its implementation is internal.
There is no second container, provider registry, logging service, timer, or polling loop.

`AddHmMessaging` has three overloads, each returning `IMessagingBuilder`:

- `AddHmMessaging(IServiceCollection services)`: fixed default limit of one.
- `AddHmMessaging(IServiceCollection services, Action<MessagingOptions> configureOptions)`: a fixed normalized copy.
- `AddHmMessaging(IServiceCollection services, IConfiguration configuration, Action<ConfigurationChangeResult>? onConfigurationChangeResult = null)`:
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

Core, its synchronized limit boundary, and the optional dynamic monitor are singleton services registered by
factories. Register providers and their dependencies as thread-safe singletons as well. Native DI owns objects
created by its factories and disposes them with the container; consumers retain responsibility for instances
registered directly with `AddSingleton(instance)` and for configuration roots they supply. The monitor never
owns or disposes the consumer's `IConfiguration`. Independent containers have independent Core state.

The built-in `IMessaging` currently implements `GetProviders()` only. Both `SendAsync` overloads throw
`NotSupportedException` immediately and invoke no provider. Routing and public request orchestration are deferred. The internal scheduler admits controlled operation
delegates; it is not yet connected to provider sends. The sending/cancellation examples elsewhere describe future contract behavior.

### Default and fixed configuration

The following standalone examples register Core; add at least one external singleton provider before resolving
`IMessaging` (see the complete [external provider example](#developing-and-registering-an-external-provider)).
Native host applications normally supply the standard DI and configuration packages. Standalone consumers need
`Microsoft.Extensions.DependencyInjection`; examples constructing a configuration root also need
`Microsoft.Extensions.Configuration`. Core depends on their abstractions and on native options/primitives.

```csharp
using Hm.Messaging;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
IMessagingBuilder builder = services.AddHmMessaging(); // Fixed at 1; no subscription.
```

```csharp
using Hm.Messaging;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
MessagingOptions? captured = null;
IMessagingBuilder builder = services.AddHmMessaging(options =>
{
    options.MaxConcurrentSends = 50; // Normalized to 32 before service registration.
    captured = options;
});
captured!.MaxConcurrentSends = 7; // Core retains its fixed copy of 32.
```

`MessagingOptions` is sealed and has only mutable `int MaxConcurrentSends`, initially one. Assignment itself
does not validate or update Core. Omitting assignment in the action retains one. The action runs once during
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

### Dynamic configuration, chosen sections, and recovery

Pass any root or section; Core reads only the relative `MaxConcurrentSends` key. No section name or hierarchy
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
    public static void Report(ConfigurationChangeResult result)
    {
        try
        {
            // Diagnostics belong to the consumer; Core has no internal logging dependency.
            System.Console.WriteLine($"{result.OptionPath}: {result.PreviousValue} -> {result.RequestedValue}; " +
                $"{result.Status}, effective {result.EffectiveValue}, {result.Reason}");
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
becomes active when `IMessaging` is first resolved; the monitor subscribes before reading and validating the
current value under synchronization. This current value is a fresh initialization baseline, not a replay of
runtime changes. A valid or normalized baseline initializes the scheduler's effective limit silently, including
when the value changed since registration. Earlier changes are not replayed and initialization alone never
invokes the callback.

An invalid initialization baseline propagates `OptionsValidationException` from `GetRequiredService<IMessaging>()`.
Core releases the failed monitor's subscription and does not cache a partially initialized monitor or scheduler.
If the consumer handles the exception, corrects configuration, and resolves again, initialization can succeed
without duplicate subscriptions or callbacks. Core does not explicitly terminate the application. Once
initialization succeeds, an invalid runtime change instead produces Rejected and retains the last valid
effective concurrency limit; it does not throw `OptionsValidationException`. Consumers must distinguish
and handle these boundaries.

Each reload reads the current value under synchronization and compares its exact raw text with the last
observed value, including invalid or missing values. An identical value causes no conversion, validation,
normalization, state update, scheduler call, or notification. A distinct raw value always produces a result
when a callback exists, even if the effective limit does not change: 40 -> 50 reports Normalized at 32;
0 -> 1 reports Accepted at 1. Only changed effective limits reach the internal scheduler boundary.

At runtime an invalid value, deletion of a key/section, or null value retains the last valid effective
concurrency limit and reports Rejected; monitoring continues. Repeated invalid text or absence does not generate repeated notices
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
        services.AddHmMessaging(root, result => Console.WriteLine($"{result.Status}: {result.EffectiveValue}"));
        services.AddSingleton(createProvider);
        using ServiceProvider container = services.BuildServiceProvider();
        IMessaging messaging = container.GetRequiredService<IMessaging>();
        Console.WriteLine(messaging.GetProviders().Count);

        root["MaxConcurrentSends"] = "invalid";
        root.Reload(); // Rejected; retain 10.
        root["MaxConcurrentSends"] = null;
        root.Reload(); // Rejected; retain 10 and keep observing.
        root["MaxConcurrentSends"] = "20";
        root.Reload(); // Accepted; effective 20.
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
| `int? PreviousValue` | Previous effective limit; null only for normalization during registration. |
| `string? RequestedValue` | Unmodified observed text; null for a missing key or null value. |
| `int EffectiveValue` | Effective limit after processing, always 1 through 32. |
| `ConfigurationChangeStatus Status` | Accepted without adjustment, Normalized into range, or Rejected while retaining the limit. |
| `string? Reason` | English normalization/rejection explanation; optional for Accepted. |

State and the effective limit are updated before results are queued. One executor drains informative callbacks
in FIFO processing order outside internal locks; two callbacks never run simultaneously for one monitor.
A blocked callback does not hold Core's locks: independently delivered root notifications can still update
the effective limit and enqueue later notices. However, an upstream synchronous source can delay those
notifications. Real `appsettings.json` tests with Microsoft's JSON file provider and `reloadOnChange` enabled
confirmed that a blocked consumer callback holds its current provider notification chain: a second physical
file-change token may fire while the provider has not yet loaded or delivered the new value. Once the callback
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
            return services.AddHmMessaging(configuration, result => Console.WriteLine(result.Status));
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

The implemented internal scheduler shares the effective limit across logical calls and result types in one DI instance.
An increase makes additional capacity available; a reduction immediately limits new admissions without
cancelling active sends. For example, 15 active sends with 15 -> 10 -> 20 may admit five more without first
waiting to drop below 10. With 15 -> 10 -> 5, no new send starts until active sends fall below 5.
Round Robin admission and cancellation are exercised using controlled delegates; integration with real provider sends
remains deferred to orchestration. A maximum of 32
is not a guarantee of any provider's capacity; the consumer chooses a suitable value.

### Internal scheduling and deferred public sending

The internal singleton groups independent `Func<CancellationToken, Task<TResult>>` operations by logical
call. All result types share the same capacity. New calls join the tail; one operation is admitted per turn,
and a call with remaining work returns to the tail. Available slots are filled immediately and released
individually. Admission fairness does not imply completion order, delivery order, or bounded latency.

Reservation, committed start, cancellation, limit changes, and release are synchronized. A reservation
counts against capacity immediately. Cancellation before committed start skips the delegate; after committed
start the operation receives the original token and retains its slot until actual termination. Pending work
is removed promptly. A cancelled call waits only for its own active work, then completes with cancellation
and no partial results. Noncooperative work can delay its own call. Consumer token sources are never cancelled.

Each logical call captures its originating .NET execution context before enumerating operations. Every
operation starts in that call's captured context, including `AsyncLocal` values, and normal async continuations
preserve it. Operations do not inherit the context of another completing call, a cancellation callback, or a
configuration reload. `ExecutionContext.SuppressFlow()` is respected: a call submitted with flow suppressed
starts operations in a context-neutral thread-pool environment. Native context restoration isolates operations
from one another, and context-change notification handlers run outside Core locks. Context capture does not
deep-copy mutable objects referenced by AsyncLocal values; their ownership remains the consumer's responsibility.

Results retain input-operation order. All original exceptions from a faulted operation task are preserved, including tasks with multiple faults,
without adding a duplicate of the exception exposed by `await`. Synchronous delegate exceptions are also retained;
the call drains before reporting its faults, while unrelated calls continue. Requested call cancellation takes
precedence over ordinary faults. The scheduler creates no messaging-domain errors or results. Cancellation
registrations are unregistered without waiting under scheduler locks.

Limit increases admit additional work; reductions preserve existing reservations and block new admission
while occupied capacity meets or exceeds the latest limit. One-shot asynchronous dispatch keeps delegates
off the configuration monitor's update stack. No permanent worker, polling loop, timer, retry, or logging
service is introduced. Both public `IMessaging.SendAsync` overloads still throw `NotSupportedException`;
`GetProviders()` remains available. Public routing, sending and cancellation orchestration are deferred.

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

## Messaging outcome statuses

Phase 2.3 defines `MessageStatus`, `MessageResult`, `MessagingStatus`, `MessagingResult`, and `IMessaging`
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

### Messaging interface: implemented discovery, deferred sending

`IMessaging` exposes only:

- `Task<MessagingResult> SendAsync(MessageRequest request, CancellationToken cancellationToken = default)`.
- `Task<MessagingResult> SendAsync(IEnumerable<MessageRequest> requests, CancellationToken cancellationToken = default)`.
- `IReadOnlyList<ProviderInfo> GetProviders()`.

The approved future send overloads return aggregates, even for one request. The current built-in
implementation throws `NotSupportedException` immediately for both overloads and does not invoke providers. `GetProviders` is synchronous and returns read-only,
immutable metadata with no implementation instances, types, credentials, or configuration. Consumers filter
using LINQ; transport queries include the channel. Register the singleton through `AddHmMessaging` and
resolve it after registering at least one provider. No additional discovery overloads are supplied.

The approved future implementation must validate the complete call structure and resolve the batch before
starting sends. Globally null requests/sequences/elements, empty batches, and duplicate input request IDs cause
`MessagingException` with `NullRequest`, `EmptyRequests`, or `DuplicateRequestId`, respectively, without sending.
Critical failures that prevent safe continuation are also thrown. Expected operation failures are returned;
unexpected provider exceptions are isolated, wrapped with the original InnerException, and retained through
MessageError.Exception while other operations continue. These policies are documented contracts, not executed here.

Future concurrency is shared across calls within one DI instance: default one active send, configurable from
one through 32, with Round Robin turns per call. New calls join the end; each free slot serves one eligible
operation and its call requeues if work remains. Capacity is released individually on actual completion.
Fairness provides opportunities for progress, not fixed latency or delivery order. There is no distributed
limit or provider-specific lock supplied by Core. Providers must remain safe for concurrent calls.

### Cancellation scopes and limitations

The following examples require an implementation supplied outside these contracts. They demonstrate consumer
token ownership; they do not implement the scheduler or cancellation orchestration:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Hm.Messaging;

namespace MessagingCancellationExamples;

public static class CancellationScopes
{
    public static Task<MessagingResult> OneCallAsync(IMessaging messaging,
        MessageRequest request, CancellationToken individualToken)
    {
        return messaging.SendAsync(request, individualToken);
    }

    public static Task<MessagingResult[]> IndependentProvidersAsync(IMessaging messaging,
        IMessagePayload payload, ProviderId first, ProviderId second,
        CancellationToken firstToken, CancellationToken secondToken)
    {
        return Task.WhenAll(messaging.SendAsync(MessageRequest.Create(payload, first), firstToken),
            messaging.SendAsync(MessageRequest.Create(payload, second), secondToken));
    }

    public static Task<MessagingResult[]> SharedAcrossChannelsAsync(IMessaging messaging,
        MessageRequest firstChannelRequest, MessageRequest secondChannelRequest, CancellationToken sharedToken)
    {
        return Task.WhenAll(messaging.SendAsync(firstChannelRequest, sharedToken),
            messaging.SendAsync(secondChannelRequest, sharedToken));
    }

    public static async Task<MessagingResult> LinkedAsync(IMessaging messaging,
        MessageRequest request, CancellationToken globalToken, CancellationToken individualToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(globalToken, individualToken);
        return await messaging.SendAsync(request, linked.Token).ConfigureAwait(false);
    }

    public static async Task InspectAsync(IMessaging messaging, MessageRequest request, CancellationToken token)
    {
        try
        {
            MessagingResult result = await messaging.SendAsync(request, token).ConfigureAwait(false);
            Console.WriteLine(result.Status);
        }
        catch (MessagingException failure)
        {
            Console.WriteLine($"{failure.Code.Value}: {failure.Message}");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("The caller cancelled the operation.");
        }
    }
}
```

An independent token per call allows individual cancellation. Separate provider-addressed calls allow
per-provider cancellation; separate channel-addressed calls with independent tokens allow per-channel
cancellation. Sharing one token cancels every associated call, even across channels. Linked sources combine
global and individual signals. A single batch has one token for all its channels/providers and cannot cancel
an internal subset selectively. Core never cancels the consumer's token sources.

The future implementation must remove cancelled pending work immediately and signal active providers. It must
await those active operations' actual termination before propagating an unwrapped `OperationCanceledException`,
without returning a partial aggregate. Active operations hold their slots until they really finish; other calls
continue unless they share the token. Providers own cooperative cancellation and external-operation timeouts;
a noncooperative provider may delay termination. Previously accepted sends are not rolled back. Retrying an
uncertain acceptance can duplicate sends; no retries, idempotency, or deduplication are supplied by these contracts.

### Result construction exceptions

| API | Exact exception conditions |
| --- | --- |
| Provider-outcome factories | `ArgumentNullException` for a null request/provider or, for failures, a null error sequence. `ArgumentException` for a null payload channel, a provider that mismatches the payload channel or requested provider/transport identity (parameter `provider`), empty errors, or null elements. |
| `MessageResult.NotAttempted` | `ArgumentNullException` for a null request or error sequence. `ArgumentException` for a null payload channel, empty/null-element errors, unsupported routing codes, transient routing errors, missing required requested identifiers, or mutually incompatible metadata. |
| `MessagingResult.Create` | `ArgumentNullException` for a null sequence; `ArgumentException` for an empty sequence or any null element. |

Enumerator exceptions propagate unchanged. These construction errors are standard argument exceptions, not
the MessagingException errors of a future send boundary. No factories perform registration, routing,
payload validation, sending, scheduling, cancellation handling, exception isolation, or automatic recovery.

## Requirements

- .NET 10 LTS SDK: `global.json` selects SDK 10.0.401 or a later stable patch in the
  same SDK feature band. Preview SDKs are not selected.
- C# 14, supplied by the .NET 10 SDK.
- PowerShell 7.2 or later (`pwsh`) and Git on `PATH`. Windows PowerShell 5.1 is not supported.
- Git for Windows on Windows; a POSIX shell for the Git hook on Linux and macOS.
- Access to NuGet.org for dependency restore and vulnerability auditing.
- An editor with `.editorconfig` support is recommended.

Shared configuration enables nullable reference types, implicit usings, deterministic builds,
.NET analyzers at `latest-recommended`, and warnings as errors. Package versions are managed
centrally, with transitive pinning enabled. NuGet audit checks direct and transitive dependencies
at every severity: low-severity findings remain warnings; moderate, high, and critical findings
block restore/build. No vulnerability suppressions are configured.

## Build

Run from the repository root:

```shell
dotnet --version
dotnet restore Hm.Messaging.slnx
dotnet format Hm.Messaging.slnx --verify-no-changes --no-restore
dotnet build Hm.Messaging.slnx --configuration Release --no-restore
```

The library generates XML documentation and portable symbols. Package configuration includes
Source Link, the README, MIT license, and approved logo. The original 256 × 256 PNG is retained
unchanged; its size is below NuGet's 1 MB limit, and the README displays it at 128 × 128.

Local builds default to version `1.0.0-dev`, which does not designate a public release.
When supplied, `ReleaseVersion` controls the package and informational version and the numeric
file version; the assembly version remains `1.0.0.0`, following the HM Logging convention.
Future Delivery must derive `ReleaseVersion` from the approved release tag and enforce
HM release eligibility. This phase does not configure publication or release automation.

## Local quality validation

Run the reusable baseline from the repository root:

```powershell
pwsh -NoProfile -File ./scripts/validate.ps1
```

Scripts resolve paths from their own location, so an absolute script path also works from another
directory. Standalone validation verifies SDK compatibility and source hygiene, then executes the HM baseline in order:
**restore and dependency audit -> formatting verification -> Release build and analyzers -> tests**.
Restore uses `--force-evaluate` to avoid a no-op audit; format, build, and test reuse the restored
state, and tests reuse the Release build. Validation never formats, stages, or edits source files.
It stops at the first blocking failure and propagates the native command's non-zero exit code.

Source paths come from Git's NUL-delimited listing, including dotfiles and files beneath hidden directories.
Metadata reads use `Get-Item -LiteralPath ... -Force` so Linux dotfiles and Windows hidden attributes do not
hide valid inputs; their contents still undergo every normal hygiene check. Git path identity is ordinal,
preserving case-distinct and Unicode-distinct names. Filesystem containment follows Windows case-insensitive
and Linux case-sensitive path comparison. See the [cross-platform CI notes](docs/ci-quality.md#cross-platform-source-validation).

Standalone checks are available for targeted feedback:

```powershell
pwsh -NoProfile -File ./scripts/check-source.ps1
pwsh -NoProfile -File ./scripts/check-source.ps1 -Staged
pwsh -NoProfile -File ./scripts/check-staged-content.ps1
pwsh -NoProfile -File ./scripts/check-dependencies.ps1
```

The source validator checks tracked and non-ignored untracked files, or raw Git index blobs with
`-Staged`. It validates supported source, configuration, documentation, script, and hook text as
UTF-8 without BOM, checks final newlines and trailing whitespace, and follows Git's per-file `eol`
attribute (LF by default). Trailing whitespace is rejected consistently with `git diff --check`,
including in Markdown; use explicit markup for hard line breaks. Binary files marked `-text`,
unsupported file types, and ignored generated artifacts are not decoded as text. Source symlinks
are rejected with a diagnostic. No source normalization is performed automatically.

Dependency restore uses the Phase 1.1 NuGet policy unchanged: audit direct and transitive dependencies
at low severity or higher; low findings (`NU1901`) warn, while moderate/high/critical findings block.
`NuGet.Config` explicitly selects NuGet.org as an audit source without replacing package sources.
Audit communication failures (`NU1900`) and missing vulnerability databases (`NU1905`) also block
under warnings as errors. An unavailable database is not a clean security result. There are no
vulnerability suppressions or ignored audit failures.

## Tests and coverage

After a successful restore and Release build, run:

```powershell
pwsh -NoProfile -File ./scripts/test.ps1
pwsh -NoProfile -File ./scripts/test.ps1 -CollectCoverage
```

For a complete local run with coverage, use:

```powershell
pwsh -NoProfile -File ./scripts/validate.ps1 -CollectCoverage
```

Tests use the .NET 10 Microsoft Testing Platform command selected in `global.json`, including
`--minimum-expected-tests 1`. No VSTest adapter, alternate coverage tool, or extra runner is installed.
Test and coverage failures propagate unchanged; coverage is checked only after successful test execution.

`tests/LocalQuality.Tests.ps1` checks the validation scripts themselves using disposable Git fixtures
under ignored `artifacts/quality-tests/`. It runs after the Release build in the baseline, or separately:

```powershell
pwsh -NoProfile -File ./tests/LocalQuality.Tests.ps1
```

It exercises text and staged-content failures, partial staging, additions/deletions/renames, ignored
artifacts, read-only checks, hook installation and conflicts, fail-fast behavior, and native exit-code
propagation. Fixtures are removed in `finally` blocks.
These infrastructure checks do not count toward the functional test minimum or production coverage.
`tests/PlatformQuality.Tests.ps1` adds isolated hidden-file, literal-path, Git casing/Unicode, stale-output,
filesystem-containment, and native byte/exit-code regressions. It requires PowerShell and Git, without an SDK;
its command mocks are infrastructure controls, not functional tests or coverage.
`tests/DiagnosticQuality.Tests.ps1` verifies visible, independently redirectable information diagnostics,
clean success-stream return values, and native output/error/exit-code preservation without an SDK.
The CI, structured Sonar, platform, and diagnostic suites reuse `tests/Support/Assertions.ps1` for condition
and expected-failure assertions while retaining separate counters, diagnostic prefixes, fixtures, and mocks.
Diagnostic regressions also verify the helper's isolation and strict native exit-code checks in child processes.
Quality scripts use `Write-Information -InformationAction Continue` for diagnostics; native output and
intentional return values retain stream 1. See [PowerShell diagnostics and maintainability](docs/ci-quality.md#powershell-diagnostics-and-maintainability).
The baseline also runs `tests/CiQuality.Tests.ps1`, which checks CI orchestration, credentials redaction,
coverage/gate failure handling, and the required-status aggregate using controlled command and log fixtures.
Those checks do not perform remote Sonar analysis or create coverage reports.
They also invoke `tests/SonarVerification.Tests.ps1` for controlled submission/CE/analysis correlation,
coverage failures, and MSBuild execution-time warning-policy checks. The existing regression contracts are retained.

Phase 2.1 adds meaningful xUnit v3 tests for factory construction, identifier invariants, exact ordinal equality,
hashing and null comparisons, plus request identity, payload/channel invariants, reuse, and all three mutually
exclusive addressing modes. Isolated compiler checks verify unsupported consumer usages during API validation.
The minimum-test policy remains unchanged: an empty suite still blocks with MTP exit 8. There is no skip
switch, ignored exit code, or temporary passing mode. Infrastructure checks do not satisfy that minimum.

Microsoft Code Coverage writes native Microsoft XML reports, compatible with future SonarQube
`sonar.cs.vscoveragexml.reportsPaths` integration described in the [CI quality guide](docs/ci-quality.md).
Settings follow the providers reference's static managed instrumentation convention. Dynamic managed
instrumentation is disabled, test assemblies are excluded, and collection includes the current production
assembly `Hm.Messaging.dll`. The only source exclusion is generated `obj/` content, so generated SDK code
does not distort HM-authored coverage. No production members are excluded. If production projects are
added, extend the module inclusion list to include them. No numeric coverage threshold is invented or waived.

Sonar keeps PowerShell scripts under static analysis but excludes the existing infrastructure/regression
files from .NET coverage using `scripts/**/*.ps1`, `scripts/**/*.psm1`, and `tests/**/*.ps1`. Infrastructure
regressions remain mandatory and do not count as functional tests or production coverage. Only the root
`icon.png` binary is additionally excluded from static analysis, without changing the image. PR and Main
share these settings; production C# remains in coverage and the Quality Gate threshold is unchanged.
See [coverage and analysis scope](docs/ci-quality.md#coverage-and-analysis-configuration) for the distinction
and the remote verification still required.

Each invocation uses a fresh directory under `TestResults/tests/<run-id>/` or
`TestResults/coverage/<run-id>/`; earlier reports cannot satisfy a later run. Coverage requires actual
Microsoft XML module data after successful tests. Empty or failed-run reports are diagnostic artifacts,
not evidence of meaningful coverage. `TestResults/`, build output, and local package artifacts are ignored.

## Git pre-commit hook

Preview and activate the repository-managed hook:

```powershell
pwsh -NoProfile -File ./scripts/install-hooks.ps1 -WhatIf
pwsh -NoProfile -File ./scripts/install-hooks.ps1
```

The exact Git configuration change is `git config --local core.hooksPath hooks`; it affects only this
clone. Other settings are preserved. The installer refuses to replace an existing different hooks path.
On POSIX systems it also makes `hooks/pre-commit` executable. Installation is idempotent and needs no
administrator privileges. Git for Windows supplies the shell on Windows; all environments require `pwsh`.

The hook delegates to `validate.ps1 -Staged`. Before SDK checks, restore, formatting, build, or tests,
`check-staged-content.ps1` ensures that validation inputs in the working tree match the Git index.
Previously, staged hygiene and working-tree .NET checks could inspect different content; partial staging
could therefore validate a version other than the one being committed. Such inconsistencies now block
with exit 1 and diagnostics naming each affected path.

The consistency scope is deliberately conservative: all index entries and all non-ignored untracked
paths are covered except the exact root `icon.png`. This includes `src/`, `tests/`, `scripts/`, `hooks/`,
project and solution files, SDK and dependency configuration, MSBuild imports, analyzer/formatter
configuration, Git attributes/ignore rules, and documentation text checked by source hygiene. Unknown
file types also block when unstaged or untracked because their influence cannot be established reliably.
The sole exclusion is the approved binary logo: it is package-only metadata, is not decoded by source
hygiene, and is not consumed by the current restore/format/build/test steps. Revisit that exclusion if
a future quality step consumes it. Ignored untracked build/test artifacts do not block; tracked files
are still checked even if an ignore rule matches them.

For each regular index entry, the check computes the working-tree Git blob identity without writing
objects (`git hash-object`, without `-w`), applying Git's encoding/line-ending normalization. Git-visible
mode/type differences are also checked with automatic index refresh disabled. Unresolved conflicts,
unsupported index types, and source links fail closed. No comparison relies solely on file timestamps,
the staged diff, or `git diff --check`. Additions, deletions, and renames pass when fully staged and
consistent; partial staging, relevant unstaged edits/deletions, and relevant untracked files block.

Resolve a failure by reviewing the named files and explicitly staging the complete intended content,
deletion, or rename yourself. Keep edits intended for another commit separate yourself, then rerun the
check. Validation never stages, stashes, restores, discards, rewrites source, or modifies the Git index.
It does not copy the repository or build an isolated index snapshot. The subsequent staged hygiene and
working-tree .NET checks now operate on consistent validation inputs. Avoid editing files while a
validation run is in progress; this gate checks consistency at entry, not an immutable filesystem snapshot.

For development with unstaged changes, continue to use `validate.ps1` without `-Staged`. It applies the
same normal quality checks without requiring staging. `check-source.ps1 -Staged` remains a targeted
index-hygiene command; it does not replace the commit-phase consistency gate.

Run the same hook validation without creating a commit:

```powershell
pwsh -NoProfile -File ./scripts/validate.ps1 -Staged
git hook run pre-commit
```

## Validation responsibilities

| Lifecycle phase | Responsibility |
| --- | --- |
| Local / commit | SDK and source hygiene; restore/audit, format verification, Release build/analyzers, tests. Pre-commit first requires index/working-tree consistency, then checks index text. Coverage is opt-in locally. |
| Push | No additional hook. Reuse local validation when needed; push is not a substitute for PR checks. |
| Pull request CI | Shared SDK/hygiene/restore/audit/format preparation -> scanner begin -> one Release build -> infrastructure tests -> functional tests/coverage -> scanner end and mandatory gate; plus Dependency Review. |
| Merge to main CI | Fresh coverage -> Sonar -> Quality Gate. Restore/build/test mechanics produce inputs; PR-only checks are not repeated. |
| Release / publication (future Delivery) | Verify eligible main source and release/artifact identity; do not rerun normal Quality. |

Local scripts and pre-commit behavior are preserved. Phase 1.3 adds the CI workflow and scanner configuration;
no pre-push hook, packaging automation, publication, or release tooling is introduced.

## CI Quality and SonarQube Cloud

The `Quality` workflow runs for PRs targeting `main` and pushes to `main`. Its intended required aggregate
is **Quality Gate**. Required GitHub status-check configuration remains pending until the actual names and
providing GitHub App are verified through remote CI execution. The owner reports PR #1's Sonar gate has passed;
the current duplication refactor still requires a remote rerun.
It rejects failed, cancelled, missing, or skipped mandatory results. Main success is independently required
for future release eligibility; a PR result cannot substitute for it.

External SonarQube Cloud configuration is complete, as confirmed by the owner. The repository secret
`SONAR_TOKEN` and repository variables `SONAR_ORGANIZATION`
(`holmesmojica-dev`) and `SONAR_PROJECT_KEY` (`holmesmojica-dev_hm-messaging-core`) are configured.
Optional `SONAR_REGION` remains supported. No GitHub Environment or additional manual approval is required
under the approved single-developer trust model: the owner is the only authorized developer with write access.
Repository Secrets provide no independent approval boundary before credential access. Same-repository PRs
are not inherently trustworthy; executable workflow, script, MSBuild, test, and scanner code must be trusted.
Removing a token from child environments only reduces accidental inheritance; the parent can still access it.
Reassess this model before adding collaborators, write-enabled integrations, or untrusted automation.
Fork/Dependabot analysis remains blocking pending an approved secure contribution policy. The workflow does
not modify repository settings or Sonar projects; local fixtures do not verify credential authorization.

CI uses the pinned .NET scanner, existing Microsoft Code Coverage XML settings, and deterministic report paths
under `TestResults/ci/coverage/`. Missing tests, coverage/import failures, and a failed or unverifiable Sonar gate
block success. HM Engineering prescribes no numeric coverage threshold; no percentage or temporary exception
is invented. Local validation retains unique per-run output directories and needs no Sonar credentials.

The [CI quality guide](docs/ci-quality.md) documents execution order, action pins, credential trust assumptions,
completed external settings, pending status checks, artifact retention, and troubleshooting. Microsoft coverage
import and a passing PR Sonar gate are confirmed by the owner's remote reports. The duplication refactor's
server metrics and gate still require a fresh remote analysis; local validation cannot establish them.
Main validation remains independently required
after merge. The functional suite tests the Phase 2.1 contracts; an empty suite still returns exit 8.
Gate approval now uses fresh scanner metadata, the correlated Compute Engine task, and the resulting
analysis ID through Sonar's Web API. Only import confirmation retains a documented coverage-diagnostic fallback;
latest server metrics and passing log text cannot establish this run's gate. `Directory.Build.targets` restores
warnings-as-errors after Sonar's execution-time override; the command-line property alone was insufficient.

## Troubleshooting

| Failure | Resolution |
| --- | --- |
| Missing tool or SDK mismatch (exit 1) | Install the prerequisites, check `PATH`, and use the stable SDK selected by `global.json`. |
| Source hygiene failure (exit 1) | Save the named file as UTF-8 without BOM using the required line endings; fix the reported whitespace explicitly. Check the index separately when staging only part of a file. |
| Staged-content inconsistency (exit 1) | Review each named input and explicitly stage its complete intended content, deletion, or rename. Keep other edits separate yourself. Use `validate.ps1` without `-Staged` for unstaged development checks. |
| Formatting failure (native non-zero) | Review the diagnostics. Explicitly run `dotnet format Hm.Messaging.slnx --no-restore` to apply fixes, then review the diff and rerun validation. |
| Build or test failure (native non-zero) | Fix the reported compiler, analyzer, or test failure. Do not disable the failing check. |
| Empty suite (exit 8) | Check test discovery and retain meaningful functional tests; infrastructure success does not waive this gate. |
| Audit source unavailable | Restore access to NuGet.org and rerun `check-dependencies.ps1`; do not disable audit or treat missing data as secure. |
| Missing or invalid coverage report (exit 1) | Inspect the current run's directory and collector diagnostics; verify that tests ran successfully and that coverage settings include the production modules. |
| Existing hooks path | Reconcile the existing hook setup explicitly; the installer leaves it untouched. |
| PowerShell execution policy blocks scripts | Use the organization's supported script trust/signing process. The hook does not override execution policy. |

Exit 0 means that all checks requested by that entry point passed; it never means functional tests ran
when only a source or dependency check was requested. Non-zero exits are blocking. Generated diagnostic
reports can be removed explicitly by the developer when no longer needed; validation does not delete old runs.

## Engineering standards

The authoritative standards are maintained in
[HM Engineering](https://github.com/holmesmojica-dev/hm-engineering):

- [HM .NET Quality Standard](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/dotnet/quality.md).
- [HM Git & GitHub Repository Governance Standard](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/git-github/repository-governance.md).
- [HM Release & Deployment Standard](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/delivery/release-and-deployment.md).
- [HM AI-Assisted Development Standard](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/ai-assisted-development/engineering-workflow.md).

Repository text uses UTF-8 without a BOM and LF line endings. No SDK pinning or repository-wide
encoding policy is prescribed by the current HM standards; these settings make local builds and
formatting explicit and consistent. CI quality infrastructure is implemented, with required external
configuration complete and remote verification of the duplication refactor pending. Delivery controls must be
established before publication.

## License

This project is licensed under the [MIT License](LICENSE).
