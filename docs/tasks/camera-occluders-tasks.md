# Plan agent IA — Décor qui peut occulter la caméra : masqué ou estompé quand il coupe la vue

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Demande de l'auteur du 2026-12-23, transmise par le coordinateur : un élément de décor marqué « peut occulter la caméra » est masqué ou estompé quand il coupe le segment entre l'œil de la caméra et le point qu'elle regarde (ou une entité cible), pour qu'une caméra qui traverse un décor de premier plan, ou qui passe derrière lui, ne montre jamais une face coupée par le plan proche qui remplit la vue. **Plan approuvé le 2026-12-23 par le coordinateur, sur délégation de l'auteur, après la vérification indépendante CAMERA-OCCLUDER-PV (APPROVE avec réserves R1 à R6, intégrées dans cette révision) ; O1 à O9 tranchés à la recommandation du vérificateur.** Décision : **ADR-0394** (numéro donné par le coordinateur le 2026-12-23 après l'intégration d'`origin/main` ; série du moteur vérifiée, 0388 à 0393 sont pris par d'autres chantiers).

Lancement ordonné par l'auteur le 2026-12-23, mot pour mot : « lance ». **Le code attend la base** : il part de `main` du moteur une fois l'intégration d'`origin/main` fusionnée (R6) ; le coordinateur envoie le sha de cette base et le numéro de l'ADR. Rien n'est codé sur `0dbbce38d`.

Règle de l'auteur du 2026-12-23, transmise par le coordinateur : **toutes les durées sont en secondes** (réglages, délais, démo), jamais en images ni en pas.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Le cas qui motive la demande, décrit sans nom de projet (règle du demandeur) : une caméra de séquence glisse vers sa cible ; pendant ce glissement, l'œil traverse le plan du dessus d'une poutre horizontale de décor (un rectangle d'environ 0,94 × 5,35 unités, à 9 unités de haut), puis reste juste au-dessus d'elle (0,05 unité à la passe qui suit). La face est alors entre l'œil et le point visé pendant une vingtaine d'images. Avec un plan proche à 0,1 unité, elle couvre 95,6 % de l'image (image presque noire), puis 50 %, puis 29 % au centre, sur la cible. Mesures du demandeur : monter le plan proche ne suffit pas (la face va de 1 à 5 unités de profondeur ; à 1 unité de plan proche, 36 % de l'image reste couvert, à 2 unités 40 % deux images plus tard). La caméra est exacte : c'est le décor qui doit céder.

Ce chantier livre :

1. un **marqueur** `CameraOccluderComponent` (« Camera Occluder ») à poser sur une entité de décor : ses maillages statiques et à squelette peuvent céder à la caméra ;
2. un **test par vue** à chaque image : le décor marqué cède s'il coupe le segment de l'œil au point visé, ou s'il touche le volume de la caméra (l'œil dedans, ou le plan proche qui le coupe) ; boîtes d'abord, triangles ensuite pour un maillage statique ;
3. la **réponse** : masqué (phase 1), ou estompé par un tramage (*dither*) en secondes (phase 2) ; l'ombre du décor reste ;
4. le **point visé** : le focus d'un plan de caméra de cutscene, la cible gardée d'une caméra, ou une entité cible déclarée sur la caméra ;
5. le format additif, les lignes de l'éditeur, un dessin de débogage, des compteurs, les tests (dont l'allocation nulle par image), une démo à captures autonomes (une caméra qui traverse une poutre), la documentation, l'ADR, la recette de l'auteur sur captures et une vérification indépendante.

Ce qu'il ne livre pas est dans « Hors périmètre ».

## Équivalent moderne

