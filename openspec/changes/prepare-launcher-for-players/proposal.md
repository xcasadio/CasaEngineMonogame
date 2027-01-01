# Proposal

## Why

Le launcher est fait pour un développeur. Un joueur qui double-clique dessus n'obtient rien, et un dossier protégé en écriture le fait planter avant l'ouverture de la fenêtre. Ces deux points empêchent de donner un jeu à quelqu'un. Source : `docs/audits/assets-and-packaging-audit.md`, section 5.3, points P3, P4 et P16.

## Faits vérifiés

- `CasaEngine.Launcher/Program.cs:22-28` : sans argument, le launcher s'arrête avec le code 1.
- `CasaEngine.Launcher/Program.cs:17-18` : le journal est `log.txt`, dans le dossier courant, au niveau le plus bavard.
- `CasaEngine/Core/Logging/FileLogger.cs:13` : l'ouverture du fichier n'est pas protégée. Le plantage a été reproduit pendant l'audit. Une écriture qui échoue plus tard n'est pas protégée non plus, et deux fils d'exécution peuvent mêler leurs lignes (défaut S01-D20).
- `CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs` range déjà les sauvegardes dans `LocalApplicationData/<ProjectName>/SaveGames`.
- Après le fichier de projet, tous les arguments vont au jeu (ADR-0330).
- Le nom et l'icône de l'exécutable sont fixes dans `CasaEngine.Launcher/CasaEngine.Launcher.csproj`.
- `Tools/publish-launcher.sh:96-102` lit `log.txt` dans le dossier de lancement.
- `Projects/EmptyProject/empty.json:13` contient un chemin personnel absolu, dans une clé qu'aucun code ne lit.
- `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs:115-126` accepte un chemin XAML absolu.
- Essai du 2026-12-31 : le nom de l'exécutable peut changer sans renommer les bibliothèques, si la propriété ne vise que le projet du launcher. Le jeu ainsi renommé démarre.

## What Changes

- Un projet placé dans le dossier `Game` à côté de l'exécutable démarre sans argument. Tous les arguments vont alors au jeu.
- Le journal va dans le dossier de l'utilisateur, à côté des sauvegardes du jeu. Un journal impossible à écrire n'arrête jamais le jeu. **Changement de comportement** : `log.txt` n'est plus dans le dossier courant.
- La variable `CASAENGINE_LOG_FILE` choisit un autre fichier, pour les outils et les essais.
- Un launcher publié sans les outils de débogage écrit à partir du niveau « Info ». Avec les outils, rien ne change.
- La publication du launcher accepte un nom et une icône.
- Le chemin personnel d'`empty.json` est retiré.
- Un écran dont le XAML est donné par un chemin absolu produit un avertissement au chargement. L'outil de publication le refusera.

## Hors périmètre

- L'assemblage du dossier du jeu, les effets sans sources et les fichiers `.pdb` : changement `add-game-publishing`.
- L'envoi de rapports et la conservation de plus d'un journal précédent.
- La fenêtre d'erreur pour le joueur, d'abord écartée, a été ajoutée après la relecture du 2027-01-01 (défaut M1), dans un commit à part que l'auteur peut encore refuser.
- Le journal des démos (`CasaEngine.Demos`) garde son emplacement ; il profite seulement de l'écriture protégée.
- Le bloc `#if FINAL`, déjà connu comme défaut S01-D10.

## Capabilities

### New Capabilities

- `game-launcher` : comment le launcher trouve le projet, transmet les arguments, écrit son journal et porte l'identité du jeu.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `CasaEngine.Launcher/`, `CasaEngine/Core/Logging/FileLogger.cs`, `ProjectSettingsHelper` (lecture du seul nom du projet), `UIScreenLoader.cs`.
- **Outils** : `Tools/publish-launcher.sh`.
- **ADR-0527** : le journal est une des six écritures permises au runtime. Aucune autre n'est ajoutée ; `RuntimeWriteRuleTests` est mis à jour pour la création du dossier du journal.
- **Jeux existants** : aucun fichier à refaire, aucun convertisseur à changer. Un script d'essai qui lit `log.txt` dans le dossier de lancement doit définir `CASAENGINE_LOG_FILE`.

## Documentation Impact

- **Engine** : `docs/engine/application-and-game-loop.md` (journal, lancement), `docs/engine/launch-arguments.md` (dossier `Game`), `docs/engine/demos-and-samples.md` (emplacement du journal), `docs/engine/debug-tools.md` s'il cite l'ancien chemin.
- **Editor** : aucun.
- **Architecture** : `docs/architecture/application-and-game-loop.md` (`Program.Main`).
- **Tutorials** : aucun ici ; voir `add-game-publishing`.
- **ADR** : ADR-0601 (projet à côté de l'exécutable et journal de l'utilisateur).
- **Screenshots** : aucune.
- **Examples** : aucun nouveau sample ; VideoSample sert de contrôle.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, ligne S01 de `docs/documentation-coverage.md`.
