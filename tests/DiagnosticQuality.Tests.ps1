#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../scripts/Quality.psm1') -Force
$root = Get-QualityRepositoryRoot
$parent = Join-Path $root 'artifacts/diagnostic-quality-tests'
$fixture = Join-Path $parent ([guid]::NewGuid().ToString('N'))
$comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
$assertions = 0

function Assert-Check {
    param([bool]$Condition, [string]$Label)
    if (-not $Condition) { throw "Diagnostic regression failed: $Label" }
    $script:assertions++
    Write-Information -MessageData "PASS: $Label." -InformationAction Continue
}

try {
    New-Item -ItemType Directory -Path $fixture -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $root 'global.json') -Destination $fixture
    $information = Join-Path $fixture 'native-information.log'
    $values = @(Invoke-QualityCommand pwsh @('-NoProfile', '-Command', '[Console]::Out.Write("native result")') 6> $information)
    Assert-Check ($values.Count -eq 1 -and $values[0] -ceq 'native result' -and
        [IO.File]::ReadAllText($information).Contains('==> pwsh')) 'Native success output stays on stream 1 while the command banner uses stream 6'

    $captured = @(Invoke-CapturedCommand pwsh @('-NoProfile', '-Command',
        '[Console]::Out.Write("Unicode é" + [char]0 + "text"); [Console]::Error.Write("native stderr"); exit 37') $fixture)
    Assert-Check ($captured.Count -eq 1 -and $captured[0].ExitCode -eq 37 -and
        $captured[0].Text -ceq "Unicode é$([char]0)text" -and $captured[0].ErrorText -ceq 'native stderr') `
        'Native capture preserves its structured return, UTF-8/NUL stdout, stderr, and exit code 37'
    $failure = $null
    try { Invoke-QualityCommand pwsh @('-NoProfile', '-Command', 'exit 37') 6> $information }
    catch { $failure = $_ }
    Assert-Check ($null -ne $failure -and $failure.Exception.Data['ExitCode'] -eq 37 -and
        [IO.File]::ReadAllText($information).Contains('==> pwsh')) 'Native failures retain their exit code after informational diagnostics'

    $child = Join-Path $fixture 'visible-information.ps1'
    $childCode = @'
param([string]$ModulePath, [string]$Root, [string]$Version)
$ErrorActionPreference = 'Stop'
$InformationPreference = 'SilentlyContinue'
Import-Module $ModulePath -Force
& (Get-Module Quality) {
    param($Version)
    $script:FixtureVersion = $Version
    function script:Invoke-CapturedCommand { param($Command, $Arguments, $WorkingDirectory) return @{ ExitCode=0; Text=$script:FixtureVersion } }
} $Version
$values = @(Assert-QualitySdk $Root)
if ($values.Count -ne 0) { throw 'SDK diagnostics contaminated success output.' }
[Console]::Out.WriteLine('SDK_SUCCESS_VALUES=0')
'@
    [IO.File]::WriteAllText($child, $childCode + "`n", [Text.UTF8Encoding]::new($false))
    $version = (Get-Content -LiteralPath (Join-Path $root 'global.json') -Raw | ConvertFrom-Json).sdk.version
    $visible = Invoke-CapturedCommand pwsh @('-NoProfile', '-File', $child, (Join-Path $root 'scripts/Quality.psm1'), $fixture, $version) $fixture
    Assert-Check ($visible.ExitCode -eq 0 -and $visible.Text.Contains('SDK compatibility verified') -and
        $visible.Text.Contains('SDK_SUCCESS_VALUES=0')) 'Information diagnostics remain visible with the default silent information preference without success values'

    $module = Get-Module Quality
    & $module {
        param($Version)
        $script:FixtureVersion = $Version
        function script:Invoke-CapturedCommand { param($Command, $Arguments, $WorkingDirectory) return @{ ExitCode=0; Text=$script:FixtureVersion } }
    } $version
    $sdkValues = @(Assert-QualitySdk $fixture 6> $information)
    Assert-Check ($sdkValues.Count -eq 0 -and [IO.File]::ReadAllText($information).Contains('SDK compatibility verified')) 'SDK diagnostics can be redirected independently from the empty success stream'
    $results = @(& $module { param($Root) Get-QualityResultsDirectory $Root 'TestResults/stream-probe' } $fixture)
    Assert-Check ($results.Count -eq 1 -and $results[0] -is [string]) 'Results-directory resolution returns one path without diagnostics'
    $arguments = @(& $module { param($Root, $Results) Get-QualityTestArguments $Root $Results -CollectCoverage -ReportDiagnostics } $fixture $results[0])
    Assert-Check (@($arguments | Where-Object { $_ -isnot [string] }).Count -eq 0 -and
        $arguments[0] -ceq 'test' -and $arguments -contains '--coverage' -and $arguments -contains '--report-xunit-trx') `
        'Refactored test arguments contain only native argument strings and preserve coverage/TRX options'
    Write-Information -MessageData "Diagnostic quality checks passed: $assertions. SDK/scanner behavior is simulated; native process and stream checks are real." -InformationAction Continue
}
catch {
    [Console]::Error.WriteLine("Diagnostic quality checks failed: $($_.Exception.Message)")
    exit 1
}
finally {
    $resolved = [IO.Path]::GetFullPath($fixture)
    if (-not $resolved.StartsWith([IO.Path]::GetFullPath($parent) + [IO.Path]::DirectorySeparatorChar, $comparison)) {
        throw 'Refusing diagnostic fixture cleanup outside the intended artifacts directory.'
    }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
