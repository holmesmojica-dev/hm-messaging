#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../scripts/Quality.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../scripts/CiQuality.psm1') -Force
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$parent = Join-Path $root 'artifacts/sonar-verification-tests'
$fixture = Join-Path $parent ([guid]::NewGuid().ToString('N'))
$module = Get-Module CiQuality
$assertions = 0
$original = @{}
foreach ($name in @('SONAR_ORGANIZATION','SONAR_PROJECT_KEY','SONAR_REGION')) {
    $original[$name] = [Environment]::GetEnvironmentVariable($name)
}
$token = 'controlled-verification-value'
$revision = 'a' * 40
$log = 'Coverage Report Statistics: 1 files, 1 main files, 1 main files with coverage'

function Assert-Check {
    param([bool]$Condition, [string]$Label)
    if (-not $Condition) { throw "Structured verification regression failed: $Label" }
    $script:assertions++
    Write-Information -InformationAction Continue -MessageData "PASS: $Label."
}

function Assert-Rejected {
    param([scriptblock]$Action, [string]$Label, [int]$ExitCode = 0)
    $caught = $false
    try { $null = & $Action *>&1 }
    catch {
        $caught = $true
        if ($ExitCode -ne 0 -and $_.Exception.Data['ExitCode'] -ne $ExitCode) { throw "${Label}: exit code was not preserved." }
    }
    Assert-Check $caught $Label
}

function Write-Metadata {
    param([string]$Text = "projectKey=fixture-project`nserverUrl=https://sonarcloud.io`nceTaskId=task-current`n")
    [IO.File]::WriteAllText((Join-Path $fixture 'artifacts/ci/sonar/report-task.txt'), $Text, [Text.UTF8Encoding]::new($false))
}

function New-TaskResponse {
    param([string]$Status = 'SUCCESS')
    return @{ task = @{
        id = 'task-current'; componentKey = 'fixture-project'; organization = 'fixture-organization'
        status = $Status; analysisId = 'analysis-current'; submittedAt = [DateTimeOffset]::UtcNow.ToString('o'); warnings = @()
    } }
}

function Set-Responses {
    param([object[]]$Responses)
    & $module {
        param($Items)
        $script:Responses = [Collections.Generic.Queue[object]]::new()
        foreach ($item in $Items) { $script:Responses.Enqueue($item) }
        $script:ApiPaths = [Collections.Generic.List[string]]::new()
    } $Responses
}

function Complete-Fixture {
    param([string]$ScannerLog = $log, [int]$Timeout = 120)
    Complete-SonarAnalysis -Root $fixture -Token $token -Log $ScannerLog -Revision $revision -TimeoutSeconds $Timeout
}

