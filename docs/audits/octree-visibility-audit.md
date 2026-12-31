# Octree et objets visibles : audit et choix pour CasaEngine

- Date : 2026-12-31
- Commit lu : `9e2c23d70`
- Objet : répondre à trois questions de l'auteur. L'octree a-t-il des bugs ou des évolutions à faire ? Faut-il le frustum culling et l'occlusion culling ? Quels autres algorithmes pour les objets visibles ?
- Méthode : lecture du code, des ADR et des audits existants ; décompilation de MonoGame 3.8.5.1 et de bepuphysics2 2.5.0-beta.29 ; deux programmes jetables lancés une fois, sur processeur seulement. Aucun `dotnet test`, aucun éditeur, aucune démo, aucune image. Aucun correctif.
- Lecture : **[lu]** vient du code, **[mesuré]** d'une exécution (section 8), **[hypothèse]** n'est pas prouvé. Chemins relatifs à `CasaEngine/Framework/` sauf mention contraire ; `Octree/` désigne `Scene/Spatial/Octree/`.

## 1. Réponses courtes

1. **Octree.** Dans un usage ordinaire il est juste : 14 516 suites d'opérations au hasard, aucune erreur **[mesuré]**. Il a trois défauts graves dans des cas extrêmes : un objet qui s'éloigne à plus de 400 millions d'unités fait disparaître les autres ou lève une exception ; des boîtes de taille nulle au même point, ou des bornes infinies, arrêtent le programme. Un quatrième défaut est plus courant : un modèle statique déplacé dans l'éditeur garde son ancienne place dans l'index. L'octree est lent quand beaucoup d'objets bougent et n'apporte rien à une scène plate. Conseil : le remplacer par un tableau plat testé en SIMD, derrière la même interface.
2. **Frustum culling : il existe déjà**, il est bon, il faut le garder. Il manque un test par sous-objet et la prise en compte des entités enfants.
3. **Occlusion culling : ne pas le faire.** Aucun monde du dépôt n'a la forme ni la taille qui le justifient, et MonoGame n'offre que les requêtes matérielles.
4. **Autres méthodes.** À faire si une mesure le demande : distance maximale et taille minimale à l'écran, arrêt des particules et animations hors champ, tri des opaques d'avant en arrière. Plus tard : LOD, instanciation, streaming de zones. Inutile ici : imposteurs, PVS, portails.

## 2. Ce qui existe [lu]

- Chaque monde a un index, `IWorldSpatialIndex3D`. La seule implémentation est `OctreeWorldSpatialIndex` : racine de ±100 000 unités, 64 objets par nœud (`Scene/World/WorldSpatialServices.cs:28`).
- L'index contient une boîte par entité **racine**. Une entité enfant n'y est pas (ADR-0152).
- `World.Draw` l'interroge avec le volume de chaque vue, puis une seconde fois avec le volume de la carte d'ombre quand les ombres sont actives (ADR-0429).
- Autre appelant : `World.QueryEntities`, utilisé par `SteeringAgentComponent.FindEntitiesInBounds`. Les voisins, obstacles et murs du steering ont leur propre grille (`UniformGridSteeringSpatialIndex`).
- La sélection de l'éditeur, le sélecteur des outils de débogage et la physique **n'utilisent pas** l'octree. `Octree.RayCast` n'a aucun appelant.

Déjà connu, non recompté comme nouveau : D8 et D9 de [la revue du monde](retrodoc-review-world-and-entities.md), la limite des entités enfants (ADR-0152), l'ordre de soumission qui dépend des cellules (ADR-0131), le plan lointain infini (ADR-0121), les obstacles de steering jamais réindexés (D16 de [la revue de navigation](retrodoc-review-ai-navigation.md)), `AlwaysVisible` sans effet (D8 de [la revue des particules](retrodoc-review-particles.md)), l'instanciation retirée (ADR-0519).

## 3. Défauts, par gravité

Échelle des audits de revue : `bloquant` (plantage, perte de données, résultat faux), `majeur`, `mineur`.

