# Plan agent IA — Couche de rendu des modèles d'arrière-plan

L'auteur a approuvé le plan et toutes les recommandations des points ouverts, confirmé la base `0a5d659dc` et donné l'ordre de lancement le 2026-12-17. L'[ADR-0340](../decisions/0340-background-mesh-render-layer.md) est `Proposed`.

Ce fichier doit être mis à jour pendant l'exécution : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Dans une scène 3D de style rétro, un décor peut se trouver plus près de la caméra qu'un acteur ou un effet sans devoir le cacher. Placer ces modèles en opt-in dans une couche `Background` commune aux modèles statiques et à squelette. Les dessiner dans un ordre de groupes explicite avant la géométrie normale, avec auto-occlusion à l'intérieur de chaque groupe mais sans laisser de Z au suivant ni au premier plan. Les effets et les ombres projetées en maillage continuent de tester la profondeur des acteurs et des accessoires normaux.

**Équivalent moderne :** l'[empilement de caméras URP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/manual/cameras-advanced.html) (« Clear Depth » en conservant la couleur), sans créer de seconde caméra CasaEngine. L'alternative [file Background](https://docs.unity.com/en-us/engine/6000.0/manual/cameras/built-in-rendering-order) avec [`ZWrite Off`](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-zwrite) ne préserve pas l'auto-occlusion. Pour l'ordre : [Unreal Translucency Sort Priority](https://dev.epicgames.com/documentation/en-us/unreal-engine/using-transparency-in-unreal-engine-materials#translucencysortpriority) et [Godot `render_priority`](https://docs.godotengine.org/en/stable/classes/class_material.html#class-material-property-render-priority) inspirent la priorité stricte ; le [`sorting_offset` de Godot](https://docs.godotengine.org/en/stable/classes/class_visualinstance3d.html#class-visualinstance3d-property-sorting-offset) décale, lui, la distance de tri et n'est pas retenu comme arbitre de groupe. Ces références inspirent l'ordre, pas les états GPU CasaEngine.

## État vérifié du dépôt (2026-12-17)

- `git status --short --branch` et `git log -4 --oneline --decorate` : arbre propre au départ ; `chantier/background-layer` créée au `main` local `0a5d659dc`. Le projet intégrateur épingle encore `f3f5a777e` ; confirmation de la base par l'auteur à l'approbation (A-15, O1).
- `CasaEngine/Framework/Materials/Runtime/MaterialBase.cs:12-18` : `RenderQueue` a `Opaque`, `AlphaTest`, `Transparent` et `Overlay` ; `RenderItem.Queue` vient du matériau compilé ou runtime (`CasaEngine/Framework/Rendering/Draw/RenderItem.cs:98-99`). Cet ordre ne suffit pas entre deux renderers : `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs:110-180` vide les renderers séparément, puis exécute le crochet après les opaques et avant la transparence commune ([ADR-0339](../decisions/0339-composite-the-editor-ground-grid-before-mesh-transparency.md)).
- Le statique instancie et classe des `RenderItem`, avec certains lots dessinés avant `ForwardRenderPipeline.Render` (`CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:453-551`). `CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs:26-33` ordonne les passes statiques `Shadow`, `SceneDepth`, `Sky`, `Opaque`, `Transparent`. `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:27-54` présente aussi un ciel avant le pipeline qu'il enveloppe. Une nouvelle couche ne doit ni tomber après les lots opaques ni être recouverte par un ciel exécuté tard.
- `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:334-382,654-736,859-863` : les masques et opaques écrivent la profondeur dans la passe couleur standard, les mélanges lisent la profondeur (`DepthRead`) ; `NearestLayer` et le fondu implicite peuvent écrire une profondeur avant la couleur. La profondeur de scène séparée exclut déjà les mélanges (`:512-576`). `CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs:30-38` : l'effet statique utilise la file transparente et `DepthRead`.
- `CasaEngine/Framework/Scene/Entities/Components/StaticModelSubMeshComponent.cs:78-100` : un sous-maillage généré retrouve le modèle statique propriétaire à la soumission. `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:458-490,541-549` soumet le modèle et lit la configuration. `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:936,988` écrit les deux types ; la vue statique ajoute une section de propriétés générique (`CasaEngine.Editor/Controls/ComponentEditors/StaticModelComponentEditor.cs:32-37`), et `CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorRegistry.cs:12-18` fournit le repli `SceneComponent` pour le modèle à squelette.
- `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:126` : la projection utilise la plage de profondeur de la caméra ; changer l'état du tampon ne change pas le clipping.
- `CasaEngine/Framework/Rendering/RenderPipeline.cs:509-565,1407` : le `Clear` matériel cible toute la surface selon le contrat retenu par le pipeline ; le backbuffer peut être partagé et `ClearDepthBuffer` peut demander de conserver le Z. La remise à zéro supplémentaire du fond doit être limitée au viewport/scissor de la vue ; elle ne doit pas annuler un contrat de conservation.
- `CasaEngine/Framework/Rendering/PostProcess/SsaoRenderer.cs:83-84` : le SSAO échantillonne la cible séparée `SceneDepth`. `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs:18-27,293-323` : l'éclat (lens flare) interroge le Z matériel lié à son créneau, et non la texture SSAO. `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackPass.cs:173-179,220-230` : [ADR-0288](../decisions/0288-a-game-effect-runs-as-a-full-screen-pass-with-a-history.md) et [ADR-0289](../decisions/0289-the-full-screen-pass-also-runs-on-a-view-drawn-into-its-own-target.md) lisent image et historique, sans entrée Z ni test de profondeur.
- `CasaEngine.Editor/Runtime/DebugTools/GridComponent.cs:249-271` : la grille 3D écrit et teste le Z dans le crochet. `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:102-113,448-458` et `GizmoTool/Gizmo.cs:1010-1035` : la sélection des entités teste sur CPU les boîtes du pool et prend l'intersection la plus proche ; les icônes ont leur chemin de sélection.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Écrire un plan et une ADR génériques ; ne pas lancer le chantier. |
| D2 | Couche opt-in commune aux modèles statiques et à squelette ; le fond est dessiné avant les modèles normaux et ne les occlut pas. Les effets conservent le test de profondeur existant contre les acteurs. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/background-layer`**, créée depuis `main`. Ne jamais committer sur `main`. Ne rien lancer sans résolution de O1, approbation des choix et ordre de lancement explicite.
- **Une seule tâche à la fois**, dans l'ordre ci-dessous. Passer de `⏳` à `🚧` au départ, puis à `✅`, `🧪` ou `⚠️` après validation, avec une courte note ; intégrer cette mise à jour au commit de la tâche. Ne jamais laisser de tâche en `🚧` en fin de session.
- **Un commit par tâche**, atomique et compilable, en anglais au format `type(area): summary`. Indexer fichier par fichier, jamais `git add -A` ni `git add .` ; ne pas indexer les modifications préexistantes de l'auteur. Vérifier le diff et le message avant chaque commit. Ne pousser ni fusionner.
- **Ne rien inventer.** Si un comportement nécessaire ou une décision manque, passer la tâche en `⚠️`, poser la question dans « Points ouverts » et s'arrêter. Si le build, le GPU réel ou la recette requise manque, laisser `🧪` et noter ce qui manque.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln` ou `dotnet build CasaEngine.Editor.MonoGame.sln` selon le périmètre) et tests `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` selon le périmètre. Lancer le sample avant clôture. Ce plan en français ; code, messages de commit, documentation technique et ADR en anglais.
- Rappel moteur : pas d'allocation en régime établi, de LINQ ni de closure dans les chemins chauds ; restaurer les états GPU temporaires ; séparation runtime/éditeur et sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : validé et committé.
- ⚠️ Blocked : erreur non résolue ou décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : succès ; les nouveaux cas GPU doivent tourner sur un vrai périphérique, pas simplement être sautés.
- Ouvrir la démo **Background Layer** via `CASAENGINE_START_DEMO` (voir [workflow des démos et compteurs](../engine/render-stats-demo-workflow.md)). Comparer `Default` et `Background` à caméra fixe, puis changer de vue. Vérifier dans l'éditeur le champ, la priorité, la grille, la sélection, l'annulation, la sauvegarde, la réouverture et le Play.
- T2.3 mesure séparément les coûts d'un fond à un et à deux groupes, avec un témoin sans fond ; aucun coût d'allocation supplémentaire en régime établi, aucun reset ou draw ajouté sans opt-in.

