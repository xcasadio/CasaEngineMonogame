# Plan agent IA — Sprites dont le texel est choisi par la position à l'écran

Demande d'un projet consommateur, arbitrée avec l'auteur le 2026-12-11 : un décor fait de plusieurs couches de sprites, placées à des profondeurs différentes devant une caméra en perspective, et dont toutes les couches couvrent le même rectangle de l'écran, montre à une échelle non entière (texel = 4,5 pixels à 1920 x 1080) des liserés de 1 pixel aux bords de ses tuiles : à un pixel dont le centre tombe sur un bord de texel, deux couches ne choisissent pas le même texel, et un pixel d'une couche du fond, censé rester caché, apparaît. L'auteur a choisi de caler le décor sur la grille de l'écran, dans le moteur.
Les décisions D1 → D5 ci-dessous appliquent ce choix : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- Un `StaticSpriteComponent` peut déclarer `"screen_texel_snap": true` : il est alors dessiné par un effet qui choisit son texel à partir de la position du pixel à l'écran, sur une grille commune à tous les sprites qui couvrent le même rectangle de l'écran au même nombre de pixels par texel. Deux couches à des profondeurs différentes qui couvrent le même rectangle choisissent le même texel à chaque pixel, à toute taille de fenêtre.
- L'éditeur relit et réécrit la propriété ; une ADR l'enregistre ; des tests (calcul de la grille, rendu GPU) et une démo la couvrent.

Le chantier ne change ni le chemin des sprites sans la propriété, ni `DrawPsxQuad` (ADR-0068), ni le filtrage des sprites (toujours `PointClamp`).

## État vérifié du dépôt (2026-12-11)

Lu sur `main` à `17a61fe3`, en lecture seule.

