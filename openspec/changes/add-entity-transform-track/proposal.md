# Proposal

## Why

Une séquence doit pouvoir animer la transformation complète d'une entité : la soulever, la faire tomber, la basculer sur n'importe quel axe, la grandir, puis la rendre à sa pose. Unity le fait avec une piste d'animation de `Transform`, Unreal avec la piste Transform du Sequencer, Godot avec les pistes de position, de rotation et d'échelle d'un `AnimationPlayer`.

CasaEngine n'a que des gestes simples. `MoveBy` est linéaire et ne tourne qu'autour de l'axe vertical, et aucune action n'anime l'échelle.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`b59012862`)

- `MoveBy`, `MoveRelative`, `FaceEntity` et `RestoreTransform` partagent `GestureProgress` et finissent sur la valeur exacte (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:640-800` et `:1192`). Une lecture arrêtée laisse l'entité où elle est (ADR-0303).
- `RestoreTransform` rend la position et l'orientation relevées au début de la lecture, pas l'échelle (`CutsceneDirector.cs:634`).
- `GetTransformDriverReason` refuse une entité que la physique dynamique ou un contrôleur de personnage déplace.
- `EffectTrack` porte des clés en secondes, lues au temps du monde ou au pas d'une horloge du jeu, sans allocation. Sa loi est `step`, `linear` ou `ease`, pour toute la piste (`CasaEngine/Framework/Effects/EffectTrack.cs`).
- Le rendu interpolé d'une racine attachée couvre déjà l'échelle (ADR-0350).
- La forme d'un corps physique est créée avec l'échelle du moment (`PhysicsBaseComponent.cs:264-275`).
- `add-sprite-scale-rotation-tween`, non commencé, ne concerne que les sprites.

## What Changes

- **Action de cutscene `AnimateTransform`** : pistes de position, de rotation sur trois axes et d'échelle, relatives à la pose de départ, en secondes.
- **Retour** : par les clés, ou par `at_end: "restore"`, qui vaut aussi pour une lecture arrêtée.
- **Loi par clé** : une clé peut fixer la loi du segment qu'elle ouvre. Deux lois s'ajoutent, `accelerate` et `decelerate`, à accélération constante. Elles servent aussi aux pistes `.vfx`.
- **Éditeur** : édition des clés, timeline, annulation, enregistrement et aperçu.
- **Démo, documentation et ADR-0437** (`Proposed`).

Aucun changement incompatible : l'action et les clés de loi sont additives.

### Hors périmètre

- Animer un os, un composant autre que la racine, ou une entité que la physique dynamique déplace.
- Mettre à l'échelle les formes de collision.
- Des tangentes de Hermite : la piste de caméra les a (ADR-0348), ces clés n'en ont pas besoin.
- L'échelle et la rotation d'un sprite, qui restent à `add-sprite-scale-rotation-tween`.

## Capabilities

### New Capabilities

- `entity-transform-animation` : l'action, ses pistes, son retour, les lois par clé.

### Modified Capabilities

- `cutscene-actions` : le type `AnimateTransform` rejoint le jeu d'actions reconnues.

## Impact

- **Runtime** : `EffectTrack.cs`, `VisualEffectAssetJsonSerializer.cs` (lecture et écriture des clés, à partager), nouvelle classe de données, sérialiseur, validateur, fabrique de coroutines et `CutsceneDirector.cs`.
- **Éditeur** : catalogue, propriétés, durée, résumé, timeline et document des cutscenes ; éditeur de clés des effets, à partager.
- **Tests** : `CasaEngine.Tests/Cutscenes/`, `CasaEngine.Tests/Effects/`, tests de l'éditeur.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md`, `visual-effects.md` (loi par clé).
- **Editor** : `docs/editor/cutscene-editor.md`.
- **Architecture** : aucune ; pas de nouveau système.
- **Tutorials** : `docs/tutorials/cutscene.md`, une courte étape.
- **ADR** : ADR-0437, `Proposed`, et l'index.
- **Screenshots** : la démo en vol et au retour.
- **Examples** : la démo « Entity transform track ».
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; ligne S22 de `docs/documentation-coverage.md`.