---

## Phase 0 — Données des composants

### ✅ T0.1 — Persister le choix sans modifier le modèle partagé

- Rôle : Executor. Modèle : Copilot `gpt-6.1-terra`.
- Objectif : fournir la donnée de couche, sans changer l'ordre de rendu dans cette tâche.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/StaticModelComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, nouveau type de couche dans `CasaEngine/Framework/Rendering/Models/`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, tests ciblés dans `CasaEngine.Tests/Scene/` et `CasaEngine.Tests/EditorServices/`.
- Étapes :
  1. Ajouter `RenderLayer` (`Default`, `Background`) et `BackgroundPriority` (entier signé 32 bits, défaut `0`) sur les deux composants. Copier les deux au clonage. Dans le `.world`/`.entity`, omettre `render_layer` pour `Default` ; écrire `"render_layer": "background"` sinon, et `background_priority` seulement si non nulle sur le fond. La priorité n'a aucun effet hors de `Background`. Ne pas modifier le `.model`, le `.staticModel`, le glTF ni le matériau partagé.
  2. Au chargement, l'absence de `render_layer` donne `Default` ; seules les chaînes exactes `default` et `background` sont admises si la clé est présente. Refuser toute autre valeur (dont `null`, chiffres et types JSON non chaînes) par `InvalidDataException` avec nom/type du composant, clé, valeur et choix attendus, comme `StaticSpriteComponent.ReadScreenTexelSnap` (`CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:413-422`). Appliquer le même refus explicite à un `background_priority` présent mais non entier ou hors plage ; ne pas le convertir par arrondi. Le lecteur accepte une priorité valide même si la couche est `Default` ; l'écrivain canonique l'omet dans ce cas.
