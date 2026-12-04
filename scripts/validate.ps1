#requires -Version 7.2
[CmdletBinding()]
param([switch]$CollectCoverage, [switch]$Staged)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Quality.psm1') -Force

try {
    $root = Get-QualityRepositoryRoot
    Push-Location $root
    try {
        if ($Staged) {
            Invoke-QualityCommand pwsh @('-NoProfile', '-File', (Join-Path $PSScriptRoot 'check-staged-content.ps1'))
        }
        Invoke-QualityPreparation -Root $root -Staged:$Staged
        Invoke-QualityBuild
        Invoke-QualityInfrastructureTests $root
        Invoke-QualityTests -Root $root -CollectCoverage:$CollectCoverage
    }
    finally { Pop-Location }
    Write-Information -InformationAction Continue -MessageData 'Local quality validation passed, including test execution.'
    exit 0
}
catch { exit (Write-QualityFailure $_) }
