param([switch]$Test, [switch]$UiTest, [switch]$Package)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if ($Test -or $UiTest) { & .\scripts\validate.ps1 -SelfTest }
    $locator = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $msbuild = if (Test-Path $locator) { & $locator -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1 }
    if (!$msbuild) { $msbuild = (Get-Command MSBuild.exe -ErrorAction Stop).Source }
    $options = @('/nologo','/verbosity:minimal','/p:Configuration=Release','/p:UseSharedCompilation=false')
    $references = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
    if (!(Test-Path "$references\mscorlib.dll")) {
        $referencePack = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.netframework.referenceassemblies.net48" -Directory | Sort-Object Name -Descending | Select-Object -First 1
        if (!$referencePack) { throw 'Install the .NET Framework 4.8 targeting pack.' }
        $options += "/p:TargetFrameworkRootPath=$($referencePack.FullName)\build"
    }
    & $msbuild u8Edit.csproj @options
    if ($LASTEXITCODE) { throw 'u8Edit build failed.' }
    if ($Test -or $UiTest) {
        & $msbuild tests\Tests.csproj @options
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        $testOptions = @()
        if ($UiTest) { $testOptions += '--ui' }
        & .\bin\Tests\Tests.exe @testOptions
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    }
    if ($Package) { Write-Host "Portable executable: $(Join-Path $PSScriptRoot 'bin\Release\u8Edit.exe')" }
} finally { Pop-Location }
