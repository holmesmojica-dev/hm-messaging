#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../scripts/Quality.psm1') -Force
$root = Get-QualityRepositoryRoot
$parent = Join-Path $root 'artifacts/platform-quality-tests'
$fixture = Join-Path $parent ([guid]::NewGuid().ToString('N'))
$comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
$utf8 = [Text.UTF8Encoding]::new($false)
$assertions = 0

function Invoke-Fixture {
    param([string]$Command, [string[]]$Arguments, [byte[]]$InputBytes)
    Invoke-CapturedCommand $Command $Arguments $fixture $InputBytes -ClearGitEnvironment
}

function Invoke-Git {
    param([string[]]$Arguments, [byte[]]$InputBytes)
    $result = Invoke-Fixture git $Arguments $InputBytes
    if ($result.ExitCode -ne 0) { throw "Platform fixture Git failure: $($result.ErrorText)" }
    return $result
}

function Write-Text {
    param([string]$Path, [string]$Content)
    $fullPath = Join-Path $fixture $Path
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($fullPath)) -Force | Out-Null
    # Open existing hidden Windows files without replacing their attributes through Create mode.
    $stream = [IO.File]::OpenWrite($fullPath)
    try {
        $bytes = $utf8.GetBytes($Content)
        $stream.SetLength(0)
        $stream.Write($bytes, 0, $bytes.Length)
    }
    finally { $stream.Dispose() }
}

function Assert-Check {
    param([bool]$Condition, [string]$Label)
    if (-not $Condition) { throw "Platform regression failed: $Label" }
    $script:assertions++
    Write-Information -InformationAction Continue -MessageData "PASS: $Label."
}

function Assert-Rejected {
    param([scriptblock]$Action, [string]$Label)
    $rejected = $false
    try { $null = & $Action *>&1 } catch { $rejected = $true }
    Assert-Check $rejected $Label
}

function Get-SourceState {
    $gitDirectory = (Join-Path $fixture '.git') + [IO.Path]::DirectorySeparatorChar
    return (@(Get-ChildItem -LiteralPath $fixture -File -Force -Recurse | Where-Object {
        -not $_.FullName.StartsWith($gitDirectory, $comparison)
    } | Sort-Object FullName -CaseSensitive | ForEach-Object {
        "$($_.FullName):$($_.Attributes):$((Get-FileHash -LiteralPath $_.FullName).Hash)"
    }) -join "`n")
}

function Assert-Validation {
    param([string]$Script, [int]$ExpectedExit, [string]$Label, [string[]]$Arguments = @(), [string]$Diagnostic = '')
    $sourceBefore = Get-SourceState
    $index = Join-Path $fixture '.git/index'
    $indexBefore = (Get-FileHash -LiteralPath $index).Hash
    $result = Invoke-Fixture pwsh (@('-NoProfile', '-File', (Join-Path $fixture "scripts/$Script")) + $Arguments)
    Assert-Check ($result.ExitCode -eq $ExpectedExit -and
        [string]::Equals((Get-SourceState), $sourceBefore, [StringComparison]::Ordinal) -and
        (Get-FileHash -LiteralPath $index).Hash -ceq $indexBefore -and
        ([string]::IsNullOrEmpty($Diagnostic) -or $result.ErrorText.Contains($Diagnostic))) $Label
}

function Add-IndexBlob {
    param([string]$Path, [byte[]]$Bytes)
    $hash = (Invoke-Git @('hash-object', '-w', '--stdin') $Bytes).Text.Trim()
    $null = Invoke-Git @('update-index', '--add', '--cacheinfo', "100644,$hash,$Path")
}

