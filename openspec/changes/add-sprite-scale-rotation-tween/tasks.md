# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Animation d'échelle et de rotation dans le composant sprite

- [ ] ⏳ 1.1 Ajouter à `StaticSpriteComponent` l'état des animations d'échelle et de rotation, pilotées par le temps :
  - les méthodes de démarrage (`StartScale`, `StartRotation`) et d'arrêt (`StopScale`, `StopRotation`) ;
  - `StopMotionAndTint` arrête aussi les deux nouvelles animations ;
  - l'avance dans `Update`, et l'angle suivi en degrés (design, décisions 2 à 5).

  Validation : des tests dans `CasaEngine.Tests/Scene/StaticSpriteComponentMotionTintTests.cs` (ou un voisin `StaticSpriteComponentScaleRotationTests.cs`) couvrent :
  - la valeur linéaire à chaque pas, la cible exacte à la fin, et une durée nulle ;
  - le remplacement en cours de route, et 0 → 720 en deux tours ;
  - le même résultat au même temps écoulé avec des mises à jour de 1/30 et de 1/144 de seconde, et l'échelle de temps prise en compte ;
  - l'arrêt par `StopMotionAndTint` ;
  - aucune allocation dans `Update` avec les quatre animations en cours (déplacement, teinte, échelle, rotation).

  Build `CasaEngine.MonoGame.sln` et tests verts.

## 2. Actions de cinématique

- [ ] ⏳ 2.1 Créer les deux classes `ScaleSpriteCutsceneActionData` et `RotateSpriteCutsceneActionData`. Les ajouter à `CutsceneActionTypes`, au chargement et à l'écriture de `CutsceneAssetJsonSerializer`, et aux règles de `CutsceneValidator` (domaines de la spec). Validation : des tests d'aller-retour, et un test d'erreur de validation par champ et par action (dont `scale_x` −1 et `duration` absente). Un fichier sans les nouvelles actions se relit à l'identique. Build et tests verts.
- [ ] ⏳ 2.2 Exécuter les deux actions dans `CutsceneActionCoroutineFactory`, sur le modèle de MoveSprite et TintSprite :
  - une entité sans StaticSpriteComponent fait échouer la lecture ;
  - les deux actions sont ajoutées à `CutsceneDirector.GetWorldTimeReason` ;
  - `$role` est accepté dans `entity` (`CutsceneRoles`).

  Validation : des tests de lecture couvrent la séquence qui continue dans la même mise à jour, ShowSprite qui arrête une rotation, l'échelle, la rotation et MoveSprite ensemble dans un Parallel, le refus sur un directeur avancé par `Step()`, et un rôle résolu. Build et tests verts.
- [ ] ⏳ 2.3 Mettre à jour la doc runtime `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` :
  - les deux actions, leurs champs et unités ;
  - le principe « temps, pas frames » ;
  - le pivot `Origin` de l'asset ;
  - les limites du design : `Orientation` remplacée par une rotation pure autour de Z, échelle 0, durée plus courte qu'une mise à jour ;
  - le sens de l'angle, une fois mesuré par le sample (tâche 4.1).

  Écrire l'ADR du format avec le skill `adr` (statut `Proposed`) et mettre à jour l'index `docs/decisions/README.md`. Validation : `python -I Tools/check_docs.py --strict` sur les fichiers touchés, sans violation.

## 3. Éditeur de cinématiques

- [ ] ⏳ 3.1 Ajouter les deux actions à `CutsceneActionCatalog` (catégorie Sprites), à `CutsceneActionPropertyEditor`, à `CutsceneActionSummary`, à `CutsceneReadOnlyDocumentBuilder` et à `CutsceneTimelineProjection`. La timeline dessine une barre de `duration` sur la ligne de l'entité et retourne une durée de 0, comme TintSprite. Validation : les tests de `CasaEngine.Tests/EditorServices/Cutscenes/` (catalogue, éditeur de propriétés, résumé, projection de la timeline) sont étendus aux deux actions. Build `CasaEngine.Editor.MonoGame.sln` et tests verts.
- [ ] ⏳ 3.2 Vérifier dans l'éditeur, en aperçu, une cinématique qui utilise les deux actions : ajout depuis le catalogue, édition des champs, barre dans la timeline, lecture dans l'aperçu. Mettre à jour `docs/editor/cutscene-editor.md`. Validation : la vérification visuelle est notée sous la tâche, et `check_docs.py` passe sans violation. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.

## 4. Sample

- [ ] ⏳ 4.1 Ajouter à `Projects/SpriteCutsceneSample` la cinématique du design (décision 9) : zoom anisotrope, dépassement ×1 → ×3 → ×1, deux tours, et un Parallel d'échelle, de rotation et de déplacement. La déclarer dans le README du sample. Validation :
  - `SpriteCutsceneSampleDataTests` vérifie le chargement et la validation des nouvelles données ;
  - le sample est lancé au moins une fois et le sens de rotation observé est noté (il complète la doc de 2.3) ;
  - build et tests verts.

  La tâche reste 🧪 tant que l'auteur n'a pas vu le sample.

## 5. Intégration

- [ ] ⏳ 5.1 Faire tourner les deux builds complets et toute la suite de tests, puis `openspec validate --all`. Faire vérifier le changement par l'agent `verifier` (action de cycle de vie `independent-review`). Validation : sorties des commandes et verdict du verifier notés sous la tâche.

## Workflow follow-up

- Recette de l'auteur sur le sample et l'éditeur (tâches 3.2 et 4.1 en 🧪 jusque-là).
- Passage de l'ADR de `Proposed` à `Accepted` après la recette.
- `openspec archive add-sprite-scale-rotation-tween` après la fusion. Le changement du projet consommateur qui en dépend pourra alors sortir de ⚠️.
