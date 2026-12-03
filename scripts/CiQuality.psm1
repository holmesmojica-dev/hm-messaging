#requires -Version 7.2
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Quality.psm1')

function Assert-SonarConfiguration {
    foreach ($name in @('SONAR_ORGANIZATION', 'SONAR_PROJECT_KEY', 'SONAR_TOKEN')) {
        if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
            throw "Missing $name. Configure the approved repository secret and variables; see docs/ci-quality.md."
        }
    }
    if ($env:SONAR_REGION -and $env:SONAR_REGION -notin @('eu', 'us', 'au')) {
        throw 'SONAR_REGION must be empty, eu, us, or au.'
    }
}

function Invoke-SonarScanner {
    param(
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][ValidateSet('begin', 'end')][string]$Step,
        [Parameter(Mandatory)][string]$Token,
        [string[]]$Arguments = @()
    )

    Write-Host "==> SonarScanner $Step (authentication argument redacted)"
    $directory = Join-Path $Root 'artifacts/ci/sonar'
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $scannerArguments = @('tool', 'run', 'dotnet-sonarscanner', '--', $Step) + $Arguments + "/d:sonar.token=$Token"
    try { $result = Invoke-CapturedCommand dotnet $scannerArguments $Root }
    catch { throw 'SonarScanner process could not be executed. Check the pinned tool installation; authentication arguments are not logged.' }
    $log = ($result.Text + $result.ErrorText).Replace($Token, '***')
    Write-Host $log
    if ($Step -eq 'end') {
        [IO.File]::WriteAllText((Join-Path $directory 'end.log'), $log, [Text.UTF8Encoding]::new($false))
    }
    if ($result.ExitCode -ne 0) {
        $failure = [Exception]::new("SonarScanner $Step failed with exit code $($result.ExitCode).")
        $failure.Data['ExitCode'] = $result.ExitCode
        throw $failure
    }
    return $log
}

function Assert-SonarAnalysisResult {
    param([Parameter(Mandatory)]$QualityGate, [Parameter(Mandatory)][string]$Log)

    $status = Get-SonarField (Get-SonarField $QualityGate 'projectStatus') 'status'
    if ($status -cne 'OK') {
        throw 'SonarQube did not affirmatively verify a passing Quality Gate. Analysis is blocking.'
    }
    $imports = [regex]::Matches($Log,
        'Coverage Report Statistics:\s*\d+ files,\s*\d+ main files,\s*(?<Count>\d+) main files with coverage')
    if (@($imports | Where-Object { [int]$_.Groups['Count'].Value -gt 0 }).Count -eq 0) {
        throw 'SonarQube did not confirm coverage import for production files. Missing or changed import diagnostics are blocking.'
    }
    if ($Log -match '(?im)^.*\bWARN(?:ING)?\b.*coverage.*$') {
        throw 'SonarQube reported a coverage import warning. Inspect the sanitized scanner log before retrying.'
    }
}

function Get-SonarField {
    param($Value, [string]$Name)
    if ($null -eq $Value) { return $null }
    if ($Value -is [Collections.IDictionary]) { return $Value[$Name] }
    $property = $Value.PSObject.Properties[$Name]
    if ($null -ne $property) { return $property.Value }
    return $null
}

function Get-SonarServerUrl {
    switch ($env:SONAR_REGION) {
        'us' { return 'https://sonarqube.us' }
        'au' { return 'https://sonarqube.au' }
        default { return 'https://sonarcloud.io' }
    }
}

