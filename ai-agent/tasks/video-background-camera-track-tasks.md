# Plan agent IA — Vidéo en fond de la vue 3D et piste caméra de cutscene

Plan d'exécution écrit le 2026-11-30 à la demande de l'auteur, sans audit préalable : les faits viennent d'une lecture du code au commit `6086be07` (`main` local), revérifiée par un relecteur neuf.
Les décisions D1 → D3 ci-dessous ont été arbitrées avec l'auteur le 2026-11-30 : **ce plan les applique, il ne les rediscute pas**. **L'auteur a approuvé le plan, P1 → P10 compris, et l'a lancé en mode autonome le 2026-11-30 (« Approuvé, lance »).** Trois relectures neuves ont rendu REVISE ; toutes leurs remarques sont intégrées, celles de la troisième (P10, test du ciel) sans nouvelle relecture.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Un jeu doit pouvoir jouer une cutscene où :

1. une vidéo MDEC (ADR-0128) est dessinée **en fond de la vue 3D**, avant les maillages, et non plus comme un sprite par-dessus eux ni comme un écran d'interface ;
2. une **piste caméra** (une pose par image de la vidéo : position, orientation, champ de vision vertical) pose la caméra de la scène, calée sur **l'horloge de la vidéo** (ADR-0264), pas sur le temps des coroutines ;
3. les modèles 3D de la scène sont dessinés par cette caméra par-dessus la vidéo.

Le chantier livre ces trois briques génériques, deux actions de cutscene, un sample et leurs tests. Rien n'y est propre à un jeu.

## État vérifié du dépôt (2026-11-30)

Lecture du code au commit `6086be07` (`git -C . log --oneline -1 main`), `main` local, non poussé ; `origin/main` est `fbf4a233`.

**Vidéo.**
- `MdecVideoPlayer` est public (`CasaEngine/Framework/Video/MdecVideoPlayer.cs:40`). `CurrentFrameIndex` est public (`:160`) et part de 0 (`_currentFrame` à -1, l'image 0 décodée par le constructeur, `:22-24`, `:67`). `IsEnded` est public (`:157`). `Texture` est `internal` (`:151`). L'horloge suit la position du son quand le backend la donne (`:282-294`, ADR-0264).
- `VideoSpriteComponent` dessine un sprite du monde par `SpriteRendererComponent`, avec `ignoresDepth: true` (`CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:274-300`). Son `Update` avance le lecteur (`:235-272`). `Texture` (`:93`) et `CurrentFrameIndex` (`:96`) sont `internal` : un jeu ne peut pas lire l'image courante d'une vidéo du monde.
- Une entité invisible est mise à jour quand même : `World.Update` appelle `entity.Update` selon `ShouldUpdateThisFrame` (`World.cs:663-668`, `EntityPolicyResolver.cs:36-42`), et seul `Entity.Draw` teste `IsVisible` (`Entity.cs:556`).

**Rendu.**
- Les renderers sont vidés dans cet ordre : maillages, maillages skinnés, sprites, particules, lignes 3D, 2D (`CasaEngine/Framework/Application/CasaEngineGame.cs:451-458`), après `World.Draw` (`DefaultViewPipeline.cs:66-85`). Un sprite passe donc après les maillages.
- `SkyBackgroundViewPipeline` dessine un quad plein écran avant le pipeline interne, en `DepthStencilState.None` (`CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:11`, `:30-60`, `:98-112`), avec le décodage linéaire du chemin ADR-0106 (`:98-101`). Il s'installe par `RenderView.Pipeline` (`RenderView.cs:138`) ; seule une démo l'installe (`CasaEngine.Demos/Demos/MaterialDemo.cs:388`). Aucun chemin de données n'installe un pipeline de vue.
- La couleur et la profondeur sont effacées avant le pipeline dans les chemins HDR et `sceneRt` (`RenderPipeline.cs:497-510`) ; sur les autres surfaces, selon `ClearColorBuffer` et `ClearDepthBuffer` (`:511-535`).

**Caméra.**
- `PerspectiveCameraComponent` est posée par la transformation de son entité (vue = inverse de `WorldMatrixNoScale`, `-Z` devant), `FieldOfView` vertical borné à [0,1 ; π-0,1] (`PerspectiveCameraComponent.cs:28-33`), `PictureOffset` (`:44`). Les comportements de caméra sont des composants qui écrivent la pose et la possèdent (ADR-0148, `OrbitCameraComponent`). ADR-0020 interdit d'inventer un `CameraManager`.
- Les pistes à clés existent pour le squelette seulement : `Vector3AnimationTrack` n'a pas de méthode d'échantillonnage (`Animations/Vector3AnimationTrack.cs:11-58`), `AnimationClipSampler.Sample` est squelettique (`AnimationClipSampler.cs:7`). Le mode `Step` existe (`AnimationClipSampler.cs:159`, ADR-0158 « Proposed »).

**Cutscenes.**
- Format `.cutscene` JSON, `schema_version` 1 (`CasaEngine/Framework/Cutscenes/CutsceneAsset.cs:9`), arbre d'actions typées, sérialiseur écrit à la main (`Serialization/CutsceneAssetJsonSerializer.cs:48-387`). Un nouveau type d'action est additif sans changer la version ; un moteur plus ancien le refuse au validateur (ADR-0141 P3, `CutsceneValidator.cs:250-251`).
- ADR-0141 P2 refuse « un asset séparé de pistes » parce que l'arbre d'actions reste le modèle sauvegardé.
- `PlayVideoSprite` attend la fin de la vidéo puis l'arrête et la cache (`CutsceneActionCoroutineFactory.cs:251-285`) ; `StartVideoSprite` la lance et rend la main (`:288-301`, ADR-0132). Défaut du factory : exception « Unsupported cutscene action data type » (`:471`).
- Les coroutines tournent avant la mise à jour des entités dans le même `World.Update` (`WorldRuntimeSystems.cs:19-27`, `World.cs:648-676`) : une action qui lit l'image d'une vidéo la lit avec une mise à jour de retard.
- Ajouter une action touche : `CutsceneActionTypes.cs`, une classe `*CutsceneActionData`, le sérialiseur, le validateur, le factory, et côté services d'édition `CutsceneActionCatalog`, `CutsceneActionSummary`, `CutsceneActionPropertyEditor` (toute clé sérialisée doit y être, sinon `CutsceneLoadFidelity` signale une perte), `CutsceneTimelineProjection` (défaut : repère sur la ligne « Other », `:192`), `CutsceneReadOnlyDocumentBuilder`. Précédent : ADR-0141 `:13`.

**Dépôt.**
- Prochain numéro d'ADR libre : 0162 (Numéros d'avant la renumérotation du 2026-12-04 : 0162 et 0163 sont devenues 0265 et 0266.) (liste de `docs/decisions/` sur toutes les branches locales et distantes).
- Fichiers non suivis préexistants : `Projects/PixelUiSample/.casaeditor/`, `Projects/SpriteCutsceneSample/.casaeditor/`. Ne jamais les indexer.
- Clip de test partagé : `Projects/VideoSample/Videos/clip.mdecvideo`, généré par `CasaEngine.Tests/Video/VideoSampleClip.cs`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | La cutscene suit le modèle d'une timeline : la vidéo se lit **derrière** la scène 3D, pas dans un écran d'interface par-dessus. |
| D2 | Les poses de caméra extraites des données de la vidéo deviennent une **piste** de la cutscene, que le moteur joue sur l'horloge de la vidéo. |
| D3 | Plusieurs essais précèdent les décisions définitives : les ADR de ce chantier restent `Proposed` jusqu'à ce que l'auteur les valide après ses essais. |