- Validation : lecture ancienne, priorité zéro/positive/négative, aller-retour et clonage sur les deux types, retour à `Default` (aucune clé écrite), refus d'une chaîne inconnue, de `null`, d'une valeur numérique pour la couche et d'une priorité invalide. Vérifier que le chargement d'une entité invalide échoue sans la traiter comme `Default`. Deux instances du même modèle peuvent avoir des réglages différents. Build éditeur et tests ciblés.
- Résultat du 2026-12-17 : `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q` réussi (0 erreur, 607 avertissements) ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q --filter FullyQualifiedName~MeshRenderLayerSerializationTests` réussi (35/35). Les propriétés restent masquées dans l'inspecteur jusqu'à T2.1 ; aucun changement de rendu ni lancement de démo dans cette tâche de données.
- Commit : `feat(rendering): persist mesh render layers`

## Phase 1 — Composition par vue

### 🧪 T1.1 — Composer un groupe de fond avec un Z temporaire

- Rôle : Advanced Executor. Modèle : Copilot `gpt-6.2-sol`.
- Objectif : brancher les deux familles dans une phase commune ; établir la frontière entre le Z du fond et celui du premier plan.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/`, `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs`, `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs`, `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs`, `CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs`, `CasaEngine/Framework/Rendering/Draw/`, `CasaEngine.Tests/Rendering/`.
- Étapes :
  1. Propager couche et priorité à la soumission ; les sous-maillages générés les lisent sur le propriétaire. Conserver les surcharges et le chemin existants sans fond, sans détourner `MaterialBase.Queue`. Collecter le fond des deux familles avant le moindre draw couleur de maillage normal, y compris instancié. Ciel/fond de vue sous la phase, une seule fois ; puis opaques/masques normaux, crochet ADR-0339 et transparence normale. Conserver les autres étapes HDR et UI. Un flush direct d'une famille honore la même frontière s'il dispose d'une surface compatible ; pas de garantie globale pour un pipeline qui contourne la coordination.
  2. Sur un Z initialement vierge, dessiner les opaques/masques avec test et écriture et les transparents ensuite avec `DepthRead`, sans changer mélange, couverture, frustum ou clipping. Après le groupe, remettre le Z à la valeur de fond (1), sans écrire couleur ni stencil, avant toute géométrie normale. Sur une surface partagée, préférer un draw de reset sans écriture couleur, limité à l'intersection viewport/scissor de la vue ; n'utiliser `Clear(DepthBuffer)` que si la vue possède toute la surface et si le backend conserve couleur et stencil. Ne pas toucher au contrat des clears existants. Pour cette première version, refuser explicitement le fond sur une vue qui doit conserver son Z ou dont la surface n'a pas d'attachement profondeur ; valider avant le premier draw du fond, sans repli silencieux. L'état GPU et les files sont restaurés/nettoyés même sur erreur.
