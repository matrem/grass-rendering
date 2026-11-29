# Builds an EPUB of the scatter package documentation for e-readers (Kobo...), with the Mermaid diagrams
# rendered as PNG images.
#
# Needs: pandoc (on the PATH, or the portable copy in %LOCALAPPDATA%\Programs\Pandoc) and mermaid-cli (`mmdc`,
# npm install -g @mermaid-js/mermaid-cli). mmdc renders with the installed Microsoft Edge: no Chromium download.
# The Unity Editor can stay open. Output: Builds/Docs/<book>.epub (Builds/ is ignored by git).
#
# Steps:
# 1. copy each page of the book, in reading order, into a work folder;
# 2. replace each ```mermaid block with a PNG rendered by mmdc;
# 3. give every heading an id unique in the book (page prefix + GitHub-style slug) and rewrite the links:
#    links to a page or a section of the book point inside the book, links to anything else become plain text;
# 4. build the EPUB with pandoc: one chapter per page, a table of contents, a stylesheet for e-ink.

param(
    [string]$Output = "Builds/Docs/GpuScatterPackage.epub"
)

$ErrorActionPreference = "Stop"
$repository = Split-Path -Parent $PSScriptRoot

# The book: title and pages in reading order (paths from the repository root).
$title = "GaiaGames GPU Scatter - Package documentation"
$package = "Packages/com.gaiagames.scatter"
$pages = @(
    "$package/README.md",
    "$package/Documentation~/Manual/DebugHud.md",
    "$package/Documentation~/Manual/QualityTiers.md",
    "$package/Documentation~/Internals/README.md",
    "$package/Documentation~/Internals/UnityConcepts.md",
    "$package/Documentation~/Internals/Diagnostics.md",
    "$package/Documentation~/Internals/Spike.md"
)

# --- Tools ---------------------------------------------------------------------------------------------------
function Find-Tool([string]$name, [string[]]$fallbacks) {
    $command = Get-Command $name -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($path in $fallbacks) { if (Test-Path $path) { return $path } }
    throw "$name not found. See the header of this script."
}

$pandoc = Find-Tool "pandoc" @("$env:LOCALAPPDATA\Programs\Pandoc\pandoc.exe")
$mmdc = Find-Tool "mmdc" @("$env:APPDATA\npm\mmdc.cmd")
$edge = Find-Tool "msedge" @(
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe")

# --- Work folder -----------------------------------------------------------------------------------------------
$outputPath = Join-Path $repository $Output
$work = Join-Path (Split-Path -Parent $outputPath) "_work"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $work "images") -Force | Out-Null

$puppeteerConfig = Join-Path $work "puppeteer.json"
@{ executablePath = $edge; headless = "shell" } | ConvertTo-Json | Set-Content $puppeteerConfig -Encoding utf8

# Page prefix used in ids: "p1", "p2"... in reading order. Key: full path of the page.
$prefixes = @{}
for ($i = 0; $i -lt $pages.Count; $i++) {
    $prefixes[[IO.Path]::GetFullPath((Join-Path $repository $pages[$i]))] = "p$($i + 1)"
}

# GitHub-style heading slug: lower case, punctuation removed, spaces as hyphens.
function Get-Slug([string]$heading) {
    $text = $heading.ToLowerInvariant() -replace '[^a-z0-9 _-]', ''
    return $text -replace ' ', '-'
}

# Link target inside the book for a Markdown link of a page, or $null when it leaves the book.
function Resolve-Link([string]$target, [string]$pageDirectory, [string]$pagePrefix) {
    if ($target -match '^(https?|mailto):') { return $target }
    if ($target.StartsWith("#")) { return "#$pagePrefix--$($target.Substring(1))" }
    $parts = $target.Split("#", 2)
    $file = [IO.Path]::GetFullPath((Join-Path $pageDirectory ([Uri]::UnescapeDataString($parts[0]))))
    if (-not $prefixes.ContainsKey($file)) { return $null }
    $prefix = $prefixes[$file]
    if ($parts.Count -eq 2 -and $parts[1]) { return "#$prefix--$($parts[1])" }
    return "#$prefix"
}

