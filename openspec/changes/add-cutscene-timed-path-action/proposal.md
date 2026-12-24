# Proposal

## Why

Aucune action de cinématique ne sait aujourd'hui faire suivre à une entité un chemin de points dont chacun est atteint à un instant donné, ni émettre un événement quand un point est atteint. Les faits vus dans le code, au commit `77bbb39fd` de `main` :

- `MoveTo` (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:51-69`, `:1401-1430`) mène un `CharacterControllerComponent` vers une destination unique par une requête du système de mouvement (`CharacterMotionSystem.MoveTo`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs:85-102`). L'entité marche à sa vitesse, avec l'accélération de ses réglages (`CharacterControllerComponent.cs:827-829`) : l'instant d'arrivée n'est pas une donnée.
- `MoveBy`, `MoveRelative`, `FaceEntity` et `RestoreTransform` (`CutsceneActionCoroutineFactory.cs:576-725`) suivent l'horloge de lecture, linéairement, sur un seul segment. Ils sont refusés au démarrage sur une entité qui a un `CharacterControllerComponent` ou un corps physique dynamique (`GetTransformDriverReason`, `CutsceneActionCoroutineFactory.cs:1634-1657` ; ADR-0303, point P8). L'ADR-0303 note que suspendre un contrôleur pendant un geste « would be a separate change » (`docs/decisions/0303-cutscenes-drive-entity-gestures.md:54`).
- Un jeu qui veut une marche scriptée au temps exact doit donc la programmer lui-même : lancer un `Event`, appeler `CharacterControllerComponent.Teleport` à chaque mise à jour avec la position interpolée sur son chemin, jouer ses sons de pas, puis attendre un second `Event` de fin posé sur la frise. C'est ce que fait aujourd'hui un projet de jeu de l'auteur, comme écart provisoire consigné : il contourne la frise des cinématiques du moteur pour un besoin générique.

Les moteurs de référence offrent ce besoin dans leur outil de cinématique : clés de position à des instants (piste d'animation enregistrée de Unity Timeline, piste `TYPE_POSITION_3D` de Godot) et événements posés sur la frise (Signal Emitters de Unity, Event Track de Unreal Sequencer, piste `TYPE_METHOD` de Godot). Le détail et les sources sont dans `design.md`.

## What Changes

- **Nouvelle action de cinématique `FollowPath`** : elle déplace une entité le long d'une liste de points, chaque point portant son instant en secondes depuis le début de l'action. Entre deux points, la position est linéaire ; avant le premier instant, l'entité est au premier point ; après le dernier, au dernier point. La position finale est exacte.
- **Événements sur les points** : un point peut porter un événement (nom et texte libre), émis par l'événement existant `CutsceneDirector.EventRaised` (ADR-0302) quand l'horloge de lecture atteint l'instant du point. Chaque événement est émis une fois, dans l'ordre des points, même si une seule mise à jour en franchit plusieurs.
- **Entité à contrôleur de personnage acceptée** : contrairement aux gestes de l'ADR-0303, l'action accepte une entité qui a un `CharacterControllerComponent` ; elle pose alors sa position par le contrôleur. Une entité à corps physique dynamique reste refusée.
- **Orientation optionnelle** vers la direction de marche, autour de l'axe vertical du monde, avec un décalage en degrés comme `FaceEntity`.
- **Attente de la fin** : l'action se termine à la fin de sa durée, qui vaut par défaut l'instant du dernier point et peut être plus longue. Elle bloque sa séquence comme `MoveBy` ; un `Parallel` la rend concurrente.
- **Pilotée par le temps** (horloge de lecture, échelle de temps comprise), jamais par un nombre d'images ; elle suit aussi l'horloge avancée par le jeu (ADR-0304), comme `MoveBy`.
- **Éditeur de cinématiques** : l'action dans le catalogue (catégorie des déplacements), son résumé, sa durée dans la frise, l'édition de ses champs simples ; l'édition de la liste des points est une question ouverte (`design.md`, Q8).
- **Sample, documentation, ADR** : une démonstration dans un sample qui a un contrôleur de personnage, la documentation des cinématiques et de l'éditeur, un ADR pour le format et la règle de pose sur un contrôleur.

Aucun changement incompatible : un fichier `.cutscene` existant se lit à l'identique ; aucune API publique existante ne change.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `cutscene-actions` :
  - une exigence ajoutée reconnaît le type `FollowPath` ; l'exigence « Jeu d'actions reconnues » n'est pas modifiée ici (son texte dépasse la limite de longueur de la validation stricte, et elle est déjà en retard sur le code : `design.md`, Q11) ;
  - nouvelles exigences pour le format de `FollowPath`, la position dans le temps, les événements sur les points, l'entité à contrôleur, l'orientation, la validation et l'arrêt de la lecture.

## Impact

- **Runtime** (`CasaEngine`) :
  - `CasaEngine/Framework/Cutscenes/` : une classe `FollowPathCutsceneActionData` et son point, `CutsceneActionTypes`, `CutsceneActionCoroutineFactory`, `CutsceneValidator`, `Serialization/CutsceneAssetJsonSerializer` ; la documentation XML de `CutsceneEventNotification.Action` ;
  - aucun changement de `CharacterControllerComponent` n'est prévu (pose par `Teleport`, `design.md` D4).
- **Éditeur** (`CasaEngine.EditorServices/Cutscenes/`) : `CutsceneActionCatalog`, `CutsceneActionPropertyEditor`, `CutsceneActionSummary`, `CutsceneActionDuration`, `CutsceneTimelineProjection`, `CutsceneReadOnlyDocumentBuilder` ; l'aperçu `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` si l'action y demande un cas.
- **Tests** : `CasaEngine.Tests/Cutscenes/` et `CasaEngine.Tests/EditorServices/Cutscenes/`.
- **Sample** : `Projects/WalkMeshSample` (il a un contrôleur de personnage et pas encore de cinématique ; choix à confirmer, `design.md` Q9).
- **Docs** : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/editor/cutscene-editor.md`, un ADR dans `docs/decisions/`.
- Aucune nouvelle dépendance.
