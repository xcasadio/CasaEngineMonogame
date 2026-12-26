# Plan agent IA — Résolution de rendu par couche : fond 2D en résolution virtuelle, 3D en résolution native

Demande d'un projet consommateur, arbitrée par l'auteur : un fond 2D pré-calculé est rendu à une résolution virtuelle basse et fixe (par exemple 320 × 224), agrandie d'un facteur entier, pixels carrés, bandes noires si besoin ; des personnages 3D sont composés par-dessus, **rendus à la résolution native de la fenêtre**, alignés sur le fond (même projection de caméra, même rectangle présenté, profondeur et ordre cohérents avec les couches de profondeur du fond). Toutes les coordonnées sont en virgule flottante.

**Plan approuvé et lancé par l'auteur le 2026-12-22.** Les décisions de l'auteur sont dans « Décisions verrouillées » (D1 → D5) ; O1, O3, O5, O8 et O9 ont été proposés par l'agent dans l'ADR-0333 (D6 → D10), **acceptée par l'auteur le 2026-12-22** (« ADR-0333 OK »).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- Une vue tamponnée à facteur entier peut rendre ses couches 2D (fond de vue, sprites, quads libres) dans une cible de la taille virtuelle, et ses passes 3D (maillages statiques et à squelette, particules, lignes 3D, halos) directement à la résolution native, dans le même rectangle présenté, avec la même projection.
- Un maillage 3D derrière une couche 2D opaque de premier plan est caché par elle ; devant une couche de fond, il la couvre ; comme aujourd'hui dans la cible unique.
- Une forme du `.world` (à trancher, O1) active ce mode ; l'éditeur la relit et la réécrit ; une ADR l'enregistre ; des tests GPU et une démo le couvrent.

Le chantier ne livre ni facteur non entier, ni pipeline de couleur HDR dans ce mode, ni masque de rendu par caméra (voir « Hors périmètre »).

## État vérifié du dépôt (2026-12-22)

Lu sur `main` à `fa582a23f`, dans le worktree `chantier/per-layer-render-resolution`, en lecture seule.

**Modes et lecture du `.world`.**
- `VirtualResolutionMode` : `IntegerFit`, `BufferedIntegerFit`, `BufferedFit`, `NativeFit` ; `IsBuffered()` vrai pour les trois derniers (`CasaEngine/Framework/Configuration/Project/VirtualResolutionSettings.cs:4-41`). `VirtualResolutionSettings` porte `Width`, `Height`, `Mode`, `ScaleUI` (`:47-60`).
- `WorldVirtualResolutionReader.Read` lit `width`, `height` (entiers > 0) et `mode`, ou `{ "mode": "Window" }` seul ; toute autre forme échoue au chargement en nommant le monde et la clé (`CasaEngine/Framework/Scene/World/WorldVirtualResolutionReader.cs:22-78`).
- L'éditeur réécrit le bloc : `{ "mode": "Window" }` seul, sinon `width`, `height`, `mode` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:81-85`).

**Création de la vue et cible.**
- Un mode tamponné crée une `RenderTargetSurface` (profondeur `Depth24` par défaut, `CasaEngine/Framework/Rendering/RenderTargetSurface.cs:52`) de la taille virtuelle, ou de la taille présentée pour `NativeFit`, et un `VirtualResolutionPresenter` qui la possède (`CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs:82-105`).
- La caméra d'une vue tamponnée prend la taille de la cible, et un `Camera2dComponent` un zoom de 1 (`CasaEngine/Framework/Application/VirtualResolutionRuntime.cs:45-57`). Au redimensionnement, seul le rectangle présenté est recalculé, et la cible suit seulement en `NativeFit` (`VirtualResolutionRuntime.cs:94-104`, `VirtualResolutionPresenter.cs:69-76`).
- Rectangle présenté : facteur entier `k = max(1, min(⌊Wf / Wv⌋, ⌊Hf / Hv⌋))` pour `BufferedIntegerFit`, facteur libre arrondi à l'inférieur pour `BufferedFit` et `NativeFit`, centré, décalages arrondis à l'inférieur (`CasaEngine/Framework/Rendering/VirtualResolutionLayout.cs:122-154`).
- `IntegerFit` (non tamponné) dessine déjà directement dans le tampon arrière au rectangle `k·Wv × k·Hv` (`VirtualResolutionLayout.cs:58-105`) : les maillages 3D y sont donc déjà rendus en pixels natifs, mais les sprites aussi, et la portée `Window` de la passe plein écran ne s'y applique pas (elle exige un `VirtualResolutionPresenter`, `CasaEngine/Framework/Rendering/RenderPipeline.cs:431-434`).

**Présentation.**
- `VirtualResolutionPresenter.Present` vide tout le tampon arrière en noir et dessine la cible dans `PresentedRect` en `PointClamp` (`BufferedIntegerFit`, `NativeFit`) ou `LinearClamp` (`BufferedFit`), puis restaure viewport, blend, depth, rasterizer et sampler (`VirtualResolutionPresenter.cs:101-136`).
- `WindowToVirtual` : `(fenêtre - origine) · taille de la cible / taille présentée` ; c'est la conversion unique du gestionnaire de vues, du routeur d'entrée et de l'hôte d'UI (`VirtualResolutionPresenter.cs:85-98`).

