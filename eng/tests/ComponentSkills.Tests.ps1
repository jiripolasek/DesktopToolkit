#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$shared = Join-Path $root '.agents/skills'
$claude = Join-Path $root '.claude/skills'
$index = Get-Content -Raw -LiteralPath (Join-Path $root 'AGENTS.md')

function Get-ToolkitSkills([string]$Path) {
    Get-ChildItem -LiteralPath $Path -Filter 'toolkit-*' -Directory | Select-Object -ExpandProperty Name
}

$skills = @(Get-ToolkitSkills $shared)
$entries = @(Get-ToolkitSkills $claude)
if (!$skills.Count -or (Compare-Object $skills $entries -CaseSensitive)) {
    throw "Toolkit skill names differ. Shared [$skills], Claude Code [$entries]."
}
if ((Get-Content -LiteralPath (Join-Path $root 'CLAUDE.md')) -cnotcontains '@AGENTS.md') {
    throw 'Import @AGENTS.md from CLAUDE.md.'
}

foreach ($name in $skills) {
    $path = ".agents/skills/$name/SKILL.md"
    $source = (Get-Content -Raw -LiteralPath (Join-Path $root $path)).ReplaceLineEndings("`n")
    $entry = (Get-Content -Raw -LiteralPath (Join-Path $claude "$name/SKILL.md")).ReplaceLineEndings("`n")
    $header = [regex]::Match($source, '(?s)\A---\n(.+?)\n---\n')
    if (!$header.Success -or $header.Groups[1].Value -cnotmatch "(?m)^name: $([regex]::Escape($name))$" -or
        $header.Groups[1].Value -cnotmatch '(?m)^description: \S') {
        throw "Expected a matching name and description in $path."
    }
    if (!$entry.StartsWith($header.Value, [StringComparison]::Ordinal)) {
        throw "Sync the frontmatter in .claude/skills/$name/SKILL.md with $path."
    }
    if (!$index.Contains("]($path)") -or !$entry.Contains("](../../../$path)")) {
        throw "Link AGENTS.md and .claude/skills/$name/SKILL.md to $path."
    }
}
Write-Host "Verified $($skills.Count) shared Toolkit skills and Claude Code entry points."
