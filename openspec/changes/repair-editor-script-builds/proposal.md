## Why

Cinq points du lot C du bilan de la rétrodocumentation : l'éditeur peut lancer du vieux code sans le dire, se fermer si `dotnet` manque, et remplir le disque. L'auteur a accepté le lot le 2026-12-31.

## What Changes

Faits relus au `c8050e70e` :

- Sans `dotnet` dans le PATH, l'erreur n'est pas rattrapée (S07-D3, `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs:54`). La compilation des plugins passe par le même service.
- Chaque compilation laisse un dossier dans `<projet>/.casaeditor/script-build/` et une copie dans `%TEMP%/casaeditor-scripts/`, jamais supprimés (S07-D4, `EditorScriptReloadCoordinator.cs:131`, `EditorScriptAssemblyService.cs:40`).
- Un nouveau projet reçoit un message d'erreur et un commentaire en français (S07-D9, `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs:184`).
- Un éditeur installé dans un dossier dont le nom contient `&` écrit un fichier de build invalide (S07-D10, même fichier, `:284`).
- Supprimer un script puis lancer Play ne recompile pas (S07-D11, `EditorScriptReloadCoordinator.cs:38`) : seules les dates des fichiers présents sont comparées. Les plugins utilisent la même comparaison.

Hors périmètre : **S07-D2** (l'éditeur est figé pendant la compilation, jusqu'à trois minutes). Il est de taille L. L'auteur l'a accepté le 2026-12-31, pour plus tard. Il demande son propre changement, car lancer Play deviendrait asynchrone.

Branche voisine : `xcasadio/editor-script-unload` touche aussi `EditorScriptAssemblyService.cs`, pour libérer l'ancienne assembly. Elle ne traite aucun de ces cinq points. Une copie encore chargée ne peut pas être supprimée : la tâche 1.2 le prévoit et ne reprend pas ce travail.

## Capabilities

### New Capabilities

- `editor-script-builds` : compilation des scripts et des plugins depuis l'éditeur, et fichiers d'un nouveau projet de scripts.

### Modified Capabilities

Aucune.

## Impact

`EditorScriptBuildService`, `EditorScriptReloadCoordinator`, `EditorScriptAssemblyService`, `EditorGameplayProjectScaffolder`. Pas de changement dans `GameEditor.cs`, donc aucun fichier commun avec `protect-editor-documents`. Aucun format d'asset. Un projet existant garde ses fichiers de build : seuls les nouveaux projets reçoivent les textes anglais.

## Documentation Impact

- Engine : aucun.
- Editor : `docs/editor/scripting-and-coroutines-editor.md`, `gameplay-csproj-scaffolding.md`, `editor-plugins.md`.
- Architecture : `docs/architecture/scripting-and-coroutines.md`.
- Tutorials : aucun.
- ADR : 0578 (ce que l'éditeur garde de ses compilations, et comment il sait qu'elles sont à jour).
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
