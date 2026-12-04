# CI Quality and SonarQube Cloud

## Implementation status

The `Quality` workflow implements Phase 1.3 for pull requests targeting `main` and pushes to `main`.
It has no path filters, feature-branch push triggers, manual trigger, publication permissions, or Delivery jobs.
Local validation and commit-specific staged-content consistency remain separate entry points.

The infrastructure is implemented. The owner confirms external SonarQube Cloud configuration and GitHub
repository secrets/variables are complete. PR #1's initial remote run failed during source hygiene and Dependency
Review. Dependency Graph has since been enabled by the owner. A subsequent remote analysis, as reported by
the owner, successfully imported Microsoft coverage but included PowerShell in its coverage denominator.
The owner now reports a passing SonarQube Quality Gate with 1.2% new-code duplication. The assertion-helper
refactor targets zero duplication and awaits a new remote analysis; local checks do not establish server metrics
or complete workflow success. Required status-check configuration still awaits verification of actual names and the providing
GitHub App. Phase 2.1 supplies meaningful
functional tests for identifiers and message contracts. An empty suite still blocks with Microsoft Testing
Platform exit 8. No bootstrap waiver, successful remote analysis, or release eligibility is implied by local tests.

## Standards and lifecycle

HM Engineering is authoritative, specifically the .NET Quality Standard sections 6-11, Repository Governance
sections 9-12 and 16, and the Release & Deployment Standard's eligibility and One Build boundaries.
Repository Governance sections 4 and 7 permit a single-developer approval policy; sections 9-12 permit
Repository Secrets and Variables with least privilege. No explicit engineering requirement mandates a
protected GitHub Environment or an additional manual approval for the owner's approved current model.
The current ADR directory is empty. The standards define no universal numeric coverage percentage and no
different numerical thresholds for PR new code, Main overall coverage, or release eligibility.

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

The .NET scanner is pinned to `dotnet-sonarscanner` 11.3.0 in `.config/dotnet-tools.json`, matching the verified
HM reference version and starting successfully with the selected SDK. Runtime roll-forward is allowed for
the tool; the project's SDK policy remains unchanged. Tool restore is distinct from application dependency
restore. No NuGet or Sonar cache is restored across jobs or PR trust boundaries.

## Reusable scripts and execution order

`scripts/Quality.psm1` supplies the shared preparation, build, infrastructure-test, and functional-test operations.
`validate.ps1` retains its default local order and staged mode. `scripts/CiQuality.psm1` composes the two CI paths;
the workflow does not duplicate restore, formatting, build, or test command logic.

### Cross-platform source validation

