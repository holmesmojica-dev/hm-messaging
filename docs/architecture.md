# Architecture

This guide describes implemented Core components and their boundaries for implementers and reviewers.
The local Master Document referenced by [AGENTS.md](../AGENTS.md) is the architecture authority;
implementation changes require explicit authorized scope. See the [README](../README.md) for getting started and the specialized [configuration](configuration.md),
[provider](providers.md), and [contract](contracts.md) guides for public APIs.

## Components and dependency boundaries

Core uses `Hm.Messaging` for public contracts and `Hm.Messaging.Internal` for implementation details.
`Hm.Messaging.Abstractions` contains the external error-catalog creation boundary. Dependencies are native
.NET DI, configuration, options, and change-token primitives. Core is independent of concrete channels,
transports, provider implementations, and logging.

| Component | Current responsibility |
| --- | --- |
| Identifiers and MessageRequest | Immutable values, exact equality, structural validation, and exclusive request addressing criteria. |
| Validation/error/result contracts | Immutable snapshots of supplied facts, catalog-qualified errors, and calculated aggregate acceptance status. |
| IMessagingProvider | External provider validation/send contract; no concrete provider is supplied. |
| MessagingServiceCollectionExtensions / MessagingBuilder | Native singleton registration and fluent access to the original IServiceCollection. |
| Internal.Messaging | Validates registered provider identities and exposes an immutable ProviderInfo discovery snapshot. Both public send overloads throw NotSupportedException. |
| MessagingConfiguration | Centralized invariant-culture conversion, validation, normalization, option paths, and callback exception wrapping. |
| MessagingConfigurationMonitor | Internal reload subscription, synchronized effective state, FIFO callback delivery, and disposal. |
| SendScheduler | Domain-agnostic operation admission, shared concurrency, per-call cancellation, context isolation, and completion. |

There is no second container, additional provider registry, generic configuration monitoring framework,
internal logger, permanent worker, retry loop, timer, or persistent queue.

## Immutable contracts and identity

Public identifiers, requests, errors, results, and metadata form the data boundary. They retain supplied
facts without invoking providers or resolving request targets. Core owns their construction invariants and
equality; the abstract error-catalog boundary lets external assemblies create catalog-qualified codes.
See [contracts](contracts.md) for exact equality, nullability, copying, and collection guarantees.

## Registration, discovery, and ownership

`AddHmMessaging` registers singleton factories in the native service collection without constructing a
temporary container. The builder exposes that collection to provider packages. Fixed options are validated
and copied at registration; dynamic configuration uses a monitor created during first service resolution.
The registration overloads and failure boundaries are documented in [configuration](configuration.md#registration).

`Internal.Messaging` validates provider identities once during construction and builds an immutable discovery
snapshot. Discovery extensions query that snapshot without additional registries, caches, or interface state.
See [providers](providers.md#provider-identity-and-registration) for identity constraints and registration examples.

Each container owns its monitor and scheduler capacity. Native DI owns factory-created singleton resources;
consumers own directly registered instances and supplied configuration roots. External packages own provider
resources and thread safety; Core introduces no provider-specific dependencies.

## Configuration state and monitoring

`MessagingConfiguration` centralizes conversion, validation, normalization, option paths, and callback exception
wrapping. Its shared `ReadStrategy` reads the indexer and, when null, checks child keys with ordinal,
case-insensitive comparison. It supplies raw text and observable presence without inspecting concrete providers.
See [configuration rules](configuration.md#conversion-validation-and-normalization) and
[source limitations](configuration.md#strategy-configuration) for the public behavior.

The monitor subscribes before reading its initialization baseline. Consumer configuration getters and child-key
enumeration execute outside Core locks. A generation counter detects reloads during these reads and forces
a fresh silent baseline before publishing a scheduler. Failed initialization releases the subscription and
publishes no partial monitor or scheduler, allowing a later resolution attempt.

After initialization, each notification reads both properties outside locks. Under its state lock, the monitor
compares raw text ordinally and strategy presence before validation, tracks last observed and effective values
separately, and validates changed properties independently. Effective state remains strongly typed. If it changes,
one `SendScheduler.UpdateConfiguration` call adopts the limit/strategy pair atomically; no call is made for
unchanged effective values. This prevents admission with an intermediate configuration.

Immutable notification batches are queued after state adoption. The reload-token adapter lets native observation
rearm before draining, so independently delivered reloads can update state while a callback blocks. A single
drainer claims batches under the monitor lock and invokes callbacks outside it, preserving FIFO serialization
and permitting reentrancy. The adapter cannot make an upstream synchronous provider asynchronous; see the
[JSON source limitation and callback contract](configuration.md#configuration-results-callbacks-exceptions-and-disposal).

If a callback throws, the drainer clears pending notices, releases its executor state, and propagates the wrapped
failure without reverting effective configuration. Later notifications can start another drain. Disposal and
callback claims share the state lock: disposal marks the monitor closed, discards pending batches, and
unsubscribes outside that lock. A claimed callback may finish afterwards; disposal does not wait for it and
admits no subsequent state updates or callback claims. The monitor never disposes the supplied configuration.

## Send scheduler

The internal singleton groups independent `Func<CancellationToken, Task<TResult>>` operations by logical
call. All result types share the same capacity. In RoundRobin, new calls join the tail; one operation is admitted per turn,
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

Results retain input-operation order. Each position contains an encapsulated OperationOutcome<TResult>
with either its successful result or an immutable list of original exceptions. A failed outcome does not expose
a successful result. Synchronous faults and every original fault from an asynchronous task are preserved once,
without duplicating await's representative exception. Individual faults never fault the scheduling call or hide
other successes. Remaining eligible work continues, and capacity is released exactly once. Requested call
cancellation takes precedence and returns no normal partial collection. The scheduler creates no domain errors
or results and performs no domain-specific error conversion. Cancellation registrations are unregistered
without waiting under scheduler locks.

### Admission strategies and transitions

A ready queue implements RoundRobin tail requeueing. A separate linked list tracks the original
arrival order of unfinished logical calls, including calls whose remaining work is already active. Sequential
admits only from the oldest unfinished call, using available capacity within that call. It cannot start another
call while the selected call has active work, even if all its delegates have already been admitted.

Both modes use one shared capacity pool. Limit changes and strategy adoption occur under the same scheduler lock.
A RoundRobin-to-Sequential transition pauses new admission until all admitted reservations terminate; pending
calls then resume in original arrival order. Sequential-to-RoundRobin resumes admission immediately, including
while work remains active. Switching back to RoundRobin during a drain cancels only that transition. Repeated
updates preserve operations, outcomes, and tokens; the latest valid strategy prevails.

Limit increases admit additional work; reductions retain active reservations until termination and block new
admission while capacity is occupied. One-shot asynchronous dispatch keeps delegates off the monitor's update
stack. There is no permanent dispatch worker.

## Public API boundary

Internal scheduling accepts delegates and has no dependency on messaging-domain results or providers. It is
not connected to public sending. Both registered `IMessaging.SendAsync` overloads throw `NotSupportedException`
synchronously, including invalid or cancelled input; see the [messaging interface](providers.md#messaging-interface).
No request routing, provider validation/send orchestration, or domain-result aggregation is performed by that service.

See [providers](providers.md#provider-responsibilities-and-direct-calls) for external provider responsibilities
and direct calls, and [message results](contracts.md#message-results) for constructing outcome records.