## Points à valider

| Réf | Proposition |
|---|---|
| P1 | **Le fond passe par un renderer vidé en premier**, pas par un pipeline de vue. Un nouveau `ViewBackgroundRendererComponent` est ajouté **en tête** du tableau de `CasaEngineGame.cs:451-458`. Un seul contrat de soumission, décrit en P2 : la soumission est faite par `World.Draw`, une fois par vue, et le renderer la vide à son `Flush` de cette vue. Une vue n'affiche donc que le fond de son propre monde ; deux vues d'un même monde l'affichent toutes deux ; une vue d'un autre monde (aperçus de l'éditeur, `ModelPreviewViewport.cs:341-350`) n'en affiche aucun. Dessin en `DepthStencilState.None`, mélange opaque. Dans le chemin linéaire (ADR-0106), le décodage se fait **dans le shader**, comme le sprite vidéo (`ColorPipelineIsLinear`, `SpriteRendererComponent.cs:341-344`, `:447`), sans copie de la texture par image ; la texture précalculée du ciel (`SkyBackgroundViewPipeline.cs:111-114`, `:184-196`) ne convient pas à une vidéo. Raison du renderer : un composant du monde peut le nourrir depuis les données, alors qu'un pipeline de vue ne s'installe aujourd'hui que par code. |
| P2 | **`VideoSpriteComponent` gagne un champ sérialisé `placement`** : `sprite` (défaut, comportement actuel inchangé) ou `view_background`. En `view_background`, il ne dessine rien dans `Draw` et ne passe pas par la requête du frustum : `World.Draw` ne dessine que les entités du frustum (`World.cs:965-972`), et la boîte d'un sprite vidéo est à la position de l'entité (`VideoSpriteComponent.cs:302-311`), donc le fond disparaîtrait quand la caméra regarde ailleurs. Le composant s'inscrit à la place dans une liste de fonds du `World`, à son attachement au monde, et s'en retire à son détachement, à sa libération et au vidage du monde. Au début de chaque `World.Draw` (une fois par vue), le monde soumet au renderer le fond inscrit dont l'entité est visible et qui a une image. Une vidéo en pause, y compris quand `TimeScale` vaut 0 et que `Update` ne fait rien (`VideoSpriteComponent.cs:239-254`), garde donc son image à l'écran. La texture est ajustée sans déformation au viewport de la caméra qui rend (bandes noires si les proportions diffèrent). Les actions `PlayVideoSprite` et `StartVideoSprite` marchent sans changement. Ajout additif, sans changer de version. |
| P10 | **Le fond vidéo l'emporte sur le ciel de l'environnement.** Le renderer de maillages dessine le ciel d'environnement dans son propre vidage, avant les opaques, en plein écran et sans profondeur (`ForwardRenderPipeline.cs:9`, `StaticMeshRendererComponent.cs:123-128`, `SkyCubemapRenderer.cs:38-42`, `:60-61`, `:75-82`). Il recouvrirait la vidéo quand le monde a `BackgroundMode == Environment` et une cubemap. Pour une vue qui a reçu un fond vidéo, le ciel n'est pas dessiné ; l'éclairage d'environnement reste inchangé. Le défaut `LegacyClearColor` (`WorldEnvironmentSettings.cs:21`) n'est pas concerné. |
| P3 | **Asset de piste caméra `.cameratrack`** (JSON, `asset_type` `"cameratrack"`) : `frame_rate` {`numerator`, `denominator`}, `interpolation` (`step` par défaut, `linear`), `keys` triées par `frame` (entier, base 0, celle de `CurrentFrameIndex`), chaque clé avec `position` [3], `rotation` [x, y, z, w] et `field_of_view` (radians, vertical), et en option `near_plane` et `far_plane` (toutes les clés ou aucune). Une caméra qui se déplace beaucoup sort vite de la plage de profondeur prévue pour sa pose de départ : la piste pilote alors aussi la plage de profondeur de la `PerspectiveCameraComponent` (`PerspectiveCameraComponent.cs:96-100`). Avant la première clé, la piste **n'a pas de pose**. Après la dernière, elle garde la dernière. Le chargement valide (clés triées, quaternions non nuls, champ de vision dans les bornes de `PerspectiveCameraComponent`) et signale l'erreur avec son contexte. |
| P4 | **`CameraTrackComponent`**, comportement de caméra au sens d'ADR-0148, posé sur l'entité de la caméra. Propriétés sérialisées : `track` (nom d'asset) et `clock` (nom d'une entité dont la racine est un `VideoSpriteComponent`, facultatif ; sans horloge, le composant compte son propre temps mis à l'échelle). Tant qu'il joue, il possède la pose : transformation de l'entité, `FieldOfView`, et la plage de profondeur quand la piste la donne. Il expose en public `Play()`, `Stop()`, `IsPlaying`, `IsEnded` et `HasPose`. Avec une horloge, la piste finit quand la vidéo finit (`IsEnded`) ; sans horloge, quand son temps dépasse la dernière clé. À la fin, la caméra garde la pose de la dernière clé, comme la vidéo garde sa dernière image. |
| P5 | **Calage sans retard sur l'image de la vidéo.** `VideoSpriteComponent` expose en public `CurrentFrameIndex` (lecture seule) et un abonnement de changement d'image. L'avis part dans son `Update` quand l'image change, et aussi dans `Play`, quand `Restart` remet l'image 0 hors d'`Update` (`MdecVideoPlayer.cs:305-316`, `VideoSpriteComponent.cs:209-221`). `CameraTrackComponent` résout son horloge à `Play()`, pas à l'initialisation : une entité du monde n'est ajoutée à `World.Entities` qu'après sa propre initialisation (`World.cs:920-931`), donc une vidéo déclarée après la caméra serait introuvable. Une horloge absente ou fausse donne une seule erreur avec son contexte. À `Play()`, le composant applique tout de suite la pose de l'image courante de l'horloge, puis s'abonne ; il se désabonne à `Stop` ou à la fin, jamais à chaque image. Il voit la fin dans son propre `Update` en lisant `IsEnded` de l'horloge, car la dernière image peut déjà être montrée sans changement (`MdecVideoPlayer.cs:297-302`). Aucune allocation par image. |
| P6 | **Deux actions de cutscene**, sur le modèle d'ADR-0130 et ADR-0132 : `PlayCameraTrack` {`entity`} attend la fin de la piste ; `StartCameraTrack` {`entity`} la lance et rend la main. Pas de changement de `schema_version` (ADR-0141 P3). Services d'édition : catalogue, résumé, éditeur de propriétés, document en lecture seule, et projection par défaut sur la timeline. Pas d'édition des clés dans l'éditeur, comme ADR-0129 l'a fait pour les sprites. |
| P7 | **ADR en `Proposed`** (D3) : ADR-0265 « A video can be drawn as the background of the 3D view » (P1, P2) ; ADR-0266 « A camera track plays a keyed pose on the video clock » (P3 à P6). ADR-0266 précise ADR-0141 P2 : l'arbre d'actions reste le modèle sauvegardé de la cutscene, et la piste est une donnée qu'une action désigne par son nom, comme une vidéo. |
| P8 | **Sample `Projects/VideoCameraTrackSample`** : quelques maillages simples, le clip de test en fond, une piste caméra générée par un générateur de test (comme `VideoSampleClip.cs`) et une cutscene `Parallel(StartVideoSprite, PlayCameraTrack)`. L'agent le lance par `tools/run-launcher.ps1` du dépôt hôte pour une capture ; l'auteur le regarde. |
| P9 | **Branche `chantier/video-background-camera-track`**, créée depuis `main` `6086be07`, égal au commit épinglé par le dépôt hôte (A-15 sans objet). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/video-background-camera-track`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` dès que les services d'édition sont touchés) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Nommage.** Aucun fichier, ADR, sample ou message ne nomme un jeu ni le projet qui utilise le moteur.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (détail dans `AGENTS.md` et les règles par chemin).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert, tests d'allocation existants compris ; le nombre de tests passe de N à N + les nouveaux, noté dans la note finale.
- Les samples `VideoSpriteSample` et `VideoSample` se lancent toujours sans erreur au journal (non-régression du placement par défaut).
- `Projects/VideoCameraTrackSample` : la capture montre la vidéo derrière les maillages, la caméra suit la piste, et les maillages restent devant la vidéo. L'auteur regarde le sample (🧪 tant qu'il ne l'a pas vu).
- Un vérificateur neuf rend CONFIRMED sur l'objectif.

---

## Phase 1 — La vidéo en fond de la vue

### ✅ T1.1 — Renderer de fond et placement `view_background`

- Objectif : P1 et P2. Une vidéo du monde peut être dessinée en fond de la vue 3D, avant les maillages, sans écrire de profondeur.
- Fichiers : `CasaEngine/Framework/Rendering/` (nouveau renderer de fond), `CasaEngine/Framework/Application/CasaEngineGame.cs` (tableau des renderers), `VideoSpriteComponent.cs` (champ `placement`, soumission, `CurrentFrameIndex` public), tests sous `CasaEngine.Tests/Video/` et `CasaEngine.Tests/Rendering/`.
- Étapes :
  1. Lire `SkyBackgroundViewPipeline.cs`, `DefaultViewPipeline.cs`, `SpriteRendererComponent.cs` et l'interface `IViewFlushableRenderer`, pour reprendre leur contrat (soumission pendant `World.Draw`, vidage par vue, états GPU restaurés).
  2. Écrire le renderer de fond : la soumission d'une vue, vidée à son `Flush` ; un quad plein viewport ajusté sans déformation à la taille de la texture ; `BlendState.Opaque`, `DepthStencilState.None` ; décodage linéaire dans le shader, comme le sprite vidéo (P1) ; sans allocation au dessin ; états GPU restaurés.
  3. Ajouter la liste de fonds du `World` et la soumission au début de `World.Draw` (P2) ; retrait au détachement, à la libération et au vidage du monde. Le renderer de maillages ne dessine pas le ciel d'environnement pour une vue qui a un fond (P10).
  4. Ajouter le champ `placement` à `VideoSpriteComponent` : lecture et écriture JSON additives, défaut `sprite`, valeur inconnue signalée au chargement ; en `view_background`, inscription au monde et rien dans `Draw`.
  5. Rendre `CurrentFrameIndex` public en lecture seule, et ajouter l'abonnement de changement d'image de P5, avis compris dans `Play`.
  6. Tests :
     - sérialisation du champ (défaut, valeur inconnue) ;
     - GPU : un maillage devant le fond (pixel du maillage), le fond visible ailleurs, des bandes noires quand les proportions diffèrent ;
     - GPU : la caméra regarde à l'opposé de la position de l'entité vidéo (sa boîte hors du frustum), le fond reste visible ;
     - GPU, chemin HDR avec `LinearColorActive` vrai : maillage devant, fond visible ailleurs, et un pixel du fond égal au même pixel dessiné par le sprite vidéo actuel à 2/255 près par canal ;
     - deux vues de deux mondes différents : la vue du second monde n'a pas de fond ; deux vues d'un même monde : les deux ont le fond ;
     - entité cachée ou vidéo détachée : plus de fond dès l'image suivante ;
     - mises à jour à temps nul (`TimeScale` 0) : le fond reste dessiné, avec la même image, sur plusieurs vidages ;
     - GPU, monde avec `BackgroundMode == Environment` et une cubemap, plus une vidéo `view_background` : le pixel de la vidéo est visible derrière le maillage, pas celui du ciel (P10) ; sans vidéo, le ciel est dessiné comme avant ;
     - avis de changement d'image dans `Update` et dans `Play` ; allocation nulle au dessin ; non-régression des tests vidéo existants.
- Validation : build des deux solutions ; `dotnet test` vert ; les nouveaux tests GPU passent.
- Commit : `feat(video): draw a world video as the background of the 3D view`

> Note (2026-11-30) : fait. `ViewBackgroundRendererComponent` (nouveau, `CasaEngine/Framework/Rendering/`) est le premier renderer du tableau de `CasaEngineGame` ; `World.Draw` lui soumet le premier fond visible inscrit (liste `_viewBackgrounds`, retrait au `Detach`, à la libération et dans `ClearEntities`) ; il dessine un quad plein viewport ajusté sans déformation (bandes noires = même texture teintée en noir), `Opaque` / `DepthStencilState.None` / `CullNone` / `LinearClamp`, états restaurés, avec une copie de l'effet du sprite (le décodage linéaire se fait dans le shader). `VideoSpriteComponent` : `Placement` (`VideoPlacement`, JSON `placement` = `sprite` | `view_background`, valeur inconnue = `InvalidDataException`, écrit seulement hors défaut par `EditorEntityJsonSerializer`), `CurrentFrameIndex` public, événement `FrameChanged(int)` (dans `Update` et dans `Play`). P10 : `RenderContext.SkipSky`, posé par `StaticMeshRendererComponent` (propriété `ViewBackgroundRenderer`, branchée par `CasaEngineGame`) quand `DrewBackground`, lu par `SkyPass`. O1 levé : le renderer n'est pas `IPostTonemapRenderer`, donc vidé dans les deux chemins (test pixel HDR linéaire à 2/255 du sprite). Validation : build `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur, aucun nouvel avertissement dans les fichiers touchés ; `dotnet test` 8944/8944 verts (13 nouveaux tests GPU dans `VideoViewBackgroundGpuTests` : ordre, bandes, caméra hors boîte, linéaire, deux vues/deux mondes, cache/détachement/vidage, temps nul, ciel d'environnement, avis d'image, allocation nulle de la soumission et du vidage ; 9 nouveaux cas de sérialisation dans `VideoSpriteComponentTests`).

### ✅ T1.2 — ADR-0265 et doc

- Objectif : ADR-0265 en `Proposed`, et la doc de la vidéo du monde à jour.
- Fichiers : `docs/decisions/0265-a-video-can-be-drawn-as-the-background-of-the-3d-view.md`, `docs/decisions/README.md`, `docs/engine/video.md`.
- Étapes : skill `adr` ; source « this chantier: ai-agent/tasks/video-background-camera-track-tasks.md » ; décision, limites (un fond par vue, pas de profondeur, le ciel d'environnement n'est pas dessiné sous un fond vidéo, P10), conséquences.
- Validation : lien de l'index ouvert ; aucun nom de jeu (contrôle de nommage O2).
- Commit : `docs(adr): record that a video can be the background of the 3D view`

> Note (2026-11-30) : fait. ADR-0265 (`Proposed`, D3) écrite d'après le code de T1.1 : renderer vidé en premier, champ `placement`, liste de fonds du monde soumise une fois par vue, ciel d'environnement non dessiné sous un fond (P10), `CurrentFrameIndex` et `FrameChanged` publics ; limites (un fond par vue, pas de profondeur) et conséquences. Ligne ajoutée à l'index de `docs/decisions/README.md`. `docs/engine/video.md` : clé `placement` au tableau de la section 9.1, erreurs de chargement et écriture éditeur mises à jour, nouvelle section 9.6. Contrôle de nommage (O2) : aucun nom de jeu dans les fichiers touchés. Docs seulement : pas de build ni de test relancés (aucun code touché ; 8944/8944 verts à T1.1).

## Phase 2 — La piste caméra

### ✅ T2.1 — Asset `.cameratrack` et son chargement

- Objectif : P3. Un asset de piste caméra se charge, se valide et s'échantillonne.
- Fichiers : `CasaEngine/Framework/Animations/` ou un dossier `Cameras/` selon les patterns trouvés (asset, données des clés, échantillonneur), un chargeur sous `CasaEngine/Framework/Assets/Loaders/`, son enregistrement (`AssetLoaderRegistry.cs`), l'extension dans `Constants.FileNameExtensions`, tests.
- Étapes :
  1. Lire `CutsceneAssetLoader.cs`, `AssetLoaderRegistry.cs` et le chargeur de `.mdecvideo` pour suivre le même chemin.
  2. Écrire l'asset et le chargeur : validation de P3, message avec le nom de l'asset et l'index de la clé.
  3. Écrire l'échantillonneur : `TrySample(frame, out pose)` sans allocation ; `step` garde la clé ≤ image ; `linear` interpole position, champ de vision et rotation (slerp, plus court chemin) ; avant la première clé, pas de pose.
  4. Tests : chargement valide, chaque erreur de validation, échantillonnage `step` et `linear`, avant la première clé, après la dernière, et l'absence d'allocation.
- Validation : build ; `dotnet test` vert.
- Commit : `feat(camera): load and sample a keyed camera track asset`

> Note (2026-11-30) : fait. `CameraTrackAsset` (nouveau, `CasaEngine/Framework/Scene/Cameras/`, avec `CameraTrackKey`, `CameraTrackPose`, `CameraTrackInterpolation`) lit le JSON de P3 (`Parse(json, name)` et `Load(fileName)`) ; `CameraTrackAssetLoader` l'enregistre dans `AssetLoaderRegistry` ; extension `.cameratrack` dans `Constants.FileNameExtensions` (le type d'asset `cameratrack` vient de l'extension, `AssetInfo.InferAssetType`). Erreurs de données : `InvalidDataException` nommant l'asset, l'index de la clé et le champ (même contrat que `MdecVideoAssetLoader`, sans journal ni `null`). Choix : les frames des clés sont strictement croissantes (un doublon rend l'échantillonnage ambigu) ; la rotation est normalisée au chargement ; `near_plane`/`far_plane` exigent `near > 0` et `far > near`. `TrySample(int frame, out CameraTrackPose)` : recherche dichotomique, sans allocation ; `step` garde la clé <= image, `linear` interpole position, champ de vision, plage de profondeur, et `Quaternion.Slerp` (chemin le plus court, couvert par un test avec le signe opposé) ; avant la première clé, faux ; après la dernière, dernière pose. Validation : build `CasaEngine.MonoGame.sln` 0 erreur, aucun avertissement dans les fichiers touchés (l'éditeur n'est pas touché, solution éditeur non rebâtie) ; `dotnet test` 8984/8984 verts (40 nouveaux dans `CameraTrackAssetTests` : chargement, chaque erreur de validation, `step`, `linear`, avant/après les clés, allocation nulle, chargeur, registre).

### ✅ T2.2 — `CameraTrackComponent`

- Objectif : P4 et P5. Un composant pose la caméra de son entité depuis la piste, sur l'horloge d'une vidéo du monde.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs`, sa lecture et écriture JSON, son enregistrement parmi les composants, tests.
- Étapes :
  1. Lire `OrbitCameraComponent.cs` et ADR-0148 pour le contrat de possession de la pose ; lire `VideoSpriteComponent` pour le cycle `InitializeWithWorld` et `Update`.
  2. Lire comment `PerspectiveCameraComponent` expose sa plage de profondeur (`:96-100`, ADR-0153). Si elle n'est pas modifiable par une API publique, l'ajouter de façon additive, avec un test ; si cela touche une décision d'ADR-0153, ⚠️.
  3. Écrire le composant : `track` résolu à l'initialisation ; `clock` résolu à `Play()` (P5), avec une seule erreur nette si l'entité manque ou n'a pas de `VideoSpriteComponent` racine ; `Play`, `Stop`, `IsPlaying`, `IsEnded`, `HasPose` ; pose appliquée à l'entité, `FieldOfView` et plage de profondeur à la `PerspectiveCameraComponent`.
  4. Sans horloge, temps mis à l'échelle comme `VideoSpriteComponent.Update`.
  5. Tests :
     - une piste avec `near_plane` et `far_plane` règle la plage de profondeur de la caméra à chaque clé ; sans eux, la plage d'origine reste ;
     - la pose suit l'image de la vidéo dans le même `Update` (pas d'une mise à jour de retard) ;
     - après `Parallel(StartVideoSprite, PlayCameraTrack)`, dans les deux ordres des enfants, la première image dessinée a la pose de sa clé ;
     - rejouer une vidéo finie remet la caméra sur la clé de l'image 0 dans la même mise à jour ;
     - la piste passe `IsEnded` quand la vidéo finit sur une dernière image déjà montrée ;
     - un monde où l'entité caméra est déclarée avant l'entité vidéo : la caméra reste dans le monde et suit l'horloge ; une horloge absente donne une seule erreur, sans exception ni journal par image ;
     - sans pose avant la première clé, la caméra garde sa pose d'origine ; `Stop` ; abonnement retiré ; aucune allocation par image.
- Validation : build ; `dotnet test` vert.
- Commit : `feat(camera): pose a camera from a camera track on a video clock`

> Note (2026-11-30) : fait. `CameraTrackComponent` (nouveau, `CasaEngine/Framework/Scene/Entities/Components/`) est un comportement de caméra au sens d'ADR-0148 : propriétés `[SerializedProperty]` `track` et `clock` (donc ni `Load` ni cas dans `EditorEntityJsonSerializer`, le défaut d'`EntityComponent` suffit, et les composants se trouvent par réflexion, pas d'enregistrement). `track` est résolu à `InitializeWithWorld` (même contrat d'erreur que `VideoSpriteComponent` : `InvalidDataException` avec composant, champ, valeur) ; `clock` l'est à `Play()`. La pose est écrite sur la `PerspectiveCameraComponent` de l'entité (position et orientation locales, comme `OrbitCameraComponent`, la caméra sans parent), `FieldOfView` et, quand la piste la donne, la plage de profondeur par les accesseurs publics existants `NearPlane` et `FarPlane` (rien à ajouter à `PerspectiveCameraComponent` ni à ADR-0153) ; l'ordre des deux écritures évite que l'un des clamps ne coupe la valeur quand le nouveau near dépasse l'ancien far. Avec horloge : `Play()` applique l'image courante, puis abonnement à `FrameChanged` (délégué mis en cache, abonné à `Play`, retiré à `Stop`, à la fin et au détachement) ; la fin est lue dans `Update` par `IsEnded` de la vidéo (ou perte du lecteur). Sans horloge : temps propre mis à l'échelle (`Update`), image = temps x cadence de la piste, fin quand l'image dépasse la dernière clé (la dernière clé a été montrée une image entière). Choix : une horloge ou une caméra introuvable est un `Logs.WriteError` unique dans `Play()` (contexte : composant, entité, nom), sans exception ; la piste ne joue pas et `IsEnded` vaut vrai, pour qu'une action qui attend ne reste pas bloquée. `Play()` sans monde (piste non chargée) lève `InvalidOperationException`, comme la vidéo. Tests : le cas `Parallel(StartVideoSprite, PlayCameraTrack)` n'est pas testable ici (l'action vient en T3.1) : les deux ordres des enfants sont couverts par les deux ordres de `Play()` du composant et de la vidéo ; à reprendre dans les tests de T3.1. Validation : build `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur, aucun avertissement dans les fichiers touchés ; `dotnet test` 9011/9011 verts (27 nouveaux : 18 dans `CameraTrackComponentTests`, 9 GPU dans `CameraTrackComponentGpuTests`, avec `CameraTrackTestRig` ; pose dans la même mise à jour que la vidéo, ordres des plays, rejeu d'une vidéo finie, fin sur dernière image déjà montrée, caméra déclarée avant la vidéo, avant la première clé, `Stop` et abonnement, erreurs uniques, plage de profondeur, allocation nulle, JSON aller-retour et clone).

