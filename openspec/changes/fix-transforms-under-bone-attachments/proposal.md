# Proposal

## Why

Une attache d'os (`BoneAttachmentComponent`, ADR-0426) place ce qu'elle tient par les matrices monde. Plusieurs calculs voisins ignorent encore l'os, la règle du monde (ADR-0402) ou l'attache que nomme une entité enfant (ADR-0427). Un sprite animé tenu par une main peut ainsi être dessiné à une autre taille que celle de sa matrice.

Faits lus dans le code à `c0790fec7` (aucun test lancé ; les conséquences marquées « déduit » viennent de la lecture) :

- **A. `Scale` sous une attache.** `SceneComponent.GetParentStretch` (`CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:252-269`) multiplie le `LocalScale` de tous les ancêtres, et `MeasureParentStretch` (`:291-311`) suit leurs matrices locales. Aucun ne lit l'os, `AbsoluteScale` ni `AbsoluteRotation`. `AnimatedSpriteComponent.cs:546` et `VideoSpriteComponent.cs:463` dessinent avec `Scale`. Déduit : sous un modèle à l'échelle 0,01 et une attache `AbsoluteScale`, un sprite animé d'échelle 1 est dessiné à 0,01, alors que sa matrice monde donne 1. L'absence de l'os est une limite écrite (`docs/engine/skinned-mesh-animation.md:182`).
- **F. Écriture de `Position` d'une attache.** `BoneAttachmentComponent.cs:153` ne redéfinit que la lecture. L'écriture héritée (`SceneComponent.cs:157-173`) inverse la matrice du modèle sans l'os. Déduit : la valeur relue diffère de la valeur écrite dès que l'os n'est pas à l'identité.
- **B. Grille de texels.** `ScreenTexelGrid.AppendWorld` et `AppendWorldNoScale` (`CasaEngine/Framework/Rendering/ScreenTexelGrid.cs:89-108`) ne multiplient que les matrices locales. Déduit : un sprite statique avec `ScreenTexelSnap`, sous une attache, reçoit une grille calculée ailleurs que son quad. Un sprite face à la caméra n'est pas touché (`SpriteRendererComponent.cs:1116-1123`).
- **C. Articulation dessinée.** `SkinnedMeshComponent.IsDrawnJointSpatialParent` (`SkinnedMeshComponent.cs:385-397`) compare la source à la racine de l'entité parente, sans regarder l'attache nommée. Déduit : `BindDrawnJointXZ` accepte un modèle placé par une attache de la source, puis `GetSubmissionWorldMatrix` (`:1036-1051`) compose l'articulation à travers l'attache.
- **D. Horloge de rendu d'un effet.** `VisualEffectRuntime.FindRenderClock` (`VisualEffectRuntime.cs:843-857`) passe d'une entité à la racine de son entité parente. Déduit : une horloge posée sur l'attache, ou sur un modèle qui n'est pas la racine, n'est pas trouvée.
- **E. Horloge d'une entité suivie.** `SharesRenderClock` (`CutsceneActionCoroutineFactory.cs:2369-2374`) a le même parcours. Défaut latent : une entité suivie doit être dans `World.Entities` (`:3437-3448`), où une entité enfant ne figure pas (ADR-0076).

## What Changes

Décisions de l'auteur du 2026-12-26 :

- `AbsoluteScale` vaut aussi pour ce qui est placé sous l'attache.
- `Scale` compte l'échelle de l'os, quand l'attache la suit.
- La règle de signe publiée (ADR-0432) reste : produit des signes des parents et du signe local, axe par axe.

Concrètement :

- `Scale` se lit et s'écrit selon la taille dessinée sous une attache, pour l'attache et pour tout ce qui est dessous.
- Écrire `Position` d'une attache tient compte de l'os.
- La grille de texels, l'articulation dessinée et la recherche d'horloge passent par le parent spatial réel.
- E est inclus dans la proposition, comme tâche séparée que l'auteur peut retirer (Q3 de `design.md`).

**BREAKING** (valeurs, pas signatures) : `Scale` change sous une attache, donc la taille des sprites animés et vidéo tenus par un os, et leur miroir sous `AbsoluteScale`. `BindDrawnJointXZ` refuse un cas accepté à tort. Une chaîne sans attache garde ses valeurs au bit près.

### Hors périmètre

- Le signe et la taille hors attache, les seuils d'écriture (`SceneComponent.cs:20`, `:23`), la taille des corps physiques.
- Une règle « monde » sur tous les composants.
- Assouplir `IsDrawnJointSpatialParent` pour un modèle imbriqué dans une entité enfant, refusé aujourd'hui.
- La pose dessinée de l'attache, traitée par `chantier/attachment-drawn-pose`.
- Le parcours du gizmo (`CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs:200`), qui ignore aussi l'attache : question Q4.

## Capabilities

### New Capabilities

- `attached-entity-hierarchy`: parcours de la hiérarchie d'une entité placée par une attache (horloge de rendu, articulation dessinée).

### Modified Capabilities

- `scene-transforms`: échelle monde sous une attache d'os. Capacité ajoutée par `fix-child-entity-world-pose`, pas encore archivé : le delta ajoute des exigences sans en modifier.
- `bone-attachment`: écriture de la position. Capacité ajoutée par `add-mesh-texture-flipbook-and-bone-attachment`, pas encore archivé : même traitement.
- `sprite-rendering`: grille de texels sous une attache.

## Impact

- **Runtime** : `SceneComponent.cs`, `BoneAttachmentComponent.cs`, `ScreenTexelGrid.cs`, `SkinnedMeshComponent.cs`, `VisualEffectRuntime.cs`, `CutsceneActionCoroutineFactory.cs`.
- **Démo** : un commentaire périmé de `TextureFlipbookBoneAttachmentDemo.cs:174-176`.
- **Éditeur** : aucun fichier, sauf réponse positive à Q4. Le gizmo lit et écrit `Position` et `Scale` : ses valeurs sous une attache changent.
- **Formats et API publique** : aucun changement.
- **Ordre de fusion** : `chantier/attachment-drawn-pose` d'abord (`design.md`, « Branche voisine »).

## Documentation Impact

- **Engine** : `skinned-mesh-animation.md:182` (échelle de l'os), `:204` (`Position` d'un enfant, périmé depuis ADR-0432), `:216` (espace parent appliqué deux fois, périmé depuis ADR-0432) ; `world-and-entities.md:38` (l'attache nommée manque) et `:276` (échelle sous une attache).
- **Editor** : None, sauf réponse positive à Q4.
- **Architecture** : `world-and-entities.md:188` (l'attache nommée manque dans la description de `SpatialParent`).
- **Tutorials** : None, aucun comportement décrit ne change ; à confirmer par une recherche en 4.1.
- **ADR** : un nouveau, au premier numéro libre au moment de la tâche ; mention dans ADR-0432 et ADR-0402.
- **Screenshots** : None, aucune image ne montre un sprite animé sous une attache ; à confirmer en 4.1.
- **Examples** : None, c'est une correction ; la démo existante est lancée une fois.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`.
