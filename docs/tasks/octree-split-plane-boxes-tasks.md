# Plan agent IA — Boîtes posées sur un plan de coupe de l'octree

Plan proposé le 2026-12-22 à partir d'une lecture du code au commit `fa582a23f` (`main`). O1 et O2 tranchés par l'auteur le 2026-12-22 (option A′, pas d'ADR). **Lancement non demandé** : aucune modification de code avant que l'auteur demande le départ.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

En build Debug, charger un monde dont une entité est un mesh statique à boîte englobante plate en Y (hauteur nulle) posée exactement sur `y = 0` déclenche `Debug.Assert(childBigEnough == null)` dans `OctreeNode<T>.SplitChildren`. En Release, il n'y a pas d'assertion et le monde se charge.

Le chantier corrige l'octree pour qu'une boîte contenue par plusieurs enfants lors d'une découpe soit placée de façon déterministe, sans assertion, et ajoute les tests qui reproduisent le cas. Il ne change ni l'API publique de l'octree ni le résultat des requêtes.

## État vérifié du dépôt (2026-12-22)

Lecture du code au commit `fa582a23f`.

- **Racine de l'octree du monde** : `WorldSpatialServices.CreateDefault` crée `new OctreeWorldSpatialIndex(new BoundingBox(Vector3.One * -100000, Vector3.One * 100000), 64)` (`CasaEngine/Framework/Scene/World/WorldSpatialServices.cs:28`). La boîte est symétrique : son centre, `(Min + Max) * 0.5f` (`CasaEngine/Core/Math/Geometry/BoundingBoxHelper.cs:175`), vaut exactement `(0, 0, 0)`. Les plans de coupe de la racine sont donc `x = 0`, `y = 0` et `z = 0`.
- **Chemin d'ajout** : `World.AddInSpacePartitioning` appelle `SpatialServices.WorldIndex.Add(actor, actor.GetBoundingBox())` (`CasaEngine/Framework/Scene/World/World.cs:1456`), puis `Octree<T>.AddItem` → `OctreeNode<T>.AddItem` → `CoreAddRootItem` → `CoreAddItem` (`OctreeNode.cs:41-62`, `415-455`).
- **Découpe** : `CoreAddItem` appelle `SplitChildren(ref item.Bounds, null)` quand le nœud a déjà `MaxChildren` objets et pas d'enfant (`OctreeNode.cs:422-424`). `ResizeAndAdd` l'appelle aussi sur une nouvelle racine agrandie (`OctreeNode.cs:580`).
- **Bornes des enfants** : `SplitChildren` construit chaque enfant par `childCenter = center + quaterDimensions * (±1, ±1, ±1)`, `min = childCenter - quaterDimensions`, `max = childCenter + quaterDimensions` (`OctreeNode.cs:471-480`). Pour la racine du monde, `quaterDimensions = 50000` : les enfants du bas ont `Max.Y = -50000 + 50000 = 0`, ceux du haut `Min.Y = 50000 - 50000 = 0`, valeurs exactes en `float`. Deux enfants voisins partagent donc leur face sur le plan de coupe.
- **Test de contenance inclusif** : `MonoGame.Framework.DesktopGL` 3.8.5.1 (`Directory.Packages.props:19`), `BoundingBox.Contains(BoundingBox)` rend `Contains` si `box.Min.X >= Min.X && box.Max.X <= Max.X` et de même en Y et Z (décompilé par `ilspycmd` depuis `lib/net8.0/MonoGame.Framework.dll`). Les deux bornes sont inclusives.
- **Cause de l'assertion** : une boîte avec `Min.Y = Max.Y = 0` vérifie `0 >= -100000 && 0 <= 0` pour l'enfant du bas et `0 >= 0 && 0 <= 100000` pour celui du haut. Si elle tient aussi dans une seule moitié en X et en Z, deux enfants rendent `Contains` au test `childBounds.Contains(itemBounds) == ContainmentType.Contains` (`OctreeNode.cs:492`). Au second, `childBigEnough` n'est plus `null` et `Debug.Assert(childBigEnough == null)` échoue (`OctreeNode.cs:494`). Le même cas existe pour toute boîte d'épaisseur nulle sur un axe, posée exactement sur le plan de coupe de cet axe, à n'importe quelle profondeur et dans le chemin `ResizeAndAdd`.
- **Condition de déclenchement** : l'assertion ne regarde que la boîte passée à `SplitChildren`, c'est-à-dire l'objet dont l'ajout fait découper le nœud (le `MaxChildren + 1`-ième, soit le 65ᵉ pour la racine du monde) ou l'objet qui force l'agrandissement de la racine. Les objets déjà présents passent par `PushItemsToChildren` (`OctreeNode.cs:515-540`), qui prend le premier enfant qui les contient, sans assertion. Je n'ai pas vérifié l'ordre des entités dans le monde observé : que le mesh plat soit bien l'objet qui déclenche la découpe est une déduction du code, pas une mesure.
- **Comportement en Release** : la boucle continue après le premier enfant trouvé et écrase `childBigEnough`. Elle garde donc le **dernier** enfant qui contient la boîte dans l'ordre `x`, puis `y`, puis `z`, de -1 à +1 (`OctreeNode.cs:471-496`), soit l'enfant du haut (`y = +1`) pour une boîte sur `y = 0`. L'objet est ensuite ajouté à cet enfant (`OctreeNode.cs:425-429`). Les autres chemins (`CoreAddItem` sur un nœud déjà découpé, `PushItemsToChildren`, `MoveContainedItem`, `OctreeNode.cs:84-91`, `432-441`, `520-528`) prennent le **premier** enfant qui contient l'objet, soit celui du bas.
- **Requêtes** : `CoreGetContainedObjects` (boîte et frustum) et `RayCast` testent chaque nœud par intersection inclusive (`OctreeNode.cs:229-252`, `290-340`). Qu'un objet sur le plan soit rangé dans l'enfant du haut ou du bas, il est trouvé par les mêmes requêtes. Seul l'ordre des résultats dépend de l'enfant choisi.
- **Assertions voisines** : `OctreeNode.cs:447` et `536` vérifient qu'un objet resté dans un nœud ne tient dans aucun enfant. Elles restent vraies, car le placement par premier enfant met l'objet dans un enfant dès qu'un enfant le contient.
- **Tests** : aucun test de l'octree dans `CasaEngine.Tests` (`rg -ln "Octree" CasaEngine.Tests` ne trouve rien). Projet xUnit, `InternalsVisibleTo("CasaEngine.Tests")` déclaré (`CasaEngine/InternalsVisibleTo.Tests.cs:3`). `OctreeNode<T>.Children`, `Bounds` et `OctreeItem<T>.Container` sont publics.
- **Documentation** : aucun document de `docs/engine/` ne décrit l'octree (`rg -il octree docs/engine` ne trouve qu'une mention dans `static-sprite-component.md`).
- Arbre de travail : plan écrit dans un worktree dédié, sans modification préexistante.

