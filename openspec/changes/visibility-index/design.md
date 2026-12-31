# Design

Voir `proposal.md` pour le besoin et `specs/` pour le comportement. **W** = `CasaEngine/Framework/Scene/World`, **E** = `CasaEngine/Framework/Scene/Entities`.

## Context

- `World.UpdateBody` parcourt déjà toutes les entités racines à chaque mise à jour et résout leurs politiques (`W/World.cs:1450-1482`). Regarder leurs bornes n'ajoute pas une boucle, mais un test par entité.
- `IsBoundingBoxDirty(entity)` descend dans l'arbre des composants, sans les sous-arbres physiques (`W/World.cs:1526`). Une entité immobile est donc visitée en entier.
- Le drapeau est posé dès que la position change (`SceneComponent.OnLocalTransformChanged`), même pour une entité jamais mise à jour.
- `PhysicsBaseComponent.GetBoundingBox` efface ce drapeau en lisant (`E/Components/PhysicsBaseComponent.cs:173-188`).
- Les entités posées dans la vue sont déjà hors de l'index et toujours dessinées (`_viewEntities`, ADR-0412).

## Goals / Non-Goals

**Goals :** ne plus perdre un objet ; un index simple ; rien à régler pour l'auteur d'un jeu.

**Non-Goals :** gagner du temps sur les petites scènes, où la recherche coûte déjà une microseconde environ.

## Decisions

### D1. Réindexer selon le changement, pas selon la politique (ADR-0572)

La condition `UsesDynamicSpatialMaintenance` disparaît des deux tests de `World`. Le même correctif sert au jeu et à l'éditeur.

`SpatialPolicy` n'a alors plus d'effet sur l'index. L'enum, les clés et `ResolvedEntityPolicies` restent, pour ne casser ni les fichiers ni les jeux, sans `[Obsolete]`.

