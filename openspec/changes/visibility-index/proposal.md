# Proposal

## Why

L'[audit de l'octree](../../../docs/audits/octree-visibility-audit.md) a trouvé des objets qui disparaissent de l'image et un index lent quand les objets bougent. L'auteur a accepté ses conseils le 2026-12-31. Rien n'est urgent : aucun jeu prévu n'a plus de 300 objets mobiles. Le but est donc la justesse et la simplicité, pas la vitesse.

Faits vérifiés dans le code sur `9e2c23d70` (**W** = `CasaEngine/Framework/Scene/World`) :

- Un objet de politique `StaticIndex` déplacé garde son ancienne boîte : la mise à jour ne regarde que `DynamicIndex` (`W/World.cs:1476`, `:1302`). Reproduit dans un monde d'aperçu ; l'éditeur lui-même n'a pas été lancé.
- L'octree perd des objets ou arrête le programme dans trois cas extrêmes (audit, O1 à O3).
- Une entité enfant est dessinée par son parent, mais la boîte du parent ne la compte pas (ADR-0152, « Not treated »).
- `draw.spatial_index` montre les cellules de l'octree, pas les boîtes des objets (`CasaEngine/Framework/Debug/OctreeVisualizer.cs`). Un objet resté à son ancienne place ne se voit donc pas.

## What Changes

1. **Corrections.** Tout objet déplacé est réindexé tout seul, en jeu et dans l'éditeur. Un objet dont la place n'est pas un nombre fini reste dessiné, avec un seul avertissement qui le nomme.
2. **Nouvel index.** Un tableau plat testé en SIMD remplace l'octree, derrière `IWorldSpatialIndex3D`.
3. **Outils de mesure.** Pas d'outil propre à l'index. Une ligne `perf.visibility` donne les comptes, `perf.steps` donne le temps de la recherche, `draw.spatial_index` montre les boîtes.
4. **Entités enfants.** Elles comptent pour décider si leur parent est dessiné.

Le réglage « Spatial Policy », qui n'a plus d'effet sur l'index, est retiré de l'éditeur (2026-12-31). La clé `spatial_policy`, ses deux valeurs et l'API du runtime restent, sans `[Obsolete]`, pour les jeux existants. Le retrait complet viendra plus tard.

**BREAKING**, voulu par l'auteur, sans `[Obsolete]` : suppression de `Octree<T>`, `OctreeNode<T>`, `OctreeItem<T>`, `RayCastHit<T>`, `RayCastFilter<T>`, `OctreeWorldSpatialIndex` et `OctreeVisualizer`. S'y ajoute `IWorldSpatialIndex3D.ApplyPendingMoves`, qui ne sert qu'à l'octree ; l'interface gagne `Count`.

### Les jeux existants

Recherche en lecture seule dans neuf dépôts de jeux et d'outils du disque de l'auteur, sur les fichiers C#, `.world`, `.entity`, `.prefab` et JSON :

- **Aucun n'utilise** les types supprimés, `IWorldSpatialIndex3D` ni `WorldSpatialServices`.
- **Un seul utilise `StaticIndex`**, dans son code et dans ses mondes : jusqu'à 1 756 entités statiques dans un monde. Il compile sans changement et ses fichiers restent valides.

### Hors périmètre

- Le lot 4 de l'audit : distance maximale, taille à l'écran, pause hors champ, test par sous-maillage, ombres limitées au volume de la lumière.
- L'occlusion culling, écarté par l'auteur. LOD, instanciation et streaming.
- L'index du steering et la sélection à la souris.
- Le recalcul des politiques quand un composant est ajouté sous un autre (D23 de la revue du monde).

## Capabilities

### New Capabilities

- `entity-visibility` : quels objets une vue dessine, et ce qui tient leur place à jour.
- `visibility-debug-tools` : ce que les outils de débogage montrent de cette recherche.

### Modified Capabilities

Aucune spec principale n'existe pour ces sujets.

## Impact

- **Runtime** : `World.cs`, `WorldSpatialServices.cs`, `IWorldSpatialIndex3D.cs`, un nouvel index, `Entity.cs`, `PhysicsBaseComponent.cs`, les outils de `CasaEngine/Framework/DebugTools`. Le dossier `Scene/Spatial/Octree` disparaît.
- **Éditeur** : la ligne « Spatial Policy » quitte l'Inspector, avec sa valeur dans la ligne « Effective runtime policy » (décision de l'auteur du 2026-12-31). Le reste profite de la correction du runtime.
- **Formats** : aucun changement. `spatial_policy` et ses deux valeurs sont lues et écrites comme avant.
- **Comportement visible** : des sprites de même profondeur et de même `draw_order` peuvent changer d'ordre une fois. Ensuite leur ordre ne dépend plus de leurs déplacements. `World.QueryEntities` rend aussi un parent quand seul son enfant touche la zone.
- **Taille** : M, 15 tâches.

## Documentation Impact

- **Engine** : `world-and-entities.md` (politiques, exemple, limites, option de débogage), `debug-tools.md`, `entity-shift.md`, `collision-2d-3d-architecture.md:107` à relire.
- **Editor** : `world-and-entities-editor.md:87-89`, `world-editing.md:154`.
- **Architecture** : `world-and-entities.md` (types, limites, D8 et D9), `debug-tools.md`.
- **Tutorials** : None, aucun ne parle de l'index ; à confirmer par recherche en fin de chantier.
- **ADR** : quatre, 0572 à 0575 (`design.md`).
- **Screenshots** : à refaire seulement si une image montre les cellules de l'octree.
- **Examples** : `SceneManagementDemo`, `docs/engine/demos-and-samples.md`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` à chaque tâche qui touche un document, `doc-verifier` à la fin.
