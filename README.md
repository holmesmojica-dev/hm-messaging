# Hm.Messaging

<p align="center">
  <img src="https://raw.githubusercontent.com/holmesmojica-dev/hm-messaging/main/icon.png" alt="HM Messaging logo" width="128" height="128" />
</p>

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=holmesmojica-dev_hm-messaging-core&metric=alert_status&branch=main)](https://sonarcloud.io/summary/overall?id=holmesmojica-dev_hm-messaging-core&branch=main)
[![Code Coverage](https://sonarcloud.io/api/project_badges/measure?project=holmesmojica-dev_hm-messaging-core&metric=coverage&branch=main)](https://sonarcloud.io/summary/overall?id=holmesmojica-dev_hm-messaging-core&branch=main)
[![License](https://img.shields.io/badge/license-MIT-green.svg)](https://github.com/holmesmojica-dev/hm-messaging/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-512BD4)](https://dotnet.microsoft.com/)

HM Messaging Core provides immutable messaging contracts, native dependency-injection registration,
reloadable scheduling configuration, and provider discovery for .NET applications. Channels, payloads,
and transport implementations belong to the application or external provider packages.

The registered `IMessaging` service supports provider discovery. Both of its `SendAsync` overloads throw
`NotSupportedException`; use this guide for the capabilities available in Core, not as a delivery API.

## Installation and prerequisites

The package identity is `HDev.Hm.Messaging.Core`; the assembly and namespace are `Hm.Messaging`.
To evaluate this source checkout, reference `src/Hm.Messaging/Hm.Messaging.csproj` from a compatible .NET
application. The target framework is defined in
[Directory.Build.props](https://github.com/holmesmojica-dev/hm-messaging/blob/main/Directory.Build.props); the repository SDK is selected by
[global.json](https://github.com/holmesmojica-dev/hm-messaging/blob/main/global.json). No dependency versions are prescribed by this guide.

For example, from a directory containing the checkout as `hm-messaging`:

```shell
dotnet new console --name MessagingQuickStart
dotnet add MessagingQuickStart/MessagingQuickStart.csproj reference hm-messaging/src/Hm.Messaging/Hm.Messaging.csproj
```

## Quick Start

Replace the console application's `Program.cs` with this complete example. It creates an immutable payload
and a transport-targeted request using consumer-defined identifiers. It performs no network operation and
requires no provider, configuration file, credentials, or external service.

```csharp
using System;
using Hm.Messaging;

var channel = ChannelId.Create("com.example.notifications");
var transport = TransportId.Create("primary");
IMessagePayload payload = new ExamplePayload(channel, "Hello from the application.");
MessageRequest request = MessageRequest.Create(payload, transport);

Console.WriteLine(request.Payload.ChannelId.Value); // com.example.notifications
Console.WriteLine(request.TransportId!.Value);      // primary
Console.WriteLine(request.RequestId != Guid.Empty); // True

sealed class ExamplePayload : IMessagePayload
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
```

Run it:

```shell
dotnet run --project MessagingQuickStart/MessagingQuickStart.csproj
```

The output is the channel name, `primary`, and `True`. The request retains its generated RequestId and the
original payload. Reusing the request preserves its identity; it does not provide idempotency or deduplication.

## Essential concepts

| Concept | Purpose |
| --- | --- |
| ChannelId | Exact communication-channel identity, owned by the application or provider package. |
| TransportId | Exact transport value relative to a channel; compare both to identify a logical transport. |
| ProviderId | Stable identity of one configured provider instance. |
| IMessagePayload / MessageRequest | Immutable message data and separate, mutually exclusive provider/transport targeting criteria. |
| Validation and result contracts | Immutable records of supplied problems and outcomes; acceptance does not guarantee delivery. |

Identifiers are case-sensitive and are not normalized. Core defines no channel or transport constants and
infers no hierarchy from identifier text. Payload implementations must be immutable and expose a stable,
non-null ChannelId. For factory constraints and exceptions, see the [contract guide](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/contracts.md).

## Integration guides

- [Configuration](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/configuration.md): registration overloads, options, validation, scheduling strategies, reloads, and grouped notifications.
- [Providers](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/providers.md): a complete custom provider, singleton registration, direct provider calls, and discovery queries.
- [Contracts](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/contracts.md): identifiers, payloads, requests, error catalogs, exceptions, and result invariants.
- [Architecture](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/architecture.md): internal scheduling, synchronization, cancellation, and lifecycle boundaries.

Register Core once and at least one external singleton provider before resolving `IMessaging`. Discovery
returns immutable metadata without provider instances, credentials, or configuration. The provider guide
shows working fluent and direct DI examples. Core does not supply retries, idempotency, or delivery tracking.

## Contributing

See [Contributing](https://github.com/holmesmojica-dev/hm-messaging/blob/main/CONTRIBUTING.md),
[development setup](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/development-setup.md), and
[CI quality](https://github.com/holmesmojica-dev/hm-messaging/blob/main/docs/ci-quality.md) for repository development and validation.

## License

Licensed under the [MIT License](https://github.com/holmesmojica-dev/hm-messaging/blob/main/LICENSE).
