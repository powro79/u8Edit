# Maintenir les traductions d’u8Edit

La copie locale du dépôt u8Edit contient les textes, les visuels, leurs correspondances et les contrôles. Aucun autre dépôt n’est nécessaire. Les travaux de traduction et de relecture se font en local. Les commandes ci-dessous partent de la racine du dépôt, dans PowerShell, avec Git et Python 3.10 ou plus récent. La compilation simple ne dépend pas du suivi des traductions.

## Retrouver la source d’un texte

[Architecture et repli](localization.md) · [Conventions](../localization/translation-guide.md) · [Glossaire](../localization/glossary.md) · [Registre](../localization/locales.xml) · [Usages régionaux](../localization/locale-notes.md) · [Codes des plateformes](../publication/platforms.md)

Le sélecteur propose les noms natifs du registre. La préférence reconnue `uiLanguage` prime sur la liste Windows. La résolution tient compte des alias, de l’écriture et de la région. `en-US` sert de référence et de dernier recours. Une ressource absente peut donc paraître correcte à l’écran alors qu’elle manque au catalogue. Le contrôle strict vérifie les valeurs attendues de chaque langue. Le formatage des nombres suit la région de l’utilisateur. Le changement de langue n’altère ni document ni encodage.

| Unité du rapport | Source à éditer | Réutilisation |
| --- | --- | --- |
| `ui.File.Save`, etc. | `localization/strings/<tag>.resx`, valeur et contexte en anglais américain, puis valeurs cibles | Ressources intégrées à l’EXE. Vérifier les captures. `Explorer.EditWith` sert aussi au menu Windows, à la description et à la confidentialité. |
| `guide.0` à `guide.8` | `docs/help/<tag>.md`, titre puis huit paragraphes séparés par des lignes vides | Aide et site. Le premier paragraphe fournit également le résumé MSIX. |
| `listing.description.1`, `listing.features.*`, `listing.captions.*` | `publication/locales/<tag>.json`, tableaux numérotés à partir de 1 | Store et site. `web.*` sert au site, `keywords.*` au Store. |
| `release.1.7.0`, `draft.note`, `draft.badge` | `publication/releases/<tag>.json` et `publication/releases/unreleased.json` | Résumés par version, nouveautés, badge du site. Les originaux GitHub sont dans `publication/history/github/`. |
| `privacy.*` | `PRIVACY.md` pour la source, `publication/privacy/<tag>.json` pour les six sections adaptées | Politique en prévisualisation. Vérifier les liens et les jetons de menus. |
| `shared` | `publication/product.json`, `publication/store-fields.csv`, `localization/locales.xml` et archives GitHub | Vérifier les destinations touchées par les métadonnées communes. Un changement de texte original de release signale aussi les résumés associés. |

## Limiter les modifications à ce qui a changé

1. Choisir le dernier commit **intégralement relu** qui contient les catalogues. Conserver son identifiant complet jusqu’à la clôture du lot, même si des commits intermédiaires sont créés. Le point de départ local pour le prochain lot est `local/u8edit-phase-9`. Si le nom de branche n’est pas disponible, employer l’identifiant du commit relu présent dans cette copie. La branche de travail peut avoir un autre historique.
2. Modifier d’abord la référence `en-US`. Garder la clé pour la même action. Une nouvelle action reçoit une clé stable, son contexte, ses paramètres et un appel via le service de localisation. Pour une suppression, retirer les usages et les valeurs devenues inutiles. Une clé renommée apparaît comme une suppression et un ajout. Conserver les anciennes notes de version liées à un comportement historique.
3. Établir la liste des textes concernés avec [changes.py](../scripts/validation/changes.py). L’outil lit la révision Git locale et les fichiers actuels, y compris les ajouts non indexés. Il ne fait ni récupération distante, ni changement de branche, ni réécriture des traductions.

```powershell
$base = git rev-parse --verify "local/u8edit-phase-9^{commit}"
py -3 -B -X utf8 scripts/validation/changes.py --base $base
```

Ouvrir `bin/Validation/changes.md` pour la liste et `changes.json` pour les anciennes et nouvelles valeurs source et cible. Ces deux rapports locaux sont remplacés à chaque exécution. La commande de diagnostic retourne un succès si elle a pu effectuer la comparaison, même si des travaux restent en attente. Pour isoler les décisions en français tout en gardant la vérification globale, utiliser la commande suivante.