- Validation : cas rouges puis verts pour fond statique/acteur à squelette et l'inverse, permuter les renderers et placer un acteur plus loin que le fond. Dans **un seul draw** de fond opaque, faire se recouvrir deux parties à profondeurs distinctes ; inverser l'ordre des indices et obtenir les mêmes pixels (la partie proche gagne ; `None` échoue). Tester le masque cutout, le ciel sous le fond, les plans proche/lointain, l'ordre en `Legacy` et `LinearHdr`, et le refus explicite des vues non compatibles. Tester une vue tamponnée et deux vues partageant une surface : pixels sentinelles couleur/Z/stencil avant/après hors du rectangle du reset, couleur et stencil conservés dans le rectangle, Z vierge pour les dessins suivants, aucune fuite de soumissions. Tester le reset indépendamment du clear initial déjà présent ; ne pas prendre un clear plein backbuffer pour un reset borné.
- Résultat du 2026-12-17 : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q` et `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q` réussis. Huit tests GPU DesktopGL réussis, aucun ignoré, dont les témoins d'ordre et de refus en échec avant la composition. Les sondes vérifient le reset en écrivant le Z sentinelle par un draw, sans dépendre du clear de vue. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q` n'est pas stable dans la configuration par défaut : selon le passage, un test d'allocation physique ou deux tests (allocation et délai audio) échouent ; les trois réussissent ensemble en isolation. La suite passe à 13 019/13 019 avec `DOTNET_TieredCompilation=0` et `--no-build` ; la base `4dba79cb1` passe à 13 011/13 011 avec la configuration par défaut. La cause des échecs intermittents n'est pas établie ; la validation de la suite complète par défaut reste ouverte.
- Commit : `feat(rendering): isolate background depth before foreground meshes`

### ✅ T1.2 — Ordonner les groupes de fond par priorité stricte

- Rôle : Advanced Executor. Modèle : Copilot `gpt-6.2-sol`.
- Objectif : faire composer chaque valeur de priorité en bloc, sans Z hérité du groupe précédent.
- Fichiers : point de collecte et de composition de T1.1 dans `CasaEngine/Framework/Rendering/`, tests dans `CasaEngine.Tests/Rendering/`.
- Étapes : trier par `BackgroundPriority` croissante ; plus haut = plus tard, sans tenir compte de la distance entre groupes. Réutiliser le reset de T1.1 à chaque frontière et après le dernier groupe. À priorité égale, les composants partagent leur Z ; dessiner opaques/masques d'abord, puis les transparents triés de l'arrière vers l'avant par centre dans la vue, départagés par l'ordre de soumission et de primitive. Réutiliser les buffers et les états, sans réintroduire le fond dans les lots normaux. Pas de tri par triangle : les transparences d'un même groupe peuvent encore s'interpénétrer.
- Validation : deux fonds statique/à squelette se recouvrent ; déplacer la caméra pour inverser l'ordre des centres, puis permuter les priorités : le groupe dessiné et visible au-dessus change uniquement avec la priorité. Vérifier qu'un fond haut plus éloigné n'est pas rejeté par le Z du bas, qu'une découpe au groupe haut révèle le bas, qu'un mélange au groupe haut utilise la couleur du bas et qu'à priorité égale l'auto-occlusion reste vraie. Cas rouge si l'on retire le reset entre groupes ou si l'on trie par la seule distance.
- Résultat du 2026-12-17 : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q` et `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q` réussis. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q --filter "FullyQualifiedName~BackgroundMeshGpuTests|FullyQualifiedName~ViewTransparentQueueTests"` : 16/16, dont 11 cas sur GPU réel, aucun ignoré. Les trois nouveaux témoins GPU échouent sans reset intermédiaire ou avec un tri par distance seul. La suite complète (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q --no-build`) donne 13 022 réussites et un échec déjà signalé en T1.1 (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`) ; la vérification globale reste à T2.4.
- Commit : `feat(rendering): order background depth groups by priority`

### ✅ T1.3 — Borner les contributions à la profondeur et aux ombres

- Rôle : Advanced Executor. Modèle : Copilot `gpt-6.2-sol`.
- Objectif : isoler le fond des consommateurs de profondeur du premier plan sans changer leurs états.
- Fichiers : renderers de T1.1 ; passes `CasaEngine/Framework/Rendering/Draw/` ; tests dans `CasaEngine.Tests/Rendering/`.
- Étapes :
  1. Le fond ne participe qu'à sa phase couleur, donc jamais à la file transparente normale ni à `NearestLayer` (explicite ou fondu implicite), à la cible `SceneDepth` ou à l'atlas d'ombres. Pas de réception d'ombres dynamiques d'atlas pour le fond ni de lecture d'un atlas périmé ; conserver l'éclairage ordinaire et l'ombrage inclus dans les matériaux. Les casters normaux, dont les casters à squelette retenus, sont inchangés.
  2. Le SSAO considère un pixel de fond sans géométrie normale comme vide : ni occlusion produite par le fond, ni ombre de contact avec le sol de fond. Les lens flares ne sont plus occultés par le fond, mais restent occultés par les opaques normaux. Les passes de feedback image/historique d'ADR-0288/0289 n'ont pas d'entrée Z ni de changement de contrat.
