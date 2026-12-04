#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../scripts/Quality.psm1') -Force

$root = Get-QualityRepositoryRoot
$fixtureParent = [IO.Path]::GetFullPath((Join-Path $root 'artifacts/quality-tests'))
$fixture = Join-Path $fixtureParent ([guid]::NewGuid().ToString('N'))
$utf8 = [Text.UTF8Encoding]::new($false)
$assertions = 0
$originalIndexVariable = $env:GIT_INDEX_FILE

function Invoke-FixtureProcess {
    param([string]$Command, [string[]]$Arguments)
    # Git exports repository/index variables to hooks. Never let a fixture inherit them.
    Invoke-CapturedCommand $Command $Arguments $fixture -ClearGitEnvironment
}

function Write-FixtureText {
    param([string]$Path, [string]$Content)
    [IO.File]::WriteAllText((Join-Path $fixture $Path), $Content, $utf8)
}

function Invoke-FixtureGit {
    param([string[]]$Arguments)
    $result = Invoke-FixtureProcess git $Arguments
    if ($result.ExitCode -ne 0) { throw "Fixture git command failed: $($result.ErrorText)" }
    return $result
}

function Assert-FixtureCheck {
    param([int]$ExpectedExit, [string]$Label, [switch]$Staged)
    $arguments = @('-NoProfile', '-File', (Join-Path $fixture 'scripts/check-source.ps1'))
    if ($Staged) { $arguments += '-Staged' }
    $result = Invoke-FixtureProcess pwsh $arguments
    if ($result.ExitCode -ne $ExpectedExit) {
        throw "${Label}: expected $ExpectedExit, received $($result.ExitCode). $($result.ErrorText)"
    }
    $script:assertions++
    Write-Information -InformationAction Continue -MessageData "PASS: $Label (exit $ExpectedExit)."
}

function Get-FixtureSourceState {
    $gitDirectory = Join-Path $fixture '.git'
    $files = Get-ChildItem -LiteralPath $fixture -File -Recurse -Force | Where-Object {
        -not $_.FullName.StartsWith($gitDirectory + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)
    }
    return (@($files | Sort-Object FullName -CaseSensitive | ForEach-Object {
        "$($_.FullName):$((Get-FileHash -LiteralPath $_.FullName).Hash)"
    }) -join "`n")
}

function Assert-FixtureConsistency {
    param([int]$ExpectedExit, [string]$Label, [string[]]$AffectedPaths = @())
    $sourceBefore = Get-FixtureSourceState
    $indexBefore = (Get-FileHash -LiteralPath (Join-Path $fixture '.git/index')).Hash
    $result = Invoke-FixtureProcess pwsh @('-NoProfile', '-File', (Join-Path $fixture 'scripts/check-staged-content.ps1'))
    if ($result.ExitCode -ne $ExpectedExit) {
        throw "${Label}: expected $ExpectedExit, received $($result.ExitCode). $($result.ErrorText)"
    }
    foreach ($path in $AffectedPaths) {
        if (-not $result.ErrorText.Contains($path)) { throw "${Label}: diagnostic did not identify '$path'." }
    }
    if ((Get-FixtureSourceState) -cne $sourceBefore -or
        (Get-FileHash -LiteralPath (Join-Path $fixture '.git/index')).Hash -cne $indexBefore) {
        throw "${Label}: validation changed source bytes or the Git index."
    }
    $script:assertions++
    Write-Information -InformationAction Continue -MessageData "PASS: $Label (exit $ExpectedExit; source and index unchanged)."
}

