# u8Edit · Validation technique hors ligne

Pour contrôler les changements depuis un commit relu, suivre la [procédure de maintenance](maintenance-localisation.md). Le mode `changes.py --base <commit> --check` associe la vérification des relectures aux contrôles stricts ci-dessous. Le validateur autonome ne nécessite aucun historique Git.

Les commandes s’exécutent à la racine du dépôt u8Edit sous PowerShell. Le validateur utilise Python 3.10 ou plus récent et sa bibliothèque standard. Il ne consulte aucun autre dépôt et ne contacte aucun service. La compilation simple `.\build.ps1` reste indépendante de Python.

| Commande | Contrôles |
| --- | --- |
| `.\scripts\validate.ps1` | Sources de l’application, aide, fiches, illustrations et rendu HTML en mémoire |
| `.\scripts\validate.ps1 -Strict -SelfTest` | Même contrôle avec avertissements bloquants et tests du validateur |
| `.\build.ps1 -Test` | Contrôle des sources, tests du validateur, compilation Release et tests .NET de l’exécutable |
| `py -3 -B -X utf8 scripts/validation/validate.py --strict` | Contrôle strict des sources sans PowerShell ni MSBuild |

Pour imposer un interpréteur, utiliser `-Python C:\chemin\python.exe` avec le script de validation. Le lanceur recherche une installation Python accessible, puis essaie `py.exe -3`. Les profils de test du build incluent le contrôle des sources avant MSBuild. La validation seule ne lance ni l’éditeur ni le générateur de dossiers de publication.

## Lire les résultats

Chaque passage du validateur remplace `bin/Validation/report.md` et `bin/Validation/report.json`. Le tableau distingue chaque localisation, les entrées d’interface, l’aide, les champs Store, les captures, la page, la confidentialité et les notes. Une erreur commune apparaît en tête du rapport. Un tiret indique un contrôle non terminé. Une quantité indique les entrées lues, même si une erreur de contenu suit.

- **Erreur bloquante** · Le validateur renvoie 1. Corriger le fichier et la clé signalés, puis relancer le contrôle. Si une source commune manque, les contrôles qui en dépendent peuvent être indisponibles.
- **Avertissement** · Examiner la chaîne dans son contexte. Le validateur renvoie 0 si aucun autre problème ne bloque. `-Strict` ou `--strict` renvoie 1 dès le premier avertissement, après production du rapport complet.
- **Tests du validateur et tests .NET** · Lire séparément les résultats dans la console. L’échec d’une suite arrête le build. Le rapport des sources ne suffit pas pour conclure au bon fonctionnement du repli dans l’exécutable.

## Couverture et exceptions

### Application

[Le registre](../localization/locales.xml) pilote l’application. [Les attentes des tests](../scripts/validation/application.py) permettent de repérer une suppression, un changement d’alias, un mauvais code Store ou une mauvaise règle même si plusieurs fichiers changent ensemble. Lors d’une extension approuvée, revoir les groupes de langues et leurs catégories, les alias, les valeurs techniques et les signatures des arguments.

- Les clés de référence sont rapprochées des appels dans le code, des thèmes, des opérations de transformation, des directions de partage et des ressources XAML. `Tabs.NewTip` est composé dans le code à partir de `Tabs.New` et du raccourci. Les deux messages de comptage utilisent les catégories entières du registre CLDR 49. Le japonais a seulement `other`. Le polonais, le russe et l’ukrainien n’emploient pas `other` pour ces entiers.
- Les contrôles portent sur le format ResX, les clés en double, le texte vide ou provisoire, les arguments répétés et leurs formats, les limites numériques, les termes techniques et les renvois aux menus. Les ressources et paragraphes sont en texte brut UTF-8 normalisé en NFC. Les commentaires ResX et le titre Markdown du guide ont un rôle structurel. Les caractères de liaison et de non-liaison nécessaires à certaines écritures restent admis.
- [Les tests .NET](../tests/CatalogTests.cs) lisent directement chaque ressource compilée. Ils comparent le résultat de la recherche et du formatage aux entrées réelles. Chaque compteur parcourt les valeurs de 0 à 199, 999 999, 1 000 000, 1 000 001, 2 000 000 et la valeur maximale de `long`. Les mêmes requêtes sans catalogue local doivent retrouver les formes anglaises. [Les tests de sélection](../tests/LocalizationTests.cs) couvrent aussi les langues inconnues, les catalogues partiels et les formes vides.

### Faux positifs et limites

L’anglais britannique peut partager une formulation américaine. Pour les autres langues, une reprise intégrale de l’anglais après normalisation de la casse et de la ponctuation bloque à partir de 20 caractères ou quatre mots. Une reprise courte ou un long extrait inclus dans une phrase déclenche un avertissement. [La liste des exceptions](../scripts/validation/checks.py) associe une clé, une graphie et les seules localisations relues. Elle inclut des emprunts, des mots identiques et des composés techniques comme `PBKDF2-Hash`. Les noms de formats et certains termes de recherche techniques peuvent être communs. Vérifier tout nouveau cas avant d’ajouter une exception.

La recherche de textes visibles cible notamment les titres, boutons, menus, infobulles, noms accessibles et messages C#, XAML et JavaScript du projet. Les marques, libellés de fin de ligne, diagnostics internes connus et bibliothèques tierces sont écartés. Un exemple technique peut déclencher une alerte. Les chaînes construites indirectement, les messages externes et certaines traductions partielles peuvent échapper au contrôle. Une nouvelle convention de clé dynamique nécessite d’adapter la recherche. Aucun contrôle automatique ne certifie la qualité linguistique, la mise en page ou le rendu des glyphes.

### Publication

Les [règles locales des plateformes](../publication/platforms.md) et les [champs du Store](../publication/store-fields.csv) définissent ce qui est préparé. Les 53 fiches sont contrôlées avec les libellés de l’application après substitution. Les limites utilisent les unités UTF-16 et les fins de ligne Windows. Les résumés de chaque version doivent correspondre aux versions archivées dans `publication/history/github/`. La prochaine note reste distincte, sans numéro inventé.

- Les 50 colonnes documentées incluent `de-DE`, `fr-FR` et `nl-NL`. Le birman `my` reste sans correspondance. Les candidats `pa-IN` pour `pa-Guru` et `fil-PH` pour `tl` attendent une décision. Les pages de ces trois langues conservent leurs contenus et ciblent l’anglais américain pour le lien Store. Aucun accord de Partner Center n’est déduit de ces contrôles.
- Chaque page est analysée en mémoire pour contrôler les balises, la direction déclarée, les ancres, les options de langue, les médias, les liens GitHub, le support et la politique de confidentialité. L’anglais américain utilise [la politique existante](../PRIVACY.md). Les 52 notices traduites complètent la référence anglaise. Les autotests contrôlent aussi les langues de la page autonome, leur sens de lecture, la date d’effet, les coordonnées et les chemins de préférences. Les destinations externes sont comparées aux adresses approuvées. La validation hors ligne ne vérifie pas leur disponibilité en ligne.
- Les six captures par langue et les trois visuels communs sont contrôlés au format du projet, PNG RVB ou RVBA sur 8 bits sans entrelacement. Les vérifications incluent dimensions, taille, blocs, sommes CRC, décompression et lignes de pixels. Elles ne jugent ni le contenu visible ni la langue d’une capture. Google Play et l’App Store ne concernent pas cette application Windows.