- Validation : front/derrière acteur et derrière fond hors acteur, sonder des effets additifs, disques soustractifs et particules avec `depth_test` actif : le fond ne rejette aucun fragment, l'acteur proche continue d'en rejeter. Vérifier le disque sans conflit de Z avec le sol de fond. Comparer les chemins avec/sans `NearestLayer` et fondu, et l'atlas normal avec un fond qui serait caster en `Default`. En HDR avec SSAO actif, sonder le sentinel `SceneDepthPrepass.BackgroundDepth` sur un pixel de fond, l'absence d'AO de contact fond/acteur et un contact normal témoin qui assombrit encore. Placer un éclat derrière un fond couvrant toute sa sonde et un autre derrière un acteur : après le délai de requête et le fondu, seul le premier reste visible ; vérifier `Legacy` et `LinearHdr`. Relancer les tests de feedback existants.
- Résultat du 2026-12-17 : builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` réussis (`dotnet build … --nologo -v:q`, 0 erreur chacun). Les tests ciblés (`BackgroundMeshGpuTests`, `ScreenFeedback`, `SkinnedMeshNearestLayerGpuTests`, `SsaoGpuTests`, `LensFlareRendererGpuTests`) passent à 126/126, aucun ignoré, dont les cinq nouveaux cas GPU. Le témoin rouge a montré qu'une surcharge par instance statique pouvait réactiver l'atlas précédent ; le fond neutralise désormais ces paramètres après la surcharge, sans changer le premier plan. La suite complète (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q --no-build`) donne 13 027 réussites et un seul échec, `WalkMeshStep_DoesNotAllocate`, qui réussit isolément ; les trois intermittences signalées en T1.1/T1.2 ne se reproduisent pas sur ce passage. La validation globale reste à T2.4.
- Commit : `feat(rendering): keep background depth out of foreground consumers`

## Phase 2 — Édition et validation

### ✅ T2.1 — Rendre la couche éditable

- Rôle : Executor. Modèle : Copilot `gpt-6.1-terra`.
- Objectif : exposer `Render Layer` (`Default` / `Background`) et `Background Priority` dans l'inspecteur des deux modèles, avec effet immédiat.
- Fichiers : `CasaEngine.Editor/Controls/ComponentEditors/`, `CasaEngine.Tests/Editor/GridCompositingGpuTests.cs`, tests ciblés dans `CasaEngine.Tests/Editor/`, `docs/engine/materials-workflow.md`.
- Étapes : réutiliser les éditeurs d'enum/entier et l'historique ; indiquer que la priorité sert seulement au fond et ne pas la dupliquer dans les sous-maillages générés. Garder la grille 3D au crochet ADR-0339 : elle apparaît par-dessus le fond et est encore masquée localement par un opaque normal plus proche ; la grille 2D reste inchangée. Garder la sélection CPU existante : un fond dont la boîte est plus proche peut gagner le clic même si l'acteur est visuellement devant ; la hiérarchie permet de sélectionner l'acteur. Ni relire le GPU ni changer la priorité des icônes ou les modificateurs de sélection. Documenter en anglais ces règles, le JSON, le Z et les disques soustractifs qui ne se comparent plus au sol de fond.
- Validation : édition sur les deux modèles, annulation/rétablissement, sauvegarde/réouverture et Play sans réimport. Témoin GPU grille : pixel de ligne derrière le fond visible avec `Background` mais caché avec `Default`, et caché par un opaque normal plus proche dans les deux cas ; conserver le cas derrière/devant une transparence. Recette de clic : deux boîtes alignées, cliquer la zone de recouvrement (fond plus proche sélectionné), une zone acteur seul (acteur sélectionné), puis sélectionner l'acteur par la hiérarchie ; même résultat du clic avant/après basculement de couche. Build éditeur et tests ciblés.
- Résultat du 2026-12-17 : `dotnet build CasaEngine.Editor.MonoGame.sln --nologo -v:q -clp:ErrorsOnly` réussi (0 erreur) ; tests ciblés (`ComponentEditorInspectorTests`, `GridCompositingGpuTests`, `MeshRenderLayerSerializationTests`, `BackgroundMeshGpuTests`) : 60/60, aucun ignoré, dont le témoin de la grille sur GPU et le cas de transparence existant. Dans une copie locale de `SkinnedAnimationSample`, les deux champs ont été modifiés dans l'inspecteur (priorités statique −4 et squelette 7), annulés, rétablis, sauvegardés puis relus à la réouverture. Play a démarré sans réimport. Les mêmes clics sur recouvrement et acteur seul ont sélectionné respectivement le fond et l'acteur dans les deux modes ; le clic dans la hiérarchie a sélectionné l'acteur. Captures gardées hors dépôt ; fenêtres fermées. Suite complète non lancée (T2.4).
- Commit : `feat(editor): expose mesh render layer in the inspector`

