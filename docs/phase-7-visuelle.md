# u8Edit · Phase 7 · Vérification visuelle et fonctionnelle

**53 localisations, 47 langues et un essai de pseudo-localisation.** Les contrôles utilisent les ressources d’u8Edit, des fichiers d’exemple et un profil temporaire. Toutes les mesures sont locales. Aucun contenu n’a été envoyé à un service de traduction ou publié.

## Reproduire les contrôles

Dans PowerShell à la racine d’u8Edit, avec une session Windows et les prérequis habituels du [build](../README.md) et de la [validation technique](validation.md), exécuter les commandes dans cet ordre. Vérifier la réussite de chaque commande avant la suivante.

```powershell
.\build.ps1 -UiTest
.\bin\Tests\Tests.exe --visual
.\bin\Tests\Tests.exe --gallery
```

- `-UiTest` exécute les contrôles des ressources, les tests du validateur et la suite de non-régression. Elle inclut les onglets, les fichiers temporaires, les conversions, les actions de recherche, le suivi de journal, les aperçus et les exports locaux avec WebView2.
- [Le parcours WPF](../tests/VisualTests.cs) écrit `bin/Visual/report.md` et les captures. Pour cibler une sélection, utiliser par exemple `.\bin\Tests\Tests.exe --visual ar fa pa-Arab ur de fi`. Ce mode écrit `subset.md` et renouvelle les images correspondantes. Relancer le parcours complet avant de comparer la galerie.
- [Le contrôle des captures](../tests/GalleryTests.cs) compare les en-têtes fraîchement rendus aux six scènes de chaque langue. Le cadrage actuel nécessite une échelle Windows de 125 % et des captures de 1 732 × 1 078 pixels. Les résultats se trouvent dans `bin/Visual/gallery.md` et les six planches `gallery-*.png`. Les fichiers de `bin/` peuvent être régénérés.
- [Le script de prise de vues](../publication/Capture.ps1) accepte `-Review` pour préparer une copie de travail dans `bin/Visual/gallery/`. Sans cette option, il remplace les images des langues choisies dans les sources de publication.

## Parcours et résultats

La suite de non-régression a validé 939 contrôles. Les 16 tests du validateur passent et l’analyse des sources ne signale aucune erreur ni aucun avertissement. Pendant une exécution simultanée avec le navigateur, une recherche d’élément WPF a échoué une fois. Le test perdait la trace de l’appel initial. Il la conserve désormais. L’échec n’a pas été reproduit lors des deux relances isolées et sa cause reste indéterminée.

Le parcours graphique a validé 21 314 contrôles pour les 53 localisations et 403 pour le catalogue synthétique. Aucun glyphe d’indice zéro n’a été relevé parmi les 494 122 occurrences des langues du produit. Le rapport détaille les polices et les retours à la ligne par localisation. Ces mesures ne déterminent pas la qualité de traduction.

Les 954 contrôles de galerie et les 159 combinaisons de page et largeur dans le navigateur ont réussi. Le recouvrement affiché pour les menus clairs est de 100,0 % sur cette machine. Le recouvrement minimal observé en mode sombre atteint 91,3 %.

| Domaine | Vérification réalisée |
| --- | --- |
| Fenêtre principale | Trois dimensions en unités WPF, 640 × 420, 1 024 × 600 et 1 400 × 900. Mesure des panneaux, de la recherche rapide, des libellés, des menus et des onglets. |
| Formulaires | Recherche avec résultats, recherche dans un dossier, paramètres, aide, informations sur le produit et paramètres de chiffrement. Hauteurs plafonnées à 600 puis 420 unités. Contrôle du défilement, de la visibilité des actions et des retours de ligne. |
| Langue et édition | Sélection par le menu, relecture du profil, deux vues du même document, sélection conservée, recherche par expression régulière, substitution avec groupe, annulation et aide locale. |
| Formats régionaux | Répartition de cinq cultures indépendantes de la langue d’interface, `de-DE`, `fr-FR`, `ar-EG`, `hi-IN` et `en-US`. Groupement de 1 234 567 et saisie puis relecture d’une taille de police décimale. Une culture par parcours. |
| Écritures | Inspection des glyphes WPF des catalogues, des guides et des noms natifs avec les polices présentes sur la machine. Comparaison des avances d’un accent précomposé et décomposé. Contrôle des formes contextuelles arabes et de la composition lām-alif. |
| Sens de lecture | Menus, sous-menus, messages, formulaires, raccourcis, noms de fichier, coordonnées et valeurs techniques pour `ar`, `fa`, `ur` et `pa-Arab`. Les documents, les chemins et la navigation physique des onglets gardent leur orientation. |
| Pseudo-localisation | Catalogue anglais temporaire en mémoire, avec accents, délimiteurs et allongement d’environ 50 %. Aucun enregistrement de langue fictive. |

