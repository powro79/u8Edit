# u8Edit · Bilan de la phase 9

**1er janvier 2027 · 53 localisations, 47 langues · Validation locale terminée.** Les contrôles ne laissent aucun échec bloquant connu dans le périmètre testé. Les fiches et le code sont versionnés dans l’historique Git local d’u8Edit. Aucun envoi vers GitHub, import Partner Center, déploiement ou changement de fiche publique n’a été effectué. La version multilingue n’a pas reçu de nouveau numéro de publication.

[Maintenance et relecture](maintenance-localisation.md) · [Architecture](localization.md) · [Glossaire](../localization/glossary.md) · [Fiches et correspondances](../publication/platforms.md) · [Préparation et comparaison](../publication/phase-8.md)

## Volume et couverture

Les sources sont comparées à la version `416ec1c`, antérieure aux catalogues et dossiers de traduction. Les décomptes portent sur les ressources structurées disponibles à la fin de la phase. Une valeur d’interface qui reprend un texte déjà présent dans l’éditeur anglais compte comme une entrée de catalogue, sans supposer une nouvelle rédaction. Les copies d’export, noms de fichiers, exemples, images et originaux archivés ne gonflent pas les comptes.

| Ensemble | Référence en-US | 52 autres localisations | Couverture |
| --- | ---: | ---: | --- |
| Interface, formes de pluriel comprises | 312 | 16 264 | 16 576 valeurs attendues et présentes |
| Guides intégrés | 9 | 468 | 53 titres et 424 paragraphes |
| Fiches et site | 33 | 1 716 | 1 749 champs textuels |
| Résumés de versions archivées | 7 | 364 | 371 résumés pour 7 versions |
| Prochaine version | 2 | 104 | 53 notes et 53 badges |
| Confidentialité | Une politique anglaise | 312 | 52 adaptations en 6 sections |

Les 52 catalogues et ensembles de contenus autres que la source représentent **19 228 valeurs localisées**, y compris les termes techniques conservés et les graphies communes. L’interface comprend **310 messages logiques**, dont 308 simples et deux familles de pluriels. L’union des catalogues compte 320 clés physiques différentes. Une langue nécessite entre 310 et 320 clés selon ses catégories de pluriel. Les 53 catalogues couvrent 100 % de leurs clés attendues. Ce pourcentage mesure la présence des ressources.

### Modifications après la première rédaction

Les comparaisons portent sur les valeurs, indépendamment de la mise en forme des fichiers. La phase 4 (`32049d2`) fournit le premier état complet comparable des fiches et catalogues. La [seconde lecture linguistique](phase-5-linguistique.md) a modifié 902 unités. La [phase 7](phase-7-visuelle.md) en a corrigé une supplémentaire en pendjabi shahmukhi. La phase 9 a ajusté 31 paragraphes de fiche, dont 23 déjà modifiés lors de la relecture. Le bilan net est donc de **911 unités différentes** par rapport à la phase 4, dont 8 en anglais source et 903 dans les autres localisations.

| Ensemble | Valeurs différentes depuis la phase 4 | Dont modifiées en phase 9 |
| --- | ---: | ---: |
| Interface | 416 | 0 |
| Aide | 127 | 0 |
| Fiches et site | 160 | 31 |
| Versions archivées et brouillon | 40 | 0 |
| Confidentialité | 168 | 0 |

## Maintenance mise à l’épreuve

Le [suivi incrémental](../scripts/validation/changes.py) compare la référence, ses commentaires et les adaptations à un commit Git local relu. Il regroupe les pluriels pour la décision de relecture, tandis que le tableau ci-dessus compte chaque forme séparément. Du premier état complet à la phase 5, il détecte 900 groupes modifiés correspondant à 902 valeurs et 216 adaptations inchangées malgré une évolution de l’anglais.

Ces 216 cas ont été réexaminés par IA, localement. Les 91 libellés de recherche exprimaient déjà la recherche des occurrences ou la reprise à l’autre extrémité. Les 43 messages de paramètres, les 44 paragraphes d’aide et les 30 descriptions courtes ont été conservés comme adaptations contextuelles. Les huit premiers paragraphes de fiche restés identiques ont justifié une vérification des 53 variantes.

