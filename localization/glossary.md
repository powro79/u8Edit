# u8Edit terminology

Use these meanings in the interface, accessibility labels, documentation, release notes and Microsoft Store copy. The source language is US English. Consult the [translation guide](translation-guide.md) before choosing a local term. Record a market-specific decision here with its locale, context and reviewer when it resolves a recurring ambiguity.

## Shared vocabulary

| Source term | Meaning in this editor | Translation constraint |
| --- | --- | --- |
| File / document | A file has a path on disk. A document can be new or contain edits that have not been saved. | In a warning, identify the copy that would be replaced. |
| Tab / active tab | The tab selects a document. Scrolling the strip can reveal more tabs without selecting one. | Distinguish the control from the Tab key and a tab character. |
| Selection / caret | A highlighted range / an insertion position. | State the scope of an action when the selection is empty. |
| Modified / saved | The current document differs from or matches the saved revision. | “Modified” does not by itself mean the file on disk changed. |
| Save as / overwrite | Choose a destination / replace existing data at that destination. | Preserve the question, target and explicit consequence of confirmation. |
| Recent files / clear history | A list of up to 20 local file paths. Clearing the list leaves the files intact. | Avoid words suggesting that documents or their contents will be deleted. |
| Find / match / replace all | Search action / one result / apply a replacement in the stated scope. | Keep matches distinct from files, bytes and occurrences skipped. |
| Undo / redo | Reverse or reapply an edit. | Use the same verbs on the menu, in help and in accessibility labels. |
| Color theme / palette | A named group of display colors. | Localize the label only. Preserve the stored theme name and palette key. |
| File Explorer / Edit with {0} | A Windows shell command with the product name as argument. | Follow localized Windows terminology. Match the actual command in each edition. |
| Portable edition / Microsoft Store edition | The standalone executable / the packaged desktop app. | Their preferences are separate after the initial import. Keep instructions specific to the edition. |

## u8Edit vocabulary

| Source term | Meaning in this editor | Translation constraint |
| --- | --- | --- |
| Encoding / code page / BOM | Mapping between text and bytes / Windows encoding number / byte order mark. | Reopening decodes the file again. Changing save encoding targets a future save. |
| Unsupported character | A character the chosen encoding cannot represent. | Name the encoding. State when the file was left unchanged. |
| Line ending / mixed | Terminator for a line / more than one terminator style in a document. | Preserve CRLF, LF and CR. Do not equate mixing with corruption. |
| Code point / Unicode name | Numeric character identifier / official name from the embedded database. | Translate surrounding labels. Preserve the identifier and normative Unicode name. |
| Split editor / compare files | Two views of the same document / two revisions shown for comparison. | A split shares edits. A comparison can include unsaved text. |
| Tail mode | Follow new data in a saved file, including log rotation, in a read-only view. | Use the established local term for following a growing log. |
| Regular expression / replacement group | Search pattern / reference to captured text. | Preserve `$1`, `${name}` and `$$` literally. Folder search is read-only. |
| Markdown preview / export | Render a document beside the editor / produce HTML or PDF. | Keep the Microsoft Edge WebView2 Runtime requirement. Distinguish source text from rendered output. |
| Spelling dictionary | An installed Windows dictionary for checking text. | Interface language and document language are independent. |
| Encrypt / decrypt / authentication tag | Transform a range / recover text / separate authentication value. | Preserve warnings, units and the distinction between ciphertext, tag and key. Request specialist review. |
| Password / raw key / salt / nonce / IV | Different inputs and parameters to the chosen operation. | Preserve which inputs are secret and which values must be saved. Do not translate technical values or clipboard formats. |

## Protected content

- Keep **u8Edit**, `u8Edit.exe`, Microsoft Store, Windows, the publisher's name, URLs, email addresses, filenames supplied by users and identifiers intact.
- Keep shortcuts, extensions, encoding identifiers, paths, format specifiers, registry keys, configuration names, command IDs, package identities and GUIDs intact. Translate the human-readable part of a file filter only.
- Keep `UTF-8`, `U+00A0`, `JSON`, `XML`, `Markdown`, `Mermaid`, `WebView2`, `HTML`, `PDF`, `Base64`, `AES-256-GCM`, `PBKDF2` and other algorithm identifiers intact.
- Keep the original legal notices and license texts. A localized explanation may accompany them after review.
