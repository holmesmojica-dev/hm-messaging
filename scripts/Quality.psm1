#requires -Version 7.2
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-CapturedCommand {
    param(
        [Parameter(Mandatory)][string]$Command,
        [string[]]$Arguments = @(),
        [Parameter(Mandatory)][string]$WorkingDirectory,
        [byte[]]$InputBytes,
        [switch]$ClearGitEnvironment
    )

    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $Command
    $start.WorkingDirectory = $WorkingDirectory
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.RedirectStandardInput = $true
    if ($ClearGitEnvironment) {
        foreach ($key in @($start.Environment.Keys)) {
            if ($key.StartsWith('GIT_', [StringComparison]::OrdinalIgnoreCase)) {
                $null = $start.Environment.Remove($key)
            }
        }
    }
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $start
    $output = [IO.MemoryStream]::new()
    try {
        if (-not $process.Start()) { throw "Unable to start '$Command'." }
        $outputTask = $process.StandardOutput.BaseStream.CopyToAsync($output)
        $errorTask = $process.StandardError.ReadToEndAsync()
        if ($null -ne $InputBytes) { $process.StandardInput.BaseStream.Write($InputBytes) }
        $process.StandardInput.Close()
        $process.WaitForExit()
        $null = $outputTask.GetAwaiter().GetResult()
        [pscustomobject]@{
            ExitCode = $process.ExitCode
            Bytes = $output.ToArray()
            Text = [Text.Encoding]::UTF8.GetString($output.ToArray())
            ErrorText = $errorTask.GetAwaiter().GetResult()
        }
    }
    finally {
        $output.Dispose()
        $process.Dispose()
    }
}

function Get-QualityRepositoryRoot {
    $root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    $result = Invoke-CapturedCommand git @('-C', $root, 'rev-parse', '--show-toplevel') $root
    if ($result.ExitCode -ne 0 -or -not [string]::Equals([IO.Path]::GetFullPath($result.Text.Trim()), $root, $comparison)) {
        throw 'Quality scripts must reside in the scripts directory of the repository being validated.'
    }
    return $root
}

function Invoke-QualityCommand {
    param([Parameter(Mandatory)][string]$Command, [string[]]$Arguments = @())

    if (-not (Get-Command $Command -ErrorAction SilentlyContinue)) {
        throw "Required command '$Command' was not found on PATH. See README development prerequisites."
    }
    Write-Information -InformationAction Continue -MessageData "==> $Command $($Arguments -join ' ')"
    & $Command @Arguments
    $commandExitCode = $LASTEXITCODE
    if ($commandExitCode -ne 0) {
        $failure = [Exception]::new("Validation command '$Command' failed with exit code $commandExitCode.")
        $failure.Data['ExitCode'] = $commandExitCode
        throw $failure
    }
}

function Assert-QualitySdk {
    param([Parameter(Mandatory)][string]$Root)

    $selection = Get-Content -LiteralPath (Join-Path $Root 'global.json') -Raw | ConvertFrom-Json
    $result = Invoke-CapturedCommand dotnet @('--version') $Root
    if ($result.ExitCode -ne 0) { throw 'The SDK selected by global.json is unavailable. Install the documented .NET 10 SDK.' }
    $versionText = $result.Text.Trim()
    if ($versionText -notmatch '^\d+\.\d+\.\d+$') { throw "Expected a stable SDK; selected '$versionText'." }
    $selected = [version]$versionText
    $minimum = [version]$selection.sdk.version
    if ($selected.Major -ne $minimum.Major -or $selected.Minor -ne $minimum.Minor -or
        [math]::Floor($selected.Build / 100) -ne [math]::Floor($minimum.Build / 100) -or
        $selected -lt $minimum) {
        throw "SDK $selected does not satisfy the approved $minimum latestPatch policy."
    }
    Write-Information -InformationAction Continue -MessageData "SDK compatibility verified: $versionText."
}

function Invoke-DependencyValidation {
    # Restore runs the configured direct/transitive audit. Force evaluation avoids a no-op restore.
    Invoke-QualityCommand dotnet @('restore', 'Hm.Messaging.slnx', '--force-evaluate')
}

function Invoke-QualityPreparation {
    param([Parameter(Mandatory)][string]$Root, [switch]$Staged)

    Assert-QualitySdk $Root
    $sourceCheck = Join-Path $Root 'scripts/check-source.ps1'
    if ($Staged) { Invoke-QualityCommand pwsh @('-NoProfile', '-File', $sourceCheck, '-Staged') }
    Invoke-QualityCommand pwsh @('-NoProfile', '-File', $sourceCheck)
    Invoke-DependencyValidation
    Invoke-QualityCommand dotnet @('format', 'Hm.Messaging.slnx', '--no-restore', '--verify-no-changes')
}