### 🧪 T2.2 — Ajouter la démo comparative

- Rôle : Executor. Modèle : Copilot `gpt-6.1-terra`.
- Objectif : montrer l'effet de la couche à caméra fixe, avec des objets génériques et sans assets externes.
- Fichiers : nouveau sample dans `CasaEngine.Demos/Demos/`, `CasaEngine.Demos/DemosGame.cs`.
- Étapes : ajouter deux fonds superposés à priorités distinctes dont une dalle, un acteur, deux effets maillés dont un disque soustractif, et un émetteur de particules avec test Z. Permettre le basculement du fond entre `Default` et `Background` et la comparaison d'un et de deux groupes. Rendre visible à la fois le fragment qui traverse le fond et le fragment qui reste masqué par l'acteur.
- Validation : construire et lancer la démo ; noter les résultats des modes et du basculement de priorité. Laisser `🧪` si la recette visuelle attend l'auteur.
- Résultat du 2026-12-17 : `dotnet build CasaEngine.MonoGame.sln --nologo -v:q -clp:ErrorsOnly` réussi (0 erreur) ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --nologo -v:q --filter FullyQualifiedName~BackgroundMeshGpuTests` réussi (16/16, aucun ignoré). Dans la démo, Default masque acteur et effets derrière la dalle ; Background les montre et l'acteur masque les effets. Avec deux groupes, le panneau plus éloigné couvre la dalle si sa priorité est supérieure ; en un groupe ou priorité inversée, la dalle le masque. Basculements au clavier et orbite essayés ; captures comparatives avant/après orbite hors dépôt, fenêtres fermées. Recette visuelle de l'auteur attendue.
- Commit : `test(demos): add a background layer comparison scene`

### ✅ T2.3 — Mesurer le coût du Z temporaire

- Rôle : Advanced Executor. Modèle : Copilot `gpt-6.2-sol`.
- Objectif : isoler le coût du tri et des resets Z supplémentaires, sans instrumentation permanente du chemin chaud.
- Sources : démo de T2.2, compteurs `RenderStats` et [workflow de mesure](../engine/render-stats-demo-workflow.md).
- Étapes : mêmes machine, scène, réglages et résolution, Release, sans synchronisation verticale, 120 images d'échauffement puis 600 par cas ; relever allocations du fil de rendu, CPU du flush et temps de frame (médiane/p95), `DrawCalls`, `StateChanges`, nombre de resets et de cibles. Mesurer sans fond sur la base et la version finale, puis un groupe et deux groupes sur la version finale, pour une vue directe partagée et une vue tamponnée. Comparer sur le même montage à la variante `None` instrumentée localement, sans la livrer ni lui attribuer une image équivalente. Si un chronométrage GPU est disponible, mesurer le coût des resets GPU ; sinon identifier explicitement le temps de frame comme mesure indirecte.
- Validation : aucun octet supplémentaire en régime établi ; sans fond aucun draw/reset ajouté ni régression CPU reproductible non expliquée. Avec fond, pas de cible supplémentaire, une seule soumission couleur par primitive (hors passes propres au matériau), un reset par groupe rendu et au plus un reset d'entrée si nécessaire. Documenter l'écart de coût par rapport à `None` et toute contrainte backend, puis soumettre à l'auteur si le reset borné n'est pas fiable ou si le coût mesuré remet en cause le choix.
- Résultat du 2026-12-17 : démo **Background Layer** à caméra fixe, base `0a5d659dc` et branche `e34737096`, même scène en Release/Legacy sur Windows (Ryzen 9 9900X, Radeon RX 9060 XT, DesktopGL 4.6). Fenêtre 1024 × 768, vue 800 × 600 avec vue témoin voisine ; scénario tamponné au même format de profondeur, présenté sans mise à l'échelle. VSync désactivée (`SDL_GL_GetSwapInterval = 0`), boucle sans limite de cadence, simulation avancée de 1/60 s par mise à jour. Trois séries de 120 images d'échauffement et 600 images mesurées par case, en alternant l'ordre des passages ; temps ci-dessous sur les 1 800 échantillons par case. `None` garde la collecte, le tri et les dessins de fond, mais désactive leur Z et supprime leurs resets ; l'image n'est pas équivalente.

  | Vue | Cas | CPU flush méd./p95 (µs) | Image méd./p95 (µs) | `DrawCalls` | `StateChanges` | Resets | Cibles actives au flush |
  |---|---|---:|---:|---:|---:|---:|---:|
  | Partagée | Base sans fond | 36,4 / 46,0 | 366,8 / 521,9 | 6 | 7 | 0 | 0 |
  | Partagée | Branche sans fond | 36,1 / 45,8 | 371,8 / 513,9 | 6 | 7 | 0 | 0 |
  | Partagée | 1 groupe, `None` | 41,7 / 49,5 | 366,0 / 485,1 | 6 | 8 | 0 | 0 |
  | Partagée | 1 groupe, Z temporaire | 48,0 / 57,6 | 431,6 / 545,5 | 8 | 8 | 2 | 0 |
  | Partagée | 2 groupes, `None` | 45,6 / 56,1 | 372,4 / 525,3 | 6 | 9 | 0 | 0 |
  | Partagée | 2 groupes, Z temporaire | 52,7 / 59,7 | 461,4 / 558,8 | 9 | 9 | 3 | 0 |
  | Tamponnée | Base sans fond | 42,8 / 58,3 | 401,0 / 549,8 | 6 | 7 | 0 | 1 |
  | Tamponnée | Branche sans fond | 41,7 / 55,1 | 391,7 / 544,0 | 6 | 7 | 0 | 1 |
  | Tamponnée | 1 groupe, `None` | 49,4 / 61,7 | 393,0 / 567,2 | 6 | 8 | 0 | 1 |
  | Tamponnée | 1 groupe, Z temporaire | 54,4 / 64,0 | 452,8 / 554,8 | 8 | 8 | 2 | 1 |
  | Tamponnée | 2 groupes, `None` | 50,5 / 60,2 | 382,0 / 510,1 | 6 | 9 | 0 | 1 |
  | Tamponnée | 2 groupes, Z temporaire | 59,9 / 71,2 | 484,0 / 598,0 | 9 | 9 | 3 | 1 |

  - Aucun octet supplémentaire : sur chaque image mesurée, 3 752 octets alloués sur le fil de rendu pendant `Draw`, dont 1 000 au flush, dans tous les cas, base incluse. Sans opt-in, pas de régression CPU reproductible entre les séries. Les deux primitives de fond ont chacune exactement un draw couleur ; les seuls draws supplémentaires sont les resets (un à l'entrée, un après chaque groupe). Aucun changement de cible au flush ; sur l'image entière, 0 liaison en partagé, 2 en tamponné, quel que soit le cas. `StateChanges` est le compteur moteur et ne compte pas les affectations GPU faites directement par le reset.
  - Face à `None`, sur les médianes, le Z temporaire ajoute 5,0 à 9,4 µs au flush et 59,8 à 102,0 µs à l'intervalle entre images (mesure indirecte, présentation et mise à jour comprises). Le tri des deux primitives reste à 0,2 µs de médiane. Mesure GPU séparée (600 images par cas), somme des intervalles OpenGL `GL_TIMESTAMP` autour des seuls resets, lecture après le dernier échantillon : médiane/p95 de 4,12/4,36 µs et 21,84/28,72 µs (partagée, 1 et 2 groupes), 3,96/4,20 µs et 22,40/28,16 µs (tamponnée). Certains intervalles sont sous la granularité observée du chronomètre ; ces chiffres ne mesurent pas le coût GPU de toute la scène et ne se généralisent pas aux autres pilotes ou résolutions. Le reset borné reste nécessaire sur la surface partagée ; pas de signal remettant ce choix en cause sur le montage mesuré.
  - `dotnet build CasaEngine.MonoGame.sln -c Release --nologo -v:q -clp:ErrorsOnly` réussi sur la branche sans sonde (0 erreur) ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Release --nologo -v:q --filter FullyQualifiedName~BackgroundMeshGpuTests` : 16/16 sur GPU réel, aucun ignoré, dont les sentinelles hors viewport/scissor. Suite complète non lancée (T2.4). Fenêtres fermées ; séries brutes et instrumentation temporaire hors dépôt, sous `orca-wave1/bg-t23`.
