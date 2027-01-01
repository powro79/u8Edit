# Datenschutzerklärung

Gültig ab · 2026-12-25

**Microsoft Store und portable Windows-Version**

Sie können u8Edit ohne Konto nutzen. Der Editor enthält weder Werbung noch integrierte Analysewerkzeuge und übermittelt keine Dokumente, Einstellungen oder zuletzt verwendeten Dateipfade an den Herausgeber.

## Ihre Dateien

Der Editor liest geöffnete Dokumente, Dateien in Ordnern, die Sie anzeigen oder durchsuchen, und lokale Bilder für die Markdown-Vorschau. Textvergleich, Konvertierung und Verschlüsselung erfolgen auf Ihrem Computer.

Mit „Edit with u8Edit“ übergibt der Windows-Explorer die ausgewählten Pfade an den Editor auf Ihrem Computer. Sie bestimmen den Speicherort. Beim Speichern kann neben der Zieldatei eine temporäre Datei entstehen. Für Netzlaufwerke und synchronisierte Ordner gelten die Einstellungen des Servers oder des Synchronisierungsdienstes. Andere Apps, der Zwischenablageverlauf oder die Synchronisierung können auf Daten zugreifen, die Sie in die Windows-Zwischenablage kopieren.

Markdown-Vorschau und Export verwenden Microsoft Edge WebView2 mit einem temporären privaten Profil. Die Vorschau blockiert externe Ressourcen. Der Editor versucht, das Profil nach dem Beenden der Rendering-Engine zu entfernen. Exporte können lokale Bilder enthalten. Durch das Verschlüsseln von Text werden frühere Kopien im Bearbeitungsverlauf, in der Zwischenablage oder in Sicherungskopien nicht gelöscht.

## Einstellungen und zuletzt verwendete Dateien

Der Editor speichert Schriftart, Farbschema und Tabulatorbreite und bis zu 20 zuletzt verwendete Dateipfade im Windows-Benutzerprofil. Die Pfade können Ihren Benutzernamen enthalten. Windows schützt die lesbare XML-Datei durch Konto- und Dateiberechtigungen.

- Portable Version · `%LOCALAPPDATA%\u8Edit\settings.xml` Diese Version kann Einstellungen aus einer älteren Konfigurationsdatei neben der ausführbaren Datei übernehmen.

- Microsoft Store · `%LOCALAPPDATA%\Packages\<package-family>\LocalState\settings.xml`

Die Store-Version kann Einstellungen und die Liste der zuletzt verwendeten Dateien einmalig aus der portablen Version importieren. Danach führt jede Version eine eigene Kopie. Wählen Sie in jeder Version File → Recent files und dann Clear history, um die Liste zu leeren. Um die Einstellungen zurückzusetzen, schließen Sie den Editor und löschen Sie die entsprechende Einstellungsdatei. Ihre Dokumente bleiben erhalten.

## Weitere Dienste und Kontakt

Windows, der Microsoft Store und WebView2 verwalten Updates und Diagnosedaten gemäß Ihren Einstellungen und der [Datenschutzerklärung von Microsoft](https://privacy.microsoft.com/de-de/privacystatement). Links unter Help → About öffnen Ihren Browser oder Ihr E-Mail-Programm.

Fragen und Anliegen richten Sie bitte an [info@u8edit.com](mailto:info@u8edit.com). Der Empfänger erhält Ihre E-Mail-Adresse und die mitgeteilten Informationen. Bitte senden Sie keine vertraulichen Dokumentinhalte.