function Invoke-QualityBuild {
    param([switch]$ForSonar)

    $arguments = @('build', 'Hm.Messaging.slnx', '--configuration', 'Release', '--no-restore')
    if ($ForSonar) {
        # One fresh compilation supplies scanner inputs. Directory.Build.targets also restores the
        # warning policy after Sonar's execution-time override; a global property alone is insufficient.
        $arguments += @('--no-incremental', '--disable-build-servers', '-p:TreatWarningsAsErrors=true')
    }
    Invoke-QualityCommand dotnet $arguments
}

function Invoke-QualityInfrastructureTests {
    param([Parameter(Mandatory)][string]$Root)

    foreach ($test in @('LocalQuality.Tests.ps1', 'PlatformQuality.Tests.ps1', 'DiagnosticQuality.Tests.ps1', 'CiQuality.Tests.ps1')) {
        Invoke-QualityCommand pwsh @('-NoProfile', '-File', (Join-Path $Root "tests/$test"))
    }
}

function Get-QualityResultsDirectory {
    param([string]$Root, [string]$ResultsDirectory, [switch]$CollectCoverage)

    if ([string]::IsNullOrWhiteSpace($ResultsDirectory)) {
        $category = if ($CollectCoverage) { 'coverage' } else { 'tests' }
        return Join-Path $Root "TestResults/$category/$([guid]::NewGuid().ToString('N'))"
    }
    $requested = [IO.Path]::GetFullPath((Join-Path $Root $ResultsDirectory))
    $allowed = [IO.Path]::GetFullPath((Join-Path $Root 'TestResults')) + [IO.Path]::DirectorySeparatorChar
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    if (-not $requested.StartsWith($allowed, $comparison)) {
        throw 'Explicit test results must be within the repository TestResults directory.'
    }
    if ((Test-Path -LiteralPath $requested) -and @(Get-ChildItem -LiteralPath $requested -Force).Count -gt 0) {
        throw "Test result directory '$ResultsDirectory' is not empty. Move or remove old results explicitly before retrying."
    }
    return $requested
}

function Get-QualityTestArguments {
    param([string]$Root, [string]$Results, [switch]$CollectCoverage, [switch]$ReportDiagnostics)

    $arguments = @(
        'test', '--solution', 'Hm.Messaging.slnx', '--configuration', 'Release',
        '--no-build', '--no-restore', '--minimum-expected-tests', '1',
        '--results-directory', $Results, '--no-progress', '--no-ansi'
    )
    if ($CollectCoverage) {
        $arguments += @('--coverage', '--coverage-output-format', 'xml',
            '--coverage-settings', (Join-Path $Root 'scripts/code-coverage.settings.xml'))
    }
    if ($ReportDiagnostics) { $arguments += '--report-xunit-trx' }
    return $arguments
}

function Assert-MicrosoftCoverageReports {
    param([string]$Results)

    $reports = @(Get-ChildItem -LiteralPath $Results -Filter '*.xml' -File -Recurse)
    if ($reports.Count -eq 0) { throw "Coverage collection produced no XML reports in '$Results'." }
    foreach ($report in $reports) {
        $xml = [xml]::new()
        $xml.XmlResolver = $null
        $xml.Load($report.FullName)
        if ($xml.DocumentElement.LocalName -ne 'results' -or $null -eq $xml.SelectSingleNode('//module')) {
            throw "Coverage report '$($report.Name)' does not contain Microsoft coverage module data."
        }
    }
    Write-Information -InformationAction Continue -MessageData "Microsoft coverage XML reports verified: $($reports.Count). No coverage threshold is waived."
}

function Invoke-QualityTests {
    param([Parameter(Mandatory)][string]$Root, [switch]$CollectCoverage, [string]$ResultsDirectory)

    $results = Get-QualityResultsDirectory $Root $ResultsDirectory -CollectCoverage:$CollectCoverage
    $testArguments = @(Get-QualityTestArguments $Root $results -CollectCoverage:$CollectCoverage `
        -ReportDiagnostics:(-not [string]::IsNullOrWhiteSpace($ResultsDirectory)))
    Write-Information -InformationAction Continue -MessageData "Test artifacts: $results"
    try { Invoke-QualityCommand dotnet $testArguments }
    catch {
        Write-Information -InformationAction Continue -MessageData 'Test validation did not pass. An empty suite is blocking; no functional test or coverage success is claimed.'
        throw
    }
    if ($CollectCoverage) { Assert-MicrosoftCoverageReports $results }
}

function Write-QualityFailure {
    param([Parameter(Mandatory)]$Failure)

    [Console]::Error.WriteLine("Validation failed: $($Failure.Exception.Message)")
    $exitCode = $Failure.Exception.Data['ExitCode']
    if ($null -eq $exitCode -or [int]$exitCode -eq 0) { return 1 }
    return [int]$exitCode
}

Export-ModuleMember -Function Invoke-CapturedCommand, Get-QualityRepositoryRoot, Invoke-QualityCommand,
    Assert-QualitySdk, Invoke-DependencyValidation, Invoke-QualityPreparation, Invoke-QualityBuild,
    Invoke-QualityInfrastructureTests, Invoke-QualityTests, Write-QualityFailure