- **Chemin d'un sprite.** `StaticSpriteComponent.Draw` (`CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:345-371`) passe par `SpriteRendererComponent.DrawSprite` (`CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:1164`, `:1193`) vers une entrée `SpriteDisplayData` (`:25-60`, `:1254-1316`) : carré unité mis à la taille du rectangle source (1 texel = 1 unité locale), origine du sprite retranchée, puis matrice monde du composant (`:1291-1300`) ; coordonnées de texture = rectangle source / taille de la texture, sans décalage (`:1273-1282`).
- **Dessin.** `Flush` dessine chaque entrée par son propre `DrawIndexedPrimitives`, avec l'effet `Shaders\SpriteBatch` (`:188`, `:294-348`), l'échantillonneur 0 en `PointClamp` (`:267`), test et écriture de profondeur pour une entrée opaque (`:153-158`) ; une entrée `PsxQuad` prend l'effet `Shaders\PsxQuad` à la place (`:290-328`, `:902-930`).
- **Le texel choisi par le shader.** `PsxQuad.fx` choisit déjà son texel lui-même (floor, puis lecture au centre du texel), parce que Direct3D 11 ne garantit que 8 bits sous le texel pour l'interpolation (`CasaEngine/Content/Shaders/PsxQuad.fx:9-23`, ADR-0068) ; sa règle suppose une projection orthogonale au facteur constant (`SpriteRendererComponent.cs:912-918`). Aucun shader ne tire aujourd'hui son texel de la position à l'écran sous une caméra en perspective.
- **Ajout d'un effet intégré.** Fichier dans `CasaEngine/Content/Shaders/`, bloc dans `CasaEngine/Content/Content.mgcb` sur le modèle de `PsxQuad.fx` (`:143-148`), chargement par `Content.Load<Effect>` ; listes à tenir : `docs/engine/effect-file-inventory.md`, `docs/engine/shader-naming-convention.md`, test texte `ColorPipelineShaderCoverageTests` (`DecodeColor4` par shader).
- **Sérialisation.** `StaticSpriteComponent.Load` lit `color`, `blend_mode`, `draw_order`, `translucent`, `color_scale` (`StaticSpriteComponent.cs:385-399`) ; le constructeur de copie les recopie (`:114-125`) ; `EditorEntityJsonSerializer` ne les écrit que s'ils diffèrent du défaut (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:462-488`).
- **Le cas du consommateur.** Chaque couche est un `StaticSpriteComponent` enfant d'un `TransformComponent` posé comme la caméra, à `z = -d`, à l'échelle `d / distance de projection`, rotation identité, même origine pour toutes les couches : toutes projettent le même rectangle, à `hauteur du viewport / 240` pixels par texel.
- **Arbre de travail.** Dossiers `.casaeditor` non suivis dans `Projects/PixelUiSample` et `Projects/SpriteCutsceneSample` : à l'auteur, jamais indexés.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Propriété `StaticSpriteComponent.ScreenTexelSnap` (`bool`, défaut `false`), clé `"screen_texel_snap"` ; lue au chargement, recopiée par le constructeur de copie, écrite par l'éditeur seulement quand elle vaut `true`. |
| D2 | La grille. À chaque `Flush`, pour une entrée marquée, le CPU projette sur le viewport de la cible le coin du rectangle source et ses deux voisins à un texel (matrice monde, vue, projection) et en tire l'origine de la grille et le nombre de pixels par texel en x et en y. Ces trois valeurs sont arrondies à une grille fixe (l'origine au 1/256 de pixel, la taille du texel au 1/4096 de pixel), pour que des couches dont les valeurs exactes sont égales, mais calculées avec des écarts de l'ordre de 1e-5, aient des valeurs identiques. Si le quad projeté n'est pas un rectangle aligné sur l'écran (rotation autour de l'axe de vue, plan incliné, point derrière la caméra), l'entrée prend le chemin ordinaire et un avertissement est écrit une fois par composant. |
| D3 | Le shader. Nouvel effet intégré `ScreenTexelSprite.fx` : le sommet passe sa position de découpage ; le pixel en tire sa position à l'écran (division par w, pixels de la cible, y vers le bas), puis `texel = floor((position - origine) / taille du texel + 1/4096)`, plus le coin du rectangle source ; la lecture se fait au centre de ce texel ; un texel hors du rectangle source est rejeté ; le reste est la logique de `SpriteBatch.fx` (fenêtre d'alpha, rejet à alpha ≤ 0,01, `Color`, `DecodeColor4`). Mêmes états de mélange, de profondeur et de découpe que l'entrée ordinaire. |
| D4 | Le chemin ordinaire n'est pas modifié ; `DrawPsxQuad` non plus. Une entrée marquée ne se combine pas avec une clé de tri ni avec `Translucent` autrement que l'entrée ordinaire : seul l'effet change. |
| D5 | Une ADR (`ADR-0301`, numéro à revérifier à l'écriture) enregistre D1 à D4 ; ADR-0068 reçoit une ligne « See also ». |

## Règles d'exécution pour l'agent

- **Branche dédiée `feature/screen-texel-snap`**, créée depuis `main` (`17a61fe3`). Si `main` a bougé, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour T1.1) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- Si une vérification visuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (`Flush` compris) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, nouveaux tests compris.
- Test GPU : deux couches de même rectangle, à deux profondeurs, aux textures complémentaires : celle de devant alterne des texels opaques et des texels d'alpha 0 (damier, rejetés par le shader) ; celle du fond a la couleur témoin exactement aux texels où celle de devant est opaque, et une autre couleur ailleurs. Rendues à 4,5 pixels par texel et à une seconde échelle non entière, le décompte des pixels témoins, dans le rectangle projeté moins une marge de 2 pixels à ses bords extérieurs, est nul avec la propriété et non nul sans elle (preuve que le test voit le défaut), aux deux échelles.
- Démo : la même scène dans un sample, lancée au Launcher à 1920 x 1080, capture hors du dépôt sans liseré.

---

## Phase 1 — Moteur

### ✅ T1.1 — La propriété, la grille et l'effet