try {
    New-Item -ItemType Directory -Path (Join-Path $fixture 'scripts') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $fixture 'hooks') | Out-Null
    $sentinelIndex = Join-Path $fixture 'parent-index-must-not-exist'
    $env:GIT_INDEX_FILE = $sentinelIndex
    foreach ($name in @('Quality.psm1', 'check-source.ps1', 'check-staged-content.ps1', 'install-hooks.ps1', 'validate.ps1')) {
        Copy-Item -LiteralPath (Join-Path $root "scripts/$name") -Destination (Join-Path $fixture 'scripts')
    }
    Copy-Item -LiteralPath (Join-Path $root 'hooks/pre-commit') -Destination (Join-Path $fixture 'hooks')
    Copy-Item -LiteralPath (Join-Path $root 'global.json') -Destination $fixture
    $null = Invoke-FixtureGit @('init', '--quiet', '--template=')
    $null = Invoke-FixtureGit @('config', '--local', 'core.autocrlf', 'false')
    Write-FixtureText '.gitattributes' "* text=auto eol=lf`nbinary.txt -text`nwindows.txt text eol=crlf`n"
    Write-FixtureText '.gitignore' "generated/`n"
    Write-FixtureText 'sample.txt' "Valid source text.`n"
    Write-FixtureText 'with space-é.txt' "Unicode filename.`n"
    Write-FixtureText 'windows.txt' "CRLF worktree policy.`r`n"
    [IO.File]::WriteAllBytes((Join-Path $fixture 'binary.txt'), [byte[]]@(255, 0, 128))
    New-Item -ItemType Directory -Path (Join-Path $fixture 'generated') | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $fixture 'generated/ignored.txt'), [byte[]]@(255))
    Assert-FixtureCheck 0 'Valid UTF-8, Unicode paths, binary and ignored files, per-file CRLF'

    foreach ($scenario in @(
        @{ Name = 'UTF-8 BOM'; Bytes = [byte[]]@(239, 187, 191, 65, 10) },
        @{ Name = 'Invalid UTF-8'; Bytes = [byte[]]@(195, 40, 10) },
        @{ Name = 'Unexpected CRLF'; Bytes = $utf8.GetBytes("Invalid ending.`r`n") },
        @{ Name = 'Trailing whitespace'; Bytes = $utf8.GetBytes("Whitespace. `n") },
        @{ Name = 'Missing final newline'; Bytes = $utf8.GetBytes('Missing newline.') }
    )) {
        $probe = Join-Path $fixture 'invalid.txt'
        [IO.File]::WriteAllBytes($probe, $scenario.Bytes)
        $before = (Get-FileHash -LiteralPath $probe).Hash
        Assert-FixtureCheck 1 $scenario.Name
        if ((Get-FileHash -LiteralPath $probe).Hash -ne $before) { throw 'Source validation modified the failing file.' }
        Remove-Item -LiteralPath $probe
    }

    $null = Invoke-FixtureGit @('add', '--', '.gitattributes', '.gitignore', 'sample.txt', 'windows.txt')
    $index = Join-Path $fixture '.git/index'
    $indexBefore = (Get-FileHash -LiteralPath $index).Hash
    Assert-FixtureCheck 0 'Normalized LF index with CRLF worktree policy' -Staged
    Write-FixtureText 'sample.txt' "Unstaged whitespace. `n"
    Assert-FixtureCheck 1 'Invalid working tree with a valid index'
    Assert-FixtureCheck 0 'Staged validation reads the index, not the working tree' -Staged
    if ((Get-FileHash -LiteralPath $index).Hash -ne $indexBefore) { throw 'Staged validation modified the index.' }

    [IO.File]::WriteAllBytes((Join-Path $fixture 'sample.txt'), [byte[]]@(195, 40, 10))
    $null = Invoke-FixtureGit @('add', '--', 'sample.txt')
    Write-FixtureText 'sample.txt' "Valid source text.`n"
    $indexBefore = (Get-FileHash -LiteralPath $index).Hash
    Assert-FixtureCheck 1 'Invalid staged UTF-8 despite a valid working tree' -Staged
    Assert-FixtureCheck 0 'Working tree remains valid independently'
    if ((Get-FileHash -LiteralPath $index).Hash -ne $indexBefore) { throw 'Staged validation modified the index.' }

    New-Item -ItemType Directory -Path (Join-Path $fixture 'src'),(Join-Path $fixture 'tests') | Out-Null
    Write-FixtureText '.gitignore' "generated/`n**/bin/`n**/obj/`nTestResults/`n"
    Write-FixtureText 'src/First.cs' "// Staged source input.`n"
    Write-FixtureText 'src/Other.cs' "// Another source input.`n"
    Write-FixtureText 'Directory.Build.props' "<Project />`n"
    Write-FixtureText 'tests/testconfig.json' "{}`n"
    $null = Invoke-FixtureGit @('add', '--all', '--', '.')
    Assert-FixtureConsistency 0 'Staged inputs match the working tree, including Git-normalized CRLF'

    Write-FixtureText 'src/First.cs' "// Partially staged content.`n"
    Assert-FixtureConsistency 1 'Partially staged source is blocked' @('src/First.cs')
    $sourceBefore = Get-FixtureSourceState
    $indexBefore = (Get-FileHash -LiteralPath $index).Hash
    $commitCheck = Invoke-FixtureProcess pwsh @('-NoProfile', '-File', (Join-Path $fixture 'scripts/validate.ps1'), '-Staged')
    if ($commitCheck.ExitCode -ne 1 -or -not $commitCheck.ErrorText.Contains('src/First.cs') -or
        $commitCheck.Text -match 'SDK compatibility|dotnet restore|dotnet format|dotnet build|dotnet test') {
        throw 'Commit validation did not reject partial staging before subsequent validations.'
    }
    if ((Get-FixtureSourceState) -cne $sourceBefore -or (Get-FileHash -LiteralPath $index).Hash -cne $indexBefore) {
        throw 'Commit consistency failure modified the fixture source or index.'
    }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Commit consistency failure stops the pipeline before SDK/restore/format/build/tests (exit 1).'
    $null = Invoke-FixtureGit @('add', '--', 'src/First.cs')

    Write-FixtureText 'src/Other.cs' "// Unstaged change to a different file.`n"
    Assert-FixtureConsistency 1 'Unstaged modification to another indexed source is blocked' @('src/Other.cs')
    $null = Invoke-FixtureGit @('add', '--', 'src/Other.cs')
    Remove-Item -LiteralPath (Join-Path $fixture 'src/Other.cs')
    Assert-FixtureConsistency 1 'Unstaged source deletion is blocked' @('src/Other.cs')
    Write-FixtureText 'src/Other.cs' "// Unstaged change to a different file.`n"

    Write-FixtureText 'src/Untracked.cs' "// Untracked compiler input.`n"
    Assert-FixtureConsistency 1 'Untracked compilable source is blocked' @('src/Untracked.cs')
    $null = Invoke-FixtureGit @('add', '--', 'src/Untracked.cs')
    Assert-FixtureConsistency 0 'Fully staged source addition passes'
    Remove-Item -LiteralPath (Join-Path $fixture 'src/Untracked.cs')
    $null = Invoke-FixtureGit @('add', '--update', '--', 'src/Untracked.cs')
    Assert-FixtureConsistency 0 'Fully staged source deletion passes'

    $null = Invoke-FixtureGit @('mv', '--', 'src/Other.cs', 'src/Renamed.cs')
    Assert-FixtureConsistency 0 'Fully staged source rename passes'
    Move-Item -LiteralPath (Join-Path $fixture 'src/Renamed.cs') -Destination (Join-Path $fixture 'src/UnstagedRename.cs')
    Assert-FixtureConsistency 1 'Unstaged rename identifies both paths' @('src/Renamed.cs', 'src/UnstagedRename.cs')
    $null = Invoke-FixtureGit @('add', '--all', '--', 'src')

    Write-FixtureText 'Directory.Build.props' "<Project><!-- Unstaged build change. --></Project>`n"
    Assert-FixtureConsistency 1 'Unstaged build configuration is blocked' @('Directory.Build.props')
    $null = Invoke-FixtureGit @('add', '--', 'Directory.Build.props')
    Write-FixtureText 'tests/testconfig.json' ('{"unstaged": true}' + "`n")
    Assert-FixtureConsistency 1 'Unstaged test configuration is blocked' @('tests/testconfig.json')
    $null = Invoke-FixtureGit @('add', '--', 'tests/testconfig.json')
    $qualityPath = Join-Path $fixture 'scripts/check-source.ps1'
    $qualityBytes = [IO.File]::ReadAllBytes($qualityPath)
    [IO.File]::AppendAllText($qualityPath,"# Unstaged quality change.`n",$utf8)
    Assert-FixtureConsistency 1 'Unstaged quality script is blocked' @('scripts/check-source.ps1')
    [IO.File]::WriteAllBytes($qualityPath,$qualityBytes)
    Write-FixtureText 'Unclassified.input' "Unknown validation input.`n"
    Assert-FixtureConsistency 1 'Unknown untracked inputs fail closed' @('Unclassified.input')
    Remove-Item -LiteralPath (Join-Path $fixture 'Unclassified.input')

    New-Item -ItemType Directory -Path (Join-Path $fixture 'src/bin'),(Join-Path $fixture 'src/obj'),(Join-Path $fixture 'TestResults') | Out-Null
    foreach ($path in @('src/bin/generated.txt','src/obj/generated.txt','TestResults/report.txt')) {
        [IO.File]::WriteAllBytes((Join-Path $fixture $path),[byte[]]@(255))
    }
    Assert-FixtureConsistency 0 'Ignored build and test artifacts do not block consistency'
    Copy-Item -LiteralPath (Join-Path $root 'icon.png') -Destination (Join-Path $fixture 'icon.png')
    Assert-FixtureConsistency 0 'Unrelated approved package-only logo does not block consistency'

    $null = Invoke-FixtureGit @('update-index', '--assume-unchanged', '--', 'src/First.cs')
    Write-FixtureText 'src/First.cs' "// Changed despite assume-unchanged.`n"
    Assert-FixtureConsistency 1 'Git stat optimization cannot hide inconsistent source' @('src/First.cs')
    $null = Invoke-FixtureGit @('update-index', '--no-assume-unchanged', '--', 'src/First.cs')
    Assert-FixtureCheck 0 'Working-tree hygiene accepts valid unstaged development changes'
    Write-FixtureText 'working-tree-probe.txt' "Explicit hygiene failure. `n"
    $development = Invoke-FixtureProcess pwsh @('-NoProfile', '-File', (Join-Path $fixture 'scripts/validate.ps1'))
    if ($development.ExitCode -ne 1 -or -not $development.ErrorText.Contains('working-tree-probe.txt') -or
        $development.ErrorText.Contains('Staged-content consistency') -or -not $development.Text.Contains('SDK compatibility verified')) {
        throw 'Standalone working-tree validation was blocked by the commit-only consistency policy.'
    }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Standalone validation accepts unstaged edits and reaches its normal hygiene check.'
    Remove-Item -LiteralPath (Join-Path $fixture 'working-tree-probe.txt')
    $null = Invoke-FixtureGit @('add', '--', 'src/First.cs')

    $installer = @('-NoProfile', '-File', (Join-Path $fixture 'scripts/install-hooks.ps1'))
    $null = Invoke-FixtureGit @('config', '--local', 'quality.fixture', 'preserve-me')
    $configPath = Join-Path $fixture '.git/config'
    $configBefore = (Get-FileHash -LiteralPath $configPath).Hash
    $preview = Invoke-FixtureProcess pwsh ($installer + '-WhatIf')
    if ($preview.ExitCode -ne 0 -or (Get-FileHash -LiteralPath $configPath).Hash -ne $configBefore) {
        throw 'Hook installer preview failed or modified configuration.'
    }
    $installed = Invoke-FixtureProcess pwsh $installer
    $again = Invoke-FixtureProcess pwsh $installer
    $hookPath = Invoke-FixtureGit @('config', '--local', '--get', 'core.hooksPath')
    $preserved = Invoke-FixtureGit @('config', '--local', '--get', 'quality.fixture')
    if ($installed.ExitCode -ne 0 -or $again.ExitCode -ne 0 -or $hookPath.Text.Trim() -ne 'hooks' -or
        $preserved.Text.Trim() -ne 'preserve-me') { throw 'Hook installation was not idempotent or did not preserve unrelated configuration.' }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Hook preview, installation, idempotence, and preservation of unrelated Git settings.'

    $null = Invoke-FixtureGit @('config', '--local', 'core.hooksPath', 'existing-hooks')
    $configBefore = (Get-FileHash -LiteralPath $configPath).Hash
    $conflict = Invoke-FixtureProcess pwsh $installer
    if ($conflict.ExitCode -ne 1 -or (Get-FileHash -LiteralPath $configPath).Hash -ne $configBefore) {
        throw 'Hook installer did not preserve the conflicting hook setup.'
    }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Conflicting hook setup is rejected without changes (exit 1).'

    Write-FixtureText 'invalid.txt' "Fail before restore. `n"
    $baseline = Invoke-FixtureProcess pwsh @('-NoProfile', '-File', (Join-Path $fixture 'scripts/validate.ps1'))
    if ($baseline.ExitCode -ne 1 -or $baseline.Text.Contains('dotnet restore')) { throw 'Validation did not stop before restore on a source failure.' }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Local validation fails fast on source hygiene (exit 1).'

    $sdkPath = Join-Path $fixture 'global.json'
    $sdkOriginal = [IO.File]::ReadAllBytes($sdkPath)
    $sdkConfiguration = [IO.File]::ReadAllText($sdkPath) | ConvertFrom-Json
    $sdkConfiguration.sdk.version = '99.0.100'
    Write-FixtureText 'global.json' (($sdkConfiguration | ConvertTo-Json -Depth 5) + "`n")
    $sdkFailure = Invoke-FixtureProcess pwsh @('-NoProfile', '-File', (Join-Path $fixture 'scripts/validate.ps1'))
    [IO.File]::WriteAllBytes($sdkPath, $sdkOriginal)
    if ($sdkFailure.ExitCode -ne 1 -or $sdkFailure.Text.Contains('dotnet restore') -or
        -not $sdkFailure.ErrorText.Contains('SDK selected by global.json is unavailable')) {
        throw 'An unavailable SDK was not rejected before validation.'
    }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Unavailable SDK blocks validation before restore (exit 1).'

    $caught = $false
    Write-Information -InformationAction Continue -MessageData 'The next diagnostic is expected from a controlled native failure:'
    try { Invoke-QualityCommand pwsh @('-NoProfile', '-Command', 'exit 37') }
    catch {
        $caught = $true
        if ((Write-QualityFailure $_) -ne 37) { throw 'Native failure exit code was not preserved.' }
    }
    if (-not $caught) { throw 'A failed native command was silently accepted.' }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Native command failure preserves exit code 37.'
    if (Test-Path -LiteralPath $sentinelIndex) { throw 'A fixture inherited the parent Git index environment.' }
    $assertions++
    Write-Information -InformationAction Continue -MessageData 'PASS: Fixture commands isolate the Git environment inherited from hooks.'
    Write-Information -InformationAction Continue -MessageData "Local quality infrastructure checks passed: $assertions. These are not functional messaging tests or coverage."
}
catch {
    [Console]::Error.WriteLine("Infrastructure check failed: $($_.Exception.Message)")
    exit 1
}
finally {
    $env:GIT_INDEX_FILE = $originalIndexVariable
    $resolved = [IO.Path]::GetFullPath($fixture)
    if (-not $resolved.StartsWith($fixtureParent + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Refusing fixture cleanup outside the intended artifacts directory.'
    }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