- **Unity, Cinemachine.** [`CinemachineDeoccluder`](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.0/manual/CinemachineDeoccluder.html) (Cinemachine 3, successeur de [`CinemachineCollider`](https://docs.unity3d.com/Packages/com.unity.cinemachine@2.6/manual/CinemachineCollider.html)) teste la ligne de la caméra à sa cible *LookAt* et réagit aux obstacles ; réglages repris ici : *Transparent Layers* (« Objects on these layers will never obstruct the view of the target »), *Minimum Occlusion Time*, *Camera Radius* (rayon du lancer de sphère) et *Minimum Distance From Target* (« Ignore obstacles that are less than this distance from the target's pivot point », Collider 2.6 ; repris par le [Shot Quality Evaluator](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineShotQualityEvaluator.html)). **Mais** sa réponse est de **déplacer la caméra** (*Strategy* : *Pull Camera Forward*, *Preserve Camera Height*, *Preserve Camera Distance*). Le masquage ou l'estompage du décor, lui, est fait dans les jeux Unity par des shaders de transparence tramée (« see-through ») ; je n'ai pas trouvé de module Unity officiel qui le fasse : **inconnue** sur un tel module.
- **Unreal.** Le bras [`USpringArmComponent`](https://docs.unrealengine.com/4.27/en-US/API/Runtime/Engine/GameFramework/USpringArmComponent/) (test de collision, `ProbeSize`) **raccourcit le bras**, comme Cinemachine. Le masquage du décor entre la caméra et le pion est un motif de jeu (tracé de la caméra vers le pion, puis acteur caché ou matériau estompé), pas un module du moteur : **inconnue** sur un module officiel. L'estompage s'y fait par un masque d'opacité tramé : [`UMaterial::DitherOpacityMask`](https://docs.unrealengine.com/4.26/en-US/API/Runtime/Engine/Materials/UMaterial/DitherOpacityMask/index.html), « a form of limited translucency which supports all lighting features when combined with Temporal AA » ; le nœud *DitherTemporalAA* est cité par la communauté pour animer ce masque de 0 à 1 (pas de page officielle trouvée pour ses entrées : **réserve**).
- **Godot.** Pas de module : un `RayCast3D` ou une requête d'espace physique de la caméra vers la cible, puis `visible` ou un paramètre de matériau, en script.

**Conclusion pour CasaEngine.** Déplacer la caméra changerait le plan voulu par la séquence : le geste retenu est celui des jeux qui gardent la caméra exacte et font céder le décor marqué, avec les briques modernes : un marqueur par objet (comme un calque « peut occulter »), le segment caméra → cible avec un rayon de caméra et une distance minimale à la cible (comme Cinemachine), l'objet caché ou estompé par un tramage opaque qui garde l'éclairage et l'ombre (comme `DitherOpacityMask`). **Écarts assumés** : (1) le test porte sur la géométrie dessinée (boîtes et triangles), pas sur des collisions physiques, parce que le décor visé n'a pas toujours de collision et que c'est ce qui est vu qui doit céder ; (2) sans TAA dans le moteur (FXAA seulement, `AntiAliasingMode`), le tramage reste visible en motif fixe pendant l'estompage : c'est pourquoi la réponse par défaut est le masquage (O1).

## État vérifié du dépôt (2026-12-23)

- Base `main` local `0dbbce38d` (« Merge main 7bcd006ae into chantier/model-dissolve »). Branche `chantier/camera-occluder`, worktree `D:/development/repo/CasaEngineMonogame-camera-occluder`. Arbre propre à la création.
- **Aucun module d'occultation de caméra.** `rg -il occlu` ne trouve que l'occlusion ambiante (SSAO), la pré-passe de profondeur et l'occlusion des halos (`LensFlareComponent`), rien sur la caméra et le décor.
- **Dessin par vue.** `DefaultViewPipeline.RenderView` appelle `view.World.Draw(in frame)` pour chaque vue (`DefaultViewPipeline.cs:73`) ; `World.Draw(in frame, drawHiddenEntities)` pose `CurrentRenderFrame`, interroge l'index spatial avec le tronc de la vue, puis dessine chaque entité (`World.cs:1328-1362`). Les composants qui ont besoin de la vue lisent `Owner.World.CurrentRenderFrame` pendant leur `Draw` (`ParticleSystemComponent.cs:290`, `EffectTrailComponent.cs:120`, `TileMapComponent.cs:769`). `drawHiddenEntities` n'est vrai que pour une vue qui édite le monde (commentaire de `World.Draw`).
- **`RenderFrame`** (`RenderFrame.cs:13-45`) porte `View`, `Projection`, `ViewProjection`, `CameraPosition`, `ViewportRect` et `Camera` (la caméra d'où vient la trame, posée par `RenderFrameFactory`, sinon null). Les portées de rendu sont ouvertes avant que les trames soient construites (`CasaEngineGame.Draw`, commentaire ADR-0350) : la caméra de la trame est la caméra **présentée**.
- **Visibilité d'une entité** (ADR-0346, ADR-0256) : `Entity.IsVisible` arrête tout le dessin de l'entité et de ses enfants (`Entity.Draw`, `Entity.cs:1297-1319`), ombre et lumières comprises ; c'est un état du jeu (`SetVisible`), partagé par toutes les vues. Il ne peut pas servir ici : il est global, et le jeu l'écrit.
- **Maillage statique.** `StaticModelComponent` génère un `StaticModelSubMeshComponent` par nœud maillé (`StaticModelComponent.cs:248-295`) ; chacun appelle `StaticMeshRendererComponent.AddMesh` dans son `Draw` (`StaticModelSubMeshComponent.cs:78-103`). `StaticModelMesh` garde sur le CPU ses sommets, ses indices et ses bornes locales `Min`/`Max` (`StaticModelMesh.cs:72-83`, `UpdateBounds` `:416-433`). `StaticModelSubMeshComponent.GetBoundingBox` parcourt tous les sommets à chaque appel (`:105-124`) : à ne pas appeler par image. Pas d'opacité par instance pour un matériau éclairé : seul le dessin d'effet (`StaticModelEffectDraw`, ADR-0351 P10) en a une, sans éclairage.
- **Maillage à squelette.** `SkinnedMeshComponent.Draw` appelle `SkinnedMeshRendererComponent.AddMesh` avec ses valeurs de matériau (`SkinnedMeshComponent.cs:668-713`) ; `GetBoundingBox` donne les bornes du monde dans la pose courante (`:738-780`).
- **Passes.** Une même liste d'éléments (`RenderItem`) sert à l'ombre (`ShadowPass`, filtre `EffectiveCastShadows`, `RenderItem.cs:93-94`), à la pré-passe de profondeur (`SceneDepthPass`, qui ignore volontairement ce filtre), aux opaques, au fond (`BackgroundMeshPass`) et aux transparents. Pour les modèles à squelette, les listes du renderer servent de même la couleur, la couche la plus proche, la pré-passe de profondeur et les projeteurs d'ombre (ADR-0346, Context).
- **Point visé.** `PerspectiveCameraComponent.KeptTarget` (`PerspectiveCameraComponent.cs:501`) est posé par `SetPositionAndTarget` et, à chaque pose, par un plan de caméra de cutscene (`CameraShotRuntime.cs:429`, `camera.SetKeptTarget(focus.Value)`) ; une piste de caméra l'efface (`CameraTrackComponent.cs:594`), car elle pose une rotation, pas une cible. Une piste qui suit une entité (ADR-0347) ajoute la position de la source à la clé, sans viser cette source. Les autres caméras (`Camera2dComponent`, caméra orthographique) n'ont pas de cible gardée.
- **Précédent de fondu par vue.** `LensFlareRendererComponent` garde un état par paire (composant, vue) et l'avance dans son `Update` du temps de l'image du jeu (`gameTime.ElapsedGameTime`, `LensFlareRendererComponent.cs:181-193`, ADR-0261 et ADR-0262).
- **Composant de jeu persistant.** `[SerializedProperty("clé")]` sur une propriété publique : chargé par `ElementFactory`, écrit par `EditorSerializedPropertyWriter`, une clé absente garde son défaut (ADR-0118, `docs/engine/component-persistence.md`) ; exemple dans le moteur : `Follow2dCameraComponent` (`target_entity_name`, `dead_zone`). L'éditeur propose tout `EntityComponent` concret à constructeur sans argument, sous son `DisplayName` (`EditorWorldOperations.CreateComponentTypeLookup`, `:604-621`) ; ses propriétés sont montrées par `GenericComponentEditor` (`ComponentEditorRegistry.cs:19`).
- **Shaders qui dessinent un maillage** (`docs/engine/effect-file-inventory.md`) : `LitForward.fx`, `LitPbr.fx`, `UnlitTexture.fx`, `SceneDepth.fx`, `ShadowDepth.fx` (statiques) et `skinEffect.fx` (squelette, qui contient déjà un rejet par pixel pour la dissolution, ADR-0386). Aucun tramage n'existe (`rg -i "dither|bayer"` : rien). Un effet de projet (`.fx` du projet, ADR-0297) n'est pas un shader du moteur.
- **Démos et captures autonomes.** `CasaEngine.Demos` démarre une démo par `CASAENGINE_START_DEMO` et capture le tampon par `CASAENGINE_CAPTURE_SCREENSHOT_PATH` et `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`, puis quitte (`DemosGame.cs:777-794`, `:1189-1200`) : aucune entrée synthétique. Démo voisine : `CutsceneCameraShotDemo`.
- **Tests d'allocation** : `CasaEngine.Tests/AllocationWindow.cs`. Tests GPU de rendu : `CasaEngine.Tests/Rendering/*GpuTests.cs`.
- **Recouvrements** (relevé du 2026-12-23 sur les branches `chantier/*` locales, depuis leur base commune avec `0dbbce38d`, pour `World.cs`, `Entity.cs`, `Rendering/Draw/`, les deux renderers de maillages, `RenderStats.cs`, les deux composants de maillage et `Content/Shaders/`) : seul `chantier/effect-anchor-axes-hdr` touche un fichier de ce plan, `UnlitTexture.fx` (phase 2), avec `TexturedPrimitive.fx`. Relevé à refaire en T0.1 et au début de T2.1.

## Options

| Option | Ce que c'est | Pour | Contre |
|---|---|---|---|
| A. Monter le plan proche | Le jeu ou la caméra pousse le plan proche. | Aucun module. | Mesuré insuffisant (36 % de l'image à 1 unité, 40 % à 2 unités) ; coupe aussi les acteurs proches. |
| B. Déplacer la caméra (Cinemachine Deoccluder, bras d'Unreal) | La caméra avance vers la cible devant l'obstacle. | Moderne pour une caméra de jeu libre. | Change le plan écrit par la séquence ; la caméra doit rester exacte. |
| C. Pistes de visibilité calculées hors du moteur | `SetVisible` par plan, écrit par l'outil du jeu. | Aucun module. | Propre à un décor et à une position des acteurs ; le jeu contourne le moteur (règle moderne). |
| **D. Marqueur sur le décor, test par vue, décor masqué puis estompé** (recommandée) | Ce plan. | Le geste des jeux à caméra tierce ; caméra exacte ; générique ; réglable dans l'éditeur. | Un décor marqué peut céder alors qu'il ne gênait pas (segment loin de l'œil) : réglages de cible et de test, recette sur captures. |

## Approbation et réserves (2026-12-23)

Vérification indépendante du plan (`5936bbed6`), verdict **APPROVE avec réserves**. Réserves, approuvées telles qu'écrites et intégrées aux décisions et aux tâches ci-dessous :

| Réf | Réserve | Où |
|---|---|---|
| R1 | `KeptTarget` est en coordonnées locales de la caméra (« world coordinates only for a camera with no parent », `PerspectiveCameraComponent.cs:470-471`) : le passer dans le monde par la matrice du monde présentée du parent de la caméra avant le test ; test avec une caméra dont l'entité a un parent. | P4, T1.3 |
| R2 | `KeptTarget` peut être périmé : une écriture directe de `LocalOrientation` ne l'efface pas (`:494-500`). Le point n'est utilisé que s'il est devant l'œil, dans l'axe présenté de la caméra, à une petite tolérance angulaire écrite ; sinon « pas de point » et seul le volume compte ; test. | P4, T1.3 |
| R3 | `RenderFrame` n'a pas de compteur d'image : les états avancent une fois par `Draw` du jeu, avec son `ElapsedGameTime`, avant le rendu des vues (comme le temps passé au pipeline, `CasaEngineGame.cs:879`), puis le test se fait par vue. Deux vues d'une même caméra peuvent avoir des projections différentes : un test touché dans l'une des vues de la caméra pendant l'image compte pour toutes ; le volume reste immédiat pour chaque vue. | P8, T1.3 |
| R4 | Position du pixel pour le tramage : fixer en T2.1 le moyen, une sémantique par modèle de shader (`VPOS` en `ps_3_0`, `SV_Position` en `ps_5_0`, `Macros.fxh:10-14`) ou la position projetée passée en `TEXCOORD` puis divisée par w avec la taille de la vue ; vérifier les deux builds et le motif avec `PictureOffset`/`PictureScale` (ADR-0169) et `NativeFit`. | P11, T2.1 |
| R5 | Le `new BoundingFrustum` préexistant de `World.Draw` (`World.cs:1339`) fausse un test d'allocation qui mesure tout `World.Draw` : mesurer le système et les composants hors de cet appel, ou faire constater l'allocation préexistante par l'auteur sans la corriger ici (hors tâche). | P12, T1.3, T1.4 |
| R6 | Ordre de fusion : partir de `main` après l'intégration d'`origin/main` (8 fichiers du plan touchés par `chantier/integrate-origin-20261223`) ; T2.1 après la fusion de `chantier/effect-anchor-axes-hdr` (`UnlitTexture.fx`) ; démo en secondes seulement (ni `WaitFrames` ni `FadeScreenFrames`), pour rester valide après le format en secondes de `chantier/cutscene-seconds`. Ordre : intégration d'origine → phase 1 → `effect-anchor-axes-hdr` → phase 2. | Règles d'exécution, T2.1, T3.2 |

## Décisions (approuvées le 2026-12-23, R1 à R6 intégrées)

| Réf | Décision |
|---|---|
| P1 | **Marqueur.** Un `EntityComponent` nouveau, `CameraOccluderComponent`, `DisplayName("Camera Occluder")`, posé sur l'entité du décor. Il vaut pour les maillages **de cette entité** : les `StaticModelSubMeshComponent` générés de ses `StaticModelComponent` et ses `SkinnedMeshComponent`. Les entités enfants ne sont pas touchées (une entité par pièce de décor, chacune marquée ; comme un acteur par objet). Les sprites, particules, lumières et autres composants de l'entité ne changent pas. Désactivé (`Enabled` faux ou entité inactive), il ne fait rien. Une entité marquée qui n'a aucun maillage à elle alors que ses enfants en ont reçoit une note unique qui le dit (O7 ; aucun coût par image). Un drapeau sur `StaticModelComponent` est écarté : il ne couvrirait pas les maillages à squelette, changerait le format d'un composant existant et ne porterait pas les réglages. |
| P2 | **Réglages du marqueur**, tous `[SerializedProperty]`, absents = défaut, donc additifs (ADR-0118) : `response` (`Hide` \| `Dither`, défaut `Hide`, O1) ; `test` (`Bounds` \| `Triangles`, défaut `Triangles`, O3) ; `block_segment` (booléen, défaut vrai) ; `block_camera_volume` (booléen, défaut vrai) ; `camera_radius` (unités du monde, ≥ 0, défaut 0) ; `target_clearance` (unités du monde, ≥ 0, défaut 0,5, O4) ; `show_delay_seconds` (≥ 0, défaut 0) ; en phase 2, `fade_out_seconds` (≥ 0, défaut 0,15) et `fade_in_seconds` (≥ 0, défaut 0,3). Une valeur non finie ou négative est ramenée au défaut, avec un avertissement unique qui nomme l'entité, la clé et la valeur (pas de journal par image). |
| P3 | **Où et quand.** Le test se fait **au dessin de chaque vue**, dans `World.Draw(in frame, drawHiddenEntities)`, avant la boucle des entités, avec `frame.Camera`, `frame.CameraPosition`, `frame.View` et `frame.Projection` : la caméra présentée, celle que voit le joueur, vue par vue. Un système du monde (`CameraOccluderSystem`, dans `WorldRuntimeSystems`) tient la liste des marqueurs actifs (inscrits dans `OnEnable`, retirés dans `OnDisable`, ADR-0257). **Une vue qui édite le monde** (`drawHiddenEntities` vrai) **ne fait rien céder** : l'éditeur montre tout le décor ; la vue de jeu de l'éditeur et l'aperçu des cutscenes suivent la règle. Sans `frame.Camera`, rien ne cède. |
| P4 | **Point visé**, dans cet ordre : (1) un `CameraOcclusionTargetComponent` sur l'entité de la caméra (`target_entity_name`, `bone` facultatif, `offset`), qui donne la racine de l'entité ou l'origine de l'os dans la pose de son maillage (règle de recherche de l'os d'ADR-0317 P2, sans échec du jeu : un os ou une entité introuvable donne un avertissement unique et « pas de point ») ; (2) sinon la cible gardée `KeptTarget` d'une `PerspectiveCameraComponent` : focus d'un plan de caméra de cutscene (ADR-0355), ou dernier `SetPositionAndTarget` ; (3) sinon pas de point : seul le test du volume de la caméra s'applique. **R1** : `KeptTarget` est en coordonnées locales de la caméra ; il passe dans le monde par la matrice du monde présentée du parent de la caméra (identité sans parent). **R2** : `KeptTarget` n'est retenu que s'il est devant l'œil, dans l'axe de vue présenté, à moins d'une tolérance angulaire fixe écrite dans l'ADR (5°) ; sinon « pas de point ». Le point du composant cible est retenu dès qu'il est devant l'œil (profondeur positive) : il n'est jamais périmé, et une entité suivie est souvent cadrée hors du centre (amendement du 2026-12-23 en T1.3, décision du coordinateur dans le cadre du plan approuvé ; avant : « un point (de l'une ou l'autre source) »). Un os est lu dans la pose de logique de son maillage, placé par la transformation dessinée du maillage (comme un son de cutscene sur un os, ADR-0317) ; la racine d'une entité suit la pose dessinée. Le `offset` du composant cible permet de viser la poitrine plutôt que la racine (O4). Une **piste de caméra** (ADR-0266, ADR-0347) efface `KeptTarget` : sans composant cible, seul le volume de la caméra compte ; pour une piste qui suit une entité, l'auteur met le composant cible sur la caméra avec la même entité (O5). |
| P5 | **Le segment.** De l'œil E (`frame.CameraPosition`) au point visé T, raccourci côté cible de `target_clearance`, distance mesurée le long du segment depuis le point visé (O4) (un décor qui contient la cible ou la touche ne cède pas pour elle seule ; *Minimum Distance From Target* de Cinemachine). Si |T − E| ≤ `target_clearance`, pas de segment. |
| P6 | **Le volume de la caméra.** Une sphère de centre E et de rayon r = distance de E au plus loin des quatre coins du plan proche (calculés une fois par vue et par image depuis l'inverse de `frame.Projection`, donc justes pour une image décalée ou étirée, `PictureOffset` et `PictureScale`, ADR-0169) + `camera_radius`. Elle couvre l'œil dans le décor et le plan proche qui coupe le décor (*Camera Radius* de Cinemachine). Elle est toujours **immédiate** : un décor touché par ce volume est masqué à l'image même, sans délai ni estompage (c'est exactement l'image pleine de la face coupée que la demande veut supprimer). |
| P7 | **Le test.** Pour chaque maillage de l'entité : (a) **boîtes** — maillage statique : le segment et le centre de la sphère passent dans l'espace local du sous-maillage (inverse de sa matrice du monde dessinée, échelle non uniforme comprise), test de dalles du segment contre `Min`/`Max`, et distance de la sphère à la boîte (rayon mis à l'échelle par la plus grande échelle de la matrice, prudent) ; maillage à squelette : la boîte du monde de `GetBoundingBox` dans la pose courante. (b) **triangles** (`test: Triangles`, maillages statiques en `TriangleList` seulement, après une boîte touchée) : segment contre chaque triangle (Möller–Trumbore, deux faces) et sphère contre chaque triangle (point le plus proche) dans l'espace local. Un maillage à squelette, ou statique dans une autre topologie, reste au test des boîtes, avec une note unique au premier passage. **Une seule pièce touchée fait céder toute l'entité** (le décor cède d'un bloc, pas maillage par maillage). |
| P8 | **État par vue.** L'état (visible, en estompage, masqué ; valeur de visibilité de 0 à 1 ; dernier temps de test) est gardé par **paire (marqueur, caméra)** dans le système, dans une liste réutilisée ; la première rencontre d'une caméra crée la paire (seule allocation, hors régime), une paire non revue pendant 2 s est rendue au pool. Deux vues de la même caméra partagent l'état (même œil, même réponse). **Temps** (R3) : comme le fondu des halos (ADR-0262), le temps de l'image du jeu, non mis à l'échelle, en secondes (la réponse est une affaire de présentation : elle avance pendant un arrêt sur image du jeu ; écart voulu avec l'échelle de temps du monde, écrit dans l'ADR). Les états avancent **une fois par `Draw` du jeu**, avec son `ElapsedGameTime`, avant le rendu des vues ; ensuite chaque vue teste. **Combinaison des vues d'une même caméra** : un test touché dans l'une d'elles pendant l'image compte pour toutes ; le volume de la caméra reste immédiat pour chaque vue. |
| P9 | **Réponse `Hide`.** Masqué dès que le test touche. Il réapparaît quand le test ne touche plus depuis `show_delay_seconds` (défaut 0 : à l'image même) ; ce délai évite le clignotement d'un segment qui frôle une arête (*Minimum Occlusion Time* de Cinemachine, appliqué à la réapparition seulement : un délai avant de masquer rendrait l'image défectueuse). |
| P10 | **Masqué = l'ombre reste.** Un maillage masqué n'est dessiné ni en couleur (opaques, fond, transparents, couche la plus proche) ni dans la pré-passe de profondeur (donc absent du SSAO), mais reste dans la passe d'ombre s'il projette une ombre. Transport : un drapeau d'élément (`RenderItem` pour le statique, `SkinnedMeshInfo` pour le squelette) posé par le composant de maillage quand le marqueur de son entité est masqué pour la vue en cours ; les passes de couleur et de profondeur le sautent, `ShadowPass` et la passe d'ombre des modèles à squelette le gardent. Une ombre qui disparaîtrait avec le décor ferait voir l'astuce au sol (*cast hidden shadow* d'Unreal). L'entité n'est pas « invisible » : `IsVisible`, `OnVisibilityChanged`, ses lumières, sa physique et ses scripts ne changent pas, et `SetVisible` du jeu reste maître (une entité cachée par le jeu n'est pas testée). |
| P11 | **Réponse `Dither` (phase 2).** Estompage par **tramage** opaque : une valeur de visibilité v ∈ [0, 1] par élément, comparée dans le pixel shader à un seuil de Bayer 4 × 4 lu à la position du pixel à l'écran (`clip(v − seuil)`), position obtenue par le moyen fixé en T2.1 (R4) ; v = 1 ne coûte qu'un test sous `[branch]`, v = 0 équivaut à masqué. La couleur et la pré-passe de profondeur rejettent les mêmes pixels ; l'ombre reste entière (P10). v descend en `fade_out_seconds` et remonte en `fade_in_seconds`, linéairement (P8 pour le temps) ; le volume de la caméra met v à 0 à l'image même (P6). Shaders touchés : `LitForward.fx`, `LitPbr.fx`, `UnlitTexture.fx`, `SceneDepth.fx`, `skinEffect.fx` (couleur, couche la plus proche, profondeur). Un matériau dont le shader n'a pas le tramage (effet de projet, ADR-0297) passe en `Hide` pendant tout l'estompage, avec une note unique qui nomme l'entité et le matériau. **Transparence alpha écartée** : un matériau éclairé statique n'a pas de chemin mélangé par instance, l'objet perdrait sa profondeur et son ombre et demanderait un tri, et il se verrait plus dense là où il se recouvre (ADR-0316). |
| P12 | **Coût.** Rien n'est alloué par image en régime : liste des marqueurs et paires réutilisées, boucles `for`, aucun LINQ ni fermeture, sommets et indices lus par `IReadOnlyList` déjà gardés par le maillage, inverses de matrices calculées sur la pile. Le test des triangles n'a lieu qu'après une boîte touchée. Compteurs ajoutés à `RenderStats` de la vue : marqueurs testés, triangles testés, maillages masqués et estompés. Test d'allocation nulle du système et des composants de maillage, avec un marqueur qui cède et un autre qui ne cède pas, mesuré hors du `new BoundingFrustum` préexistant de `World.Draw` (R5) ; cette allocation préexistante est signalée à l'auteur, pas corrigée ici. |
| P13 | **Éditeur.** Les deux composants apparaissent dans la liste d'ajout et leurs réglages dans l'inspecteur générique (catégories `Camera Occlusion`, descriptions courtes, valeurs par défaut) ; enregistrement par les propriétés marquées, sans écrivain dédié. Un dessin de débogage par monde, `World.DisplayCameraOccluders` (comme `DisplaySpacePartitioning`), trace en lignes 3D le segment, la sphère et les boîtes touchées de la vue en cours ; il n'est pas sauvé. |
| P14 | **Format.** Aucun format existant ne change ; un moteur plus ancien charge un monde qui contient les nouveaux composants comme des composants non résolus, gardés tels quels (ADR-0119) : le décor ne cède pas, rien n'est perdu. |
| P15 | **Pas de nom de projet.** Ni ce plan, ni l'ADR, ni le code, ni les commits, ni la démo ne nomment un jeu ou un projet utilisateur (règle du demandeur). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/camera-occluder`**, créée depuis `main` `0dbbce38d` pour le plan seulement. **Le code part de `main` après la fusion de l'intégration d'`origin/main`** (R6) : la branche est reprise sur le sha que donne le coordinateur avant T0.1 ; aucun code n'est écrit avant. Ne jamais committer sur `main`.
- **Ordre de fusion (R6)** : intégration d'`origin/main` → phase 1 de ce chantier → `chantier/effect-anchor-axes-hdr` → phase 2. T2.1 ne commence qu'après la fusion de `effect-anchor-axes-hdr` dans `main`, et la branche est alors mise à jour depuis `main`.
- **Ordre des tâches (décision du coordinateur du 2026-12-23, selon O2)** : T3.1, puis T3.2 avec les variantes sans marqueur et `Hide` ; les captures autonomes vont au coordinateur pour la recette de la phase 1 par l'auteur ; puis T2.1 et T2.2, qui ajoute la variante `Dither` à la démo ; puis T3.3, T4.1, T4.2.
- **Durées en secondes** (règle de l'auteur du 2026-12-23) : réglages, délais, démo et cutscenes de la démo n'utilisent que des secondes (ni `WaitFrames`, ni `FadeScreenFrames`, ni compte d'images).
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** avant ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle manque, `🧪 Needs testing` avec ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de fermeture dans `World.Draw`, le test et les passes ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- **Aucune entrée synthétique** (pas de `SendInput`) : démo et éditeur sont capturés par variables d'environnement ou par la capture par handle.
- **Contrôle des noms avant chaque commit** : `git show <sha> | grep -niE '<motif de contrôle fourni avec la tâche>'` ne trouve rien (P15).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas d'avertissement nouveau dans les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux `CameraOccluder*Tests` et les tests d'allocation nulle.
- `bash Tools/check-docs.sh --strict` : 0 erreur (ou les cinq contrôles repris hors dépôt si le script est trop lent, comme dans les plans voisins, avec le compte écrit).
- Démo `CameraOccluderDemo` : la caméra traverse la poutre et passe au-dessus ; sans marqueur, l'image pleine de la face apparaît ; avec le marqueur, la poutre cède sur toute la fenêtre, son ombre reste ; la poutre voisine, non coupée, reste dessinée.
- Recette de l'auteur sur captures (T4.1) et vérification indépendante (T4.2).

---

## Phase 0 — Décision

### ✅ T0.1 — ADR et document de conception

- Objectif : enregistrer P1 à P15 (et les réponses aux points ouverts) dans `docs/decisions/0394-scenery-may-give-way-to-the-camera.md`, `Proposed`, avec les options écartées (A, B, C, transparence alpha, drapeau sur `StaticModelComponent`, `IsVisible`) ; l'inscrire dans `docs/decisions/README.md` ; créer `docs/engine/camera-occluders.md` (`Status: Design only`, format, règles, limites) et l'inscrire dans `docs/engine/README.md` (section rendu). Refaire le relevé des recouvrements avec les chantiers ouverts (fichiers de P3, P7, P10, P11) et l'écrire ici.
- Fichiers : `docs/decisions/0394-scenery-may-give-way-to-the-camera.md` (nouveau), `docs/decisions/README.md`, `docs/engine/camera-occluders.md` (nouveau), `docs/engine/README.md`, ce plan.
- Validation : `bash Tools/check-docs.sh --strict` ; contrôle des noms (P15).
- Commit : `docs(decisions): record scenery that gives way to the camera`
- Note de validation (2026-12-23) :
  - Base : `main` du moteur intégré à `origin/main`, `977287a20` (MGUI `b40f4ceb9`), fusionné dans la branche par `3362ec323` (un seul conflit, la ligne de ce plan dans `docs/tasks/README.md`, gardée avec les lignes renumérotées d'origine). Citations des ADR locales de ce plan décalées de +27 (0319 → 0346, 0320 → 0347, 0323 → 0350, 0324 → 0351, 0328 → 0355, 0359 → 0386) ; les références `fichier:ligne` de « État vérifié » valent pour `0dbbce38d`, celles de l'ADR-0394 ont été revérifiées sur `977287a20` (`World.cs:1520`, `:1528`, `PerspectiveCameraComponent.cs:470-471`, `:491`, `:494-500`, `CameraShotRuntime.cs:429`, `CameraTrackComponent.cs:594`, `LensFlareRendererComponent.cs:181-193`, `CasaEngineGame.cs:896`, `OverlayViewPipeline.cs:110`).
  - ADR-0394 écrite en `Proposed` (D1 à D14, R1 à R6 et O1 à O9 compris ; tolérance angulaire de R2 fixée à 5°) et inscrite dans `docs/decisions/README.md` ; `docs/engine/camera-occluders.md` (`Design only`) créé et inscrit dans `docs/engine/README.md`.
  - Recouvrements, relevé refait sur `977287a20` (branches `chantier/*` locales non contenues dans `main`, fichiers de P3, P7, P10, P11 et index de docs) : `chantier/effect-anchor-axes-hdr` touche `UnlitTexture.fx`, `TexturedPrimitive.fx` et `docs/decisions/README.md` ; `chantier/screen-fade-game-clock` touche `docs/decisions/README.md`. Les deux recouvrements d'index sont des lignes de tableau, triviaux ; `UnlitTexture.fx` attend T2.1 (R6).
  - `bash Tools/check-docs.sh --strict` dépasse 5 minutes sur cette machine (déjà constaté par les plans voisins) : les cinq contrôles du script ont été repris dans un script Python hors dépôt, sur tout l'arbre : 828 fichiers, 2 475 liens, **0 violation**. Le premier passage trouvait 7 liens cassés vers `MGUI/`, sous-module non initialisé dans ce worktree ; disparus après son initialisation au commit épinglé `b40f4ceb9`.
  - Contrôle des noms : voir le commit.

---

## Phase 1 — Marqueur, test et masquage

### ✅ T1.1 — Composants et format

- Objectif : `CameraOccluderComponent` (P1, P2) et `CameraOcclusionTargetComponent` (P4) : propriétés marquées, défauts, ramenés au défaut avec avertissement unique, constructeur de copie par `SerializedProperties.Copy`, inscription et retrait auprès du système du monde dans `OnEnable` et `OnDisable` (le système lui-même vient en T1.3 ; ici un point d'entrée interne vide de logique).
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CameraOccluderComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/CameraOcclusionTargetComponent.cs` (nouveaux), énumérations `CameraOccluderResponse` et `CameraOccluderTest` à côté, `CasaEngine.Tests/Scene/CameraOccluderComponentTests.cs` (nouveau).
- Étapes :
  1. Écrire les deux composants et les énumérations, avec doc XML courte.
  2. Tests : défauts ; aller-retour par `ElementFactory.LoadComponent` et `EditorEntityJsonSerializer` (clés absentes = défaut, clés écrites seulement hors défaut si le rédacteur le fait, sinon toutes : constater et écrire le comportement) ; copie ; valeurs invalides ramenées au défaut, un seul avertissement.
- Validation : build des deux solutions ; tests du lot.
- Commit : `feat(scene): add camera occluder and camera occlusion target components`
- Note de validation (2026-12-23) :
  - Base : `main` du moteur `932d703f9` (fusion de `chantier/effect-anchor-axes-hdr`) fusionné dans la branche par `40f9a8d62`, avant cette tâche, à la demande du coordinateur ; deux conflits, des lignes des index `docs/decisions/README.md` et `docs/tasks/README.md`, gardées toutes deux. Le préalable de T2.1 (R6) est donc rempli.
  - Écart à l'objectif : l'inscription auprès du système dans `OnEnable` et `OnDisable` vient avec le système en T1.3, plutôt qu'un point d'entrée vide ici.
  - Constaté : `EditorEntityJsonSerializer` écrit toutes les clés marquées, défauts compris ; une clé absente se lit au défaut, sans avertissement. Une valeur lue avant que le composant ait son entité (fichier édité à la main) est signalée une fois, quand le composant rejoint un monde.
  - `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement dans les fichiers du chantier. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 15 192 réussis sur 15 192 ; `CameraOccluderComponentTests` et `CameraOcclusionGeometryTests` : 27 sur 27.

### ✅ T1.2 — Géométrie du test

- Objectif : fonctions pures, sans allocation, de P5, P6 et P7 : rayon du volume depuis une projection, segment raccourci, segment contre boîte locale, sphère contre boîte (rayon prudent), segment contre triangle (deux faces), sphère contre triangle, boucle sur les triangles d'une `TriangleList` d'un `StaticModelMesh`.
- Fichiers : `CasaEngine/Framework/Scene/CameraOcclusion/CameraOcclusionGeometry.cs` (nouveau), `CasaEngine.Tests/Scene/CameraOcclusionGeometryTests.cs` (nouveau).
- Étapes :
  1. Écrire les fonctions (`static`, arguments `in`, résultats `bool`).
  2. Tests : cas limites (segment parallèle à une face, extrémité sur la face, segment nul, échelle non uniforme, projection décentrée) ; **cas de la demande reconstruit en nombres neutres** : un rectangle horizontal à hauteur h, l'œil qui monte de h − 0,31 à h + 0,05 à l'aplomb, la cible plus haut et à côté : le segment coupe la face à partir de la passe où l'œil passe le plan, et la sphère (plan proche 0,1) touche la face aux passes où l'œil est à moins de r ; une poutre voisine plus basse, hors du segment, ne touche pas ; test des boîtes plus large que celui des triangles sur une pièce en L. Test d'allocation nulle de la boucle des triangles.
- Validation : tests du lot.
- Commit : `feat(scene): add camera occlusion geometry tests`
- Note de validation (2026-12-23) :
  - `CameraOcclusionGeometry` : rayon du volume par l'inverse de la projection (coins du plan proche à z = 0 du clip), segment raccourci le long de lui-même, dalles contre la boîte locale, Möller–Trumbore à deux faces, point le plus proche d'un triangle, et `TestStaticMesh` qui passe le segment et le centre de la sphère dans l'espace local par l'inverse de la matrice dessinée. Le rayon de la sphère y est divisé par la plus petite échelle de la matrice (soit multiplié par la plus grande échelle de l'inverse) : le test local ne manque rien de ce que touche la sphère du monde. Triangles seulement pour une `TriangleList` dont la boîte est touchée ; sortie dès que les deux tests ont touché.
  - Cas de la demande en nombres neutres (plaque à 9, œil 0,31 dessous : rien ; 0,05 dessus : segment et volume ; 1,5 dessus : segment), poutre voisine plus basse non touchée, pièce en L (boîte touchée, triangles non ; 4 triangles testés), cas limites, échelle non uniforme, `TriangleStrip` gardé à la boîte, allocation nulle de la boucle des triangles.
  - Tests du lot : 27 sur 27 avec ceux de T1.1 ; suite complète 15 192 sur 15 192 sur le même arbre (voir T1.1) ; builds des deux solutions sans erreur.

### ✅ T1.3 — Système du monde, point visé, état par vue

- Objectif : `CameraOccluderSystem` (P3, P4, P8, P9) : liste des marqueurs, appel au début de `World.Draw(in frame, drawHiddenEntities)` (rien quand `drawHiddenEntities` ou sans caméra), résolution du point visé, test de chaque marqueur actif dont l'entité est visible pour le jeu, état par paire (marqueur, caméra), délai de réapparition, temps de l'image du jeu, état « masqué pour la vue en cours » lisible par les composants de maillage pendant ce `Draw` seulement.
- Fichiers : `CasaEngine/Framework/Scene/CameraOcclusion/CameraOccluderSystem.cs` (nouveau), `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Scene/World/World.cs`, la source du temps de l'image (à relever : `CasaEngineGame` passe `gameTime` au pipeline, `CasaEngineGame.cs:879`), `CasaEngine.Tests/Scene/CameraOccluderSystemTests.cs` (nouveau).
- Étapes :
  1. Système et branchement dans `World.Draw`.
  2. Point visé : composant cible (entité, os, décalage), sinon `KeptTarget`, sinon rien ; avertissements uniques.
  3. Tests sans GPU (trame construite à la main) : caméra dont l'entité a un parent, cible gardée passée dans le monde (R1) ; cible gardée derrière l'œil ou hors de l'axe après une rotation directe de la caméra, « pas de point » (R2) ; deux vues d'une même caméra à projections différentes, combinaison de P8, et avance du temps une seule fois par `Draw` du jeu (R3) ; œil dans la boîte, plan proche qui coupe, segment qui coupe, segment raccourci par `target_clearance`, aucun point visé (seul le volume compte), plan de caméra de cutscene qui pose le focus (le décor cède entre l'œil et le focus), piste de caméra qui efface la cible, deux caméras (une seule fait céder), vue d'édition (rien ne cède), entité cachée par le jeu (non testée), délai de réapparition, marqueur désactivé, note unique d'une entité marquée sans maillage à elle (O7) ; allocation nulle en régime, mesurée hors du `new BoundingFrustum` préexistant (R5).
- Validation : build ; tests du lot et suite des cutscenes de caméra.
- Commit : `feat(scene): evaluate camera occluders per view`
- Note de validation (2026-12-23) :
  - Amendement de P4 et d'ADR-0394 D4, décision du coordinateur du 2026-12-23 dans le cadre du plan approuvé (question posée en T1.3, option A) : la règle des 5° ne vaut que pour `KeptTarget` ; le point du composant cible est pris dès qu'il est devant l'œil. La lecture d'un os dans la pose de logique est écrite dans les limites de l'ADR.
  - `CameraOccluderSystem` dans `WorldRuntimeSystems.CameraOccluders`. `CasaEngineGame.Draw` appelle `BeginFrame` une fois par monde dessiné, juste après l'ouverture des portées de rendu, avec `ElapsedGameTime` ; `World.Draw` appelle `BeginView` en tête et `EndView` dans son `finally`. Le marqueur s'inscrit dans `OnEnable` et se retire dans `OnDisable` ; l'entité garde son marqueur actif (`Entity.CameraOccluder`, interne), un second marqueur sur la même entité est ignoré avec un avertissement. Le résultat de la vue est sur le marqueur (`CurrentViewVisibility`, `CurrentViewHit`, internes) jusqu'à `EndView`, qui le remet à 1.
  - R3 : le volume d'une vue prend le plus grand rayon de la caméra vu aux vues de l'image précédente, donc toutes les vues d'une caméra répondent pareil dès la deuxième image ; un touché de l'une des vues pendant l'image vaut pour celles qui suivent. Une paire ou une caméra non revue pendant 2 s est rendue.
  - Le point d'un os suit la règle de recherche d'ADR-0317 P2, réécrite sans chaîne d'échec pour ne rien allouer ; un échec donne un avertissement par changement d'état.
  - O7 : la note unique est un message d'information à la première passe sans maillage propre, si une entité enfant a des maillages. Un maillage qui ne peut pas être testé par ses triangles donne une note unique par marqueur.
  - `EntityComponentLifecycleApiTests` tient la liste des composants qui surchargent `OnEnable` et `OnDisable` : le marqueur y est ajouté, comme le halo d'ADR-0261.
  - Builds des deux solutions : 0 erreur, aucun avertissement dans les fichiers du chantier. `CameraOccluderSystemTests` : 31 cas, tous réussis du premier coup. Suite complète : 15 221 réussis, 2 échecs, ceux de la liste ci-dessus ; après l'ajout, `EntityComponentLifecycleApiTests` et les tests `CameraOccl*` : 71 sur 71. Allocation nulle du système en régime, mesurée hors de `World.Draw` (R5) : deux marqueurs, l'un touché, l'autre non, et deux caméras, l'une par `KeptTarget`, l'autre par le composant cible. Contrôle des docs (portage Python de `check-docs.sh`) : 831 fichiers, 2 508 liens, 0 violation.

### ✅ T1.4 — Masquage dans les passes, l'ombre gardée

- Objectif : P10 et P12 : drapeau d'élément posé par `StaticModelSubMeshComponent.Draw` et `SkinnedMeshComponent.Draw` quand le marqueur de l'entité est masqué pour la vue ; opaques, fond, transparents, couche la plus proche et pré-passe de profondeur le sautent ; les passes d'ombre le gardent ; compteurs de `RenderStats`.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/StaticModelSubMeshComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs`, `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs`, `CasaEngine/Framework/Rendering/Draw/RenderItem.cs`, `OpaqueAndTransparentPasses.cs`, `BackgroundMeshPass.cs`, `SceneDepthPass.cs`, `CasaEngine/Framework/Rendering/RenderStats.cs`, `CasaEngine.Tests/Rendering/CameraOccluderGpuTests.cs` (nouveau).
- Étapes :
  1. Transport du drapeau sans changer les surcharges publiques existantes de `AddMesh` (surcharge nouvelle ou champ interne : choisir le plus petit, l'écrire dans la note).
  2. Tests GPU : un décor masqué n'a aucun pixel de couleur ni de profondeur, son ombre au sol reste au pixel près ; deux vues, deux caméras, une seule masque ; maillage à squelette masqué ; `FadeEntity` et masquage ensemble ; allocation nulle du dessin.
- Validation : build ; tests du lot et suites de rendu existantes (`SceneDepthPrepassGpuTests`, `BackgroundMeshGpuTests`, ombres).
- Commit : `feat(rendering): hide camera occluders from colour and depth, keep their shadow`
- Note de validation (2026-12-23) :
  - Transport, le plus petit : un paramètre facultatif `cameraOcclusion` (défaut 0) ajouté à la fin des surcharges **internes** complètes de `StaticMeshRendererComponent.AddMesh` et `SkinnedMeshRendererComponent.AddMesh` ; aucune surcharge publique ne change. Il est gardé comme un taux d'occultation (0 dessiné, 1 masqué) et non comme une visibilité, pour qu'un `RenderItem` construit à zéro par un autre code reste dessiné ; la phase 2 y lira la valeur du tramage. Champ interne `RenderItem.CameraOcclusion` (et `IsCameraOccluded`), propriété `SkinnedMeshInfo.CameraOcclusion`. Les deux composants de maillage le lisent par `PrimitiveComponent.GetCameraOcclusion()` (interne), depuis le marqueur actif de leur entité.
  - Sautent un élément masqué : `OpaquePass`, `TransparentPass` et le dessin de la file transparente de la vue (`DrawTransparentItem`), `SceneDepthPass`, le regroupement par instances, la collecte du fond (statique et squelette ; un maillage de fond n'a pas d'ombre à garder, il n'est pas dessiné du tout), et pour le squelette la boucle des opaques (donc aussi ses couches mélangées et la couche la plus proche) et sa pré-passe de profondeur. `ShadowPass` et `DrawShadowCasters` ne changent pas.
  - `RenderStats` : `CameraOccludersTested`, `CameraOccluderTrianglesTested`, `CameraOccludersHidden` (ajoutés après le `World.Draw` de `DefaultViewPipeline` et de `LayeredViewPipeline`) et `CameraOccludedItems` (compté par les deux renderers).
  - `CameraOccluderGpuTests` (5 cas) : quad statique masqué, aucun pixel de couleur, carte d'ombre identique au flottant près à celle du quad dessiné ; même chose pour un maillage à squelette, opaque et à l'opacité 0,5 que pose `FadeEntity` ; pré-passe de profondeur identique à une pré-passe vide ; de bout en bout par `World.Draw` et `DefaultViewPipeline`, deux caméras, le mur cède pour celle qui vise derrière lui et reste dessiné pour l'autre, l'entité reste visible pour le jeu. Contre-épreuve : avec `IsCameraOccluded` forcé à faux, les trois tests statiques échouent, puis le test à squelette avec le drapeau du squelette forcé.
  - Allocation : le `World.Draw` alloue autant avec le mur masqué qu'avec le mur dessiné (masquer ne coûte rien). Allocations préexistantes signalées à l'auteur, non corrigées (R5) : `new BoundingFrustum` (`World.cs:1530`) et un `MeshInfo` par soumission statique (`StaticMeshRendererComponent.cs:174`).
  - Builds des deux solutions : 0 erreur, aucun avertissement nouveau. Suite complète : 15 227 réussis, 1 échec, `OpenAlCallbackDeviceLossTests` (« A game command waited 16,13 ms »), un test de temps du son, hors du chantier, réussi 3 fois sur 3 relancé seul.

---

## Phase 2 — Estompage tramé

### ✅ T2.1 — Tramage dans les shaders du moteur

- Préalable (R6) : `chantier/effect-anchor-axes-hdr` fusionné dans `main` et la branche mise à jour ; sinon ⚠️ Blocked.
- Objectif : P11, côté rendu : constante de visibilité par élément, seuil de Bayer 4 × 4 en position d'écran, `clip` sous `[branch]` dans les cinq shaders ; même rejet dans la pré-passe de profondeur ; aucun changement de l'ombre ; repli en masqué pour un shader sans tramage.
- Fichiers : `CasaEngine/Content/Shaders/{LitForward,LitPbr,UnlitTexture,SceneDepth,skinEffect}.fx`, éventuellement `Macros.fxh` (fonction partagée), `StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`, `CasaEngine/Framework/Rendering/Shaders/ShaderParameterNames.cs`, `CasaEngine.Tests/Rendering/CameraOccluderDitherGpuTests.cs` (nouveau).
- Étapes :
  1. Position du pixel (R4) : choisir et écrire le moyen (sémantique `VPOS` en `ps_3_0` et `SV_Position` en `ps_5_0`, ou position projetée en `TEXCOORD` divisée par w avec la taille de la vue) ; builds OpenGL et DirectX des shaders. Fonction de seuil partagée ; constante remise à 1 après chaque dessin (aucune fuite entre éléments).
  2. Tests GPU : à v = 1 l'image est identique au pixel à celle d'avant le chantier ; à v = 0,5 la moitié des pixels de la pièce exactement, motif stable d'une image à l'autre ; profondeur rongée comme la couleur ; ombre entière ; effet de projet en repli masqué ; compilation `ps_3_0` et `ps_5_0` vérifiée ; motif juste avec `PictureOffset`/`PictureScale` (ADR-0169) et en mode `NativeFit` (R4).
- Validation : build ; tests du lot ; suite de rendu complète.
- Commit : `feat(rendering): dither camera occluders in the engine mesh shaders`
- Note de validation (2026-12-23) :
  - R4 tranché : la position projetée en `TEXCOORD`. Chaque vertex shader passe sa position de clip finale (après la déformation de profondeur, ADR-0322) dans un varying ordinaire, `OcclusionClip` ; le pixel shader la divise par w et la multiplie par la taille de la vue, comme `ScreenTexelSprite.fx` (ADR-0301). `VPOS` a sous OpenGL sa propre convention verticale ; un varying vaut pour `ps_3_0` et `ps_5_0`. Seuil sans table : rang = 4 · b(p mod 2) + b(⌊p / 2⌋ mod 2), b(x, y) = (2x + 3y) mod 4, seuil (rang + 0,5) / 16 ; à v = 0,5, 8 pixels gardés sur 16 dans chaque bloc 4 × 4.
  - Fonction partagée dans un fichier nouveau, `CasaEngine/Content/Shaders/CameraOcclusionDither.fxh` (et non `Macros.fxh`, qui ne lit aucune constante), sur le modèle de `DepthWarp.fxh` : une seule constante, `CameraOcclusionDither` (x = occultation 1 − v, yz = taille de la vue en pixels), déclarée par chaque shader avant l'include ; 0, la valeur d'une constante jamais écrite, dessine tout. Champ `OcclusionClip` ajouté aux cinq sorties de `Structures.fxh` et posé par les deux macros de `Lighting.fxh` et par les quatre vertex shaders à tangente ; `clip` en tête des 12 pixel shaders de `LitForward.fx`, des 6 de `LitPbr.fx`, des 4 d'`UnlitTexture.fx` (les techniques d'effet d'ADR-0351 comprises : le dessin d'effet d'un décor marqué s'estompe avec lui), des 2 de `SceneDepth.fx` et des 3 de `skinEffect.fx` (couleur, PBR, profondeur). Les shaders d'ombre n'y touchent pas. `UnlitTexture.fx` ne change qu'à côté des lignes de `chantier/effect-anchor-axes-hdr`, déjà fusionné (R6) : aucun choix n'en dépend.
  - Compilation des cinq effets en `DesktopGL` (`ps_3_0`) et `Windows` (`ps_5_0`) par `dotnet mgcb` : 0 erreur. Taille OpenGL, avant puis après : `LitForward` 1 705 251 → 1 740 635 octets, `LitPbr` 2 124 387 → 2 142 919, `skinEffect` 617 821 → 625 883, `UnlitTexture` 31 553 → 44 215, `SceneDepth` 7 881 → 14 231.
  - C# : `CameraOcclusionShaderBinder` (`CanDraw`, `Begin`, `End`) écrit la constante seulement autour d'un dessin estompé, depuis le viewport du device, et la remet à 0 juste après : aucun autre dessin du même effet n'en hérite, quel que soit son auteur. Sites : `RenderPass.DrawItem` (opaques, transparents, fond), `SceneDepthPass`, et pour le squelette `DrawRiggedMesh` (opaques, couches mélangées, couche la plus proche, fond) et sa pré-passe de profondeur. Un maillage statique estompé quitte les lots par instances (`ShaderFeature.Instanced` retiré). Repli : un shader sans la constante (effet de projet, ADR-0297) ne dessine pas le maillage estompé, qui paraît masqué, avec une note unique (`CameraOccluderComponent.NoteMissingDither`, qui nomme l'entité et le matériau) ; la référence du marqueur suit la soumission (paramètre interne facultatif `cameraOccluder` des deux `AddMesh`, champ interne de `RenderItem`).
  - Tests : `CameraOccluderDitherGpuTests` (10 cas : rangs de Bayer ; statique non éclairé, `LitForward` et `LitPbr` aux occultations 0,25, 0,5, 0,75 et 15/16, motif exact au pixel, stable d'une image à l'autre, la moitié des 1 024 pixels exactement à 0,5, dessin entier juste après ; ombre statique identique ; squelette opaque et à l'opacité 0,5 de `FadeEntity`, motif exact et ombre identique ; pré-passe de profondeur rongée comme la couleur ; image décentrée et mise à l'échelle comme `PictureOffset`/`PictureScale` (ADR-0169), et viewport de `NativeFit` (ADR-0300, 30 × 21 placé dans une cible de 32 × 32) : motif fixé aux pixels de la vue ; repli d'un shader sans tramage) ; `CameraOcclusionDitherShaderCoverageTests` (20 cas sur les sources) ; `CameraOccluderSystemTests` + 1 cas (note unique). Contre-épreuves : sans écriture de la constante, 7 des 10 cas GPU échouent ; sans remise à 0, le dessin entier qui suit perd 512 pixels sur 1 024.
  - « À v = 1 l'image est identique au pixel à celle d'avant le chantier » : vérifié par le dessin entier (tous les pixels, couleur attendue) et par les suites de rendu existantes, inchangées ; la constante à 0 ne fait qu'un test sous `[branch]`.
  - Builds des deux solutions : 0 erreur. Tests de rendu, matériaux, squelette et du lot : 2 629/2 629. Suite complète (avec `SDL_JOYSTICK_RAWINPUT=0`) : 15 264 réussis, 0 échec.

### ✅ T2.2 — Temps de l'estompage

- Objectif : P8, P11 côté système : `response: Dither`, `fade_out_seconds`, `fade_in_seconds`, volume de la caméra immédiat, compteurs.
- Fichiers : `CameraOccluderComponent.cs`, `CameraOccluderSystem.cs`, `CameraOccluderSystemTests.cs`, `CameraOccluderComponentTests.cs`.
- Étapes : courbe linéaire, valeur exacte aux bornes ; tests de temps (image à image), d'une sortie puis d'un retour pendant un estompage (repart de la valeur courante), du volume qui coupe un estompage en cours, d'un temps nul (= masqué).
- Validation : build ; tests du lot ; allocation nulle ; variante `Dither` de la démo de T3.2 (ordre amendé du 2026-12-23).
- Commit : `feat(scene): fade camera occluders over time`
- Note de validation (2026-12-23) :
  - La paire (marqueur, caméra) garde une visibilité. Elle avance une fois par image du jeu, à la première vue de la caméra dans l'image, du temps écoulé depuis le dernier dessin de la paire (le temps de l'image pour une paire nouvelle) ; chaque vue de l'image repart de la valeur de la fin de l'image précédente, donc un touché d'une vue plus tardive compte pour les suivantes sans avancer le temps deux fois. `CameraOccluderSystem.StepVisibility` (interne, pure) : `Hide` donne 0 ou 1 ; `Dither` descend linéairement en `fade_out_seconds` tant que le marqueur cède et remonte en `fade_in_seconds` sinon, à partir de la valeur courante ; le volume de la caméra met 0 à l'image même ; un temps nul est immédiat ; une valeur à moins de 10⁻⁴ d'une borne est la borne (la somme des pas d'un estompage peut la manquer d'une erreur d'arrondi). `show_delay_seconds` retarde le début de la remontée, comme pour `Hide`.
  - API publique ajoutée : `CameraOccluderSystem.GetVisibility(occluder, camera)` (visibilité de la dernière vue de la caméra, 1 sans paire), lue par la démo ; compteurs `LastViewOccludersFaded` et `RenderStats.CameraOccludersFaded` (marqueurs en cours d'estompage, aller ou retour) ; `LastViewOccludersHidden` compte désormais les marqueurs à visibilité 0.
  - Tests (`CameraOccluderSystemTests`, + 10 cas) : estompage linéaire image par image jusqu'à 0 exactement ; retour depuis la valeur courante et demi-tour en cours de retour ; volume qui coupe un estompage ; temps nul ; une seule avance par image quel que soit le nombre de vues, et une image sans dessin comptée à la suivante ; bornes exactes après le temps d'estompage à 60 et 144 images par seconde ; `GetVisibility` ; allocation nulle pendant un estompage. Lot `CameraOccl*` et `Demo*` : 266/266.
  - Démo : mode `Dither` (`CASAENGINE_CAMERA_OCCLUDER_DEMO_MODE=Dither`, touche M en quatrième), tramé par triangles, temps d'estompage de 0,5 s posés par la démo ; trace : marqueurs en estompage et visibilité de la poutre haute. 16 captures dans `D:/development/r7-runs/camera-occluder-20261223/t22-dither/` (README à côté) : poutre masquée à 2,7, 3,3 et 3,6 s (0 % de magenta), à la visibilité 0,420 à 3,8 s (16,0 %, l'anneau et les jambes du personnage vus au travers du tramage) puis 0,873 à 4,0 s (22,4 %), entière dès 4,1 s, 6,5 % à 4,5 s comme en `Hide`. La descente n'est pas visible dans cette démo : la poutre haute cède d'abord au volume de la caméra, donc à l'image même (P6) ; elle est couverte par les tests.
  - Builds des deux solutions : 0 erreur. Suite complète (avec `SDL_JOYSTICK_RAWINPUT=0`, lancée avant la nouvelle règle des tests du 2026-12-23, qui réserve la suite complète à la validation finale, par groupes) : 15 274 réussis, 0 échec.

---

## Phase 3 — Éditeur, démo, documentation

### ✅ T3.1 — Éditeur et débogage

- Objectif : P13 : catégories, descriptions et défauts des réglages vus dans l'inspecteur générique ; `World.DisplayCameraOccluders` et son tracé ; enregistrement par l'éditeur vérifié.
- Fichiers : les deux composants (attributs), `World.cs`, `CasaEngine/Framework/Scene/CameraOcclusion/CameraOccluderSystem.cs` (tracé), test d'éditeur dans `CasaEngine.Tests/Editor/` (lignes présentes, sauvegarde puis chargement).
- Validation : build des deux solutions ; tests ; capture de l'inspecteur par handle (pas d'entrée synthétique).
- Commit : `feat(editor): show camera occluder settings and debug draw`
- Note de validation (2026-12-23) :
  - `World.DisplayCameraOccluders` (non sauvé) appelle `CameraOccluderSystem.DebugDraw` à la fin de `World.Draw`, sur `Line3dRendererComponent` : segment de l'œil au point visé en jaune, volume de la caméra en trois cercles cyan de 24 lignes (sans le `camera_radius` des marqueurs), boîte de chaque entité marquée touchée en rouge (volume) ou orange (segment seul). Une vue d'édition ne teste rien : le tracé montre la dernière vue de jeu. Aucune allocation : lignes du pool du renderer, état gardé dans des champs.
  - Tests : `CameraOccluderEditorTests` (4 cas : les deux composants dans la liste d'ajout, chaque réglage est une ligne de `Properties/Camera Occlusion` avec description et défaut, une écriture passe par l'historique) ; `CameraOccluderSystemTests` + 1 cas (le tracé : rien avant un test, 85 lignes, couleurs, vue d'édition, visée à côté, volume en rouge). Sauvegarde puis chargement déjà couverts en T1.1. Lot `CameraOccl*` : 68/68.
  - Capture de l'éditeur par ses options d'automatisation (`--entity box --component CameraOccluderComponent --screenshot-out`), sur une copie de `PerspectiveCameraSample` dont la boîte porte le marqueur : `D:/development/r7-runs/camera-occluder-20261223/t31-editor-inspector-camera-occluder.png` (catégorie `Camera Occlusion`, `Response` `Hide`, `Test` `Triangles`, cases cochées, rayon 0, marge 0,5).
  - Builds des deux solutions : 0 erreur. Suite complète : 15 232 réussis, 1 échec, `VideoSpriteComponentGpuTests.InitializeWithWorld_WhenTheFirstPictureCannotBeDecoded…` (compte de textures vivantes du device partagé, 603 attendu, 92 lu, pendant les autres tests GPU), hors du chantier, réussi relancé seul (dossier `Video` : 372/372).

### ✅ T3.2 — Démo à captures autonomes

- Objectif : `CameraOccluderDemo` : un décor de poutres (une poutre horizontale haute, une plus basse à côté, un sol, un personnage cible), une caméra de cutscene qui glisse de sous la poutre haute à juste au-dessus d'elle en visant le personnage, durées en secondes seulement (R6) ; variantes par variable d'environnement (`CASAENGINE_CAMERA_OCCLUDER_DEMO_MODE` : sans marqueur, `Hide` boîtes, `Hide` triangles, `Dither`) et temps figé (`CASAENGINE_CAMERA_OCCLUDER_DEMO_TIME`, pour une capture à un instant voulu) ; trace à l'écran (mode, distance de l'œil à la face, compteurs de P12) ; dessin de débogage activable. Captures par `CASAENGINE_CAPTURE_SCREENSHOT_PATH` et `_DELAY_MS`, sans entrée synthétique.
- Fichiers : `CasaEngine.Demos/Demos/CameraOccluderDemo.cs` (nouveau), catalogue des démos, `docs/engine/demos-check-notes.md`.
- Validation : démo lancée dans chaque variante ; série de captures avant, pendant et après la traversée ; sans marqueur l'image pleine de la face est vue (le défaut est reproduit), avec marqueur elle ne l'est jamais.
- Commit : `feat(demos): add camera occluder demo`
- Ordre amendé (2026-12-23) : la démo arrive avec les variantes sans marqueur, `Hide` boîtes et `Hide` triangles ; la variante `Dither` s'ajoute avec T2.2.
- Note de validation (2026-12-23) :
  - `CameraOccluderDemo` (thème Rendering, enregistrée en dernier), durées en secondes seulement : caméra de cutscene à plan proche 0,1 (posé après le plan lointain, voir O11) qui monte de y 1,8 à 4,6 entre 1 s et 5 s, à 0,15 devant la face d'une poutre haute magenta (`camera_radius` 0,1), en visant la poitrine d'un personnage par le focus d'un `CameraShot` ; un anneau entre l'œil et le personnage, une poutre basse hors du chemin ; ombres allumées par une lumière clé. Modes par `CASAENGINE_CAMERA_OCCLUDER_DEMO_MODE` (`None`, `HideBounds`, `HideTriangles`) ou la touche M, temps figé par `CASAENGINE_CAMERA_OCCLUDER_DEMO_TIME`, tracé par `CASAENGINE_CAMERA_OCCLUDER_DEMO_DEBUG=1` ou la touche B ; deux actions ajoutées à `demos-input.buttonsMapping` (`CameraOccluder.Mode`, `CameraOccluder.Debug`). Trace à l'écran : mode, temps, œil, distance à la poutre, plan proche, compteurs de la dernière vue.
  - 17 captures autonomes (trois modes à 0,5, 2,4, 2,7, 3,3 et 4,5 s, plus deux avec le tracé) dans `D:/development/r7-runs/camera-occluder-20261223/t32-demo/`, README à côté. Part de pixels magenta (la poutre vue) : sans marqueur 99,5 % à 2,7 s (la face remplit l'image, le défaut est reproduit) et 74,5 % à 3,3 s ; avec marqueur 0 % à 2,4, 2,7 et 3,3 s dans les deux modes, 6,5 % à 4,5 s comme sans marqueur (poutre revenue sous l'œil). Ombre de la poutre masquée gardée au sol ; anneau gardé par triangles, cédé par boîtes avec son ombre gardée ; tracé rouge à 2,4 s (volume), orange à 3,3 s (segment), couleurs lues au pixel.
  - Builds des deux solutions : 0 erreur. Tests `Demo*` : 157/157. Suite complète (avec `SDL_JOYSTICK_RAWINPUT=0`) : 15 232 réussis, 1 échec, `OpenAlCallbackDeviceLossTests` (« A game command waited 5,98 ms »), test de temps du son déjà vu en T1.4, réussi 3 fois sur 3 relancé seul.
  - Captures prises sous 30 000 objets USER dans la session (mesure double avant chaque lancement), règle du coordinateur après l'épuisement des objets de fenêtre du 2026-12-23.
- Recette de la phase 1 (2026-12-23) : captures de T3.1 et T3.2 transmises par le coordinateur ; réponse de l'auteur, mot pour mot : « oui à tout » (sur la question : accepter la phase 1 et passer à l'estompage tramé).

### ✅ T3.3 — Documentation

- Objectif : `docs/engine/camera-occluders.md` passe à `Implemented` (usage, clés, règles, limites, coût, démo, tests) ; ADR mise à jour (faits de l'exécution) ; liens depuis le document des cutscenes (section `CameraShot` : le focus sert de point visé) et depuis `perspective-camera-component.md` (`KeptTarget`).
- Fichiers : `docs/engine/camera-occluders.md`, l'ADR, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/engine/perspective-camera-component.md`, `docs/engine/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` ; contrôle des noms.
- Commit : `docs(engine): document camera occluders`
- Note de validation (2026-12-23) :
  - `docs/engine/camera-occluders.md` passe à `Implemented` (vérifié contre `d14abb76b`) : usage, clés, règles (point visé, volume, état par caméra, `Hide`, `Dither` et son temps, `GetVisibility`), débogage et compteurs, démo et tests, coût, limites. ADR-0394 : faits de l'exécution reportés dans D11 (avance de la visibilité, `GetVisibility`) et D12 (compteurs) ; statut inchangé, `Proposed`. Liens ajoutés depuis la section `CameraShot` du document des cutscenes (le focus est le point visé), depuis `KeptTarget` dans `perspective-camera-component.md`, et ligne de `docs/engine/README.md` mise à jour.
  - Contrôle des docs : le script Python de contrôle des liens et des en-têtes (équivalent de `Tools/check-docs.sh --strict`, qui dépasse le temps sous Git Bash sur cette machine) : 833 fichiers, 0 violation. Contrôle des noms du commit : vide.

---

## Phase 4 — Recette et vérification

### ✅ T4.1 — Recette de l'auteur sur captures

- Objectif : planche de captures de la démo (instants avant, pendant et après la traversée, pour les quatre variantes), GIF de la traversée, mesure de la part de l'image couverte par la face dans chaque variante, capture de l'inspecteur ; rangés dans `D:/development/r7-runs/camera-occluder-<date>/` avec un README.
- Validation : réponse de l'auteur, citée mot pour mot ici.
- Commit : `docs(tasks): record camera occluder recipe`
- Note de validation (2026-12-23) :
  - Matériel dans `D:/development/r7-runs/camera-occluder-20261223/t41-recipe/`, sur `871aab4e3` : `board.png` (sans marqueur, `Hide` par boîtes, `Hide` par triangles, `Dither` par triangles, aux instants 0,5, 2,4, 2,7, 3,3, 3,8 et 4,5 s), trois GIF de la traversée (19 instants de 0,5 à 5,0 s), les captures et un README ; capture de l'inspecteur de T3.1. Captures autonomes seulement, verrou de la machine pris en `CAPTURE` pour chaque lot, objets USER mesurés avant chaque lot.
  - Part de l'image couverte par la poutre (pixels magenta) : sans marqueur 99,4 % de 2,6 à 3,0 s et 74,5 % à 3,3 s ; `Hide` 0 % tant que la poutre gêne ; `Dither` 0 % jusqu'à 3,6 s, puis retour en fondu tramé : 16,0 % à 3,8 s (visibilité 0,42), 20,8 % à 4,0 s, entière vers 4,1 s ; 6,5 % à 4,5 s dans tous les modes.
  - Réponse de l'auteur (2026-12-23), transmise par le coordinateur, mot pour mot : « OK pour le fondu tramé, fusionne après vérification ».

### 🧪 T4.2 — Vérification indépendante

- Objectif : un vérificateur qui n'a pas écrit le code relit le diff contre P1 à P15, relance build, tests et démo, refait les captures, cherche les défauts (fuite de l'état d'une vue à l'autre, ombre perdue, allocation, vue d'édition, cible perdue, constante de tramage qui fuit) ; verdict écrit ici avec ses réserves.
- Validation : verdict CONFIRMED, ou réserves corrigées une par une, chacune avec son commit.
- Commit : `docs(tasks): record camera occluder verification`
- Verdict (2026-12-23) : **CONFIRMED WITH RESERVES**, par CAMERA-OCCLUDER-V, sur une copie détachée de `871aab4e3` ; rapport `C:/Users/casad/AppData/Local/Temp/orca-wave1/reports/camera-occluder-v.md`, source de ses tests et captures dans `D:/development/r7-runs/camera-occluder-verify-20261223/`.
  - Tenus : R1 à R6 ; estompage de sortie prouvé (0,9 à 0 au pas de 0,1, 0 exactement à 0,50 s) ; cadence indépendante du nombre d'images ; composant retiré en plein estompage sans état restant ; autre vue identique au pixel ; constante de tramage remise à 0 après chaque dessin ; ombre entière ; sérialisation et inspecteur ; coût de la vue ; D-23 ; liens. Builds à 0 erreur, 134 tests ciblés sur 134 ; cinq mutations détectées.
  - Réserves, à corriger avant la fusion (décision du coordinateur du 2026-12-23) : T4.3 à T4.7. Le vérificateur revérifie V1 à V3 après les corrections ; la tâche passe à ✅ sur son second verdict.
- Second verdict (2026-12-23) : **CONFIRMED WITH RESERVES**, sur une copie figée de `96a6e7265`, section « Second passage » du même rapport, matériel dans `D:/development/r7-runs/camera-occluder-verify-20261223/second/`. V2, V3, V4 et V6 fermées ; V1 tenue pour un maillage fermé. Huit mutants sur les nouvelles règles, six attrapés. Nouvelles réserves, à corriger avant la fusion (décision du coordinateur du 2026-12-23), sans troisième passage : le coordinateur contrôle S1 par les tests et le diff.
  - S1 (moyenne) : les six rayons prennent certains maillages ouverts pour fermés (22,5 % des positions de l'œil dans un cube sans une face ; 9 % dans une pièce sans plafond, 35 % sans un mur, 77 % dans un couloir fermé à un bout). → T4.9.
  - S2 (basse) : une caméra enfant de scène de la racine n'est pas coupée par `ResetInterpolation()` sur la racine. → T4.10.
  - S3 (basse) : le coût écrit est dépassé (21 à 29 ms par vue en Debug pour 50 000 triangles, œil dans la boîte). → T4.9, mesure refaite après S1.
  - S4 (basse) : mutants n3 (un nouveau squelette lève une coupe) et n6 (profondeur d'un maillage à squelette sans tramage) non attrapés. → T4.11.

### ✅ T4.3 — V1 : œil à l'intérieur d'un maillage fermé

- Constat : avec `Triangles`, un œil au centre d'une boîte fermée dont les faces sont plus loin que le volume de la caméra ne la fait pas céder sans point visé, et seulement par le segment (donc en fondu) avec un point visé ; la description du réglage et D7 se contredisent.
- Objectif : avec `Triangles`, un œil à l'intérieur d'un maillage fermé le fait céder à l'image même (raison : volume de la caméra), avec ou sans point visé. Le test ne se fait que si l'œil est dans la boîte du maillage, pour que le décor lointain ne coûte rien de plus. Un maillage ouvert (un mur, l'anneau vu par son trou) n'est pas pris comme contenant l'œil. Description du réglage et D7 d'ADR-0394 alignées.
- Validation : tests (boîte fermée œil au centre, avec et sans point visé, `Hide` et `Dither` ; mur ouvert ; anneau ; œil hors de la boîte) ; build ; tests ciblés.
- Commit : `fix(scene): give way when the eye is inside a closed occluder mesh`
- Note de validation (2026-12-23) :
  - `CameraOcclusionGeometry.TestStaticMesh` : avec `Triangles`, quand aucun triangle ne touche la sphère et que l'œil est dans la boîte locale du maillage, un second passage teste si l'œil est dans un maillage fermé (`IsInsideClosedMesh`) : six rayons depuis l'œil, dans les deux sens de trois droites écartées des axes et des diagonales, doivent chacun croiser les triangles un nombre impair de fois ; le touché est alors le volume de la caméra (immédiat, aussi en `Dither`). Un maillage ouvert laisse un rayon libre ; un œil hors de la boîte ne coûte rien de plus. Nouveau `RayIntersectsTriangle`.
  - Description du réglage `Camera Volume`, D7 d'ADR-0394 et `docs/engine/camera-occluders.md` alignés.
  - Tests : cube fermé (œil au centre et décentré, sans point, point dedans, point dehors), matrice du monde mise à l'échelle et tournée, cube sans une face, pièce en L, trou de l'anneau (non contenus) et intérieur du tube de l'anneau (contenu), nombre de triangles testés (passage seulement si l'œil est dans la boîte), rayon ; système : `Dither`, œil au centre d'une boîte fermée, 0 à l'image même avec et sans point visé. Contre-épreuve : sans le passage, 7 échecs. 117 tests `CameraOccl*` sur 117, build du projet de tests à 0 erreur.
  - Recette inchangée : dans la démo, l'œil (z = 4,45) n'entre dans la boîte d'aucun décor marqué.

### ✅ T4.4 — V2 : paire nouvelle et coupe de caméra en `Dither`

- Constat : une paire nouvelle part de la visibilité 1 et une coupe de la même caméra garde l'ancienne valeur ; un marqueur réactivé en plein estompage repart de 1.
- Objectif : une paire nouvelle (première image d'une vue ou d'un monde, marqueur réactivé) et une coupe de caméra prennent leur visibilité finale à l'image même, dans les deux sens ; seul un mouvement continu s'estompe. Le signal de coupe est celui que le moteur a déjà ; s'il n'y en a pas, arrêt et question au coordinateur, sans heuristique inventée.
- Validation : tests (première image, coupe vers un segment libre et retour, réactivation, mouvement continu inchangé) ; build ; tests ciblés.
- Commit : `fix(scene): snap camera occluder visibility on new pairs and camera cuts`
- Décision (coordinateur, 2026-12-23, option A de la question du même jour) : le moteur n'avait pas de signal général de coupe de caméra (seule la coupe d'un `CameraShot` remettait l'interpolation, et seulement avec une horloge) ; un compteur de coupes sur la caméra, levé par les seuls chemins de saut : `ResetInterpolation()` publique et la coupe d'un `CameraShot`, avec ou sans horloge ; une piste de caméra qui démarre ou boucle par un saut reste une limite écrite.
- Note de validation (2026-12-23) :
  - `CameraComponent.CutCount` (interne) et `NoteCut()`. `SceneComponent.ResetInterpolation()` coupe la caméra, ou les caméras de l'entité sur sa racine, puis fait la remise ; les remises internes qui ne sont pas un saut (rattachement à la même horloge, nouveau squelette dans `SkinnedMeshComponent`) passent par `ResetInterpolationState()`, sans coupe. `CutsceneDirector.PoseCameraShots` note la coupe d'un plan avant la remise conditionnelle à l'horloge.
  - `CameraOccluderSystem` : une paire nouvelle (première image d'une caméra, vue passée à une caméra nouvelle, marqueur réactivé, paire expirée) ou une coupe (compteur différent de celui que la paire a vu) prend sa visibilité finale à l'image même, dans les deux sens, sans le délai de réapparition des touchés d'avant ; une coupe entre deux vues de la même image vaut pour les vues suivantes et relit le point visé. Une caméra redessinée après une absence garde le comportement établi : son fondu avance du temps écoulé (choix gardé, plutôt qu'une coupe à chaque image sautée, pour les vues dessinées à une cadence plus basse).
  - ADR-0394 D11, `docs/engine/camera-occluders.md` (règle et limites) et `docs/engine/render-interpolation.md` (effet documenté de `ResetInterpolation()`) à jour.
  - Tests : première image et marqueur réactivé (fondu entrant et sortant), coupe vers une vue bloquée et vers une vue libre (avec délai de réapparition) sur une caméra sans horloge, mouvement continu qui s'estompe encore, coupe entre deux vues d'une image, deux caméras dont une seule est coupée, vue passée à une autre caméra et retour, coupe d'un `CameraShot` sans horloge, seuls les chemins de saut comptent. Cinq tests d'estompage existants partent désormais d'une première image libre (la paire nouvelle ne s'estompe plus). Contre-épreuve : sans la prise immédiate, 6 échecs. 3 689 tests ciblés (occulteurs, cutscenes, interpolation, pistes de caméra, squelettes) verts.

### ✅ T4.5 — V3 : profondeur sautée avec la couleur

- Constat : un matériau dont le shader de couleur n'a pas le tramage n'est pas dessiné pendant l'estompage, mais sa pré-passe de profondeur l'est, tramée (lue par le SSAO), contre D11.
- Objectif : la passe de profondeur saute aussi un élément estompé dont le shader de couleur n'a pas le tramage.
- Validation : test (occultation 0,5, shader de couleur sans la constante : 0 dessin de couleur, 0 dessin de profondeur) ; build ; tests ciblés.
- Commit : `fix(rendering): skip scene depth of a fading occluder without colour dither`
- Note de validation (2026-12-23) :
  - `SceneDepthPass` : un élément statique en estompage (0 < occultation < 1) dont le shader de couleur, résolu par le sélecteur de la passe, n'a pas le tramage est sauté, comme dans la passe de couleur. `SkinnedMeshRendererComponent.DrawSceneDepth` fait de même avec le shader de couleur résolu comme `DrawRiggedMesh` (caractéristiques partagées par `ResolveColourFeatures`).
  - ADR-0394 D11 et la limite de `docs/engine/camera-occluders.md` disent que la profondeur suit la couleur.
  - Test GPU : profondeur écrite entière à 0 quel que soit le shader de couleur ; à 0,5, rien sans le tramage dans le shader de couleur, le motif de Bayer avec. 16 tests GPU des occulteurs verts, lancés sans autre hôte de test du moteur. Contre-épreuve (saut retiré, après la fusion de T4.8) : le nouveau test échoue. Le chemin à squelette n'a pas de test GPU propre : aucun matériau de squelette sans tramage n'est construit par les tests existants ; il est couvert par la lecture du code et le partage de la résolution avec la passe de couleur.

### ✅ T4.6 — V4 : taille de `MeshInfo`

- Constat : `MeshInfo` passe de 224 à 240 octets par soumission statique, marquée ou non.
- Objectif : ne garder que la référence au marqueur dans `MeshInfo` si c'est simple, sinon corriger la doc.
- Validation : build ; tests ciblés ; taille relevée.
- Commit : `docs(engine): document the static mesh submission cost of camera occluders`
- Note de validation (2026-12-23) : ne garder que la référence au marqueur n'est pas simple. L'occultation est un instantané de la vue pris à la soumission (`StaticModelSubMeshComponent` la lit pendant le dessin du monde) ; le marqueur rend son état de vue à la fin du dessin du monde (`EndView`), avant que le renderer construise ses éléments : relire le marqueur à ce moment donnerait 0. La doc est donc corrigée, comme le permet la décision du coordinateur : D12 d'ADR-0394 et la section « Cost » de `docs/engine/camera-occluders.md` disent les 16 octets de plus par soumission statique, marquée ou non, dans l'objet que le renderer alloue déjà (O10). Contrôle des docs ; aucun code touché.

### ✅ T4.7 — V5 et V6 : coût du test des triangles, texte de D7

- Objectif : documenter le coût du test des triangles (toute la liste relue quand la boîte est touchée et qu'aucun triangle ne l'est) et quand préférer `Bounds` ou un maillage léger ; corriger la phrase de D7 sur le rayon (divisé par la plus petite échelle de la matrice du monde).
- Validation : contrôle des docs ; contrôle des noms.
- Commit : `docs(engine): document camera occluder triangle test cost`
- Note de validation (2026-12-23) : section « Cost » de `docs/engine/camera-occluders.md` et D12 d'ADR-0394 : le test des triangles n'est pas borné (toute la liste relue à chaque vue quand la boîte est touchée et aucun triangle, une fois de plus pour le test d'intérieur de T4.3), mesure du vérificateur (50 000 triangles, 5,5 ms par vue en Debug, Release non mesuré), conseil de `Bounds` ou d'une pièce légère marquée pour un décor dense. D7 : le rayon de la sphère est divisé par la plus petite échelle de la matrice du monde (texte du code, `CameraOcclusionGeometry.TestStaticMesh`). Contrôle des docs ; aucun code touché.

### ⏳ T4.8 — Fusion de `main` et suite complète

- Objectif : fusionner `main` `e1f4dbe54` (correctif de fuite d'origin, MGUI `c4a66eaa`), build et tests ciblés ; puis fusionner le commit de `main` qui portera BelowUI, et lancer une seule fois la suite complète par groupes de namespaces (`Tools/test-resources/run-test-groups.sh`).
- Validation : builds ; tests ciblés ; suite complète par groupes.
- Commit : commits de fusion.
- Note d'avancement (2026-12-23), la tâche reste ⏳ jusqu'à la suite complète :
  - `main` `e1f4dbe54` fusionné (`4862b9ff0`) : conflit de l'index des ADR seul (lignes d'origine gardées, ADR-0394 ajoutée) ; MGUI `c4a66eaa`.
  - `main` `071167534` (BelowUI, ADR-0391) fusionné (`c8cf9b606`) : conflits de la liste des démos (les deux gardées, celle des occulteurs reste la dernière), de l'index des ADR et de l'index des plans, les deux côtés gardés. Les pipelines de vue (`DefaultViewPipeline`, `LayeredViewPipeline`) ne sont touchés que par ce chantier depuis `e1f4dbe54` (ajout des compteurs de la vue) ; BelowUI change `RenderPipeline.cs` et `CasaEngineGame.cs` (crochet `PrepareViewForRendering`), sans recouvrement avec `BeginCameraOcclusionFrame`.
  - Builds des deux solutions à 0 erreur ; projet de tests reconstruit ; 3 823 tests ciblés sans GPU verts (occulteurs, cutscenes, interpolation, pistes de caméra, démos, pipelines de vue et de rendu, couleur, couches et effets d'écran) ; 16 tests GPU des occulteurs verts, sans autre hôte de test du moteur.
  - Suite complète sur `96a6e7265` (binaire de tests compilé du code de la tête), le 2026-12-23 de 17 h 46 à 18 h 01, par `Tools/test-resources/run-test-groups.sh` : 36 groupes (`AllocationWindowGuardTests` et chaque namespace sauf `Diagnostics`, qui n'a pas de test), **15 436 tests, 15 436 réussis**, 0 échec, 0 ignoré, aucun groupe arrêté ni vide ; pics de l'hôte de test 18 objets USER et 17 GDI, aucune `Win32Exception` 1158. Contrôle des docs : 969 fichiers, 0 violation. Contrôle des noms : chaque commit du chantier propre.
  - Reste : S1 à S4 (T4.9 à T4.11), puis une dernière suite complète par groupes sur le code final (T4.12).

### ⏳ T4.9 — S1 et S3 : maillage fermé établi une fois, coût mesuré de nouveau

- Objectif : établir une fois par maillage s'il est fermé (chaque arête, sommets de même position confondus, partagée par un nombre pair de triangles ; triangles dégénérés écartés), garder le résultat avec le maillage, sans calcul ni allocation par image, le recalculer quand ses données sont remplacées ; ne lancer les rayons que pour un maillage fermé, et seulement ceux qu'il faut pour un rayon qui passe exactement par une arête. Un maillage ouvert ne contient jamais l'œil : testé en de nombreuses positions dans un cube sans une face, une pièce sans plafond et un couloir fermé à un bout. Commentaire du code, D7 d'ADR-0394 et page du moteur corrigés ; coût mesuré de nouveau et écrit.
- Validation : tests ; build ; tests ciblés ; mesure.
- Commit : `fix(scene): cast inside rays only for closed occluder meshes`

### ⏳ T4.10 — S2 : caméras enfants de scène de la racine

- Objectif : `ResetInterpolation()` sur la racine coupe aussi les caméras enfants de scène de la racine, comme `RefreshSkinnedRenderPoses` parcourt les enfants ; limite écrite pour les entités enfants.
- Validation : tests ; build ; tests ciblés.
- Commit : `fix(scene): cut the scene child cameras of a reset root`

### ⏳ T4.11 — S4 : tests des mutants n3 et n6

- Objectif : un test qui échoue si un nouveau squelette lève une coupe (n3), un test qui échoue si la profondeur d'un maillage à squelette dont le shader de couleur n'a pas le tramage est dessinée (n6).
- Validation : tests, avec la contre-épreuve de chaque mutant.
- Commit : `test(scene): cover the skeleton reset and skinned depth of camera occluders`

### ⏳ T4.12 — Dernière suite complète

- Objectif : suite complète par groupes sur le code final, `SUITE_WAITING.txt` créé avant et supprimé après ; résultats écrits ici ; T4.2 et T4.8 passent à ✅.
- Validation : suite complète par groupes.
- Commit : `docs(tasks): record the final camera occluder suite`

---

## Points ouverts

Tous tranchés le 2026-12-23 par le coordinateur, sur délégation de l'auteur, à la recommandation du vérificateur (précisions ajoutées dans la dernière colonne de chaque ligne concernée).

Chaque point a une recommandation ; sans réponse, l'exécution la prend.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | Réponse par défaut : `Hide` ou `Dither`. | **`Hide`** : exact, sans motif visible faute de TAA, suffit au cas de la demande ; `Dither` reste à un clic. | P2, T1.1, T2.2 |
| O2 | Faire la phase 2 (tramage) dans ce chantier ou plus tard. | **Dans ce chantier, après la recette de la phase 1** ; **tranché**, T2.1 après la fusion de `effect-anchor-axes-hdr` (R6) : la demande dit « masqué ou estompé ». Si l'auteur veut d'abord la correction seule, la phase 2 devient un chantier suivant et T4.1 porte sur `Hide` seul. | T2.1, T2.2 |
| O3 | Test par défaut : `Bounds` ou `Triangles`. | **`Triangles`** pour un maillage statique : une boîte de pièce de décor en L ou étendue cède bien plus souvent que la face (risque relevé par le demandeur) ; le coût ne vient qu'après une boîte touchée. | P2, P7 |
| O4 | Défaut de `target_clearance`. | **0,5 unité du monde**, comme un rayon de personnage ; réglable par marqueur. **Tranché** : distance le long du segment depuis le point visé ; l'`offset` du composant cible vise la poitrine plutôt que la racine. | P5 |
| O5 | Point visé d'une piste de caméra qui suit une entité (ADR-0347). | **Le composant cible sur la caméra** (P4), écrit par l'auteur du monde ou par l'outil qui le produit ; pas de lecture implicite de la source de suivi, qui n'est pas un point visé. | P4, T1.3 |
| O6 | Une entité masquée garde-t-elle son ombre. | **Oui**, toujours (P10) ; une option « ombre masquée aussi » ne vient que si un cas la demande. | P10, T1.4 |
| O7 | Le marqueur vaut-il pour les entités enfants. | **Non** (P1) : une pièce par entité ; un décor fait d'enfants marque chaque enfant. **Tranché**, avec une note unique quand une entité marquée n'a de maillages que dans ses enfants. | P1 |
| O8 | Point visé au temps de rendu. | **`KeptTarget` tel quel** (valeur de logique), l'œil étant celui présenté : l'écart est d'au plus un pas sur une caméra dessinée interpolée (ADR-0350) ; écrit dans les limites de l'ADR. **Tranché**, avec R1 et R2 ; l'ADR écrit aussi que le composant cible est interpolé de lui-même par la portée de rendu et que la boîte d'un maillage à squelette vient de la palette de logique : écart d'au plus un pas dans les deux cas. | P4, P5 |
| O9 | Numéro de l'ADR. | **À attribuer par le coordinateur** après la fusion de l'intégration d'`origin/main`, en vérifiant la série du moteur. **Tranché** : ADR-0394. | T0.1 |
| O10 | Allocations préexistantes de `World.Draw` et du renderer statique, relevées en T1.4 (R5) : `new BoundingFrustum` (`World.cs:1530`) et un `MeshInfo` par soumission statique (`StaticMeshRendererComponent.cs:174`). | **Hors de ce chantier** (décision du coordinateur du 2026-12-23) : amélioration pour un plan ultérieur, non corrigée ici. | — |
| O11 | Défaut du moteur relevé en T3.2 : sur une caméra créée par code, `NearPlane` posé avant `FarPlane` est borné par un plan lointain de 0 ; la plage de profondeur devient invalide et `InitializeWithWorld` remet la caméra, sans erreur visible hors du journal, au plan proche par défaut de 1,0. | **Hors de ce chantier** (décision du coordinateur du 2026-12-23) : défaut distinct du moteur, à traiter par un autre plan ; la démo pose `FarPlane` avant `NearPlane`. | — |

## Hors périmètre

- Déplacer ou raccourcir la caméra devant un obstacle (Cinemachine Deoccluder, bras d'Unreal) ; collision de la caméra.
- Test contre les collisions physiques ; occultation par requêtes GPU.
- Masquage d'un sprite, d'une particule, d'une tuile ou d'un élément d'interface ; masquage par matériau ou par primitive à l'intérieur d'une pièce.
- Tramage dans un effet de projet (`.fx` du projet) : repli en masqué (P11).
- Lissage temporel du tramage (TAA) : le moteur n'en a pas.
- Marquage automatique du décor par un outil d'import ; ce qu'un jeu marque reste son choix.