function Invoke-SonarWebApi {
    param([string]$ServerUrl, [string]$Path, [string]$Token)
    if ($ServerUrl -cne (Get-SonarServerUrl) -or $Path -notmatch '^/api/(ce/task\?|qualitygates/project_status\?)') {
        throw 'Refusing a Sonar API request outside the configured official instance and verification endpoints.'
    }
    try {
        Invoke-RestMethod -Method Get -Uri ($ServerUrl + $Path) -Headers @{ Authorization = "Bearer $Token" } `
            -TimeoutSec 30 -MaximumRedirection 0 -ErrorAction Stop
    }
    catch { throw 'Sonar structured verification request failed or was unauthorized. No mandatory result could be established.' }
}

function Get-CiSourceRevision {
    param([string]$Root)
    $revision = Invoke-CapturedCommand git @('rev-parse', 'HEAD') $Root
    if ($revision.ExitCode -ne 0 -or $revision.Text.Trim() -notmatch '^(?:[a-f0-9]{40}|[a-f0-9]{64})$') {
        throw 'Unable to establish the exact source revision for Sonar analysis.'
    }
    return $revision.Text.Trim()
}

function Complete-SonarAnalysis {
    param(
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][string]$Token,
        [Parameter(Mandatory)][string]$Log,
        [Parameter(Mandatory)][string]$Revision,
        [DateTimeOffset]$NotBefore = [DateTimeOffset]::UtcNow,
        [ValidateRange(1, 600)][int]$TimeoutSeconds = 120
    )

    $metadataPath = Join-Path $Root 'artifacts/ci/sonar/report-task.txt'
    if (-not (Test-Path -LiteralPath $metadataPath -PathType Leaf)) { throw 'Analysis submission metadata is missing; scanner exit zero is insufficient.' }
    $metadata = @{}
    foreach ($line in [IO.File]::ReadAllLines($metadataPath)) {
        if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith('#')) { continue }
        $pair = $line.Split('=', 2)
        if ($pair.Count -ne 2 -or $metadata.ContainsKey($pair[0])) { throw 'Invalid or duplicated scanner submission metadata.' }
        $metadata[$pair[0]] = $pair[1]
    }
    $server = Get-SonarServerUrl
    if ($metadata['projectKey'] -cne $env:SONAR_PROJECT_KEY -or $metadata['serverUrl'] -cne $server -or
        $metadata['ceTaskId'] -notmatch '^[A-Za-z0-9_-]+$') {
        throw 'Scanner metadata does not identify the configured project, instance, and a valid Compute Engine task.'
    }
    $taskId = $metadata['ceTaskId']
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    do {
        $response = Invoke-SonarWebApi $server ("/api/ce/task?id=$([Uri]::EscapeDataString($taskId))&additionalFields=warnings") $Token
        $task = Get-SonarField $response 'task'
        if ((Get-SonarField $task 'id') -cne $taskId -or
            (Get-SonarField $task 'componentKey') -cne $env:SONAR_PROJECT_KEY -or
            (Get-SonarField $task 'organization') -cne $env:SONAR_ORGANIZATION) {
            throw 'Compute Engine response is missing or belongs to a different task, project, or organization.'
        }
        $submitted = [DateTimeOffset]::MinValue
        if (-not [DateTimeOffset]::TryParse([string](Get-SonarField $task 'submittedAt'),
            [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::None, [ref]$submitted) -or
            $submitted -lt $NotBefore.AddSeconds(-30) -or $submitted -gt [DateTimeOffset]::UtcNow.AddSeconds(30)) {
            throw 'Compute Engine submission is missing a valid current-run timestamp; an earlier successful analysis is insufficient.'
        }
        $status = Get-SonarField $task 'status'
        if ($status -ceq 'SUCCESS') { break }
        if ($status -cnotin @('PENDING', 'IN_PROGRESS')) { throw 'Compute Engine task failed, was cancelled, or returned an unknown result.' }
        if ([DateTime]::UtcNow -ge $deadline) { throw 'Compute Engine task completion timed out.' }
        Start-Sleep -Seconds 2
    } while ([DateTime]::UtcNow -lt $deadline)
    if ($status -cne 'SUCCESS') { throw 'Compute Engine task completion timed out.' }
    $analysisId = Get-SonarField $task 'analysisId'
    if ($analysisId -notmatch '^[A-Za-z0-9_-]+$') { throw 'Successful Compute Engine task did not provide an analysis ID.' }
    $gate = Invoke-SonarWebApi $server ("/api/qualitygates/project_status?analysisId=$([Uri]::EscapeDataString($analysisId))") $Token
    Assert-SonarAnalysisResult -QualityGate $gate -Log $Log
    $coverageWarnings = @(Get-SonarField $task 'warnings' | Where-Object { "$_" -match 'coverage' })
    if ($coverageWarnings.Count) { throw 'The current Compute Engine task reported a coverage warning.' }
    $conditions = @(Get-SonarField (Get-SonarField $gate 'projectStatus') 'conditions')
    $coverageConditions = @($conditions | Where-Object { (Get-SonarField $_ 'metricKey') -in @('coverage', 'new_coverage') })
    $verification = [ordered]@{
        declaredSourceRevision = $Revision
        submissionWindowStart = $NotBefore.ToString('o')
        ceSubmittedAt = $submitted.ToString('o')
        projectKey = $env:SONAR_PROJECT_KEY
        ceTaskId = $taskId
        analysisId = $analysisId
        computeEngineStatus = $status
        qualityGateStatus = 'OK'
        analysisScopedCoverageConditions = $coverageConditions
        coverageImportEvidence = 'Current scanner sensor diagnostics; inspected APIs expose no analysis-scoped typed import-success result.'
    }
    [IO.File]::WriteAllText((Join-Path $Root 'artifacts/ci/sonar/verification.json'),
        (($verification | ConvertTo-Json -Depth 8) + "`n"), [Text.UTF8Encoding]::new($false))
    return [pscustomobject]$verification
}

function Invoke-CiQuality {
    param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][ValidateSet('PullRequest', 'Main')][string]$Phase)

    Assert-SonarConfiguration
    if ($Phase -eq 'PullRequest') {
        foreach ($name in @('PR_NUMBER', 'PR_BRANCH', 'PR_BASE')) {
            if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) { throw "Missing $name for PR analysis." }
        }
    }
    foreach ($path in @('TestResults/ci/coverage', 'artifacts/ci/sonar', '.sonarqube')) {
        $fullPath = Join-Path $Root $path
        if ((Test-Path -LiteralPath $fullPath) -and @(Get-ChildItem -LiteralPath $fullPath -Force).Count -gt 0) {
            throw "CI requires fresh '$path' output. Review and remove old generated state explicitly; no cleanup was performed."
        }
    }
    $analysisToken = $env:SONAR_TOKEN
    $env:SONAR_TOKEN = $null
    try {
        # Accidental-inheritance reduction only: reviewed executable code in this parent still has the token.
        $revision = Get-CiSourceRevision $Root
        if ($Phase -eq 'PullRequest') {
            Invoke-QualityPreparation $Root
        }
        else {
            Assert-QualitySdk $Root
            # Main restores only to supply fresh build/coverage inputs; audit belongs to the PR boundary.
            Invoke-QualityCommand dotnet @('restore', 'Hm.Messaging.slnx', '--force-evaluate', '-p:NuGetAudit=false')
        }
        Invoke-QualityCommand dotnet @('tool', 'restore', '--tool-manifest', '.config/dotnet-tools.json')
        $begin = @(
            "/k:$env:SONAR_PROJECT_KEY", "/o:$env:SONAR_ORGANIZATION",
            "/d:sonar.host.url=$(Get-SonarServerUrl)",
            '/d:sonar.qualitygate.wait=true', '/d:sonar.qualitygate.timeout=600',
            "/d:sonar.scm.revision=$revision",
            "/d:sonar.scanner.metadataFilePath=$(Join-Path $Root 'artifacts/ci/sonar/report-task.txt')",
            '/d:sonar.cs.vscoveragexml.reportsPaths=TestResults/ci/coverage/**/*.xml',
            '/d:sonar.exclusions=**/obj/**,**/bin/**,artifacts/**,TestResults/**,.sonarqube/**',
            '/d:sonar.coverage.exclusions=**/obj/**,**/bin/**'
        )
        if ($env:SONAR_REGION -in @('us', 'au')) { $begin += "/d:sonar.region=$env:SONAR_REGION" }
        if ($Phase -eq 'PullRequest') {
            $begin += @("/d:sonar.pullrequest.key=$env:PR_NUMBER", "/d:sonar.pullrequest.branch=$env:PR_BRANCH", "/d:sonar.pullrequest.base=$env:PR_BASE")
        }
        else { $begin += '/d:sonar.branch.name=main' }
        $null = Invoke-SonarScanner -Root $Root -Step begin -Token $analysisToken -Arguments $begin
        Invoke-QualityBuild -ForSonar
        if ($Phase -eq 'PullRequest') { Invoke-QualityInfrastructureTests $Root }
        Invoke-QualityTests -Root $Root -CollectCoverage -ResultsDirectory 'TestResults/ci/coverage'
        if (Test-Path -LiteralPath (Join-Path $Root 'artifacts/ci/sonar/report-task.txt')) {
            throw 'Submission metadata existed before scanner finalization; a previous task cannot establish this run.'
        }
        # No finally/end upload after a failed build or test: incomplete analysis cannot establish eligibility.
        $submissionStarted = [DateTimeOffset]::UtcNow
        $log = Invoke-SonarScanner -Root $Root -Step end -Token $analysisToken
        $null = Complete-SonarAnalysis -Root $Root -Token $analysisToken -Log $log -Revision $revision -NotBefore $submissionStarted
        Write-Host "CI $Phase quality passed, including coverage import and the SonarQube Quality Gate."
    }
    finally { $env:SONAR_TOKEN = $analysisToken }
}

Export-ModuleMember -Function Assert-SonarConfiguration, Invoke-SonarScanner, Assert-SonarAnalysisResult,
    Complete-SonarAnalysis, Invoke-CiQuality
