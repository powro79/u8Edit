# u8Edit submission notes

The [publication directory](../publication/README.md) contains the public copy for all 53 locales, the [English reference](../publication/locales/en-US.json), [release history](../publication/releases/en-US.json) and [product details](../publication/product.json). Keep the following instructions out of public descriptions.

## Full-trust justification

u8Edit is a .NET Framework WPF desktop editor. It needs `runFullTrust` to run the desktop application, read and save files selected by the user, and open files through a packaged Windows Explorer command. The command passes the selected paths to the editor. The application runs as the current user without elevation.

## Certification notes

No sign-in is required. Use the English (United States) display language for the following labels. Create a text file, save it with a .md extension, and open View → Markdown preview. WebView2 is required for preview and export. On Windows 11, right-click two local files and choose Edit with u8Edit. Each opens in its own tab. Choose View → Language, switch languages and open Help → User guide. Return to English (United States). Preferences and up to 20 recent file paths are stored locally. File → Recent files → Clear history removes the list.
