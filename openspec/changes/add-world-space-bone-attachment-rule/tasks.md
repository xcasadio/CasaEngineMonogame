# Tasks

Changement proposé le 2026-12-23, en attente de l'approbation de l'auteur (questions Q1 à Q6 de `design.md`). Aucun code avant approbation et lancement. Branche dédiée créée depuis `main` (`e4fa920bb` à la proposition). Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Builds : `dotnet build CasaEngine.MonoGame.sln` et, dès que `CasaEngine.EditorServices` ou l'éditeur est touché, `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Vérifications et ADR

- [ ] ⏳ 1.1 Lever les points à vérifier du design : (a) valeur d'une propriété `[SerializedProperty]` dont la clé est absente du fichier (`SerializedProperties.Load`, ADR-0118) et sort d'une clé inconnue ; (b) recensement de tous les chemins de `SpriteRendererComponent` qui posent le paramètre `World` ou se servent de `WorldMatrix` / `QuadMatrix` (couleur, quad à semi-transparence, texel d'écran, profondeur `FlushDepth`, débogage) ; (c) comportement du texel d'écran (ADR-0301) avec un quad parallèle au plan de l'image ; (d) existence de plusieurs vues dessinées dans la même image (`ViewManager`) et vue passée au vidage. Validation : constats écrits sous la tâche avec fichier:ligne.
- [ ] ⏳ 1.2 Écrire ADR-0356 (règle « monde » de la rotation et de l'échelle de l'attache, décisions 1 et 2, Q1 à Q3) et ADR-0357 (mode face à la caméra du sprite, décision 3, Q4 à Q6), skill `adr`, modèle `docs/decisions/template.md`, section « How modern engines do it » (`bAbsoluteRotation` d'Unreal, `PositionConstraint` d'Unity, `SpriteBase3D.billboard` de Godot), statut `Proposed` ; inscrire les deux dans `docs/decisions/README.md`. Validation : `bash Tools/check-docs.sh --strict` sans violation (ou, s'il dépasse le temps disponible, liens et index vérifiés par script, raison écrite).

## 2. Règle du monde de l'attache

- [ ] ⏳ 2.1 `BoneAttachmentComponent` : propriétés `AbsoluteRotation` (`absolute_rotation`) et `AbsoluteScale` (`absolute_scale`), fausses par défaut, recopiées par le constructeur de copie ; trois matrices du monde selon la décision 2, calcul actuel gardé tel quel sans règle. Validation : tests des scénarios de `bone-attachment` de ce changement dans `CasaEngine.Tests/Animation/BoneAttachmentComponentTests.cs` (entité qui tourne : rotation du monde identité et position qui suit l'os ; rotation locale choisie ; modèle à l'échelle 0,01 ; même position avec ou sans la règle ; décalage dans le repère de l'os sous rotation du monde ; aucune allocation à la lecture ; aller-retour éditeur et `Clone`) ; tests existants de l'attache verts sans modification ; builds des deux solutions et tests verts.
- [ ] ⏳ 2.2 Entité enfant sous une attache du monde. Validation : test dans `CasaEngine.Tests/Animation/EntityParentAttachmentTests.cs` (racine d'entité enfant avec décalage D et rotation R : position = attache + D dans les axes du monde, rotation du monde R, pour plusieurs rotations du parent autour de l'axe vertical ; monde existant inchangé) ; build et tests verts.
- [ ] ⏳ 2.3 Documenter la règle dans `docs/engine/skinned-mesh-animation.md` (« Bone attachments » : clés, priorité sur `follow_*`, position, limites : `Position` d'un enfant sous une rotation du monde non identité, cisaillement) et mettre à jour `Verified against` et la ligne de `docs/engine/README.md`. Validation : `bash Tools/check-docs.sh --strict` (ou vérification par script, raison écrite).

## 3. Sprite face à la caméra

- [ ] ⏳ 3.1 `StaticSpriteComponent` : énumération `SpriteBillboardMode` (`None`, `FaceCamera`), propriété `Billboard`, clé `billboard` lue avec erreur nommée et écrite par `EditorEntityJsonSerializer` seulement si elle n'est pas `None` ; boîte englobante du mode selon la décision 3. Validation : tests de lecture (clé absente, valeur inconnue), aller-retour éditeur, boîte qui contient le quad dans toute orientation ; builds des deux solutions et tests verts.
- [ ] ⏳ 3.2 `SpriteRendererComponent` : mode passé avec l'entrée, rotation remplacée au vidage par celle de la caméra de la vue, sur chaque chemin recensé en 1.1. Validation : tests dans `CasaEngine.Tests/Scene/StaticSpriteWorldTransformTests.cs` ou voisin (caméra qui tourne : quad parallèle au plan de l'image, comparé au sprite enfant de caméra de `ASpriteChildOfATiltedCamera_LiesInAPlaneOfTheCamera_AndFacesIt` ; parent tourné ; mode désactivé identique à avant ; collision inchangée ; clé de tri inchangée ; un test par chemin de dessin recensé) ; aucune allocation au dessin ; build et tests verts.
- [ ] ⏳ 3.3 Documenter le mode dans `docs/engine/oriented-sprites.md` (section voisine de « Attaching a picture to a camera ») et `docs/engine/static-sprite-component.md` (clé `billboard`) ; limites (gizmo qui montre l'orientation du composant, pas de roulis, pas d'axe fixe). Validation : `bash Tools/check-docs.sh --strict` (ou vérification par script, raison écrite).

## 4. Démo

- [ ] ⏳ 4.1 Étendre `TextureFlipbookBoneAttachmentDemo` : le personnage tourne sur lui-même ; une entité enfant attachée à la main avec `absolute_rotation` et `absolute_scale` porte un sprite `FaceCamera` décalé dans les axes du monde ; la barre actuelle (position seule) reste pour comparaison. Section de `docs/engine/demos-check-notes.md` mise à jour. Validation : démo lancée une fois, observations notées ; reste 🧪 jusqu'à la recette de l'auteur.

## 5. Intégration

- [ ] ⏳ 5.1 Builds complets des deux solutions, suite de tests complète, `openspec validate --all`, revue par l'agent `verifier` (action `independent-review`). Validation : sorties et verdict notés sous la tâche.

## Workflow follow-up

- Archivage après celui de `add-mesh-texture-flipbook-and-bone-attachment` (la capacité `bone-attachment` n'est pas encore dans `openspec/specs/`).
- Passage d'ADR-0356 et ADR-0357 de `Proposed` à `Accepted` après la recette.