Le [rapport d’encodage](../src/Commands.cs) affiche le point de code. [CharacterInfo.Name](../src/CharacterInfo.cs) prévoit le cas où aucun nom Unicode n’est attribué. Les 31 paragraphes corrigés précisent cette condition. La comparaison à `89c1060`, état de phase 8, détecte uniquement `listing.description.1` dans ces 31 localisations. Après relecture des nouvelles formulations, il reste zéro unité en attente dans ce lot. La relecture IA ne tient pas lieu de validation native.

Les sorties ont été contrôlées séparément. Par rapport à l’export local de phase 8, il y a 31 pages et 31 fiches de relecture modifiées, dont 29 descriptions exportables dans le CSV. Le birman et le pendjabi gurmukhi font partie des corrections hors CSV. Les autres 1 121 champs de texte Store sont identiques. Les images et les notes Markdown de l’export sont inchangées.

## Contrôles et limites

| État | Périmètre | Résultat et portée |
| --- | --- | --- |
| Réussi | [Contrôles techniques](validation.md) | 53 localisations, 0 erreur, 0 avertissement. 37 tests Python dont 9 dédiés aux révisions incrémentales et 12 à la préparation des fiches. |
| Réussi | [Tests de l’éditeur](../tests/Tests.cs) | 695 contrôles sans interface et 939 avec interface, ensembles qui se recouvrent. Sélection, alias, repli, pluriels, persistance, fichiers, recherche, annulation et aperçus. |
| Échoué puis corrigé | Test d’aperçu avant impression | Une première exécution a interrogé les fenêtres pendant la lecture des paramètres d’impression. Le test attend désormais un aperçu chargé et visible avant de contrôler la pagination. Deux exécutions consécutives ont ensuite réussi, chacune avec 939 contrôles. Le code d’impression est inchangé. |
| Réussi | [Rendu WPF](../tests/VisualTests.cs) | 21 314 contrôles des 53 localisations, 494 122 occurrences de glyphes contrôlées et 403 contrôles supplémentaires de pseudo-localisation. Aucun échec sur cette machine. |
| Réussi | [Galerie](../tests/GalleryTests.cs) | 318 captures, six par langue. Aucune erreur de comparaison des menus ou de détection des panneaux vides. |
| Réussi | [Parcours web](../tests/preview-gallery.cjs) | 53 pages aux largeurs de 360, 768 et 1 366 pixels, soit 159 affichages. Les tests couvrent les légendes, le clavier et la vue agrandie. L’index de relecture a été vérifié séparément à 360 et 1 280 pixels, soit 106 affichages. |
| Réussi | Export hors ligne | 787 fichiers, empreintes vérifiées, 4 298 références HTML locales résolues, 53 fiches JSON et un CSV de 30 champs par colonne. |
| Réussi | Paquet de test x64 | `.\store\Build.ps1 -LocalTest -Test` a créé le MSIX non signé. Manifeste de 53 langues, index PRI présent, EXE identique au binaire portable et test de la commande Explorer réussi. Aucune installation. |
| Réussi | GitHub Releases | Les sept corps publics lus en phase 8 correspondent aux originaux du dépôt après normalisation des fins de ligne. L’export de phase 9 réutilise la lecture de v1.6.0. Les résumés traduits restent des propositions locales. |
| Non réalisé | Store et site publics | Aucun accès authentifié à la dernière soumission pendant cette validation. Les contrôles de comparaison Store portent sur des exemples et les exports locaux. Aucun rapprochement avec une copie fraîche du site déployé. |
| Non réalisé | Validation humaine et diffusion | Pas de relecture native exhaustive, visa juridique, certification Windows, signature, installation du MSIX, import de fiche ou publication. |
| Non applicable | Autres plateformes | Pas de produit Google Play, Apple App Store, mobile ou Xbox pour cette application Windows. |

### Corrections et risques à surveiller

- La [revue linguistique](phase-5-linguistique.md) détaille les ambiguïtés corrigées dans les avertissements, les paramètres, les actions de fichiers, les termes de recherche, les légendes et les adaptations de confidentialité. Ses réserves par langue restent valables.
- La [revue visuelle](phase-7-visuelle.md) décrit les corrections de numérotation des onglets, des champs techniques et coordonnées en écriture de droite à gauche, des raccourcis et des captures. Les résultats portent sur les polices et l’échelle de cette machine. Les contrastes, périphériques, combinaisons de régions et configurations physiques possibles n’ont pas tous été exercés.
- Faire vérifier par des locuteurs des variantes concernées les termes techniques, les registres et les écritures, notamment les deux pendjabis et les deux ouzbeks. Une revue spécialisée reste recommandée pour les messages relatifs aux données sensibles et à leur perte. Faire valider les politiques adaptées et les liens publics avant diffusion.
- Vérifier les correspondances Store, les langues du paquet de soumission, les visuels réels et les champs hors CSV avec un export récent. L’acceptation par Partner Center reste à confirmer. Le nombre de langues du paquet local ne garantit pas leur acceptation commerciale.
- Les documents, captures et outils sont dans ce seul dépôt. Les lectures facultatives des plateformes sont séparées des traductions. Le processus de publication reste manuel et requiert une autorisation explicite. Aucun jeton ni instantané partenaire n’est nécessaire pour relire les sources.

