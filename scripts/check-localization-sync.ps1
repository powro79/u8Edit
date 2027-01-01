# Run from the u8Edit checkout. This read-only check is independent of each editor's build.
[CmdletBinding()]
param([string]$ZeroXEditRoot = (Join-Path $PSScriptRoot '..\..\0xEdit'))

$ErrorActionPreference = 'Stop'
$master = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$mirror = (Resolve-Path -LiteralPath $ZeroXEditRoot).Path
if (!(Test-Path -LiteralPath (Join-Path $mirror '0xEdit.csproj') -PathType Leaf)) {
    throw "Expected a 0xEdit checkout at $mirror"
}

# Product glossaries and catalogs may evolve independently.
$files = @(
    'localization/locales.xml'
    'localization/locale-notes.md'
    'localization/translation-guide.md'
    'src/Localization.cs'
    'src/Ui.cs'
    'src/Cardinals.cs'
    'tests/LocalizationTests.cs'
)
$differences = foreach ($file in $files) {
    $source = Join-Path $master $file
    $copy = Join-Path $mirror $file
    if (!(Test-Path -LiteralPath $copy -PathType Leaf)) {
        "Missing in 0xEdit: $file"
        continue
    }
    # Accept both Git line ending settings. Preserve case, spacing and Unicode spelling.
    if (![string]::Equals([IO.File]::ReadAllText($source).Replace("`r`n", "`n"),
                          [IO.File]::ReadAllText($copy).Replace("`r`n", "`n"),
                          [StringComparison]::Ordinal)) {
        "Different in 0xEdit: $file"
    }
}
if ($differences) { throw ($differences -join [Environment]::NewLine) }
Write-Host "PASS  Shared localization files agree in both checkouts ($($files.Count) files)."
