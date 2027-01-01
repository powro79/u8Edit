# u8Edit for the Microsoft Store

There are two release outputs. For GitHub, run `.\build.ps1` and distribute just `bin\Release\u8Edit.exe`. The Store package contains that executable, the native Explorer command, the WebView2 loader and Windows assets. Windows installs the package per user and owns the [Explorer registration](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer).

## Build a local test package

Use 64-bit PowerShell from the repository root. Start with the [desktop build prerequisites](../README.md#build-and-test) and install Visual Studio's Desktop development with C++ workload, x64 MSVC tools, and a Windows SDK with MakePri and MakeAppx. The default target is x64 Windows 10 version 2004 or later. The modern menu requires Windows 11.

```powershell
.\store\Build.ps1 -LocalTest -Test
```

This runs the core tests and compiles the Explorer handler. An isolated test host creates real Shell selections and checks the title, icon and arguments received by a stand-in editor. The SDK builds and validates the unsigned MSIX in `bin\Store\LocalTest`. This command leaves the installed apps, registry and certificate store alone.

## Check the installed experience

Use a Windows 11 x64 test account or VM with Developer Mode enabled. In a Visual Studio Developer PowerShell where `MakeAppx.exe` is on PATH, unpack the local test MSIX into a fresh folder and [register the unpacked manifest](https://learn.microsoft.com/en-us/powershell/module/appx/add-appxpackage?view=windows-11#-register). Keep the folder in place while registered.

```powershell
$version = (Get-Item '.\bin\Release\u8Edit.exe').VersionInfo.FileVersion
$msix = ".\bin\Store\LocalTest\u8Edit-$version-x64-LocalTest.msix"
$layout = Join-Path $env:LOCALAPPDATA ("u8Edit-test-" + [guid]::NewGuid())
MakeAppx.exe unpack /p $msix /d $layout
if ($LASTEXITCODE) { throw 'MSIX unpack failed.' }
Add-AppxPackage -Register (Join-Path $layout 'AppxManifest.xml')
```

1. Launch u8Edit from Start. Check **Help → About** and confirm the portable registry controls are absent from **File**. Open a Markdown file, enable **View → Markdown preview** and export a PDF with the WebView2 Runtime installed.
2. In Explorer, right-click one file, then several files including names with spaces and non-ASCII characters. Choose **Edit with u8Edit** in the main menu. Check that the selected files open once each, including when u8Edit is already running. If the menu is cached, sign out and back in.
3. With the portable edition running too, confirm the modern command opens files in the packaged edition. Check that first launch imports existing portable preferences and subsequent changes stay separate.
4. Close the test app. Unregister it with the command below and check that only its packaged command disappears. You can now delete the test layout. Remove the test package before installing the Store version because both use the same Explorer class ID.

```powershell
Get-AppxPackage -Name 'LocalTest.U8Edit' | Remove-AppxPackage
```

## Prepare the privacy policy

The [public privacy policy](https://powro79.github.io/privacy-policies/u8edit/) covers both Windows editions in 53 locales. [Generate the page offline](../publication/README.md#rebuild-the-privacy-page-offline) to review changes. Review the [English source](../PRIVACY.md) and [localized notices](../publication/privacy/) with a qualified reviewer before changing the hosted policy. Preserve the existing URL and its language anchors. See [Microsoft Store policy 10.5](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies#105-personal-information).

## Build for Partner Center

[AppxManifest.xml](AppxManifest.xml) contains the reserved identity `36682AndrePowroznik.u8Edit` for Andre Powroznik. Run this command from the repository root to build the submission package locally.

```powershell
.\store\Build.ps1 -Submission -Test
```

For a different product or publisher, replace `-Submission` with all three arguments below using **Product identity** in [Partner Center](https://partner.microsoft.com/dashboard).

| Script argument | Product identity field |
| --- | --- |
| `-IdentityName` | `Package/Identity/Name` |
| `-Publisher` | `Package/Identity/Publisher`, including `CN=` |
| `-PublisherDisplayName` | `Package/Properties/PublisherDisplayName` |

```powershell
.\store\Build.ps1 -IdentityName '<package name>' -Publisher 'CN=<publisher ID>' -PublisherDisplayName '<publisher display name>' -Test
```

If the reserved name differs from **u8Edit**, also pass `-DisplayName '<reserved name>'`. The script sets the version from the executable's four-part file version. Increase it for each Store update and keep the last component zero. The same build can target ARM64 with `-Architecture arm64` and the ARM64 MSVC tools. Omit `-Test` when cross-compiling and test on ARM64 before distributing it.

Upload the matching `*-Submission.msix` from `bin\Store\Submission`. Keep `LocalTest` for development only. Microsoft signs the Store package. A separate setup executable and a paid signing certificate are unnecessary for this channel.

Consult the [localized listings and language exceptions](../publication/README.md) and [private certification notes](Listing.md). Local test packages exercise all 53 languages. Submission builds omit Windows resource qualifiers flagged for review or unsupported by the Store. All 53 editor catalogs remain embedded. Review pricing, markets, age ratings, support and privacy disclosures, and encryption declarations in Partner Center. Run the Windows App Certification Kit against the installed build and review [Microsoft's readiness checklist](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist) before submitting.
