[CmdletBinding(DefaultParameterSetName='Local')]
param(
    [Parameter(Mandatory, ParameterSetName='Local')][switch]$LocalTest,
    [Parameter(Mandatory, ParameterSetName='Submission')][switch]$Submission,
    [Parameter(Mandatory, ParameterSetName='Store')][ValidatePattern('^[a-zA-Z0-9.-]{3,50}$')][string]$IdentityName,
    [Parameter(Mandatory, ParameterSetName='Store')][ValidatePattern('^CN=.+')][string]$Publisher,
    [Parameter(Mandatory, ParameterSetName='Store')][ValidateNotNullOrEmpty()][string]$PublisherDisplayName,
    [Parameter(ParameterSetName='Store')][Parameter(ParameterSetName='Submission')][string]$DisplayName,
    [ValidateSet('x64','arm64')][string]$Architecture = 'x64',
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
if ($Test -and $Architecture -ne 'x64') { throw 'Run -Test on an x64 build host with -Architecture x64.' }
$Architecture = $Architecture.ToLowerInvariant()
$root = Split-Path -Parent $PSScriptRoot
$manifest = [xml][IO.File]::ReadAllText((Join-Path $PSScriptRoot 'AppxManifest.xml'))
$package = $manifest.Package
$app = $package.Applications.Application
$editor = [IO.Path]::GetFileNameWithoutExtension($app.Executable)
$commandId = $app.Extensions.SelectSingleNode(".//*[local-name()='Class']").GetAttribute('Id')
$verbId = $app.Extensions.SelectSingleNode(".//*[local-name()='Verb']").GetAttribute('Clsid')
if ([guid]$commandId -ne [guid]$verbId) { throw 'Explorer verb and COM class identifiers differ.' }

if ($PSCmdlet.ParameterSetName -eq 'Local') {
    $package.Identity.Name = "LocalTest.$($app.Id)"
    $package.Identity.Publisher = 'CN=Local Test'
    $package.Properties.PublisherDisplayName = 'Local Test'
    $outputKind = 'LocalTest'
} else {
    if ($PSCmdlet.ParameterSetName -eq 'Store') {
        $package.Identity.Name = $IdentityName
        $package.Identity.Publisher = $Publisher
        $package.Properties.PublisherDisplayName = $PublisherDisplayName
    }
    if ($package.Identity.Name -like 'LocalTest.*' -or $package.Identity.Publisher -eq 'CN=Local Test' -or
        $package.Properties.PublisherDisplayName -eq 'Local Test' -or
        [string]::IsNullOrWhiteSpace($package.Properties.PublisherDisplayName)) {
        throw 'Use the reserved Partner Center identity.'
    }
    if ($DisplayName) {
        $package.Properties.DisplayName = $DisplayName
        $app.VisualElements.DisplayName = $DisplayName
    }
    $outputKind = 'Submission'
}
$package.Identity.ProcessorArchitecture = $Architecture

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Install Visual Studio C++ desktop build tools.' }
$vcVersion = (Get-Content -LiteralPath "$vs\VC\Auxiliary\Build\Microsoft.VCToolsVersion.default.txt" -Raw).Trim()
$vc = "$vs\VC\Tools\MSVC\$vcVersion"
$compiler = "$vc\bin\Hostx64\$Architecture\cl.exe"
if (!(Test-Path -LiteralPath $compiler)) { throw "Install the MSVC $Architecture build tools." }
$sdk = Get-ItemPropertyValue 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -Name KitsRoot10
$sdkVersion = Get-ChildItem (Join-Path $sdk 'bin') -Directory -Filter '10.*' |
    Where-Object { (Test-Path "$($_.FullName)\x64\makeappx.exe") -and (Test-Path "$sdk\Include\$($_.Name)\um\Windows.h") } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty Name
if (!$sdkVersion) { throw 'Install the Windows 10 or 11 SDK with the MSIX packaging tools.' }
$tools = "$sdk\bin\$sdkVersion\x64"
$includes = "$sdk\Include\$sdkVersion"
$libraries = "$sdk\Lib\$sdkVersion"
$compile = @('/nologo','/std:c++17','/W4','/WX','/EHsc','/O2','/MT','/guard:cf','/utf-8','/DUNICODE','/D_UNICODE',
    "/I$vc\include", "/I$includes\ucrt", "/I$includes\shared", "/I$includes\um", "/I$includes\winrt")
$link = @('/link','/guard:cf','/DYNAMICBASE','/NXCOMPAT','/INCREMENTAL:NO',
    "/LIBPATH:$vc\lib\$Architecture", "/LIBPATH:$libraries\ucrt\$Architecture", "/LIBPATH:$libraries\um\$Architecture",
    'ole32.lib','shlwapi.lib','shell32.lib','runtimeobject.lib','uuid.lib')

# Use the same executable for the Store package and the portable download.
& "$root\build.ps1" -Test:$Test
$exe = Get-Item -LiteralPath "$root\bin\Release\$editor.exe"
$version = [version]$exe.VersionInfo.FileVersion
if ($version.Major -lt 1 -or $version.Revision -ne 0) { throw 'The Store requires a nonzero major version and revision zero.' }
$package.Identity.Version = $version.ToString()
$outputDir = Join-Path $root "bin\Store\$outputKind"
$workRoot = [IO.Directory]::CreateDirectory((Join-Path $root 'obj\Store')).FullName
$work = [IO.Directory]::CreateDirectory((Join-Path $workRoot ([guid]::NewGuid().ToString('N')))).FullName
$stage = Join-Path $work 'Package'
$assets = [IO.Directory]::CreateDirectory((Join-Path $stage 'Assets')).FullName
Push-Location $work
try {
    Copy-Item -LiteralPath $exe.FullName -Destination $stage
    Copy-Item -LiteralPath "$root\lib\$Architecture\WebView2Loader.dll" -Destination $stage
    # Windows resolves the package description from its own language list.
    # Keep the first paragraph of each bundled guide as the single source.
    $registry = [xml][IO.File]::ReadAllText("$root\localization\locales.xml")
    $defaultResource = $package.Resources.Resource
    foreach ($locale in $registry.locales.locale) {
        # The Store language list is narrower than Windows. Never relabel an
        # unapproved script or language. The editor still embeds every catalog.
        if ($outputKind -eq 'Submission' -and $locale.HasAttribute('store')) { continue }
        $tag = $locale.tag
        $summary = [IO.File]::ReadAllLines("$root\docs\help\$tag.md")[2]
        if ([string]::IsNullOrWhiteSpace($summary)) { throw "Missing application description for $tag" }
        if ($outputKind -eq 'Submission' -and $locale.listing) { $tag = $locale.listing }
        # A bare "ha" folder is indexed as unqualified by MakePRI.
        $strings = [IO.Directory]::CreateDirectory("$stage\Strings\language-$tag")
        $resw = [xml]'<root><data name="AppDescription" xml:space="preserve"><value /></data></root>'
        $resw.root.data.value = $summary
        $resw.Save((Join-Path $strings.FullName 'Resources.resw'))
        if ($tag -ne $defaultResource.Language) {
            $resource = $defaultResource.CloneNode($true)
            $resource.Language = $tag
            [void]$package.Resources.AppendChild($resource)
        }
    }
    $package.Applications.Application.VisualElements.Description = 'ms-resource:AppDescription'
    $manifest.Save("$stage\AppxManifest.xml")
    # Explorer runs outside the editor process. Embed the shell label for each
    # Windows UI language in the native DLL, without a managed runtime dependency.
    $titles = foreach ($locale in $registry.locales.locale) {
        $catalog = [xml][IO.File]::ReadAllText("$root\localization\strings\$($locale.tag).resx")
        $pattern = $catalog.SelectSingleNode("/root/data[@name='Explorer.EditWith']/value").InnerText
        if (!$pattern -or !$pattern.Contains('{0}')) { throw "Missing Explorer title for $($locale.tag)" }
        $title = ($pattern -f $editor).Replace('\', '\\').Replace('"', '\"')
        $multiScript = $locale.tag.EndsWith("-$($locale.script)").ToString().ToLowerInvariant()
        foreach ($tag in @($locale.tag) + @($locale.aliases -split ' ')) {
            if ($tag) { '    { L"' + $tag + '", L"' + $locale.script + '", ' + $multiScript + ', L"' + $title + '" },' }
        }
    }
    $identityHeader = @"
#define COMMAND_CLSID "$commandId"
constexpr wchar_t EditorExecutable[] = L"$editor.exe";
struct ShellLabel { const wchar_t* language; const wchar_t* script; bool multiScript; const wchar_t* text; };
constexpr ShellLabel ShellLabels[] = {
$($titles -join [Environment]::NewLine)
};
"@
    [IO.File]::WriteAllText("$work\CommandIdentity.h", $identityHeader)
    & $compiler @compile "/I$work" /LD "$PSScriptRoot\ExplorerCommand.cpp" "/Fe:$stage\ExplorerCommand.dll" @link "/DEF:$PSScriptRoot\ExplorerCommand.def" /IMPLIB:ExplorerCommand.lib
    if ($LASTEXITCODE) { throw 'Explorer command build failed.' }

    if ($Test) {
        $testDir = [IO.Directory]::CreateDirectory("$work\Shell test").FullName
        Copy-Item -LiteralPath "$stage\ExplorerCommand.dll" -Destination $testDir
        & $compiler @compile "/I$work" "$PSScriptRoot\TestCommand.cpp" "/Fe:$testDir\$editor.exe" @link
        if ($LASTEXITCODE) { throw 'Explorer test build failed.' }
        & "$testDir\$editor.exe"
        if ($LASTEXITCODE) { throw 'Explorer command test failed.' }
    }

    & "$PSScriptRoot\Logos.ps1" -IconPath "$root\assets\$editor.ico" -Destination $assets
    & "$tools\makepri.exe" createconfig /cf "$work\priconfig.xml" /dq en-US /pv 10.0.0 /o | Out-Null
    if ($LASTEXITCODE) { throw 'MakePRI configuration failed.' }
    # Keep every scale in this MSIX instead of generating separate resource packs.
    $priConfig = [xml][IO.File]::ReadAllText("$work\priconfig.xml")
    [void]$priConfig.resources.RemoveChild($priConfig.resources.packaging)
    $priConfig.Save("$work\priconfig.xml")
    & "$tools\makepri.exe" new /pr $stage /cf "$work\priconfig.xml" /mn "$stage\AppxManifest.xml" /of "$stage\resources.pri" /o | Out-Null
    if ($LASTEXITCODE) { throw 'Package resource indexing failed.' }
    # Only the compiled resources.pri belongs in the package.
    Move-Item -LiteralPath "$stage\Strings" -Destination "$work\Strings"

    $fileName = "$editor-$version-$Architecture-$outputKind.msix"
    $log = & "$tools\makeappx.exe" pack /o /h SHA256 /d $stage /p "$work\$fileName"
    if ($LASTEXITCODE) { throw "Package validation failed.`n$($log -join [Environment]::NewLine)" }
    $log | Where-Object { $_ -match 'warning|succeeded' }
    [void][IO.Directory]::CreateDirectory($outputDir)
    Copy-Item -LiteralPath "$assets\Square150x150Logo.scale-200.png" -Destination "$outputDir\$editor-StoreIcon.png" -Force
    Move-Item -LiteralPath "$work\$fileName" -Destination "$outputDir\$fileName" -Force
    Write-Host "Unsigned $outputKind package: $outputDir\$fileName"
}
finally {
    Pop-Location
    if ((Split-Path -Parent (Resolve-Path -LiteralPath $work).Path) -eq $workRoot) {
        Remove-Item -LiteralPath $work -Recurse -Force
    }
}
