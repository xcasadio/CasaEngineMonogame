# Design

## Context

Voir `proposal.md` (Why) et le delta `specs/cutscene-actions/spec.md` (exigences).

État actuel relevé dans le code :

- **MoveSprite et TintSprite.** Leur action ne fait que démarrer une animation portée par le composant (`StaticSpriteComponent.StartMove` et `StartTint`), puis rend la main (`CutsceneActionCoroutineFactory.cs:392-414`). Le composant avance l'animation dans son `Update(elapsedTime)` (`StaticSpriteComponent.cs:322-341`). ShowSprite et HideSprite appellent `StopMotionAndTint`.
- **Rendu.** Le sprite est dessiné avec `WorldMatrixWithScale`, qui contient la position, l'orientation et l'échelle, parents compris (`StaticSpriteComponent.Submit`, ADR-0151). Le pivot est `SpriteData.Origin` (`SpriteRendererComponent.cs:719-822`). Les collisions suivent `Position`, `Orientation` et `Scale` (`StaticSpriteComponent.Update`, `SpriteCollisionHelper.UpdateBodyTransformation`).
- **Transformation.** `SceneComponent` expose `Orientation` (`Quaternion`, `SceneComponent.cs:149`) et `Scale` (`Vector3`, `SceneComponent.cs:185`).
- **Actions comptées en frames.** WaitFrames et FadeScreenFrames comptent des mises à jour et ignorent le temps écoulé et l'échelle de temps (`WaitFramesCutsceneActionData.cs`, `FadeScreenFramesCutsceneActionData.cs`). L'auteur a décidé le 2026-12-22 que les composants fonctionnent par le temps et non par le nombre de frames : ce changement n'ajoute aucune variante en frames, et ne touche pas à ces deux actions existantes.
- **Horloge avancée par le jeu.** `CutsceneDirector.GetWorldTimeReason` (`CutsceneDirector.cs:468`) liste les actions refusées, dont MoveSprite et TintSprite.
- **Timeline.** `CutsceneTimelineProjection` dessine une barre de durée déclarée pour TintSprite et retourne 0, puisque l'action ne bloque pas (`CutsceneTimelineProjection.cs:245`). Les frames sont converties avec `FramesToSeconds` (`:196`).

## Goals / Non-Goals

**Goals**

- Les deux actions suivent exactement le modèle de MoveSprite et TintSprite : même place dans le composant, même arrêt par ShowSprite et HideSprite, même refus sur l'horloge avancée par le jeu, même traitement dans l'éditeur.
- Un résultat qui ne dépend que du temps écoulé, pas de la cadence des mises à jour (principe « temps, pas frames »).
- Aucune allocation dans `StaticSpriteComponent.Update` pendant une animation, comme le vérifie déjà `Update_WithAMotionAndATintInProgress_DoesNotAllocate`.

**Non-Goals**

- Courbes d'accélération (easing) : un autre changement.
- Variantes comptées en frames : exclues par décision de l'auteur.
- Pivot par action : décision de l'auteur, l'`Origin` de l'asset suffit.
- Animation d'échelle ou de rotation pour d'autres composants que StaticSpriteComponent (images MGUI, modèles 3D).
- Rotation autour d'un autre axe que celui perpendiculaire à l'écran.

## Decisions

1. **Actions non bloquantes, comme MoveSprite et TintSprite.** L'action démarre l'animation et la séquence continue dans la même mise à jour. Pour attendre, on enchaîne `Wait`.
   - *Alternative :* des actions bloquantes, comme FadeScreenFrames.
   - *Rejetée parce que :* ce serait incohérent avec les autres actions de sprite, et les menus visés animent souvent plusieurs sprites en même temps. Ce cas s'écrit déjà avec Parallel, mais demanderait alors un Parallel par sprite.
2. **L'état de l'animation vit dans `StaticSpriteComponent`**, à côté de celui du déplacement et de la teinte. On y ajoute `StartScale`, `StartRotation`, `StopScale` et `StopRotation`, et `StopMotionAndTint` arrête aussi les deux nouvelles animations. Les champs sont des valeurs (`Vector2`, `float`, `bool`) : rien n'est alloué dans `Update`.
   - *Alternative :* un composant d'animation à part, ou une coroutine par action.
   - *Rejetée parce que :* elle s'écarte du modèle existant, et une coroutine alloue.
