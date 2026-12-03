#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../scripts/Quality.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../scripts/CiQuality.psm1') -Force
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$parent = Join-Path $root 'artifacts/ci-tests'
$fixture = Join-Path $parent ([guid]::NewGuid().ToString('N'))
$assertions = 0
$environmentNames = @('SONAR_ORGANIZATION','SONAR_PROJECT_KEY','SONAR_TOKEN','SONAR_REGION',
    'PR_NUMBER','PR_BRANCH','PR_BASE','EVENT_NAME','HEAD_REPOSITORY','ACTOR','PR_AUTHOR','EVENT_REF','GITHUB_REPOSITORY',
    'CONTEXT_RESULT','QUALITY_RESULT','DEPENDENCY_RESULT')
$original = @{}
foreach ($name in $environmentNames) { $original[$name] = [Environment]::GetEnvironmentVariable($name) }

function Assert-Check {
    param([bool]$Condition, [string]$Label)
    if (-not $Condition) { throw "CI regression failed: $Label" }
    $script:assertions++
    Write-Information -InformationAction Continue -MessageData "PASS: $Label."
}

function Assert-Rejected {
    param([scriptblock]$Action, [string]$Label, [int]$ExitCode = 0)
    $caught = $false
    try { $null = & $Action *>&1 }
    catch {
        $caught = $true
        if ($ExitCode -ne 0 -and $_.Exception.Data['ExitCode'] -ne $ExitCode) { throw "${Label}: native exit code was not preserved." }
    }
    Assert-Check $caught $Label
}

