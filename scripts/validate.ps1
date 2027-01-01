param([switch]$Strict, [switch]$SelfTest, [string]$Python)
$ErrorActionPreference = 'Stop'
$folder = Join-Path $PSScriptRoot 'validation'
$arguments = @()
if (!$Python) {
    $Python = Get-Command python.exe -CommandType Application -All -ErrorAction SilentlyContinue |
        Where-Object { $_.Source -notmatch '\\WindowsApps\\' } | Select-Object -First 1 -ExpandProperty Source
    if (!$Python) {
        $Python = Get-ChildItem "$env:USERPROFILE\AppData\Local\Python\python*\python.exe" -File -ErrorAction SilentlyContinue |
            Sort-Object { $_.VersionInfo.FileVersionRaw } -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (!$Python) {
        $Python = (Get-Command py.exe -CommandType Application -ErrorAction SilentlyContinue).Source
        if (!$Python) { throw 'Python 3.10 or later is required. Use -Python with the interpreter path.' }
        $arguments += '-3'
    }
}
$arguments += @('-B', '-X', 'utf8')
& $Python @arguments -c 'import sys; sys.exit(0 if sys.version_info >= (3,10) else 1)'
if ($LASTEXITCODE) { throw 'Python 3.10 or later is required. Use -Python with the interpreter path.' }
$options = @()
if ($Strict) { $options += '--strict' }
& $Python @arguments (Join-Path $folder 'validate.py') @options
if ($LASTEXITCODE) { throw 'Localization checks failed. See bin\Validation\report.md.' }
if ($SelfTest) {
    & $Python @arguments -m unittest discover -s $folder -p 'test_*.py'
    if ($LASTEXITCODE) { throw 'Validator regression tests failed.' }
}
