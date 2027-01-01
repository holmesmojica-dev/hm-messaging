# Contributing

This guide is for contributors to HM Messaging Core. Read [AGENTS.md](AGENTS.md) for repository instructions
and the [development setup](docs/development-setup.md) for tools, build commands, tests, and hooks.

## Governing references

[HM Engineering](https://github.com/holmesmojica-dev/hm-engineering) is authoritative for organizational standards:

- [AI-assisted development](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/ai-assisted-development/engineering-workflow.md).
- [.NET quality](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/dotnet/quality.md).
- [Repository governance](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/git-github/repository-governance.md).
- [Release and deployment](https://github.com/holmesmojica-dev/hm-engineering/blob/main/docs/standards/delivery/release-and-deployment.md).

The local Master Document referenced by [AGENTS.md](AGENTS.md) defines approved product architecture.
An implementation request defines authorized scope; the architecture reference does not authorize additional
work. Preserve approved public contracts and escalate material architectural conflicts or missing decisions
before implementing affected behavior. Reference repositories and the Master Document are read-only.

## Preparing a change

Review the working tree and relevant implementation before editing. Preserve unrelated changes. Keep Core
independent of concrete channels, transports, providers, and logging. Use immutable contracts and explicit
invariants; avoid dependencies or abstractions unrelated to the approved scope.

Keep public XML documentation and consumer examples in English and consistent with the actual API.
Update the document responsible for the concept:

| Document | Responsibility |
| --- | --- |
| [README](README.md) | Overview, source installation, executable Quick Start, and navigation. |
| [Configuration](docs/configuration.md) | DI registration, options, validation, reloads, notifications, and scheduling settings. |
| [Providers](docs/providers.md) | Provider responsibilities, payload design, direct sends, registration, and discovery. |
| [Contracts](docs/contracts.md) | Identifiers, requests, validation/results, error catalogs, exceptions, and invariants. |
| [Architecture](docs/architecture.md) | Implemented internals, dependency boundaries, synchronization, and lifecycle. |
| [Development setup](docs/development-setup.md) | Tool prerequisites, local build/validation, tests, and hooks. |
| [CI quality](docs/ci-quality.md) | Pipelines, analysis, coverage, gates, and repository quality configuration. |

Keep dependency versions in their authoritative project/workflow manifests and link to them rather than
copying values into guides. Keep examples self-contained and distinguish data construction, direct provider
calls, and the actual behavior of the registered Core service. Keep implementation history and acceptance
matrices in the Master Document rather than these guides.

## Validation and review

Select checks by impact under the AI-assisted development standard. Documentation changes require accuracy,
link/anchor, example, XML, and package checks where applicable. Code changes require relevant build, static
checks, and tests. Do not routinely repeat the full pipeline or collect coverage during localized work.
The [local validation and hooks](docs/development-setup.md#local-quality-validation) and mandatory PR/Main
controls remain in force; targeted checks do not replace them.

Report actual changes, checks, failures, deferred validation, and limitations. Review the full diff and
untracked files, run `git diff --check`, and preserve Git index integrity until explicitly authorized to stage.
Human review and approval are required; successful automation does not authorize integration or publication.
Follow repository governance for branches, pull requests, commits, and releases.
