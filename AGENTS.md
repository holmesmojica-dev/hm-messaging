# Repository instructions

## Authority and scope

Follow the applicable standards in the read-only [HM Engineering repository](../../hm-engineering):

- [AI-assisted development](../../hm-engineering/docs/standards/ai-assisted-development/engineering-workflow.md).
- [.NET quality](../../hm-engineering/docs/standards/dotnet/quality.md).
- [Repository governance](../../hm-engineering/docs/standards/git-github/repository-governance.md).
- [Release and deployment](../../hm-engineering/docs/standards/delivery/release-and-deployment.md).

The local [Master Document](../Documents/Master%20Document/HM_Messaging_Documento_Maestro.docx)
defines approved product architecture. The human's implementation prompt defines the authorized milestone;
architectural reference material does not authorize implementation by itself. Escalate material conflicts or
missing architectural decisions before implementing the affected work. Human review and approval remain required.

## Local conventions

Core uses the `Hm.Messaging` project and namespace. Keep it independent of concrete channels, transports,
providers, and logging. Preserve immutable contracts and explicit invariants. Use the existing xUnit v3 and
Microsoft Testing Platform infrastructure. Public XML documentation and consumer documentation are in English.
Reference repositories and the Master Document are read-only.

## Documentation conventions

Follow [CONTRIBUTING.md](CONTRIBUTING.md) for documentation responsibilities. Keep the README
consumer-oriented and free of implementation history. Separate development setup and local validation
from CI and SonarQube documentation in their respective guides. Keep public XML documentation accurate,
consistent with the implemented API, and explicit about consumer responsibilities and unavailable behavior.

## Validation and operations

Select implementation-stage checks by impact under the AI-assisted development standard. Relevant entry points:

- `dotnet build Hm.Messaging.slnx --configuration Release --no-restore` (when restore inputs are unchanged).
- `dotnet test --solution Hm.Messaging.slnx --configuration Release --no-build --no-restore --minimum-expected-tests 1`.
- `pwsh -NoProfile -File scripts/check-source.ps1` and `git diff --check`.
- The existing full local/pre-commit entry point is `scripts/validate.ps1`; PR/Main controls remain mandatory.

Do not routinely repeat the full pipeline or collect coverage during a localized implementation milestone.
Do not bypass hooks, tests, analyzers, vulnerability checks, coverage policies, or Quality Gates.
Preserve unrelated changes. Do not stage, commit, create branches/tags/PRs, push, merge, or publish without
explicit authorization. Report actual checks and deferred formal validation; passing checks do not grant approval.
