# Proposal

## Why

L'exigence « Jeu d'actions reconnues » de `cutscene-actions` annonce « exactement 32 types » et en donne la liste dans son texte. Elle est en retard sur le code : `WaitSignal` (ADR-0344) est déclaré dans `CutsceneActionTypes.cs` mais absent de la liste. Son texte est aussi trop long pour être modifié : y ajouter un seul type dépasse les 500 caractères que `openspec validate --strict` accepte pour une exigence. Chaque changement qui ajoute une action bute donc sur elle (`add-cutscene-timed-path-action`, `design.md` Q11). L'auteur a demandé le 2026-12-23 un petit changement séparé qui la découpe et y ajoute `WaitSignal` (réponse à Q11).

## What Changes

- L'exigence « Jeu d'actions reconnues » ne garde que la règle : le moteur reconnaît les types de la liste et ceux qu'une autre exigence de la spécification ajoute, et aucun autre ; un type inconnu est chargé comme action inconnue, que la validation refuse.
- La liste des types passe dans un scénario « Liste des types », sans nombre, avec `WaitSignal` en plus des 32 types d'aujourd'hui.
- Un scénario « Type inconnu » décrit le refus (`Unknown cutscene action type: …`), qui est le comportement actuel.
- Aucun code ne change.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `cutscene-actions` : l'exigence « Jeu d'actions reconnues » est réécrite (règle seule, liste dans un scénario, `WaitSignal` ajouté).

## Impact

- Code : aucun. Comportement vérifié dans `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`, `Serialization/CutsceneAssetJsonSerializer.cs` (un type inconnu donne `UnknownCutsceneActionData`) et `CutsceneValidator.cs` (erreur `Unknown cutscene action type: <type>.`).
- `add-cutscene-timed-path-action` ajoute `FollowPath` par sa propre exigence « Type d'action FollowPath » (« en plus des types de l'exigence « Jeu d'actions reconnues » »), ce que la nouvelle règle prévoit. Ordre d'archivage : l'un ou l'autre d'abord, les deltas ne se recouvrent pas.
- `add-sprite-scale-rotation-tween` modifie la même exigence avec une liste de 34 types qui n'a ni `WaitSignal` ni `FollowPath`. Archivé après ce changement, son delta écraserait la règle et la liste. Avant de l'exécuter, son delta est à réécrire sur la forme découpée : ajouter `ScaleSprite` et `RotateSprite` à la liste du scénario, ou les reconnaître par une exigence ajoutée, comme `FollowPath`. Ce changement ne touche pas ses fichiers.
