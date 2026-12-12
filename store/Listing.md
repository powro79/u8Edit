# u8Edit Store listing draft

## Description

Edit text and Markdown side by side with a live preview. u8Edit preserves the original encoding and line endings when you save, and warns you if a character cannot be represented in the selected encoding.

Search an entire folder, compare two versions of a document, or follow a growing log file. Work offline with built-in Unicode names and Mermaid diagrams. On Windows 11, right-click one or more files and choose Edit with u8Edit.

## Features

- Find and replace with regular expressions across open documents.
- Preview Markdown and Mermaid diagrams and export HTML or PDF.
- Inspect Unicode characters and see their bytes in the selected encoding.
- Compare files, split the editor or follow live logs.

Markdown preview and export require the Microsoft Edge WebView2 Runtime.

## Listing details

| Field | Suggested value |
| --- | --- |
| Category | Developer tools |
| Search terms | text editor, Markdown, Unicode, regex, log viewer, file comparison |
| Website | [www.u8edit.com](https://www.u8edit.com) |
| Support | [info@u8edit.com](mailto:info@u8edit.com) |
| 300 × 300 logo | `bin\Store\Submission\u8Edit-StoreIcon.png` |
| [Screenshot 1](../docs/editor.png) | Edit Markdown alongside a live preview. |
| [Screenshot 2](../docs/editor-dark.png) | Review the same document in dark mode. |

## Full-trust justification

u8Edit is a .NET Framework WPF desktop editor. It needs `runFullTrust` to run the desktop application, read and save files selected by the user, and open files through a packaged Windows Explorer command. The command passes the selected paths to the editor. The application runs as the current user without elevation.

## Certification notes

No sign-in is required. Create a text file, save it with a .md extension, and open View → Markdown preview. WebView2 is required for preview and export. On Windows 11, right-click two local files and choose Edit with u8Edit. Each opens in its own tab. Preferences and up to 20 recent file paths are stored locally. File → Recent files → Clear history removes the list.
