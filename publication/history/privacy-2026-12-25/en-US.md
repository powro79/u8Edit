# Privacy policy

Effective date · 2026-12-25

**Microsoft Store and portable Windows editions**

Use u8Edit without an account. There are no ads or built-in analytics. The editor does not send documents, preferences or recent file paths to the publisher.

## Your files

The editor reads the documents you open, files in folders you browse or search and local images in Markdown previews. Text comparisons, conversions and encryption run on your computer.

In Windows Explorer, “Edit with u8Edit” passes the selected paths to the editor on your computer. You choose where to save files. A temporary file may be created beside the destination during saving. Network drives and synced folders use the settings of the server or sync provider. Other apps, clipboard history or sync may access data you copy to the Windows clipboard.

Markdown preview and export use the Microsoft Edge WebView2 Runtime with a temporary private profile. The preview blocks external page resources. The editor tries to remove this profile when the renderer exits. Exported files can contain local images. Encrypting text does not erase existing copies in undo history, the clipboard or backups.

## Preferences and recent files

Your Windows profile stores font settings, theme and tab width and up to 20 recent file paths. These paths can include your username. The settings file is readable XML protected by Windows account and file permissions.

- Portable edition · `%LOCALAPPDATA%\u8Edit\settings.xml` This edition can import settings from an older configuration file beside the executable.

- Microsoft Store · `%LOCALAPPDATA%\Packages\<package-family>\LocalState\settings.xml`

The Store edition can import the portable settings and recent files list once. Each edition then keeps its own copy. In each edition, view recent files under File → Recent files and select Clear history to clear the list. To reset preferences, close the editor and delete the corresponding settings file. Your documents are unaffected.

## Other services and contact

Windows, the Microsoft Store and WebView2 handle their own updates and diagnostics under the applicable settings and the [Microsoft privacy statement](https://privacy.microsoft.com/privacystatement). Links in Help → About open in your browser or email app.

For questions or requests, email [info@u8edit.com](mailto:info@u8edit.com). The recipient receives your email address and any information you send. Please omit sensitive document contents.