function Assert-AnalysisScope {
    param([string[]]$Arguments, [string]$Phase)

    $coverage = @($Arguments | Where-Object { $_.StartsWith('/d:sonar.coverage.exclusions=', [StringComparison]::Ordinal) })
    $analysis = @($Arguments | Where-Object { $_.StartsWith('/d:sonar.exclusions=', [StringComparison]::Ordinal) })
    Assert-Check ($coverage.Count -eq 1 -and $coverage[0] -ceq
        '/d:sonar.coverage.exclusions=**/obj/**,**/bin/**,scripts/**/*.ps1,scripts/**/*.psm1,tests/**/*.ps1') `
        "$Phase excludes only generated output and the scoped PowerShell files from coverage, retaining production C#"
    Assert-Check ($analysis.Count -eq 1 -and $analysis[0] -ceq
        '/d:sonar.exclusions=**/obj/**,**/bin/**,artifacts/**,TestResults/**,.sonarqube/**,icon.png') `
        "$Phase excludes only generated output and the root icon from analysis, retaining PowerShell analysis"
    Assert-Check ($Arguments -contains '/d:sonar.cs.vscoveragexml.reportsPaths=TestResults/ci/coverage/**/*.xml' -and
        $Arguments -contains '/d:sonar.qualitygate.wait=true' -and
        @($Arguments | Where-Object { $_ -match '^/d:sonar\.(?:inclusions|sources|tests)=|^/d:sonar\.scanner\.scanAll=false$' }).Count -eq 0) `
        "$Phase preserves Microsoft coverage import, mandatory gate waiting, and multi-language analysis scope"
}

try {
    New-Item -ItemType Directory -Path $fixture -Force | Out-Null
    foreach ($name in @('SONAR_ORGANIZATION','SONAR_PROJECT_KEY','SONAR_TOKEN','SONAR_REGION')) {
        [Environment]::SetEnvironmentVariable($name, $null)
    }
    Assert-Rejected { Assert-SonarConfiguration } 'Missing external Sonar configuration blocks analysis'
    $env:SONAR_ORGANIZATION = 'fixture-organization'
    $env:SONAR_PROJECT_KEY = 'fixture-project'
    $env:SONAR_TOKEN = 'fixture-authentication-value'
    foreach ($name in @('SONAR_ORGANIZATION','SONAR_PROJECT_KEY','SONAR_TOKEN')) {
        $configured = [Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name, $null)
        Assert-Rejected { Assert-SonarConfiguration } "Missing required repository configuration $name blocks analysis"
        [Environment]::SetEnvironmentVariable($name, $configured)
    }
    $env:SONAR_REGION = 'invalid'
    Assert-Rejected { Assert-SonarConfiguration } 'Unsupported Sonar region is rejected'
    foreach ($region in @('', 'eu', 'us', 'au')) {
        $env:SONAR_REGION = $region
        Assert-SonarConfiguration
        Assert-Check $true "Optional Sonar region '$region' is accepted"
    }
    $env:PR_NUMBER = $null
    Assert-Rejected { Invoke-CiQuality -Root $fixture -Phase PullRequest } 'Missing PR metadata fails before build or restore'

    # Controlled log strings test parsing only; no coverage reports or remote analysis are produced.
    $acceptedLog = 'Coverage Report Statistics: 1 files, 1 main files, 1 main files with coverage' + "`nQUALITY GATE STATUS: PASSED"
    $acceptedGate = @{ projectStatus = @{ status = 'OK'; conditions = @() } }
    Assert-SonarAnalysisResult -QualityGate $acceptedGate -Log $acceptedLog
    Assert-Check $true 'Affirmative gate and production coverage import diagnostics are recognized'
    Assert-Rejected { Assert-SonarAnalysisResult -QualityGate $acceptedGate -Log 'QUALITY GATE STATUS: PASSED' } 'Missing coverage import confirmation blocks analysis'
    Assert-Rejected { Assert-SonarAnalysisResult -QualityGate $acceptedGate -Log ($acceptedLog.Replace('1 main files with coverage','0 main files with coverage')) } 'Coverage with no imported production files blocks analysis'
    Assert-Rejected { Assert-SonarAnalysisResult -QualityGate @{ projectStatus = @{ status = 'ERROR' } } -Log $acceptedLog } 'A failed remote Quality Gate blocks analysis'
    Assert-Rejected { Assert-SonarAnalysisResult -QualityGate @{} -Log $acceptedLog } 'A missing or indeterminate gate blocks analysis'
    Assert-Rejected { Assert-SonarAnalysisResult -QualityGate $acceptedGate -Log ($acceptedLog + "`nWARN Invalid data found in the coverage report") } 'Coverage import warnings block analysis'

    $ciModule = Get-Module CiQuality
    & $ciModule {
        $script:ScannerExitCode = 47
        function script:Invoke-CapturedCommand {
            param($Command, $Arguments, $WorkingDirectory)
            $credential = ($Arguments | Where-Object { $_.StartsWith('/d:sonar.token=') }).Substring('/d:sonar.token='.Length)
            [pscustomobject]@{ Text = "Untrusted diagnostic $credential"; ErrorText = $credential; ExitCode = $script:ScannerExitCode }
        }
    }
    Assert-Rejected { Invoke-SonarScanner -Root $fixture -Step end -Token $env:SONAR_TOKEN } 'Scanner failure preserves its native exit code' 47
    $sanitized = [IO.File]::ReadAllText((Join-Path $fixture 'artifacts/ci/sonar/end.log'))
    Assert-Check (-not $sanitized.Contains($env:SONAR_TOKEN) -and $sanitized.Contains('***')) 'Scanner diagnostics redact authentication before persistence'
    & $ciModule { $script:ScannerExitCode = 0 }
    $scannerInformation = Join-Path $fixture 'scanner-information.log'
    $scannerValues = @(Invoke-SonarScanner -Root $fixture -Step end -Token $env:SONAR_TOKEN 6> $scannerInformation)
    Assert-Check ($scannerValues.Count -eq 1 -and $scannerValues[0] -is [string] -and
        $scannerValues[0] -ceq $sanitized) 'Scanner returns exactly one sanitized log without informational stream contamination'
    $informationText = [IO.File]::ReadAllText($scannerInformation)
    Assert-Check ($informationText.Contains('SonarScanner end') -and $informationText.Contains('***') -and
        -not $informationText.Contains($env:SONAR_TOKEN)) 'Scanner information stream is visible, separately redirectable, and credential-redacted'

    $qualityModule = Get-Module Quality
    & $qualityModule {
        $script:Commands = [Collections.Generic.List[object]]::new()
        function script:Invoke-QualityCommand {
            param($Command, [string[]]$Arguments)
            $script:Commands.Add(@($Command) + $Arguments)
        }
    }
    Invoke-QualityBuild -ForSonar
    $build = & $qualityModule { return ,$script:Commands[0] }
    Assert-Check ($build -contains '--no-incremental' -and $build -contains '-p:TreatWarningsAsErrors=true' -and $build -contains '--no-restore') 'Sonar uses one fresh build while preserving warning enforcement'
    & $qualityModule { $script:Commands.Clear() }
    Invoke-QualityBuild
    $build = & $qualityModule { return ,$script:Commands[0] }
    Assert-Check ($build -notcontains '--no-incremental' -and $build -notcontains '-p:TreatWarningsAsErrors=true') 'Default local build arguments remain unchanged'
    $stale = Join-Path $fixture 'TestResults/stale'
    New-Item -ItemType Directory -Path $stale -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $stale 'old.txt'), 'old diagnostic')
    Assert-Rejected { Invoke-QualityTests -Root $fixture -ResultsDirectory 'TestResults/stale' } 'A deterministic results directory cannot reuse stale artifacts'
    Assert-Rejected { Invoke-QualityTests -Root $fixture -ResultsDirectory '../outside-results' } 'Explicit results cannot escape TestResults'
    Invoke-QualityTests -Root $fixture -ResultsDirectory 'TestResults/fresh'
    $arguments = & $qualityModule { return ,$script:Commands[$script:Commands.Count - 1] }
    Assert-Check ($arguments -contains '--minimum-expected-tests' -and $arguments -contains '--report-xunit-trx') 'CI test execution retains the minimum-test policy and emits test diagnostics'
    Assert-Rejected { Invoke-QualityTests -Root $fixture -CollectCoverage -ResultsDirectory 'TestResults/missing-coverage' } 'A nominally successful runner without coverage output is rejected'

    $env:PR_NUMBER = '1'
    $env:PR_BRANCH = 'fixture-branch'
    $env:PR_BASE = 'main'
    & $ciModule {
        $script:Calls = [Collections.Generic.List[string]]::new()
        $script:BeginArguments = @()
        $script:FailurePoint = ''
        function script:Get-CiSourceRevision { param($Root) return ('a' * 40) }
        function script:Complete-SonarAnalysis { param($Root, $Token, $Log, $Revision) return @{ analysisId = 'controlled-analysis' } }
        function script:Invoke-QualityPreparation {
            param($Root)
            if ($env:SONAR_TOKEN) { throw 'Preparation inherited an analysis credential.' }
            $script:Calls.Add('prepare-pr')
        }
        function script:Assert-QualitySdk { param($Root) $script:Calls.Add('sdk') }
        function script:Invoke-QualityCommand {
            param($Command, [string[]]$Arguments)
            if ($env:SONAR_TOKEN) { throw 'Restore inherited an analysis credential.' }
            if ($Arguments[0] -eq 'restore') {
                if ($Arguments -notcontains '-p:NuGetAudit=false') { throw 'Main repeated the dependency audit.' }
                $script:Calls.Add('restore-main')
            }
            else { $script:Calls.Add('restore-tool') }
        }
        function script:Invoke-SonarScanner {
            param($Root, $Step, $Token, $Arguments)
            if ($Token -ne 'fixture-authentication-value' -or $env:SONAR_TOKEN) { throw 'Scanner authentication was not isolated.' }
            $script:Calls.Add("sonar-$Step")
            if ($Step -eq 'begin') { $script:BeginArguments = $Arguments }
            if ($script:FailurePoint -eq $Step) { throw 'Controlled scanner failure.' }
            return 'Coverage Report Statistics: 1 files, 1 main files, 1 main files with coverage' + "`nQUALITY GATE STATUS: PASSED"
        }
        function script:Invoke-QualityBuild {
            param([switch]$ForSonar)
            if ($env:SONAR_TOKEN) { throw 'Build inherited an analysis credential.' }
            if (-not $ForSonar) { throw 'CI omitted the scanner build policy.' }
            $script:Calls.Add('build')
        }
        function script:Invoke-QualityInfrastructureTests { param($Root) $script:Calls.Add('infrastructure') }
        function script:Invoke-QualityTests {
            param($Root, [switch]$CollectCoverage, $ResultsDirectory)
            if ($env:SONAR_TOKEN) { throw 'Tests inherited an analysis credential.' }
            if (-not $CollectCoverage -or $ResultsDirectory -ne 'TestResults/ci/coverage') { throw 'CI coverage configuration was weakened.' }
            $script:Calls.Add('coverage-tests')
            if ($script:FailurePoint -eq 'tests') {
                $failure = [Exception]::new('Controlled empty functional suite.')
                $failure.Data['ExitCode'] = 8
                throw $failure
            }
            if ($script:FailurePoint -eq 'stale-metadata') {
                $directory = Join-Path $Root 'artifacts/ci/sonar'
                New-Item -ItemType Directory -Path $directory -Force | Out-Null
                [IO.File]::WriteAllText((Join-Path $directory 'report-task.txt'), 'Controlled previous metadata.')
            }
        }
    }
    $orchestrationRoot = Join-Path $fixture 'orchestration'
    New-Item -ItemType Directory -Path $orchestrationRoot | Out-Null
    $prInformation = Join-Path $fixture 'pr-information.log'
    $ciValues = @(Invoke-CiQuality -Root $orchestrationRoot -Phase PullRequest 6> $prInformation)
    Assert-Check ($ciValues.Count -eq 0 -and [IO.File]::ReadAllText($prInformation).Contains('CI PullRequest quality passed')) 'PR success diagnostics remain visible on stream 6 without success output'
    $calls = & $ciModule { $script:Calls -join ',' }
    Assert-Check ($calls -eq 'prepare-pr,restore-tool,sonar-begin,build,infrastructure,coverage-tests,sonar-end') 'PR restores/formats before scanner begin, then builds/tests once before finalization'
    $begin = & $ciModule { return ,$script:BeginArguments }
    Assert-Check ($begin -contains '/d:sonar.pullrequest.key=1' -and $begin -contains '/d:sonar.qualitygate.wait=true') 'PR metadata and blocking remote gate are supplied'
    Assert-AnalysisScope $begin 'PullRequest'
    $prScope = @($begin | Where-Object { $_ -match '^/d:sonar\.(?:coverage\.exclusions|exclusions)=' })
    & $ciModule { $script:Calls.Clear() }
    $mainInformation = Join-Path $fixture 'main-information.log'
    $ciValues = @(Invoke-CiQuality -Root $orchestrationRoot -Phase Main 6> $mainInformation)
    Assert-Check ($ciValues.Count -eq 0 -and [IO.File]::ReadAllText($mainInformation).Contains('CI Main quality passed')) 'Main success diagnostics remain visible on stream 6 without success output'
    $calls = & $ciModule { $script:Calls -join ',' }
    Assert-Check ($calls -eq 'sdk,restore-main,restore-tool,sonar-begin,build,coverage-tests,sonar-end') 'Main independently generates coverage without repeating PR-only checks'
    $begin = & $ciModule { return ,$script:BeginArguments }
    Assert-Check ($begin -contains '/d:sonar.branch.name=main' -and $begin -notcontains '/d:sonar.pullrequest.key=1') 'Main analysis is distinct from PR analysis'
    Assert-AnalysisScope $begin 'Main'
    $mainScope = @($begin | Where-Object { $_ -match '^/d:sonar\.(?:coverage\.exclusions|exclusions)=' })
    Assert-Check (($prScope -join "`n") -ceq ($mainScope -join "`n")) 'PR and Main receive identical analysis and coverage exclusion settings'
    & $ciModule { $script:Calls.Clear(); $script:FailurePoint = 'tests' }
    Assert-Rejected { Invoke-CiQuality -Root $orchestrationRoot -Phase PullRequest } 'Empty functional tests remain blocking through CI orchestration' 8
    $calls = & $ciModule { $script:Calls.ToArray() }
    Assert-Check ($calls -notcontains 'sonar-end') 'No analysis is finalized after failed functional tests'
    Assert-Check ($env:SONAR_TOKEN -eq 'fixture-authentication-value') 'Credential environment is restored even when tests fail'
    & $ciModule { $script:Calls.Clear(); $script:FailurePoint = 'stale-metadata' }
    Assert-Rejected { Invoke-CiQuality -Root $orchestrationRoot -Phase PullRequest } 'Metadata created before scanner submission cannot be reused'
    $calls = & $ciModule { $script:Calls.ToArray() }
    Assert-Check ($calls -notcontains 'sonar-end') 'Preexisting submission metadata blocks scanner finalization'
    Remove-Item -LiteralPath (Join-Path $orchestrationRoot 'artifacts/ci/sonar/report-task.txt')
    & $ciModule { $script:Calls.Clear(); $script:FailurePoint = 'begin' }
    Assert-Rejected { Invoke-CiQuality -Root $orchestrationRoot -Phase Main } 'Scanner initialization failures stop CI'
    $calls = & $ciModule { $script:Calls.ToArray() }
    Assert-Check ($calls -notcontains 'build' -and $calls -notcontains 'coverage-tests') 'Compilation and tests do not continue after scanner initialization failure'

    $workflow = [IO.File]::ReadAllText((Join-Path $root '.github/workflows/quality.yml'))
    $pins = [regex]::Matches($workflow, '(?m)^\s+uses:\s+[^\s@]+@(?<Hash>[a-f0-9]{40})\s+# v[^\r\n]+$')
    Assert-Check ($pins.Count -eq [regex]::Matches($workflow, '(?m)^\s+uses:').Count -and $pins.Count -gt 0) 'Every external action is pinned to a full commit with a release annotation'
    Assert-Check ($workflow -notmatch 'pull_request_target|continue-on-error|paths-ignore:|id-token:|packages:' -and $workflow.Contains('persist-credentials: false')) 'Workflow omits unsafe triggers, bypasses, publication permissions and persisted checkout credentials'
    Assert-Check ($workflow -notmatch '(?m)^\s+environment:' -and $workflow -notmatch 'sonarqube-quality|/environments/' -and $workflow.Contains('contents: read')) 'Repository credential configuration has no GitHub Environment dependency and retains read-only permissions'
    $qualityStep = [regex]::Match($workflow, '(?s)- name: Run phase-specific quality.*?(?=\r?\n      - name: Preserve)').Value
    foreach ($binding in @(
        'SONAR_TOKEN: ${{ secrets.SONAR_TOKEN }}',
        'SONAR_ORGANIZATION: ${{ vars.SONAR_ORGANIZATION }}',
        'SONAR_PROJECT_KEY: ${{ vars.SONAR_PROJECT_KEY }}',
        'SONAR_REGION: ${{ vars.SONAR_REGION }}'
    )) {
        Assert-Check ($qualityStep.Contains($binding)) "Quality step uses the approved repository binding $binding"
    }
    Assert-Check ([regex]::Matches($workflow, 'secrets\.SONAR_TOKEN').Count -eq 1) 'The analysis secret is supplied only to the quality execution step'
    Assert-Check ($workflow.Contains('ref: ${{ github.event.pull_request.head.sha || github.sha }}')) 'Analysis checks out the immutable PR head or Main event SHA'
    $contextBody = [regex]::Match($workflow, '(?s)name: Require a trusted analysis context.*?run: \|\r?\n(?<Body>.*?)(?=\r?\n  dependency-review:)').Groups['Body'].Value
    $context = [scriptblock]::Create(($contextBody -replace '(?m)^          ', ''))
    $env:EVENT_NAME = 'pull_request'
    $env:GITHUB_REPOSITORY = 'fixture/repository'
    $env:HEAD_REPOSITORY = 'other/fork'
    $env:ACTOR = 'fixture-user'
    $env:PR_AUTHOR = 'fixture-user'
    $env:EVENT_REF = 'refs/pull/1/merge'
    Assert-Rejected { & $context } 'The workflow guard rejects fork-originated PRs'
    $env:HEAD_REPOSITORY = $env:GITHUB_REPOSITORY
    $env:ACTOR = 'dependabot[bot]'
    Assert-Rejected { & $context } 'The workflow guard rejects Dependabot'
    $env:ACTOR = 'fixture-user'
    $env:PR_AUTHOR = 'dependabot[bot]'
    Assert-Rejected { & $context } 'Dependabot-authored PRs remain blocked when the event actor is the owner'
    $env:PR_AUTHOR = $null
    Assert-Rejected { & $context } 'Missing PR author metadata does not establish an allowed context'
    $env:PR_AUTHOR = 'fixture-user'
    $env:HEAD_REPOSITORY = $null
    Assert-Rejected { & $context } 'Missing head repository metadata blocks analysis'
    $env:HEAD_REPOSITORY = $env:GITHUB_REPOSITORY
    & $context
    Assert-Check $true 'Same-repository PRs can proceed under the approved trusted-write-access model'
    foreach ($eventName in @('workflow_dispatch','schedule','')) {
        $env:EVENT_NAME = $eventName
        Assert-Rejected { & $context } "Unsupported event '$eventName' blocks analysis"
    }
    $env:EVENT_NAME = 'push'
    $env:EVENT_REF = 'refs/heads/feature'
    Assert-Rejected { & $context } 'A push outside Main cannot enter analysis'
    $env:EVENT_REF = 'refs/heads/main'
    & $context
    Assert-Check $true 'A Main push retains the approved analysis path'
    $env:EVENT_NAME = 'pull_request'
    $gateBody = [regex]::Match($workflow, '(?s)name: Require every applicable quality result.*?run: \|\r?\n(?<Body>.*)$').Groups['Body'].Value
    $gate = [scriptblock]::Create(($gateBody -replace '(?m)^          ', ''))
    $env:CONTEXT_RESULT = 'success'
    $env:QUALITY_RESULT = 'success'
    $env:DEPENDENCY_RESULT = 'success'
    $null = & $gate *>&1
    Assert-Check $true 'Required PR aggregate accepts only successful applicable checks'
    $env:DEPENDENCY_RESULT = 'skipped'
    Assert-Rejected { & $gate } 'Skipped PR dependency review fails the required aggregate'
    $env:EVENT_NAME = 'push'
    $null = & $gate *>&1
    Assert-Check $true 'Main aggregate requires quality while allowing the intentionally inapplicable PR review'
    foreach ($result in @('failure','cancelled','skipped','')) {
        $env:QUALITY_RESULT = $result
        Assert-Rejected { & $gate } "Unsuccessful or missing quality result '$result' fails the aggregate"
    }
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'SonarVerification.Tests.ps1')
    if ($LASTEXITCODE -ne 0) { throw "Structured Sonar verification regressions failed with exit code $LASTEXITCODE." }
    Write-Information -InformationAction Continue -MessageData "CI infrastructure checks passed: $assertions. Controlled command/log fixtures are not remote CI, functional tests, or coverage."
}
catch {
    [Console]::Error.WriteLine("CI infrastructure check failed: $($_.Exception.Message)")
    exit 1
}
finally {
    foreach ($name in $environmentNames) { [Environment]::SetEnvironmentVariable($name, $original[$name]) }
    $resolved = [IO.Path]::GetFullPath($fixture)
    if (-not $resolved.StartsWith([IO.Path]::GetFullPath($parent) + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Refusing CI fixture cleanup outside the intended artifacts directory.'
    }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
