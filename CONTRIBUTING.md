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
Update the document responsible for the changed behavior: [README](README.md) for consumers,
[architecture](docs/architecture.md) for internals, [development setup](docs/development-setup.md) for local
tooling, and [CI quality](docs/ci-quality.md) for pipeline behavior. Keep implementation history and acceptance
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
