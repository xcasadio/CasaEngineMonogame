# Proposal

## Why

Dans une cutscene, `Wait` sert à deux choses : retarder l'action suivante, ou faire durer une fin (tour de boucle, bloc, cutscene). Pour un délai, `At` fait la même chose (ADR-0141), garde le délai comme une donnée de l'action et se règle en glissant l'action dans la timeline. Un `Wait` devant une action ajoute une barre dans la ligne Flow, et l'action qui le suit ne se glisse pas.

L'auteur a décidé le 2026-12-26 de garder `Wait` pour les seules fins.

## Faits vérifiés (`79c51372d`)

- `At` et `Wait` partagent le même code d'attente (`CutsceneActionCoroutineFactory.cs:49-55`, `1106-1125`). Le test existant tolère pourtant une mise à jour d'écart (`AtCutsceneActionTests.cs:127`).
- Une action se glisse si elle est la première de son `At` ; au milieu d'une `Sequence`, elle ne se glisse pas (`CutscenePlacement.cs:104-132`).
- `Wait` est proposé partout par `Add` et `Add here` (`CutsceneActionCatalog.cs:37`).
- Un fichier de version 1 devient des `Wait` au chargement (`CutsceneAssetUpgrader.cs:138`).
- Dans ce dépôt, 21 `Wait` de 15 fichiers `.cutscene` et 23 `Wait` de 9 démos C# sont devant une action.

## What Changes

- **Règle** : un `Wait` est « devant une action » si, dans la même `Sequence`, le même `At` ou le même `Repeat`, une action autre qu'un `Wait` vient après lui. Sinon il fait durer une fin, et rien ne change. Un enfant direct d'un `Parallel` fait toujours durer le bloc.
- **Signal** : la ligne d'état donne le nombre de `Wait` devant une action et dit quoi faire (`Wrap in > At`). L'Inspector le dit aussi pour le `Wait` choisi. Aucun bouton, aucune marque sur les lignes de l'arbre ni sur les barres.
- **Ajout** : `Add` refuse un `Wait` là où il serait devant une action, et dit quoi faire à la place.
- **Règle pour qui écrit des cutscenes**, convertisseur ou auteur : un `At` par instant, avec toutes ses actions ; aucune addition de durées qui change la mise à jour. Elle est écrite dans le guide des cutscenes et dans l'ADR-0542.
- **Exemples et démos** du moteur passés à `At` à la main, avec un test qui les garde ainsi.
- **Test strict** : chaque action au même numéro de mise à jour avant et après, écrit avant de toucher aux exemples.

**Hors périmètre :** toute conversion de `Wait` en `At` par l'éditeur, runtime, format, validateur, renommage de `Wait`, mise à niveau des fichiers de version 1, `WaitSignal`, option `wait` des autres actions, attentes des scripts C#, projets qui utilisent le moteur. Les convertisseurs de ces projets suivent la règle dans leurs propres dépôts : leurs cutscenes doivent sortir déjà écrites avec `At`.

## Capabilities

### New Capabilities

- `cutscene-wait-editing` : ce que l'éditeur signale et refuse pour les `Wait` d'une cutscene.

### Modified Capabilities

- `cutscene-actions` : l'égalité exacte entre un `Wait` suivi d'actions et un `At` devient une exigence testée. Le comportement ne change pas.

## Impact

- **Services d'édition** : une analyse en lecture seule dans `CasaEngine.EditorServices/Cutscenes/`.
- **Éditeur** : `CutsceneAssetInspectorPanel.cs`, `CutsceneDetailsPanel.cs` et `Cutscenes/CutsceneActionMenu.cs`.
- **Runtime** : aucun fichier. Aucune dépendance. Aucun fichier existant n'est refusé ni réécrit.

**Départ du code : après la fusion dans `main` de `integration/asset-picking`, puis de `refactor/remove-psx-audio`**, qui contient déjà la première. Fichiers communs :

| Lot | Fichiers communs |
|---|---|
| `integration/asset-picking` | `CutsceneAssetInspectorPanel.cs`, `CutsceneDetailsPanel.cs`, `CutsceneAssetInspectorPanelTests.cs`, `docs/decisions/README.md`, `docs/documentation-coverage.md` |
| `refactor/remove-psx-audio`, en plus | `docs/engine/demos-and-samples.md`, `docs/images/README.md` ; aucun code de cutscene |

## Documentation Impact

- **Engine** : `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md` et `data-driven-screens.md` (rôle de `Wait`, exemples JSON) ; dans `cutscenes.md`, une section « Writing delays » pour les auteurs de convertisseurs ; `demos-and-samples.md` et `demos-check-notes.md` si une ligne décrit un `Wait` remplacé.
- **Editor** : `cutscene-editor.md` (signal, ajout).
- **Architecture** : `cutscenes.md`, une phrase sur le rôle de `Wait` et l'ADR.
- **Tutorials** : `cutscene.md` ; son étape 4 ajoute une action après un `Wait`, donc le signal y apparaît.
- **ADR** : 0542.
- **Screenshots** : la ligne d'état avec le signal ; `tutorials/cutscenes-edited.png` à refaire.
- **Examples** : 15 fichiers `.cutscene`, 9 démos, README de quatre exemples.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, relecture par `doc-verifier`, ligne S22 de `docs/documentation-coverage.md`.

## Approbation

Plan approuvé par l'auteur le 2026-12-26, avec une correction : « Pas de bouton pour convertir les wait en At, il faut que les cutscenes créées par les convertisseurs soient déjà optimisées. Pour le reste OK. »

- **Q1** : un `At` prend toutes les actions de son instant, jusqu'au prochain `Wait`. **Q2** : deux `Wait` de suite deviennent deux `At` l'un dans l'autre. Ces deux réponses sont la règle des convertisseurs et des fichiers écrits à la main.
- **Q3** : `Add` refuse un `Wait` devant une action.
- **Q4** : aucune marque dans l'arbre.