**Rendu d'une vue : tout dans une seule cible, une seule profondeur.**
- L'ordre des renderers est fixé dans `CasaEngineGame` : `ViewBackgroundRendererComponent`, `MeshRendererComponent`, `SkinnedMeshRendererComponent`, `SpriteRendererComponent`, `ParticleRendererComponent`, `Line3dRendererComponent`, `LensFlareRendererComponent`, `Renderer2DComponent` (`CasaEngine/Framework/Application/CasaEngineGame.cs:491-502`).
- Pour chaque vue, `RenderPipeline.Render` applique l'échelle de résolution de la vue (`RenderPipeline.cs:396`), lie la cible de la surface (`:492`), la vide, construit **un seul** `RenderFrame` sur `view.Surface.ViewportRect` (`:571`) et appelle `pipeline.RenderView` (`:591`), puis le présentateur (`:686`).
- `DefaultViewPipeline` appelle `World.Draw` une fois, puis vide tous les renderers dans l'ordre fourni, avec une file transparente commune aux maillages statiques et à squelette, puis compose l'UI dans la même cible (`CasaEngine/Framework/Rendering/DefaultViewPipeline.cs:27-168`). `RenderView.Pipeline` permet déjà un pipeline par vue (`CasaEngine/Framework/Rendering/RenderView.cs:139-140`).
- Le fond de vue est dessiné sans test ni écriture de profondeur, en premier (`CasaEngine/Framework/Rendering/ViewBackgroundRendererComponent.cs:7-18`).
- Les sprites sont dessinés **après** les maillages, en `LessEqual` avec écriture de profondeur (`CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:171-182, 283`) ; les entrées translucides (ADR-0170) testent sans écrire, les entrées `IgnoresDepth` (ADR-0034) ne testent pas (`:326-331`) ; tri par clé, puis translucides après, puis z, ordre de dessin, soumission (`:637-668`). C'est donc la profondeur commune qui règle, pixel par pixel, l'occultation entre couches 2D et maillages.
- Les couches de fond d'un décor pré-calculé sont des `StaticSpriteComponent` à différentes profondeurs devant une caméra perspective, mises à l'échelle pour couvrir le même rectangle ; `screen_texel_snap` (ADR-0301, `Proposed`) leur fait choisir le même texel à toute taille de fenêtre (`docs/decisions/0301-a-sprite-may-pick-its-texel-from-its-position-on-the-screen.md`).

**Projection.**
- `RenderFrameFactory.From` prend `ViewMatrix` et `ProjectionMatrix` de la caméra, calculées sur le viewport de la caméra, pas sur le rectangle passé (`CasaEngine/Framework/Rendering/RenderFrameFactory.cs:15-37`).
- La projection perspective ne dépend que du champ, du **rapport** largeur/hauteur du viewport, des plans et du décalage/échelle d'image (`CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:121-153`). Déduction : avec un facteur entier, `k·Wv / k·Hv = Wv / Hv` exactement, donc la même matrice sert aux deux résolutions, et un point projeté au pixel virtuel `p` tombe au pixel natif `k·p` (transformation de viewport linéaire). Avec un facteur libre (`BufferedFit`), l'arrondi des dimensions change légèrement le rapport : pas d'égalité exacte. Une caméra 2D ou orthographique a une projection en pixels qui dépend de la taille : elle n'est pas couverte par cette déduction.

**Profondeur lisible.**
- Aucun effet `.fx` du dépôt n'écrit la profondeur depuis le pixel shader (recherche `: DEPTH`, `DEPTH0`, `SV_Depth` : aucun résultat). On ne sait donc pas encore si la chaîne de shaders du moteur (DesktopGL, `vs_3_0` / `ps_3_0`, ADR-0301) le permet : à mesurer (T0.1).
- Une profondeur en couleur flottante existe déjà pour les maillages : `SceneDepthPrepass`, cible `Single` / `HalfSingle` / `HalfVector4` + `Depth24`, valeur = w de clip (`CasaEngine/Framework/Rendering/PostProcess/SceneDepthPrepass.cs:15-25`, `RenderPipeline.cs:836-880`).

**Statut des ADR liées.** ADR-0300 (`Window`, `NativeFit`) est `Proposed` alors que son code est fusionné dans `main` ; ADR-0301 aussi. Les accepter est une décision de l'auteur (O10).

**Arbre de travail.** Worktree neuf, propre (`git status --short` vide).

## Comment d'autres moteurs le font (connaissances générales, non vérifiées dans ce dépôt)

Ces descriptions viennent de connaissances générales sur ces moteurs, pas d'une lecture de leur code ni d'une documentation citée ici ; elles ne servent qu'à situer les options.

- **Unity.** Plusieurs caméras empilées (pile de caméras URP : une caméra de base et des caméras « overlay »), chacune filtrée par un masque de couches (`cullingMask`). Une caméra peut rendre dans une `RenderTexture` basse résolution (point sampling) affichée en plein écran, une autre rend la 3D à la résolution de l'écran. Le composant Pixel Perfect Camera (2D) aligne la caméra sur une grille de pixels de référence et peut agrandir un rendu basse résolution d'un facteur entier ; il est fait pour la 2D orthographique. Le partage de la profondeur entre caméras de résolutions différentes n'est pas automatique : il se règle par l'ordre de dessin, des couches distinctes, ou un shader qui lit une texture de profondeur.
- **Unreal.** La « screen percentage » règle la résolution de rendu de la scène, et l'interface (UMG) reste à la résolution native. Un rendu basse résolution d'une partie de la scène passe en général par un `SceneCapture2D` vers une render target, composée ensuite par un matériau (post-process ou widget). La composition avec profondeur demande de passer la profondeur dans la texture et un matériau qui la compare.
- **Godot.** Le mode d'étirement `viewport` rend toute la scène à la taille de base puis l'agrandit (tout est basse résolution) ; le mode `canvas_items` rend à la résolution de la fenêtre avec les éléments 2D mis à l'échelle ; l'option d'échelle entière garde des pixels carrés. Pour mélanger, on place une partie dans un `SubViewport` de petite taille, affiché par un `SubViewportContainer` (avec `stretch`) ou une `ViewportTexture` en filtrage « nearest », et l'autre partie dans le viewport principal. Deux viewports ont chacun leur propre profondeur ; l'occultation croisée n'est pas fournie.

Point commun : séparer les résolutions est simple pour la couleur ; la **cohérence de profondeur entre les deux** est toujours à la charge du projet. C'est le cœur de ce plan.

## Options de conception

Vocabulaire : « passe 2D » = `ViewBackgroundRendererComponent` et `SpriteRendererComponent` (sprites, quads libres) ; « passe 3D » = maillages statiques et à squelette, particules, lignes 3D, halos. Le classement exact des renderers est O3.

### Option A — Vue à deux résolutions (recommandée)

Une seule vue, un seul `World.Draw`, deux cibles :

