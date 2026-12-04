#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('PullRequest', 'Main')][string]$Phase,
    [switch]$CheckConfiguration
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Quality.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'CiQuality.psm1') -Force

try {
    $root = Get-QualityRepositoryRoot
    Push-Location $root
    try {
        if ($CheckConfiguration) {
            Assert-SonarConfiguration
            Write-Information -InformationAction Continue -MessageData 'Configuration values are present only. Credential authorization, repository trust assumptions, remote analysis, and Quality Gate were not verified.'
        }
        else { Invoke-CiQuality -Root $root -Phase $Phase }
    }
    finally { Pop-Location }
    exit 0
}
catch { exit (Write-QualityFailure $_) }
