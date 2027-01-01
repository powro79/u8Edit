# Translation guide

This guide applies to the app, its accessible names, help, Store listing, screenshots and release notes. Write for someone editing a real file who needs to know what a command will change.

- Use the [glossary](glossary.md) for concepts and protected terms.
- Check [editorial notes by locale](locale-notes.md) for address, writing system and market-specific choices. Review each regional and script variant on its own.
- See [localization architecture](../docs/localization.md) for the file format and fallback rules.

## Write for the action

Use US English as the reference. Read the control, command handler, default response and possible failure paths before translating. The preferred register is direct, calm and professional. Follow the local conventions for politeness, punctuation and capitalization.

| Surface | Editorial rule |
| --- | --- |
| Menu or button | Use the shortest unambiguous action. Retain the distinction between an immediate action and one that prompts for more information. |
| Status or progress | Put the changing value where it reads naturally. Include the unit and distinguish the active document, selection and files on disk. |
| Warning | State the affected item, what will change or be lost, and how to cancel or recover. Preserve conditions such as “only”, “may” and “before”. |
| Error | Describe what failed, whether the original data is intact and a safe next action when known. Keep an external diagnostic separate from authored guidance. |
| Accessibility | Give an icon-only button an action and object. Avoid relying on shape or color. Keep names consistent with visible labels. |
| Help and screenshots | Match the exact shipped command names and shortcuts. Use synthetic example documents. Translate captions and alternative text independently of user content. |
| Store and release notes | Start with a concrete task the shipped build supports. Use search terms natural to that market. Preserve edition and runtime requirements. Check each release note against the actual change. |

## Resource contract

1. Translate directly from `en-US`. Reuse a previous translation only after checking its meaning and context. Keep the stable, case-sensitive key. Give ambiguous senses separate keys even when English uses the same word.
2. Keep complete messages together. Use positional .NET arguments such as `{0}` and `{1:N0}`. Move them to suit the language while preserving each index, alignment, format and intended repetition. Escape literal braces as `{{` and `}}` in formatted messages. Write a resource comment explaining each argument and any space constraint.
3. Use the locale’s cardinal categories for counts. Check zero, one, two, teens and large values. A grammatical category may need its own sentence. Keep the unit in the sentence. Avoid assembling a word by appending an English plural ending.
4. Save as UTF-8. Preserve intentional newlines, whitespace, XML escapes and structured separators such as the filter divider `|`. Keep literal `&` and `_` distinct from access keys. Review access-key collisions within each menu. Never change the key binding behind a displayed shortcut.
5. Keep UI language separate from the user’s regional formats. Do not translate bytes, code, arguments, URLs, paths or typed content. For RTL, isolate technical spans in the presentation layer. Do not insert direction controls into copied text or file data.

## Review a change

Review the complete source sentence and the translated UI in a separate pass. Compare the app, guide, Store listing and release notes for the same action. Check the narrowest applicable window, mixed scripts, an empty selection and a long filename. If a translation needs a shorter wording, preserve the warning and adjust the layout where necessary.

Record unresolved terms with the locale, source key, context, proposed wording and reviewer status. Escalate privacy, license and security wording to a qualified reviewer before publication. Keep the status of machine-assisted drafting, independent linguistic review and native review separate. Never claim a review that did not occur.