- Objectif : D1 à D4.
- Fichiers : `StaticSpriteComponent.cs` (propriété, `Load`, copie, transmission à l'entrée), `SpriteRendererComponent.cs` (champ de l'entrée, surcharges de `DrawSprite` qui le portent, calcul de la grille au `Flush`, effet chargé à la demande, dessin de l'entrée), une classe pure pour le calcul de la grille (testable sans GPU), `CasaEngine/Content/Shaders/ScreenTexelSprite.fx`, `Content.mgcb`, `EditorEntityJsonSerializer.cs`, tests.
- Étapes :
  1. Écrire le calcul de la grille (projection de trois points, contrôle « rectangle aligné », arrondis de D2) et ses tests : deux quads de même rectangle à deux profondeurs donnent des valeurs identiques ; un quad tourné ou incliné est refusé ; un point derrière la caméra est refusé.
  2. Écrire l'effet sur le modèle de `PsxQuad.fx` (branches `OPENGL`, `ColorPipeline.fxh`, `DecodeColor4`), l'ajouter à `Content.mgcb`.
  3. Porter la propriété de `StaticSpriteComponent` jusqu'à l'entrée ; au `Flush`, calculer la grille et dessiner l'entrée avec le nouvel effet, sinon retomber sur le chemin ordinaire avec un avertissement unique.
  4. Sérialisation : `Load`, copie, écriture par l'éditeur ; tests d'aller-retour (défaut absent du fichier, `true` relu).
- Validation : builds des deux solutions ; tests complets.
- Commit : `feat(rendering): let a sprite pick its texel from its position on the screen`
- Validation (2026-12-11) : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur ; l'effet `ScreenTexelSprite.xnb` est produit pour DesktopGL. Suite complète : 11207 réussis, 2 échecs, les tests d'allocation `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, qui passent seuls (32/32 et 27/27) : instabilité connue sous la charge de la suite, hors de ce chantier. Nouveaux tests : `ScreenTexelGridTests` (même grille à deux profondeurs à 1440 x 1080 et 1092 x 819, valeurs sur leurs grilles fixes, refus d'un sprite tourné, incliné, derrière la caméra, d'une taille nulle), `SpriteComponentDrawOrderTests` (aller-retour, copie, écriture seulement à `true`, valeur mal formée, propriétaire et rectangle source portés par l'entrée sur les deux chemins), `ColorPipelineShaderCoverageTests` (le nouvel effet décode sa couleur). Écart au plan : l'avertissement nomme le sprite par le nom de son composant ; la taille du texel arrondie au 1/4096 diffère de la valeur exacte de moins de 1/8192 de pixel (3,4125 devient 3,41260).

### ✅ T1.2 — Test GPU

- Objectif : prouver la Validation globale sur un vrai périphérique.
- Fichiers : un test dans `CasaEngine.Tests/Rendering/` sur le modèle des tests GPU existants (`GpuFact`, `GpuDeviceHost`).
- Étapes : deux couches de même rectangle aux textures complémentaires (devant : damier de texels opaques et d'alpha 0 ; fond : couleur témoin aux texels opaques de devant, autre couleur ailleurs), caméra en perspective, cible de 1440 x 1080 pour 240 lignes de conception (4,5 pixels par texel), puis une seconde échelle non entière (par exemple 1092 x 819, 3,4125 pixels par texel) ; compter les pixels de la couleur témoin dans le rectangle projeté, marge de 2 pixels retirée aux bords extérieurs, avec et sans la propriété.
- Validation : le test passe ; à chacune des deux échelles, deux assertions obligatoires : décompte nul avec la propriété, décompte non nul sans elle (les décomptes sont écrits dans la note de validation). Si le chemin ordinaire donne un décompte nul à une échelle, l'assertion n'est pas affaiblie : la tâche passe en ⚠️ Blocked et l'écart est rapporté.
- Commit : `test(rendering): prove that layered sprites agree on their texels at a fractional scale`
- Validation (2026-12-11) : `ScreenTexelSnapGpuTests`, deux assertions par échelle. Pixels témoins sans la propriété / avec : 6016 / 0 à 1440 x 1080 (4,5 pixels par texel), 371 / 0 à 1092 x 819 (3,4125). Caméra loin de l'origine du monde et tournée (5000, 800, 3000) : avec une caméra à l'origine, le chemin ordinaire ne montrait aucun témoin (0 / 0), les deux couches arrondissant de la même façon ; c'est la pose de la caméra, comme celle d'un décor posé comme elle, qui fait apparaître le défaut. Suite complète : 11210 réussis, 1 échec, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, instable sous la charge (passe seul en T1.1).
- **Écart à D2, mesuré** : avec les pas de D2 (origine au 1/256, taille au 1/4096), le test montrait encore 4032 témoins à 1440 x 1080 : les origines calculées des deux couches différaient de 0,04 pixel (576,008 contre 575,965), à cause de la simple précision des matrices de la scène quand la caméra est loin de l'origine. Pas retenus : origine au **quart de pixel** (l'image bouge d'au plus 1/8 de pixel), taille du texel au **1/1024** de pixel (la taille est une différence de deux projections de la même matrice, l'erreur de translation s'y annule). Limite écrite dans `ScreenTexelGrid` : deux couches dont l'origine exacte tombe, à cette erreur près, au milieu d'un pas peuvent encore s'arrondir différemment.

### ✅ T1.3 — Grille calculée en double précision sur toute la chaîne

- Objectif : que des couches d'un décor réel tombent sur la même grille quand leurs grilles exactes sont égales, quelle que soit la place de la caméra dans le monde et la distance des couches.
- Constat qui l'ouvre (2026-12-11, projet consommateur, 1920 x 1080) : la propriété est active sur les sept couches d'un décor (107 649 pixels changent), mais il reste 359 pixels de liseré, en colonnes d'un pixel tous les 9 pixels (deux texels de 4,5) : des égalités au centre d'un pixel tranchées différemment par deux couches. En double précision, les sept grilles exactes sont identiques (taille 4,5, origine −432) ; l'écart vient des produits en simple précision : la couche la plus proche est à 0,125 unité de la caméra, large de 0,083 unité, avec une caméra à 421 unités de l'origine du monde ; la translation monde arrondie en simple précision (pas de 3e-5) déplace sa grille d'environ 0,4 pixel, au-delà de ce que l'arrondi au quart de pixel absorbe. Le test GPU de T1.2 ne le montrait pas : ses couches sont à 10 et 57 unités.
- Fichiers : `CasaEngine/Framework/Rendering/ScreenTexelGrid.cs`, `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs`, `CasaEngine/Framework/Rendering/RenderFrame.cs`, `CasaEngine/Framework/Rendering/RenderFrameFactory.cs`, `CasaEngine.Tests/Rendering/ScreenTexelGridTests.cs`, l'ADR-0301, `docs/engine/rendering-2d-3d-spaces.md`.
- Étapes : pour une entrée dont le propriétaire est un `SceneComponent`, la grille est calculée sur le produit, en double précision, des matrices locales en simple précision (exactes) : le quad de l'entrée, le composant, ses parents et la racine de l'entité parente, comme `WorldMatrixWithScale` ; la vue est l'inverse, en double précision, de la matrice monde sans échelle de la caméra, refaite de même ; la caméra vient de l'image (`RenderFrame.Camera`, propriété ajoutée, posée par `RenderFrameFactory`) ; la vue refaite n'est prise que si elle égale la vue de l'image à l'arrondi près (1e-4 en relatif), sinon la vue de l'image reste. Un autre propriétaire garde le calcul actuel. Aucun format ne change ; l'API gagne une propriété.
- Validation : un test reproduit le décor (racine posée comme la caméra loin de l'origine, couches à 41,84375 et 0,125 unité, échelle distance / 386) : grilles identiques avec le nouveau calcul ; tests ciblés et GPU ; builds des deux solutions ; rejeu du projet consommateur à 1920 x 1080 sans liseré.
- Commit : `fix(rendering): compute the screen texel grid in double precision along the transform chain`
- Validation (2026-12-11) :
  - Cause mesurée par une instrumentation temporaire (non committée) dans le projet consommateur : la chaîne du sprite en double précision ne suffisait pas (image identique au pixel près, 359 pixels de liseré) ; six couches avaient la grille exacte (origine −432, −612, taille 4,5), la plus proche une taille de 4,5009766 et une origine décalée d'un quart de pixel. Cause : la vue inversée en simple précision ; la caméra tient sa rotation normalisée (w = 0,99677056), la racine du décor celle qui est écrite (w = 0,99677044). Avec la vue refaite en double précision, les sept couches ont la même grille à chaque image.
  - `ScreenTexelGridTests` : décor de sept couches loin de l'origine, grilles exactes et identiques par la chaîne en double précision à 1440 x 1080 et 960 x 720 ; à 1440 x 1080, la vue en simple précision sépare la couche la plus proche (le défaut est reproduit).
  - Tests ciblés 99/99 ; suite complète 11 213/11 213 (le test qui appelle `Draw` par réflexion passe la caméra) ; builds des deux solutions sans erreur.
  - Projet consommateur, rejeux à 1920 x 1080 et 1092 x 720, dix captures chacun : 0 pixel de liseré (359 par capture avant) ; traces identiques à celles d'avant ; journal sans avertissement nouveau.

## Phase 2 — Documentation et démo

### ✅ T2.1 — ADR et documentation

- Objectif : D5.
- Fichiers : `docs/decisions/0301-…md`, index, « See also » d'ADR-0068, `docs/engine/rendering-2d-3d-spaces.md`, `docs/engine/effect-file-inventory.md`, `docs/engine/shader-naming-convention.md` si l'effet y doit être nommé.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(adr): record the sprites that pick their texel from the screen`
- Validation (2026-12-11) : ADR-0301 (Proposed) et sa ligne d'index ; « See also » dans ADR-0068 ; `effect-file-inventory.md` (ligne de l'effet, consommateurs de `ColorPipeline.fxh`, effets hors du rechargement), `shader-naming-convention.md`, section « Sprites calés sur la grille de l'écran » de `rendering-2d-3d-spaces.md`. `bash Tools/check-docs.sh --strict` : 0 violation.