## Tableau de suivi par localisation et plateforme

Les colonnes **UI**, **Aide**, **WPF**, **Site** et **PNG** indiquent les résultats locaux réussis. **Δ4** compte les valeurs actuellement différentes de la phase 4. **Δ9** compte celles modifiées depuis la phase 8. **Store** indique le code préparé pour le CSV ou le motif de traitement manuel. Les trois exceptions ont aussi une fiche JSON. **GitHub** compte sept résumés historiques et un brouillon par langue. Les 53 pages comprennent le guide et la confidentialité. Les états de publication en ligne et les plateformes non applicables sont communs à toutes les lignes et détaillés ci-dessus.

| Locale | UI | Aide | Δ4 | Δ9 | WPF | Microsoft Store | GitHub | Site | PNG |
| --- | ---: | --- | ---: | ---: | ---: | --- | --- | --- | ---: |
| `ar` | 320/320 | OK | 22 | 0 | 404 | CSV · ar | 7 + 1 | OK | 6/6 |
| `bg` | 312/312 | OK | 10 | 1 | 402 | CSV · bg | 7 + 1 | OK | 6/6 |
| `bn` | 312/312 | OK | 23 | 0 | 402 | CSV · bn | 7 + 1 | OK | 6/6 |
| `cs` | 314/314 | OK | 11 | 1 | 402 | CSV · cs | 7 + 1 | OK | 6/6 |
| `da` | 312/312 | OK | 16 | 1 | 402 | CSV · da | 7 + 1 | OK | 6/6 |
| `de` | 312/312 | OK | 31 | 1 | 402 | CSV · de-DE | 7 + 1 | OK | 6/6 |
| `el` | 312/312 | OK | 16 | 0 | 402 | CSV · el | 7 + 1 | OK | 6/6 |
| `en-GB` | 312/312 | OK | 11 | 0 | 402 | CSV · en-GB | 7 + 1 | OK | 6/6 |
| `en-US` | 312/312 | OK | 8 | 0 | 402 | CSV · en-US | 7 + 1 | OK | 6/6 |
| `es-419` | 314/314 | OK | 11 | 1 | 402 | CSV · es-419 | 7 + 1 | OK | 6/6 |
| `es-ES` | 314/314 | OK | 16 | 1 | 402 | CSV · es-ES | 7 + 1 | OK | 6/6 |
| `et` | 312/312 | OK | 15 | 1 | 402 | CSV · et | 7 + 1 | OK | 6/6 |
| `fa` | 312/312 | OK | 24 | 0 | 404 | CSV · fa | 7 + 1 | OK | 6/6 |
| `fi` | 312/312 | OK | 11 | 1 | 402 | CSV · fi | 7 + 1 | OK | 6/6 |
| `fr` | 314/314 | OK | 21 | 0 | 402 | CSV · fr-FR | 7 + 1 | OK | 6/6 |
| `ga` | 318/318 | OK | 12 | 1 | 402 | CSV · ga | 7 + 1 | OK | 6/6 |
| `ha` | 312/312 | OK | 16 | 0 | 402 | CSV · ha | 7 + 1 | OK | 6/6 |
| `hi` | 312/312 | OK | 23 | 0 | 402 | CSV · hi | 7 + 1 | OK | 6/6 |
| `hr` | 314/314 | OK | 9 | 1 | 402 | CSV · hr | 7 + 1 | OK | 6/6 |
| `hu` | 312/312 | OK | 16 | 1 | 402 | CSV · hu | 7 + 1 | OK | 6/6 |
| `id` | 310/310 | OK | 12 | 0 | 402 | CSV · id | 7 + 1 | OK | 6/6 |
| `it` | 314/314 | OK | 47 | 1 | 402 | CSV · it | 7 + 1 | OK | 6/6 |
| `ja` | 310/310 | OK | 16 | 0 | 402 | CSV · ja | 7 + 1 | OK | 6/6 |
| `ko` | 310/310 | OK | 17 | 0 | 402 | CSV · ko | 7 + 1 | OK | 6/6 |
| `lt` | 314/314 | OK | 11 | 1 | 402 | CSV · lt | 7 + 1 | OK | 6/6 |
| `lv` | 314/314 | OK | 11 | 1 | 402 | CSV · lv | 7 + 1 | OK | 6/6 |
| `mr` | 312/312 | OK | 36 | 0 | 402 | CSV · mr | 7 + 1 | OK | 6/6 |
| `mt` | 318/318 | OK | 8 | 1 | 402 | CSV · mt | 7 + 1 | OK | 6/6 |
| `my` | 310/310 | OK | 15 | 1 | 402 | Manuel · sans code | 7 + 1 | OK | 6/6 |
| `nl` | 312/312 | OK | 9 | 1 | 402 | CSV · nl-NL | 7 + 1 | OK | 6/6 |
| `pa-Arab` | 312/312 | OK | 14 | 1 | 404 | CSV · pa-Arab | 7 + 1 | OK | 6/6 |
| `pa-Guru` | 312/312 | OK | 21 | 1 | 402 | Manuel · pa-IN à confirmer | 7 + 1 | OK | 6/6 |
| `pl` | 314/314 | OK | 9 | 1 | 402 | CSV · pl | 7 + 1 | OK | 6/6 |
| `pt-BR` | 314/314 | OK | 15 | 1 | 402 | CSV · pt-BR | 7 + 1 | OK | 6/6 |
| `pt-PT` | 314/314 | OK | 15 | 1 | 402 | CSV · pt-PT | 7 + 1 | OK | 6/6 |
| `ro` | 314/314 | OK | 50 | 1 | 402 | CSV · ro | 7 + 1 | OK | 6/6 |
| `ru` | 314/314 | OK | 10 | 1 | 402 | CSV · ru | 7 + 1 | OK | 6/6 |
| `sk` | 314/314 | OK | 11 | 1 | 402 | CSV · sk | 7 + 1 | OK | 6/6 |
| `sl` | 316/316 | OK | 7 | 1 | 402 | CSV · sl | 7 + 1 | OK | 6/6 |
| `sv` | 312/312 | OK | 13 | 1 | 402 | CSV · sv | 7 + 1 | OK | 6/6 |
| `sw` | 312/312 | OK | 23 | 1 | 402 | CSV · sw | 7 + 1 | OK | 6/6 |
| `ta` | 312/312 | OK | 26 | 0 | 402 | CSV · ta | 7 + 1 | OK | 6/6 |
| `te` | 312/312 | OK | 30 | 0 | 402 | CSV · te | 7 + 1 | OK | 6/6 |
| `th` | 310/310 | OK | 19 | 0 | 402 | CSV · th | 7 + 1 | OK | 6/6 |
| `tl` | 312/312 | OK | 22 | 0 | 402 | Manuel · fil-PH à confirmer | 7 + 1 | OK | 6/6 |
| `tr` | 312/312 | OK | 15 | 0 | 402 | CSV · tr | 7 + 1 | OK | 6/6 |
| `uk` | 314/314 | OK | 10 | 1 | 402 | CSV · uk | 7 + 1 | OK | 6/6 |
| `ur` | 312/312 | OK | 20 | 0 | 404 | CSV · ur | 7 + 1 | OK | 6/6 |
| `uz-Cyrl` | 312/312 | OK | 11 | 1 | 402 | CSV · uz-Cyrl | 7 + 1 | OK | 6/6 |
| `uz-Latn` | 312/312 | OK | 10 | 1 | 402 | CSV · uz-Latn | 7 + 1 | OK | 6/6 |
| `vi` | 312/312 | OK | 17 | 0 | 402 | CSV · vi | 7 + 1 | OK | 6/6 |
| `zh-Hans` | 310/310 | OK | 15 | 0 | 402 | CSV · zh-Hans | 7 + 1 | OK | 6/6 |
| `zh-Hant` | 310/310 | OK | 24 | 0 | 402 | CSV · zh-Hant | 7 + 1 | OK | 6/6 |
| **Total** | **16 576** | **53** | **911** | **31** | **21 314** | **50 CSV et 3 manuelles** | **371 + 53** | **53** | **318** |
