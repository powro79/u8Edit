# u8Edit publication sources

**Local release candidate · 1.7.0.** The multilingual build is under review. The [public Store product](https://apps.microsoft.com/detail/9NLVNH1NRFT0) and [GitHub download](https://github.com/powro79/u8Edit/releases/tag/v1.6.0) still describe 1.6.0 with an English interface. Run `py -3 publication/prepare.py export --platform all --version 1.7.0` for the numbered candidate. The [phase 10 report](../docs/phase-10-publication.md) records the release checks and open decisions.

## Preview offline

For a selected platform, version or language group, use [the local export and comparison workflow](phase-8.md). `py -3 publication/prepare.py plan --platform all --version unreleased` runs strict checks and simulates all 53 localizations. Replace `plan` with `export` to create a new folder with an interactive `index.html`. Neither command contacts a service. The full preview below remains available.

Run `.\scripts\validate.ps1` at the repository root to check the source files, images, Store fields and in-memory pages. The [validation guide (French)](../docs/validation.md) explains the reports and exclusions.

From this repository root, use Python 3.10 or later with the standard library. The checked-in media allow a preview without running the editor or consulting another repository.

```powershell
py -3 publication/build.py
```

Open `bin/Publication/site/index.html` or `bin/Publication/site/fr.html`. Use the native language list, gallery, version history, guide and draft policy. Store, GitHub, support and published policy links are external. Pages, images, styles and scripts load locally. A preview label separates the next interface from the language of the current download.

| Generated under `bin/Publication/` | Use |
| --- | --- |
| `coverage.csv` | All 53 locale codes, native names, Store mapping or exception, page and screenshot count. |
| `review/<tag>.json` | Named fields and paths to the local images, including the three editorial exceptions. |
| `site/` | One HTML page per full BCP 47 identifier. US English uses `index.html`. Existing `fr.html`, `nl.html` and `de.html` paths remain valid. |
| `github/<version>/<tag>.md` | Localized summaries by released version and separate unreleased drafts. |
| `u8Edit-draft/` | Offline simulation of a Partner Center folder, with 50 columns, relative asset paths and a common app tile. |

These files are disposable. Edit the sources below. The builder does not contact a service, install anything, sign packages, create releases, import a CSV or publish pages. Never import this review folder as a test. Partner Center can save imported changes immediately.

## Where to edit

| Source | Responsibility |
| --- | --- |
| [Product](product.json) | Reserved name, publisher, platform, URLs, contact, paths, latest published version and stable scene order. Keep **u8Edit** unchanged. |
| [Registry](../localization/locales.xml) · [Terminology](../localization/glossary.md) · [Language notes](../localization/locale-notes.md) | Language names, writing direction and Store decisions. The application and website use the same local registry. |
| [Source listing](locales/en-US.json) · [French example](locales/fr.json) | Short description, long paragraphs in reading order, named features, seven search terms, scene captions, slogan and site labels. The Store and website share copy. The website alone uses the slogan. |
| [Release notes](releases/) · [Unreleased changes](releases/unreleased.json) | Each locale has seven version keys. Keep the published history intact. Draft copy about language selection and offline help has no invented version or release date. |
| [English privacy policy](../PRIVACY.md) · [Localized policies](privacy/) | One active English source and 52 localized drafts. Render menu tokens, contact and Windows paths from maintained data. |
| [Guide index](../docs/user-guides.md) · [Catalogs](../localization/strings/) | Reuse the in-app guides, command labels, language selector and gallery actions. Context menu commands depend on the language of Windows. |
| [Store fields](store-fields.csv) · [Certification](../store/Listing.md) | Only field names, IDs, types and empty default cells from the earlier product export. Reviewer instructions and restricted capability rationale stay outside customer copy. |
| [Website](site/) · [Builder](build.py) | Responsive local preview, keyboard navigation, right-to-left layouts, image alternatives and locale-specific outputs. |
| [Original GitHub releases](history/github/) · [Historical notices](history/privacy-2026-12-25/) · [Store differences](history/store-1.6.0.json) | Historical records only. Original download instructions, checksums and version-specific menu names belong to those releases. |

Use `{explorer}` for the packaged command. Policies also use `{recent}`, `{clear}`, `{about}` and `{contact}`. Keep `{version}` in the website heading. Use the exact scene identifiers for captions. Update each translation directly from the English reference in its functional context. Preserve the distinction between encoding and encryption. See the [translation guide](../localization/translation-guide.md).

## Desktop visuals

Use `.\publication\Capture.ps1 -Language fr,ar -Review` after building to inspect a separate set in `bin/Visual/gallery/` without replacing the source PNGs. See the [visual review (French)](../docs/phase-7-visuelle.md) for the menu comparisons, contact sheets and local browser checks.

The [media directory](media/) contains one set of text-free or brand-only artwork for all languages. The 300 × 300 tile is used in the review CSV. The archived 720 × 1080 poster and 1080 × 1080 square preserve existing artwork. The Windows icon remains in [assets](../assets/u8Edit.ico). No separate mobile, Xbox, video or banner campaign was identified.

Six PNGs per tag in `media/desktop/<tag>/` show the editor with synthetic field notes, log entries and JSON. The editing examples stay identical so users can compare views. The menus, controls, status and captions follow the locale. The order is Markdown, encoding report, comparison, regex results, split JSON and dark preview. US English swaps comparison and dark preview to preserve the published gallery. Captions and alt text always follow the scene.

To renew captures on a Windows desktop with .NET Framework 4.8, Visual Studio build tools and WebView2, build the local editor first. The harness uses its own profile in `obj/` and renders WPF content plus the native WebView2 preview. It reads no user documents.

```powershell
.\build.ps1
.\publication\Capture.ps1 -Language fr,ar
py -3 publication/build.py
```

Omit `-Language` for all 53. Use `-Resume` only during an interrupted run of the same build. Check the actual dialog, text direction, glyphs, both JSON panes and preview contents before accepting a new image. The current images are 1732 × 1078. Retain the source images with their locale and scene. Ignore generated copies in `bin/`.

## Published baseline and limits

On 1 January 2027 the four public pages matched the earlier verified short and long descriptions, six features and six captions per language. The public notes described 1.6.0. The archive's 1.5.0 notes are retained separately. The seven terms per language match the previously verified export. Public pages do not expose saved search terms. No signed-in export, new submission or import was performed in this phase.

- [United States](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=en-US&gl=US) · [France](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=fr-FR&gl=FR) · [Netherlands](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=nl-NL&gl=NL) · [Germany](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=de-DE&gl=DE).
- [www.u8edit.com](https://www.u8edit.com) redirected to the project repository. The local website is a preview. Support uses the existing email and guides. There is no separate FAQ, subtitle or custom terms page. Preserve [MIT and third-party notices](../README.md#license).
- The [published policy](https://powro79.github.io/privacy-policies/u8edit/) is dated 25 December 2026. Preserve its public address and `#en`, `#fr`, `#nl` and `#de` links. The new drafts include the saved display language, printing and localized menu names. No effective date is assigned to them. **Legal and native-language review are pending.** Do not update the legal host from this preview.
- See [platform requirements and exceptions](platforms.md). Before any authorized submission, compare with a fresh product export, verify the release build and check current platform requirements.
