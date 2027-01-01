# u8Edit publication sources

Generate the [standalone policy](policy.py) with `python publication/policy.py` from the project root. Compare the HTML and icon under `bin/Publication/policy` with the u8edit directory of the shared privacy repository. Verify all 53 language links, the effective date, and any changes to local storage or third-party services. The product domain redirects to GitHub. Keep promotional previews offline.

**[u8Edit 1.7.1](https://github.com/powro79/u8Edit/releases/tag/v1.7.1) · 1 January 2027.** The portable and Store editions include the editor and offline guide in 53 locales. The [privacy policy](https://powro79.github.io/privacy-policies/u8edit/) uses the same language registry. See [release checks](../docs/release-checks.md) for the package hashes and Store comparison.

## Preview offline

For a selected platform, version or language group, use [the local export and comparison workflow](phase-8.md). `py -3 publication/prepare.py plan --platform all --version 1.7.1` runs strict checks and simulates all 53 localizations. Replace `plan` with `export` to create a new folder with an interactive `index.html`. Neither command contacts a service. The full preview below remains available.

Run `.\scripts\validate.ps1` at the repository root to check the source files, images, Store fields and in-memory pages. The [validation guide (French)](../docs/validation.md) explains the reports and exclusions.

From this repository root, use Python 3.10 or later with the standard library. The checked-in media allow a preview without running the editor or consulting another repository.

```powershell
py -3 publication/build.py
```

Open `bin/Publication/site/index.html` or `bin/Publication/site/fr.html`. Use the native language list, gallery, version history, guide and privacy notice. Store, GitHub, support and published policy links are external. Pages, images, styles and scripts load locally. The local preview keeps `noindex` and links to the published executable.

| Generated under `bin/Publication/` | Use |
| --- | --- |
| `coverage.csv` | All 53 locale codes, native names, Store mapping or exception, page and screenshot count. |
| `review/<tag>.json` | Named fields and paths to the local images, including the three editorial exceptions. |
| `site/` | One HTML page per full BCP 47 identifier. US English uses `index.html`. Existing `fr.html`, `nl.html` and `de.html` paths remain valid. |
| `github/<version>/<tag>.md` | Localized summaries by released version. Drafts appear only when new notes exist. |
| `u8Edit-draft/` | Offline simulation of a Partner Center folder, with 52 columns, relative asset paths and a common app tile. |

These files are disposable. Edit the sources below. The builder does not contact a service, install anything, sign packages, create releases, import a CSV or publish pages. Never import this review folder as a test. Partner Center can save imported changes immediately.

## Where to edit

| Source | Responsibility |
| --- | --- |
| [Product](product.json) | Reserved name, publisher, platform, URLs, contact, paths, latest published version, privacy effective date and stable scene order. Keep **u8Edit** unchanged. |
| [Registry](../localization/locales.xml) · [Terminology](../localization/glossary.md) · [Language notes](../localization/locale-notes.md) | Language names, writing direction and Store decisions. The application and website use the same local registry. |
| [Source listing](locales/en-US.json) · [French example](locales/fr.json) | Short description, long paragraphs in reading order, named features, seven search terms, scene captions, slogan and site labels. The Store and website share copy. The website alone uses the slogan. |
| [Release notes](releases/) · [Unreleased changes](releases/unreleased.json) | Nine releases per locale, from 1.0.0 to 1.7.1. Keep the published history intact. The draft file retains the translated preview badges. Add a new `note` in every locale before exporting `unreleased`. |
| [English privacy policy](../PRIVACY.md) · [Localized policies](privacy/) | One English source and 52 localized notices. Render menu tokens, contact and Windows paths from maintained data. |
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

## Release record for 1.7.0

| Channel | Verified on 1 January 2027 |
| --- | --- |
| [GitHub](https://github.com/powro79/u8Edit/releases/tag/v1.7.0) | Tag `v1.7.0` points to [21423f9](https://github.com/powro79/u8Edit/commit/21423f98b8ce9faaab746851dbb084169c26a925). The [archived release](history/github/v1.7.0.md) contains the download instructions and all 53 summaries. The published `u8Edit.exe` has SHA-256 `dbead8647a73af04cf58997f44225f87a664e32c9fa8825e436f5b3dde0e536d`. |
| [Microsoft Store](https://apps.microsoft.com/detail/9NLVNH1NRFT0) | Submission 5 included 50 listings and 300 desktop screenshots. The final Partner Center export matched 1,150 text fields. The public catalog returned the x64 package `1.7.0.0` in France, Belgium, the United States and Japan. Some web listings still showed earlier notes at the time of the check. |
| Website | The GitHub Pages site has been removed. The 53 pages and 318 screenshots remain available for offline preview. The existing domain redirects to the project repository. |
| [Privacy](https://powro79.github.io/privacy-policies/u8edit/) | All 53 notices take effect on 1 January 2027. They cover both Windows editions, including the saved language, local settings, recent files, printing, clipboard and Markdown preview. |

The [language table](platforms.md) records the current 52 mappings. Check a fresh Partner Center export before any future import.

## Rebuild the privacy page offline

Run `py -3 publication/policy.py` at the repository root. Open `bin/Publication/policy/index.html` and check the language selector, contact, effective date and right-to-left layouts. Each language also works without JavaScript via an anchor, for example [French](https://powro79.github.io/privacy-policies/u8edit/#fr) or [Arabic](https://powro79.github.io/privacy-policies/u8edit/#ar). Keep the original `#en`, `#fr`, `#nl` and `#de` links.

The generator writes only local output. The [privacy repository](https://github.com/powro79/privacy-policies/tree/main/u8edit) serves its own static `index.html` and `icon.png`. Review and publish its files separately. Neither repository needs a checkout of the other to build or serve its content. Technical checks do not establish legal compliance or independent native-language review.
