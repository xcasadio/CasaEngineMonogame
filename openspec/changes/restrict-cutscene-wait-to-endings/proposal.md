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
- **Conversion** : « Convert to At » pour le `Wait` choisi, « Convert N waits to At » pour toute la cutscene. Une seule entrée d'annulation dans les deux cas.
- **Signal** : un compte dans la ligne d'état et un bouton dans l'Inspector. Aucune marque sur les lignes de l'arbre ni sur les barres.
- **Ajout** : `Add` refuse un `Wait` là où il serait devant une action, et dit quoi faire à la place.
- **Exemples et démos** du moteur passés à `At`, avec un test qui les garde ainsi.
- **Test strict** : chaque action au même numéro de mise à jour avant et après, écrit avant toute conversion.

**Hors périmètre :** runtime, format, validateur, renommage de `Wait`, conversion automatique à l'ouverture ou à la sauvegarde, `WaitSignal`, option `wait` des autres actions, attentes des scripts C#, projets qui utilisent le moteur, fusion de plusieurs `Wait` en un seul délai.

## Capabilities

### New Capabilities

- `cutscene-wait-editing` : ce que l'éditeur dit, propose et convertit pour les `Wait` d'une cutscene.

### Modified Capabilities

- `cutscene-actions` : l'égalité exacte entre un `Wait` suivi d'actions et un `At` devient une exigence testée. Le comportement ne change pas.

## Impact

- **Services d'édition** : une analyse et une commande nouvelles dans `CasaEngine.EditorServices/Cutscenes/`.
- **Éditeur** : `CutsceneAssetInspectorPanel.cs`, `CutsceneDetailsPanel.cs`, `Cutscenes/CutsceneActionMenu.cs`, et `GameEditor.cs` pour deux opérations d'automatisation.
- **Runtime** : aucun fichier. Aucune dépendance. Aucun fichier existant n'est refusé ni réécrit.

**Départ du code : après la fusion dans `main` de `integration/asset-picking`, puis de `refactor/remove-psx-audio`**, qui contient déjà la première. Fichiers communs :

| Lot | Fichiers communs |
|---|---|
| `integration/asset-picking` | `CutsceneAssetInspectorPanel.cs`, `CutsceneDetailsPanel.cs`, `GameEditor.cs`, `CutsceneAssetInspectorPanelTests.cs`, `docs/decisions/README.md`, `docs/documentation-coverage.md` |
| `refactor/remove-psx-audio`, en plus | `docs/engine/demos-and-samples.md`, `docs/images/README.md` ; aucun code de cutscene |

## Documentation Impact

- **Engine** : `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md` et `data-driven-screens.md` (rôle de `Wait`, exemples JSON) ; `demos-and-samples.md` et `demos-check-notes.md` si une ligne décrit un `Wait` converti.
- **Editor** : `cutscene-editor.md` (signal, conversion, ajout, automatisation).
- **Architecture** : `cutscenes.md`, une phrase sur le rôle de `Wait` et l'ADR.
- **Tutorials** : `cutscene.md` ; son étape 4 ajoute une action après un `Wait`, donc le signal y apparaît.
- **ADR** : 0542.
- **Screenshots** : Inspector avec le bouton ; `tutorials/cutscenes-edited.png` à refaire.
- **Examples** : 15 fichiers `.cutscene`, 9 démos, README de quatre exemples.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, relecture par `doc-verifier`, ligne S22 de `docs/documentation-coverage.md`.

## Questions à l'auteur

Le plan suit le conseil ; une autre réponse change les tâches citées.

- **Q1 — Quelles actions entrent dans l'`At` ?** Conseil : toutes celles qui suivent, jusqu'au prochain `Wait`. Un instant donne un seul bloc, facile à lire. Autre choix : seulement la première ; les autres restent derrière l'`At`. Le jeu est identique. Tâche 2.1.
- **Q2 — Que faire de deux `Wait` de suite ?** Conseil : deux `At` l'un dans l'autre, car le résultat est exact. Les additionner serait plus lisible, mais peut avancer l'action d'une mise à jour ou plus. Tâche 2.1.
- **Q3 — `Add` doit-il refuser un `Wait` placé devant une action ?** Conseil : oui, avec un message qui indique `Wrap in > At`. Autre choix : l'accepter et le signaler ensuite. Tâche 3.2.
- **Q4 — Faut-il aussi marquer chaque `Wait` concerné dans l'arbre ?** Conseil : non. Le compte et le bouton suffisent, et 300 marques noieraient l'arbre. Tâche 3.1.
