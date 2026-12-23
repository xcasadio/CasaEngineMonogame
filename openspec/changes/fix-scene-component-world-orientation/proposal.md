# Proposal

## Why

L'orientation du monde d'un composant de scène (`SceneComponent.Orientation`) est fausse dès que le composant a un parent ou appartient à une entité enfant : l'accesseur additionne les quaternions au lieu de les composer, et le mutateur ne fait pas l'inverse de l'accesseur. Écrire puis relire `Orientation` sous un parent tourné ne rend pas la valeur écrite ; `Forward` et `Up`, qui en dérivent, sont faux aussi. Le défaut est déjà connu et contourné en deux endroits du moteur ; il bloque tout code qui place un composant par son orientation du monde sous un parent.

Faits vérifiés à `main` = `e4fa920bb` :

- **Accesseur** : `orientation = LocalOrientation`, puis `orientation += Parent.Orientation` et `orientation += Owner.ParentSpaceComponent.Orientation` (`CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:133-150`, additions `:141`, `:146`). `+` sur `Quaternion` additionne les composantes : le résultat n'est ni une composition de rotations ni un quaternion unitaire (avec deux identités, `(0, 0, 0, 2)`).
- **Mutateur** : `orientation = Identity`, puis `orientation *= Quaternion.Inverse(Parent.Orientation)` et `*= Quaternion.Inverse(Owner.ParentSpaceComponent.Orientation)`, enfin `LocalOrientation = value * orientation` (`SceneComponent.cs:151-166`). Il multiplie par l'inverse de valeurs elles-mêmes fausses (l'accesseur des parents) et n'est pas l'inverse de l'accesseur : relire après écriture ne rend pas `value`.
- **Dérivés** : `Forward` et `Up` transforment un axe par `Orientation` (`SceneComponent.cs:205-206`).
- **Matrices justes** : les matrices du monde composent les matrices locales et celles des parents (`SceneComponent.cs:35-75`) ; ce sont elles que le dessin utilise.
- **Défaut déjà écrit** : `AudioScenePose` lit la pose par `WorldMatrixNoScale` « and never from `SceneComponent.Position`, `SceneComponent.Orientation`, `SceneComponent.Forward` or `SceneComponent.Up`, which add the parent values without composing them (wrong under a rotated parent) » (`CasaEngine/Framework/Scene/Entities/Components/AudioScenePose.cs:9-11`) ; la doc des cinématiques le note comme limite O6 (`docs/engine/cutscene_commandes_sequentielles_async_coroutine.md:281`).
- **Sans parent, le résultat est exact** : sans `Parent` ni espace d'entité parente, l'accesseur rend `LocalOrientation` et le mutateur l'écrit tel quel (`SceneComponent.cs:137`, `:153`, `:165`).

## What Changes

- **Accesseur `Orientation`** : sans parent ni espace d'entité parente, il rend `LocalOrientation` exactement, comme aujourd'hui ; sinon il rend la rotation de la matrice du monde sans échelle du composant (`WorldMatrixNoScale`), normalisée. L'orientation lue est donc celle qui place le composant au dessin, attache d'os comprise.
- **Mutateur `Orientation`** : sans parent ni espace d'entité parente, il écrit `LocalOrientation = value` exactement, comme aujourd'hui ; sinon il écrit la rotation locale telle que l'accesseur rende ensuite `value` (à la précision du calcul en simple précision).
- **`Forward` et `Up`** suivent sans changement de code.
- **Test de reproduction** écrit d'abord, en échec sur le code actuel.
- **Changement de comportement (correction)** : les valeurs lues et écrites changent pour un composant qui a un parent ou dont l'entité a un parent ; aucune signature ne change.

### Points à valider par l'auteur

Les questions et les recommandations sont dans `design.md`, « Open Questions » ; la spec suit les recommandations.

## Capabilities

### New Capabilities

- `scene-component-transform` : la transformation du monde d'un composant de scène lue et écrite par ses accesseurs (orientation du monde pour ce changement).

### Modified Capabilities

Aucune.

## Impact

Correction après la tâche 1.1 (voir `tasks.md`) : l'Inspector n'est pas touché (il édite l'orientation locale) ; le gizmo reçoit un composant imbriqué depuis l'arbre des composants, pas par un clic dans la vue ; `LightComponent.Direction` (`Forward`) s'ajoute aux appelants corrigés ; les collisions de sprite et les gestes de cinématique reçoivent une orientation juste mais une `Position` toujours additive.

Appelants recensés (recherche des références de `SceneComponent.Orientation` par le serveur de langage, puis `rg "\.Orientation\b"`) :

- **Inchangés quand l'entité visée n'a pas de parent** (ils lisent ou écrivent tous la racine d'une entité : chemin exact gardé ; l'absence de parent est à confirmer appelant par appelant en tâche 1.1) : actions de cinématique `FaceEntity`, `FollowPath`, `MoveBy` (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:599`, `:603`, `:1065`, `:1204`, `:2036`, `:2186`, `:2227`) ; `CharacterControllerComponent` (`CharacterControllerComponent.cs:606`, `:635` ; `CharacterControllerComponent.WalkMesh.cs:461`) ; `CharacterControllerRootMotionBridgeComponent.cs:93` ; `MaterialPreviewViewport.cs:147` (racine de l'entité d'aperçu, `:128-129`) ; démos `HelloWorldDemo.cs:140`, `MovingAnEntityDemo.cs:152` (racines, `:72`, `:84`), `WorldResumeDemo.cs:500`, `TriangleCollisionFieldDemo.cs:352` ; `Projects/CasaEngine.RPGDemo/Scripts/ScriptEnemySpawner.cs:40` ; les tests qui lisent l'orientation de la racine d'une entité sans parent (`RestoreTransformCutsceneActionTests`, `FaceEntityCutsceneActionTests`, `FollowPathCutsceneActionRuntimeTests`, `CharacterController*Tests`, `ManualClockCutsceneDirectorTests`, `ScreenTexelGridTests.cs:114`, `:118`).
- **Corrigés** (composant avec parent, ou racine d'une entité enfant) : les mêmes appelants quand ils visent une entité enfant (limite O6 levée) ; collisions d'un sprite imbriqué (`StaticSpriteComponent.cs:352`, `:627`) ; gizmo de l'éditeur sur un composant imbriqué (`CasaEngine.Editor/Runtime/DebugTools/GizmoTransformableAdapter.cs:30-31`, `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:676`, `:689`, `:701`, `:720`) ; valeur `Orientation` affichée par l'Inspector (`CasaEngine.Editor/Controls/ComponentEditors/TransformComponentEditor.cs:17`) ; tout code utilisateur qui lit ou écrit l'orientation du monde d'un composant sous un parent.
- **Docs** : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (limite O6), remarque d'`AudioScenePose.cs` ; ADR-0404.
- Aucune nouvelle dépendance ; aucun format de fichier touché (l'orientation sérialisée est la locale).