### Pratiques d'autres moteurs (connaissance générale, non vérifiée dans leurs sources)

- Octree strict : un objet descend dans un enfant seulement s'il y tient entièrement ; un objet qui chevauche une coupe reste dans le parent. Le choix est unique par construction.
- Octree lâche (« loose octree ») : l'enfant est choisi par le centre de l'objet, les bornes des enfants étant élargies d'un facteur ; un seul enfant est candidat. C'est le schéma courant des octrees de scène des grands moteurs.
- Arbres à intervalles semi-ouverts : chaque enfant possède `[min, max[`, une valeur sur le plan va toujours du même côté.
- Point commun : le placement d'un objet ne dépend jamais d'une égalité exacte sur un plan de coupe, et il est déterministe. Ici, le placement est déterministe en Release ; seule l'assertion suppose à tort qu'un objet ne tient que dans un enfant.

## Options de correction

| Option | Changement | Effet en Release | Avis |
|---|---|---|---|
| A | Supprimer l'assertion `OctreeNode.cs:494` ; garder le dernier enfant qui contient la boîte, et le dire dans un commentaire | Aucun : même enfant, même structure | **Recommandée** : correction minimale, comportement Release identique |
| B | Garder le **premier** enfant qui contient la boîte (`childBigEnough ??= newChild`), sans assertion | L'objet qui déclenche la découpe passe de l'enfant du haut à celui du bas ; ordre des résultats de requête possiblement changé ; ensemble des résultats identique | Plus cohérent avec `CoreAddItem`, `PushItemsToChildren` et `MoveContainedItem`, qui prennent tous le premier enfant |
| C | Une boîte contenue par plusieurs enfants reste dans le parent | Change le placement dans tous les chemins d'ajout et de déplacement, et oblige à revoir les assertions `447` et `536` | Écartée : trop large pour le besoin |
| A′ | Parmi les enfants qui contiennent la boîte, garder celui qui est du côté « supérieur ou égal » au centre du nœud sur chaque axe, selon le centre de la boîte (règle d'octree lâche) ; une seule fonction, utilisée par tous les chemins qui choisissent un enfant | Dans `SplitChildren`, même enfant qu'aujourd'hui (le dernier de la boucle est le côté +1 sur chaque axe où la boîte est sur le plan) ; dans `CoreAddItem`, `PushItemsToChildren` et `MoveContainedItem`, une boîte d'épaisseur nulle sur un plan passe du côté −1 au côté +1 : ensemble des résultats identique, ordre possiblement changé | **Retenue** par l'auteur (D1) |
| D | Contenance semi-ouverte (`[min, max[`) pour le choix d'un enfant | Change la sémantique de contenance de l'octree entier | Écartée : changement de comportement transverse |

Décision : **A′** (D1). Une boîte qui ne tient que dans un enfant va dans cet enfant, comme avant : la règle ne départage que les boîtes d'épaisseur nulle posées exactement sur un plan de coupe.

## Décisions verrouillées

- **D1** (O1, auteur, 2026-12-22) : option A′, choix de l'enfant par le centre de la boîte, côté « supérieur ou égal », dans tous les chemins qui choisissent un enfant.
- **D2** (O2, auteur, 2026-12-22) : pas d'ADR ; la règle est documentée dans le code et dans ce plan.
- **D3** (O3, auteur, 2026-12-22) : si l'enfant désigné par le centre ne contient pas la boîte (faces arrondies), garder le premier enfant qui la contient.
- **D4** (auteur, 2026-12-22) : fusion locale dans `main` après la validation, sans push.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/octree-split-plane-boxes`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : `CoreAddItem` et `SplitChildren` servent aussi aux déplacements par image (`ApplyPendingMoves`) : pas d'allocation, de LINQ ni de closure ajoutées.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` en Debug : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` en Debug : tous les tests passent, nouveaux tests de l'octree compris.
- `CasaEngine.Demos` lancé en Debug, une démo 3D ouverte : pas d'assertion, rendu inchangé.

---

## Phase 1 — Correction et tests

### ✅ T1.1 — Tests qui reproduisent une boîte plate sur un plan de coupe

- Objectif : des tests xUnit qui font passer par `SplitChildren` une boîte d'épaisseur nulle posée sur un plan de coupe, par les deux chemins (`CoreAddItem` et `ResizeAndAdd`).
- Fichiers : `CasaEngine.Tests/Scene/OctreeSplitPlaneTests.cs` (nouveau).
- Étapes :
  1. Cas « découpe » : `Octree<object>` de racine `[-100000, 100000]³` et `maxChildren = 64` (les valeurs de `WorldSpatialServices`) ; ajouter 64 petites boîtes hors des plans de coupe, puis une boîte `Min = (10, 0, 10)`, `Max = (20, 0, 20)`.
  2. Cas « agrandissement » : racine `[-1, 1]³` ; ajouter une boîte `Min = (1.5, 1, 1.5)`, `Max = (2.5, 1, 2.5)`, hors de la racine. Le code donne une nouvelle racine `[-1, 3]³` de plans de coupe `1` (`OctreeNode.cs:549-580`) : la boîte tient dans deux de ses enfants. À vérifier par le test lui-même (bornes de `CurrentRoot`) avant de s'y fier.
  3. Cas symétriques en X et en Z, et une boîte réduite à un point au centre (contenue par les huit enfants).
  4. Assertions : l'ajout réussit ; `GetAllContainedObjects` rend chaque objet une seule fois ; une requête par boîte et une requête par frustum qui couvrent le plan rendent l'objet plat ; l'objet est rangé dans un seul nœud (`OctreeItem<T>.Container`), et ce nœud est l'enfant du côté « supérieur ou égal » sur chaque axe où la boîte est sur le plan (D1), quel que soit le chemin (découpe, nœud déjà découpé, poussée des objets existants, déplacement).
  5. Avant la correction, lancer ces tests en Debug et consigner ce qui se passe réellement. En .NET, un `Debug.Assert` qui échoue sans débogueur arrête normalement le processus (connaissance générale, à constater ici et non à supposer) : si l'hôte de test s'arrête, le noter et ne committer les tests qu'avec T1.2.
- Validation : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter OctreeSplitPlaneTests` avant la correction : échec constaté et décrit dans la note de la tâche.
- Commit : regroupé avec T1.2 si l'hôte de test s'arrête (un commit ne doit pas casser la suite de tests) ; sinon `test(scene): reproduce flat boxes on an octree split plane`.
- Note de validation (2026-12-22) : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Debug --filter OctreeSplitPlaneTests` avant la correction : 21 tests, 21 échecs, l'hôte de test ne s'arrête pas. L'hôte de test VSTest intercepte `Debug.Fail` et le traduit en `Microsoft.VisualStudio.TestPlatform.TestHost.DebugAssertException` (« translated … to avoid terminating the process hosting the test ») : les 6 cas de découpe (5 boîtes, chemin `CoreAddItem`, et le cas d'agrandissement `ResizeAndAdd`) échouent sur `childBigEnough == null`. Les 15 cas des chemins nœud déjà découpé, poussée des objets existants et déplacement échouent sur l'enfant attendu : l'objet est rangé dans le premier enfant qui le contient (côté −1), et non du côté « supérieur ou égal ». L'hôte ne s'étant pas arrêté, les tests sont committés seuls, selon la règle de commit de la tâche.

### ✅ T1.2 — Placement déterministe d'une boîte contenue par plusieurs enfants

- Objectif : `SplitChildren` n'échoue plus en Debug quand plusieurs enfants contiennent la boîte, avec le choix d'enfant de l'option retenue en O1.
- Fichiers : `CasaEngine/Framework/Scene/Spatial/Octree/OctreeNode.cs`.
- Étapes :
  1. Ajouter une méthode privée, sans allocation, qui rend l'indice de l'enfant du côté « supérieur ou égal » au centre du nœud selon le centre de la boîte, puis vérifie que cet enfant contient la boîte (sinon : aucun enfant). Commentaire court : des enfants voisins partagent leurs faces et la contenance est inclusive ; une boîte posée sur un plan de coupe tient dans plusieurs enfants, et la règle du centre (octree lâche) en choisit un seul.
  2. `SplitChildren` : supprimer `Debug.Assert(childBigEnough == null)` (`OctreeNode.cs:494`) et choisir l'enfant par cette méthode une fois les huit enfants créés.
  3. `CoreAddItem`, `PushItemsToChildren`, `MoveContainedItem` : remplacer la recherche du premier enfant qui contient l'objet par la même méthode. Vérifier que l'ordre de création des enfants permet de passer d'un indice à l'enfant ; sinon ⚠️ et question.
  4. Les assertions `447` et `536` restent : un objet resté dans un nœud ne tient toujours dans aucun enfant (si un enfant le contient, la méthode en rend un). `ResizeAndAdd` n'est pas changé en dehors de son appel à `SplitChildren`.
- Validation : `dotnet build CasaEngine.MonoGame.sln` (0 erreur) ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` en Debug, tous les tests verts, `OctreeSplitPlaneTests` compris.
- Commit : `fix(scene): place boxes lying on an octree split plane without asserting`
- Note de validation (2026-12-22) : méthode privée `GetChildContaining(ref BoundingBox)` ajoutée ; indice `4·(x ≥ cx) + 2·(y ≥ cy) + (z ≥ cz)`, qui correspond à l'ordre de création des enfants de `SplitChildren` (boucles `x`, `y`, `z` de −1 à +1, `i++`) ; l'enfant est rendu seulement s'il contient la boîte. Utilisée par `SplitChildren` (assertion `childBigEnough == null` et variable `childBigEnough` supprimées ; le choix est fait après `PushItemsToChildren`), `CoreAddItem`, `PushItemsToChildren` et `MoveContainedItem`. Assertions « aucun enfant ne contient l'objet resté dans le nœud » de `CoreAddItem` et `PushItemsToChildren` conservées ; `ResizeAndAdd` inchangé. Ni LINQ, ni closure, ni allocation. `dotnet build CasaEngine.MonoGame.sln -c Debug` : 0 erreur (245 avertissements). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Debug` : 12444 réussis, 0 échec, dont les 21 `OctreeSplitPlaneTests`. Limite : voir O3.

### ✅ T1.4 — Repli sur le premier enfant (D3)

- Objectif : une boîte logée dans l'écart d'arrondi des faces des enfants va dans l'enfant qui la contient.
- Fichiers : `CasaEngine/Framework/Scene/Spatial/Octree/OctreeNode.cs`, `CasaEngine.Tests/Scene/OctreeSplitPlaneTests.cs`.
- Commit : `fix(scene): fall back to the first containing octree child when faces are rounded`
- Note de validation (2026-12-22) : `GetChildContaining` parcourt les enfants si celui du centre ne contient pas la boîte (sans allocation). Test ajouté ; sans le repli il échoue sur l'assertion Debug de `CoreAddItem` (constaté). `dotnet build CasaEngine.MonoGame.sln -c Debug` : 0 erreur. Suite complète en Debug, trois passages : 12 445/12 445 au deuxième ; 2 échecs au premier et au troisième, sans lien avec l'octree et non reproduits d'un passage à l'autre (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `StaticModelImportOutputTests.TheImportReadsTheReferenceOutput(probe: "unlit")`).

### ✅ T1.3 — Validation globale et démo

- Objectif : confirmer qu'aucun autre comportement ne change.
- Fichiers : ce plan.
- Étapes :
  1. Build Debug de `CasaEngine.MonoGame.sln` et suite de tests complète.
  2. Lancer `CasaEngine.Demos` en Debug et ouvrir au moins une démo 3D ; noter laquelle et ce qui est observé (pas d'assertion, rendu identique).
  3. Si l'auteur a un monde qui reproduit le cas, il le charge en Debug : pas d'assertion. Sinon la tâche reste 🧪 sur ce point.
- Validation : résultats notés sous la tâche.
- Commit : `docs(tasks): record the octree split plane validation`
- Note de validation (2026-12-22) :
  1. `dotnet build CasaEngine.MonoGame.sln -c Debug` : 0 erreur. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Debug` : 12444 réussis, 0 échec (voir T1.2).
  2. `CasaEngine.Demos` en Debug, démo 3D « Static model demo » (`CASAENGINE_START_DEMO`, capture automatique `CASAENGINE_CAPTURE_SCREENSHOT_PATH` hors du dépôt, délai 4 s) : code de sortie 0, aucune assertion ; la capture montre le damier, le cube et la sphère attendus. Pas de capture d'avant la correction : « rendu identique » n'est pas comparé au pixel. Parcours complet `CASAENGINE_DEMO_CYCLE=60` en Debug (toutes les démos, deux tours) : `result=PASS steps=209 failedChecks=0 errors=0`, code de sortie 0, aucune assertion.
  3. Monde qui reproduit le cas chargé en Debug le 2026-12-22 avec `CasaEngine.Launcher` construit dans ce worktree : aucune assertion, le monde s'affiche comme en Release (capture hors du dépôt).

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Résolu le 2026-12-22 : option A′ (D1). | T1.1, T1.2 |
| O2 | Résolu le 2026-12-22 : pas d'ADR (D2). | T1.2 |
| O3 | Résolu le 2026-12-22 (D3) : repli sur le premier enfant qui contient la boîte quand l'enfant du centre ne la contient pas. Le cas est mesuré, pas seulement déduit : le test `Flat_box_in_a_rounded_face_gap_goes_to_the_child_that_contains_it` trouve une racine où les faces arrondies des enfants ne tombent pas sur le centre, et échoue sans le repli (assertion Debug de `CoreAddItem`). | T1.2 |

## Hors périmètre

- Passage à un octree lâche, à des intervalles semi-ouverts, ou à une règle « reste dans le parent » (options C et D).
- Changement de la taille de la racine ou de `maxChildren` dans `WorldSpatialServices`.
- Document d'architecture de l'octree dans `docs/engine/` : aucun n'existe, et la correction ne change pas de comportement documenté.