```powershell
(Get-Content -Raw -Encoding utf8 bin/Validation/changes.json | ConvertFrom-Json).changes |
    Where-Object { $_.tag -in 'fr', 'shared', 'en-US' } |
    Format-List tag, key, status, affects, sourceBefore, source, before, current, review
```

| État | Décision |
| --- | --- |
| `added` ou `changed` | Relire la nouvelle valeur. Une modification de traduction seule est également signalée. |
| `unchanged` | La source, son commentaire de contexte ou le texte original d’une release a changé. Comparer les sens, adapter la cible si nécessaire ou justifier le maintien. |
| `missing` | Ajouter la traduction ou la forme de pluriel manquante. Une note de relecture ne peut pas résoudre ce cas. |
| `obsolete` | La cible existe sans source ou appartient à une localisation retirée. Vérifier le retrait puis supprimer ou rattacher la valeur correctement. |
| `removed` | Le retrait est effectué. Confirmer la suppression de la référence et des usages. Les retraits correspondants dans les cibles sont comptés automatiquement. |

4. Éditer uniquement les champs concernés dans les fichiers sources. Vérifier le sens de l’action, les conséquences d’une erreur, la terminologie, le registre régional et l’espace disponible. Conserver raccourcis, paramètres .NET, balises autorisées et noms techniques. Une famille de pluriels compte comme une seule décision de relecture, avec toutes les formes requises pour la langue. Pour un nouveau compteur, adapter également `COUNTS` et ses tests. Les tableaux et paragraphes sont positionnels. Après une insertion, vérifier les décalages avant de retraduire. Si le découpage de la politique change, contrôler la correspondance `POLICY`. Une structure non reconnue déclenche une relecture des six sections.
5. Relire dans un second passage avec le contexte complet. Rechercher aussi les références indirectes dans les guides, visuels, légendes, fiches et anciennes commandes. Les destinations du rapport aident à cibler cette recherche. Une reformulation implicite dans le code ou une image modifiée seule ne peut pas être détectée par comparaison de textes.
6. Après relecture seulement, enregistrer une décision explicite pour chaque ligne concernée. L’exemple ci-dessous suppose qu’une modification de `listing.description.1` en français figure réellement au rapport. Adapter l’identifiant, la clé et la justification. Une clé de référence modifiée appelle sa propre relecture sous `en-US`.

```powershell
py -3 -B -X utf8 scripts/validation/changes.py --base $base --review fr listing.description.1 --note "Relecture éditoriale du rapport d’encodage. Le nom Unicode est conditionnel."
py -3 -B -X utf8 scripts/validation/changes.py --base $base --check
```

`--review` peut être répété pour des décisions de même nature. Le justificatif indique le type de relecture, y compris ses limites. Les décisions locales sont liées au commit et à l’empreinte des valeurs comparées dans `bin/Validation/reviews/`. Un nouveau changement invalide la décision. Effacer le dossier ou changer de poste oblige à reconstituer les décisions du lot. Ne pas y inscrire de secret. Reporter dans le bilan versionné les points importants et les arbitrages avant de retenir un nouveau commit de référence.

`--check` échoue si une relecture reste en attente, en cas d’erreur technique ou d’avertissement. Il utilise le [validateur complet](validation.md). Un résultat vide par rapport à une base identique prouve uniquement l’absence de différence. Les contrôles ne certifient ni la qualité idiomatique ni la conformité juridique.

## Ajouter une localisation

1. Définir le tag BCP 47, le nom natif, l’écriture, les éventuels alias Windows, le sens et la règle des nombres entiers dans le registre. Tester la préférence explicite, le choix automatique, les conflits d’écriture et le repli. Classer séparément la disponibilité Store, sans déduire une correspondance commerciale d’un alias Windows.
2. Ajouter la ligne aux [notes éditoriales](../localization/locale-notes.md), au [guide des langues](user-guides.md) et au [tableau des plateformes](../publication/platforms.md). Fournir le catalogue avec toutes ses formes, le guide, les textes de fiche, les résumés de chaque version, le badge de prévisualisation, la note en préparation si elle existe et les paragraphes de confidentialité. Ne pas dupliquer la politique source.
3. Vérifier les attentes explicites de `scripts/validation/application.py`, `publication/build.py`, `tests/LocalizationTests.cs`, `scripts/validation/test_publication.py` et `tests/preview-gallery.cjs`. Actualiser les totaux de langues, localisations et codes Store seulement quand le périmètre change. Revoir les mentions du nombre de langues dans les notes en préparation. Adapter `src/Cardinals.cs` et la résolution uniquement si les règles existantes ne suffisent pas.
4. Compiler avec `.\build.ps1`. Produire les six scènes dans un répertoire d’essai avec `.\publication\Capture.ps1 -Language fr -Review` en remplaçant `fr` par le nouveau tag. Contrôler les images avant de retenir celles de `publication/media/desktop/<tag>/`. Contrôler les légendes, l’ordre, l’absence de données personnelles et le sens des textes. Les commandes de [validation visuelle](phase-7-visuelle.md) précisent les dimensions et prérequis.
5. Rejouer la vérification incrémentale, les tests et la génération complète. Une langue enregistrée dans l’application peut rester en relecture manuelle pour le Store.

