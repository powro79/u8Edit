# Politique de confidentialité

Date d’effet · 2026-12-25

**Éditions Windows du Microsoft Store et portable**

u8Edit fonctionne sans compte, sans publicité et sans outil intégré de mesure d’audience. L’éditeur de fichiers ne transmet ni vos documents, ni vos préférences, ni les chemins des fichiers récents à son auteur.

## Vos fichiers

Le logiciel lit les documents ouverts, les fichiers des dossiers que vous parcourez ou dans lesquels vous effectuez une recherche, ainsi que les images locales de l’aperçu Markdown. La comparaison, les conversions et le chiffrement s’effectuent sur votre ordinateur.

Dans l’Explorateur Windows, « Edit with u8Edit » transmet les chemins sélectionnés au logiciel sur votre ordinateur. Vous choisissez où enregistrer vos fichiers. Le logiciel peut créer un fichier temporaire à côté du fichier de destination. Les lecteurs réseau et les dossiers synchronisés dépendent des paramètres du serveur ou du service utilisé. D’autres applications, l’historique du presse-papiers ou la synchronisation peuvent accéder aux éléments copiés dans le presse-papiers de Windows.

L’aperçu et l’export Markdown utilisent Microsoft Edge WebView2 avec un profil privé temporaire. L’aperçu bloque les ressources externes. Le logiciel tente de supprimer le profil à la fermeture du moteur de rendu. Les fichiers exportés peuvent contenir des images locales. Le chiffrement d’un texte n’efface pas ses copies dans l’historique d’annulation, le presse-papiers ou les sauvegardes.

## Préférences et fichiers récents

Votre profil Windows conserve la police, le thème et la largeur des tabulations ainsi que les chemins de 20 fichiers récents au maximum. Ces chemins peuvent inclure votre nom d’utilisateur. Le fichier XML de paramètres est lisible en clair et protégé par les droits d’accès de Windows.

- Édition portable · `%LOCALAPPDATA%\u8Edit\settings.xml` Cette édition peut importer un ancien fichier de configuration placé à côté de l’exécutable.

- Microsoft Store · `%LOCALAPPDATA%\Packages\<package-family>\LocalState\settings.xml`

L’édition du Store peut importer une fois les paramètres et la liste des fichiers récents de l’édition portable. Chaque édition conserve ensuite sa propre copie. Dans chacune, ouvrez File → Recent files puis choisissez Clear history pour vider la liste. Pour réinitialiser les préférences, fermez le logiciel et supprimez le fichier de paramètres correspondant. Vos documents restent intacts.

## Autres services et contact

Windows, le Microsoft Store et WebView2 gèrent leurs mises à jour et diagnostics selon vos paramètres et la [déclaration de confidentialité de Microsoft](https://privacy.microsoft.com/fr-fr/privacystatement). Les liens de Help → About ouvrent votre navigateur ou votre messagerie.

Pour toute question ou demande, écrivez à [info@u8edit.com](mailto:info@u8edit.com). Le destinataire reçoit votre adresse électronique et les informations que vous envoyez. Évitez de joindre du contenu sensible.
