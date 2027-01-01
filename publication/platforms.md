# Publication channels and requirements

The [1.7.0 release record](README.md#release-record-for-170) covers the editor, guides, website and privacy policy in 53 locales. Partner Center submission 5 used 50 listing codes and six screenshots per listing. The three exceptions below apply only to Store listings.

## Microsoft Store · MSIX

The current product is `9NLVNH1NRFT0`, category Developer tools, Windows x64. Keep the existing identity, `runFullTrust` justification, support contact, website and policy URL. Product properties, markets, age ratings, package details and the choice to publish are separate from translated listing rows. [Submission checklist](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/create-app-submission) · [Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)

| Item | Rule or working decision |
| --- | --- |
| Name | Use the reserved **u8Edit** title for every column. Required when the listing has no corresponding package language. No localized subtitle or marketing terms in the title. |
| Description | Required plain text, up to 10,000 characters. Use short paragraphs. Put URLs in their dedicated fields. |
| Short description | Optional, up to 1,000 characters. Target fewer than 270 for compact layouts. |
| Features | Optional, up to 20 items of 200 characters each. Use six named items without bullet characters. |
| Changes | Updates can supply up to 1,500 characters. Use the actual target changes. A first submission leaves this blank. |
| Search terms | Up to seven phrases, at most 40 characters each and 21 words in total. Keep local terms relevant to supported tasks. |
| Desktop images | At least one screenshot per listing, up to ten. Six supplied. Use PNG up to 50 MB. Desktop landscape starts at 1366 × 768 and supports 3840 × 2160. Caption limit 200 characters. Keep marketing overlays out of application captures. |
| Optional art | The 300 × 300 app tile is available. Preserve existing poster and square in the archive. Existing logo overrides, banners, trailers and other unedited fields stay outside this draft CSV. |
| Other optional fields | Short title 50, sort and voice titles 255 each, additional copyright 200, additional license terms 10,000, developer 255. Up to 11 minimum and 11 recommended hardware items of 200 characters each. No custom entries invented. |

Sources include [listing fields](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/add-and-edit-store-listing-info), [keywords and legal fields](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/add-additional-information) and [desktop assets](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images). Microsoft can change these limits. Check them against the active product before release.

### Listing codes and fallback

Use the [supported code table](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements#supported-languages) case-insensitively and preserve full BCP 47 tags internally. Retain the current regional columns for French, German and Dutch. The package can use the supported neutral tags for those languages. For actual submission packages, the builder excludes languages flagged in the registry from Windows resource qualifiers. The native Explorer labels, editor catalogs and guides stay available. Local MSIX tests retain every qualifier.

- **Burmese** has no confirmed Store entry. Keep `my` in the application, website, guides, notes and editorial review.
- **Punjabi** in Shahmukhi has `pa-Arab`. Verify Gurmukhi and market coverage separately before considering `pa-IN`. Never reuse the Shahmukhi listing as Gurmukhi.
- **Tagalog** stays `tl`. Review the Filipino market and terminology before considering `fil-PH`. A Windows alias is not permission to change the listing language.
- Omit unresolved columns. The site links to the English Store page in those three cases. Store presentation depends on Microsoft's own matching. The app follows its saved preference or Windows, then uses US English when necessary.

### Safe offline review

[Microsoft import and export instructions](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/import-and-export-store-listings) describe UTF-8 CSV and folder import. The local draft keeps the product's first four columns and field IDs. Each image path includes the root folder name. The default field stays empty. New columns are lowercase Store codes. The draft omits unedited rows. A blank included text cell can clear a value or inherit a default. Trailer rows have special deletion behavior.

Compare every field, language, image and trailer with a fresh export from the active submission before considering any import. Do not copy old submission IDs, tokens, signed URLs or obsolete notes. Importing can immediately change a submission. The offline tools only prepare files.

For 1.7.0, the listings were imported in small batches. Keep features and search terms together with the other text fields when updating a language. Re-export each batch and compare the saved text, image order, captions and retained artwork before submission.

## Other channels

- [GitHub Releases](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository) has a title and Markdown body per release. It has no separate Store-style language fields. Keep one original per tag and link to localized summaries by version. The local output never overwrites a GitHub release or executable.
- The [project website](https://powro79.github.io/u8Edit/) is served from `gh-pages`. Full identifiers, native names, document direction and named scenes work offline. The [public privacy page](https://powro79.github.io/privacy-policies/u8edit/) is served from its own repository.
- No Google Play, Apple App Store, Xbox or mobile distribution target exists in this project. Those platforms are inapplicable to all rows.

## Source index

Each row has a listing, eight release summaries, six desktop screenshots, a guide and a privacy notice. **Listed** identifies a code used in submission 5. **Existing listing** identifies the four codes retained from the previous release and included in that submission.

| Locale | Language | Store | Mapping | Other sources |
| --- | --- | --- | --- | --- |
| [ar](locales/ar.json) | العربية | `ar` | Listed | [Notes](releases/ar.json) · [Guide](../docs/help/ar.md) · [Privacy](privacy/ar.json) · [Images](media/desktop/ar/) |
| [bg](locales/bg.json) | Български | `bg` | Listed | [Notes](releases/bg.json) · [Guide](../docs/help/bg.md) · [Privacy](privacy/bg.json) · [Images](media/desktop/bg/) |
| [bn](locales/bn.json) | বাংলা | `bn` | Listed | [Notes](releases/bn.json) · [Guide](../docs/help/bn.md) · [Privacy](privacy/bn.json) · [Images](media/desktop/bn/) |
| [cs](locales/cs.json) | Čeština | `cs` | Listed | [Notes](releases/cs.json) · [Guide](../docs/help/cs.md) · [Privacy](privacy/cs.json) · [Images](media/desktop/cs/) |
| [da](locales/da.json) | Dansk | `da` | Listed | [Notes](releases/da.json) · [Guide](../docs/help/da.md) · [Privacy](privacy/da.json) · [Images](media/desktop/da/) |
| [de](locales/de.json) | Deutsch | `de-DE` | Existing listing | [Notes](releases/de.json) · [Guide](../docs/help/de.md) · [Privacy](privacy/de.json) · [Images](media/desktop/de/) |
| [el](locales/el.json) | Ελληνικά | `el` | Listed | [Notes](releases/el.json) · [Guide](../docs/help/el.md) · [Privacy](privacy/el.json) · [Images](media/desktop/el/) |
| [en-GB](locales/en-GB.json) | English (United Kingdom) | `en-GB` | Listed | [Notes](releases/en-GB.json) · [Guide](../docs/help/en-GB.md) · [Privacy](privacy/en-GB.json) · [Images](media/desktop/en-GB/) |
| [en-US](locales/en-US.json) | English (United States) | `en-US` | Existing listing | [Notes](releases/en-US.json) · [Guide](../docs/help/en-US.md) · [Privacy](../PRIVACY.md) · [Images](media/desktop/en-US/) |
| [es-419](locales/es-419.json) | Español (Latinoamérica) | `es-419` | Listed | [Notes](releases/es-419.json) · [Guide](../docs/help/es-419.md) · [Privacy](privacy/es-419.json) · [Images](media/desktop/es-419/) |
| [es-ES](locales/es-ES.json) | Español (España) | `es-ES` | Listed | [Notes](releases/es-ES.json) · [Guide](../docs/help/es-ES.md) · [Privacy](privacy/es-ES.json) · [Images](media/desktop/es-ES/) |
| [et](locales/et.json) | Eesti | `et` | Listed | [Notes](releases/et.json) · [Guide](../docs/help/et.md) · [Privacy](privacy/et.json) · [Images](media/desktop/et/) |
| [fa](locales/fa.json) | فارسی | `fa` | Listed | [Notes](releases/fa.json) · [Guide](../docs/help/fa.md) · [Privacy](privacy/fa.json) · [Images](media/desktop/fa/) |
| [fi](locales/fi.json) | Suomi | `fi` | Listed | [Notes](releases/fi.json) · [Guide](../docs/help/fi.md) · [Privacy](privacy/fi.json) · [Images](media/desktop/fi/) |
| [fr](locales/fr.json) | Français | `fr-FR` | Existing listing | [Notes](releases/fr.json) · [Guide](../docs/help/fr.md) · [Privacy](privacy/fr.json) · [Images](media/desktop/fr/) |
| [ga](locales/ga.json) | Gaeilge | `ga` | Listed | [Notes](releases/ga.json) · [Guide](../docs/help/ga.md) · [Privacy](privacy/ga.json) · [Images](media/desktop/ga/) |
| [ha](locales/ha.json) | Hausa | `ha` | Listed | [Notes](releases/ha.json) · [Guide](../docs/help/ha.md) · [Privacy](privacy/ha.json) · [Images](media/desktop/ha/) |
| [hi](locales/hi.json) | हिन्दी | `hi` | Listed | [Notes](releases/hi.json) · [Guide](../docs/help/hi.md) · [Privacy](privacy/hi.json) · [Images](media/desktop/hi/) |
| [hr](locales/hr.json) | Hrvatski | `hr` | Listed | [Notes](releases/hr.json) · [Guide](../docs/help/hr.md) · [Privacy](privacy/hr.json) · [Images](media/desktop/hr/) |
| [hu](locales/hu.json) | Magyar | `hu` | Listed | [Notes](releases/hu.json) · [Guide](../docs/help/hu.md) · [Privacy](privacy/hu.json) · [Images](media/desktop/hu/) |
| [id](locales/id.json) | Bahasa Indonesia | `id` | Listed | [Notes](releases/id.json) · [Guide](../docs/help/id.md) · [Privacy](privacy/id.json) · [Images](media/desktop/id/) |
| [it](locales/it.json) | Italiano | `it` | Listed | [Notes](releases/it.json) · [Guide](../docs/help/it.md) · [Privacy](privacy/it.json) · [Images](media/desktop/it/) |
| [ja](locales/ja.json) | 日本語 | `ja` | Listed | [Notes](releases/ja.json) · [Guide](../docs/help/ja.md) · [Privacy](privacy/ja.json) · [Images](media/desktop/ja/) |
| [ko](locales/ko.json) | 한국어 | `ko` | Listed | [Notes](releases/ko.json) · [Guide](../docs/help/ko.md) · [Privacy](privacy/ko.json) · [Images](media/desktop/ko/) |
| [lt](locales/lt.json) | Lietuvių | `lt` | Listed | [Notes](releases/lt.json) · [Guide](../docs/help/lt.md) · [Privacy](privacy/lt.json) · [Images](media/desktop/lt/) |
| [lv](locales/lv.json) | Latviešu | `lv` | Listed | [Notes](releases/lv.json) · [Guide](../docs/help/lv.md) · [Privacy](privacy/lv.json) · [Images](media/desktop/lv/) |
| [mr](locales/mr.json) | मराठी | `mr` | Listed | [Notes](releases/mr.json) · [Guide](../docs/help/mr.md) · [Privacy](privacy/mr.json) · [Images](media/desktop/mr/) |
| [mt](locales/mt.json) | Malti | `mt` | Listed | [Notes](releases/mt.json) · [Guide](../docs/help/mt.md) · [Privacy](privacy/mt.json) · [Images](media/desktop/mt/) |
| [my](locales/my.json) | မြန်မာဘာသာ | — | No listed code | [Notes](releases/my.json) · [Guide](../docs/help/my.md) · [Privacy](privacy/my.json) · [Images](media/desktop/my/) |
| [nl](locales/nl.json) | Nederlands | `nl-NL` | Existing listing | [Notes](releases/nl.json) · [Guide](../docs/help/nl.md) · [Privacy](privacy/nl.json) · [Images](media/desktop/nl/) |
| [pa-Arab](locales/pa-Arab.json) | پنجابی (شاہ مکھی) | `pa-Arab` | Listed | [Notes](releases/pa-Arab.json) · [Guide](../docs/help/pa-Arab.md) · [Privacy](privacy/pa-Arab.json) · [Images](media/desktop/pa-Arab/) |
| [pa-Guru](locales/pa-Guru.json) | ਪੰਜਾਬੀ (ਗੁਰਮੁਖੀ) | — | Hold for review · `pa-IN` | [Notes](releases/pa-Guru.json) · [Guide](../docs/help/pa-Guru.md) · [Privacy](privacy/pa-Guru.json) · [Images](media/desktop/pa-Guru/) |
| [pl](locales/pl.json) | Polski | `pl` | Listed | [Notes](releases/pl.json) · [Guide](../docs/help/pl.md) · [Privacy](privacy/pl.json) · [Images](media/desktop/pl/) |
| [pt-BR](locales/pt-BR.json) | Português (Brasil) | `pt-BR` | Listed | [Notes](releases/pt-BR.json) · [Guide](../docs/help/pt-BR.md) · [Privacy](privacy/pt-BR.json) · [Images](media/desktop/pt-BR/) |
| [pt-PT](locales/pt-PT.json) | Português (Portugal) | `pt-PT` | Listed | [Notes](releases/pt-PT.json) · [Guide](../docs/help/pt-PT.md) · [Privacy](privacy/pt-PT.json) · [Images](media/desktop/pt-PT/) |
| [ro](locales/ro.json) | Română | `ro` | Listed | [Notes](releases/ro.json) · [Guide](../docs/help/ro.md) · [Privacy](privacy/ro.json) · [Images](media/desktop/ro/) |
| [ru](locales/ru.json) | Русский | `ru` | Listed | [Notes](releases/ru.json) · [Guide](../docs/help/ru.md) · [Privacy](privacy/ru.json) · [Images](media/desktop/ru/) |
| [sk](locales/sk.json) | Slovenčina | `sk` | Listed | [Notes](releases/sk.json) · [Guide](../docs/help/sk.md) · [Privacy](privacy/sk.json) · [Images](media/desktop/sk/) |
| [sl](locales/sl.json) | Slovenščina | `sl` | Listed | [Notes](releases/sl.json) · [Guide](../docs/help/sl.md) · [Privacy](privacy/sl.json) · [Images](media/desktop/sl/) |
| [sv](locales/sv.json) | Svenska | `sv` | Listed | [Notes](releases/sv.json) · [Guide](../docs/help/sv.md) · [Privacy](privacy/sv.json) · [Images](media/desktop/sv/) |
| [sw](locales/sw.json) | Kiswahili | `sw` | Listed | [Notes](releases/sw.json) · [Guide](../docs/help/sw.md) · [Privacy](privacy/sw.json) · [Images](media/desktop/sw/) |
| [ta](locales/ta.json) | தமிழ் | `ta` | Listed | [Notes](releases/ta.json) · [Guide](../docs/help/ta.md) · [Privacy](privacy/ta.json) · [Images](media/desktop/ta/) |
| [te](locales/te.json) | తెలుగు | `te` | Listed | [Notes](releases/te.json) · [Guide](../docs/help/te.md) · [Privacy](privacy/te.json) · [Images](media/desktop/te/) |
| [th](locales/th.json) | ไทย | `th` | Listed | [Notes](releases/th.json) · [Guide](../docs/help/th.md) · [Privacy](privacy/th.json) · [Images](media/desktop/th/) |
| [tl](locales/tl.json) | Tagalog | — | Hold for review · `fil-PH` | [Notes](releases/tl.json) · [Guide](../docs/help/tl.md) · [Privacy](privacy/tl.json) · [Images](media/desktop/tl/) |
| [tr](locales/tr.json) | Türkçe | `tr` | Listed | [Notes](releases/tr.json) · [Guide](../docs/help/tr.md) · [Privacy](privacy/tr.json) · [Images](media/desktop/tr/) |
| [uk](locales/uk.json) | Українська | `uk` | Listed | [Notes](releases/uk.json) · [Guide](../docs/help/uk.md) · [Privacy](privacy/uk.json) · [Images](media/desktop/uk/) |
| [ur](locales/ur.json) | اردو | `ur` | Listed | [Notes](releases/ur.json) · [Guide](../docs/help/ur.md) · [Privacy](privacy/ur.json) · [Images](media/desktop/ur/) |
| [uz-Cyrl](locales/uz-Cyrl.json) | Ўзбекча (кирилл) | `uz-Cyrl` | Listed | [Notes](releases/uz-Cyrl.json) · [Guide](../docs/help/uz-Cyrl.md) · [Privacy](privacy/uz-Cyrl.json) · [Images](media/desktop/uz-Cyrl/) |
| [uz-Latn](locales/uz-Latn.json) | Oʻzbekcha (lotin) | `uz-Latn` | Listed | [Notes](releases/uz-Latn.json) · [Guide](../docs/help/uz-Latn.md) · [Privacy](privacy/uz-Latn.json) · [Images](media/desktop/uz-Latn/) |
| [vi](locales/vi.json) | Tiếng Việt | `vi` | Listed | [Notes](releases/vi.json) · [Guide](../docs/help/vi.md) · [Privacy](privacy/vi.json) · [Images](media/desktop/vi/) |
| [zh-Hans](locales/zh-Hans.json) | 中文（简体） | `zh-Hans` | Listed | [Notes](releases/zh-Hans.json) · [Guide](../docs/help/zh-Hans.md) · [Privacy](privacy/zh-Hans.json) · [Images](media/desktop/zh-Hans/) |
| [zh-Hant](locales/zh-Hant.json) | 中文（繁體） | `zh-Hant` | Listed | [Notes](releases/zh-Hant.json) · [Guide](../docs/help/zh-Hant.md) · [Privacy](privacy/zh-Hant.json) · [Images](media/desktop/zh-Hant/) |