## Phase 3 — Les actions de cutscene

### ✅ T3.1 — `PlayCameraTrack` et `StartCameraTrack`

- Objectif : P6. Une cutscene joue une piste caméra, en attendant sa fin ou non.
- Fichiers : `CutsceneActionTypes.cs`, `PlayCameraTrackCutsceneActionData.cs`, `StartCameraTrackCutsceneActionData.cs`, `CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutsceneActionCoroutineFactory.cs` ; côté édition, `CasaEngine.EditorServices/Cutscenes/` (catalogue, résumé, éditeur de propriétés, document en lecture seule, projection) ; tests des deux côtés.
- Étapes :
  1. Suivre la liste d'ADR-0141 `:13` et le cas de `StartVideoSprite`.
  2. `PlayCameraTrack` : entité nommée dont un composant est un `CameraTrackComponent`, `Play()`, attente de `IsEnded` ou de l'arrêt ; à l'arrêt de la cutscene, `Stop()`.
  3. `StartCameraTrack` : `Play()` et main rendue.
  4. Tests : sérialisation aller-retour, validation (entité absente, sans composant), exécution des deux actions, fidélité de chargement (`CutsceneLoadFidelity`) et catalogue.
- Validation : build des deux solutions ; `dotnet test` vert.
- Commit : `feat(cutscenes): play a camera track from a cutscene`

