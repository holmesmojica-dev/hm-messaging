#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Quality.psm1') -Force

try {
    $root = Get-QualityRepositoryRoot
    Push-Location $root
    try {
        Assert-QualitySdk $root
        Invoke-DependencyValidation
    }
    finally { Pop-Location }
    exit 0
}
catch { exit (Write-QualityFailure $_) }