PR #1 reached a Linux metadata lookup failure for the existing `.editorconfig`. PowerShell treats Linux
dotfiles as hidden: `Test-Path` can succeed while `Get-Item -LiteralPath` without `-Force` cannot retrieve the item.
Both working-tree hygiene and staged-content consistency now use `Get-Item -LiteralPath ... -Force` before
checking reparse-point attributes. This preserves link rejection, strict UTF-8/BOM checks, Git line-ending policy,
whitespace checks, and read-only behavior. [Microsoft documents that `-Force` includes hidden items and does
not override security restrictions](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.management/get-item#-force).

Git's NUL-delimited path list remains the source of inputs, including hidden directories and literal wildcard
characters. Ordinal path deduplication and attribute dictionaries preserve case-distinct and Unicode-distinct
Git names. Repository-root and test-result containment comparisons respect Windows versus Linux path casing.
Native commands still use argument arrays, raw stdout bytes, separate stderr, and unchanged exit propagation.
Hidden-only stale result directories remain blocking through forced enumeration. No workflow permissions,
Dependency Review severity, or aggregate Quality Gate behavior are changed by this correction.

`tests/PlatformQuality.Tests.ps1` runs alongside the existing regressions, without requiring an SDK. It covers
hidden valid/invalid files, staged consistency, literal Unicode paths, independent Git attribute policies,
case/Unicode-distinct index paths, hidden stale output, OS-specific containment, and actual native exit/byte capture.
The Linux-only physical case-pair control runs on a case-sensitive filesystem; command mocks do not count as
functional tests or coverage. Full local quality validation still executes all required infrastructure and functional tests.

Targeted validation reproduced the original failure and passed the corrected checker plus platform regressions
on a case-sensitive WSL Ubuntu 26.04 filesystem with portable PowerShell 7.7. The WSL image lacks ICU and the
.NET SDK, so this probe used process-local invariant globalization and did not run the full .NET pipeline.
Windows executes the complete local quality pipeline with coverage. This evidence does not replace the Ubuntu
24.04 GitHub runner rerun or authenticated Sonar verification.

Dependency Review returned Forbidden while Dependency Graph was disabled, as reported by the owner. The owner
has enabled the graph. Success must be verified on the next remote run; no evidence currently requires broader
workflow permissions, and none are added. The required aggregate continues to reject a failed or unavailable review.

PR preparation occurs before scanner begin. The single scanner-aware build uses `--no-restore`,
`--no-incremental`, `--disable-build-servers`, and `-p:TreatWarningsAsErrors=true`. The final property is deliberate:
SonarScanner clears warnings-as-errors during its MSBuild integration. Review controls using the installed
11.3 target demonstrated that an execution-time property assignment can overwrite the global property:
the command-line argument alone is insufficient. `Directory.Build.targets` now restores the policy through
`AfterTargets="OverrideRoslynCodeAnalysisProperties"` and asserts it before `CoreCompile`. It changes only
`TreatWarningsAsErrors`; the `NU1901` exception and dependency policy remain intact. No extra production build
is introduced. The scanner still configures analyzer rules through its quality profile; authenticated validation
must confirm the complete expected compiler/.NET/Sonar rule set is active.

Controlled checks passed with the HM target imported both before and after the actual scanner target.
Separate temporary compiler and analyzer probes failed with exit 1 for `CS1030` and `CA1822`, respectively.
These are property and standalone compiler controls, not a successful authenticated scanner-integrated build.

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
# Existing local behavior, without staging or Sonar configuration:
pwsh -NoProfile -File ./scripts/validate.ps1 -CollectCoverage

# Additional infrastructure regression tests only:
pwsh -NoProfile -File ./tests/CiQuality.Tests.ps1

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

`tests/Support/Assertions.ps1` contains the shared condition and expected-failure assertions used by the CI,
structured Sonar, platform, and diagnostic suites. Each script dot-sources it after initializing its own
assertion counter and supplies its own diagnostic prefix. This removes PR #1's duplicated assertion blocks
(`CiQuality.Tests.ps1` lines 19-35 and `SonarVerification.Tests.ps1` lines 22-38 in the analyzed revision).
Fixtures, environment restoration, module mocks, and test scenarios remain within their original suites.
Expected native exit codes still require an exact match; a missing failure or missing code cannot pass.
Diagnostic regressions run the helper in two independent child processes to verify isolated counts/prefixes,
caller-variable access, failed-assertion behavior, strict native-code checks, and information-only output.
The reported PR Quality Gate has passed; the duplication refactor targets zero duplication and requires a
new remote analysis to confirm its resulting repository-wide metrics. No duplication exclusions are added.

The three reported complex functions now delegate focused work: submission metadata parsing, task-context
verification and bounded polling; CI configuration, freshness, preparation and scanner arguments; test-result
path validation, test arguments and Microsoft coverage report validation. Helpers remain module-private.
The orchestration order, token lifetime, exact task/analysis correlation, blocking gate, coverage settings and
failure policies are retained. No new logging framework, global preference change, or diagnostic suppression
is introduced.

The following maps all sixteen PR #1 maintainability findings to their source corrections. Locations refer
to the original analyzed revision. Source corrections are locally validated; only a remote Sonar rerun can
confirm issue closure and recompute the analyzer's cognitive-complexity scores.

| Rule | Original file and line | Correction |
| --- | --- | --- |
| S3776 | `scripts/CiQuality.psm1:99` | `Complete-SonarAnalysis` delegates metadata, context checks and polling. |
| S3776 | `scripts/CiQuality.psm1:171` | `Invoke-CiQuality` delegates configuration, freshness, preparation and scanner arguments. |
| S3776 | `scripts/Quality.psm1:133` | `Invoke-QualityTests` delegates results, arguments and report validation. |
| S8677 | `scripts/CiQuality.psm1:25` | Scanner banner uses the information stream. |
| S8677 | `scripts/CiQuality.psm1:32` | Sanitized scanner log uses the information stream; the returned log stays on stream 1. |
| S8677 | `scripts/CiQuality.psm1:226` | CI success diagnostic uses the information stream. |
| S8677 | `scripts/Quality.psm1:69` | Native command banner uses the information stream. |
| S8677 | `scripts/Quality.psm1:94` | SDK compatibility diagnostic uses the information stream. |
| S8677 | `scripts/Quality.psm1:164` | Test artifact path diagnostic uses the information stream. |
| S8677 | `scripts/Quality.psm1:167` | Test failure explanation uses the information stream; the original error is rethrown. |
| S8677 | `scripts/Quality.psm1:181` | Coverage verification diagnostic uses the information stream. |
| S8677 | `tests/PlatformQuality.Tests.ps1:45` | Assertion progress uses the information stream. |
| S8677 | `tests/CiQuality.Tests.ps1:23` | Assertion progress uses the information stream. |
| S8677 | `tests/LocalQuality.Tests.ps1:43` | Fixture assertion progress uses the information stream. |
| S8677 | `tests/LocalQuality.Tests.ps1:72` | Consistency assertion progress uses the information stream. |
| S8677 | `tests/SonarVerification.Tests.ps1:26` | Assertion progress uses the information stream. |

Other top-level informational banners use the same convention to keep script diagnostics consistent.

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

The owner-reported remote result had 1,159 lines to cover: 45 production C# lines plus 1,114 PowerShell lines,
with 44 covered lines (about 3.8%). Microsoft coverage import was successful; the denominator included code
outside that collector's scope. The correction keeps PowerShell issue analysis and all infrastructure tests
while removing only those scripts' .NET coverage obligations.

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

A new remote analysis must verify the corrected coverage denominator, continued PowerShell issue analysis,
root-icon exclusion, and resulting Quality Gate. Local .NET coverage is not proof of the new server metrics.
No Quality Gate threshold, security permission, issue suppression, collector setting, or regression suite is changed.

Actual new-code and Main coverage conditions belong to the externally governed SonarQube Quality Gate.
The owner confirms configuration is complete; enforcement of the configured gate and new-code definition
must still be verified remotely. Do not copy another HM project's thresholds or create a temporary passing gate.
Future release eligibility requires the
successful Main gate for the exact source commit, irrespective of earlier PR success.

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

The inspected official APIs do not expose a typed, analysis-scoped sensor-import-success result. The measures
`component` and `search_history` endpoints do not accept `analysisId`; latest project/branch/PR values could
belong to another scan. They are therefore not used as proof for this analysis. The fallback follows the .NET
coverage sensor's import diagnostics and is kept separate from structured gate verification. Missing/changed
diagnostic wording or import warnings block until reviewed. No new coverage threshold is defined.

## External configuration status and maintenance

The public SonarQube Cloud component search confirmed the existing `hm-messaging` project at
[`holmesmojica-dev_hm-messaging-core`](https://sonarcloud.io/summary/new_code?id=holmesmojica-dev_hm-messaging-core)
in organization `holmesmojica-dev` on the default instance. The external key's `-core` suffix is retained;
it does not change the approved library/project/namespace identity. No credential or GitHub variable was
read or configured. Supply the confirmed identifiers through variables rather than hard-coded scanner arguments.
The owner confirms external SonarQube Cloud configuration is complete, and the repository secret and required
repository variables below are configured. Configuration completion is distinct from successful authenticated
execution: Microsoft coverage import and a passing PR Sonar gate are confirmed by the owner's remote reports.
The current duplication refactor still requires a fresh remote analysis and gate; full workflow status and Main
validation must be verified independently.
No secret value was retrieved or changed during this validation; no secret value is required locally.
No GitHub Environment or additional manual approval is required by the approved current model.
This phase does not create a Sonar project or modify remote repository settings. The following are ongoing
configuration responsibilities, not unfinished SonarQube setup tasks:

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
| `SONAR_ORGANIZATION` variable | `holmesmojica-dev` (confirmed by public component search). |
| `SONAR_PROJECT_KEY` variable | `holmesmojica-dev_hm-messaging-core` (confirmed existing project). |
| `SONAR_REGION` optional variable | Empty or `eu` for the default instance, `us` or `au` for the corresponding region. |
| `SONAR_TOKEN` repository secret | The owner-configured project analysis credential. Never commit or paste its value into a workflow. |

The workflow supplies PR number, source branch, and base branch from GitHub event metadata through environment
variables, rather than interpolating untrusted branch names into shell code. Main explicitly analyzes `main`.
Missing Sonar or PR configuration is a blocking failure, not a reason to skip mandatory analysis.

The PR #1 rerun must verify GitHub Dependency Review after the owner enabled Dependency Graph.
Its failure or unavailability blocks the aggregate. No Dependency Review setting is modified automatically.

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

The owner confirms this is a public repository and the owner is currently the only authorized developer with
write access. Repository Secrets and Repository Variables are explicitly approved for this model. Protected
environments and additional manual approvals are not required. This is an approved governance choice, not a
claim that repository-scoped credentials provide equivalent isolation to an independent approval boundary.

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
access. No remote settings were changed and no secret value was requested, read, or written by this adjustment.

## Required Status Checks and Main eligibility

Workflow name: **Quality**. Stable job names:

- **Analysis Context**
- **Dependency Review**
- **Build, Test and Analyze**
- **Quality Gate**

The intended required aggregate is **Quality Gate**, provided by GitHub Actions. It covers the applicable PR
dependency review and the scanner-enforced Sonar gate, and it also exists on Main. Required status-check
configuration remains pending until actual names and the providing GitHub App are verified through PR execution.
Configure the existing Main
ruleset only after confirming the actual check name and expected GitHub App from a real workflow run.
Do not require a guessed Sonar application check name. Optional additional required checks must be confirmed
in the same way. This phase does not modify protection or rulesets.

For Main eligibility, future Delivery must examine the successful **Quality Gate** job of the **Quality** workflow
triggered by `push` to `refs/heads/main` at the exact tagged source SHA. A PR check, submitted analysis,
infrastructure-test pass, missing result, cancelled run, or empty-suite result cannot establish eligibility.
There are no release artifacts or eligibility publication scripts in this phase.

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

Local checks can verify syntax, action pins, SDK/tool startup, orchestration, failure propagation, and report
configuration. External SonarQube configuration and repository secrets/variables are complete according to the
owner. The owner reports successful coverage import and a passing PR Sonar gate. The duplication refactor's
server metrics, continued PowerShell analysis, actual status names, and complete workflow status require remote
verification. Main analysis remains independently required.

## Official references and pending validation

- [GitHub repository secrets and workflow bindings](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets).
- [GitHub secure use reference](https://docs.github.com/en/actions/reference/security/secure-use).
- [SonarQube Cloud Web API authentication and regional instances](https://docs.sonarsource.com/sonarqube-cloud/appendices/web-api.md).
- [Scanner metadata and native gate-wait properties](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/analysis-parameters/parameters-not-settable-in-ui.md).
- [Sonar .NET scanner behavior](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/scanners/sonarscanner-for-dotnet/using.md).
- [Sonar PR source-checkout prerequisites](https://docs.sonarsource.com/sonarqube-cloud/analyzing-source-code/pull-request-analysis.md).
- [Live API definitions](https://sonarcloud.io/api/webservices/list) for `api/ce/task`, `api/qualitygates/project_status`, and the measures endpoints.

Pending remote verification on the corrected PR #1 rerun: confirm the existing repository credential
bindings, execute CI and authenticated PR analysis, and verify the actual status-check names before configuring
required checks. Verify metadata/CE/gate correlation, real production coverage import,
token permissions, and full scanner-integrated compiler/analyzer enforcement. An empty functional suite
continues to block at exit 8. Applicable regression contracts and controlled responses/property
probes remain infrastructure checks, not remote results; obsolete environment-protection fixtures are removed.
Main analysis and its independent Quality Gate must be verified after merge; a PR result cannot substitute for it.