> Note (2026-11-30) : fait. Deux actions additives, sans changer `schema_version` : `PlayCameraTrack` et `StartCameraTrack` {`entity`} (classes `*CutsceneActionData`, constantes dans `CutsceneActionTypes`, sérialiseur (écriture, table des types, lecture), validateur, cas du factory). Le factory retrouve l'entité par son nom et son `CameraTrackComponent` par `entity.GetComponent` (racine ou composant d'entité) ; entité absente, sans composant ou composant non initialisé = `FailPlay` avec un message nommant l'action et l'entité, comme pour la vidéo. `PlayCameraTrack` appelle `Play()`, attend `IsPlaying` faux, et son `finally` appelle `Stop()` si la piste joue encore, que la même entité est toujours dans le monde et qu'aucun autre `Play()` n'a repris la piste : pour cela `CameraTrackComponent` gagne deux membres `internal` (`PlayGeneration`, incrémenté par `Play()`, sur le modèle de la vidéo, et `IsLoaded`). Une piste qui ne démarre pas (horloge ou caméra introuvable, déjà journalisé une fois par le composant) est déjà finie : l'action ne reste pas bloquée. `StartCameraTrack` appelle `Play()` et rend la main, aucune fin de la cutscene ne touche la piste. Dans un `Parallel`, les coroutines des enfants démarrent dans la mise à jour suivante, toutes deux avant la mise à jour des entités : la première image dessinée a la pose de sa clé dans les deux ordres (test GPU). Services d'édition : catégorie `Camera` au catalogue (`CameraCategory`), résumé, éditeur de propriétés (`entity`, sens `Entity`, `FormatErrors` : treize classes), document en lecture seule, timeline (`PlayCameraTrack` = barre mesurée sur la ligne de l'entité, `UsesMeasuredDuration` vrai ; `StartCameraTrack` = repère sur la ligne de l'entité). Validation : build `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur, aucun avertissement dans les fichiers touchés ; `dotnet test` 9045/9045 verts (34 nouveaux : `CameraTrackCutsceneActionTests` 18 cas sans GPU, `CameraTrackCutsceneActionGpuTests` 10 cas GPU dont `Parallel` dans les deux ordres, et les tests existants du catalogue, des métadonnées et de `GetFormatErrors`, mis à jour, couvrent les deux nouveaux types).

### ✅ T3.2 — ADR-0266 et doc

- Objectif : ADR-0266 en `Proposed`, et la doc des cutscenes et des caméras à jour.
- Fichiers : `docs/decisions/0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md`, `docs/decisions/README.md`, la doc des cutscenes et des caméras sous `docs/engine/`.
- Étapes : skill `adr` ; la décision dit comment elle précise ADR-0141 P2 (P7).
- Validation : liens ouverts ; contrôle de nommage.
- Commit : `docs(adr): record the camera track and its cutscene actions`

> Note (2026-11-30) : fait. ADR-0266 (`Proposed`, D3) écrite d'après le code de T2.1 à T3.1 : asset `.cameratrack` (P3), `CameraTrackComponent` sur l'horloge de la vidéo sans retard (P4, P5), erreurs signalées une fois, actions `PlayCameraTrack` et `StartCameraTrack` (P6) ; elle précise ADR-0141 P2 sans l'inverser (P7 : l'arbre d'actions reste le modèle sauvegardé, la piste est une donnée désignée par le nom d'une entité). Ligne ajoutée à l'index de `docs/decisions/README.md`. Docs : section `CameraTrackComponent` (JSON du composant, format `.cameratrack`, actions, aperçu de l'éditeur, O3) dans `docs/engine/camera-behaviour-components.md` ; section `PlayCameraTrack and StartCameraTrack` dans la doc des cutscenes ; catégorie Camera, lignes de la timeline et durées mesurées dans `docs/editor/cutscene-editor.md` ; renvoi dans `docs/engine/video.md` (9.6) ; index de `docs/README.md`. O3 noté : l'aperçu de l'éditeur rejoue en pas de 1/60 s sans son et dessine avec sa caméra 2D de face, la pose de la piste n'y est pas vue. Contrôle de nommage (O2) : aucun nom de jeu dans les fichiers touchés ni dans le diff. Docs seulement : pas de build ni de test relancés (aucun code touché ; 9045/9045 verts à T3.1).

## Phase 4 — Sample et validation

### ✅ T4.1 — `Projects/VideoCameraTrackSample`

- Objectif : P8. Un sample montre la vidéo en fond, la caméra sur la piste et des maillages devant.
- Fichiers : `Projects/VideoCameraTrackSample/` (projet, monde, cutscene, piste, README), le générateur de piste et son test d'octets sous `CasaEngine.Tests/`.
- Étapes :
  1. Générer la piste de façon déterministe (un tour lent autour des maillages, une clé par image du clip), comme `VideoSampleClip.cs`, avec un test qui compare les octets du fichier.
  2. Écrire le monde et la cutscene : `Parallel(StartVideoSprite, PlayCameraTrack)`.
  3. Lancer le sample par `tools/run-launcher.ps1` du dépôt hôte, garder la capture hors dépôt, lire le journal.
- Validation : test de données vert ; journal sans erreur ; une capture prise quand la piste a éloigné la caméra de la position de l'entité vidéo montre le fond et les maillages devant. 🧪 tant que l'auteur ne l'a pas regardé.
- Commit : `feat(samples): show a video background with a camera track`

> Note (2026-11-30) : fait, 🧪 tant que l'auteur ne l'a pas regardé. `Projects/VideoCameraTrackSample` (sans DLL) : monde `CameraTrackWorld.world` (caméra perspective, quatre maillages = cube, pilier, dalle et sol, tous instances du modèle de boîte non éclairé copié de `PerspectiveCameraSample` avec de nouveaux identifiants, entité `clip` cachée au chargement, `placement` `view_background`, placée en (0, 0, 200) donc hors de tous les frustums de la piste), cutscene `play.cutscene` = `Repeat` infini de `Parallel(StartVideoSprite clip, PlayCameraTrack camera)` puis `Wait` 0,5 s, clip copié de `VideoSample`, README. Piste `Tracks/orbit.cameratrack` : 60 clés (une par image du clip, 15 par seconde, `step`), arc de 120 degrés à 9 unités et 3 de hauteur autour de (0, 1, 0), champ de vision 0,7, plage de profondeur 0,5 à 100 ; générée par `CasaEngine.Tests/Video/VideoCameraTrackSampleTrack.cs` (nombres à 5 décimales, octets stables). Tests de données : `VideoCameraTrackSampleDataTests` (13 : octets du clip et de la piste, pixels de la texture, une clé par image, la piste regarde la cible à chaque clé, plage de profondeur, caméra à la pose de la clé 0, vidéo cachée et hors frustum, références du catalogue, cutscene valide). `CutsceneSaveTests` : compteur des `.cutscene` du dépôt passé de 16 à 17 (le nouveau fichier passe aussi les tests de sauvegarde/rechargement sans perte). Lancement par `tools/run-launcher.ps1` (Launcher Debug, captures à 3 à 8 s, hors dépôt) : journal du Launcher sans erreur ni avertissement, stdout et stderr vides, code de sortie 0 ; les captures montrent le clip en fond avec des bandes noires, les maillages devant, la caméra qui a bougé entre deux captures (pose différente à 4 s et 5 s), le fond vidéo qui reste visible alors que l'entité vidéo est à 200 unités, et la couleur d'effacement pendant la pause entre deux tours. Validation : build `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur ; `dotnet test` 9060/9060 verts (9045 avant T4.1 : +13 tests du sample, +2 cas de théorie des fichiers `.cutscene` du dépôt pour la nouvelle cutscene). Reste : l'auteur regarde le sample.

