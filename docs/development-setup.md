# Development setup

This guide is for repository contributors. For public APIs, see the [README](../README.md);
for authoritative standards and contribution scope, see [Contributing](../CONTRIBUTING.md).
Run commands from the repository root unless stated otherwise.

## Requirements

- The stable .NET SDK selected by [global.json](../global.json), including its roll-forward policy.
- The target framework and C# language settings in [Directory.Build.props](../Directory.Build.props).
- PowerShell Core (`pwsh`) satisfying the `#requires` declaration in [validate.ps1](../scripts/validate.ps1), plus Git on PATH. Windows PowerShell is unsupported.
- Git for Windows on Windows; a POSIX shell for the hook on Linux and macOS.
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
Source Link, the README, MIT license, and approved logo. The 256 × 256 PNG is below NuGet's 1 MB limit,
and the README displays it at 128 × 128.

Local builds use the development version defined in the project metadata; it does not designate a public release.
When supplied, `ReleaseVersion` controls the package and informational version and the numeric
file version; the assembly version follows the project metadata. Release identity and eligibility are
governed by the [HM release standard](../CONTRIBUTING.md#governing-references). Publication and release automation are unavailable.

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
and Linux case-sensitive path comparison. See the [cross-platform CI notes](ci-quality.md#source-validation-and-compiler-enforcement).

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

Dependency restore uses the configured NuGet policy: audit direct and transitive dependencies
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

Tests use the Microsoft Testing Platform command selected in `global.json`, including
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
intentional return values retain stream 1. See [PowerShell diagnostics and maintainability](ci-quality.md#powershell-diagnostics-and-maintainability).
The baseline also runs `tests/CiQuality.Tests.ps1`, which checks CI orchestration, credentials redaction,
coverage/gate failure handling, and the required-status aggregate using controlled command and log fixtures.
Those checks do not perform remote Sonar analysis or create coverage reports.
They also invoke `tests/SonarVerification.Tests.ps1` for controlled submission/CE/analysis correlation,
coverage failures, and MSBuild execution-time warning-policy checks. The existing regression contracts are retained.

Functional tests use xUnit v3 and cover the public contracts, DI/configuration behavior, and internal scheduler.
The minimum-test policy remains unchanged: an empty suite blocks with MTP exit 8. Infrastructure checks do
not satisfy that minimum. Coverage collection measures production C# with Microsoft Code Coverage;
see [coverage and analysis configuration](ci-quality.md#coverage-and-analysis-configuration) for collector
scope, Sonar import, infrastructure regressions, and remote Quality Gate verification.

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
Partial staging or other inconsistent inputs block with exit 1 and diagnostics naming each affected path.

The consistency scope is deliberately conservative: all index entries and all non-ignored untracked
paths are covered except the exact root `icon.png`. This includes `src/`, `tests/`, `scripts/`, `hooks/`,
project and solution files, SDK and dependency configuration, MSBuild imports, analyzer/formatter
configuration, Git attributes/ignore rules, and documentation text checked by source hygiene. Unknown
file types also block when unstaged or untracked because their influence cannot be established reliably.
The sole exclusion is the approved binary logo: it is package-only metadata, is not decoded by source
hygiene, and is not consumed by the current restore/format/build/test steps. Revisit that exclusion if
a quality step starts consuming it. Ignored untracked build/test artifacts do not block; tracked files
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
working-tree .NET checks operate on consistent validation inputs. Avoid editing files while a
validation run is in progress; this gate checks consistency at entry, not an immutable filesystem snapshot.

For development with unstaged changes, continue to use `validate.ps1` without `-Staged`. It applies the
same normal quality checks without requiring staging. `check-source.ps1 -Staged` remains a targeted
index-hygiene command; it does not replace the commit-phase consistency gate.

Run the same hook validation without creating a commit:

```powershell
pwsh -NoProfile -File ./scripts/validate.ps1 -Staged
git hook run pre-commit
```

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
