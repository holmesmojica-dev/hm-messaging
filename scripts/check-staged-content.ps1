#requires -Version 7.2
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Quality.psm1') -Force

try {
    $root = Get-QualityRepositoryRoot
    $problems = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
    $listing = Invoke-CapturedCommand git @('ls-files', '--stage', '-z') $root
    if ($listing.ExitCode -ne 0) { throw 'Unable to enumerate the Git index for staged-content consistency.' }
    $entries = $listing.Text.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
    $count = 0
    foreach ($entry in $entries) {
        if ($entry -notmatch '^(?<Mode>[0-7]{6}) (?<Hash>[0-9a-f]+) (?<Stage>[0-3])\t(?<Path>[\s\S]+)$') {
            throw 'Unable to interpret a Git index entry; consistency cannot be established.'
        }
        $path = $Matches.Path
        $mode = $Matches.Mode
        $hash = $Matches.Hash
        $stage = $Matches.Stage
        # The approved root logo is used only by packaging, outside commit-phase quality checks.
        # All other paths are relevant, including unknown types and text checked by check-source.ps1.
        if ($path -ceq 'icon.png') { continue }
        $count++
        if ($stage -ne '0') { $problems[$path] = 'unresolved index conflict'; continue }
        if ($mode -notin @('100644', '100755')) {
            $problems[$path] = 'unsupported index file type; consistency cannot be established'
            continue
        }
        $fullPath = Join-Path $root $path
        if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) {
            $problems[$path] = 'deleted or replaced in the working tree without staging the change'
            continue
        }
        if ((Get-Item -LiteralPath $fullPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            $problems[$path] = 'source link or reparse point; consistency cannot be established'
            continue
        }
        # No -w: compute the clean-filtered Git blob identity without writing objects or the index.
        # This also detects changes hidden from stat-based diff by assume-unchanged/skip-worktree flags.
        $actual = Invoke-CapturedCommand git @('hash-object', "--path=$path", '--', $path) $root
        if ($actual.ExitCode -ne 0) { throw "Unable to compare Git-normalized content for '$path'." }
        if ($actual.Text.Trim() -cne $hash) { $problems[$path] = 'working-tree content differs from the index (unstaged or partially staged)' }
    }

    # Detect Git-visible mode/type changes too. Disable automatic index refresh to remain read-only.
    $difference = Invoke-CapturedCommand git @(
        '-c', 'diff.autoRefreshIndex=false', 'diff', '--raw', '--no-abbrev', '--no-renames', '-z',
        '--no-ext-diff', '--no-textconv', '--ignore-submodules=none', '--'
    ) $root
    if ($difference.ExitCode -ne 0) { throw 'Unable to inspect unstaged Git differences.' }
    $changes = $difference.Text.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
    for ($i = 0; $i -lt $changes.Count; $i += 2) {
        if ($i + 1 -ge $changes.Count -or $changes[$i] -notmatch '^:(?<Old>[0-7]{6}) (?<New>[0-7]{6}) [0-9a-f]+ [0-9a-f]+ [A-Z][0-9]*$') {
            throw 'Unable to interpret an unstaged Git change; consistency cannot be established.'
        }
        $modeChanged = $Matches.Old -ne $Matches.New
        $path = $changes[$i + 1]
        # Content was compared above. Ignore stat-only changes, including canonicalized line endings.
        if ($modeChanged -and $path -cne 'icon.png' -and -not $problems.ContainsKey($path)) {
            $problems[$path] = 'unstaged mode or type change'
        }
    }
    $untracked = Invoke-CapturedCommand git @('ls-files', '--others', '--exclude-standard', '-z') $root
    if ($untracked.ExitCode -ne 0) { throw 'Unable to inspect untracked validation inputs.' }
    foreach ($path in $untracked.Text.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)) {
        if ($path -cne 'icon.png') { $problems[$path] = 'untracked validation input; stage the intended addition or rename' }
    }
    if ($problems.Count -gt 0) {
        $diagnostics = @($problems.Keys | Sort-Object -CaseSensitive | ForEach-Object { "${_}: $($problems[$_])" })
        throw ("Staged-content consistency failed:`n" + ($diagnostics -join "`n") +
            "`nReview these paths and explicitly stage their intended complete content, deletions, or renames before committing." +
            "`nKeep other edits separate yourself. For unstaged development checks, run scripts/validate.ps1 without -Staged." +
            "`nNo files or index entries were changed.")
    }
    Write-Information -InformationAction Continue -MessageData "Staged-content consistency verified: $count index inputs match the working tree; no relevant untracked inputs."
    exit 0
}
catch { exit (Write-QualityFailure $_) }