try {
    New-Item -ItemType Directory -Path (Join-Path $fixture 'artifacts/ci/sonar') -Force | Out-Null
    $env:SONAR_PROJECT_KEY = 'fixture-project'
    $env:SONAR_ORGANIZATION = 'fixture-organization'
    $env:SONAR_REGION = 'eu'
    $gate = @{ projectStatus = @{ status = 'OK'; conditions = @() } }
    Assert-Rejected { & $module { param($Token) Invoke-SonarWebApi 'https://untrusted.invalid' '/api/ce/task?id=task' $Token } $token } 'Verification refuses to send credentials to an untrusted host'
    & $module {
        function script:Invoke-RestMethod {
            param($Method, $Uri, $Headers, $TimeoutSec, $MaximumRedirection, $ErrorAction)
            throw "Controlled API rejection containing $($Headers.Authorization)"
        }
    }
    $requestError = ''
    try { & $module { param($Token) Invoke-SonarWebApi 'https://sonarcloud.io' '/api/ce/task?id=task' $Token } $token }
    catch { $requestError = $_.Exception.Message }
    Assert-Check ($requestError -and -not $requestError.Contains($token)) 'Unauthorized API errors do not expose authentication headers'
    # These are controlled API/metadata responses, not executed remote analyses or coverage reports.
    & $module {
        function script:Invoke-SonarWebApi {
            param($ServerUrl, $Path, $Token)
            $script:ApiPaths.Add($Path)
            if ($script:Responses.Count -eq 0) { throw 'No controlled API response is available.' }
            $response = $script:Responses.Dequeue()
            if ($response -is [Exception]) { throw $response }
            return $response
        }
    }
    Assert-Rejected { Complete-Fixture } 'Missing submission metadata blocks a nominal scanner success'
    Write-Metadata 'not-properties-metadata'
    Assert-Rejected { Complete-Fixture } 'Malformed submission metadata is rejected'
    Write-Metadata "projectKey=fixture-project`nserverUrl=https://sonarcloud.io`nceTaskId=one`nceTaskId=two`n"
    Assert-Rejected { Complete-Fixture } 'Duplicated submission fields are rejected'
    foreach ($bad in @(
        "projectKey=other-project`nserverUrl=https://sonarcloud.io`nceTaskId=task-current`n",
        "projectKey=fixture-project`nserverUrl=https://untrusted.invalid`nceTaskId=task-current`n",
        "projectKey=fixture-project`nserverUrl=https://sonarcloud.io`nceTaskId=invalid task`n"
    )) {
        Write-Metadata $bad
        Assert-Rejected { Complete-Fixture } 'Unexpected project, server, or task metadata is rejected before authenticated requests'
    }
    Write-Metadata
    Set-Responses @([Exception]::new('Controlled unauthorized API response.'))
    Assert-Rejected { Complete-Fixture } 'Unauthorized or unavailable structured verification is blocking'
    foreach ($field in @('id','componentKey','organization')) {
        $task = New-TaskResponse
        $task.task[$field] = 'different-analysis-context'
        Set-Responses @($task)
        Assert-Rejected { Complete-Fixture } "Compute Engine $field correlation is required"
    }
    foreach ($status in @('FAILED','CANCELED','UNKNOWN')) {
        Set-Responses @((New-TaskResponse $status))
        Assert-Rejected { Complete-Fixture } "Compute Engine status $status is blocking"
    }
    Set-Responses @(@{})
    Assert-Rejected { Complete-Fixture } 'Missing Compute Engine task data is blocking'
    $task = New-TaskResponse
    $task.task.Remove('status')
    Set-Responses @($task)
    Assert-Rejected { Complete-Fixture } 'Missing Compute Engine status is blocking'
    $task = New-TaskResponse
    $task.task.Remove('analysisId')
    Set-Responses @($task)
    Assert-Rejected { Complete-Fixture } 'Successful task without an analysis ID is rejected'
    $task = New-TaskResponse
    $task.task.submittedAt = [DateTimeOffset]::UtcNow.AddHours(-1).ToString('o')
    Set-Responses @($task, $gate)
    Assert-Rejected { Complete-Fixture } 'An earlier successful analysis cannot establish current-run verification'
    $task = New-TaskResponse
    $task.task.Remove('submittedAt')
    Set-Responses @($task)
    Assert-Rejected { Complete-Fixture } 'Missing task submission time prevents correlation'
    Set-Responses @((New-TaskResponse 'IN_PROGRESS'))
    Assert-Rejected { Complete-Fixture -Timeout 1 } 'Incomplete Compute Engine work times out with a blocking result'

    foreach ($status in @('ERROR','WARN','NONE')) {
        Set-Responses @((New-TaskResponse), @{ projectStatus = @{ status = $status } })
        Assert-Rejected { Complete-Fixture -ScannerLog ($log + "`nQUALITY GATE STATUS: PASSED") } "Structured gate status $status overrides passing log text"
    }
    Set-Responses @((New-TaskResponse), @{})
    Assert-Rejected { Complete-Fixture -ScannerLog ($log + "`nQUALITY GATE STATUS: PASSED") } 'Missing structured gate result cannot be replaced by a passing log'
    Set-Responses @((New-TaskResponse), $gate)
    Assert-Rejected { Complete-Fixture -ScannerLog 'Analysis was submitted' } 'Generation/submission without production import evidence is rejected'
    Set-Responses @((New-TaskResponse), $gate)
    Assert-Rejected { Complete-Fixture -ScannerLog ($log + "`nWARN Invalid coverage data") } 'Current scanner coverage warnings remain blocking'
    $task = New-TaskResponse
    $task.task.warnings = @('Controlled coverage import warning')
    Set-Responses @($task, $gate)
    Assert-Rejected { Complete-Fixture } 'Coverage warnings on the current Compute Engine task are blocking'
    Set-Responses @((New-TaskResponse 'PENDING'), (New-TaskResponse), $gate)
    $verificationValues = @(Complete-Fixture)
    Assert-Check ($verificationValues.Count -eq 1 -and $verificationValues[0] -is [pscustomobject]) 'Refactored submission, task, and timestamp helpers return one structured verification result'
    $verified = $verificationValues[0]
    Assert-Check ($verified.analysisId -eq 'analysis-current' -and $verified.ceTaskId -eq 'task-current') 'Pending work completes only for the exact submitted task and resulting analysis'
    $paths = & $module { $script:ApiPaths.ToArray() }
    Assert-Check ($paths[-1] -ceq '/api/qualitygates/project_status?analysisId=analysis-current') 'Quality Gate request is scoped to the returned analysis ID, never latest project status'
    $record = Get-Content -LiteralPath (Join-Path $fixture 'artifacts/ci/sonar/verification.json') -Raw | ConvertFrom-Json
    Assert-Check ($record.declaredSourceRevision -eq $revision -and $record.qualityGateStatus -eq 'OK') 'Structured verification record separates declared revision from API-confirmed task and gate'
    Assert-Check (@($record.analysisScopedCoverageConditions).Count -eq 0) 'Absent analysis-scoped coverage conditions are recorded without inventing percentages'

    # Execute only MSBuild property targets: no production build, compiler, scanner installation, or network.
    $props = [Security.SecurityElement]::Escape((Join-Path $root 'Directory.Build.props'))
    $targets = [Security.SecurityElement]::Escape((Join-Path $root 'Directory.Build.targets'))
    $probe = Join-Path $fixture 'WarningPolicy.proj'
    $override = '<Target Name="OverrideRoslynCodeAnalysisProperties"><PropertyGroup><TreatWarningsAsErrors>false</TreatWarningsAsErrors><WarningsAsErrors></WarningsAsErrors></PropertyGroup></Target>'
    foreach ($order in @('before','after')) {
        $imports = if ($order -eq 'before') { "<Import Project=`"$targets`" />$override" } else { "$override<Import Project=`"$targets`" />" }
        $project = "<Project><Import Project=`"$props`" />$imports<Target Name=`"CoreCompile`" /><Target Name=`"Probe`" DependsOnTargets=`"OverrideRoslynCodeAnalysisProperties;HmAssertCompilerWarningPolicy`" /></Project>"
        [IO.File]::WriteAllText($probe,$project,[Text.UTF8Encoding]::new($false))
        $result = Invoke-CapturedCommand dotnet @('msbuild',$probe,'-nologo','-target:Probe','-p:TreatWarningsAsErrors=true','-getProperty:TreatWarningsAsErrors,WarningsNotAsErrors') $fixture
        if ($result.ExitCode -ne 0) { throw "Controlled warning policy target failed: $($result.ErrorText)" }
        $properties = ($result.Text | ConvertFrom-Json).Properties
        Assert-Check ($properties.TreatWarningsAsErrors -eq 'true' -and $properties.WarningsNotAsErrors.Contains('NU1901')) "Execution-time warning policy survives a simulated Sonar override with $order import order"
    }
    $disabled = Invoke-CapturedCommand dotnet @('msbuild',$probe,'-nologo','-target:CoreCompile','-p:TreatWarningsAsErrors=false') $fixture
    Assert-Check ($disabled.ExitCode -ne 0 -and $disabled.Text.Contains('HM compiler and analyzer warnings must remain errors')) 'CoreCompile refuses a disabled warning policy'

    $quality = Get-Module Quality
    & $quality {
        $script:InvalidCoverage = '<not-coverage />'
        function script:Invoke-QualityCommand {
            param($Command, [string[]]$Arguments)
            $directory = $Arguments[[Array]::IndexOf($Arguments, '--results-directory') + 1]
            New-Item -ItemType Directory -Path $directory -Force | Out-Null
            [IO.File]::WriteAllText((Join-Path $directory 'invalid.xml'), $script:InvalidCoverage)
        }
    }
    Assert-Rejected { Invoke-QualityTests -Root $fixture -CollectCoverage -ResultsDirectory 'TestResults/wrong-format' } 'Invalid coverage XML format is rejected after a controlled runner success'
    & $quality { $script:InvalidCoverage = '<malformed' }
    Assert-Rejected { Invoke-QualityTests -Root $fixture -CollectCoverage -ResultsDirectory 'TestResults/malformed' } 'Malformed coverage XML is rejected'
    & $module {
        function script:Invoke-CapturedCommand {
            param($Command, $Arguments, $WorkingDirectory)
            [pscustomobject]@{ Text = 'Controlled failed analysis submission.'; ErrorText = ''; ExitCode = 54 }
        }
    }
    Assert-Rejected { Invoke-SonarScanner -Root $fixture -Step end -Token $token } 'Failed native analysis submission preserves exit code 54' 54
    Write-Information -InformationAction Continue -MessageData "Structured Sonar checks passed: $assertions. All metadata/API responses were simulated; no remote analysis or meaningful coverage was performed."
}
catch {
    [Console]::Error.WriteLine("Structured verification checks failed: $($_.Exception.Message)")
    exit 1
}
finally {
    foreach ($name in $original.Keys) { [Environment]::SetEnvironmentVariable($name, $original[$name]) }
    $resolved = [IO.Path]::GetFullPath($fixture)
    if (-not $resolved.StartsWith([IO.Path]::GetFullPath($parent) + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Refusing structured fixture cleanup outside the intended artifacts directory.'
    }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