- Commit : `docs(tasks): measure background depth isolation cost`

### ⏳ T2.4 — Vérifier indépendamment le rendu et la compatibilité

- Rôle : Verifier. Modèle : Claude Opus.
- Objectif : comparer à la base et contrôler que la feature ne dépend pas de l'ordre des renderers ni d'un réglage particulier de caméra.
- Sources : diff du chantier, cas rouges/verts, démo et [ADR-0340](../decisions/0340-background-mesh-render-layer.md).
- Étapes : relire les chemins de profondeur et d'ombres, rejouer les témoins GPU et la démo, vérifier les mesures et la compatibilité des assets sans clé ; consigner les constats et toute recette encore manquante. Ne pas accepter l'ADR ni intégrer la branche au nom de l'auteur.
- Validation : preuves de la validation globale, y compris ancien comportement sans opt-in et comparaison graphique avec l'éditeur.
- Commit : `docs(tasks): record background layer verification`

---

## Points ouverts

| Réf | Sujet et recommandation à approuver | Tâches concernées |
|---|---|---|
| O1 | Confirmer la base réelle vu l'écart de pointeur. Recommandé : approuver explicitement le `main` local `0a5d659dc` (contient ADR-0339), puis traiter l'intégration séparément. Ne pas partir du pointeur `f3f5a777e` ni changer de base sans arbitrage. **Décidé : recommandation acceptée, 2026-12-17.** | Toutes |
| O2 | Porter la donnée sur le matériau, le modèle importé ou le composant ? Recommandé : `render_layer` et `background_priority` par composant, persistés avec l'entité/le monde, sans override de matériau ou de glTF. **Décidé : recommandation acceptée, 2026-12-17.** | T0.1, T2.1 |
| O3 | Utiliser `None` et trier, ou tester/écrire puis réinitialiser le Z ? Recommandé : le Z temporaire. `None` ne coûte pas de reset mais même le tri par centre ne peut pas empêcher des triangles éloignés de recouvrir des triangles proches dans un seul draw. Le Z temporaire préserve les opaques/masques ; il coûte des resets bornés et demande un attachement Z. Accepter le refus explicite des vues qui conservent leur Z ou n'en ont pas ; une cible dédiée supplémentaire peut isoler un fond dans un autre chantier si ce support devient nécessaire. **Décidé : recommandation acceptée, 2026-12-17.** | T1.1, T2.3 |
| O4 | Garder seulement le tri par distance ou garantir des groupes ? Recommandé : priorité entière stricte ; ni le centre du maillage ni un décalage de tri ne garantit l'ordre autour d'une caméra mobile. Remettre le Z à zéro au sens logique (valeur de fond 1) entre groupes, ou un groupe proche pourrait masquer le groupe qui doit recouvrir sa couleur. **Décidé : recommandation acceptée, 2026-12-17.** | T0.1, T1.2 |
| O5 | Consommateurs du Z ? Recommandé : exclure fond et atlas l'un de l'autre, laisser le SSAO sans contact de fond et les éclats non bloqués par le fond ; le premier plan continue de nourrir ces passes. Aucun changement du feedback image/historique. **Décidé : recommandation acceptée, 2026-12-17.** | T1.3 |
| O6 | Grille et picking ? Recommandé : grille 3D au-dessus du fond, testée contre l'opaque normal ; conserver le clic CPU par proximité, et documenter la sélection de l'acteur par la hiérarchie si le fond gagne. **Décidé : recommandation acceptée, 2026-12-17.** | T2.1 |

## Hors périmètre

- Changer le format des modèles ou des VFX, reproduire un tri par triangle, ajouter une cible de fond dédiée, modifier les plans caméra, le picking GPU ou les règles d'ombres/teintes des modèles normaux.
- Migrer des mondes existants, adapter un pipeline de vue personnalisé ou une vue à profondeur conservée, fusionner ou publier le chantier.