| N° | Gravité | Probabilité | Défaut | Où | Preuve |
|---|---|---|---|---|---|
| O1 | bloquant | faible | Un objet très lointain fait perdre tous les autres, ou lève une `NullReferenceException` | `Octree/OctreeNode.cs:477`, `:109`, `:576` | reproduit |
| O2 | bloquant | faible | Plus de 64 boîtes de taille nulle au même point : débordement de pile | `OctreeNode.cs:419-424`, `:453` | reproduit |
| O3 | bloquant | très faible | Borne infinie ou NaN à l'ajout : débordement de pile | `OctreeNode.cs:41`, `:576-622` | reproduit |
| O4 | majeur | courante | Un modèle statique déplacé garde son ancienne boîte, éditeur compris | `Scene/World/World.cs:1476`, `Scene/Entities/EntityPolicyResolver.cs:116-125` | reproduit |
| O5 | majeur | selon la scène | Chaque déplacement et chaque retrait cherche l'objet dans tout l'arbre | `Octree.cs:80-106`, `OctreeNode.cs:658` | mesuré ; D9 connu, coût nouveau |
| O6 | majeur | courante en 2D | Scène plate à cheval sur `z = 0` : tous les objets restent dans la racine, l'arbre ne trie rien | `OctreeNode.cs:508-550` | mesuré |
| O7 | mineur | rare | Lire la boîte d'un composant physique efface sa marque « à réindexer » | `Scene/Entities/Components/PhysicsBaseComponent.cs:173-188` | lu |
| O8 | mineur | toujours | `ApplyPendingMoves` parcourt l'arbre à chaque image pour rien | `Octree.cs:128`, `World.cs:1501` | mesuré ; D9 connu |
| O9 | mineur | toujours | `Clear` garde la racine réduite du monde précédent | `Octree.cs:125`, `OctreeNode.cs:371` | reproduit, sans effet faux constaté |

### O1 — Perte des objets quand la racine grandit trop

Quand un objet sort de la racine, l'arbre double de taille et raccroche l'ancienne racine **si** ses bornes sont égales, au bit près, à celles d'un des huit enfants calculés. Vers 4,2 × 10⁸ unités, les nombres à virgule simple n'ont plus assez de chiffres : l'égalité échoue et l'ancienne racine est abandonnée. C'est la question D8 de la revue, tranchée ici : le cas est atteignable.

- 200 objets fixes et un qui tombe : à `y = -4,194e8`, il reste **1 objet sur 201** dans l'index, sans message.
- 10 objets fixes : au même endroit, `NullReferenceException` dans `MoveContainedItem`, puis l'objet n'est plus jamais retrouvé.

Scénario : un corps passe à travers le sol et tombe sans limite. Par calcul, il y arrive en 15 minutes avec une gravité de 1 000 unités/s², en 2 h 30 avec 9,81. Un ajout direct à cette distance suit le même chemin **[lu]**.

### O2 — Boîtes de taille nulle

Un nœud plein se divise sans limite de profondeur. Des points identiques vont toujours dans le même enfant, jusqu'à un nœud de taille nulle qui se divise encore. 65 points en (10, 10, 10) arrêtent le programme. À l'origine exacte, 65 points passent : 65 entités sans composant entrent bien dans un vrai monde.

Scénario : plus de 64 entités d'échelle 0 au même point, par exemple une réserve d'objets cachés, puisque la boîte par défaut est multipliée par l'échelle (`SceneComponent.cs:367`).

### O3 — Bornes non finies à l'ajout

`MoveItem` refuse un NaN, `AddItem` ne vérifie rien. L'arbre grandit alors sans fin. `Entity.GetBoundingBox` remplace une boîte invalide par une boîte vide à l'origine, ce qui arrête en principe les NaN d'une entité. Une position infinie peut passer ce filtre **[hypothèse]** : la boîte reproduite est celle que le calcul donne, mais l'essai a été fait sur l'octree seul.

### O4 — Modèle statique déplacé

Une entité dont la racine est un `StaticModelComponent`, un `PlayerStartComponent`, un `AnimatedSpriteComponent` ou un `TileMapComponent` reçoit par défaut la politique `StaticIndex` : elle n'est jamais réindexée. Le comportement en jeu est documenté dans [world-and-entities.md](../engine/world-and-entities.md). Mais **l'éditeur suit la même règle** : aucun code de `CasaEngine.Editor` ni de `CasaEngine.EditorServices` ne met l'index à jour.

