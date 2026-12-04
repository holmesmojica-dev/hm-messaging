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
Sending, providers, registration, routing, and result models remain planned functionality.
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
│       ├── ChannelId.cs
│       ├── IMessagePayload.cs
│       ├── MessageRequest.cs
│       ├── ProviderId.cs
│       ├── TransportId.cs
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
│       │   └── MessageRequestTests.cs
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
| `TransportId.Create(string value)` | Returns an immutable transport-implementation identity with the exact supplied string in read-only `Value`. Multiple provider instances can share it. |
| `ProviderId.Create()` | Returns a new provider-instance identity with a generated, nonempty GUID in read-only `Value`. Retain the object for future registration and addressing. |

All three are sealed classes with private constructors, `IEquatable<T>`, object equality, consistent
`GetHashCode`, `==`, and `!=`. No public constructor or factory accepts an external provider GUID.
Creating a new ProviderId generates a new identity; reading or reusing the retained identifier preserves it.
Automatic provider-ID generation when omitted during registration remains future functionality.

Channel and transport values use ordinal, case-sensitive equality with no trimming, case conversion, or
Unicode normalization. Nonblank strings containing leading/trailing whitespace are preserved exactly.
Equal values of the same identifier type have equal hash codes and work as dictionary/set keys; unequal
values can still have hash collisions. Hash codes are for in-process collections, not persistent identities.
`default(ChannelId)`, `default(TransportId)`, and `default(ProviderId)` are null references, not usable instances.
An identifier differs from null; two null references compare equal with `==`.

Reverse-domain namespace naming is recommended to minimize accidental collisions. Examples include
`com.example.channels.alpha` for a channel and `org.example.transports.primary` or
`org.example.transports.secondary` for transports. These are invented, neutral examples, not predefined values.
This is a naming convention, not a grammar enforced by Core. Concrete channel, transport, and provider-specific
identifiers and usage examples belong in their corresponding packages.
No identifiers or enumerations are predefined. ChannelId and TransportId are independent types; similar
text does not imply hierarchy, inheritance, prefix matching, or routing. Transport identities are never random.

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
var primaryTransport = TransportId.Create("org.example.transports.primary");
var secondaryTransport = TransportId.Create("org.example.transports.secondary");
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
Console.WriteLine(viaSecondary.TransportId!.Value); // org.example.transports.secondary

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
These labels do not denote concrete implementations, predefined identifiers, or available registration APIs:

| Provider instance | ChannelId | TransportId |
| --- | --- | --- |
| Instance A (the retained `providerA`) | `com.example.channels.alpha` | `org.example.transports.primary` |
| Instance B (a separate ProviderId) | `com.example.channels.alpha` | `org.example.transports.primary` |
| Instance C (a separate ProviderId) | `com.example.channels.alpha` | `org.example.transports.secondary` |
| Instance D (a separate ProviderId) | `com.example.channels.alpha` | `org.example.transports.secondary` |
| Instance E (a separate ProviderId) | `com.example.channels.alpha` | `org.example.transports.tertiary` |

With the approved future routing semantics, `allForChannel` would select all five; `oneProvider` only Instance A;
`viaPrimary` Instances A and B; and `viaSecondary` Instances C and D. A request constructed with
`TransportId.Create("org.example.transports.tertiary")` would select Instance E. None of these selections is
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
var transport = TransportId.Create("org.example.transports.primary");
Console.WriteLine(transport == TransportId.Create("org.example.transports.primary")); // True
Console.WriteLine(transport == TransportId.Create("org.example.transports.primary.variant")); // False
var provider = ProviderId.Create();
ProviderId retained = provider;
Console.WriteLine(provider == retained); // True
```

### Planned provider discovery, routing, and isolation

The following decisions preserve architectural continuity only; these APIs and behaviors are not implemented:

- `IMessagingProvider` will expose ProviderId, ChannelId, and TransportId. Each implementation declares its
  channel and transport identities; concrete official provider implementations remain encapsulated.
- `IMessaging.GetProviders()` will be a single parameterless method returning a read-only collection of
  immutable descriptors containing exclusively ProviderId, ChannelId, and TransportId. Consumers will filter
  with LINQ. No additional discovery overloads, concrete instances/types, credentials, or configuration are exposed.
- Core will match exact identifier equality without namespace parsing, hierarchy, prefixes, or concrete-type inspection.
- Each selected provider's `ValidatePayload` will check payload type compatibility and provider-specific content
  before that provider sends. Failure prevents sending only through that provider; other selected providers
  continue independently. There will be no all-or-nothing validation barrier.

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

Repository text uses UTF-8 without a BOM and LF line endings. No SDK pinning or repository-wide
encoding policy is prescribed by the current HM standards; these settings make local builds and
formatting explicit and consistent. CI quality infrastructure is implemented, with required external
configuration complete and remote verification of the duplication refactor pending. Delivery controls must be
established before publication.

## License

This project is licensed under the [MIT License](LICENSE).
