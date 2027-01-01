# u8Edit privacy policy
[Published privacy policy in 53 locales](https://powro79.github.io/privacy-policies/u8edit/) · Effective 2027-01-01.

This policy covers the Microsoft Store and portable Windows editions of u8Edit. You can use the editor without an account. u8Edit has no advertising or built-in analytics and does not send your documents, recent files or preferences to the publisher.

## Files and editing

The editor reads the documents you open, files in folders you choose to browse or search, and local images used by Markdown previews. Text comparisons, conversions and encryption run on your computer. When you choose **Edit with u8Edit** in File Explorer, Windows passes the selected file paths to the editor on your computer.

You choose where to save files. The editor can write a temporary file beside the destination during a save. If you work in a network location or a synchronized folder, the file server or sync provider handles the data according to its own settings. Printing sends the document to your selected printer through Windows. Copying data puts it on the Windows clipboard, where other apps, clipboard history or sync may have access.

Markdown preview and export use the installed Microsoft Edge WebView2 Runtime with a temporary private profile. The preview blocks external page resources. The editor tries to remove that profile when the renderer exits. Exported files can contain local images. Encrypting text does not erase existing copies in undo history, the clipboard or backups.

## Preferences and recent files

u8Edit saves your display language preference, font settings, color theme, tab width and up to 20 recent file paths in your Windows user profile. Paths can contain personal details such as your username. The settings file is readable XML protected by Windows account and file permissions.

- The portable edition uses `%LOCALAPPDATA%\u8Edit\settings.xml`. It can import settings from an older configuration file beside the executable.
- The Store edition uses `%LOCALAPPDATA%\Packages\<package-family>\LocalState\settings.xml`. It can import the portable settings and recent file list once, then maintains its own copy.

You can review the list under **File → Recent files**. Choose **Clear history** to empty it. To reset preferences, close the editor and delete the relevant settings file. If you use both editions, manage each copy separately. These actions leave your documents in place.

## Other services and contact

Windows, the Microsoft Store and WebView2 handle their own updates and diagnostics under Microsoft's settings and [privacy statement](https://privacy.microsoft.com/privacystatement). Opening a website or email link from **Help → About** uses your browser or mail app.

For privacy questions or requests, contact [info@u8edit.com](mailto:info@u8edit.com). If you contact support, the recipient receives your email address and the information you choose to send. Please leave sensitive document contents out of your message.