Essai : dans un monde avec la politique d'aperçu de l'éditeur, un modèle déplacé de 500 unités est encore trouvé à l'ancienne place et pas à la nouvelle, après trois mises à jour. Effet attendu à l'écran **[hypothèse, éditeur non lancé]** : le modèle disparaît quand son ancienne place sort du champ, jusqu'au rechargement du monde.

### O7 — Marque effacée par une lecture

`GetBoundingBox` d'un composant physique remet `IsBoundingBoxDirty` à faux. Si un script lit la boîte après avoir déplacé l'objet et avant le test du monde, l'index n'est pas mis à jour à cette image. `RefreshWorldMatrixCache` marque de nouveau le composant à sa mise à jour suivante : le retard est d'une image.

### Vérifié et sans défaut trouvé

- Ajout, retrait, déplacement, croissance et réduction de la racine, objets à cheval : 14 516 suites de 600 opérations au plus, mondes de 10 à 10⁶ unités, comparées à un parcours simple. Aucun objet perdu, doublé ou oublié, aucune exception.
- 1 000 boîtes identiques d'une unité : profondeur 17, pas de plantage. Aucune allocation pendant les déplacements mesurés.
- Entités retirées pendant la mise à jour, entrées en échec, bornes tenues, entités posées dans la vue : les chemins de `World` sont cohérents **[lu]**. Les entités invisibles ou désactivées restent dans l'index et sont écartées par `Entity.Draw`.

## 4. Performance et choix de la structure

Médiane / minimum, en microsecondes, machine chargée. « 3D » : cube de densité constante. « Plat » : objets épais d'une unité sur `z = 0`, comme un jeu 2D.

| Scène | Objets | Vus (moyenne) | Octree | Boucle simple | Tableau SIMD | Arbre bepu + test exact |
|---|---|---|---|---|---|---|
| 3D | 100 | 9 | 0,96 / 0,96 | 0,99 / 0,98 | **0,12 / 0,12** | 0,66 / 0,66 |
| 3D | 1 000 | 95 | 19,4 / 18,3 | 16,8 / 16,2 | **1,16 / 1,15** | 6,9 / 6,3 |
| 3D | 10 000 | 371 | 48,8 / 35,1 | 151 / 128 | **14,4 / 12,6** | 35,3 / 19,0 |
| 3D | 50 000 | 611 | 209 / 82,6 | 848 / 316 | **59,3 / 51,2** | 133 / 58,2 |
| Plat | 1 000 | 77 | 22,4 / 22,1 | 21,8 / 21,6 | **1,06 / 1,05** | 4,1 / 4,1 |
| Plat | 10 000 | 82 | 176 / 171 | 175 / 168 | 11,0 / 10,9 | **7,3 / 5,2** |
| Plat | 50 000 | 82 | 804 / 667 | 769 / 641 | 51,2 / 50,3 | **21,3 / 8,0** |

| Scène | Objets | Déplacer un objet, par recherche (actuel) | Déplacer un objet, par poignée | Retirer un objet | Marche `ApplyPendingMoves` | Réécrire **tout** le tableau | Mettre à jour **tout** l'arbre bepu |
|---|---|---|---|---|---|---|---|
| 3D | 1 000 | 1,83 / 1,82 | 0,07 / 0,06 | 1,76 | 2,4 | 3,3 | 34 |
| 3D | 10 000 | 18,7 / 18,1 | 0,08 / 0,08 | 17,8 | 14,3 | 32,4 | 537 |
| 3D | 50 000 | 125 / 120 | 0,11 / 0,11 | 123 | 102 | 178 | 4 079 |
| Plat | 1 000 | 1,66 / 1,66 | 0,86 / 0,86 | 1,44 | 0,6 | 3,2 | 34 |
| Plat | 10 000 | 15,6 / 15,6 | 7,9 / 7,9 | 15,7 | 5,9 | 33,4 | 510 |
| Plat | 50 000 | 80,5 / 80,2 | 39,9 / 39,3 | 80,8 | 30,1 | 168 | 3 948 |

Les déplacements sont de petits pas, 0,2 unité au plus par axe. Le retrait est une seule passe. Les autres chiffres sont stables, sauf les requêtes à 50 000 objets, où médiane et minimum diffèrent jusqu'à 2,7 fois. L'écart entre octree et tableau reste dans le même sens.

Ce que cela dit :