## Vérifier et préparer une version

```powershell
.\scripts\validate.ps1 -Strict -SelfTest
.\build.ps1 -UiTest
.\bin\Tests\Tests.exe --visual
.\bin\Tests\Tests.exe --gallery
py -3 -X utf8 publication/prepare.py plan --platform all --version 1.7.0
py -3 -X utf8 publication/prepare.py export --platform all --version 1.7.0
```

Contrôler le résultat de chaque commande avant la suivante. Pour une sélection, ajouter par exemple `--locales fr ar` aux deux dernières. Consulter `index.html` dans le nouveau répertoire de `bin/Publication/exports/`. Ne pas modifier les fichiers générés. Les [sources de publication](../publication/README.md) et le [guide des exports](../publication/phase-8.md) détaillent chaque format et les commandes de comparaison.

Pour contrôler les [53 notices de confidentialité](https://powro79.github.io/privacy-policies/u8edit/), exécuter `py -3 -X utf8 publication/policy.py`. Ouvrir `bin/Publication/policy/index.html`. Vérifier la date `privacyEffective` dans `publication/product.json`, les libellés, les liens, le sens de lecture et les fragments de langue. Le générateur travaille hors ligne et laisse le dépôt de confidentialité intact.

## Gérer les écarts et publier sur décision explicite

Avant toute intervention en ligne, confirmer le numéro, la révision, le produit, les langues, les marchés, la version de l’application et les textes retenus. Comparer une lecture récente ou un export identifié avec les sources Git. Utiliser `--store-baseline`, `--github-baseline` et `--site-baseline` selon la plateforme. Examiner les différences et les champs non vérifiés, puis reporter les décisions dans les sources. Régénérer et comparer à nouveau. Si la fiche distante évolue, suspendre l’opération et refaire cette réconciliation.

**Une autorisation explicite du propriétaire précisant l’opération et la destination est nécessaire avant toute modification en ligne, y compris un import de brouillon.** Les scripts locaux n’effectuent aucune de ces opérations.

- **Microsoft Store** · Avec autorisation, suivre la [procédure du paquet](../store/README.md), vérifier l’identité du produit, les informations de certification et la soumission active. Conserver les champs hors sélection, les visuels existants et les bandes-annonces. Rapprocher le modèle de l’export réel avant toute saisie ou import. Un import peut enregistrer immédiatement des changements. Relire chaque colonne dans Partner Center avant de soumettre. Ne pas utiliser le CSV historique de notes comme fiche complète. [Procédure Microsoft](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/import-and-export-store-listings)
- **GitHub** · Vérifier dépôt, tag, révision, artefacts et sommes de contrôle. Composer la release avec le corps Markdown relu, les instructions d’installation et les informations propres à la version. Ne pas remplacer une ancienne release par un résumé. Après publication autorisée et vérifiée, archiver le corps réellement publié dans `publication/history/github/vX.Y.Z.md`, ajouter les résumés `X.Y.Z` dans chaque fichier de langue et actualiser `latestPublished`. Retirer les clés `note` de `unreleased.json` en conservant les badges. Pour préparer la prochaine version, renseigner de nouvelles notes dans les 53 localisations avant de demander `--version unreleased`. [Gestion des releases](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository)
- **Site et confidentialité** · Faire valider l’hébergement, les URL, la portée des langues, la date d’effet et les textes juridiques. Examiner le marquage de brouillon et `noindex`. Après accord, publier séparément le site sur la branche `gh-pages` d’u8Edit et les seules ressources publiques de la notice dans le dossier `u8edit/` du dépôt `privacy-policies`. Les instantanés, rapports, dossiers de relecture et exports partenaires restent locaux.

Après chaque opération autorisée, relire la fiche, contrôler les liens et le rendu public et consigner le résultat par plateforme. Conserver les secrets dans l’environnement approprié hors du dépôt. Le [bilan initial](phase-9-bilan.md) fournit le point de comparaison pour les travaux suivants.