3. **Avance par le temps écoulé.** La valeur intermédiaire vaut `start + (target − start) × min(elapsed / duration, 1)`, recalculée à partir des bornes à chaque mise à jour, avec `elapsed` cumulé depuis le temps reçu par `Update` (échelle de temps comprise). Il n'y a donc pas d'erreur cumulée, et la cible est posée exactement quand `elapsed ≥ duration`. C'est la même formule que la teinte (`AdvanceTint`).
4. **Rotation suivie en degrés, dans un `float` du composant.** Un quaternion ne garde pas le nombre de tours : il faut un angle courant pour que 0 → 720 fasse deux tours.
   - Au premier démarrage, cet angle se déduit de l'`Orientation` (angle autour de Z), dans ]−180, 180].
   - À chaque pas, l'`Orientation` est remplacée par une rotation pure autour de Z de l'angle courant.
   - Tant qu'une rotation animée a eu lieu et que l'`Orientation` n'a pas été changée d'ailleurs, l'angle suivi sert de départ à la suivante.
   - Si l'`Orientation` a été changée par autre chose (Inspector, autre action), l'angle est redéduit.
5. **Échelle.** `Scale = (x, y, Scale.Z)` à chaque pas. Les collisions suivent, puisqu'elles lisent déjà `Scale` dans `Update`.
6. **Validation et sérialisation.**
   - Le chargeur lit les champs avec les lecteurs existants (`ReadString`, `ReadNumber`) et remplit `FormatErrors`, comme `LoadMoveSprite`.
   - `CutsceneValidator` applique les domaines de la spec.
   - L'écriture suit `SaveAction`. Le format est additif.
7. **Éditeur.** On reprend chaque point d'entrée de TintSprite :
   - catalogue, catégorie Sprites ;
   - éditeur de propriétés ;
   - résumé et document en lecture seule ;
   - rôles, pour que `$role` soit accepté dans `entity` ;
   - timeline : une barre de `duration` sur la ligne de l'entité, et une durée retournée de 0, comme TintSprite ;
   - aperçu, qui joue déjà les actions par le directeur.
8. **Un ADR** enregistre le format des deux actions, le choix du pivot par l'`Origin` de l'asset et le principe « les composants fonctionnent par le temps, pas par le nombre de frames » (skill `adr`). Son statut reste `Proposed` jusqu'à la recette de l'auteur.
9. **Sample.** On ajoute à `Projects/SpriteCutsceneSample` une cinématique qui montre :
   - un zoom anisotrope (`ScaleSprite`) ;
   - un dépassement en deux temps (×1 → ×3 → ×1) ;
   - deux tours (`RotateSprite` 0 → 720) ;
   - un `ScaleSprite` et un `RotateSprite` dans un `Parallel` avec un `MoveSprite`.

   `SpriteCutsceneSampleDataTests` vérifie que ces données se chargent et passent la validation.

## Risks / Trade-offs

- [L'angle déduit d'une `Orientation` qui contient aussi des rotations autour de X ou Y (sprite orienté, ADR des sprites orientés)] → la rotation animée remplace l'`Orientation` par une rotation pure autour de Z. Cette limite est écrite dans la doc. Les sprites de cinématique 2D n'ont qu'une rotation autour de Z.
- [Le sens positif de l'angle (horaire ou anti-horaire à l'écran) dépend de la convention 2D du rendu] → un test d'image du sample fixe le sens observé, et la doc l'écrit. Ce n'est pas un choix : c'est ce que donne l'axe Z du rendu.
- [Une échelle de 0 donne un sprite invisible et une collision dégénérée] → accepté : c'est voulu (le zoom vertical des menus part de 0). La doc le signale.
- [Une durée très courte (inférieure à une mise à jour) saute directement à la cible] → c'est voulu : le résultat ne dépend que du temps. La doc le dit.

## Migration Plan

Aucune migration : le format est additif, et les fichiers existants se lisent à l'identique. Pour revenir en arrière, il suffit d'annuler les commits du changement. Aucun fichier existant n'utilise les nouvelles actions.
