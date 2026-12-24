# CI Quality and SonarQube Cloud

## Scope

The `Quality` workflow runs for pull requests targeting `main` and pushes to `main`.
It has no path filters, feature-branch push triggers, manual trigger, publication permissions, or Delivery jobs.
Local and staged-content validation are separate entry points described in the
[development setup](development-setup.md). A successful local check does not establish remote workflow or gate success.

## Standards and lifecycle

The standards linked from [Contributing](../CONTRIBUTING.md#governing-references) are authoritative.
This guide describes their repository implementation, not a replacement policy. Required PR/Main controls
remain mandatory; there is no empty-suite waiver, guessed coverage threshold, or credentialed bypass.

| Phase | Required execution |
| --- | --- |
| Local / commit | Existing `validate.ps1`; commit mode first checks staged consistency. No Sonar credentials required. |
| Pull request | SDK, source hygiene, restore with direct/transitive audit, format verification, scanner begin, one Release build/analyzers, infrastructure tests, functional tests with coverage, scanner end, coverage-import confirmation, blocking remote Quality Gate, and Dependency Review. |
| Main | Independently restore/build/test to generate fresh coverage, analyze Main, confirm import, and require the remote Quality Gate. No repeat of PR formatting, infrastructure regression tests, Dependency Review, or vulnerability audit. |
| Delivery | Not implemented. Future Delivery must verify the exact commit's successful Main `Quality Gate` result and artifact identity, rather than rerun normal Quality or reuse a PR result. |

Main restore uses `-p:NuGetAudit=false` only for that mechanical invocation to comply with .NET Quality section 11.3.
The approved repository configuration is unchanged: local and PR restore still audit all direct and transitive
dependencies at every severity, permit low-severity findings as warnings, and block moderate/high/critical
findings and unavailable vulnerability information. No audit suppressions or failed-source bypasses are added.

## Workflow architecture

The workflow uses Ubuntu 24.04 GitHub-hosted runners and the SDK selection in `global.json`, including its
approved stable `latestPatch` policy. `contents: read` is the only declared GitHub token permission.

1. `Analysis Context` rejects fork-originated and Dependabot PR analysis, missing PR origin/author metadata,
   unsupported events, and pushes outside Main. Dependabot authors remain blocked even when the event actor
   is the owner. This PR-editable guard is not an independent credential approval boundary.
2. `Dependency Review` independently runs for PRs and blocks dependency changes at moderate severity or higher.
3. `Build, Test and Analyze` waits for the context check and uses Repository Secrets and Repository Variables.
   It checks out the PR head SHA (Main uses the event SHA) with full history and without persisting credentials,
   sets up the SDK, and invokes `scripts/ci.ps1`. PR source checkout follows Sonar's documented prerequisites.
4. `Quality Gate` runs with `always()` and requires every applicable result to be successful. A failed, cancelled,
   missing, or skipped quality job fails this aggregate. A skipped dependency review is accepted only on Main.

The aggregate is needed because GitHub can otherwise treat a skipped conditional job as successful for a required
check. Mandatory tests or analysis are never converted into a passing result by a conditional skip.

PR runs for the same PR cancel superseded runs. Main runs are not cancelled by newer pushes. GitHub concurrency
can replace a pending run; a commit without a successful Main gate remains ineligible. Context and aggregate
jobs have five-minute timeouts, dependency review ten minutes, and analysis thirty minutes. The scanner waits
up to ten minutes for its remote gate. Subsequent structured verification has a two-minute CE deadline,
two-second polls, and thirty-second HTTP timeouts. Failure, network error, unauthorized access, or timeout blocks.

### Action and scanner versions

Every external action is pinned to a full commit verified against its official release tag:

| Action | Release | Commit |
| --- | --- | --- |
| actions/checkout | v7.0.1 | `3d3c42e5aac5ba805825da76410c181273ba90b1` |
| actions/setup-dotnet | v6.1.0 | `0f4a354dd5547a28c70b7853dbd95d5b67886e73` |
| actions/dependency-review-action | v5.0.1 | `bbc44d14a204704ccc493733616cd1e93a0321ec` |
| actions/upload-artifact | v7.0.2 | `cf430e030ddbb5b0abf93d22962f4752f3646cd9` |

The .NET scanner is pinned to `dotnet-sonarscanner` 11.3.0 in `.config/dotnet-tools.json`. Runtime roll-forward is allowed for
the tool; the project's SDK policy remains unchanged. Tool restore is distinct from application dependency
restore. No NuGet or Sonar cache is restored across jobs or PR trust boundaries.

## Reusable scripts and execution order

`scripts/Quality.psm1` supplies the shared preparation, build, infrastructure-test, and functional-test operations.
`validate.ps1` retains its default local order and staged mode. `scripts/CiQuality.psm1` composes the two CI paths;
the workflow does not duplicate restore, formatting, build, or test command logic.

### Source validation and compiler enforcement

Source hygiene includes hidden files and literal Git paths on Windows and Linux. Metadata reads use
`Get-Item -LiteralPath ... -Force`; Git names retain ordinal identity, while containment comparisons follow
the host filesystem's path casing. Native output bytes, stderr, and exit codes remain distinct.
See [local quality validation](development-setup.md#local-quality-validation) for hygiene rules and
[tests and coverage](development-setup.md#tests-and-coverage) for platform regression controls.

PR preparation occurs before scanner begin. The single scanner-aware build uses `--no-restore`,
`--no-incremental`, `--disable-build-servers`, and `-p:TreatWarningsAsErrors=true`. The final property is deliberate:
SonarScanner clears warnings-as-errors during its MSBuild integration. An execution-time property assignment can overwrite the global property, so
the command-line argument alone is insufficient. `Directory.Build.targets` restores the policy through
`AfterTargets="OverrideRoslynCodeAnalysisProperties"` and asserts it before `CoreCompile`. It changes only
`TreatWarningsAsErrors`; the `NU1901` exception and dependency policy remain intact. No extra production build
is introduced. The scanner configures analyzer rules through its quality profile. When maintaining that profile
or scanner integration, verify that the expected compiler/.NET/Sonar rules remain active in remote CI.

Scanner end runs only after the required build, tests, and coverage report validation succeed. It is not run in
a `finally` block to upload incomplete results after a failure. The scanner is configured to wait for its Quality
Gate; its native non-zero exit is preserved. Exit zero and passing log text alone are insufficient. Structured
verification requires the current submission's metadata, successful CE task, and gate for its returned analysis ID.
Only coverage-import evidence retains a documented diagnostic fallback; gate approval is never parsed from logs.

The orchestrator clears the token from child-process environments to reduce accidental inheritance. This is
not a security boundary: the parent and other PR-controlled executable code in the job can access the token.
The supported .NET scanner receives it as a command-line property, visible to processes with sufficient runner
access. Log redaction is best effort and cannot stop intentional encoding or exfiltration. The approved model
relies on trusted repository write access and trusted executable workflow code, with a least-privilege token.
Repository Secrets provide no independent approval boundary before credential access.

Examples, run from the repository root:

```powershell
# Check settings presence only, not authorization or repository trust assumptions:
pwsh -NoProfile -File ./scripts/ci.ps1 -Phase PullRequest -CheckConfiguration
```

The workflow invokes `ci.ps1 -Phase PullRequest` or `ci.ps1 -Phase Main` on a fresh runner with approved external
settings. Do not run authenticated analysis on unreviewed code or reuse a local scanner session casually.
Failed runs can leave `.sonarqube/` state; CI discards its runner. For an intentional local diagnostic rerun,
review and remove generated state explicitly first. No script silently clears old test or scanner results.

### PowerShell diagnostics and maintainability

Quality scripts use `Write-Information -InformationAction Continue` for informational diagnostics. Explicit
`Continue` keeps messages visible with PowerShell's default silent information preference. Consumers can
redirect stream 6 independently; stream 1 remains reserved for native output and intentional function results.
Error reporting, native stdout/stderr capture, and native exit-code propagation are unchanged. Scanner output
is redacted before reaching either the information stream or the persisted log. This retains the existing
credential trust limitations described above, rather than providing an additional security boundary.

`tests/DiagnosticQuality.Tests.ps1` verifies visibility in a real child PowerShell process, independent stream
redirection, native UTF-8/NUL output and stderr, native failure codes, and uncontaminated helper results.
CI regressions additionally check sanitized scanner returns and output, PR/Main success diagnostics, and the
single structured verification result. These checks run in the normal infrastructure suite; no SDK is required
for the standalone diagnostic regressions.

`tests/Support/Assertions.ps1` supplies shared condition and expected-failure assertions. Suites retain
independent counters, prefixes, fixtures, environment restoration, and command mocks. Expected native exit
codes require an exact match. Diagnostic regressions verify isolation in separate child processes.

Module-private helpers separate submission metadata, context verification, bounded polling, CI preparation,
and test/report validation. They preserve orchestration order, credential lifetime, correlation, and fail-fast
behavior. See [development setup](development-setup.md#tests-and-coverage) for running infrastructure tests.

## Coverage and analysis configuration

Microsoft Code Coverage remains the only collector. The existing static managed instrumentation settings,
production assembly inclusion, test-assembly exclusion, and generated `obj/` source exclusion are preserved.
CI writes native Microsoft XML and xUnit TRX diagnostics under `TestResults/ci/coverage/`.

Sonar imports `TestResults/ci/coverage/**/*.xml` through `sonar.cs.vscoveragexml.reportsPaths`. The test runner
requires at least one test and rejects reuse of a nonempty deterministic output directory. After successful
tests, the reports must contain Microsoft coverage module data; after scanner end, production-file import
must be confirmed. Neither check invents a percentage threshold. No production C# code is excluded from coverage.

### Static analysis, .NET coverage, and infrastructure regressions

These are separate quality signals:

| Signal | Scope and guarantee |
| --- | --- |
| Sonar static analysis | Production C# and PowerShell infrastructure/regression scripts remain eligible for issue analysis. Coverage-only exclusions do not disable static analysis or suppress issues. |
| Microsoft Code Coverage | Measures the production `Hm.Messaging.dll` during meaningful .NET unit tests and emits Microsoft XML. Test assemblies and generated `obj/` sources retain their existing collector exclusions. |
| Infrastructure regression testing | The PowerShell suites execute mandatorily in local/PR validation and check hygiene, orchestration, configuration, and failure handling. Their execution is not measured by the .NET collector and does not count toward functional test minimums or production C# coverage. |

Both PR and Main use the same scanner-begin configuration in `scripts/CiQuality.psm1`:

| Property | Configured exclusions |
| --- | --- |
| `sonar.coverage.exclusions` | Existing `**/obj/**` and `**/bin/**`, plus `scripts/**/*.ps1`, `scripts/**/*.psm1`, and `tests/**/*.ps1`. |
| `sonar.exclusions` | Existing `**/obj/**`, `**/bin/**`, `artifacts/**`, `TestResults/**`, and `.sonarqube/**`, plus the root-relative `icon.png` binary. |

The PowerShell patterns cover the existing script/module and regression script extensions, only under the
named repository-root directories. They do not exclude `src/`, production `.cs` files, C# test files, or whole
`scripts/` or `tests/` directories from static analysis. New infrastructure locations or file types require
an explicit scope review. The root icon is not modified; no broader image pattern is added.

Sonar documents [coverage-only exclusions](https://docs.sonarsource.com/sonarqube-cloud/managing-your-projects/project-analysis/setting-analysis-scope/exclude-from-coverage-duplication)
separately from [analysis exclusions](https://docs.sonarsource.com/sonarqube-cloud/managing-your-projects/project-analysis/setting-analysis-scope/excluding-files-based-on-patterns).
Its [matching rules](https://docs.sonarsource.com/sonarqube-cloud/appendices/defining-matching-patterns) make paths
relative to the project base directory and allow `**` to match zero or more directory segments, including
the scripts directly inside these roots. Configuration regressions exercise both real orchestration paths
with controlled scanner calls and require identical, narrowly scoped settings.

For each remote analysis, verify the coverage scope/import, PowerShell issue analysis, root-icon exclusion,
and resulting Quality Gate. Local .NET coverage does not establish server metrics or remote success.

Actual new-code and Main coverage conditions belong to the configured SonarQube Quality Gate and new-code
definition. Every applicable analysis must satisfy that gate; ongoing maintenance must preserve its enforcement
and verify results for the analyzed commit. Do not copy another HM project's thresholds or create a temporary
passing gate. Future release eligibility requires the successful Main gate for the exact source commit,
irrespective of earlier PR success.

### Submission, task, and analysis correlation

The documented `sonar.scanner.metadataFilePath` property directs fresh `report-task.txt` metadata to
`artifacts/ci/sonar/`. That directory must be fresh at entry, and submission metadata must not exist before
scanner end. The scanner declares the checked-out Git SHA through `sonar.scm.revision`.

Verification validates the configured project and official regional server, then queries:

1. `GET /api/ce/task?id=<ceTaskId>&additionalFields=warnings` for the exact ID in that run's metadata.
   Task ID, project, organization, valid submission time, `SUCCESS`, and a resulting analysis ID are required.
   Pending/in-progress work is bounded; failed, cancelled, missing, and unknown results block.
2. `GET /api/qualitygates/project_status?analysisId=<analysisId>` using only that task's returned ID.
   `projectStatus.status` must be `OK`; no fallback to project/latest/branch status is permitted.

Submission time must fall within the current scanner-end window, allowing thirty seconds of clock skew.
An older successful task cannot validate a fresh run. Keep runner clocks synchronized. This is correlation
for reviewed, correctly executing code, not tamper-proof attestation against malicious code in the same job.

The successful structured record `artifacts/ci/sonar/verification.json` contains the task/analysis IDs, status,
submission window, and declared source SHA. It labels the SHA as declared: the CE response does not prove
the contents of a compiled tree. API calls use bearer authentication, fixed regional hosts, no redirects,
bounded requests, and generic failure messages that do not expose credentials.

### Three distinct coverage guarantees

- Generation: real Microsoft coverage XML after successful nonempty functional tests, validated locally.
- Import: production-file import statistics from this scanner-end invocation and no coverage warnings in
  its diagnostics or the current CE task. This is a deliberately narrow textual fallback.
- Server measurements: coverage conditions, when present in the analysis-scoped gate response, are recorded
  as returned. Absent conditions do not become a fabricated measurement or percentage.

The official APIs do not expose a typed, analysis-scoped sensor-import-success result. The measures
`component` and `search_history` endpoints do not accept `analysisId`; latest project/branch/PR values could
belong to another scan. They are therefore not used as proof for this analysis. The fallback follows the .NET
coverage sensor's import diagnostics and is kept separate from structured gate verification. Missing/changed
diagnostic wording or import warnings block until reviewed. No new coverage threshold is defined.

## Repository quality configuration

External SonarQube Cloud configuration and the GitHub repository secret and required variables are configured.
The project is [holmesmojica-dev_hm-messaging-core](https://sonarcloud.io/summary/new_code?id=holmesmojica-dev_hm-messaging-core)
in organization `holmesmojica-dev`. The external key's suffix does not change the library/project/namespace
identity. Values are supplied through repository variables rather than hard-coded scanner arguments.
No GitHub Environment or additional manual approval is required under the approved single-developer model.
Configuration alone does not demonstrate successful authenticated analysis; verify every run independently.

Ongoing configuration responsibilities:

1. Preserve the configured project identity, repository binding, permissions, region, and CI-based analysis
   settings. No project creation or key change is needed. A successful remote run must verify their operation together.
2. Keep CI-based .NET analysis as the configured analysis path. Actual PR/Main analysis and token authorization
   must be demonstrated through remote runs; completed settings alone do not prove execution success.
3. Maintain the approved quality profiles, security rules, Quality Gate, and new-code definition through
   governance. HM Engineering currently prescribes no numeric coverage threshold.
4. Keep the owner's approved single-developer trust assumptions valid. Review both the workflow revision
   and the checked-out PR head SHA as executable code. Reassess security before introducing collaborators,
   write-enabled integrations, or untrusted automation; do not treat repository origin as proof of trust.
5. Use the existing repository secret `SONAR_TOKEN` through `secrets.SONAR_TOKEN`. Keep it revocable and
   limited to the intended project; confirm permissions for analysis and the CE/gate verification reads.
   Do not broaden privileges automatically when an API request is unauthorized.
6. Use the existing repository variables through `vars.SONAR_ORGANIZATION` and `vars.SONAR_PROJECT_KEY`,
   with optional `vars.SONAR_REGION`:

| Variable / secret | Required value |
| --- | --- |
| `SONAR_ORGANIZATION` variable | `holmesmojica-dev`. |
| `SONAR_PROJECT_KEY` variable | `holmesmojica-dev_hm-messaging-core`. |
| `SONAR_REGION` optional variable | Empty or `eu` for the default instance, `us` or `au` for the corresponding region. |
| `SONAR_TOKEN` repository secret | The owner-configured project analysis credential. Never commit or paste its value into a workflow. |

The workflow supplies PR number, source branch, and base branch from GitHub event metadata through environment
variables, rather than interpolating untrusted branch names into shell code. Main explicitly analyzes `main`.
Missing Sonar or PR configuration is a blocking failure, not a reason to skip mandatory analysis.

GitHub Dependency Graph must be enabled for Dependency Review. Review failure or unavailability blocks
the aggregate on PRs; the workflow does not modify repository settings automatically.

### Fork and Dependabot policy

The current workflow rejects fork and Dependabot PRs before its credentialed job and keeps the required
aggregate failed. These YAML guards can themselves be changed by a PR, so they must not be described as an
independent trust boundary. GitHub normally withholds Actions repository secrets from fork and Dependabot PRs;
retain those restrictions and never provide the Sonar credential to an untrusted run to get a passing check.
No `pull_request_target`, privileged follow-up workflow, shared cache, or credential-bearing artifact exchange
is introduced as an alternative.

A secure contribution/analysis policy remains an explicit external governance decision. The current path
requires the owner to review changes and transfer accepted work to a trusted same-repository PR under the
approved model. Review workflow and build-script changes as executable code. Moving code between repositories
does not establish trust; untrusted code must remain blocked from credentialed execution.

### Approved single-developer model and residual risk

The approved trust model is a public repository with the owner as the only authorized developer with write
access. It uses Repository Secrets and Repository Variables; protected environments and additional manual
approvals are not required. Repository-scoped credentials do not provide isolation equivalent to an
independent approval boundary.

Repository write access and trusted workflow code are the credential trust assumptions. Repository Secrets
do not provide an independent approval boundary before access: write-capable code can reference the secret
in another workflow or bypass PR-editable context guards. Least-privilege GitHub token permissions do not
restrict the separate Sonar credential's permissions. Restrict write access and keep the analysis token scoped.

Same-repository origin does not imply trusted code. Review workflow changes, parent scripts, imported MSBuild
targets, tests, scanner configuration, generated files, and dependency execution before releasing the token.
Any code executing in that job can read or exfiltrate it, even if child environments are cleared.
Approval to run a fork workflow is not a substitute for reviewing the code for credential access. Moving fork
code into a same-repository branch is also not a trust upgrade by itself. Restrict repository/secret administration,
use a fresh hosted runner, limit token scope, and revoke a token if exposure is suspected. These residual risks
cannot be eliminated by a check stored in the same PR-controlled repository.

Reassess this security model before adding collaborators, write-enabled integrations, or untrusted automation.
Evaluate the new executable-code and secret-access surface and adopt appropriate controls before granting
access. Keep remote configuration changes under owner-controlled governance; never expose secret values in source or logs.

## Required Status Checks and Main eligibility

Workflow name: **Quality**. Stable job names:

- **Analysis Context**
- **Dependency Review**
- **Build, Test and Analyze**
- **Quality Gate**

The required aggregate is **Quality Gate**, provided by GitHub Actions. It covers the applicable PR
dependency review and the scanner-enforced Sonar gate, and it also exists on Main. Required status-check
maintenance must compare the Main ruleset with actual check names and the providing GitHub App from workflow
runs, especially after job renaming or integration changes. Do not substitute a guessed Sonar application check
name. Verify any additional required checks in the same way. The workflow does not modify protection or rulesets;
this guide does not establish the current remote ruleset settings.

For Main eligibility, future Delivery must examine the successful **Quality Gate** job of the **Quality** workflow
triggered by `push` to `refs/heads/main` at the exact tagged source SHA. A PR check, submitted analysis,
infrastructure-test pass, missing result, cancelled run, or empty-suite result cannot establish eligibility.
Delivery automation and eligibility publication scripts are unavailable.

## Artifacts and troubleshooting

The diagnostic artifact name is `quality-<event>-<run-id>-<attempt>`, retained for seven days. Only CI coverage XML,
TRX reports, the sanitized scanner log, and structured `artifacts/ci/sonar/verification.json` are uploaded.
The scanner log is redacted before output or persistence; raw scanner metadata/state is not uploaded.
Scanner state, source contents, authentication settings, caches, and release packages are never uploaded.
No-files warnings from the diagnostic upload do not waive the mandatory checks: a run that fails before producing
diagnostics remains failed through the aggregate.

| Failure | Action |
| --- | --- |
| Missing Sonar settings | Check the existing repository secret/variables and their workflow bindings; missing values remain blocking. |
| Unsupported or unverifiable execution context | Restore valid PR/Main metadata and follow the approved trust policy; do not bypass the guard. |
| Fork/Dependabot context rejected | Follow the approved contribution process; no credentialed bypass is available. |
| Exit 8 / zero functional tests | Check test discovery and retain meaningful functional tests; do not waive the gate. |
| Vulnerability or unavailable audit source on PR | Restore source access or remediate according to severity; local and PR policies are unchanged. |
| Nonempty CI output or scanner directory | Use a fresh runner or explicitly review/remove generated state before retrying. |
| Coverage XML or import confirmation missing | Check collector output, production module inclusion, scanner paths and sanitized diagnostics. No threshold substitution is allowed. |
| Sonar gate failed, unavailable, or timed out | Inspect the project gate and service result; the commit remains ineligible. |
| Scanner diagnostic wording changed | Review the parser against the verified scanner/plugin behavior before changing it; unknown results fail closed. |
| Submission/task/analysis mismatch or API denial | Inspect current metadata and token permissions through the owner-managed process. Do not reuse a previous gate or grant broad permissions to bypass the failure. |
| Dependency Review unavailable | Enable/verify the required GitHub capability externally. It must not be silently skipped on PR. |

Local checks verify syntax, action pins, orchestration, failure propagation, and report configuration.
They do not authenticate Sonar requests, establish current server metrics, or prove remote workflow success.
Verify PR and Main independently; neither local fixtures nor a PR gate substitute for the exact Main result.

## Official references

- [GitHub repository secrets and workflow bindings](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets).
- [GitHub secure use reference](https://docs.github.com/en/actions/reference/security/secure-use).
- [SonarQube Cloud Web API authentication and regional instances](https://docs.sonarsource.com/sonarqube-cloud/appendices/web-api.md).
- [Scanner metadata and native gate-wait properties](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/analysis-parameters/parameters-not-settable-in-ui.md).
- [Sonar .NET scanner behavior](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/scanners/sonarscanner-for-dotnet/using.md).
- [Sonar PR source-checkout prerequisites](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/pull-request-analysis.md).
- [Live API definitions](https://sonarcloud.io/api/webservices/list) for `api/ce/task`, `api/qualitygates/project_status`, and the measures endpoints.

## Remote verification

For a PR run, inspect credential bindings, Dependency Review, scanner-integrated compiler/analyzer enforcement,
production coverage import, submission/CE/analysis correlation, and the blocking Quality Gate. Confirm actual
status-check names and the providing GitHub App against the ruleset. A missing or empty functional suite
blocks at exit 8. Verify Main analysis and its independent gate after merge; a PR result cannot substitute.

This guide describes required checks rather than recording past run results. Local validation does not
claim authenticated SonarQube analysis, remote workflow success, or current server coverage/duplication metrics.
