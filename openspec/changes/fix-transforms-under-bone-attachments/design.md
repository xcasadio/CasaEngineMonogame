# Design

## Context

Lecture à `c0790fec7` ; lignes citées de cette base. Sur la base de travail (`551a0447a`), le code cité est le même, décalé de 2 lignes dans `BoneAttachmentComponent.cs` et de 3 dans la fin de `SkinnedMeshComponent.cs`, et `GetBoneMatrix` lit en plus l'os dessiné dans la portée de rendu (ADR-0413). Convention du code : vecteurs lignes, matrice monde = matrice locale × repère du parent.

- Sans règle du monde, l'attache a pour matrice `C = L × B × M` : `L` sa matrice locale, `B` l'os réduit aux canaux suivis, `M` la matrice monde du modèle (`BoneAttachmentComponent.cs:180-181`, `:213-267`).
- Sous une règle, la matrice est `échelle × rotation`, à la translation de `C` (`:102-124`). L'échelle est `LocalScale` sous `AbsoluteScale`, sinon celle décomposée de `C`.
- `SpatialParent` est déjà le parent unique : composant parent, sinon attache nommée, sinon racine de l'entité parente (`SceneComponent.cs:47`).
- `SpriteCollisionHelper.GetParentMirrorSigns` (`SpriteCollisionHelper.cs:161-201`) calcule déjà les signes des parents que porte la matrice dessinée, attaches comprises.