1. **Passe 2D basse résolution** : cible de la taille virtuelle (`Wv × Hv`, `Depth24`), vidée, renderers 2D vidés avec un `RenderFrame` sur le viewport virtuel. Le résultat en couleur est identique à celui d'aujourd'hui pour la passe 2D seule.
2. **Composition** : une cible native de la taille présentée (`k·Wv × k·Hv`, comme `NativeFit`) reçoit la couleur 2D agrandie de `k`, en `PointClamp`, sans test de profondeur.
3. **Profondeur des couches 2D en natif** (au choix, O6, après la mesure T0.1) :
   - **A1 — re-rastérisation** : la file des sprites est re-dessinée dans la cible native, en profondeur seule (`ColorWriteChannels.None`), avec le même rejet d'alpha et, pour les couches `screen_texel_snap`, le même choix de texel. Aucune écriture de profondeur en shader. Limite : un bord de quad non aligné sur la grille virtuelle peut couper la profondeur jusqu'à `k - 1` pixels natifs à côté du bord visible en couleur.
   - **A2 — agrandissement de la profondeur** : la passe 2D écrit aussi sa profondeur dans une cible flottante virtuelle (modèle `SceneDepthPrepass`) ; une passe plein rectangle l'agrandit au plus proche et l'écrit dans le tampon de profondeur natif depuis le pixel shader. Bords de profondeur exactement sur ceux de la couleur. Exige qu'un `ps_3_0` puisse écrire `DEPTH` sur la plateforme du moteur : inconnu, mesuré en T0.1.
4. **Passe 3D native** : renderers 3D vidés avec un `RenderFrame` sur le viewport natif. Même matrice de projection perspective (facteur entier, voir l'état vérifié), coordonnées flottantes inchangées. Un maillage derrière une couche 2D opaque échoue au test de profondeur ; devant, il passe. C'est le même résultat qu'aujourd'hui pour les entrées 2D opaques et à découpe.
5. **Entrées 2D qui se mélangent au-dessus de la 3D** (translucides ADR-0170, `IgnoresDepth` ADR-0034) : la composition ci-dessus les place sous la 3D, ce qui est faux pour une couche translucide de premier plan. Choix O4.
6. **UI, passe plein écran, présentation** : l'image native est copiée 1:1 comme en `NativeFit` ; UI et passe plein écran selon O5 et O8.

Avantages : répond à la demande telle qu'énoncée (la 2D est réellement rastérisée en basse résolution, y compris quads libres et sous-pixels flottants) ; le code d'aujourd'hui reste le chemin par défaut. Coût : une cible virtuelle en plus, une copie agrandie, une passe de profondeur (A1 : un second dessin des sprites ; A2 : une cible flottante et une passe plein rectangle) par image.

### Option B — Cible native unique, 2D tenue sur la grille virtuelle

Une seule cible native de la taille présentée à facteur entier (nouveau mode, nom à choisir, par exemple `NativeIntegerFit` : le rectangle de `BufferedIntegerFit`, la cible et la copie 1:1 de `NativeFit`), tout dessiné dedans comme aujourd'hui ; les couches de fond restent nettes par l'échantillonnage au point et `screen_texel_snap` (ADR-0301), et ordre et profondeur ne changent pas.

Avantages : très petit changement (un cas de `ComputePresentation`, `TargetWidth`/`TargetHeight`, lecture et éditeur), profondeur et translucides exacts sans rien ajouter. Limite : la 2D n'est **pas** rastérisée en basse résolution ; une couche déplacée d'une fraction de pixel virtuel, tournée, agrandie, ou un quad libre, se dessine à la finesse native. Elle ne remplit donc la demande que si les couches du fond restent alignées sur la grille virtuelle. Décision de l'auteur (O2) ; elle peut aussi servir de première étape à A, dont elle fournit la cible native.

### Option C — Deux vues empilées (modèle « pile de caméras »)

Une vue basse résolution pour la 2D, une vue native sans vidage de couleur pour la 3D, sur le même monde et la même caméra. Le moteur n'a pas de masque de couches de rendu par vue ou caméra (aucun trouvé hors navigation) : il faudrait l'ajouter, et la profondeur 2D reste à transmettre à la seconde vue comme en A. Deux vues sur un même monde doublent `World.Draw`. Non recommandée.

### Recommandation

Option A, avec la variante de profondeur décidée après la mesure T0.1 : A2 si l'écriture de `DEPTH` fonctionne (bords exacts), A1 sinon. Pour les translucides au-dessus de la 3D (O4), proposition par défaut : les dessiner dans la passe native après la 3D, au point et avec `screen_texel_snap` quand il est demandé ; c'est le seul choix exact pour le mélange, au prix de leur rastérisation native. Facteur entier seulement, caméra perspective seulement dans une première version (O7).

## Décisions verrouillées

Réponses de l'auteur du 2026-12-22.

- **D1 (O2). Option A** : une seule vue à deux résolutions. Les couches 2D sont rendues dans la cible virtuelle, agrandies au point d'un facteur entier dans une cible native, leur profondeur y est reportée, puis les passes 3D sont rendues à la résolution native avec la même projection.
- **D2 (O6). Méthode de report de la profondeur** (A1 ou A2) choisie par l'agent après la mesure T0.1, selon les critères de ce plan (A2 si l'écriture de `DEPTH` depuis le pixel shader est respectée, A1 sinon), et enregistrée dans l'ADR de T0.2.
- **D3 (O7). Première version** : caméra perspective et facteur entier seulement.
- **D4 (O4). Entrées 2D translucides et `IgnoresDepth`** qui doivent apparaître au-dessus de la 3D : dessinées à la résolution native, après la 3D.
- **D5 (O10). ADR-0300 et ADR-0301 passent en `Accepted`** (leur code est fusionné), dans un commit dédié `docs(adr): accept ADR-0300 and ADR-0301`.
- **O1, O3, O5, O8, O9** : proposés par l'agent dans l'ADR-0333 (D6 → D10), acceptés par l'auteur le 2026-12-22 : D6 mode `LayeredIntegerFit` dans un `.world` seulement ; D7 partage fixe par type de renderer, `Renderer2DComponent` en natif ; D8 UI, entrée et caméra comme `NativeFit` ; D9 passe plein écran sur l'image native, pipeline `Legacy` seulement, demande `LinearHdr` à l'exécution ignorée avec un avertissement par vue ; D10 `LayeredWorld.world` dans `Projects/BufferedResolutionSample`.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/per-layer-render-resolution`**, créée depuis `main` (`fa582a23f`). Si `main` a bougé à l'approbation, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour T3.1) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- Si une vérification visuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Dépôt public** : aucun nom de jeu ni de projet consommateur dans le code, les docs, l'ADR, la démo ou les commits.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (les deux passes, la composition, la profondeur) ; restaurer tout état GPU modifié (cibles, viewport, blend, depth, rasterizer, sampler) ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, nouveaux tests GPU compris.
- `python -I Tools/check_docs.py --strict` : sans erreur.
- Démo `Projects/BufferedResolutionSample`, nouveau monde : les couches de fond montrent des pixels virtuels de `k × k` pixels natifs ; le maillage a des bords fins (pixels natifs) ; il passe derrière la couche de premier plan, coupé sur ses bords, et devant la couche de fond ; redimensionner la fenêtre change `k` et garde l'alignement.