### Corrections vérifiées

- Les onglets sans titre pouvaient masquer leur numéro en lituanien, letton, russe, tamoul et tagalog. Une largeur commune calculée à partir du libellé localisé préserve le numéro et la géométrie du défilement. Les vrais noms de fichiers très longs gardent leur ellipse et leur infobulle.
- En interface RTL, les parenthèses d’une expression régulière et les coordonnées après un nom arabe pouvaient changer de place. Le champ, la substitution, le chemin du dossier et les résultats conservent un ordre de lecture adapté aux données. Les marques de direction des coordonnées appartiennent à l’affichage. Le texte du document reste intact.
- Les raccourcis, les chevrons de sous-menu, la légende de comparaison, les messages natifs et les chemins de menu ont été ajustés. La légende accepte plusieurs lignes et le défilement. Les fenêtres de comparaison et d’aperçu avant impression tiennent compte de la zone de travail disponible.
- Les quatre variantes RTL ont de nouvelles captures de recherche et de comparaison. Le sens de la flèche a également été corrigé dans le rapport d’encodage en pendjabi shahmukhi et sa capture. Les visuels sans texte localisé restent communs.

### Exemples de rendu

| Situation | Captures |
| --- | --- |
| Formulaires et libellés longs | [Recherche en allemand](phase-7/de-search.png) · [Paramètres en finnois](phase-7/fi-settings.png) · [Pseudo-localisation avec deuxième rangée de boutons](phase-7/pseudo-search.png) |
| Direction et composition | [Résultats en arabe](phase-7/ar-search.png) · [Comparaison en persan](../publication/media/desktop/fa/compare.png) · [Rapport en pendjabi shahmukhi](../publication/media/desktop/pa-Arab/encoding.png) · [Recherche en ourdou](../publication/media/desktop/ur/regex.png) |
| Largeur minimale | [Vue scindée et onglet numéroté en tamoul](phase-7/ta-compact.png) |

## Galerie et pages de prévisualisation

Les 318 captures ont été décodées puis regroupées en six planches. La comparaison des pixels du menu utilise l’intersection des pixels de premier plan divisée par leur union, après inversion du contraste pour les vues sombres. Le seuil de 84 % tolère les variations de lissage. Deux sondages de contraste par image détectent les zones anormalement vides. Une inspection des planches, de captures en taille réelle et de l’icône, du carré et de l’affiche complète ces mesures.

Pour reproduire la vérification des pages avec Playwright CLI déjà installé, générer les [aperçus existants](../publication/README.md), puis lancer depuis la racine `py -3 -m http.server 8796 --bind 127.0.0.1 --directory bin/Publication/site`. Dans un deuxième terminal à la même racine, exécuter les commandes suivantes. Arrêter ensuite le serveur local avec Ctrl+C.

```powershell
New-Item -ItemType Directory -Force output/playwright/phase7
playwright-cli -s=u8phase7 open http://127.0.0.1:8796/ar.html --browser chrome
playwright-cli -s=u8phase7 run-code --filename=tests/preview-gallery.cjs
playwright-cli -s=u8phase7 close
```

[Le parcours web](../tests/preview-gallery.cjs) vérifie les 53 pages aux largeurs de 360, 768 et 1 366 pixels CSS, les six images, les légendes, l’ordre des boutons, les flèches du clavier et la vue agrandie. Les requêtes hors de l’origine locale sont bloquées pendant le parcours. Le sélecteur de langue est maintenant limité à la largeur de son conteneur. L’interligne des titres laisse davantage de place aux signes diacritiques. Les captures web en arabe, finnois et allemand se trouvent dans `output/playwright/phase7/`.

## Portée

Les essais portent sur le rendu WPF réel hors écran et sur des fenêtres de dimensions différentes à une seule échelle Windows. Ils ne couvrent pas toutes les configurations physiques, tous les modes de contraste ni les polices absentes de cette machine. Les sous-menus sont mesurés sans ouvrir leurs fenêtres contextuelles sur le bureau. Les options RTL des messages système sont contrôlées dans le code. Les mesures de glyphes ne garantissent pas la justesse typographique pour chaque locuteur. Les planches servent à repérer des incohérences, sans examen humain détaillé des 318 originaux. Les liens externes et le rendu sur les plateformes publiques n’ont pas été testés.