- **Le problème est le déplacement, pas la requête.** Par calcul, si tous les objets bougent à chaque image : 1,8 ms pour 1 000, environ 190 ms pour 10 000. Le tableau est réécrit en 3 et 32 µs. Un corps dynamique peut être déplacé deux fois par image (`World.cs:1478` et `:1305`), et un élément d'effet passe par `RefreshSpatialBounds`.
- **Garder une poignée ne suffit pas** : dans une scène plate, la racine est une longue liste, relue à chaque déplacement.
- **Jusqu'à 100 objets, rien de tout cela ne compte** : une requête coûte 1 µs. Sous 64 objets l'arbre n'a qu'un nœud. Le plus grand monde sur disque trouvé dans `Projects/` a 9 entités ; les jeux des autres dépôts n'ont pas été regardés.
- **À partir de quand** : environ 300 objets mobiles coûtent 0,5 ms par image dans un monde de 1 000, et une trentaine suffisent dans un monde de 10 000.

| Option | Pour | Contre | Avis |
|---|---|---|---|
| **Tableau plat en SIMD** | Le plus rapide en requête 3D, de 3 à 17 fois l'octree en médiane ; mise à jour directe ; pas de racine ni de profondeur, donc O1 et O2 disparaissent ; ordre de soumission stable possible | Coût proportionnel au nombre total : 51 à 59 µs à 50 000 | **Conseillé** |
| Octree actuel réparé | Petit changement | Reste lent en scène plate | Seulement si l'auteur veut un correctif minimal |
| Octree lâche | Un objet à cheval descend quand même | Plus complexe, sans gain attendu ici | Non |
| BVH dynamique à boîtes élargies | Bon avec beaucoup d'objets et de petits déplacements | Équilibrage et marges à régler | Au-delà de 50 000 objets environ **[hypothèse]** |
| Grille | Simple en 2D | Taille de cellule à choisir par jeu | Non pour le rendu, déjà bien pour le steering |
| Arbre de bepuphysics2 | Déjà dans les dépendances, très bon en scène plate | Pas de requête par volume de vue dans l'API lue ; mise à jour 10 à 23 fois plus chère que le tableau ; lie le rendu à une bibliothèque de physique, contre `AGENTS.md` §9.6 | Non |

L'arbre **de la simulation** ne peut pas servir : il contient les formes de collision, pas les boîtes des images, et un objet sans physique n'y est pas.