try {
    New-Item -ItemType Directory -Path (Join-Path $fixture 'scripts') -Force | Out-Null
    foreach ($name in @('Quality.psm1', 'check-source.ps1', 'check-staged-content.ps1')) {
        Copy-Item -LiteralPath (Join-Path $root "scripts/$name") -Destination (Join-Path $fixture 'scripts')
    }
    $null = Invoke-Git @('init', '--quiet', '--template=')
    $null = Invoke-Git @('config', '--local', 'core.autocrlf', 'false')
    $null = Invoke-Git @('config', '--local', 'core.ignorecase', 'false')
    Write-Text '.gitattributes' "* text=auto eol=lf`n"
    Write-Text '.gitignore' "artifacts/`nTestResults/`n"
    Write-Text '.editorconfig' "root = true`n"
    Write-Text '.config/settings.json' "{}`n"
    Write-Text '.github/workflows/check.yml' "name: Fixture`n"
    Write-Text 'nested/.hidden.txt' "Hidden text.`n"
    Write-Text 'literal[1]-é.txt' "Literal path and UTF-8.`n"
    if ($IsWindows) {
        foreach ($path in @('.editorconfig', '.gitattributes', '.gitignore', 'nested/.hidden.txt', '.config', '.github')) {
            $fullPath = Join-Path $fixture $path
            [IO.File]::SetAttributes($fullPath, [IO.File]::GetAttributes($fullPath) -bor [IO.FileAttributes]::Hidden)
        }
    }
    $null = Invoke-Git @('add', '--all', '--', '.')
    Assert-Validation 'check-source.ps1' 0 'Hidden files, hidden directories, and literal Unicode paths pass working-tree hygiene without mutation'
    Assert-Validation 'check-source.ps1' 0 'Hidden staged inputs pass index hygiene without mutation' @('-Staged')
    Assert-Validation 'check-staged-content.ps1' 0 'Hidden indexed files pass staged consistency without mutation'
    Write-Text '.editorconfig' "root = true `n"
    Assert-Validation 'check-source.ps1' 1 'Invalid hidden root file remains blocking' @() '.editorconfig'
    Assert-Validation 'check-staged-content.ps1' 1 'Unstaged hidden file changes remain blocking' @() '.editorconfig'
    Write-Text '.editorconfig' "root = true`n"
    Write-Text 'nested/.hidden.txt' "Hidden text. `n"
    $null = Invoke-Git @('add', '--', 'nested/.hidden.txt')
    Assert-Validation 'check-source.ps1' 1 'Invalid hidden staged content remains blocking' @('-Staged') 'nested/.hidden.txt'
    Write-Text 'nested/.hidden.txt' "Hidden text.`n"
    $null = Invoke-Git @('add', '--', 'nested/.hidden.txt')

    # Index blobs allow exact Git-path identity to be tested even on case-insensitive Windows filesystems.
    Write-Text '.gitattributes' "* text=auto eol=lf`nCase.txt -text`ncase.txt text eol=lf`n"
    $null = Invoke-Git @('add', '--', '.gitattributes')
    Add-IndexBlob 'Case.txt' ([byte[]]@(255, 0, 128))
    Add-IndexBlob 'case.txt' ($utf8.GetBytes("Valid lowercase input.`n"))
    Assert-Validation 'check-source.ps1' 0 'Case-distinct Git paths retain separate binary and text attribute policies' @('-Staged')
    Add-IndexBlob 'case.txt' ($utf8.GetBytes("Invalid lowercase input. `n"))
    Assert-Validation 'check-source.ps1' 1 'Case-distinct invalid index input cannot be folded away' @('-Staged') 'case.txt'
    Add-IndexBlob 'case.txt' ($utf8.GetBytes("Valid lowercase input.`n"))
    Add-IndexBlob 'é.txt' ($utf8.GetBytes("Valid composed-name input.`n"))
    Add-IndexBlob "e$([char]0x0301).txt" ($utf8.GetBytes("Invalid decomposed-name input. `n"))
    Assert-Validation 'check-source.ps1' 1 'Unicode-distinct Git paths cannot be folded together by culture-sensitive sorting' @('-Staged') "e$([char]0x0301).txt"
    if (-not $IsWindows) {
        Write-Text 'Case.txt' "Ignored binary-policy content. `n"
        Write-Text 'case.txt' "Invalid lowercase input. `n"
        Assert-Validation 'check-source.ps1' 1 'Linux working-tree enumeration retains case-distinct filenames' @() 'case.txt'
    }

    $native = Invoke-Fixture pwsh @('-NoProfile', '-Command',
        '[Console]::Out.Write("Unicode é" + [char]0 + "text"); [Console]::Error.Write("Expected native error."); exit 37')
    Assert-Check ($native.ExitCode -eq 37 -and $native.Text -ceq "Unicode é$([char]0)text" -and
        $native.ErrorText -ceq 'Expected native error.' -and
        [Convert]::ToBase64String($native.Bytes) -ceq [Convert]::ToBase64String($utf8.GetBytes("Unicode é$([char]0)text"))) `
        'Native capture preserves UTF-8, NUL bytes, stderr, and exit code 37'

    $module = Get-Module Quality
    & $module {
        $script:Calls = 0
        function script:Invoke-QualityCommand { param($Command, $Arguments) $script:Calls++ }
    }
    Write-Text 'TestResults/stale/.marker' "Stale output.`n"
    if ($IsWindows) {
        $marker = Join-Path $fixture 'TestResults/stale/.marker'
        [IO.File]::SetAttributes($marker, [IO.File]::GetAttributes($marker) -bor [IO.FileAttributes]::Hidden)
    }
    Assert-Rejected { Invoke-QualityTests -Root $fixture -ResultsDirectory 'TestResults/stale' } 'Hidden-only stale results block before native execution'
    Assert-Check ((& $module { $script:Calls }) -eq 0) 'Stale-output failure remains fail-fast'
    if ($IsWindows) {
        Invoke-QualityTests -Root $fixture -ResultsDirectory 'testresults/case-probe'
        Assert-Check ((& $module { $script:Calls }) -eq 1) 'Windows result-path comparison preserves case-insensitive filesystem behavior'
    }
    else {
        Assert-Rejected { Invoke-QualityTests -Root $fixture -ResultsDirectory 'testresults/case-probe' } 'Linux result-path containment rejects differently cased sibling directories'
    }
    $revisionRoot = [IO.Path]::GetFullPath($root).ToUpperInvariant()
    & $module {
        param($DifferentCaseRoot)
        $script:DifferentCaseRoot = $DifferentCaseRoot
        function script:Invoke-CapturedCommand { param($Command, $Arguments, $WorkingDirectory) return @{ ExitCode = 0; Text = $script:DifferentCaseRoot } }
    } $revisionRoot
    if ($IsWindows) {
        Assert-Check ([string]::Equals((Get-QualityRepositoryRoot), $root, $comparison)) 'Windows repository-root comparison preserves case-insensitive behavior'
    }
    else {
        Assert-Rejected { Get-QualityRepositoryRoot } 'Linux repository-root comparison requires exact path casing'
    }
    Write-Information -InformationAction Continue -MessageData "Platform quality checks passed: $assertions on $([Runtime.InteropServices.RuntimeInformation]::OSDescription). No SDK, functional tests, or remote analysis were executed by these fixtures."
}
catch {
    [Console]::Error.WriteLine("Platform quality checks failed: $($_.Exception.Message)")
    exit 1
}
finally {
    $resolved = [IO.Path]::GetFullPath($fixture)
    if (-not $resolved.StartsWith([IO.Path]::GetFullPath($parent) + [IO.Path]::DirectorySeparatorChar, $comparison)) {
        throw 'Refusing platform fixture cleanup outside the intended artifacts directory.'
    }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
