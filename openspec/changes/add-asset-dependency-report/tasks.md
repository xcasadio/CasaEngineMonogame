# Tasks

Une tâche = un commit atomique et buildable, qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked.

**Builds** : `dotnet build CasaEngine.MonoGame.sln` (« jeu ») et `dotnet build CasaEngine.Editor.MonoGame.sln` (« éditeur »). **Tests** : ciblés, dans `CasaEngine.Tests/EditorServices/Dependencies/`, selon `AGENTS.md` §6.

**Première tâche : 1.1**, après la tâche 2.2 de `add-game-publishing`. 3.1 ne dépend de rien et peut avancer en même temps. Vérifier d'abord que le numéro ADR-0603 est toujours libre.

## 1. Index et rapport

- [x] ✅ 1.1 Créer l'index : identifiants, noms, noms de fichiers, chaînes des DLL, fichiers voisins. Tests rouges d'abord : un par scénario de la spec, un lien circulaire, et la liste des extensions du runtime.
  - Dépend de : rien dans ce changement.
  - Fichiers : `CasaEngine.EditorServices/Dependencies/`, ADR-0603 et son index.
  - Validation : tests ciblés ; résultats sur PixelUiSample, RPGDemo et SkinnedAnimationSample comparés à la main avec leurs fichiers ; build éditeur.
  - Commit : `feat(assets): find which files use an asset`
- [ ] ⚠️ 1.2 Relire seulement les fichiers changés, et mesurer le premier calcul sur un projet fabriqué de 25 000 fichiers et 2 Go, hors du dépôt. Tests rouges d'abord : fichier modifié, ajouté, supprimé, illisible.
  - Dépend de : 1.1.
  - Fichiers : `CasaEngine.EditorServices/Dependencies/`, document d'architecture des assets (mesure écrite).
  - Validation : tests ciblés ; premier calcul sous 5 s, sinon ⚠️ ; projet fabriqué supprimé.
  - Commit : `perf(assets): read again only the files that changed`
- [ ] ⏳ 1.3 Écrire le rapport, la clé `AlwaysInclude` et la commande `casa-publish report`. L'ajouter à la fin d'une publication, sans la faire échouer pour un simple avertissement. Tests rouges d'abord : chaque rubrique, ordre stable, codes de sortie.
  - Dépend de : 1.1 et `add-game-publishing` 2.2.
  - Fichiers : `CasaEngine.EditorServices/Dependencies/`, `CasaEngine.EditorServices/Publishing/`, `Tools/CasaEngine.Publish/`, `Projects/RPGDemo/publish.json`, `asset-dependencies.md` dans `docs/engine/`, `publishing-a-game.md` dans `docs/engine/`.
  - Validation : rapport de tous les projets de `Projects/` ; SampleProject nomme 14 fichiers absents et 6 noms en double.
  - Commit : `feat(assets): report missing, duplicate and unused assets`

## 2. Éditeur

- [ ] ⏳ 2.1 Montrer les utilisateurs avant une suppression, pour un ou plusieurs éléments. Tests rouges d'abord sur le texte de la question : aucun utilisateur, deux, plus de dix, dossier complet, fichier illisible.
  - Dépend de : 1.2.
  - Fichiers : `ContentBrowserPanel.cs`, `CasaEngine.EditorServices/Dependencies/`, `docs/editor/content-browser.md`, capture d'écran.
  - Validation : build éditeur ; suppression puis annulation d'un sprite utilisé, sur une copie de RPGDemo.
  - Commit : `feat(editor): name the users of an asset before deleting it`
- [ ] ⏳ 2.2 Ajouter `Find Users` au menu d'un asset, avec le résultat dans la console de l'éditeur.
  - Dépend de : 2.1.
  - Fichiers : `ContentBrowserPanel.cs`, `docs/editor/content-browser.md`.
  - Validation : build éditeur ; essai sur la même copie.
  - Commit : `feat(editor): list the users of an asset on demand`

## 3. Recherches par nom

- [ ] ⏳ 3.1 Avertir une fois par nom cherché par du code de jeu. Classer chaque appel du moteur : nom lu dans un fichier, sans avertissement ; nom donné par un script, avec. Tests rouges d'abord : une seule ligne pour dix recherches, même résultat, rien pour le premier monde, rien par défaut, aucune allocation quand c'est inactif.
  - Dépend de : rien.
  - Fichiers : `AssetCatalog.cs`, appels par nom dans `CasaEngine/`, `CasaEngine.Launcher/Program.cs`, document des assets, ligne S09 de `docs/documentation-coverage.md`.
  - Validation : tests ciblés `Assets`, `UI`, `Cutscenes`, `Application` ; RPGDemo lancé : `weapon_sword` est signalé une fois ; builds jeu et éditeur ; `python -I Tools/check_docs.py --strict`.
  - Commit : `feat(assets): warn when game code looks an asset up by name`

## 4. Essai de l'auteur (3 minutes)

- [ ] ⏳ 4.1 L'auteur supprime un sprite utilisé dans une copie de RPGDemo, lit la question, continue, puis annule. Il lit ensuite le rapport de ce projet.
  - Dépend de : 1.3, 2.1 et 3.1.
  - Attendu : les utilisateurs nommés sont justes, l'annulation ramène le sprite, le rapport se comprend sans aide.
  - Commit : `docs(assets): record the author's check of the dependency report`

## Points ouverts

- **O1 (1.2, question au coordinateur, 2027-01-01)** : le critère « premier calcul sous 5 s » dépend de l'état des fichiers. Mesure sur 25 001 fichiers et 1,8 Go : 1,2 à 1,4 s quand le système a déjà lu les fichiers, 11 à 13 s sur des fichiers tout juste écrits et jamais lus, dont 10,9 s pour les ouvrir et les lire seulement, sans rien analyser (cause supposée : analyse antivirus à la première ouverture, non prouvée). Accepte-t-on ces chiffres, ou faut-il changer la conception (calcul à l'ouverture du projet en arrière-plan, index gardé sur le disque) ?