---

## Phase 0 — Mesure et décision

### ✅ T0.1 — Mesurer l'écriture de la profondeur depuis un pixel shader

- Objectif : savoir si la variante A2 est possible sur la plateforme du moteur (O6).
- Fichiers : `CasaEngine.Tests/Rendering/PixelDepthOutputGpuTests.cs` (nouveau), un effet de test compilé par la chaîne existante des tests GPU (emplacement à reprendre des tests GPU existants, par exemple `SceneDepthPrepassGpuTests.cs`).
- Étapes :
  1. Lire comment les tests GPU existants compilent et chargent un effet.
  2. Écrire un effet `ps_3_0` qui sort une couleur et une profondeur constante connue (`DEPTH`).
  3. Dessiner un quad plein écran avec cet effet dans une cible `Depth24`, puis un second quad à une profondeur de part et d'autre de la valeur ; relire la couleur.
- Validation : le test conclut, par les pixels relus, que la profondeur écrite est respectée ou ignorée. Le résultat est noté sous la tâche, sans supposition. Si l'effet ne compile pas, le noter : A2 est alors écartée.
- Commit : `test(rendering): measure pixel shader depth output`
- Note (2026-12-22) : `PixelDepthOutputGpuTests`, deux tests, effet compilé par `ShaderCompiler` pour DesktopGL (`ps_3_0`, sortie `DEPTH0`), cible `Color` + `Depth24` de 64 × 8, quad à la profondeur de fenêtre 0,9, sonde de 64 bandes à `colonne / 64` en `LessEqual`. Mesuré sur AMD Radeon RX 9060 XT, profil HiDef : quad témoin sans sortie de profondeur, 58 colonnes de sonde visibles sur chaque ligne (profondeur 0,9) ; quad qui écrit la constante 0,3, 20 colonnes (profondeur 0,3) ; quad qui écrit une profondeur lue au point dans une texture `Single` (0,27 à gauche, 0,73 à droite), 0 pixel différent de la prédiction sur la ligne relue (`G×18 R×14 | G×15 R×17`). **La profondeur écrite par le pixel shader est respectée, y compris lue dans une texture flottante : A2 est possible.** Une seule carte et un seul pilote mesurés. `dotnet test --filter PixelDepthOutputGpuTests` : 2 réussis.

### ✅ T0.2 — ADR de la résolution par couche

