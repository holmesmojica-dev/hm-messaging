#requires -Version 7.2
param([Parameter(Mandatory)][string]$AssertionFailurePrefix)

# Dot-source once after initializing $assertions in the calling regression script.
# Functions, the diagnostic prefix, and the counter remain in that script's scope.
# Fixtures, environment state, and module mocks remain the caller's responsibility.
function Assert-Check {
    param([bool]$Condition, [string]$Label)
    if (-not $Condition) { throw "${script:AssertionFailurePrefix}: $Label" }
    $script:assertions++
    Write-Information -InformationAction Continue -MessageData "PASS: $Label."
}

function Assert-Rejected {
    param([scriptblock]$Action, [string]$Label, [int]$ExitCode = 0)
    $caught = $false
    try { $null = & $Action *>&1 }
    catch {
        $caught = $true
        if ($ExitCode -ne 0 -and $_.Exception.Data['ExitCode'] -ne $ExitCode) {
            throw "${script:AssertionFailurePrefix}: ${Label}: expected native exit code $ExitCode was not preserved."
        }
    }
    Assert-Check $caught $Label
}