Ce que disent les moteurs modernes : Unreal décrit `absolute_scale` par « If RelativeScale3D should be considered relative to the world, rather than the parent » ([SceneComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/SceneComponent)). Godot décrit `Basis.get_scale()` par « Returns the length of each axis of this basis » ([Basis](https://docs.godotengine.org/en/stable/classes/class_basis.html)). Unity dit que `lossyScale` « attempts to match the actual world scale as much as it can » ([lossyScale](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/transform/lossyscale)). La règle de signe par axe est propre au moteur (ADR-0432).

## Goals / Non-Goals

**Goals:** `Scale` et `Position` d'accord avec la matrice monde sous une attache ; un seul parent spatial dans tous les parcours ; aucune allocation ; valeurs au bit près sans attache.

**Non-Goals:** ceux de « Hors périmètre » dans `proposal.md`.

## Decisions

### 1. Le repère du parent, os compris (A et F)

`SceneComponent` reçoit une propriété `private protected virtual Matrix ParentFrameWithScale`, égale à `SpatialParent.WorldMatrixWithScale`. L'attache la redéfinit : `GetBoneMatrix(withScale: true) × SpatialParent.WorldMatrixWithScale`. Seules l'écriture de `Position` et la mesure de `Scale` la lisent.

**Position (F).** Pour un repère `F`, l'écriture donne `LocalPosition = valeur × inverse(F)`. Le refus publié reste : rien ne change si |det F| < 1e-12, un os d'échelle nulle compris. Sous une règle du monde, la translation reste celle de `C`, donc la même formule est juste.

### 2. Formule de `Scale` (A)

Soit `c` le composant, `R` sa rotation locale (celle de la pose présentée s'il y en a une), `F` son repère parent.

1. **Sans parent spatial** : `Scale = LocalScale`, comme aujourd'hui.
2. **`c` est une attache `AbsoluteScale`** : `Scale = LocalScale`, lu et écrit exactement, même sous un modèle d'échelle nulle.
3. **Aucune attache parmi `c` et ses ancêtres** : code actuel, inchangé.
4. **Sinon**, pour chaque axe `i` :
   - `étirement(i) = longueur de la ligne i de la partie 3 × 3 de (R × F)` ;
   - `signe(i) = produit des signes de LocalScale(i)` des ancêtres comptés ;
   - lecture : `Scale(i) = LocalScale(i) × signe(i) × étirement(i)` ;
   - écriture : `LocalScale(i) = valeur(i) / (signe(i) × étirement(i))`, avec les gardes actuelles de `DivideAxis`.

Interactions du cas 4 :

| Cas | Effet |
|---|---|
| Enfant sous `AbsoluteScale` | `F` ne contient rien de ce qui est au-dessus de l'attache. Les signes comptés s'arrêtent à l'attache, le sien compris. |
| `FollowScale` vrai | L'échelle de l'os est dans `F`. |
| `FollowScale` faux | `B` n'a pas d'échelle : l'os ne change pas la taille. Sa rotation suivie peut changer l'étirement sous un modèle étiré. |
| `AbsoluteRotation` seule, enfant | `F` porte l'échelle décomposée de `C` et la rotation de l'attache : la longueur est juste. Signe : Q1. |
| `AbsoluteRotation` seule, attache elle-même | Les longueurs de `C` donnent la taille. Signe : Q1. |
| Les deux règles | Comme `AbsoluteScale`. |
| Miroir au-dessus de `AbsoluteScale` | Il n'atteint plus ce qui est dessous : un sprite animé n'est plus retourné par un modèle en miroir, comme sa matrice. |
| Os d'échelle négative | Longueur juste, signe non compté : Q2. |
| Axe écrasé | Un étirement nul, ou sous 1e-6 fois le plus grand, laisse l'axe inchangé à l'écriture. Une échelle nulle ne donne ni NaN ni infini. |
| Cisaillement | Longueurs des axes seulement, comme ADR-0432. |

Exemples : modèle 0,01, attache `AbsoluteScale` d'échelle 1, enfant 1 → `Scale` 1 (0,01 aujourd'hui). Modèle 1, os 2 suivi, enfant 1 → 2 (1 aujourd'hui).

Alternative écartée : suivre la chaîne maillon par maillon comme `MeasureParentStretch`. Il faudrait recopier la règle d'ADR-0402, déjà portée par la matrice.

La lecture et l'écriture n'allouent rien : matrices sur la pile, parcours par `SpatialParent`, pas de LINQ ni de closure. Coût : une composition de matrices par lecture sous une attache ; il est mesuré en 2.2.

Conséquence : `Scale` dépend de l'os, donc de la pose au moment de la lecture, comme `Position`. L'image d'un sprite animé change de taille avec l'os, pas ses corps physiques, qui lisent `LocalScale` (ADR-0432).

### 3. Grille de texels (B)

`AppendWorld` et `AppendWorldNoScale` gardent leur calcul en double précision. Pour une attache :

- sans règle du monde : matrice locale, puis `GetBoneMatrix`, puis le parent spatial ;
- avec une règle : la matrice monde de l'attache en un bloc, et le parcours s'arrête, car elle contient tout ce qui est au-dessus.

`GetBoneMatrix` devient `internal`. Limite : au-dessus d'une attache sous règle du monde, la chaîne est en simple précision. Les tests passent par `TryCompute`, comme ceux qui existent ; aucun autre membre n'est exposé.

### 4. Parcours de la hiérarchie (C, D, E)

- **C** : pour un modèle racine, `IsDrawnJointSpatialParent` compare la source à `SpatialParent`. Une liaison faite avant que l'entité soit placée par l'attache retombe sur la matrice ordinaire. La branche du modèle enfant ne change pas.
- **D** : `FindRenderClock` monte par `SpatialParent`.
- **E** : `SharesRenderClock` monte par `SpatialParent`. Proposé, bien que latent : le commentaire de `FindRenderClock` (`VisualEffectRuntime.cs:842`) dit que les deux suivent la même règle, et corriger D seul les ferait diverger. Contrepartie : le test doit lister l'entité enfant à la main.

### 5. Tests

Repris de `chantier/scene-component-transform-proposals`, branche non fusionnée qui reste intacte, puis adaptés :

| Test | Usage |
|---|---|
| `ABoneAttachmentThatFollowsTheScaleOfTheBone_ReadsTheScaleOfTheBone` | Repris, avec l'échelle de main facultative de `BoneAttachmentTestRig`. |
| `ABoneAttachmentThatTakesItsScaleInWorldSpace_ReadsAndWritesItsLocalScale` | À renforcer : son modèle est à l'échelle 1, il ne montre pas le défaut. Prendre 0,01 et ajouter un enfant. |
| Quads sous une attache, tournée puis sous règle du monde (`ScreenTexelGridTests`) | Scénarios repris, réécrits par `TryCompute`. |
| `ARootMeshOfAnEntityPlacedByABoneAttachmentOfTheSource_IsRefused_AndABindingMadeBeforeFallsBack` | Repris. |
| `AnElementAnchoredOnAnEntityPlacedByABoneAttachment_IsDrawnOnTheClockOfTheAttachment` | Repris. |
| `AFollowedEntityPlacedByABoneAttachmentOnAnotherClock_HasNoReadableDrawnPosition` | Repris avec E. |
| `RenderProjectionComponent_UnderTheRootOfAnEntityPlacedByATurnedBoneAttachment_PlacesItselfAtTheDerivedPosition` | Garde de non-régression : il doit déjà passer. |

Les autres tests de cette branche ne sont pas repris : `SceneComponentWorldPoseTests` et `SceneComponentWorldScaleTests` couvrent l'essentiel, et deux assertions attendent l'ancien calcul.

`AnAnimatedSpriteUnderABoneAttachmentOfAMirroredMesh_HasItsVolumeOnTheSideOfItsImage` (`AnimatedSpriteCollisionTimelineTests.cs:983-1019`) lit le signe de `Scale` et devrait rester vert ; son commentaire décrit l'écart corrigé et change avec lui.

### 6. ADR

Une décision : la pose et l'échelle sous une attache suivent sa matrice monde. Son numéro est pris au moment de la tâche ; 0542 et 0543 sont réservés à une autre branche.

## Branche voisine

`chantier/attachment-drawn-pose` (`5f916e938`) fait lire à l'attache l'os dessiné dans la portée de rendu. Une fusion simulée dans `c0790fec7` ne donne aucun conflit ; seule sa validation finale reste ouverte.

| Fichier commun | Elle | Ce changement |
|---|---|---|
| `BoneAttachmentComponent.cs` | corps de `GetBoneMatrix`, résumé de classe | signature de `GetBoneMatrix`, repère du parent |
| `SkinnedMeshComponent.cs` | `InitializeWithWorld` | `IsDrawnJointSpatialParent` |
| `docs/engine/skinned-mesh-animation.md` | en-tête, `:177`, fin de la section des attaches | en-tête, `:182`, `:204`, `:216` |
| `docs/decisions/README.md` | lignes d'index | une ligne d'index |

**Ordre le plus simple : elle d'abord**, puis `main` fusionné ici avant 2.1. Elle est presque finie et ce changement n'a pas de code. Comme tout passe par `GetBoneMatrix`, `Scale` et la grille suivront alors l'os dessiné sans code de plus ; un test le vérifie en 2.3. Dans l'autre ordre, elle devrait refaire sa validation sur les mêmes fichiers.

## Risks / Trade-offs

- [Un projet compense à la main la mauvaise taille] → signalé dans l'ADR ; pas de mode de compatibilité proposé.
- [`Scale` lue avant la mise à jour du modèle donne l'os de l'image précédente] → même limite que `Position`, documentée.
- [Lecture de `Scale` plus chère sous une attache] → limitée à ces chaînes, mesurée en 2.2.
- [Lire `Scale` peut écrire l'avertissement « no animated pose »] → une seule fois par attache, comme une lecture de matrice.

## Migration Plan

Aucun format ne change. Retour arrière : annuler les commits du changement.

## Réponses de l'auteur

Le 2026-12-26, l'auteur a approuvé et lancé le changement en acceptant chaque recommandation :

- **Q1 : (b).** Sous `AbsoluteRotation` seule, aucun miroir n'est transmis à ce qui est dessous. L'attache garde son propre signe, et ne compte pas ceux de ses parents.
- **Q2 : non.** La taille de l'os compte, pas son signe.
- **Q3 : oui.** E est corrigé.
- **Q4 : oui.** Le gizmo est corrigé, dans sa propre tâche.
- **Q5 : oui.** La pose dessinée est fusionnée d'abord.

Un sprite statique face à la caméra garde sa règle actuelle sous `AbsoluteRotation` seule (Q1).

## Open Questions

Aucune ne reste ouverte ; les questions posées sont gardées ici.

- **Q1. Signe sous `AbsoluteRotation` seule.** Un personnage est retourné comme dans un miroir ; il tient une image par une attache qui garde sa propre rotation, mais pas sa propre échelle. L'image doit-elle être retournée elle aussi ?
  - (a) Oui : la règle de signe s'applique telle quelle. L'image reste retournée, comme aujourd'hui, mais sa matrice monde ne l'est pas.
  - (b) Non : comme la matrice monde, un sprite statique ordinaire et les corps physiques (`SpriteCollisionHelper.cs:193-201`). L'attache garde son propre signe, pour relire ce qu'on lui écrit, sans le transmettre.
  - **Recommandation : (b)**, pour que l'image, la matrice et les collisions soient d'accord. Un sprite statique face à la caméra suit aujourd'hui (a) (`StaticSpriteComponent.cs`, `GetScaleMirrors`) et resterait ainsi.
- **Q2. Os lui-même en miroir.** Si une animation donne une échelle négative à un os, faut-il retourner l'image tenue ? **Recommandation : non**, compter sa taille mais pas son signe. La matrice de l'os ne dit pas quel axe portait le signe moins, et les sprites face à la caméra et les collisions l'ignorent déjà. Limite à documenter.
- **Q3. Corriger aussi E ?** Ce défaut ne peut pas se produire aujourd'hui par un usage normal. **Recommandation : oui**, c'est une petite correction qui garde les deux recherches d'horloge identiques.
- **Q4. Corriger aussi le gizmo ?** Dans l'éditeur, si l'on sélectionne l'attache et l'entité qu'elle tient, un déplacement devrait s'appliquer deux fois à l'entité (déduit de `TransformGizmoComponent.cs:194-211`). **Recommandation : oui**, en tâche séparée, car la cause est la même.
- **Q5. Fusionner `chantier/attachment-drawn-pose` d'abord ?** **Recommandation : oui**, pour les raisons ci-dessus.
