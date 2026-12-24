# Design

## Context

Voir `proposal.md` et `specs/effect-view-placement/spec.md`. Décision enregistrée dans l'ADR-0412.

## Goals / Non-Goals

**Goals** : une pose juste dans chaque vue de la même image, y compris l'aperçu ; aucune logique par image dans le jeu.

**Non-Goals** : une contrainte de visée générale pour toutes les entités.

## Decisions

### Une correction par vue

1. **La logique ne connaît pas la caméra.** L'entité de l'élément garde sa pose. Au dessin, chaque vue multiplie la matrice de monde par une correction calculée depuis `CurrentRenderFrame`. Deux vues ont ainsi chacune la bonne image, et la caméra utilisée est celle qui est dessinée, interpolée ou non.
   - *Alternative :* orienter l'entité à chaque pas vers la caméra active. *Rejetée :* fausse dans une seconde vue, en retard d'un pas, et dépendante du nombre de vues.
2. La correction vit dans `StaticModelEffectDraw`, lue par `StaticModelSubMeshComponent` ; `ParticleSystemComponent` reçoit la même. Le moteur de rendu ne change pas.

### `facing`

3. **Loi.** Tourner le modèle autour de l'origine de l'élément, après son échelle et sa propre rotation.

   | Valeur | Face +Z du modèle | Haut du modèle |
   |---|---|---|
   | `camera_plane` | opposée au regard, la même pour tous | haut de la caméra |
   | `camera_position` | vers l'œil | le plus proche du haut de la caméra |
   | `camera_yaw` | vers l'œil, à l'horizontale | haut du monde |

   Le haut du monde est celui de `CutsceneActionCoroutineFactory.ResolveUp`, que l'effet lit déjà : un monde Z en haut tourne autour de Z.

   La rotation propre s'applique dans ces axes : une piste `rotation` sur Z fait tourner un halo face à la caméra.
4. **Cas dégénérés.** L'œil sur l'élément : `camera_plane`. Œil à la verticale en `camera_yaw` : cap de la caméra. Jamais de valeur non finie.
5. **Refusé avec** `inherit_bone_rotation` et une ancre `camera` : deux sources d'orientation. `offset_in_bone_space` reste permis, il ne règle que la position. Une ancre reçue de l'action `PlayEffect` échappe à la validation de l'asset : le même refus est fait au lancement.
6. **Limites** : la sphère de centre l'origine de l'élément qui contient le modèle dans toutes ses orientations.

### Ancre `camera`

7. **Source d'ancre.** `"anchor": { "camera": { "distance": 5, "unit": "view_height" }, "offset": … }`, à la place de `position`, `target` ou `targets`. Repère : x à droite, y en haut, z vers l'œil ; origine sur l'axe de la caméra, à `distance` mètres. `offset`, ses paramètres et les pistes `position`, `rotation` et `scale` s'y appliquent. `follow`, `bone`, `ground_height` et les autres clés d'entité sont refusées.
8. **Unité.** `meters`, ou une part de l'image à cette distance : `view_height` compte tout en hauteurs de vue ; `view` compte x en largeurs, y et z en hauteurs. Avec `view`, un panneau de 1 × 1 à l'échelle 1 couvre exactement l'image, à tout format et à tout champ de vision, zoom animé compris. La taille est lue dans la projection de la vue, en perspective comme en orthographique.
   - *Alternative :* des pixels ou une position dans [0, 1]. *Rejetée :* le résultat dépendrait de la résolution, ou mélangerait deux origines.
9. **Émetteurs** : `meters` seulement, et tous les émetteurs en simulation `Local`. Une particule `World` a une position absolue, commune à toutes les vues ; une taille de particule ne suit pas l'échelle de l'émetteur. Un émetteur avec collision au sol est donc refusé aussi : le moteur exige déjà la simulation `World` pour elle. La validation ne voit pas l'asset `.particle` : le refus a lieu au lancement et dans l'aperçu.
   La matrice corrigée d'une vue est **passée en paramètre** à l'extraction des particules, comme celle des instantanés. Hors horloge de rendu, `ParticleSystemComponent.Draw` écrit aujourd'hui la matrice dans l'instance logique ; la correction n'y est jamais écrite.
10. **Toujours dessiné.** Un élément ancré à la caméra n'a pas de place dans le monde. `World` garde la liste de ces entités et les dessine dans chaque vue, une seule fois, sans passer par l'index spatial. `Entity.cs` ne change pas. Ces entités ne sont ni ajoutées à l'index, ni déplacées, ni retirées : les trois chemins de `World` les sautent.
11. **Profondeur** : la vraie profondeur de sa distance. Un décor plus proche le cache ; avec `render_layer: background`, il passe derrière tout. `distance` doit être entre les plans proche et lointain de la caméra.
12. **Horloge** : celle du directeur, comme une position fixe. La pose dans le repère est interpolée, la caméra est celle du dessin.
13. **Décalage d'origine** (ADR-0323) : la pose est dans le repère de la caméra et ne doit pas être décalée. La tâche 2.2 l'établit par un test.

    Un `trail` et un `beam` refusent cette source. Le lecteur de `trail` la refuse déjà ; le validateur la refuse aussi, pour un effet construit en code.
    Un maillage qui part du monde puis passe devant la caméra reste fait avec **deux éléments** qui se relaient.

### Éditeur

14. L'aperçu utilise la caméra de sa fenêtre : on tourne autour de l'effet et l'élément suit. « Frame effect » ignore les éléments ancrés à la caméra. L'aperçu ne connaît pas le champ de vision du jeu : `view_height` et `view` rendent la composition indépendante de lui, `meters` non.

## Risks / Trade-offs

- **Panneaux côte à côte** : en `camera_position`, ils ne sont pas parallèles ; `camera_plane` est le choix courant.
- **Géométrie traversée** : un élément ancré très près coupe les objets proches. C'est le sens de la profondeur réelle.
- **Projection décentrée** : l'origine suit l'axe de la caméra, pas le centre de l'image. Aucune caméra du moteur n'a été vue avec une telle projection ; limite écrite.

## Migration Plan

Additif : clés nouvelles, refusées dans une version inférieure à 12.
