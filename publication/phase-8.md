# Phase 8 · Préparer les fiches u8Edit

Depuis la racine du dépôt u8Edit, utiliser Python 3.10 ou plus récent. La bibliothèque standard suffit. Les sources sont celles de la copie de travail locale. Vérifier la révision Git choisie et les modifications locales avant d’interpréter un écart.

## Simuler puis exporter

La [version publiée](README.md#release-record-for-170) est la 1.7.0. Tant que les versions du projet et de `latestPublished` coïncident, `--version 1.7.0` produit un export complet avec les fiches, les notes et les captures. Le manifeste indique `current`. Le [rapport de phase 10](../docs/phase-10-publication.md) décrit la préparation antérieure à la publication.

```powershell
.\scripts\validate.ps1 -Strict -SelfTest
py -3 -X utf8 publication/prepare.py plan --platform all --version 1.7.0
py -3 -X utf8 publication/prepare.py plan --platform store --version 1.7.0 --locales fr ar tl --details
py -3 -X utf8 publication/prepare.py export --platform all --version 1.7.0 --name relecture
py -3 -X utf8 publication/prepare.py export --platform github --version 1.6.0 --locales en-US fr
```

Le validateur autonome écrit ses rapports dans `bin/Validation`. Les modes `plan` et `export` refont les contrôles stricts en mémoire sur les 53 localisations, même pour une sélection réduite. Une erreur ou un avertissement bloque la génération. `plan` ne crée aucun fichier. `--details` ajoute les textes et les écarts dans le terminal. `export` vérifie les empreintes des fichiers avant de rendre visible un nouveau dossier sous `bin/Publication/exports/`. Le nom est horodaté par défaut. Un nom déjà pris provoque un arrêt.

Ouvrir `index.html` dans ce dossier. Le sélecteur conserve la langue dans le fragment de l’adresse, par exemple `#fr`. Comparer les résumés, contrôler l’ordre des captures et ouvrir les fiches. Les liens vers les plateformes figurant sur les pages du site sont externes. Le chargement de la prévisualisation se fait en local.

- `--platform` accepte `store`, `github`, `site` ou `all`. Sans `--locales`, les 53 identifiants du [registre](../localization/locales.xml) sont inclus. Utiliser les identifiants internes, par exemple `fr` et `pa-Guru`. Une répétition ou un code inconnu est refusé.
- Les versions antérieures, de `1.0.0` à `1.6.0`, donnent uniquement leurs résumés traduits, les pages correspondantes et le texte original sur GitHub. Le manifeste indique `release-notes-only`. Le CSV historique contient le seul champ `ReleaseNotes`.
- Pour préparer la suite, ajouter une clé `note` à côté de `badge` pour chaque localisation de `releases/unreleased.json`. La commande `--version unreleased` produit alors le brouillon. Une fois les versions de l’exécutable et du MSIX augmentées, utiliser le nouveau numéro pour la version candidate. Seule la version du projet dispose des fiches et captures complètes. Les liens de téléchargement restent associés à la dernière version publique.
- `coverage.csv` détaille les codes et exceptions. `manifest.json` identifie la sélection, la portée, les références et les empreintes SHA-256 des autres fichiers. Modifier les [sources](README.md) et produire un nouvel export pour toute correction.

| Destination | Contenu de l’export complet |
| --- | --- |
| Microsoft Store pour PC | `u8Edit-draft/listings.csv` en UTF-8, logo et captures avec chemins relatifs. Les 30 champs de chaque colonne reprennent le modèle du produit. `review/<tag>.json` fournit les champs et chemins locaux pour la relecture. |
| GitHub Releases | `github/1.7.0/release.md` réunit les résumés sélectionnés dans un même corps Markdown. Un fichier par langue permet une reprise manuelle. Pour chaque version publiée, `original.md` demeure séparé. Conserver les instructions de téléchargement, signatures et sommes de contrôle spécifiques à chaque version. |
| Site | `site/` contient les pages et ressources statiques. La liste des langues ne lie que les pages sélectionnées. Ouvrir la page depuis l’aperçu en l’absence de `en-US`, qui fournit habituellement `site/index.html`. |

Le [tableau des correspondances](platforms.md) distingue 50 codes Store et trois exceptions. `my` n’a pas de code confirmé. `pa-IN` pour `pa-Guru` et `fil-PH` pour `tl` restent à examiner. Aucun de ces candidats n’est utilisé. Une sélection limitée à ces exceptions produit des fiches de relecture et aucun CSV Store. Les trois langues sont disponibles pour le site et GitHub. Les codes régionaux existants `de-DE`, `fr-FR` et `nl-NL` sont conservés. Le projet Windows ne cible ni Google Play ni l’App Store d’Apple.

## Comparer sans modifier

Les références sont facultatives et locales. Sans référence, l’aperçu indique que la plateforme n’a pas été comparée. Les rapports distinguent concordances, différences, données non vérifiées et éléments hors périmètre. `comparison.json` et l’aperçu reprennent le texte avant et après lorsqu’il diffère. Un écart demande une décision éditoriale. Il ne déclenche aucune correction. Les comparaisons de texte normalisent les fins de ligne et tolèrent un saut de ligne terminal.

```powershell
py -3 -X utf8 publication/prepare.py plan --platform store --version 1.7.0 --store-baseline "C:\Exports\u8Edit\listings.csv" --details
py -3 -X utf8 publication/prepare.py plan --platform site --version 1.7.0 --site-baseline "C:\Exports\u8Edit\site"
```

- **Store** · Utiliser un export récent du bon produit et vérifier à quelle soumission il correspond. Le CSV ne garantit pas que la fiche est en ligne. Les lignes de séparation entièrement vides sont ignorées si elles ont la même largeur que l’en-tête. Les noms, identifiants et types des champs suivis sont contrôlés, les codes sont comparés sans tenir compte de la casse et les cellules de texte vides héritent de `default`. Une colonne absente est signalée. Une ligne omise est non vérifiée. Les chemins et URL d’images du CSV ne sont jamais ouverts. Comparer les images, les bandes-annonces, les dérogations par plateforme et tout champ supplémentaire séparément. Un import valide peut enregistrer immédiatement les changements. Une cellule vide ou une bande-annonce omise peut entraîner une suppression. [Instructions CSV et dossiers de Microsoft](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/import-and-export-store-listings)
- **GitHub** · La comparaison porte sur le corps publié et l’original archivé pour le même tag. Pour `unreleased`, elle contrôle le dernier tag publié. Les résumés proposés restent distincts de cette mesure. Les binaires et le titre de la release sont hors périmètre.
- **Site** · Aucune API de fiches n’a été identifiée pour le site. Fournir une copie locale du répertoire déployé. Les empreintes couvrent les pages et ressources sélectionnées. Des sélections de langues différentes modifient aussi la navigation. Les fichiers supplémentaires restent intacts.

## Lecture en ligne facultative

Seul `read_published.py` fait des requêtes réseau explicites. Il ne transmet aucun texte local. Il écrit un nouvel instantané JSON limité aux données utiles dans `bin/Publication/snapshots/`. Les exports et instantanés sont ignorés par Git. Conserver ces fichiers en local. Ne placer aucun jeton, secret ou export partenaire dans les sources.

```powershell
$github = py -3 -X utf8 publication/read_published.py github --version 1.7.0
if ($LASTEXITCODE -eq 0) {
    py -3 -X utf8 publication/prepare.py export --platform all --version 1.7.0 --github-baseline $github
}
```

GitHub permet de lire la release publique avec un GET par tag. On peut aussi fournir le JSON de `gh release view v1.7.0 --repo powro79/u8Edit --json tagName,body,url,isDraft`. L’outil vérifie le dépôt, le tag et l’absence de brouillon. [API des releases](https://docs.github.com/en/rest/releases/releases#get-a-release-by-tag-name) et [GitHub CLI](https://cli.github.com/manual/gh_release_view)

Pour le Store, une application Microsoft Entra autorisée par le compte Partner Center doit disposer d’un accès à l’API. Si un jeton temporaire est déjà disponible, le fournir uniquement dans la variable d’environnement du processus `U8EDIT_STORE_TOKEN`. L’outil ne demande pas de connexion et ne conserve pas le jeton. [Prérequis de l’API de soumission](https://learn.microsoft.com/en-us/windows/uwp/monetize/create-and-manage-submissions-using-windows-store-services)

```powershell
$store = py -3 -X utf8 publication/read_published.py store
if ($LASTEXITCODE -eq 0) {
    py -3 -X utf8 publication/prepare.py export --platform store --version 1.7.0 --store-baseline $store
}
```

Deux GET ciblent le produit `9NLVNH1NRFT0` puis l’identifiant `lastPublishedApplicationSubmission.id`. La lecture échoue si ce dernier manque. Elle ignore la soumission en attente, compare les champs suivis de `baseListing` et signale les variantes `platformOverrides`. Les légendes suivent l’ordre des captures de bureau renvoyées. Les URL de téléchargement et les données de paquet ne sont pas conservées. [Application](https://learn.microsoft.com/en-us/windows/uwp/monetize/get-an-app), [soumission](https://learn.microsoft.com/en-us/windows/uwp/monetize/get-an-app-submission) et [structure des fiches](https://learn.microsoft.com/en-us/windows/uwp/monetize/manage-app-submissions)

La commande `msstore submission get` permet aussi d’examiner une soumission. Pour identifier explicitement la dernière publication, le lecteur utilise les deux GET ci-dessus. [Commandes Microsoft Store Developer CLI](https://learn.microsoft.com/en-us/windows/apps/publish/msstore-dev-cli/commands)

Aucune commande ne crée de soumission, n’importe de CSV, ne publie de release et ne déploie de site. Aucun déclencheur CI ou Git n’est ajouté. Toute intervention sur une fiche en ligne reste soumise à une validation explicite.
