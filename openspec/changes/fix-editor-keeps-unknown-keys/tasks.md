# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `fix/editor-keeps-unknown-keys`, qui contient `origin/main` (`79c51372d`).

Aucune tâche ne commence avant l'accord de l'auteur.

**Règle moderne** : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

**Validation commune**, non répétée : `dotnet build CasaEngine.Editor.MonoGame.sln -m:2` (et `CasaEngine.MonoGame.sln` pour la tâche 1) ; les tests ciblés cités, jamais la suite complète ; `python Tools/check_docs.py --strict`. Chaque test nouveau est lancé une fois avant le correctif, et son échec est noté sous la tâche.

- [ ] ⏳ 1. État des scripts gardé, lié à sa classe, annoncé une fois ; erreur de `Save` nommée (décisions 1 à 3). Livrable seule. Commit : `fix(scripting): keep the saved state a script does not write`.
  - Fichiers : `EditorEntityJsonSerializer.cs`, `Entity.cs`, `World.cs`.
  - Tests, dans `GameplayProxyStateSerializationTests` : monde et entité ; objet imbriqué ; valeur du script qui l'emporte ; copie d'entité ; copie de jeu ; classe changée, puis annulée ; classe introuvable, puis changée ; référence d'entité avec un script ; un seul avertissement ; exception de `Save`. Dans les tests de `ReloadedWorldKeeper` : rechargement du code. `RuntimeWriteRuleTests` reste vert.
  - Docs : `docs/engine/world-and-entities.md`, le guide des scripts, `docs/editor/scripting-and-coroutines-editor.md`, `docs/architecture/scripting-and-coroutines.md`.
- [ ] ⏳ 2. Ligne de journal pour une clé inconnue qui disparaît : assets, catalogue, fichier de projet (décisions 4 et 5). Commit : `feat(editor): name in the log the unknown keys a save removes`.
  - Fichiers : une classe nouvelle dans `CasaEngine.EditorServices`, `EditorAssetWriterService.cs`, `EditorAssetCatalogService.cs`, `ProjectSettingsJsonWriter.cs`.
  - Tests : clé inconnue à la racine, imbriquée, dans une liste ; défaut explicite, ancien nom, nom retiré, dictionnaire libre : aucune ligne ; ancien fichier absent, illisible, verrouillé ; écriture en échec : aucune ligne. Un test enregistre les fichiers d'exemple du dépôt et attend zéro ligne.
  - Mesure notée ici : durée ajoutée à l'enregistrement d'un catalogue de 12 000 entrées.
  - Docs : `docs/editor/asset-documents.md`, `docs/architecture/assets.md`, avec la limite des noms déjà connus.
- [ ] ⏳ 3. Vérification dans l'éditeur, par pilotage à distance, sur une copie d'un projet d'exemple : un monde dont le script lit sans écrire, enregistré, rouvert et joué ; un effet avec une clé inconnue, enregistré, et sa ligne de journal. `docs/documentation-coverage.md` à jour. Commit : `docs(scripting): record the check of the kept script state`.
