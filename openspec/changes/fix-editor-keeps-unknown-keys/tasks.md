# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `fix/editor-keeps-unknown-keys`, qui contient `origin/main` (`79c51372d`).

Plan approuvé avec réserves le 2026-12-26, réserves intégrées ici. La ligne de journal des autres formats est sortie de ce change.

**Règle moderne** : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

**Validation commune**, non répétée : `dotnet build CasaEngine.Editor.MonoGame.sln -m:2` (et `CasaEngine.MonoGame.sln` pour la tâche 1) ; les tests ciblés cités, jamais la suite complète ; `python Tools/check_docs.py --strict`. Chaque test nouveau est lancé une fois avant le correctif, et son échec est noté sous la tâche.

- [x] ✅ 1. État des scripts gardé, lié à sa classe, donné en copie, annoncé une fois ; erreur de `Save` nommée (décisions 1 à 5). Commit : `fix(scripting): keep the saved state a script does not write`.
  - Fichiers : `EditorEntityJsonSerializer.cs`, `Entity.cs`, `World.cs`.
  - Tests, dans `ScriptStateKeptOnSaveTests` : monde et entité rouverts ; objet imbriqué ; valeur du script qui l'emporte ; copie d'entité ; nœud modifié dans `Load`, avec une copie faite avant et après ; entrée de dictionnaire retirée ; clé dans une liste, et liste vidée ; clé renommée ; classe changée, puis annulée ; classe introuvable, puis changée ; exception de `Save` ; un seul avertissement ; copie de jeu et rechargement du code ; référence d'entité, avec et sans état. `GameplayProxyStateSerializationTests`, `ReloadedWorldKeeperTests` et `RuntimeWriteRuleTests` restent verts.
  - Docs : `docs/engine/scripting-and-coroutines.md`, `docs/engine/world-and-entities.md`, `docs/editor/scripting-and-coroutines-editor.md`, `docs/editor/world-and-entities-editor.md`, `docs/architecture/scripting-and-coroutines.md`.
  - Fait le 2026-12-26. Avant la correction : 13 des 16 cas de `ScriptStateKeptOnSaveTests` échouent ; les trois autres décrivent un comportement déjà juste (référence d'entité avec et sans état, liste vidée). Après : 165 tests ciblés réussis, dont ces 16. Les deux solutions et `CasaEngine.Tests` se compilent. La suite complète n'a pas été lancée.
  - Relecture du code le 2026-12-26 : aucun défaut. Le guide, l'ADR et le design précisent la clé facultative et la perte partielle dans une liste.
- [x] ✅ 2. Vérification dans l'éditeur ouvert, par pilotage à distance, sur une copie d'un projet d'exemple dont les scripts lisent sans écrire : monde et entité enregistrés puis rouverts, copie d'entité, Play, rechargement du code. Ligne S07 de `docs/documentation-coverage.md` relue : rien à y changer. Commit : `docs(scripting): record the check of the kept script state`.
  - Fait le 2026-12-26 sur une copie de `WalkMeshSample`, avec un script qui lit `speed`, change le nœud reçu et n'écrit ni `speed` ni `nested`. Monde, entité, copie et asset d'entité gardent les deux clés ; un second enregistrement donne le même fichier ; le monde se rouvre ; Play après une modification du script recompile, recharge et démarre avec les bonnes valeurs ; l'enregistrement suivant garde l'état. Les deux avertissements sortent une seule fois.
  - Non vérifié dans l'éditeur, faute de commande à distance : le choix d'une autre classe dans la ligne `Script`, le menu `Build Scripts` et le message de refus quand `Save` échoue. La classe changée et le refus sont couverts par les tests.
  - Vu en passant : `Script assembly context is still alive after unload` au rechargement. Le même avertissement sort avec le code d'avant ce change ; il est hors périmètre.
