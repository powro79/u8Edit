# Localization in u8Edit

**View → Language** applies the selected display language immediately. **Use Windows language** removes the manual override. Switching languages keeps the open documents and their undo histories. The portable and packaged editions save their preferences separately after the initial import.

The [offline guides](user-guides.md) cover 53 locales across 47 languages. The Help menu opens the guide for the active interface. Keep the title on the first line, a blank line next and the application summary on the third line. The editor displays the remaining paragraphs as plain text. Keep the original license notices intact.

The [linguistic review for phase 5 (French)](phase-5-linguistique.md) records the changes by locale, the terminology decisions and the remaining questions for human reviewers.

Use the [maintenance procedure (French)](maintenance-localisation.md) to track added, modified and removed source messages across all 53 locales, record review decisions and check for stale translations. The [coverage report](phase-9-bilan.md) describes the local validation and platform exceptions.

## Where to make changes

| File | Responsibility |
| --- | --- |
| [locales.xml](../localization/locales.xml) | One authoritative list of application language tags, aliases, native names, scripts, direction and plural rules in this repository. |
| [strings/en-US.resx](../localization/strings/en-US.resx) | US English reference messages and context comments. A translated catalog uses the canonical tag as its filename in the same folder. |
| [Glossary](../localization/glossary.md) · [Guide](../localization/translation-guide.md) · [Locale notes](../localization/locale-notes.md) | Shared terminology and editorial decisions for the product, documentation, release notes and listing. |
| [Localization.cs](../src/Localization.cs) · [Cardinals.cs](../src/Cardinals.cs) | Language negotiation, resource lookup, regional formatting and nonnegative integer counts. |
| [Preferences.cs](../src/Preferences.cs) | Optional `uiLanguage` in the current XML profile. Omit it for automatic selection. |
| [Publication sources](../publication/README.md) · [Packaging](../store/README.md) | Localized listings, privacy notices, version history, language mapping and media. Compare any proposed change with a fresh Partner Center export before any import. |

This checkout owns the u8Edit registry, matching and plural code, tests, terminology, catalogs and publication data. The editor and publication previews build independently from these files. Changes here never require a synchronized change in another repository.

For a separate, optional comparison of shared conventions when both checkouts are available, run `.\scripts\check-localization-sync.ps1` from the u8Edit root. Supply `-ZeroXEditRoot 'C:\path\to\0xEdit'` if the checkouts are not siblings. This reports differences without writing files. It is outside the build and publication process.

## Language resolution

[Ui.Start](../src/Ui.cs) reads the ordered Windows UI language list and passes it and the saved preference to `UiLocale.Resolve(preference, systemLanguages)`. Files and regional number formats keep their own settings.

1. Prefer a recognized saved language. Otherwise try each system language in order. Match tags case-insensitively and normalize underscores to hyphens.
2. Prefer an exact tag or alias. When a full tag includes an explicit script, match the script before inferring it from a region. Reject incompatible scripts and ambiguous territories for languages with multiple writing systems. A language with a single catalog can serve regional variants, such as `fr-BE` → `fr`.
3. Return `en-US` if no supported preference matches. Use the canonical BCP 47 string for persistence, not the Windows numeric LCID. Resetting the preference removes only the language field. Legacy profiles and the one-time portable-to-Store import continue to work.

| Requested | Selected | Reason |
| --- | --- | --- |
| `es-MX`, `es-AR` | `es-419` | Latin American Spanish alias |
| `en-AU`, `en` | `en-GB`, `en-US` respectively | Regional alias and default for bare English |
| `pt-BR`, `pt` | `pt-BR`, `pt-PT` respectively | Explicit Brazilian Portuguese and project default |
| `pa-PK`, `pa-IN` | `pa-Arab`, `pa-Guru` respectively | Different scripts and text directions |
| `zh-HK`, `zh-Hans-HK` | `zh-Hant`, `zh-Hans` respectively | Explicit writing system takes precedence |
| `uz-Cyrl-UZ`, `uz` | `uz-Cyrl`, `uz-Latn` respectively | Explicit script and project default |

Only `ar`, `fa`, `pa-Arab` and `ur` have `dir="rtl"`. Direction applies to interface text. Preserve the logical order of technical values, paths and edited data. Keep the document language, spelling dictionary and Markdown content independent from the display language.

## Catalog contract

