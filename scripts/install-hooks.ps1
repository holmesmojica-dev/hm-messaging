#requires -Version 7.2
[CmdletBinding(SupportsShouldProcess)]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Quality.psm1') -Force

try {
    $root = Get-QualityRepositoryRoot
    $hook = Join-Path $root 'hooks/pre-commit'
    if (-not (Test-Path -LiteralPath $hook -PathType Leaf)) { throw 'Repository pre-commit hook is missing.' }
    $existing = Invoke-CapturedCommand git @('config', '--get-all', 'core.hooksPath') $root
    if ($existing.ExitCode -notin @(0, 1)) { throw 'Unable to inspect the current Git hooks path.' }
    if ($existing.ExitCode -eq 0 -and $existing.Text.Trim() -ne 'hooks') {
        throw 'An existing core.hooksPath is configured. Resolve that hook setup explicitly before installing; no settings were changed.'
    }
    if ($PSCmdlet.ShouldProcess($root, 'Set repository-local core.hooksPath=hooks')) {
        if (-not $IsWindows) { Invoke-QualityCommand chmod @('+x', $hook) }
        $configured = Invoke-CapturedCommand git @('config', '--local', 'core.hooksPath', 'hooks') $root
        if ($configured.ExitCode -ne 0) { throw 'Unable to configure repository-local core.hooksPath.' }
        Write-Information -InformationAction Continue -MessageData 'Pre-commit enabled: git config --local core.hooksPath hooks. Other Git settings were preserved.'
    }
    exit 0
}
catch { exit (Write-QualityFailure $_) }