**Décision de l'auteur, 2026-12-31** : le réglage est retiré de l'Inspector (la ligne « Spatial Policy » d'`EntityDetailsPanel` et la valeur dans « Effective runtime policy »), au lieu de recevoir une aide. La clé `spatial_policy` et ses deux valeurs sont lues et réécrites à l'identique, et l'API du runtime reste, pour un jeu existant. Le retrait complet viendra plus tard. *Écarté pour l'instant* : retirer la politique, ce qui touche les fichiers de monde et un jeu existant.

Le réglage garde des lecteurs hors de l'index, inchangés : les comptes « Spatial S/D » du panneau de débogage (`Rendering/DebugOverlay.cs`, alimentés par `World`), et l'avertissement de combinaison suspecte `DynamicIndex` avec `Mobility.Static` ou `TickPolicy.Never` (`EntityPolicyResolver.GetSuspectCombinationReason`).

**Coût, mesuré en 1.2 avant de coder.** Programme jetable : 10 000 entités statiques immobiles, un modèle et deux composants enfants chacune, Release, plusieurs passes, médiane et minimum. Règle fixée d'avance :

- surcoût médian **d'au plus 0,1 ms** par mise à jour : on garde le test dans la boucle existante ;
- au-dessus : une liste des entités à réindexer. Le passage du drapeau de faux à vrai y inscrit l'entité racine une seule fois, et le monde vide la liste après la boucle. Aucune entité immobile n'est alors visitée.

**Résultat de 1.2 (2026-12-31) : au-dessus du seuil, la liste est choisie.** .NET 9, Release, 24 processeurs logiques, PC partagé avec d'autres sessions (42 processus `dotnet`, `MSBuild` ou `CasaEngine` ouverts), 301 passes par cas après chauffe, trois lancements. Surcoût du test sur 10 000 entités immobiles, en ms :

| Cache avant la passe | Médiane des écarts, par lancement | Minimum avec moins minimum sans |
|---|---|---|
| chaud (passes enchaînées) | 0,157 ; 0,149 ; 0,313 | 0,141 ; 0,138 ; 0,168 |
| vidé (96 Mo parcourus) | 1,657 ; 1,842 ; 1,821 | 1,177 ; 1,252 ; 1,138 |

Le bruit est fort (le troisième lancement à chaud double la médiane), mais le plus petit chiffre dépasse déjà le seuil : la conclusion n'en dépend pas.

Cœur du programme, qui appelle le test privé réel de `World` (chaque entité : un `StaticModelComponent` racine et deux `TransformComponent` enfants) :

```csharp
var check = typeof(World).GetMethod("IsBoundingBoxDirty", BindingFlags.Instance | BindingFlags.NonPublic)
    .CreateDelegate<Func<World, Entity, bool>>();

// sans : la résolution des politiques, que la boucle de World fait déjà
foreach (var e in entities) sink += EntityPolicyResolver.ResolveRuntimePolicies(e).UsesDynamicSpatialMaintenance ? 2 : 1;

// avec : la même, plus le test
foreach (var e in entities)
{
    sink += EntityPolicyResolver.ResolveRuntimePolicies(e).UsesDynamicSpatialMaintenance ? 2 : 1;
    if (check(world, e)) sink++;
}
```

### D2. Un drapeau, un seul sens

La boîte gardée par `PhysicsBaseComponent` est valide tant que la matrice qui l'a produite et la forme n'ont pas changé. Lire la boîte n'efface plus `IsBoundingBoxDirty`. Deux pièges à couvrir :

- ce drapeau sert aussi à replacer le corps dans l'aperçu de l'éditeur (`PhysicsBaseComponent.cs:228`) ; ce replacement ne doit pas se répéter à chaque mise à jour ;
- un corps placé sous un parent qui bouge doit rendre une boîte à jour, ce que D6 demande.

### D3. Les bornes non finies restent hors de l'index (ADR-0573)

`World` tient une liste `_unboundedEntities`, sur le modèle de `_viewEntities` : ces entités sont dessinées dans chaque vue. L'index ne reçoit que des boîtes finies et lève une `ArgumentException` sinon.

La détection regarde chaque boîte comptée, pas leur union : `ExpandBy` ignore une boîte NaN en silence. Une boîte inversée (`BoundingBoxHelper.Create()`) veut dire « vide » et n'est pas un défaut. L'avertissement est écrit une fois par entité et par monde, jamais à chaque image. Entrée, sortie, `Clear`, `ShiftEntities`, bornes tenues et étape physique passent par les mêmes deux méthodes, `AddInSpacePartitioning` et `SetSpatialBounds`.

*Écarté* : refuser l'entité, qui la fait disparaître sans que l'on voie pourquoi.

### D4. Un tableau plat à la place de l'octree (ADR-0574)

`FlatWorldSpatialIndex` (`W/FlatWorldSpatialIndex.cs`) garde six tableaux de nombres, centre et demi-taille, et un tableau d'entités.

- **Place directe** : l'entité garde son rang dans un champ interne. Ajouter, déplacer et retirer ne cherchent rien. Une entité déjà rangée dans un autre index est refusée par une exception.
- **Ordre stable** : un retrait laisse un trou, repris par un ajout suivant. Deux entités présentes ne changent donc jamais d'ordre entre elles.
- **Test SIMD** par huit (`Vector256`, avec le repli de .NET sur une machine sans AVX2), sans code `unsafe`. On rejette une boîte seulement si elle est **sûrement dehors** (`distance > 0`). Un NaN, comme celui d'un plan lointain infini, garde donc l'objet au lieu de tout cacher.
- Le centre se calcule par `min * 0,5 + max * 0,5`, pour ne pas dépasser la limite des nombres.
- Pas de racine, pas de profondeur, pas de réglage.

Mesuré pendant l'audit, machine chargée : 1,2 µs contre 19 µs pour chercher parmi 1 000 objets, 3 µs pour réécrire 1 000 boîtes contre 1,8 ms par recherche.

*Écartés* dans l'audit, section 4 : octree réparé, octree lâche, BVH, grille, arbre de bepuphysics2.

L'octree est supprimé dans une tâche à part, après la bascule : on peut ainsi comparer les deux et revenir en arrière.

### D5. Compléter les outils existants, sans en créer un pour l'index

Vérifié dans le code : `perf.steps` accepte de nouvelles étapes sans travail (`FrameProfiler.Begin/End`), mais aucun outil ne donne de compte de visibilité.

- Étapes `visibility` et `shadow_visibility` autour des recherches de `World.Draw`. Le temps se lit là, il n'est pas répété ailleurs.
- `FrameProfiler.Count(compteur, valeur)`, `[Conditional]` comme `Begin`. `FrameRecorder` garde ces comptes par image. Une lecture `perf.visibility` les écrit, par exemple : `512 indexed, 87 kept for 1 view, 14 more for shadows, 3 re-indexed, 0 without usable bounds`.
- `DebugDraw` du nouvel index dessine les boîtes des objets. Une boîte demande 12 lignes et une vue en accepte 50 000 : au-delà d'environ 4 100 objets, `draw.lost_lines` le signale.

*Écarté* : un panneau propre à l'index. Un tableau plat n'a ni cellules, ni profondeur, ni équilibre à surveiller.

### D6. Les entités enfants (ADR-0575, complète ADR-0152)

`Entity.GetVisibilityBounds`, interne, réunit la boîte de l'entité et celles de ses enfants. `World` l'utilise partout où il range une entité, et `IsBoundingBoxDirty` comme `ClearBoundingBoxDirty` descendent dans les enfants.

`Entity.GetBoundingBox` ne change pas. L'éditeur, `EntityPicker` et `EntityOverlay` visitent chaque enfant à part : une boîte de parent agrandie ferait choisir le parent à la place de l'enfant.

Points à couvrir :

- un enfant sans contenu ni étendue n'est pas compté, sinon la boîte irait jusqu'à l'origine ;
- `AddChild`, `RemoveChild` et `UndoAddChild` marquent l'entité racine ;
- `ShiftEntities` met aujourd'hui l'index à jour seulement pour une racine : déplacer un enfant seul doit mettre à jour sa racine ;
- un enfant accroché à un os suit la pose dessinée : sa place dans l'index doit être celle de l'image ;
- un enfant sans place utilisable rend la racine sans place utilisable, et l'avertissement nomme l'enfant.

## ADR

Numéros vérifiés libres le 2026-12-31 dans les 151 branches et les worktrees : le plus haut pris est 0571. À vérifier de nouveau avant chaque création.

| Numéro | Sujet |
|---|---|
| 0572 | Une entité est réindexée quand ses bornes changent, quelle que soit sa politique |
| 0573 | Une entité aux bornes non finies est toujours dessinée, avec un avertissement |
| 0574 | Un index plat remplace l'octree, supprimé avec ses types publics |
| 0575 | Les entités enfants comptent pour la visibilité de leur racine |

## Risks / Trade-offs

- **[Un objet animé statique est réindexé à chaque changement d'image]** → voulu : sa boîte était fausse. En lot 1, l'octree le fait encore par recherche ; le lot 2 retire ce coût.
- **[L'ordre des sprites de même profondeur change une fois]** → comparer les captures des démos 2D ; `draw_order` fixe l'ordre quand il compte.
- **[Un parent aux enfants très écartés est dessiné plus souvent]** → juste, seulement moins sélectif.
- **[Une erreur du test SIMD cache des objets]** → comparaison au hasard avec un parcours simple, plus les cas limites de la spec.
- **[Un jeu hors du disque utilise l'octree]** → rupture annoncée dans l'ADR-0574.

## Migration Plan

Aucun fichier à convertir. Retour en arrière : annuler la tâche 2.2 tant que 2.3 n'est pas faite, puis les deux ensemble.

## Open Questions

Aucune question ne bloque. Réglé par l'auteur le 2026-12-31 : `SpatialPolicy` quitte l'éditeur et reste dans les fichiers et dans le runtime, sans effet sur l'index (D1). Son retrait complet viendra plus tard, hors de ce changement.