Sources : DICE a remplacé son arbre par un parcours parallèle simple dans Battlefield 3, trois fois plus rapide avec un cinquième du code, pour environ 15 000 objets ([Culling the Battlefield](https://www.slideshare.net/DICEStudio/culling-the-battlefield-data-oriented-design-in-practice)). Boîtes élargies : [b2DynamicTree de Box2D](https://google.github.io/liquidfun/API-Ref/html/b2_dynamic_tree_8h_source.html). Octree lâche : [Ulrich](https://tulrich.com/geekstuff/partitioning.html). Ces pages ont été lues par extraits de recherche, pas en entier.

## 5. Frustum culling

Il est correct. MonoGame teste la boîte contre les six plans : jamais d'oubli, quelques objets gardés à tort près des coins **[lu]**.

| Sujet | État |
|---|---|
| Entité et ses composants | Correct ; une boîte pour toute l'entité |
| Sous-maillages | **Pas de test propre** : un grand modèle est dessiné en entier dès qu'un coin est vu |
| Entités enfants | **Manque connu** (ADR-0152) : un enfant à 300 unités n'agrandit pas la boîte du parent, confirmé par l'essai |
| Maillages skinnés | Boîtes par os, réindexées avec la pose |
| Sprites | Par entité ; cube englobant pour un sprite face à la caméra |
| Particules et effets | Boîte recalculée à chaque mise à jour, tenue entre deux pas d'une horloge de rendu |
| Tuiles | Plage visible exacte, ou par bloc si la carte est tournée |
| Plan lointain infini | Correct avec cinq plans, essayé. Aucun nœud n'est jamais « entièrement dedans », donc un test par objet. Une carte de tuiles droite est dessinée en entier (ADR-0121), éditeur seulement |
| Ombres | Une lumière directionnelle, une carte, pas de cascade. Les objets hors champ sont ajoutés. Ceux vus par la caméra sont dessinés dans la carte **même hors de son volume** (`Rendering/Draw/ShadowPass.cs:70-95`) : travail en trop, image juste |
| Plusieurs vues, écran partagé, aperçus | Une requête par vue, correct |
| Déformation par la profondeur | Volume élargi sans limite de hauteur : juste, moins sélectif |

## 6. Occlusion culling : ne pas le faire

Ce que permet MonoGame DesktopGL 3.8.5.1, avec le profil HiDef du jeu (`Application/CasaEngineGame.cs:285`) :

| Méthode | Possible ? | Avis |
|---|---|---|
| Requêtes matérielles (`OcclusionQuery`) | Oui, déjà utilisées pour les lens flares | Réponse en retard d'une image ou plus, donc objets qui surgissent, et un dessin par test. Utile pour de grandes scènes très cachées, comme une ville ([GPU Gems 2, chap. 6](https://developer.nvidia.com/gpugems/GPUGems2/gpugems2_chapter06.html)) |
| Hi-Z sur la carte graphique | Non en pratique : aucun type de compute shader ni de dessin indirect dans l'assembly | Non |
| Rasterisation logicielle | Oui, en C# | Gros travail et modèles cachants à fournir |
| Portails et pièces | Oui | Exige un travail de décor dans chaque niveau |
| PVS précalculé | Oui | Exige un calcul et un format de fichier ; mauvais avec les décors mobiles |

Unity avertit que son propre système peut coûter autant de processeur qu'il en fait gagner, et le conseille surtout quand la carte graphique est limitée par le surdessin, avec des pièces bien séparées ([manuel](https://docs.unity3d.com/6000.2/Documentation/Manual/OcclusionCulling.html)). Les mondes du dépôt n'ont pas cette forme.

Pour un jeu en pièces, **désactiver les pièces non visitées** donne l'essentiel du gain sans algorithme. À revoir seulement si un jeu réel montre, par une mesure, que la carte graphique est saturée par des objets cachés. Les `CameraOccluder` du moteur sont autre chose : ils cachent ce qui gêne la caméra.

## 7. Autres méthodes

| Méthode | État [lu] | Avis |
|---|---|---|
| Tri par matière | Présent pour les maillages statiques (shader, matière, maillage) | Garder. Les maillages skinnés opaques suivent l'ordre de soumission |
| Tri des opaques par profondeur | Absent | À faire si la carte graphique limite ; petit changement de clé |
| Distance maximale par objet | Absent, hors plan lointain | **À faire** : simple, dans le même test que le frustum |
| Taille minimale à l'écran | Absent | **À faire** avec la distance |
| Arrêt des animations et particules hors champ | Absent : tout est calculé à chaque mise à jour | **À faire, par option**. Événements, sons et mouvement de racine doivent continuer |
| Culling des ombres par le volume de la lumière | Partiel, voir section 5 | À faire, petit |
| Culling des lumières | 8 ponctuelles gardées par score, sans test de la vue ; toutes les entités parcourues par vue | Plus tard, si un monde a beaucoup de lumières |
| LOD | Absent | Plus tard ; exige des modèles et un format |
| Instanciation | Retirée (ADR-0519) ; `DrawInstancedPrimitives` existe dans MonoGame | Plus tard, pour un décor très répété |
| Regroupement | Présent pour les sprites, particules et blocs de tuiles | Suffisant |
| Streaming de zones | Absent | Plus tard, projet à part, pour un monde ouvert |
| Imposteurs | Absent | Inutile : les objets lointains sont rares ici |

## 8. Mesures

Le 2026-12-31, de 07:29:33 à 07:30:09, .NET 9.0.23, 24 fils, AVX2, Release sans compilation par paliers. **La machine était chargée** par d'autres compilations et tests. 15 passes par requête, 5 par déplacement, 9 pour les mises à jour complètes ; 16 points de vue ; champ de 1 radian, portée 100. Les sources de l'octree étaient celles du commit lu. Les essais « monde » utilisaient un `CasaEngine.dll` Debug d'un autre worktree, sans différence dans `Framework/Scene` ni `Core/Math` avec ce commit.

Les trois essais de plantage tenaient en quelques lignes, dans des processus séparés :

```csharp
Octree<object> New() => new(new BoundingBox(Vector3.One * -100000, Vector3.One * 100000), 64);
// O2: stack overflow
var a = New(); for (int i = 0; i < 65; i++) a.AddItem(new BoundingBox(new Vector3(10), new Vector3(10)), new object());
// O3: stack overflow, the same with NaN
New().AddItem(new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.PositiveInfinity)), new object());
// O1: 200 still boxes near the origin, then one that falls: y -= 100 * 2^k, MoveItem, count the items
```

Le test SIMD, par huit boîtes (centre `X, Y, Z`, demi-taille `A, B, C`) et pour chacun des six plans :

```csharp
var d = X * n.X + Y * n.Y + Z * n.Z + Vector256.Create(plane.D)
      - (A * MathF.Abs(n.X) + B * MathF.Abs(n.Y) + C * MathF.Abs(n.Z));
inside &= Vector256.LessThanOrEqual(d, Vector256<float>.Zero);
```

Il a rendu le même nombre d'objets que l'octree, à un près, sur les 16 points de vue de chaque scène. Non mesuré : temps de la carte graphique, jeu réel, octree lâche, BVH à boîtes élargies.

## 9. Évolutions, par gain et coût

| N° | Évolution | Gain | Coût |
|---|---|---|---|
| E1 | Réindexer dans l'éditeur un objet statique déplacé (O4) | fort | S |
| E2 | Tableau plat SIMD à la place de l'octree (O1, O2, O5, O6, O8, O9) | fort avec beaucoup d'objets mobiles ; supprime une famille de bugs | M |
| E3 | Refuser les bornes non finies à l'entrée de l'index, avec un seul avertissement qui nomme l'entité (O3) | moyen | S |
| E4 | Compter les entités enfants dans la boîte du parent | moyen, corrige des disparitions | M, révise ADR-0152 |
| E5 | Distance maximale et taille minimale à l'écran | moyen, selon le jeu | S à M |
| E6 | Pause des animations et particules hors champ, par option | moyen à fort, non mesuré | M |
| E7 | Test par sous-maillage, et ombres limitées au volume de la lumière | faible à moyen | S à M |
| E8 | LOD, instanciation, streaming | nul aujourd'hui | L |

## 10. À ne pas faire

- Un système d'occlusion culling.
- Utiliser l'arbre de la physique pour le rendu.
- Garder deux index, ou un réglage pour choisir entre eux.
- Accélérer encore les requêtes : elles coûtent peu ; ce sont les déplacements qui coûtent.
- Ajouter LOD ou instanciation sans jeu qui en montre le besoin.

## 11. Lots proposés

1. **Lot 1, corrections** : E1 et E3, avec un test pour chaque défaut reproduit.
2. **Lot 2, nouvel index** : E2 derrière `IWorldSpatialIndex3D`, ordre stable, retrait de l'octree et de sa vue de débogage. Les tests de monde existants servent de garde ; `OctreeSplitPlaneTests` part avec l'octree. Une ADR.
3. **Lot 3, enfants** : E4, avec révision d'ADR-0152.
4. **Lot 4, réglages de visibilité** : E5, E6 et E7, après une mesure dans un vrai jeu.

## 12. Questions à l'auteur

- **Q1.** Remplacer l'octree ou le réparer ? *Conseil : le remplacer. Réparer O1, O2 et O5 touche déjà presque tout le fichier, sans régler les scènes plates.*
- **Q2.** `Octree<T>` est public. Le supprimer, sans `[Obsolete]` ? *Conseil : oui, après une recherche dans les jeux des autres dépôts.*
- **Q3.** En jeu, un objet statique déplacé par un script doit-il être réindexé tout seul ? *Conseil : oui. Oublier une politique ne devrait pas faire disparaître un objet ; le coût d'un test par entité reste à mesurer.*
- **Q4.** La boîte du parent doit-elle compter ses entités enfants ? *Conseil : oui.*
- **Q5.** Que faire d'un objet aux bornes infinies ou NaN ? *Conseil : le garder toujours visible, avec un avertissement unique.*
- **Q6.** Quel est le plus gros monde prévu dans vos jeux, en objets et en objets mobiles ? *Le lot 2 est urgent au-delà de 300 objets mobiles environ, confortable en dessous.*
- **Q7.** D'accord pour écarter l'occlusion culling ? *Conseil : oui.*
