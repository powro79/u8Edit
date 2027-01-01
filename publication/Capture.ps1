# Capture the real desktop editor against synthetic documents. Run after build.ps1.
param([string[]] $Language, [switch] $Resume, [switch] $Review)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $codes = ([xml](Get-Content localization/locales.xml -Raw -Encoding utf8)).locales.locale.tag
    if (!$Language) { $Language = $codes }
    $locator = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $compiler = & $locator -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
    $net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $work = [IO.Directory]::CreateDirectory("$PWD\obj\publication\capture").FullName
    Copy-Item bin\Release\u8Edit.exe $work
    $flags = @('/nologo','/target:exe','/codepage:65001','/optimize+',"/out:$work\Tests.exe",
        'publication\Capture.cs',"/r:$work\u8Edit.exe",'/r:System.dll','/r:System.Core.dll','/r:System.Xml.dll',
        '/r:System.Xml.Linq.dll',"/r:$net\WPF\WindowsBase.dll","/r:$net\WPF\PresentationFramework.dll",
        "/r:$net\WPF\PresentationCore.dll","/r:$net\System.Xaml.dll")
    $flags += Get-ChildItem lib\*.dll | ForEach-Object { "/r:$($_.FullName)" }
    & $compiler @flags
    if ($LASTEXITCODE) { throw 'Capture build failed' }
    foreach ($tag in $Language) {
        if ($tag -cnotin $codes) { throw "Unknown language $tag" }
        $target = if ($Review) { "$PWD\bin\Visual\gallery\$tag" } else { "$PWD\publication\media\desktop\$tag" }
        $target = [IO.Directory]::CreateDirectory($target).FullName
        if ($Resume -and (Get-ChildItem "$target\*.png").Count -eq 6) { continue }
        Write-Host "Capturing $tag"
        & "$work\Tests.exe" $target $tag
        if ($LASTEXITCODE) { throw "Capture failed for $tag" }
    }
} finally { Pop-Location }