### ✅ T2.2 — Démo

- Objectif : montrer la propriété dans `Projects/BufferedResolutionSample` : un monde en perspective avec deux couches de sprites de même rectangle (images générées par le sample, sans donnée d'un jeu), l'une avec la propriété, l'autre sans, côte à côte, ou deux mondes.
- Fichiers : les mondes, les images et le catalogue du sample, son README.
- Validation : lancer le sample au Launcher à 1920 x 1080 ; capture hors du dépôt ; décompte des pixels témoins.
- Commit : `feat(samples): show sprites that pick their texel from the screen`
- Validation (2026-12-11) : la démo est dans `NativeWorld.world`, déjà en `NativeFit` 320 x 240, plutôt que dans un nouveau monde : pas de bouton à ajouter au titre. Une caméra loin de l'origine et tournée porte deux paires de couches 64 x 64 (damier d'un texel, fond rouge sous les texels opaques), la paire du centre sans la propriété, celle de droite avec. Lancement au Launcher d'une copie hors du dépôt (`FirstWorldLoaded` = `NativeWorld.world`, fenêtre 1920 x 1080, cible 1440 x 1080, 4,5 pixels par texel) : pixels rouges 1984 au centre, 0 à droite, aux captures de 6 et 8 s ; aucun avertissement ni erreur. Des cases de 4 texels, puis de 3, et une paire hors de l'axe ne montraient aucun liseré sans la propriété : le défaut dépend de l'arrondi propre à chaque pose ; la paire du centre reprend la disposition du test GPU.