- Objectif : enregistrer les décisions de l'auteur (option, forme du `.world`, profondeur, translucides, UI, passe plein écran).
- Fichiers : `docs/decisions/<numéro libre>-*.md` (numéro revérifié à l'écriture), `docs/decisions/README.md` ; ligne « See also » dans ADR-0087 et ADR-0300.
- Étapes : recopier D1 → Dn de ce plan ; citer T0.1.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record the per-layer render resolution`
- Note (2026-12-22) : ADR-0333 (`Proposed`), index, « See also » dans ADR-0087 et ADR-0300. D1 → D5 recopiés ; D2 = variante A2, choisie sur T0.1. D6 → D10 proposés par l'agent pour O1, O3, O5, O8 et O9, **à relire par l'auteur avant T1.1** : D6 nouveau mode `LayeredIntegerFit`, `.world` seulement ; D7 partage fixe par type de renderer, `Renderer2DComponent` en natif ; D8 UI, entrée et caméra comme `NativeFit` ; D9 passe plein écran sur l'image native, pipeline de couleur `Legacy` seulement (HDR, SSAO, FXAA refusés au chargement) ; D10 `LayeredWorld.world` dans `Projects/BufferedResolutionSample`, `box.staticModel` recopié. `bash Tools/check-docs.sh --strict` : 0 violation.

---

## Phase 1 — Lecture et vue

### ✅ T1.1 — Lire la forme du `.world`

- Objectif : la forme choisie en O1 est lue, validée et exposée (`VirtualResolutionSettings` et `World`).
- Fichiers : `CasaEngine/Framework/Scene/World/WorldVirtualResolutionReader.cs`, `CasaEngine/Framework/Configuration/Project/VirtualResolutionSettings.cs`, `CasaEngine.Tests/Scene/WorldVirtualResolutionTests.cs`, selon O2 `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs` et `CasaEngine.Tests/Configuration/ProjectSettingsVirtualResolutionTests.cs`.
- Étapes :
  1. Lire la nouvelle clé ou le nouveau mode ; refuser au chargement, en nommant le monde et la clé, une valeur mal typée et une combinaison non prise en charge (facteur non entier, `Window`).
  2. Un monde sans la clé reste lu comme avant.
- Validation : tests de lecture (forme valide, chaque refus, forme absente) ; `dotnet test`.
- Commit : `feat(rendering): read the per-layer render resolution of a world`
- Note (2026-12-22) : `VirtualResolutionMode.LayeredIntegerFit` (dernière valeur de l'enum, `IsBuffered()` vrai) ; le lecteur du `.world` l'accepte et le cite dans son message d'erreur ; le réglage du projet le refuse en disant qu'il vaut dans un `.world` seulement (D6) ; un monde de ce mode dont `environment.color_pipeline` demande `LinearHdr`, la SSAO ou la FXAA échoue au chargement en nommant le monde et la clé (`WorldVirtualResolutionReader.ThrowIfUnsupportedEnvironment`, appelé à la fin de `World.Load`, D9). Les autres modes et un monde sans bloc sont lus comme avant. Le refus d'une caméra non perspective (D3) est fait au cadrage de la caméra, en T1.2. Tests : aller-retour du mode, trois refus d'environnement, monde `Legacy` accepté et `NativeFit` HDR inchangé, refus du projet, `IsBuffered`. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test --filter VirtualResolution|BufferedView` : 170 réussis ; suite complète : 12 432 réussis, 0 échec.

### ✅ T1.2 — Cibles de la vue et redimensionnement

- Objectif : la vue d'un monde en ce mode possède une cible virtuelle (passe 2D) et une cible native de la taille présentée à facteur entier (passe 3D et image finale), suivies au redimensionnement ; la caméra est cadrée sur la cible native.
- Fichiers : `CasaEngine/Framework/Rendering/VirtualResolutionPresenter.cs`, `CasaEngine/Framework/Rendering/VirtualResolutionLayout.cs`, `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs`, `CasaEngine/Framework/Application/VirtualResolutionRuntime.cs`, `CasaEngine.Tests/Rendering/VirtualResolutionLayoutTests.cs`, `CasaEngine.Tests/Application/BufferedViewRuntimeTests.cs`.
- Étapes :
  1. Rectangle présenté au facteur entier (règle de `BufferedIntegerFit`), cible native de cette taille, créée et redimensionnée comme en `NativeFit` (`VirtualResolutionPresenter.cs:69-76`).
  2. Cible virtuelle de taille fixe, possédée et libérée par le présentateur.
  3. `TargetWidth`/`TargetHeight`, `WindowToVirtual` et le cadrage de la caméra selon O5.
- Validation : tests sans GPU des tailles et rectangles à plusieurs tailles de fenêtre (facteurs 1, 2, 4, fenêtre plus petite que la taille virtuelle) ; `dotnet test`.
- Commit : `feat(rendering): give a per-layer view a virtual and a native target`
- Note (2026-12-22) : `ComputePresentation` donne au mode le rectangle de `BufferedIntegerFit` ; le présentateur a une cible native de la taille présentée, recréée au redimensionnement comme en `NativeFit`, `TargetWidth`/`TargetHeight` natifs, `WindowToVirtual` en pixels natifs, `LayeredScale` = k, échantillonnage au point ; il possède et libère `LayeredViewTargets` (nouveau, `CasaEngine/Framework/Rendering/LayeredViewTargets.cs` : couleur `Color` et profondeur `Single`, chacune avec son `Depth24`, taille virtuelle fixe), passé par une nouvelle surcharge du constructeur (l'ancienne reste). `FrameBufferedCamera` refuse une caméra qui n'est pas une `PerspectiveCameraComponent` en nommant le monde (D3) ; la vue par défaut le vérifie avant de créer ses cibles. Tests sans GPU : rectangles aux facteurs 1, 2, 4 et fenêtre trop petite, redimensionnement, cadrage de la caméra, refus ; tests GPU : cibles créées, redimensionnées et libérées, refus sans vue créée. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test` : 12 446 réussis, 1 échec `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (mesure d'allocation, hors sujet), réussi relancé seul (30/30).

---

## Phase 2 — Rendu

### ✅ T2.1 — Passe 2D virtuelle, composition, passe 3D native

- Objectif : étapes 1, 2 et 4 de l'option A, couleur seulement.
- Fichiers : `CasaEngine/Framework/Rendering/RenderPipeline.cs` et un pipeline de vue dédié (nouveau fichier dans `CasaEngine/Framework/Rendering/`, branché par `RenderView.Pipeline` ou par la création de la vue ; choix à justifier par la lecture du code), selon O3 la marque des renderers 2D.
- Étapes :
  1. Vérifier dans le code qu'aucun composant n'utilise le viewport de `RenderFrame` pendant `World.Draw` d'une façon qui change entre les deux passes ; sinon ⚠️ Blocked.
  2. Un `World.Draw`, puis les renderers 2D dans la cible virtuelle avec un cadre virtuel, la copie agrandie dans la cible native, les renderers 3D avec un cadre natif ; file transparente des maillages inchangée.
  3. Tout état GPU modifié est restauré ; aucune allocation par image.
- Validation : build ; tests existants inchangés ; test GPU T2.4 (a), (b) et (e).
- Commit : `feat(rendering): draw the 2D layers at the virtual size and the 3D passes at native size`
- Note (2026-12-22) : étape 1 vérifiée dans le code : pendant `World.Draw`, le viewport du cadre n'est lu que par le tri `ScreenProjected` de `DepthSortable2DComponent.cs:127` (clé de tri 2D) ; `TileMapComponent` (lots statiques, `TryDrawStaticChunkBatch`) dessine directement dans la cible liée pendant `World.Draw` ; les halos lisent le viewport à leur vidage. `World.Draw` est donc appelé une seule fois, cible virtuelle liée et cadre virtuel : clés de tri 2D et dessins directs en pixels virtuels, comme en `BufferedIntegerFit` ; aucun blocage. Nouveau `CasaEngine/Framework/Rendering/LayeredViewPipeline.cs` (une instance par vue, branchée par `ViewDefinition.Pipeline` à la création de la vue par défaut : la création connaît le mode, et `RenderView.Pipeline` est le point d'extension existant) : cible virtuelle liée et vidée, `World.Draw` et renderers 2D (`ViewBackgroundRendererComponent`, `SpriteRendererComponent`) avec le cadre virtuel, puis cible native, copie au point par un quad plein (nouvel effet `CasaEngine/Content/Shaders/LayeredComposite.fx`, technique `Colour`, ajouté à `Content.mgcb`), puis les autres renderers par `DefaultViewPipeline.FlushRenderers` (file transparente inchangée) avec le cadre natif, puis l'UI. Liste native mise en cache (aucune allocation par image), états GPU de la composition restaurés. Sans cibles ou sans effet : pipeline par défaut, signalé une fois. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test` : 12 449 réussis, 1 échec `WalkMeshStep_DoesNotAllocate` (le même, hors sujet) ; tests GPU (a), (b), (e) du futur `PerLayerResolutionGpuTests` écrits et réussis localement (blocs 3 × 3 uniformes pour une couche décalée de 0,37 pixel virtuel ; 63 blocs mixtes au bord d'un triangle incliné ; sprite et carré de maillage au même point : centres (61,5 ; 25,5) tous deux, attendu (61,5 ; 25,5)) ; ils sont committés avec T2.4.

### ✅ T2.2 — Profondeur des couches 2D dans la cible native

- Objectif : étape 3 de l'option A, variante A1 ou A2 décidée en O6.
- Fichiers : selon la variante, `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` (dessin en profondeur seule de sa file, A1) ou un effet et une cible flottante virtuelle (A2, modèle `SceneDepthPrepass`).
- Étapes : écrire la profondeur 2D avant la passe 3D ; garder le rejet d'alpha et le choix de texel de `screen_texel_snap`.
- Validation : test GPU T2.4 (c) et (d).
- Commit : `feat(rendering): carry the depth of the 2D layers into the native pass`
- Note (2026-12-22) : variante A2 (D2). Technique `Depth` ajoutée à `SpriteBatch.fx`, `PsxQuad.fx` et `ScreenTexelSprite.fx` (mêmes texels gardés que la technique de couleur : fenêtre d'alpha, rejet ≤ 0,01, choix de texel des quads libres et du `screen_texel_snap` ; sortie = z / w de clip, interpolés avec la perspective et divisés par pixel) ; les techniques existantes ne changent pas. `SpriteRendererComponent` : `EntryPass` (`All`, `DepthWriting`, `Blended`, interne), `FlushDepth` (mélange opaque, `LessEqual` avec écriture, file gardée), file triée et envoyée une seule fois par image (`_filledEntryCount`) ; un effet sans technique `Depth` (shader d'un projet) est signalé une fois et ses entrées ne cachent pas la 3D. `LayeredViewPipeline` : couleur des entrées qui écrivent la profondeur, puis cible `Single` vidée à 1 et `FlushDepth`, puis les entrées mélangées dans la cible couleur (gardée : `PreserveContents`), puis composition `ColourAndDepth` (`LayeredComposite.fx`, `DEPTH0` depuis la cible `Single`, test `Always` avec écriture), états restaurés. Le placement des entrées mélangées après la 3D (D4) est T2.3. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test` : 12 452 réussis, 0 échec (dont les 5 tests GPU locaux de T2.4) ; (c) 1 170 pixels du maillage cachés par la couche avant, 1 784 vus par ses trous, 0 bloc mêlant couche et maillage ; (d) 2 290 pixels de la couche arrière couverts, 0 perdu, 21 blocs mixtes au bord natif du maillage. Un premier passage a cassé `SortedDraw_PosesTheNeutralWindow_BeforeTouchingTheDevice` (le test cherche `Draw` par réflexion) : la méthode nouvelle s'appelle `DrawPass` et `Draw` garde sa signature.

### ✅ T2.3 — Entrées 2D au-dessus de la 3D, UI et passe plein écran

- Objectif : traiter les entrées translucides et `IgnoresDepth`, l'UI et la passe plein écran selon O4, O5 et O8.
- Fichiers : le pipeline de T2.1, `SpriteRendererComponent.cs` si les entrées sont réparties entre passes, `RenderPipeline.cs` (portée `Window`, `RenderPipeline.cs:431-434`).
- Étapes : selon les réponses ; aucune décision prise par l'agent.
- Validation : test GPU T2.4 (f) et (g).
- Commit : `feat(rendering): place blended 2D entries, the UI and the full-screen pass in a per-layer view`
- Note (2026-12-22) : D4 : la passe native vide tous les renderers sauf le fond de vue ; le renderer de sprites y dessine, à sa place (après les maillages et leur file transparente, avant particules, lignes et halos), ses entrées translucides et `IgnoresDepth` (`EntryPass.Blended`), puis vide sa file ; échantillonnage au point et grille du `screen_texel_snap` sur le viewport natif, sans code de plus. La cible couleur virtuelle n'est plus reliée deux fois (retour à l'usage par défaut). D8 : l'UI est composée dans la cible native après la 3D (déjà en T2.1). D9 : la passe plein écran, portée `View` (cible de la surface = cible native) et portée `Window` (présentateur `VirtualResolutionPresenter`), passe par le code existant sans changement, vérifié par lecture de `RenderPipeline.cs` (pas de test GPU dédié) ; `RenderPipeline.ResolveColorPipelineMode` ignore une demande `LinearHdr` sur une vue de ce mode (surcharge d'environnement à l'exécution) avec un avertissement par vue (`RenderView.LayeredLinearHdrWarningLogged`), les ombres ne changent pas. Tests : `ALayeredView_IgnoresALinearHdrRequest` (sans GPU) ; GPU locaux (f) 2 347 pixels de la couche translucide mélangés au-dessus du maillage, 678 au-dessus du fond, 0 autre ; (g) aucun état changé après la vue, cible native liée. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test` : 12 455 réussis, 1 échec `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (mesure d'allocation, hors sujet), réussi relancé seul.

### ✅ T2.4 — Tests GPU de la vue à deux résolutions

- Objectif : prédictions exactes, en pixels relus, sur une vue à `Wv × Hv` petit (par exemple 32 × 24) et `k = 3`.
- Fichiers : `CasaEngine.Tests/Rendering/PerLayerResolutionGpuTests.cs` (nouveau), sur le modèle de `BufferedViewGpuTests.cs` et `ScreenTexelSnapGpuTests`.
- Cas :
  - (a) une couche 2D donne des blocs uniformes de `k × k` pixels natifs alignés sur le rectangle présenté ;
  - (b) le bord d'un maillage incliné change à l'intérieur d'un bloc `k × k` (résolution native) ;
  - (c) un maillage derrière une couche opaque de premier plan est caché, coupé sur les bords de ses pixels virtuels (A2) ou dans la tolérance de A1, écrite dans le test ;
  - (d) un maillage devant une couche de fond la couvre ;
  - (e) un sommet de maillage et un repère de sprite au même point du monde tombent au même pixel natif, à 0,5 pixel près ;
  - (f) une entrée translucide de premier plan selon O4 ;
  - (g) états GPU restaurés après la vue.
- Validation : `dotnet test` ; ces tests passent ; les autres tests GPU sont inchangés.
- Commit : `test(rendering): cover the per-layer render resolution on the GPU`
- Note (2026-12-22) : `PerLayerResolutionGpuTests`, sept tests, 32 × 24 à k = 3 (cible native 96 × 72), `LayeredViewPipeline` réel avec le `SpriteRendererComponent` du banc `WorldVideoHarness` et un renderer de test qui dessine des triangles colorés à la taille native (renderer « 3D », placé avant les sprites comme dans `CasaEngineGame`). (a) couche décalée de 0,37 pixel virtuel à 1,3 pixel virtuel par texel : 0 bloc 3 × 3 non uniforme ; (b) triangle incliné : 63 blocs mixtes ; (c) A2 : 0 pixel de la couche avant perdu, 0 bloc mêlant couche et maillage (tolérance nulle), le maillage vu par les texels transparents ; (d) 0 pixel du maillage perdu devant la couche arrière, 21 blocs mixtes au bord natif ; (e) sprite et maillage au centre d'un pixel virtuel : (61,5 ; 25,5) tous deux, attendu (61,5 ; 25,5) ; (f) couche translucide mélangée au-dessus du maillage (2 347 pixels à ± 2 près) ; (g) blend, profondeur, rasterizer, samplers 0 et 1, viewport et cible native rendus à l'identique. Mesuré sur la carte de T0.1. `dotnet test --filter Rendering` : 2 018 réussis, 0 échec ; suite complète de T2.3 : 12 455 réussis, ces tests compris.

---

## Phase 3 — Éditeur

### ✅ T3.1 — Relire et réécrire la forme dans l'éditeur

- Objectif : l'éditeur réécrit la forme choisie à l'identique ; un monde sans elle reste inchangé.
- Fichiers : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` (`:81-85`), son test.
- Validation : test d'aller-retour ; `dotnet build CasaEngine.Editor.MonoGame.sln`.
- Commit : `feat(editor): write the per-layer render resolution of a world`
- Note (2026-12-22) : l'éditeur écrit déjà tout mode par son nom avec la taille (`EditorEntityJsonSerializer.cs:89`, `Mode.ToString()`) : aucune branche nouvelle (D6), seul le commentaire nomme le mode. Test `TheEditor_WritesALayeredBlockBackAsItWasRead_AndThePlayModeKeepsIt` : le bloc `{ width 320, height 224, mode LayeredIntegerFit }` relu puis réécrit est identique (`JToken.DeepEquals`), et l'instantané du mode Play le garde ; un monde sans bloc reste sans clé (test existant `AWorldWithoutTheBlock_WritesNoKey_AndLoadsNull`). `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur ; `dotnet test` : 12 456 réussis, 1 échec `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (mesure d'allocation, déjà vue avant tout code de rendu de ce chantier, hors sujet).

---

## Phase 4 — Documentation et démo

### ✅ T4.1 — Documentation moteur

- Objectif : décrire le mode, ses limites et son coût.
- Fichiers : `docs/engine/rendering-2d-3d-spaces.md` (bloc d'en-tête mis à jour), `docs/engine/static-sprite-component.md` si `screen_texel_snap` y change de rôle.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(engine): describe the per-layer render resolution`
- Note (2026-12-22) : `docs/engine/rendering-2d-3d-spaces.md` : ligne `LayeredIntegerFit` dans le tableau des modes et section « Couches 2D à la taille virtuelle, 3D à la taille native (ADR-0333) » (forme du `.world`, les cinq étapes, refus, coût, limites, exemple) ; en-tête `Verified against` et `Code` mis à jour. `docs/engine/static-sprite-component.md` : une ligne sur les sprites translucides dans ce mode (`screen_texel_snap` n'y est pas décrit et ne change pas de rôle : grille sur le viewport virtuel pour les entrées qui écrivent la profondeur, natif pour les autres, déjà dit dans la section du mode). `bash Tools/check-docs.sh --strict --only` sur les deux fichiers : 0 violation.

### ✅ T4.2 — Monde de démonstration

- Objectif : une démo minimale visible.
- Fichiers : `Projects/BufferedResolutionSample/` : un nouveau monde (nom en anglais, par exemple `LayeredWorld.world`), un bouton de l'écran de titre, `README.md` ; un modèle déjà présent dans un autre sample, recopié (par exemple `Projects/PerspectiveCameraSample/Models/box.staticModel`, à confirmer en O9).
- Étapes : une caméra perspective, une couche de fond et une couche de premier plan à motif de damier (images faites pour la démo), un maillage qui tourne entre les deux.
- Validation : `dotnet run --project CasaEngine.Launcher -- Projects/BufferedResolutionSample/BufferedResolutionSample.json` ; observer ce que décrit « Validation globale ».
- Commit : `feat(samples): show the per-layer render resolution`
- Note (2026-12-22) : `LayeredWorld.world` (320×240, `LayeredIntegerFit`) : caméra perspective (45°, à 289,7056 du plan Z = 0), couche de fond 320×240 (damier bleu, anneau jaune) à Z = 0, couche de premier plan 320×240 à Z = 100 (transparente sauf un bord et une barre oblique en damier vert), échelle telle que chaque couche couvre le cadre à un texel par pixel virtuel ; boîte de 60 unités à Z = 50 entre les deux. Aucun composant de rotation n'existe sans DLL de gameplay : la boîte tourne par la cinématique de démarrage du monde (`Cutscenes/turn.cutscene`, `Repeat` de quatre `FaceEntity` de 1,5 s vers quatre repères `TransformComponent` est, sud, ouest, nord). `box.staticModel`, `box.material`, `box.texture` et `box.png` recopiés tels quels de `Projects/PerspectiveCameraSample` (le modèle seul ne suffit pas : il nomme son matériau). Bouton `LAYERED 320 X 240` sur l'écran de titre, `README.md` mis à jour. `CutsceneSaveTests` : recensement des fichiers `.cutscene` du dépôt passé de 21 à 22 ; nouveau `LayeredWorldSampleDataTests` (mode et caméra, couverture du cadre par chaque couche, boîte entre les couches pendant sa rotation, cibles de la cinématique, fichiers du catalogue). `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test` : 12 464 réussis, 1 échec `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (mesure d'allocation déjà vue, réussit seul). Démo lancée (`CasaEngine.Launcher`, clic sur le bouton) : fenêtre 960×540 et 1000×700 → k = 2, 960×720 → k = 3, 1280×960 → k = 4 ; couches en blocs k×k avec marches d'escalier, arêtes de la boîte fines, boîte devant le fond et derrière la barre, coupée sur ses marches ; même monde en `BufferedIntegerFit` (modification temporaire, non commitée) : arêtes de la boîte en marches. Captures hors dépôt, sous `%TEMP%\per-layer-captures\`.

### ✅ T4.3 — Recette de l'auteur

- Objectif : vérification visuelle par l'auteur, fenêtre redimensionnée à la main.
- Validation : retour de l'auteur, noté ici.
- Commit : `docs(tasks): record the review of the per-layer render resolution`
- Note (2026-12-22) : recette acceptée par l'auteur le 2026-12-22, sur les captures ci-dessous ; fusion locale dans `main` demandée, sans push. Captures de l'agent pour la recette, hors dépôt, dans `%TEMP%\per-layer-captures\` : `layered-*` (mode du chantier) et `buffered-comparison-*` (même monde en `BufferedIntegerFit`), à des tailles de fenêtre non entière (1000×700) et entières (960×720, 1280×960).

---

## Points ouverts

Réponses de l'auteur du 2026-12-22 : O2, O4, O6, O7 et O10 sont tranchés (D1 → D5) ; O1, O3, O5, O8 et O9 sont tranchés par l'acceptation de l'ADR-0333 (D6 → D10).

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | **Forme du `.world`.** (a) une clé en plus dans le bloc existant, valable seulement avec `BufferedIntegerFit`, par exemple `"virtual_resolution": { "width": 320, "height": 224, "mode": "BufferedIntegerFit", "scene_3d": "Native" }` (valeurs `Virtual` par défaut, `Native`) ; (b) un nouveau mode, par exemple `"mode": "LayeredIntegerFit"` ; (c) un autre nom. Le nom de la clé ou du mode est à choisir par l'auteur. | T1.1, T3.1, T0.2 |
| O2 | **Option retenue** : A (recommandée), B seule, ou B d'abord puis A. Et : la forme est-elle aussi acceptée dans le réglage du projet, ou seulement dans un `.world` (comme `Window`, ADR-0300) ? | toutes |
| O3 | **Classement des renderers.** Proposition : passe 2D = `ViewBackgroundRendererComponent`, `SpriteRendererComponent` ; passe 3D = maillages, particules, lignes 3D, halos. Où classer `Renderer2DComponent` (après les halos, `IPostTonemapRenderer`) ? Le classement est-il fixe, ou déclaré par chaque renderer (propriété d'interface, changement d'API additive) ? | T2.1 |
| O4 | **Entrées 2D qui se mélangent au-dessus de la 3D** (translucides ADR-0170, `IgnoresDepth` ADR-0034) : (a) dessinées dans la passe native après la 3D, au point (rastérisation native) — proposition ; (b) une seconde cible virtuelle pour elles, testée contre une profondeur 3D réduite à la taille virtuelle, puis composée en mélange (bords des personnages en pixels virtuels sous ces couches) ; (c) refusées en ce mode, avec un avertissement. | T2.3 |
| O5 | **UI et entrée.** Les écrans (`ScaleUI`, design à la taille virtuelle) sont-ils composés dans la cible virtuelle (UI en basse résolution, mais alors sous la 3D) ou dans la cible native après la 3D, au facteur `k` comme en `NativeFit` (ADR-0300, conséquences) ? `WindowToVirtual` rend-il des pixels virtuels ou des pixels de la cible native ? | T1.2, T2.3 |
| O6 | **Profondeur des couches 2D** : A1 (re-rastérisation native, sans écriture de profondeur en shader) ou A2 (profondeur virtuelle agrandie, bords exacts, si T0.1 la permet). Tolérance acceptée pour A1 sur un bord de quad non aligné. | T0.1, T2.2 |
| O7 | **Caméras couvertes** : perspective seulement dans une première version (la projection est la même aux deux tailles à facteur entier) ? Une caméra 2D ou orthographique dans ce mode est-elle refusée au chargement, ou faut-il deux projections ? Le facteur libre (`BufferedFit`) est-il exclu (rapport largeur/hauteur pas exactement égal après arrondi) ? | T1.1, T2.1 |
| O8 | **Passe plein écran et pipeline de couleur.** La passe plein écran (ADR-0288, ADR-0294) s'applique-t-elle à l'image native finale ? Le pipeline de couleur HDR (ADR-0106), les ombres, la SSAO et la FXAA : seulement dans la passe 3D, ou refusés dans ce mode pour une première version ? | T2.3 |
| O9 | **Démo** : nouveau monde dans `Projects/BufferedResolutionSample` (proposition) ou nouveau sample ; modèle à recopier (`box.staticModel` d'un autre sample). | T4.2 |
| O10 | **ADR-0300 est `Proposed`** alors que son code (`Window`, `NativeFit`) est fusionné dans `main`, comme ADR-0301 (`screen_texel_snap`). Ce plan s'appuie sur les deux : l'auteur les accepte-t-il (passage en `Accepted`) avant ou avec ce chantier ? | T0.2 |

Résolution :

- O1 → proposé dans l'ADR de T0.2 (agent), à relire par l'auteur.
- O2 → D1 (option A). La question « réglage du projet ou seulement `.world` » est proposée dans l'ADR de T0.2 avec O1.
- O3 → proposé dans l'ADR de T0.2 (agent), à relire par l'auteur.
- O4 → D4 (choix (a)).
- O5 → proposé dans l'ADR de T0.2 (agent), à relire par l'auteur.
- O6 → D2 (choix après T0.1).
- O7 → D3 (perspective et facteur entier seulement).
- O8 → proposé dans l'ADR de T0.2 (agent), à relire par l'auteur.
- O9 → proposé dans l'ADR de T0.2 (agent), à relire par l'auteur.
- O10 → D5 (ADR-0300 et ADR-0301 acceptées).
- **Relecture de l'ADR-0333 : résolue le 2026-12-22.** L'auteur accepte l'ADR telle qu'écrite (« ADR-0333 OK ») : D6 → D10 deviennent des décisions, le nom de mode `LayeredIntegerFit` est accepté, et une demande `LinearHdr` à l'exécution dans ce mode est ignorée avec un avertissement par vue (D9). O1, O3, O5, O8 et O9 sont donc tranchés.

## Hors périmètre

- Facteur non entier (`BufferedFit`, `NativeFit`) pour ce mode.
- Masque de couches de rendu par vue ou par caméra (option C).
- Changement du chemin par défaut : un monde sans la nouvelle forme est rendu exactement comme aujourd'hui.
- Édition de `virtual_resolution` dans l'inspecteur de l'éditeur, et rendu de ce mode dans la vue de l'éditeur (l'éditeur ignore déjà le bloc quand il rend, ADR-0300).
- Toute couleur de bande autre que le noir.
