#requires -Version 7.2
[CmdletBinding()]
param([switch]$Staged)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Quality.psm1') -Force

try {
    $root = Get-QualityRepositoryRoot
    $arguments = if ($Staged) { @('ls-files', '--cached', '-z') } else {
        @('ls-files', '--cached', '--others', '--exclude-standard', '-z')
    }
    $listing = Invoke-CapturedCommand git $arguments $root
    if ($listing.ExitCode -ne 0) { throw 'Unable to enumerate Git source files.' }
    # Git paths are exact names: case and Unicode composition must not collapse distinct inputs.
    $paths = @([Collections.Generic.HashSet[string]]::new(
        [string[]]$listing.Text.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries), [StringComparer]::Ordinal))
    $attributeArguments = @('check-attr', '-z')
    if ($Staged) { $attributeArguments += '--cached' }
    $attributeArguments += @('--stdin', 'text', 'eol')
    $pathInput = [Text.Encoding]::UTF8.GetBytes(($paths -join [char]0) + [char]0)
    $attributes = Invoke-CapturedCommand git $attributeArguments $root $pathInput
    if ($attributes.ExitCode -ne 0) { throw 'Unable to read Git text and line-ending attributes.' }
    $attributeValues = $attributes.Text.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
    $policies = [Collections.Generic.Dictionary[string, hashtable]]::new([StringComparer]::Ordinal)
    for ($i = 0; $i -lt $attributeValues.Count; $i += 3) {
        $path = $attributeValues[$i]
        if (-not $policies.ContainsKey($path)) { $policies[$path] = @{} }
        $policies[$path][$attributeValues[$i + 1]] = $attributeValues[$i + 2]
    }
    $utf8 = [Text.UTF8Encoding]::new($false, $true)
    $problems = [Collections.Generic.List[string]]::new()
    $count = 0
    foreach ($path in $paths) {
        $extension = [IO.Path]::GetExtension($path).ToLowerInvariant()
        $supported = $extension -in @(
            '.cs', '.csproj', '.props', '.targets', '.sln', '.slnx', '.json', '.xml', '.config',
            '.ps1', '.psm1', '.psd1', '.md', '.txt', '.sh', '.yml', '.yaml', '.editorconfig',
            '.gitattributes', '.gitignore'
        ) -or $path -in @('.editorconfig', '.gitattributes', '.gitignore', 'LICENSE') -or $path -like 'hooks/*'
        $policy = $policies[$path]
        if ($policy['text'] -eq 'unset' -or -not $supported) { continue }
        if ($Staged) {
            # Read the index blob as raw bytes, independent of the working tree and autocrlf.
            $blob = Invoke-CapturedCommand git @('show', ":$path") $root
            if ($blob.ExitCode -ne 0) { throw "Unable to read staged content for '$path'; resolve index conflicts." }
            $bytes = $blob.Bytes
        }
        else {
            $fullPath = Join-Path $root $path
            if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) { continue }
            if ((Get-Item -LiteralPath $fullPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                $problems.Add("${path}: source symlinks are not supported by this validator.")
                continue
            }
            $bytes = [IO.File]::ReadAllBytes($fullPath)
        }
        $count++
        try { $content = $utf8.GetString($bytes) }
        catch { $problems.Add("${path}: invalid UTF-8; save as UTF-8 without BOM."); continue }
        if ($content.Length -gt 0 -and $content[0] -eq [char]0xFEFF) {
            $problems.Add("${path}: UTF-8 BOM detected; save without BOM.")
        }
        if ($content.Contains([char]0)) { $problems.Add("${path}: binary data found in a supported text file."); continue }
        # Git stores normalized LF text in the index even for eol=crlf worktree files.
        $ending = if (-not $Staged -and $policy['eol'] -eq 'crlf') { "`r`n" } else { "`n" }
        $invalidEndings = if ($ending -eq "`r`n") { $content -match '(?<!\r)\n|\r(?!\n)' } else { $content.Contains("`r") }
        if ($invalidEndings) { $problems.Add("${path}: line endings must be $($ending.Replace("`r", 'CR').Replace("`n", 'LF')).") }
        if ($content.Length -gt 0 -and -not $content.EndsWith($ending)) {
            $problems.Add("${path}: missing final newline.")
        }
        $lines = $content.Split("`n")
        for ($line = 0; $line -lt $lines.Count; $line++) {
            if ($lines[$line].TrimEnd([char]13) -match '[\t ]+$') {
                $problems.Add("${path}:$($line + 1): trailing whitespace; remove it explicitly.")
            }
        }
    }
    if ($problems.Count -gt 0) { throw ($problems -join [Environment]::NewLine) }
    $scope = if ($Staged) { 'Git index' } else { 'working tree' }
    Write-Information -InformationAction Continue -MessageData "Source hygiene verified: $count supported text files in the $scope. No files were changed."
    exit 0
}
catch { exit (Write-QualityFailure $_) }