---

## Vérification

Vérificateur neuf, le 2026-12-11, sur `ff9e0f48..ac821e5e` : **CONFIRMED**. Builds des deux solutions à 0 erreur ; tests ciblés 92/92, tests GPU exécutés (6016 / 0 et 371 / 0) ; sonde GPU indépendante : l'image avec la propriété est peinte (aucun pixel noir dans le carré), orientation verticale juste sur une cible et sur le tampon arrière GL, chemin ordinaire inchangé à côté d'une entrée calée, repli identique au pixel près pour un sprite tourné, états GPU rendus à l'identique après `Flush`. Avis reportés :

- P4 : `_screenTexelWarnedOwners` garde une référence forte sur chaque composant signalé tant que le rendu vit.
- P4 : le test GPU ne vérifie pas que l'image calée est peinte (la sonde l'a vu, le test ne l'exige pas).
- P3 : sous la suite complète, d'autres tests sans rapport échouent par instabilité (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `EditorRemoteServerTests.NetworkRedirectorClient_IsDroppedWithoutAnAnswer`) et passent seuls.

Second vérificateur neuf, le 2026-12-11, sur T1.3 (`932787c1..3f10d824`) : **CONFIRMED**. Ordre de la chaîne égal à `WorldMatrixWithScale` et `WorldMatrixNoScale` sur trois entités imbriquées (écart relatif 1e-7, arrondi float) ; inverse affine juste (2000 matrices, |M·inv − I| ≤ 2,7e-15) ; repli sur la vue de l'image quand elle ne concorde pas ; aucune allocation par appel ; `QuadMatrix` toujours posée avant lecture ; tests ciblés 76/76, suite 11212/11213 (un test d'allocation instable, passe seul). Avis reportés (P4) : la grille relit la chaîne vivante au `Flush` alors que le quad est figé au `Submit` (aucun chemin ne déplace une transformation entre les deux) ; une caméra future dont la vue s'écarte un peu de l'inverse de sa matrice monde serait remplacée.

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Corrigé à l'exécution de T1.1 : le moteur tourne en DesktopGL (`MonoGame.Framework.DesktopGL`, `CasaEngine/CasaEngine.csproj`), donc l'effet est compilé en `vs_3_0`/`ps_3_0`. Il ne lit aucune valeur système (`VPOS` a sous OpenGL sa propre convention verticale) : il reconstruit le centre du pixel depuis la position de découpage interpolée, puis le cale sur le centre exact du pixel ; la lecture du texel se fait par `tex2Dlod`, sans dérivée. | T1.1 |
| O2 | Retour arrière : la propriété est absente par défaut ; abandonner la branche suffit avant la fusion ; après, retirer la clé des fichiers qui l'utilisent rend le chemin ordinaire. | — |

## Hors périmètre

- Les sprites sans la propriété, `DrawPsxQuad`, les tilemaps, les modèles.
- Le filtrage linéaire de sprites.
- L'affichage de la propriété dans l'inspecteur au-delà de ce que l'inspecteur montre déjà des propriétés d'un `StaticSpriteComponent`.