> Note (2026-11-30) : l'auteur a regardé le sample lancé par `tools/run-launcher.ps1` et confirme : « Oui, c'est bon ». T4.1 passe en ✅.

### ✅ T4.2 — Validation globale

- Objectif : la validation globale, puis un vérificateur neuf.
- Étapes : builds, tests, samples `VideoSpriteSample` et `VideoSample`, contrôle de nommage commit par commit, ligne du tableau de `ai-agent/README.md` mise à jour.
- Validation : celle de la section « Validation globale ».
- Commit : `docs(tasks): close the video background and camera track plan`

> Note (2026-11-30) : fait. Vérificateur neuf : **CONFIRMED** sur les six points (fond vidéo, piste, composant, actions, non-régression, validation globale). Builds complets (`--no-incremental`) : `CasaEngine.MonoGame.sln` 0 erreur, 276 avertissements à `6086be07` comme à `44699e2b` ; `CasaEngine.Editor.MonoGame.sln` 0 erreur, 461 avertissements des deux côtés (seuls 10 CS8632 existants changent de numéro de ligne). `dotnet test` : 9060/9060, 0 ignoré. `VideoSpriteSample` et `VideoSample` relancés par `tools/run-launcher.ps1` : code 0, captures hors dépôt. Contrôle de nommage commit par commit sur `6086be07..44699e2b` avec un motif large : aucun nom de jeu ni de projet (seuls des faux positifs `field_of_view`). Deux remarques P4 du vérificateur, reportées : A1, un entier trop grand dans `frame` ou `frame_rate.numerator` lève `InvalidCastException` au lieu d'`InvalidDataException` (`CameraTrackAsset.cs:238`, `:333`) ; A2, `IsEnded` de la piste peut passer un `Update` après la fin de la vidéo si la caméra est mise à jour avant elle (la pose, elle, n'a pas de retard). T4.1 reste 🧪 jusqu'à ce que l'auteur regarde le sample.

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le chemin linéaire (ADR-0106) saute certains renderers (`DefaultViewPipeline.cs:57`, `:77-80`). Vérifier que le renderer de fond est vidé dans les deux chemins (le test HDR de T1.1 le prouve), sinon ⚠️. | T1.1 |
| O2 | Le motif large du contrôle de nommage est tenu par le dépôt hôte ; l'agent l'applique à chaque commit. | T1.2, T3.2, T4.2 |
| O3 | L'aperçu de l'éditeur rejoue en pas fixes de 1/60 s sans son (ADR-0138, ADR-0264 D4) : la piste y suit alors le temps du lecteur. À noter dans la doc, pas à corriger ici. | T3.2 |

## Hors périmètre

- L'édition des clés d'une piste dans l'éditeur.
- Une piste de `PictureOffset` ou d'autres propriétés de caméra.
- Plusieurs fonds par vue, ou un fond qui écrit la profondeur.
- Toute conversion propre à un jeu : elle reste dans l'outillage du jeu.