# --- 1 to 3: prepare each page ---------------------------------------------------------------------------------
$prepared = @()
$diagramCount = 0
foreach ($page in $pages) {
    $source = [IO.Path]::GetFullPath((Join-Path $repository $page))
    $prefix = $prefixes[$source]
    $directory = Split-Path -Parent $source
    $lines = Get-Content $source -Encoding utf8
    $result = New-Object System.Collections.Generic.List[string]
    $inFence = $false
    $mermaid = $null
    $diagramIndex = 0

    foreach ($line in $lines) {
        # 2. Mermaid block: collect its lines, then render it.
        if ($null -ne $mermaid) {
            if ($line -match '^```\s*$') {
                $diagramIndex++
                $name = "$prefix-$diagramIndex.png"
                $diagramSource = Join-Path $work "$prefix-$diagramIndex.mmd"
                $mermaid | Set-Content $diagramSource -Encoding utf8
                & $mmdc -i $diagramSource -o (Join-Path $work "images/$name") -t neutral -b white -s 2 -p $puppeteerConfig -q
                if ($LASTEXITCODE -ne 0) { throw "mmdc failed on diagram $diagramIndex of $page" }
                $result.Add("![](images/$name)")
                $diagramCount++
                $mermaid = $null
            }
            else {
                $mermaid.Add($line)
            }
            continue
        }

        if (-not $inFence -and $line -match '^```mermaid\s*$') {
            $mermaid = New-Object System.Collections.Generic.List[string]
            continue
        }

        if ($line -match '^```') {
            $inFence = -not $inFence
            $result.Add($line)
            continue
        }

        if ($inFence) {
            $result.Add($line)
            continue
        }

        # 3. Heading ids: the page title gets the page prefix, sections get prefix--slug.
        if ($line -match '^(#{1,6}) (.+)$') {
            $level = $Matches[1]
            $text = $Matches[2]
            $id = if ($level -eq "#") { $prefix } else { "$prefix--$(Get-Slug $text)" }
            $result.Add("$level $text {#$id}")
            continue
        }

        # 3. Links: [text](target). Images (![...]) are left alone.
        $line = [regex]::Replace($line, '(?<!!)\[([^\]]+)\]\(([^)\s]+)\)', {
            param($match)
            $resolved = Resolve-Link $match.Groups[2].Value $directory $prefix
            if ($null -eq $resolved) { return $match.Groups[1].Value }
            return "[$($match.Groups[1].Value)]($resolved)"
        })
        $result.Add($line)
    }

    $target = Join-Path $work "$prefix.md"
    $result | Set-Content $target -Encoding utf8
    $prepared += $target
}

# --- 4. EPUB ---------------------------------------------------------------------------------------------------
$css = Join-Path $work "epub.css"
@'
body { line-height: 1.35; }
h1 { font-size: 1.5em; margin-top: 0; }
h2 { font-size: 1.25em; margin-top: 1.2em; }
h3 { font-size: 1.1em; }
table { border-collapse: collapse; font-size: 0.75em; margin: 0.6em 0; }
th, td { border: 1px solid #777; padding: 0.2em 0.35em; vertical-align: top; }
th { background: #e8e8e8; }
code { font-size: 0.85em; }
pre { white-space: pre-wrap; font-size: 0.8em; border-left: 3px solid #999; padding-left: 0.5em; }
img { max-width: 100%; }
blockquote { border-left: 3px solid #999; margin-left: 0; padding-left: 0.6em; }
'@ | Set-Content $css -Encoding utf8

New-Item -ItemType Directory -Path (Split-Path -Parent $outputPath) -Force | Out-Null
Push-Location $work
try {
    & $pandoc $prepared -f gfm+attributes -t epub3 --toc --toc-depth=2 --split-level=1 --css $css `
        --metadata "title=$title" --metadata lang=en -o $outputPath
    if ($LASTEXITCODE -ne 0) { throw "pandoc failed" }
}
finally {
    Pop-Location
}

Remove-Item $work -Recurse -Force
$size = [math]::Round((Get-Item $outputPath).Length / 1KB)
"Written $outputPath ($($pages.Count) pages, $diagramCount diagrams, $size KB)"
