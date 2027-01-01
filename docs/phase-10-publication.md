# u8Edit 1.7.0 · Préparation à la publication

> **Archive de préparation.** Les constats, commandes et décisions ci-dessous correspondent aux sources du [tag v1.7.0](https://github.com/powro79/u8Edit/tree/v1.7.0), avant les publications. Consulter le [bilan de publication](../publication/README.md#release-record-for-170) pour l’état des quatre destinations et le [guide des exports](../publication/phase-8.md) pour les commandes actuelles.

**1er janvier 2027 · Version candidate locale.** Les contrôles techniques ont réussi. La publication reste en attente d’une autorisation explicite. Aucun envoi Git, tag de version, brouillon distant, import, soumission Store, mise en ligne du site ou changement de politique publique n’a été effectué.

La version `1.7.0` suit la série mineure du produit et introduit la sélection de langue et l’aide hors ligne. Les fichiers Windows et les deux MSIX sont en `1.7.0.0`. L’identité d’assembly reste `1.0.0.0`. La [release publique v1.6.0](https://github.com/powro79/u8Edit/releases/tag/v1.6.0) reste la référence de `latestPublished` et du téléchargement présenté dans les pages de prévisualisation.

## Fichiers à examiner

Le dossier local `bin/Candidates/1.7.0/` contient uniquement les quatre éléments ci-dessous. Les empreintes identifient les fichiers testés. Une recompilation peut produire des octets différents et nécessite de nouvelles vérifications.

| Fichier | Destination prévue | Taille en octets |
| --- | --- | ---: |
| `u8Edit.exe` | Téléchargement portable pour Windows | 15 430 656 |
| `u8Edit-1.7.0.0-x64-Submission.msix` | Paquet x64 non signé pour Partner Center | 6 497 062 |
| `release.md` | Proposition de corps GitHub, instructions et 53 résumés | 9 568 |
| `SHA256SUMS.txt` | Empreintes des trois fichiers | 255 |

```text
dbead8647a73af04cf58997f44225f87a664e32c9fa8825e436f5b3dde0e536d  u8Edit.exe
93f765636178572581925aee9c2fa14b3e1a02db8fa28169470219ead5700bd5  release.md
ce62c5dc15be74e116d2553df3d68e767d0d76f8b34a6d19a28f5b296edd7b8d  u8Edit-1.7.0.0-x64-Submission.msix
```

Le dossier `bin/Publication/exports/u8Edit-1-7-0/` contient `index.html`, les écarts publics dans `comparison.json`, les 53 fiches de relecture, les pages, les notes et les captures. `u8Edit-draft/listings.csv` contient 30 champs pour 50 langues. Les copies générées, les références téléchargées et les paquets restent ignorés par Git. Le paquet `LocalTest` utilise une autre identité et reste séparé.

## Vérification de la version candidate

| Contrôle | Constat |
| --- | --- |
| [Suivi incrémental](maintenance-localisation.md) | Aucune différence de traduction par rapport à `9b7e31f`. La relecture linguistique et les réserves du [bilan de phase 9](phase-9-bilan.md) restent applicables. |
| Application | 53 localisations, 47 langues, 16 576 valeurs et 53 guides. Zéro erreur ou avertissement du validateur strict. 40 tests Python réussis, y compris les contrôles de version candidate, de comparaison partielle et de blocs MSIX altérés. |
| Compilation et interface | 695 contrôles standard et 939 avec interface, ensembles qui se recouvrent. Deux tests de la commande Explorer ont réussi lors de la production des paquets. |
| WPF et visuels | 21 314 contrôles des 53 interfaces, 403 contrôles de pseudo-localisation et 494 122 occurrences de glyphes. Zéro échec. Les six scènes de chaque langue ont été comparées aux rendus. Les 318 images du site correspondent aux sources. |
| Web | 159 affichages des pages sur trois largeurs, avec légendes, clavier et agrandissement. 106 affichages de l’index de comparaison sur deux largeurs. Les 787 fichiers et les 4 298 références HTML locales ont été vérifiés. |
| Distribution | L’EXE portable est identique octet pour octet dans les deux MSIX. Chaque paquet a passé le contrôle de ses 277 blocs, de ses langues, de l’identité attendue, de `runFullTrust`, du chargeur WebView2 x64 et de la présence du composant Explorer. Les descriptions Windows extraites de `resources.pri` correspondent aux résumés des guides, 50 pour la soumission et 53 pour le test. |
| Non réalisé | Installation des paquets, certification Windows, contrôle complet des interactions physiques et de l’accessibilité, validation par des locuteurs natifs et visa juridique. Les contrôles locaux ne préjugent pas de l’acceptation par Microsoft. |

## Rapprochement des publications

**GitHub.** La lecture publique de la dernière release a retourné `v1.6.0`. Le corps correspond à l’original archivé après normalisation des fins de ligne. L’empreinte publique de l’ancien EXE correspond à celui du MSIX 1.6.0 conservé localement. Les liens historiques et les sept versions publiées sont conservés. [Release v1.6.0](https://github.com/powro79/u8Edit/releases/tag/v1.6.0)

**Microsoft Store.** Les données visibles du produit `9NLVNH1NRFT0` ont été lues sans authentification. Sur les quatre fiches distinctes, 64 textes ont été comparés après normalisation des fins de ligne. Il s’agit du titre, des deux descriptions, des nouveautés, de six fonctions et de six légendes par langue. Les 50 concordances et 14 différences figurent dans l’aperçu. Ces différences décrivent les changements proposés, sans modification à distance.

| Fiche | Différences avec le texte public |
| --- | --- |
| [États-Unis](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=en-US&gl=US) | Description courte, description longue et nouveautés |
| [France](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=fr-FR&gl=FR) | Description longue et nouveautés |
| [Pays-Bas](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=nl-NL&gl=NL) | Les deux descriptions, les nouveautés et la deuxième fonctionnalité |
| [Allemagne](https://apps.microsoft.com/detail/9nlvnh1nrft0?hl=de-DE&gl=DE) | Les deux descriptions, les nouveautés, la première fonctionnalité et la deuxième légende |

Dans les 27 autres réponses exploitables, la description longue est celle de la fiche en anglais américain. Les 22 autres lectures ont reçu une réponse HTTP 403 ou 451. La langue demandée et le marché ne prouvent pas l’existence d’une traduction publiée. Le rapport classe 105 éléments à vérifier, soit 49 localisations sans référence distincte et, pour les quatre autres, sept termes de recherche et sept images par fiche. L’absence de texte distinct dans cette lecture ne vaut pas absence de fiche. La soumission authentifiée, ses éventuelles variantes, les mots-clés et les images d’origine restent à comparer avec un export récent de Partner Center. Aucun jeton Store n’a été utilisé.

**Codes linguistiques.** La table Microsoft a été comparée sans tenir compte de la casse aux 53 identifiants internes et aux codes de fiche prévus. Les 50 correspondances retenues y figurent. Le birman `my` n’y apparaît pas. Pour le pendjabi, `pa-Arab` est explicite et `pa-IN` est répertorié, mais `pa-Guru` ne l’est pas. Pour le tagalog, `fil-PH` figure sous le filipino et `tl` est absent. La lecture complémentaire pour `fil-PH` a reçu un refus HTTP 403. Les deux candidats requièrent une décision éditoriale et une vérification dans le produit. Aucune conversion automatique n’est faite. [Langues de publication MSIX prises en charge](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements#supported-languages)

**Site et confidentialité.** Le [site u8Edit](https://www.u8edit.com) redirige vers le dépôt GitHub. Les pages HTML du lot restent des aperçus locaux avec `noindex`. Les quatre textes visibles de la [politique publique](https://powro79.github.io/privacy-policies/u8edit/) correspondent aux [archives du 25 décembre 2026](../publication/history/privacy-2026-12-25/) après exclusion du balisage, de la navigation et des espaces. Les ancres `#en`, `#fr`, `#nl` et `#de` sont présentes.

Le contrôle technique des 53 politiques locales porte sur les rubriques, les substitutions, les chemins Windows, la limite de 20 fichiers récents, XML, WebView2 et les liens de contact et de confidentialité Microsoft. La [référence anglaise](../PRIVACY.md) et les adaptations traitent notamment du choix de langue enregistré, de l’impression, du profil temporaire d’aperçu et du presse-papiers. Les points de mise en œuvre contrôlés comprennent [les préférences](../src/Preferences.cs), [l’aperçu et les exports](../src/Preview.cs) et [l’impression](../src/Commands.cs). La révision linguistique ne vaut pas avis de conformité. Faire confirmer le contenu, les liens, l’hébergement et la date d’effet avant une diffusion. [Règles Microsoft Store, section 10.5](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies#105-personal-information)

## Suivi des 53 localisations

**UI** indique le nombre de valeurs d’interface vérifiées. **WPF** indique le nombre de contrôles graphiques réussis. **CSV** donne le code prévu ou la revue manuelle. **Lecture** désigne un échantillon de langue et territoire demandés au site public, sans changement des codes de l’application. Les 53 langues disposent chacune d’une page, d’un guide, d’une politique, de six captures et d’une note de version 1.7.0.

| Langue | UI | WPF | CSV | Lecture | Observation publique |
| --- | ---: | ---: | --- | --- | --- |
| `ar` | 320 | 404 | `ar` | ar-SA / SA | Description anglaise |
| `bg` | 312 | 402 | `bg` | bg-BG / BG | Description anglaise |
| `bn` | 312 | 402 | `bn` | bn-BD / BD | Description anglaise |
| `cs` | 314 | 402 | `cs` | cs-CZ / CZ | Description anglaise |
| `da` | 312 | 402 | `da` | da-DK / DK | Description anglaise |
| `de` | 312 | 402 | `de-DE` | de-DE / DE | Allemand · 5 écarts |
| `el` | 312 | 402 | `el` | el-GR / GR | Description anglaise |
| `en-GB` | 312 | 402 | `en-GB` | en-GB / GB | Description anglaise |
| `en-US` | 312 | 402 | `en-US` | en-US / US | Anglais · 3 écarts |
| `es-419` | 314 | 402 | `es-419` | es-MX / MX | Description anglaise |
| `es-ES` | 314 | 402 | `es-ES` | es-ES / ES | Description anglaise |
| `et` | 312 | 402 | `et` | et-EE / EE | Description anglaise |
| `fa` | 312 | 404 | `fa` | fa-IR / IR | Non vérifié · 451 |
| `fi` | 312 | 402 | `fi` | fi-FI / FI | Description anglaise |
| `fr` | 314 | 402 | `fr-FR` | fr-FR / FR | Français · 2 écarts |
| `ga` | 318 | 402 | `ga` | ga-IE / IE | Description anglaise |
| `ha` | 312 | 402 | `ha` | ha-NG / NG | Description anglaise |
| `hi` | 312 | 402 | `hi` | hi-IN / IN | Description anglaise |
| `hr` | 314 | 402 | `hr` | hr-HR / HR | Description anglaise |
| `hu` | 312 | 402 | `hu` | hu-HU / HU | Description anglaise |
| `id` | 310 | 402 | `id` | id-ID / ID | Description anglaise |
| `it` | 314 | 402 | `it` | it-IT / IT | Description anglaise |
| `ja` | 310 | 402 | `ja` | ja-JP / JP | Description anglaise |
| `ko` | 310 | 402 | `ko` | ko-KR / KR | Description anglaise |
| `lt` | 314 | 402 | `lt` | lt-LT / LT | Description anglaise |
| `lv` | 314 | 402 | `lv` | lv-LV / LV | Description anglaise |
| `mr` | 312 | 402 | `mr` | mr-IN / IN | Description anglaise |
| `mt` | 318 | 402 | `mt` | mt-MT / MT | Description anglaise |
| `my` | 310 | 402 | Manuel | my-MM / MM | Description anglaise |
| `nl` | 312 | 402 | `nl-NL` | nl-NL / NL | Néerlandais · 4 écarts |
| `pa-Arab` | 312 | 404 | `pa-Arab` | pa-Arab-PK / PK | Description anglaise |
| `pa-Guru` | 312 | 402 | Manuel | pa-IN / IN | Description anglaise |
| `pl` | 314 | 402 | `pl` | pl-PL / PL | Non vérifié · 403 |
| `pt-BR` | 314 | 402 | `pt-BR` | pt-BR / BR | Non vérifié · 403 |
| `pt-PT` | 314 | 402 | `pt-PT` | pt-PT / PT | Non vérifié · 403 |
| `ro` | 314 | 402 | `ro` | ro-RO / RO | Non vérifié · 403 |
| `ru` | 314 | 402 | `ru` | ru-RU / RU | Non vérifié · 403 |
| `sk` | 314 | 402 | `sk` | sk-SK / SK | Non vérifié · 403 |
| `sl` | 316 | 402 | `sl` | sl-SI / SI | Non vérifié · 403 |
| `sv` | 312 | 402 | `sv` | sv-SE / SE | Non vérifié · 403 |
| `sw` | 312 | 402 | `sw` | sw-KE / KE | Non vérifié · 403 |
| `ta` | 312 | 402 | `ta` | ta-IN / IN | Non vérifié · 403 |
| `te` | 312 | 402 | `te` | te-IN / IN | Non vérifié · 403 |
| `th` | 310 | 402 | `th` | th-TH / TH | Non vérifié · 403 |
| `tl` | 312 | 402 | Manuel | tl-PH / PH | Non vérifié · 403 |
| `tr` | 312 | 402 | `tr` | tr-TR / TR | Non vérifié · 403 |
| `uk` | 314 | 402 | `uk` | uk-UA / UA | Non vérifié · 403 |
| `ur` | 312 | 404 | `ur` | ur-PK / PK | Non vérifié · 403 |
| `uz-Cyrl` | 312 | 402 | `uz-Cyrl` | uz-Cyrl-UZ / UZ | Non vérifié · 403 |
| `uz-Latn` | 312 | 402 | `uz-Latn` | uz-Latn-UZ / UZ | Non vérifié · 403 |
| `vi` | 312 | 402 | `vi` | vi-VN / VN | Non vérifié · 403 |
| `zh-Hans` | 310 | 402 | `zh-Hans` | zh-CN / CN | Non vérifié · 403 |
| `zh-Hant` | 310 | 402 | `zh-Hant` | zh-TW / TW | Non vérifié · 403 |

## Reproduire et décider

Les commandes suivantes restent locales. Exécuter chaque étape après le succès de la précédente, dans une session Windows avec les [outils de compilation MSIX](../store/README.md) et Python 3.10 ou plus récent. Les noms de dossier ci-dessous sont des exemples de nouveaux lots.

```powershell
.\scripts\validate.ps1 -Strict -SelfTest
.\store\Build.ps1 -Submission -Test
.\store\Build.ps1 -LocalTest -Test
.\bin\Tests\Tests.exe --ui
.\bin\Tests\Tests.exe --visual
.\bin\Tests\Tests.exe --gallery
py -3 -B -X utf8 publication/prepare.py export --platform all --version 1.7.0 --name controle-170
py -3 -B -X utf8 publication/candidate.py bin/Publication/exports/controle-170 --name controle-170
```

Pour reproduire les écarts de la machine de préparation, ajouter à la commande `prepare.py` les options `--store-baseline bin/Publication/snapshots/phase-10/public.json` et `--github-baseline bin/Publication/snapshots/phase-10/github.json` si ces instantanés locaux existent. Le JSON Store partiel utilise `source` égal à `public`, l’identifiant `product`, l’heure de lecture `retrieved` et les champs publics par langue dans `listings`. Pour une nouvelle comparaison authentifiée, voir la [procédure de lecture seule](../publication/phase-8.md). [candidate.py](../publication/candidate.py) vérifie les deux MSIX et l’inventaire de l’export avant de copier les livrables dans un nouveau dossier.

L’historique détaillé se termine sur `local/u8edit-phase-10`. La branche locale `local/u8edit-1.7.0` offre le même contenu consolidé en un commit à partir de `416ec1c`. Les instantanés des phases précédentes sont conservés. La branche `main`, son index et les tags existants restent inchangés.

**Décisions en attente à la clôture de la phase 10.** Faire relire les contenus sensibles, confirmer les trois exceptions de langue, examiner la soumission réelle et les visuels, puis décider séparément du dépôt GitHub, de la release, du Store et des pages publiques. Avant de mettre en ligne des pages, adapter les mentions de prévisualisation et la référence de téléchargement à la version réellement disponible. Ne déclencher aucune écriture distante ou soumission sans accord explicite.