Use string-only ResX files and stable, case-sensitive keys such as `Explorer.EditWith`. Use `xml:space="preserve"`. Document argument types and context in `comment`. Keep command IDs, persisted theme values and protocol strings independent from labels.

```csharp
var locale = UiLocale.Resolve(null, "fr-BE");
var text = new LocalizedText(locale);
string busy = text["Settings.Busy"];
string command = text.Format("Explorer.EditWith", "u8Edit");
string results = text.Count("Search.Matches", 23);
```

Only the reference and the requested catalog are read. A missing catalog, missing entry or whitespace-only translation falls back to the English source. An unknown source key or missing reference catalog raises `MissingManifestResourceException`. A stale translation cannot introduce a new source key. The format provider is the user's current regional culture. Language selection never changes it.

`Count` uses nonnegative integers and suffixes such as `.one`, `.two`, `.few`, `.many` and `.other`, including `.zero` where required. Provide all reachable categories for the target language, even if English lacks them. The lookup recomputes the English category on fallback. The rule identifiers in XML refer to [Unicode CLDR 49 cardinal rules](https://www.unicode.org/cldr/charts/49/supplemental/language_plural_rules.html) for ordinary counts. Decimals, ordinals and compact numbers are outside this helper.

The [localization tests](../tests/LocalizationTests.cs) illustrate a two-count sentence with the synthetic key `Scope`. For two matches in one document in English, the suffix is `.other.one`. Append the categories in argument order, even if a translator puts `{1}` before `{0}`. A missing combination falls back as a whole sentence. The current production counters take a single number. Extend the validator and the incremental review of plural families before introducing a two-count resource.

## Windows integration

[Build.ps1](../store/Build.ps1) expands the [package template](../store/AppxManifest.xml) at build time. It indexes each guide summary as `ms-resource:AppDescription` under an explicit `language-<tag>` qualifier and adds the languages to the generated manifest. Windows selects the description independently of a manual editor preference. Distribution platform listings are managed separately.

The packaged [Explorer command](../store/ExplorerCommand.cpp) uses the Windows UI language list and a native table generated from `Explorer.EditWith`. The portable command takes the current editor language when the user adds or updates it. Run the same command again after a language change to refresh its label.

## Build and verification

See the [visual and functional review (French)](phase-7-visuelle.md) for the off-screen WPF checks, gallery comparisons, locale coverage and limitations.

The [offline validation guide (French)](validation.md) covers the source checks, reports and reviewed exceptions. Run `.\scripts\validate.ps1` for a standalone pass. The test profiles run these checks and the validator regression tests with Python 3.10 or later before compilation.

Run `.\build.ps1 -Test` from the repository root in PowerShell. [Localization tests](../tests/LocalizationTests.cs) cover the registry, language selection, script conflicts, reference resources, plural boundaries and fallback. The regular profile tests exercise persistence and separation of the two editions. To check the local x64 package and native Explorer handler, run `.\store\Build.ps1 -LocalTest -Test` with the [Store build prerequisites](../store/README.md). These commands do not publish anything.

MSBuild embeds `localization/locales.xml` and compiles each ResX into `localization/<tag>.resources` in the executable. The explicit logical names and `WithCulture=false` keep languages together in the portable file. The PowerShell build calls MSBuild, which also embeds the editor dependencies. Generated files belong under `obj/` or `bin/`. Never rely on sidecar catalogs.

## Adding a locale or message

1. For a locale, add a unique tag, native name, script, applicable aliases, direction and plural rule in the registry. Check all aliases for collisions. Update the locale notes, coverage expectations and matching tests. Add a new plural rule only if the existing rules do not fit.
2. For a message, update the English value and comment first. Check each affected language against the previous source revision and keep unrelated entries unchanged. For new translated resources, use `localization/strings/<tag>.resx`. No project-file edit is needed. Run both a technical and linguistic review before considering coverage complete.
3. Keep release readiness separate from registration. The optional `listing` attribute records a regional Store code, with the canonical tag as a starting point otherwise. `store="review"` marks `pa-Guru` and `tl` for review of their candidates, and `store="unlisted"` records the lack of a confirmed mapping for `my`. A candidate never creates an automatic application alias or authorizes an export. Recheck the [Microsoft language table](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements#supported-languages) and the official export. Keep the existing listing texts, image order and privacy links until explicitly approved changes are ready.
