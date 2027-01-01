## Why

`Build Scripts`, et Play après une modification, figent toute la fenêtre de l'éditeur pendant `dotnet build` (S07-D2). L'auteur a accepté la correction le 2026-12-31, dans un changement à part (`openspec/changes/repair-editor-script-builds/tasks.md`, « Points ouverts »).

Faits vérifiés sur `d7474c7ac` :

- `EditorScriptBuildService.BuildWithCompiler` attend la fin du processus sur le fil de l'appelant, jusqu'à 180 s ; `GameEditor.RebuildScriptsNow` (`CasaEngine.Editor/GameEditor.cs:1519`) l'appelle depuis l'interface.
- Mesure connue : environ 3,5 s pour un petit projet (relecture de la publication, 2027-01-01).
- Après la sortie de `dotnet`, un second `process.WaitForExit()` sans limite attend la fin des messages : il peut durer tant qu'un serveur de compilation garde la sortie ouverte.
- Le chargement des scripts est déjà séparé de la compilation : `TryRebuildAndReload` ne touche au monde qu'après un build réussi. Pour les plugins, `EditorPluginReloadCoordinator.TryReload` fait de même.
- `BackgroundPublication` montre déjà le modèle : une tâche de fond, lue à chaque image (`GameEditor.UpdatePublication`). Le journal de l'éditeur accepte les lignes d'un autre fil.
- La commande distante `play.start` (`CasaEngine.Editor/Remote/EditorRemoteViewCommands.cs`) attend que Play ait démarré au retour de l'appel. `RemoteCall.Defer` existe pour répondre plus tard.
- Créer un projet compile aussi sur le fil de l'interface (`EditorProjectAuthoringService.cs:183`).

## What Changes

- La compilation tourne en arrière-plan ; l'éditeur reste utilisable et l'affiche.
- Play démarre tout seul quand elle réussit. Cliquer de nouveau sur Play abandonne la demande de Play.
- Les scripts sont chargés sur le fil de l'interface, jamais pendant un geste.
- L'attente des derniers messages a une limite.
- `play.start` répond quand Play a démarré ou échoué.

Hors périmètre : compiler plus vite ; compiler à chaque sauvegarde ; le chargement des scripts, qui garde sa courte pause ; le déchargement de l'ancien code.

## Capabilities

### New Capabilities

- `editor-script-builds` : ajoute la compilation en arrière-plan. La capacité est créée par `repair-editor-script-builds`, pas encore archivé.

### Modified Capabilities

Aucune.

## Impact

`CasaEngine.EditorServices/Scripting/`, `CasaEngine.EditorServices/Plugins/EditorPluginReloadCoordinator.cs`, `CasaEngine.Editor/GameEditor.cs`, `GameEditor.Plugins.cs`, `Remote/EditorRemoteViewCommands.cs`. Rien dans le runtime.

`EditorScriptBuildService` est partagé avec la publication : ses compilations gardent leurs règles.

## Documentation Impact

- **Engine** : aucun.
- **Editor** : `docs/editor/scripting-and-coroutines-editor.md`, `docs/editor/editor-plugins.md`, `docs/editor/editor-remote-control.md`.
- **Architecture** : `docs/architecture/scripting-and-coroutines.md`, fils d'exécution et limite D2 retirée.
- **Tutorials** : aucun changement attendu ; à vérifier sur le diff.
- **ADR** : nouvel ADR, numéro à attribuer.
- **Screenshots** : l'état de compilation dans la barre de la vue.
- **Examples** : aucun.
- **Documentation validation** : `check_docs.py --strict`, et la ligne S07 de la couverture.
