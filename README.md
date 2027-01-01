# u8Edit

u8Edit is a text editor for Windows. Edit files in their original encoding, search across documents, and preview Markdown as you write. Version 1.7.1 includes the interface and offline guide in 53 locales across 47 languages.

[Download u8Edit 1.7.1](https://github.com/powro79/u8Edit/releases/tag/v1.7.1) · [Microsoft Store](https://apps.microsoft.com/detail/9NLVNH1NRFT0) · [Privacy policy](https://powro79.github.io/privacy-policies/u8edit/) · [Release checks](docs/release-checks.md)

![u8Edit showing Markdown field notes alongside their live preview](docs/editor.png)

[View the editor in dark mode](docs/editor-dark.png)

## Getting started

Run `u8Edit.exe` on Windows with .NET Framework 4.8. The editor opens with a new document. Press **Ctrl+O** to open a file, drag files into the window, or open several files from PowerShell.

```powershell
.\u8Edit.exe "C:\Notes\meeting.md" "C:\Logs\application.log"
```

Opening files from File Explorer or PowerShell brings the running editor forward and opens each file in its own tab. If a file is already open, its tab is selected in the window that contains it.

Use **+** on the tab strip to create a document. A dot beside a filename marks unsaved changes.

Tabs stay on one row. When they don't all fit, hover over the row and scroll the mouse wheel up for earlier tabs or down for later tabs. The left and right arrows do the same. Scrolling keeps the current document active. Use the down arrow to pick from all open files. The list marks the active document with a check. Hover over a filename to see its full path.

Drag a tab by its name and release at the vertical line to move it. Hold near either end of the visible tabs to scroll farther. Moving a tab keeps the same document active. Press **Esc** or release outside the row to cancel.

The status bar shows the file state, caret position, selection length, encoding and line endings. Choose **View → Colour theme** for Light, Dark, or 24 palettes grouped under Classic, Seasons, Holidays, Places, and Elements.

**File → New window** opens an independent window. **File → Open folder** opens the Windows folder picker. Browse to a folder or paste a local or UNC path in the address bar and press Enter. Choose **Select Folder** to open it in the tree. Double-click a file in the tree to edit it.

**Portable edition.** Choose **File → Explorer integration → Add or update Explorer command** to add **Edit with u8Edit** for your Windows account. On Windows 11, right-click one or more files and choose **Show more options** to find it. Use **Remove Explorer command** to remove it, or add it again after moving the executable.

**Microsoft Store edition.** Windows registers **Edit with u8Edit** in the main Windows 11 right-click menu when you install the package. Select one or more files to open them in the Store edition. Uninstalling the package removes its command. The portable edition’s command is independent.

## Editing

- **Alt+drag** selects a rectangular block. **Tab** inserts a tab. On multiple selected lines, **Tab** and **Shift+Tab** indent and unindent.
- **View → Split editor** shows the same document twice. Both panes share edits and undo history. **Ctrl+mouse wheel** temporarily changes zoom.
- **Ctrl+G** accepts a line and optional column, such as `120, 8`.
- **Ctrl+F** opens a compact Find bar for the active document. Enter searches forward and returns focus to the match. Edit the text and use **F3** or **Shift+F3** to continue in either direction. **Esc** closes the bar at the current caret.
- **Search → Advanced find** and **Search → Replace** (**Ctrl+H**) work in the current document, all open documents, or the selection captured when the dialog opened. **Search → Find in folder** recursively reads text files. Double-click a result to navigate. Counts cover all matches, and the result list displays up to 2,000.
- Regex search uses .NET syntax. Replacement expressions accept `$1`, `${name}` and `$$`. Replace All is one undo operation per affected document.
- **File → Tail mode** follows a saved file, including appends and rotation. The document is read-only while following it. Disable tail mode to edit again.
- **File → Compare files** compares the current document with another open tab or a file selected with **Browse**. Open tabs include unsaved edits and untitled documents. Red lines were removed and green lines were added.
- **Tools → Inspect character** shows the Unicode name, code point, and encoded bytes at the caret, using the current save encoding. Names and control aliases are available offline from the bundled Unicode 17 database.
- **View → Check spelling** uses an installed Windows spelling dictionary for plain text and Markdown.
- Use **Tools** or the editor context menu for text transformations. A normal selection limits the operation. An empty selection uses the entire document. Encryption takes one continuous range.

## Markdown

Open **View → Markdown preview** for a live preview next to the editor. **View → Colour theme** switches the editor and open previews together. **View → Markdown headings** jumps to a heading. Folding markers collapse heading sections. **Tools → Markdown** exports HTML or PDF, or copies formatted content to the clipboard for rich-text applications.

Preview and export use the installed Microsoft Edge WebView2 Runtime with a temporary private profile. The executable includes the editor libraries, rendering assets, Mermaid and WebView2 loaders. The portable edition extracts the native loader to your temporary folder on demand. The Store edition uses the loader included in its package.

Tables, task lists, fenced code and Mermaid diagrams render offline. HTML exports contain rendered SVG diagrams and embedded local images. Local PNG, JPEG, GIF and WebP files can be referenced by relative paths beneath the document folder. Images beyond the rendering budget and unavailable images show their alternative text. Raw HTML is displayed as text. External resources, diagram configuration overrides and interactive diagram actions are disabled. An invalid diagram displays its own error.

## Encryption

Choose **Encrypt** or **Decrypt** in the context menu. New dialogs default to AES-256-GCM and a UTF-8 password with PBKDF2-HMAC-SHA256, 600,000 iterations and a randomly generated 16-byte salt. Raw keys accept UTF-8, hex or Base64. Text plaintext uses strict UTF-8.

| Algorithm | Raw key | IV or nonce | Authentication and padding |
| --- | --- | --- | --- |
| AES-256-GCM | 32 bytes | 12 random bytes by default | Separate 128-bit tag by default, optional associated data |
| AES-128-CBC | 16 bytes | 16 bytes | Unauthenticated, PKCS7 or none |
| AES-256-CBC | 32 bytes | 16 bytes | Unauthenticated, PKCS7 or none |
| Triple DES CBC | 16 or 24 bytes | 8 bytes | Legacy, unauthenticated, PKCS7 or none |
| DES CBC | 8 bytes | 8 bytes | Legacy, unauthenticated, PKCS7 or none |

For interoperability, the replacement text contains **only the ciphertext**, encoded in the selected Base64 or hex representation. Before applying encryption, copy the public parameters needed for decryption. IVs, nonces, salts, associated data and tags are displayed in hex. GCM supports tag lengths from 96 to 128 bits in 8-bit increments. Java's `AES/GCM/NoPadding` expects the decoded ciphertext followed by the tag. A .NET GCM API with separate ciphertext and tag arguments accepts the two decoded values separately. Java's `PKCS5Padding` corresponds to PKCS7 for the supported CBC ciphers.

Keep the password or raw key separately. An unsuccessful transform leaves the original selection intact. Plaintext may remain in undo history, previous files, backups or clipboard history.

## Keyboard shortcuts

| Action | Shortcut |
| --- | --- |
| New, open, save | Ctrl+N, Ctrl+O, Ctrl+S |
| New window | Ctrl+Shift+N |
| Save as | Ctrl+Shift+S |
| Undo, redo | Ctrl+Z, Ctrl+Y |
| Cut, copy, paste | Ctrl+X, Ctrl+C, Ctrl+V |
| Select all | Ctrl+A |
| Find, next match, previous match | Ctrl+F, F3, Shift+F3 |
| Replace | Ctrl+H |
| Find in folder | Ctrl+Shift+F |
| Go to line and column | Ctrl+G |
| Print | Ctrl+P |
| Close file | Ctrl+W |

## Files and settings

New documents use UTF-8 without a byte order mark (BOM) and Windows line endings. When opening a file, u8Edit checks its BOM, looks for UTF-16 byte patterns, tries strict UTF-8, then falls back to the Windows ANSI code page. ASCII-only files are compatible with several encodings. **File → Reopen with encoding** chooses how to read a file. **Tools → Change encoding** chooses the encoding for the next save. Both commands accept a Windows code page number or an encoding name.

Use **Tools → Check save encoding** to find characters the current encoding cannot represent. The check covers the whole document without changing it. It counts every occurrence and lists the first 2,000 with their line, column, Unicode name and code point. Double-click a result or choose **Go to character** to select it in the editor.

If a character blocks a save or an encoding change, the same report opens automatically. The file and its save encoding stay unchanged. Edit the highlighted text or choose a compatible encoding under **Tools → Change encoding**, then save again.

The status bar reports mixed line endings. Saving preserves individual line terminators, the BOM and the final newline. u8Edit writes a temporary file beside the destination and replaces it after encoding succeeds and the destination has been checked.

The portable edition uses `%LOCALAPPDATA%\u8Edit\settings.xml` for the display language, font family, font size, colour theme, tab width and up to 20 recent file paths. On first use, u8Edit imports an existing `u8Edit.config.xml` beside the executable. Moving or updating the executable keeps the same settings for your Windows account. Close u8Edit and delete `settings.xml` to restore the defaults of the Windows display language, Consolas, 11 points, Light, four columns and empty history. **File → Recent files → Clear history** clears just the list.

The Store edition uses `%LOCALAPPDATA%\Packages\<package-family>\LocalState\settings.xml`. It imports existing portable settings, including recent paths, once. Changes in either edition then stay separate.

## Build and test

Run these commands from the project directory in PowerShell. Use Visual Studio or Visual Studio Build Tools with MSBuild and the .NET Framework 4.8 targeting pack. The build also recognizes Microsoft's reference-assembly package in the local NuGet cache. The repository includes its runtime dependencies for offline builds.

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -UiTest
```

The portable build produces `bin\Release\u8Edit.exe`. Both MSBuild and the build script embed the same dependencies and resources. The UI checks need a Windows desktop session and WebView2. Tests use a separate executable folder and temporary documents.

See the [Microsoft Store guide](store/README.md) to build the MSIX, test the Windows 11 Explorer command and prepare a submission.

Choose **View → Language** to switch languages while editing. Select **Use Windows language** to follow your Windows display preferences again. Open **Help → User guide** for offline instructions or browse the [guides by language](docs/user-guides.md).

See the [localization guide](docs/localization.md) for the registry, resource format, terminology and tests. The test profiles require Python 3.10 or later for [offline validation (French)](docs/validation.md). Run `.\scripts\validate.ps1` to check translations and publication sources without building the editor.

The [publication guide](publication/README.md) records the release, the 52 localized Store listings, and the screenshots and privacy notices for all 53 locales.

The [maintenance guide](docs/maintenance-localisation.md) explains how to compare translations with a reviewed local Git commit and record a second review of changed wording. The [coverage report](docs/phase-9-bilan.md) lists the checks and outstanding decisions at the end of phase 9. Both documents are in French.

## Contact

- The u8edit.com domain redirects to this GitHub repository. The public privacy notice is hosted separately on GitHub Pages.
- Email — [info@u8edit.com](mailto:info@u8edit.com)

## License

u8Edit is available under the [MIT License](LICENSE). **Help → License notices** displays the embedded application and third-party licenses.

| Component | Version | Purpose |
| --- | --- | --- |
| AvalonEdit | 6.3.1.120 | WPF text control, shared document, highlighting and folding |
| Bouncy Castle C# | 2.7.0 | AES-GCM on .NET Framework |
| DiffPlex | 1.9.0 | Line comparison |
| Newtonsoft.Json | 13.0.3 | JSON strings and renderer messages |
| Microsoft WebView2 SDK | 1.0.4370.26 | Local Markdown rendering and PDF printing |
| Marked | 18.4.0 | GitHub Flavored Markdown |
| DOMPurify | 3.5.1 | HTML and SVG sanitization |
| Mermaid | 12.4.1 | Vector diagram rendering |
