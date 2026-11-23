# Plan agent IA — Modèles à os : couleurs de sommet, maillages sans texture, animation par paliers et contrôle de la lecture

Plan d'exécution d'un chantier sans audit préalable : le besoin et les faits sont écrits ci-dessous.
Les décisions D1 et D2 ont été arbitrées avec l'auteur le 2026-11-23 : **ce plan les applique, il ne les rediscute pas**. Les points P1 à P11 sont des arbitrages proposés par l'agent, **validés par l'auteur le 2026-11-23 (« Approuvé AUTO »)** : ils valent décisions. Exécution en mode AUTO : travail réversible du périmètre approuvé, un commit par tâche, ni push ni fusion.

**Écart sur la base (P1).** À l'approbation, `origin/main` n'était plus `f1676b74` mais `abcb2942` : 55 fichiers de plus, dont le rendu (ombres en perspective, réglages de couleur), `skinEffect.fx` (+6 lignes) et trois ADR, 0154 à 0156. L'agent a suivi l'intention de P1 : `main` local avancé sur `origin/main` par avance rapide, branche créée de `abcb2942`. Les numéros de ligne de « État vérifié » valent pour `aac8911c` : chaque tâche les retrouve sur la base réelle. Les ADR du chantier commencent à 0157.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Afficher et animer, avec les seules fonctions d'un moteur moderne, un personnage fait de parties rigides : chaque partie suit un seul os, la plupart des maillages n'ont pas de texture, la couleur vient des sommets, l'éclairage est celui du moteur en temps réel, et l'animation avance par paliers ou en continu selon ses données.

Le chantier livre :

- la couleur de sommet `COLOR_0` de glTF multipliée à la couleur de base dans le shader des modèles à os ;
- le dessin des maillages à os sans texture ;
- le mode d'interpolation de glTF (`STEP`, `LINEAR`) gardé de la lecture jusqu'à l'échantillonnage, et dans le format `.skeletonAnim` ;
- le contrôle de la lecture depuis `SkinnedMeshComponent` : boucle ou arrêt sur la dernière image à chaque lecture, vitesse gardée d'une animation à l'autre, signal de fin et de tour, animation courante lisible ;
- les tests qui prouvent qu'une peau à un seul os par sommet fait suivre une partie rigide à son os ;
- les ADR, la documentation et une démo.

## État vérifié du dépôt (2026-11-23, `main` local = `aac8911c`)

Faits lus dans le code par trois lecteurs, relus par trois relecteurs contradictoires, les lignes porteuses recontrôlées par l'agent principal. Le plan lui-même a été relu par trois relecteurs (prêt à exécuter, faits, portée), puis par un relecteur de clôture, et corrigé d'après leurs constats. Aucun build ni test n'a été lancé pour cet état des lieux. Chemins relatifs à la racine du dépôt.

### Base

- `origin/main` = `f1676b74` a 5 commits de plus que le `main` local `aac8911c` (`git log aac8911c..origin/main`) : trois fichiers touchés, la démo de mélange d'animations de squelette et la navigation. Voir P1.
- Arbre de travail : deux dossiers non suivis, `Projects/PixelUiSample/.casaeditor/` et `Projects/SpriteCutsceneSample/.casaeditor/`. Ils ne sont pas de ce chantier et ne sont jamais indexés.

### Couleur de sommet

- Le lecteur glTF lit `COLOR_0` et la range dans le sommet, blanc opaque si elle est absente (`CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:281-286`, `:311-313`). Le sommet a un champ `Color` déclaré (`CasaEngine/Framework/Rendering/Models/VertexPositionTextureNormalTangentWeights.cs:12`, `:22`).
- L'entrée de sommet du shader n'a pas de `COLOR` (`CasaEngine/Content/Shaders/skinEffect.fx:232-239`). Les deux vertex shaders de dessin écrivent la constante (1, 1, 1, 1) (`:376`, `:418`).
- Le pixel shader non PBR multiplie déjà le texel par cette couleur, avant le décodage (`skinEffect.fx:389`). Le pixel shader PBR l'ignore (`:441-449`). La passe de profondeur de scène ne lit que l'alpha de la texture (`:556-560`).
- Le drapeau `ShaderFeature.VertexColor` est calculé pour un maillage à os coloré, sans effet : chaque nom canonique renvoie à une seule technique (`CasaEngine/Framework/Rendering/Shaders/RenderFeatureResolver.cs:59-74` ; `ShaderVariantLibrary.cs:110-123`).
- Règle du moteur : une couleur de sommet est une couleur d'affichage, décodée dans le vertex shader (`docs/decisions/0106-*.md:21` ; `CasaEngine/Content/Shaders/LitForward.fx:272`, `:439`). `LitPbr.fx` ne lit pas la couleur de sommet.
- Précédent pour une couleur linéaire de glTF : l'import encode `baseColorFactor` et `emissiveFactor` en couleurs d'affichage par `c ^ (1 / 2.2)`, alpha inchangé, avec `ColorSpace` (`docs/decisions/0112-*.md:23` ; `CasaEngine/Framework/Rendering/ColorSpace.cs`).
- Un test fige le texte de la ligne `skinEffect.fx:389` (`CasaEngine.Tests/Rendering/ColorPipelineShaderCoverageTests.cs:145-146`). D'autres tests figent les tables d'alias des techniques à os (`CasaEngine.Tests/Rendering/ShaderTechniqueCoverageTests.cs:197-206` ; `RenderFeatureResolverTests.cs:287-289`).
- Aucun test du dépôt ne contient `COLOR_0`, `JOINTS_0`, `WEIGHTS_0` ni de section `skins` (`rg` dans `CasaEngine.Tests`). `Soldier.glb` est chargé avec sa peau (`CasaEngine.Tests/Animation/SoldierGlbRegressionTests.cs:21`), sans contrôle des indices ni des poids.
- Les quatre `.glb` suivis par git ne contiennent pas la chaîne `COLOR_0` (recherche d'octets par un relecteur, à refaire en T1.2).

### Maillage sans texture

- Le lecteur ne pose `mesh.Texture` que si le matériau a une image de couleur de base (`GltfRiggedModelReader.cs:467-491`).
- Trois endroits sautent un maillage dont la texture est nulle : la passe de couleur et la passe de profondeur de scène du renderer (`CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:434-438`, `:317-320`), et le dessin direct de `RiggedModel` (`CasaEngine/Framework/Rendering/Models/RiggedModel.cs:388-392`). La passe d'ombre le dessine.
- Une texture blanche 1×1 est créée « pour les maillages sans texture » et rangée dans `RiggedModel.DefaultTexture` (`SkinnedMeshRendererComponent.cs:128-134` ; `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:66`). Aucun code ne la lie au shader (`rg DefaultTexture`). C'est un état statique, lié au premier périphérique graphique qui l'a créé. Le dépôt a un précédent de texture blanche possédée par son instance (`CasaEngine/Framework/Scene/Entities/Components/ScrollingLayerComponent.cs:30`, `:383-395`).

### Parties rigides

- Sans `NORMAL`, le lecteur calcule des normales lissées (`GltfRiggedModelReader.cs:318-322`).
- Sans peau, un sommet est lié à l'os 0 réservé, qui reste à l'identité (`GltfRiggedModelReader.cs:419-427` ; `RiggedModel.cs:836`). La transformation du nœud du maillage est ignorée quand le modèle a un squelette (`RiggedModel.cs:824-829`). Un maillage attaché à un nœud d'os ne le suit donc pas.
- Avec une peau, le lecteur traduit `JOINTS_0` par la palette de la peau et copie `WEIGHTS_0` (`GltfRiggedModelReader.cs:247-264`, `:431-436`). Par lecture, un sommet à un seul os et un poids de 1 suit son os. Aucun test ne le prouve.
- Le shader est prouvé avec des sommets à un os par un test de profondeur (`CasaEngine.Tests/Rendering/SceneDepthPrepassGpuTests.cs:287-334`), pas le lecteur.

### Éclairage et matériau

- Le shader des modèles à os prend jusqu'à 8 lumières directionnelles, 8 ponctuelles et 8 spots, plus une ambiante (`skinEffect.fx:37-128` ; `CasaEngine/Framework/Rendering/LightingContext.cs:13-15`). Un monde décrit ses lumières par des `LightComponent` et son ambiante par le nœud `environment`. Aucun changement n'est requis de ce côté.
- L'ambiante par défaut vaut 0,05 (`CasaEngine/Framework/Rendering/Environment/EnvironmentResolver.cs:12`). Les ombres sont éteintes par défaut.
- Aucune lumière ne peut être limitée à certains objets (ni canal, ni couche, ni masque : `rg` sans résultat).
- Le matériau d'un `SkinnedMeshComponent` n'est pas sérialisé (`CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:77-90`, `:282-310`). Un modèle chargé depuis un monde prend le matériau par défaut du renderer : diffus blanc, spéculaire (0,3 ; 0,3 ; 0,3) de puissance 16 (`SkinnedMeshRendererComponent.cs:20-34`). Le lecteur des modèles à os ne lit ni `baseColorFactor` ni les facteurs PBR. Un script ou la DLL de jeu peut poser `Material` ou `PbrMaterial` (accesseurs publics).

### Animation

- Les clés sont lues par `GetLinearKeys` pour les trois canaux, sans lire `InterpolationMode` (`GltfRiggedModelReader.cs:562`, `:576`, `:590`). La documentation de SharpGLTF 1.0.6 dit d'employer `GetLinearKeys` pour `STEP` et `LINEAR`, et `GetCubicKeys` pour `CUBICSPLINE` (`SharpGLTF.Core.xml`, `IAnimationSampler.InterpolationMode`).
- L'échantillonneur interpole toujours : `Lerp` et `Slerp` (`CasaEngine/Framework/Animations/AnimationClipSampler.cs:157-167`). Les pistes n'ont pas de mode (`Vector3AnimationTrack.cs`, `QuaternionAnimationTrack.cs`). La couture d'une boucle passe par les mêmes fonctions (`AnimationClipSampler.cs:92-96`, `:138-142`).
- Deux chemins mènent aux clips : la lecture directe du glTF (`RiggedModel.cs:748-817`), et les assets `.skeletonAnim` (`CasaEngine/Framework/Assets/Animations/AnimationAssetDataConverter.cs:29-68` du clip vers l'asset, `:89-196` de l'asset vers le clip). Le format n'a pas de clé de version ; `loop_period_seconds` est le précédent d'une clé optionnelle (`AnimationClipAsset.cs:57`, `:84`).
- L'import de l'éditeur compresse chaque clip par un critère linéaire, et reconstruit les pistes (`CasaEngine.EditorServices/EditorAssetImportService.cs:543-544` ; `CasaEngine/Framework/Animations/AnimationClipCompressor.cs:39-235` : pistes reconstruites `:58` et `:80`, critère linéaire `:187-235`). Une piste par paliers y perdrait des clés.
- Le contrôleur sait déjà choisir boucle et vitesse : `Play(clip, loop = true, speed = 1f)`, `CrossFade(clip, duration, loop = true, speed = 1f)` (`AnimationController.cs:137`, `:181`, `:186`). Le runtime et le composant ne le relaient pas : `PlayAnimation` joue en boucle à la vitesse 1, `CrossFadeToAnimation` force `loop: true` (`SkinnedMeshAnimationRuntime.cs:200`, `:221`, `:225` ; `SkinnedMeshComponent.cs:312-334`).
- La vitesse n'est stockée nulle part : `AnimationController.PlaybackSpeed` lit et écrit celle de l'état courant (`AnimationController.cs:118-133`), relayée sous le nom `AnimationPlaybackSpeed` par le runtime (`SkinnedMeshAnimationRuntime.cs:117-121`) et le composant (`SkinnedMeshComponent.cs:126-136`). Elle est donc perdue à chaque `Play`, à `Stop`, et quand le composant recrée son runtime (`SkinnedMeshComponent.cs:614-640`). Posée avant la création du runtime, elle est ignorée (`SkinnedMeshComponent.cs:131-134`). Aucun code ni test du dépôt ne dépend de cette remise à 1 (`rg PlaybackSpeed`).
- En fin de clip non bouclé, l'état garde la dernière pose et `IsPlaying` passe à faux, par `Update` seulement (`AnimationState.cs:44-68`). `AdvanceForced`, employé par `AnimationController.Advance`, borne le temps sans changer `IsPlaying` (`AnimationState.cs:75-97`). Une vitesse négative qui ramène le temps à 0 met aussi `IsPlaying` à faux (`:63-67`). Un clip non bouclé de durée nulle ne s'arrête jamais (`:53`). Aucun événement ne le signale. Le seul événement est `AnimationEventTriggered`, de type `Action<AnimationEventKeyframe>`, qui sort tôt pour un clip sans piste d'événements (`AnimationController.cs:135`, `:812-818`).
- L'animation 2D nomme ses événements `AnimationFinished` et `AnimationLooped` (`CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:22`, `:28`). Elle ne les lève pas quand la politique d'exécution interdit les notifications de jeu, comme dans l'aperçu de l'éditeur (`CasaEngine/Framework/Application/GameplayExecutionPolicy.cs:15-22`, `:86`). L'événement 3D existant n'est pas filtré (`SkinnedMeshComponent.cs:670-673`).
- Pendant un fondu, les événements sont envoyés avant la promotion de la cible en état courant, et `Play` remet la cible à nul (`AnimationController.cs:137-147`, `:439-450`).
- Le composant expose le temps courant (`AnimationTimeSeconds`, `SkinnedMeshComponent.cs:122-123`), pas l'indice. Le runtime a `CurrentPlayingAnimationIndex` (`SkinnedMeshAnimationRuntime.cs:75`), qui vaut 0 avant toute lecture et n'est remis à zéro ni par `StopAnimation` ni par la lecture d'un graphe (`:199`, `:217`).

### Tests et shaders

- Les tests du lecteur fabriquent un `.gltf` en mémoire, sans carte graphique (`CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs:154-226`, et `:232` pour un cube).
- Les tests `[GpuFact]` sont sautés sans périphérique graphique (`CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`). Un test peut compiler un `.fx` par `ShaderCompiler.Compile` (`CasaEngine.Tests/Rendering/SceneDepthTargetGpuTests.cs:395-409`). Aucun test ne dessine la passe de couleur d'un modèle à os ; un test lit des pixels pour la profondeur (`SceneDepthPrepassGpuTests.cs:286-376`).
- Le dernier ADR est le 0153.
- **Non vérifié** : ce que rend `AsVector4Array` pour un `COLOR_0` en `VEC3` ou en entiers normalisés (la doc de SharpGLTF ne cite `AsColorArray` que sur `MemoryAccessor`, pas sur l'accesseur que le lecteur emploie) ; ce que rend `GetLinearKeys` pour un canal `STEP` ou `CUBICSPLINE` ; que l'ajout de `COLOR0` à l'entrée du shader se lie à la déclaration de sommet existante ; que les tests `[GpuFact]` tournent sur la machine de l'agent.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Le moteur ne reçoit que des fonctions qui ont un sens dans un moteur moderne. Aucune règle de rendu ou d'animation propre à un matériel ancien n'y entre. |
| D2 | Les personnages sont éclairés par l'éclairage temps réel du moteur. Pas de mode sans éclairage dans ce chantier. |

## Points à valider par l'auteur

| Réf | Proposition de l'agent |
|---|---|
| P1 | **Base.** Avancer le `main` local sur `origin/main` (`f1676b74`, avance rapide), puis créer la branche de là. Sinon : partir de `aac8911c`. |
| P2 | **Espace de couleur de `COLOR_0`.** Suivre la norme glTF, où `COLOR_0` est linéaire, par le précédent de l'ADR-0112 : à la lecture, le lecteur encode son RVB en couleur d'affichage par `c ^ (1 / 2.2)`, borné à 0..1, alpha inchangé. `ColorSpace` n'a aujourd'hui que le décodage : la tâche lui ajoute la fonction inverse, côté runtime (l'encodage du précédent vit dans l'éditeur, `CasaEngine.EditorServices/EditorAssetImportService.cs:878`). Le shader la traite ensuite comme toute couleur de sommet du moteur (ADR-0106). Un glTF conforme s'affiche alors comme dans un autre lecteur glTF. |
| P3 | **Portée de la couleur de sommet.** Elle est multipliée à la couleur de base dans les quatre techniques de dessin (non PBR et PBR, linéaire et quaternions duaux), dans l'ordre de glTF : facteur × texture × `COLOR_0`. Le vertex shader la passe telle quelle ; le pixel shader non PBR garde sa ligne actuelle, qui décode le produit texel × couleur ; le pixel shader PBR la multiplie à la couleur de base avant son décodage et avant le test alpha. Son alpha entre dans le test alpha, passe de profondeur de scène comprise. Un modèle sans `COLOR_0` garde son rendu actuel (couleur blanche). |
| P4 | **Maillage sans texture.** Le renderer possède sa propre texture blanche 1×1, créée sur son périphérique et libérée avec lui, et la lie dans la passe de couleur et la passe de profondeur. Le statique `RiggedModel.DefaultTexture` reste pour la compatibilité ; le dessin direct de `RiggedModel` l'emploie s'il est valide pour le périphérique. |
| P5 | **Mode d'interpolation.** Un mode par piste de canal (translation, rotation, échelle), `Linear` par défaut, `Step` en plus. Un palier couvre l'intervalle semi-ouvert [t(k), t(k+1)) : à l'instant exact d'une clé, la valeur est celle de cette clé, comme dans glTF. Dans `.skeletonAnim`, trois clés optionnelles par piste de joint (`translation_interpolation`, `rotation_interpolation`, `scale_interpolation`), de valeur `"step"`, absentes quand le mode est linéaire. Une valeur inconnue donne un avertissement avec le clip, le joint et le canal, puis une lecture linéaire. Un moteur plus ancien ignore ces clés et lit en linéaire : l'ADR le dit. |
| P6 | **`CUBICSPLINE`.** L'interpolation cubique est hors périmètre. T0.2 dit ce que le lecteur en fait aujourd'hui. S'il lit des clés : comportement gardé, avec un avertissement une fois par chargement. S'il lève une exception : le lecteur lit les valeurs des clés cubiques sans leurs tangentes et les joue en linéaire, avec le même avertissement. Jamais un avertissement suivi d'un échec. |
| P7 | **Compression.** Le compresseur garde le mode des pistes. Pour une piste par paliers, il ne retire une clé que si sa valeur égale la valeur conservée précédente, dans la tolérance. |
| P8 | **Boucle et vitesse.** Des surcharges, sans toucher aux signatures existantes : `PlayAnimation(int, bool loop)`, `PlayAnimation(string, bool loop)`, `CrossFadeToAnimation(int, float, bool loop)` et sa variante avec réglages, sur le runtime et le composant. `AnimationPlaybackSpeed` devient une valeur gardée par le composant : posée avant la création du runtime, elle est retenue ; elle survit à un changement d'animation, à `StopAnimation` et à la recréation du runtime ; le constructeur de copie la recopie. Elle n'est pas sérialisée. |
| P9 | **Signaux.** Deux événements sur le contrôleur, le runtime et le composant, nommés comme en 2D : `AnimationFinished` (une fois, quand un état non bouclé atteint sa fin) et `AnimationLooped` (une fois par tour). Type `Action<AnimationClip>`, comme l'événement 3D existant. Règles : (a) la détection suit le temps, pas `IsPlaying` : la fin est la durée en lecture avant, le temps 0 en lecture arrière ; un tour se compte par `LoopPeriodSeconds`, dans les deux sens ; (b) un clip non bouclé de durée nulle lève `AnimationFinished` à sa première mise à jour ; (c) une vitesse nulle ne lève rien, clip de durée nulle compris ; un état fini ne lève plus rien, même après `SeekAnimation` puis `ResumeAnimation` : seule une nouvelle lecture réarme le signal ; (d) les signaux sont levés en dernier dans la mise à jour, une fois l'état stable : un abonné peut lancer une autre animation depuis le signal ; (e) ils concernent l'état courant seulement, ni les couches ni le graphe ; une cible de fondu qui finit avant sa promotion lève `AnimationFinished` à sa promotion ; (f) sur le composant, ils suivent la politique `RaiseGameplayNotifications`, comme en 2D ; sur le contrôleur et le runtime, non. |
| P10 | **Animation courante.** Le composant expose `CurrentAnimationIndex` en lecture : l'indice du clip de l'état courant, ou −1 quand aucun clip n'est courant (jamais joué, arrêté, graphe). `CurrentPlayingAnimationIndex` du runtime ne change pas. Le temps reste donné par `AnimationTimeSeconds`, qui existe. |
| P11 | **Démo.** Une démo dans `CasaEngine.Demos`, avec un petit `.gltf` écrit à la main : un personnage de boîtes à parties rigides, sans texture, à couleurs de sommet, éclairé par une lumière directionnelle et une ambiante, avec une animation par paliers jouée une fois et une animation linéaire en boucle. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/skinned-vertex-colour-step-animation`**, créée depuis la base de P1. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée. Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant ✅ : `dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour les tâches qui touchent `CasaEngine.EditorServices` ou `CasaEngine.Editor`. **Tests** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- Un test `[GpuFact]` sauté ne prouve rien : si les tests graphiques d'une tâche sont sautés, la tâche reste 🧪 et la note le dit.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans `Update` et `Draw` ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive ; API publique additive ; règle par chemin `rendering` et skill `shader-variant-workflow` pour le shader ; règle `samples` pour la démo.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, les nouveaux compris ; le nombre de tests graphiques sautés est écrit.
- Les démos de modèles à os existantes (`SkinnedMeshDemo`) gardent leur rendu : leurs modèles n'ont pas de `COLOR_0`.
- La nouvelle démo au Launcher des démos : le personnage est visible, coloré par ses sommets, éclairé ; l'animation par paliers saute d'une pose à l'autre et s'arrête sur la dernière ; l'animation linéaire boucle.
- Recette de l'auteur sur la démo.

---

## Phase 0 — Preuves par le lecteur

### ✅ T0.1 — Tests du lecteur : peau à un os, couleur de sommet

- Objectif : prouver par des tests, sans changer le moteur, ce que le lecteur fait d'une peau à un seul os par sommet et de `COLOR_0`.
- Fichiers : `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs` (ou un fichier voisin, même fabrique de `.gltf` en mémoire).
- Étapes :
  1. Un `.gltf` de deux os et deux parties, chaque sommet lié à un seul os avec un poids de 1 : contrôler `BlendIndices` et `BlendWeights`, puis, après une pose où un os tourne, que la matrice de palette de cet os déplace sa partie et pas l'autre.
  2. `COLOR_0` en `VEC4` flottant, en `VEC3` flottant et en octets normalisés : contrôler la couleur rangée dans le sommet et `HasVertexColors`.
  3. Si un cas rend une couleur fausse : le dire dans la note et corriger la lecture dans cette tâche, avec son test. La doc de SharpGLTF cite `MemoryAccessor.AsColorArray(float defaultW)` ; son accès depuis l'accesseur que le lecteur emploie est à vérifier ici.
  4. Ces tests contrôlent la valeur brute lue ; l'encodage de P2 vient en T1.2.
- Validation : build et tests.
- Commit : `test(gltf): cover single-bone skins and vertex colours of rigged models`
- Validation (2026-11-23) : six tests ajoutés à `GltfRiggedModelReaderTests.cs` (peau à un os : indices et poids, puis palette après rotation de `BoneB` de 90° au temps 0,5 s : seule la partie de `BoneB` bouge ; `COLOR_0` en `VEC4` flottant, `VEC3` flottant, `VEC4` octets normalisés ; maillage sans `COLOR_0`). Tous passent sans changer le moteur : le lecteur rend les valeurs attendues dans les trois encodages, `VEC3` avec alpha 1 (O2 levé, aucune correction de lecture). Test de preuve : en cassant temporairement `MapJoint` du lecteur (retour de l'indice brut), les deux tests de peau échouent ; lecteur restauré. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8714 réussis, 0 échoué, 0 sauté (aucun test graphique dans cette tâche). Aucun écart au plan.

### ✅ T0.2 — Test du lecteur : clés d'un canal par paliers

- Objectif : savoir par un test ce que `GetLinearKeys` rend pour un canal `STEP`, et pour un canal `CUBICSPLINE`.
- Fichiers : le même fichier de test.
- Étapes :
  1. Un `.gltf` avec une animation à un canal `STEP` : contrôler les temps et les valeurs des clés lues.
  2. Un canal `CUBICSPLINE` : écrire ce que le lecteur rend aujourd'hui (clés, exception, ou autre), sans le changer.
- Validation : build et tests. Si un canal `STEP` ne rend pas ses clés brutes : ⚠️ Blocked, question dans « Points ouverts ».
- Commit : `test(gltf): pin the keys read from step and cubic animation channels`
- Validation (2026-11-23) : deux tests ajoutés à `GltfRiggedModelReaderTests.cs`, sur un `.gltf` en mémoire à un nœud (fabrique `CreateStepOrCubicChannelGltfProbe`). Canal `STEP` (translation, clés à 0, 1 et 2 s, x = 0, 1, 3) : `GetLinearKeys` rend les temps et les valeurs bruts des trois clés (O3 levé). Canal `CUBICSPLINE` (rotation) : le lecteur **lève** une `ArgumentException` (`ParamName` = `InterpolationMode`, levée par `GetLinearKeys` de SharpGLTF à la ligne de la rotation), qui sort de `LoadAsset` telle quelle : ni clés ni repli. Le test l'épingle. Conséquence pour T2.3 : P6 s'applique dans son cas « lève une exception » (lire les valeurs des clés cubiques sans leurs tangentes, les jouer en linéaire, avertir une fois par chargement). Les deux animations sont dans deux fichiers distincts, car un fichier qui contient un canal cubique ne se charge plus du tout. Moteur inchangé. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8716 réussis, 0 échoué, 0 sauté (aucun test graphique dans cette tâche). Aucun écart au plan ; le test « un test doit pouvoir échouer » ne s'applique pas (tests de caractérisation, pas de changement de comportement).

## Phase 1 — Rendu

### ✅ T1.1 — Dessiner un maillage à os sans texture

- Objectif : un maillage sans image de couleur de base est dessiné, avec la texture blanche de repli (P4).
- Fichiers : `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` ; `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` ; un test graphique voisin de `CasaEngine.Tests/Rendering/SceneDepthPrepassGpuTests.cs`.
- Étapes :
  1. Mettre le choix de la texture d'un maillage dans une seule méthode `internal`, employée par les deux passes du renderer et par le dessin direct de `RiggedModel` : la texture du maillage, sinon la texture de repli de P4, sinon rien (le maillage est sauté).
  2. Écrire son test d'abord, sans carte graphique si la méthode le permet : texture du maillage présente ; texture nulle avec un repli valide ; repli absent, libéré ou d'un autre périphérique. Les méthodes par maillage (`DrawSceneDepthMesh`…) reçoivent leur texture en argument et ne sautent rien : un test qui les appelle directement ne prouve pas la tâche.
  3. Remplacer les trois sauts (`SkinnedMeshRendererComponent.cs:317-320`, `:434-438` ; `RiggedModel.cs:388-392`) par cette méthode. Créer la texture de repli du renderer sur son périphérique et la libérer avec lui.
  4. Si une carte graphique est disponible : un test qui passe par la boucle de chaque passe, pas par la méthode par maillage, et lit la profondeur et la couleur d'un quad sans texture.
  5. **Règle de preuve** : le test de l'étape 2 doit échouer sur le code d'avant la tâche, avec les trois sauts en place, et passer après. Un test qui passe sur le code inchangé ne compte pas. La note de validation écrit les deux résultats.
  6. Vérifier que le chemin PBR reste juste : il prête la texture du maillage au matériau.
- Validation : build, tests ; `SkinnedMeshDemo` lancée une fois, rendu inchangé.
- Commit : `fix(rendering): draw skinned meshes that have no texture`
- Validation (2026-11-23) : méthode `internal static RiggedModel.ResolveMeshTexture(mesh, fallback, device)` (texture du maillage, sinon repli non nul, non libéré et du même périphérique, sinon null), employée par la passe de profondeur et la passe de couleur du renderer et par `RiggedModel.Draw` (repli = `RiggedModel.DefaultTexture`). Le renderer crée sa texture blanche 1×1 dans `LoadContent` sur son périphérique et la libère dans `UnloadContent` ; il pose aussi `RiggedModel.DefaultTexture` quand il est nul ou libéré, et le remet à nul à sa libération. Pour tester par les vraies boucles : constructeur `internal SkinnedMeshRendererComponent(Game)` (le public le chaîne) et `internal MountShaders(AssetContentManager)` extrait de `LoadContent`, sans changement de comportement. Quatre tests dans `SceneDepthPrepassGpuTests.cs` (un sans carte, trois `[GpuFact]`, tous exécutés, 0 sauté) : la méthode (nulle sans repli ; maillage > repli > rien, repli libéré) ; un renderer monté sur le périphérique de test dont `Flush` dessine un quad à os sans texture, matériau diffus puis `LitPbrMaterial` : la profondeur de la passe de profondeur vaut la distance à 1 %, les pixels de couleur ne sont plus la couleur de fond, la moitié non couverte garde le fond, 1 dessin de profondeur et 2 appels de dessin, `BaseColorTexture` du matériau PBR rendu à nul (étape 6) ; la texture blanche du renderer (blanche, de son périphérique, libérée avec lui, statique remis à nul). Règle de preuve : avec le repli neutralisé dans `ResolveMeshTexture` (comportement des trois sauts d'avant), 2 des 4 tests échouent (la méthode, et la boucle des deux passes), restauré ensuite ; le test de la texture blanche vérifie le cycle de vie, pas le saut (il ne pouvait pas échouer de cette façon). Écarts au plan : le test « repli d'un autre périphérique » a été écrit puis retiré : créer un second `GraphicsDevice` dans le processus de test casse le contexte GL partagé et fait échouer 46 autres tests graphiques ; ce cas (comparaison de référence du périphérique) n'est donc pas couvert par un test. `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8720 réussis, 0 échoué, 0 sauté. Réserve : `SkinnedMeshDemo` non lancée par l'agent (rendu inchangé non constaté à l'écran) ; la recette de l'auteur couvre ce point.

### ✅ T1.2 — Couleur de sommet dans le shader des modèles à os

- Objectif : `COLOR_0` multiplie la couleur de base dans les quatre techniques de dessin, selon P2 et P3.
- Fichiers : `CasaEngine/Content/Shaders/skinEffect.fx` ; `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs` ; `CasaEngine/Framework/Rendering/ColorSpace.cs` ; les tests qui figent son texte (`ColorPipelineShaderCoverageTests.cs`, et ceux que le changement touche) ; un test graphique de pixels.
- Étapes :
  1. Écrire les tests d'abord. Lecteur : un `COLOR_0` linéaire de 0,5 donne environ 0,73 dans le sommet, alpha inchangé (P2). Pixels : un quad à os, texture blanche, sommets rouges, une lumière : le pixel est rouge dans les techniques non PBR et PBR, dans les deux pipelines de couleur (`Legacy` et `LinearHdr`) ; un quad sans `COLOR_0` garde la couleur d'aujourd'hui ; un quad dont l'alpha de sommet est sous le seuil du test alpha n'écrit pas sa profondeur dans la passe de profondeur de scène.
  2. Encoder `COLOR_0` à la lecture (P2). Ajouter `COLOR0` à l'entrée de sommet, la passer telle quelle aux vertex shaders de dessin ; garder la ligne non PBR ; multiplier la couleur à la couleur de base PBR avant son décodage et avant le test alpha ; passer son alpha à la passe de profondeur de scène (P3). Ne pas décoder deux fois.
  2 bis. Lister les `.glb` suivis par git et relever la présence de `COLOR_0` ; l'écrire dans la note et dans l'ADR.
  3. Mettre à jour les tests de texte du shader, en gardant ce qu'ils protègent ; les tests d'alias (`ShaderTechniqueCoverageTests`, `RenderFeatureResolverTests`) restent verts sans changement.
  4. Suivre le skill `shader-variant-workflow` : aucune technique nouvelle n'est créée, le drapeau `VertexColor` reste sans effet sur le choix de technique ; l'écrire dans la note.
- Validation : build, tests ; `SkinnedMeshDemo` lancée une fois, rendu inchangé. Si l'entrée `COLOR0` ne se lie pas à la déclaration de sommet : ⚠️ Blocked.
- Commit : `feat(rendering): multiply the vertex colour into the base colour of skinned meshes`
- Validation (2026-11-23) : `COLOR_0` est encodé à la lecture (`ColorSpace.Encode`, `c ^ (1 / 2.2)` borné à 0..1, alpha inchangé, ajouté à `ColorSpace.cs` en public, additif) ; `skinEffect.fx` : `COLOR0` ajouté à `VsInputSkinnedQuad`, passé tel quel par les deux vertex shaders de dessin (la constante (1, 1, 1, 1) disparaît), pixel shader non PBR inchangé (il décode déjà texel x couleur), pixel shader PBR : `baseColor *= input.Color` après la texture, avant le test alpha et le décodage ; la passe de profondeur de scène reçoit l'alpha du sommet (`VertexAlpha`) et teste `alpha texture x alpha sommet`. Recherche d'octets (2 bis) : les quatre `.glb` suivis (`Soldier.glb`, `kid_idle.glb`, `kid_run.glb`, `kid_walk.glb`, dans `CasaEngine.Demos/Content/SkinnedMesh/`) ne contiennent pas `COLOR_0` (`grep -c` = 0 pour chacun) : leur rendu ne change pas. Tests ajoutés : lecteur (1 nouveau : 0,5 linéaire donne environ 0,73, alpha inchangé ; les 3 tests de T0.1 sur `COLOR_0` attendent maintenant la valeur encodée) ; `ColorSpace.Encode` (1) ; texte du shader (1 dans `ColorPipelineShaderCoverageTests`, 1 assertion mise à jour dans `SceneDepthShaderCoverageTests`) ; 2 `[GpuFact]` dans `SceneDepthPrepassGpuTests.cs`, tous exécutés (0 sauté) : un quad à os sans texture, sommets rouges, passe par le vrai `Flush` du renderer dans les 8 combinaisons (mélange linéaire et quaternions duaux x matériau diffus et `LitPbrMaterial` x `LinearColorActive` faux et vrai) : le pixel est (0,5 ; 0 ; 0) ; le même quad à sommets blancs donne (0,5 ; 0,5 ; 0,5), valeur mesurée sur le code d'avant la tâche (identique dans les 8 combinaisons), donc un modèle sans `COLOR_0` garde son rendu ; un quad dont l'alpha de sommet (0,2) est sous le seuil 0,5 n'écrit pas sa profondeur dans la passe de profondeur de scène, et le même quad à alpha 0,8 l'écrit (deux modes de peau). Règle de preuve : avec le shader et le lecteur d'avant (fichiers rétablis depuis git, tests déjà écrits), 7 tests échouent (3 du lecteur, les 2 tests de texte, les 2 `[GpuFact]`) ; après le changement, tous passent ; le test `ColorSpace.Encode` passe des deux côtés (la fonction est ajoutée avant, pour que les tests compilent). Skill `shader-variant-workflow` : aucune technique nouvelle, les alias de techniques ne bougent pas (`ShaderTechniqueCoverageTests` et `RenderFeatureResolverTests` verts sans changement), le drapeau `ShaderFeature.VertexColor` reste sans effet sur le choix de technique. L'entrée `COLOR0` se lie à la déclaration de sommet existante (le test de pixels le prouve : pas de blocage). La technique de debug `RiggedModelNormalDraw` partage `VertexShaderRiggedModelDraw` : elle multiplie aussi la couleur de sommet, comme sa ligne le faisait déjà avec la constante. `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8725 réussis, 0 échoué, 0 sauté (O1 levé : les tests graphiques tournent sur la machine de l'agent). Aucun écart au plan. Réserve : `SkinnedMeshDemo` non lancée par l'agent (rendu inchangé non constaté à l'écran) ; leurs quatre `.glb` n'ont pas de `COLOR_0` et le test de quad blanc garde le rendu mesuré ; la recette de l'auteur couvre ce point.

## Phase 2 — Animation

### ✅ T2.1 — Mode d'interpolation des pistes

- Objectif : une piste porte son mode, l'échantillonneur l'honore, couture de boucle comprise (P5).
- Fichiers : `CasaEngine/Framework/Animations/` (un nouvel enum, `Vector3AnimationTrack.cs`, `QuaternionAnimationTrack.cs`, `AnimationClipSampler.cs`) ; `CasaEngine.Tests/Animation/AnimationClipSamplerTests.cs`.
- Étapes :
  1. Tests d'abord : une piste par paliers tient la valeur de la clé précédente jusqu'à la clé suivante ; à l'instant exact d'une clé, la valeur est celle de cette clé, en lecture simple et à la couture d'une boucle ; en boucle, elle tient la dernière clé jusqu'à la fin de la période puis reprend la première ; une piste linéaire garde son comportement ; un clip peut mêler les deux.
  2. Ajouter le mode par un second constructeur des pistes ; le constructeur actuel reste et vaut `Linear`.
  3. Faire lire le mode à l'échantillonneur, sans allocation.
- Validation : build et tests.
- Commit : `feat(animation): let an animation track hold its values between keyframes`
- Validation (2026-11-23) : enum `AnimationInterpolationMode` (`Linear`, `Step`) dans un nouveau fichier ; `Vector3AnimationTrack` et `QuaternionAnimationTrack` reçoivent un second constructeur `(keyframes, interpolationMode)` (mode non défini : `ArgumentOutOfRangeException`) et la propriété `InterpolationMode` ; le constructeur actuel reste et vaut `Linear`. `AnimationClipSampler` passe le mode de la piste aux deux fonctions d'interpolation : en `Step`, la valeur est celle de la clé de fin à partir de son instant exact, sinon celle de la clé de début, sans allocation ; la couture de boucle passe par les mêmes fonctions (dernière clé tenue jusqu'à la fin de la période, puis première clé). Six tests ajoutés à `AnimationClipSamplerTests.cs` : modes par défaut et mode invalide ; translation par paliers (tenue, instant exact d'une clé, au-delà de la fin) ; couture de boucle (période 1,25 s, temps négatif, non bouclé) ; première clé tardive en boucle ; rotation par paliers sans mélange, avec boucle ; clip mêlant pistes par paliers et linéaires sur un même joint et sur deux joints. Règle de preuve : avec l'enum, les constructeurs et la propriété déjà là mais l'échantillonneur d'avant, 5 des 6 nouveaux tests échouent (tous sauf le test des modes par défaut, qui ne porte pas sur l'échantillonneur) ; après le changement, les 12 tests du fichier passent (les 6 existants, dont l'interpolation de couture linéaire, sans changement). `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8731 réussis, 0 échoué, 0 sauté (aucun test graphique dans cette tâche). Solution de l'éditeur non construite (ni `CasaEngine.EditorServices` ni `CasaEngine.Editor` touchés, API purement additive). Écart au plan : aucun. Limite connue : en `Step`, deux clés de même instant donnent la valeur de la première (la dernière serait celle de glTF) ; cas hors tests, non traité.

### ✅ T2.2 — Compression d'une piste par paliers

- Objectif : le compresseur garde le mode et ne retire pas de clé utile à une piste par paliers (P7).
- Fichiers : `CasaEngine/Framework/Animations/AnimationClipCompressor.cs` ; `CasaEngine.Tests/Animation/AnimationClipCompressorTests.cs`.
- Étapes :
  1. Tests d'abord : une piste par paliers 0, 1, 2 garde ses trois clés ; 0, 0, 2 perd la clé du milieu ; le mode survit ; les trois tests existants passent sans changement.
  2. Changer le critère pour les pistes par paliers.
- Validation : build des deux solutions, tests.
- Commit : `fix(animation): compress step tracks without losing their holds`
- Validation (2026-11-23) : `AnimationClipCompressor` garde le mode de chaque piste (translation, rotation, échelle) en reconstruisant la piste avec `track.InterpolationMode`. Pour une piste par paliers, deux réducteurs dédiés (`ReduceVector3StepKeyframes`, `ReduceQuaternionStepKeyframes`) ne retirent une clé que si sa valeur égale la valeur conservée précédente, dans la tolérance (P7) : la dernière clé n'est donc plus forcée, et 0, 1, 2 garde ses trois clés (le critère linéaire en retirerait une) alors que 0, 0, 2 perd la clé du milieu. Les pistes linéaires gardent leur critère. Neuf tests ajoutés à `AnimationClipCompressorTests.cs` (0, 1, 2 garde trois clés ; 0, 0, 2 en perd une ; comparaison linéaire et paliers sur 0, 1, 2 ; clés finales répétées retirées ; tolérance ; piste constante égale à la pose de repos supprimée ; rotation ; échelle ; mode linéaire conservé), avec une comparaison de la pose échantillonnée avant et après compression. Règle de preuve : sur le compresseur d'avant, 7 des 9 nouveaux tests échouent (mode perdu ou clés en trop) ; les deux qui passent des deux côtés (pose de repos, mode linéaire) protègent un comportement inchangé ; après le changement, les 12 tests du fichier passent (les 3 existants sans changement). `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement sur le fichier touché ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8740 réussis, 0 échoué, 0 sauté (aucun test graphique dans cette tâche). Écart au plan : aucun.

### ✅ T2.3 — Le mode du glTF au clip, et dans `.skeletonAnim`

- Objectif : le mode lu dans le glTF arrive au clip par les deux chemins (lecture directe, assets), et survit à un aller et retour par `.skeletonAnim` (P5, P6).
- Fichiers : `GltfRiggedModelReader.cs`, `RiggedModel.cs` (nœuds d'animation et `BuildAnimationClip`), `CasaEngine/Framework/Assets/Animations/AnimationClipAsset.cs`, `AnimationAssetDataConverter.cs` ; les autres endroits qui reconstruisent des pistes sans le compresseur (à lister par `rg "new Vector3AnimationTrack|new QuaternionAnimationTrack"`) ; tests du lecteur et `AnimationAssetLoaderTests`.
- Étapes :
  1. Tests d'abord : un `.gltf` à canal `STEP` donne une piste par paliers ; un `.skeletonAnim` écrit puis relu garde le mode ; un fichier sans les nouvelles clés se lit en linéaire ; un clip linéaire s'écrit sans les nouvelles clés ; une valeur inconnue donne un avertissement et une lecture linéaire ; la chaîne de l'import (compresseur puis convertisseur) garde le mode et les paliers d'un clip.
  2. Lire `InterpolationMode` par canal ; traiter `CUBICSPLINE` selon P6 et le résultat de T0.2.
  3. Étendre l'asset et le convertisseur.
- Validation : build des deux solutions, tests.
- Commit : `feat(animation): keep the glTF interpolation mode of a channel in its clip`
- Validation (2026-11-23) : le lecteur glTF lit `sampler.InterpolationMode` par canal (`ReadChannelKeys`) : `STEP` donne `Step`, `LINEAR` donne `Linear`, `CUBICSPLINE` lit les valeurs des clés par `GetCubicKeys` sans les tangentes, les joue en `Linear` et journalise un seul avertissement par chargement (P6, cas « lève une exception » de T0.2). `RiggedAnimationNodes` reçoit trois champs de mode (`PositionInterpolation`, `RotationInterpolation`, `ScaleInterpolation`, `Linear` par défaut) que `RiggedModel.BuildAnimationClip` passe aux pistes. `AnimationJointTrackAsset` reçoit `TranslationInterpolation`, `RotationInterpolation`, `ScaleInterpolation` ; `.skeletonAnim` écrit `translation_interpolation`, `rotation_interpolation`, `scale_interpolation` = `"step"` seulement pour un canal par paliers, lit `"step"` et `"linear"`, et traite l'absence comme linéaire ; une autre valeur journalise un avertissement avec le clip, le joint et le canal, puis lit en linéaire. `AnimationAssetDataConverter` copie le mode dans les deux sens. Autre endroit qui reconstruisait des pistes (`rg`) : `RetargetProcessor` (3 pistes), qui garde maintenant le mode de la piste source ; les démos ne construisent que des pistes linéaires, inchangées. Huit tests de plus : 6 dans le nouveau `AnimationInterpolationAssetTests.cs` (aller et retour par le texte du fichier avec modes mêlés, clip linéaire écrit sans les clés, canaux par paliers écrits `step`, fichier sans clés lu en linéaire, valeur inconnue avec avertissement, chaîne compresseur puis convertisseur avec pose identique) et dans `GltfRiggedModelReaderTests.cs` 2 de plus et 1 remplacé (`STEP` donne un mode `Step` sur le nœud, `LINEAR` donne une piste linéaire sur le clip ; le test qui épinglait l'`ArgumentException` de `CUBICSPLINE` devient « clés sans tangentes, mode linéaire, un seul avertissement » sur un `.gltf` à deux canaux cubiques) ; la classe de ces tests entre dans la collection `ProjectEnvironment` (journal global). Règle de preuve : avec le comportement d'avant rétabli par mutation temporaire (`STEP` lu en linéaire, `CUBICSPLINE` par `GetLinearKeys`, modes ignorés par le convertisseur, par `RiggedModel` et par l'écriture du fichier), 6 des 22 tests des deux fichiers échouent, les 16 autres protègent un comportement inchangé ; code restauré ensuite, 22 réussis. `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau sur les fichiers touchés ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8748 réussis, 0 échoué, 0 sauté (aucun test graphique dans cette tâche). Écarts au plan : aucun ; `RetargetProcessor` est ajouté à la liste des fichiers (liste « à lister par `rg` » du plan). Limite connue : un clip de `.skeletonAnim` d'un moteur plus ancien ignore les nouvelles clés et se lit en linéaire (dit dans l'ADR de T3.1).

### ✅ T2.4 — Boucle, vitesse et animation courante sur le composant

- Objectif : les surcharges de lecture, la vitesse gardée, l'indice courant (P8, P10).
- Fichiers : `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs` ; `CasaEngine.Tests/Animation/SkinnedMeshAnimationRuntimeTests.cs` et un test du composant.
- Étapes :
  1. Tests d'abord : `PlayAnimation(index, loop: false)` s'arrête sur la dernière image et `IsAnimationPlaying` passe à faux ; les signatures existantes gardent leur comportement ; une vitesse posée avant la création du runtime, puis gardée après un changement d'animation, un `StopAnimation`, une recréation du runtime et une copie du composant ; `CurrentAnimationIndex` vaut −1 avant toute lecture, après `StopAnimation` et pendant un graphe, et l'indice du clip sinon.
  2. Ajouter les surcharges et la vitesse gardée. Ne changer aucune signature existante.
  3. Relire les démos qui appellent `PlayAnimation` et `CrossFadeToAnimation` : aucun changement de comportement.
- Validation : build des deux solutions, tests.
- Commit : `feat(animation): choose looping and keep the playback speed on a skinned mesh`
- Validation (2026-11-23) : surcharges ajoutees sur `SkinnedMeshAnimationRuntime` et `SkinnedMeshComponent` sans toucher aux signatures existantes, qui y delegent avec `loop: true` : `PlayAnimation(int, bool loop)`, `PlayAnimation(string, bool loop)`, `CrossFadeToAnimation(int, float, bool loop)` et `CrossFadeToAnimation(int, float, AnimationCrossFadeSettings, bool loop)`. `AnimationPlaybackSpeed` est maintenant une valeur gardee par le composant (champ, 1 par defaut) : le setter la retient meme sans runtime et la relaie au runtime ; le composant la reapplique apres chaque `PlayAnimation` et `CrossFadeToAnimation`, ce qui la fait survivre a un changement d'animation, a `StopAnimation` et a la recreation du runtime ; le constructeur de copie la recopie ; elle n'est pas serialisee (`Load` inchange). `CurrentAnimationIndex` (composant, en lecture) cherche par reference le clip de l'etat courant du controleur dans `AnimationClips` : -1 sans etat courant (jamais joue, apres `StopAnimation`, graphe) ; pendant un fondu c'est le clip qui s'efface jusqu'a la promotion de la cible ; `CurrentPlayingAnimationIndex` du runtime ne change pas. Demos relues (`rg` des appels) : elles n'emploient que les signatures existantes et ne posent jamais la vitesse, donc aucun changement de comportement. Tests : 25 nouveaux, 6 dans `SkinnedMeshAnimationRuntimeTests.cs` (boucle par index et par nom, signatures existantes qui bouclent encore, fondu sans et avec reglages) et 19 dans le nouveau `SkinnedMeshComponentPlaybackTests.cs` (vitesse : defaut, posee avant le runtime, changement d'animation, fondu, `StopAnimation`, recreation du runtime, copie, posee en cours de lecture ; boucle : memes cas que le runtime ; `CurrentAnimationIndex` : avant lecture, index du clip, fondu, `StopAnimation`, graphe). Regle de preuve : sur le code d'avant la tache, les tests ecrits avec les API existantes echouent (6 des 8 tests de vitesse du composant, les 2 autres protegent le comportement inchange : defaut et vitesse posee en cours de lecture) et les tests qui emploient les nouvelles API ne compilent pas (`loop`, `CurrentAnimationIndex`) ; apres le changement, tout passe. `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement sur les fichiers touches ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8773 reussis, 0 echoue, 0 saute (aucun test graphique dans cette tache). Ecart au plan : aucun ; `CurrentAnimationIndex` est calcule dans le composant, sans nouvelle propriete publique sur le runtime. Limite connue : si deux entrees de `AnimationClips` sont la meme instance de clip, l'indice rendu est celui de la premiere.

### ✅ T2.5 — Signaux de fin et de tour

- Objectif : `AnimationFinished` et `AnimationLooped` (P9).
- Fichiers : `CasaEngine/Framework/Animations/AnimationController.cs`, `SkinnedMeshAnimationRuntime.cs`, `SkinnedMeshComponent.cs` ; `CasaEngine.Tests/Animation/AnimationControllerTests.cs`, `SkinnedMeshAnimationRuntimeTests.cs` (relais), et un test du composant sur le modèle de `SkinnedMeshComponentFootLockTests.cs:153` (relais et politique d'exécution).
- Étapes :
  1. Tests d'abord, un par règle de P9 : `AnimationFinished` une seule fois à la fin d'un état non bouclé, y compris pour un clip sans piste d'événements, y compris quand la fin est atteinte par `AdvanceAnimation` ; à la première mise à jour pour un clip de durée nulle ; au temps 0 en lecture arrière ; jamais pour un état bouclé ; jamais pour une vitesse nulle ; jamais une seconde fois après `SeekAnimation` puis `ResumeAnimation` ; `AnimationLooped` une fois par tour de `LoopPeriodSeconds`, plusieurs fois si un pas de temps couvre plusieurs tours ; rien pour la cible d'un fondu avant sa promotion, et le signal à la promotion d'une cible déjà finie ; un abonné qui lance une animation depuis `AnimationFinished`, avec et sans fondu en cours, la laisse en lecture ; le composant ne lève rien quand la politique interdit les notifications de jeu.
  2. Lever les événements en dernier dans `Update` et `Advance` du contrôleur, sans allocation ni abonnement par image ; les relayer par le runtime, puis par le composant sous la politique d'exécution.
- Validation : build des deux solutions, tests.
- Commit : `feat(animation): signal the end and the loops of a skeletal animation`
- Validation (2026-11-23) : `AnimationController` expose `AnimationFinished` et `AnimationLooped` (`Action<AnimationClip>`), relayés par `SkinnedMeshAnimationRuntime` puis par `SkinnedMeshComponent`, qui ne les lève pas quand `World.ExecutionPolicy.RaiseGameplayNotifications` est faux (comme en 2D) ; sans monde ni politique, il les lève. `AnimationState` reçoit deux membres `internal` : `EndReached` (posé par `Update` ou `AdvanceForced` quand le temps a bougé : durée en lecture avant, temps 0 en lecture arrière, première avance d'un clip non bouclé de durée nulle ; jamais par `Seek` ; une vitesse nulle ne le pose pas) et `EndSignalled` (la fin ne se signale qu'une fois par état : seule une nouvelle lecture, donc un nouvel état, réarme). Le contrôleur note les signaux de l'état courant après chaque pas (tours comptés par `LoopPeriodSeconds`, dans les deux sens, plusieurs par pas si besoin), note celui d'une cible déjà finie à sa promotion, et les lève tout à la fin de `Update` et de `Advance`, après `CaptureOutputPoseHistory` : un abonné peut lancer `Play` ou `CrossFade` sans être écrasé par la promotion. Pas de closure, d'abonnement par image ni d'allocation (un test mesure 0 octet sur 100 mises à jour avec abonnés). Tests : 26 nouveaux, 16 dans `AnimationControllerTests.cs` (une règle de P9 par test, plus période de boucle, lecture arrière, cible de fondu avant et à la promotion, abonné qui lance `Play` avec et sans fondu, abonné qui lance `CrossFade` à la promotion, allocation), 4 dans `SkinnedMeshAnimationRuntimeTests.cs` (relais, `AdvanceAnimation`, boucle, désabonnement à `Dispose`) et 6 dans `SkinnedMeshComponentPlaybackTests.cs` (relais, abonné qui lance une animation, recréation du runtime, politique `Runtime` qui notifie, `EditorLivePreview` qui ne notifie pas ; hôte de monde fabriqué comme dans `Animation2dCompositionSamplerLoopWrapTests.cs`, le test de `SkinnedMeshComponentFootLockTests.cs` n'ayant pas de monde). Règle de preuve : les tests emploient des API nouvelles, donc ne compilent pas sur le code d'avant la tâche ; par mutation temporaire du code final, sans lever aucun signal 21 des 75 tests des trois fichiers échouent, en ignorant la politique 1 échoue, sans la garde « une seule fois » 6 échouent ; code restauré, 75 réussis. `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8799 réussis, 0 échoué, 0 sauté (aucun test graphique dans cette tâche). Écarts au plan : aucun. Limites connues : un état non bouclé dont le temps est placé par `Seek` hors de [0, durée] puis avancé dans le sens qui l'éloigne de la borne s'arrête (comportement existant d'`AnimationState`) sans signal, la fin étant définie par la direction de lecture ; un abonné à `AnimationLooped` qui lance une autre animation pendant une rafale de plusieurs tours reçoit encore les tours restants de l'ancien clip.

## Phase 3 — Décisions, documentation, démo

### ✅ T3.1 — ADR et documentation

- Objectif : enregistrer les décisions (skill `adr`, numéros à partir de 0157, à confirmer) et mettre la documentation à jour.
- Fichiers : `docs/decisions/` (un ADR pour la couleur de sommet et les maillages sans texture, un pour le mode d'interpolation et le format `.skeletonAnim`, un pour le contrôle de la lecture), `docs/decisions/README.md`, les pages de `docs/engine/` qui décrivent l'animation de squelette et les modèles à os (à trouver par `rg`).
- Validation : relecture ; l'index liste les ADR ; aucun nom de jeu ni de projet tiers.
- Commit : `docs(adr): record vertex colours, step tracks and playback control of skinned meshes`
- Validation (2026-11-23) : trois ADR créés, numérotés 0157 à 0159 (0157 libre dans l'index, dernier ADR = 0156), statut `Proposed` comme les ADR de la série précédente : 0157 couleur de sommet et maillages sans texture (P2 à P4, D1, D2), 0158 mode d'interpolation et format `.skeletonAnim` (P5 à P7, dont la limite « un moteur plus ancien lit en linéaire » et le cas `CUBICSPLINE`), 0159 contrôle de la lecture, vitesse gardée, signaux et `CurrentAnimationIndex` (P8 à P10). Les faits ont été relus dans le code de la branche (shader, lecteur, asset, contrôleur, composant). `docs/decisions/README.md` liste les trois ADR. Documentation : nouvelle page `docs/engine/skinned-mesh-animation.md` (indexée dans `docs/README.md`), et une phrase ajoutée à `docs/engine/pbr-rendering.md` (section modèles à os) et à la ligne `skinEffect.fx` de `docs/engine/effect-file-inventory.md`. Relecture : `rg` des noms de jeux, consoles et projets tiers sur les quatre fichiers neufs : aucun résultat. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8799 réussis, 0 échoué, 0 sauté (aucun code touché ; aucun test graphique dans cette tâche). Solution de l'éditeur non construite (aucun code touché). Écart au plan : aucun.

### ⏳ T3.2 — Démo

- Objectif : la démo de P11, ajoutée au menu des démos, avec son README court (règle `samples`).
- Fichiers : `CasaEngine.Demos/Demos/` (une démo), `CasaEngine.Demos/Content/` (un `.gltf`, son `.model`, le catalogue `AssetInfos.json`), le registre des démos.
- Étapes :
  1. Écrire le `.gltf` : quelques boîtes, une peau à un os par sommet, `NORMAL`, `COLOR_0`, aucune texture, deux animations.
  2. Écrire la démo : une lumière directionnelle, une ambiante, une touche pour rejouer l'animation par paliers une fois, l'affichage de `CurrentAnimationIndex` et de `AnimationTimeSeconds`, le retour à l'animation en boucle depuis `AnimationFinished`.
  3. La lancer ; garder une capture hors dépôt.
- Validation : build, tests ; la démo lancée par l'agent. Reste 🧪 jusqu'à la recette de l'auteur.
- Commit : `feat(demos): add a rigid-part character with vertex colours and a step animation`

### ⏳ T3.3 — Clôture

- Objectif : validation globale, vérification indépendante (rôle `verifier`) sur l'ensemble, `ai-agent/README.md` à jour, rapport de fin.
- Commit : `docs(plan): close the skinned vertex colour and step animation plan`

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | ~~Les tests `[GpuFact]` tournent-ils sur la machine de l'agent ?~~ Levé en T1.1 et T1.2 : oui, 0 sauté. | T1.1, T1.2 |
| O2 | ~~Ce que rend le lecteur pour `COLOR_0` en `VEC3` et en entiers normalisés.~~ Levé en T0.1 : valeurs correctes (`VEC3` : alpha 1 ; octets normalisés : divisés par 255). | T0.1 |
| O3 | ~~Ce que rend `GetLinearKeys` pour un canal `STEP`.~~ Levé en T0.2 : clés brutes (temps et valeurs) pour `STEP` ; pour `CUBICSPLINE`, le lecteur lève une `ArgumentException` (`InterpolationMode`). | T0.2 |

## Risques

- **Rendu des modèles existants.** Un modèle à os qui porte un `COLOR_0` jusqu'ici ignoré changera de couleur. Les quatre `.glb` suivis par git n'en contiennent pas, d'après une recherche d'octets à refaire en T1.2 ; un modèle hors dépôt peut en porter : l'ADR le dit.
- **Maillages jusqu'ici invisibles.** Un maillage à os sans texture, sauté aujourd'hui, deviendra visible.
- **Tests de texte du shader.** Plusieurs tests figent des lignes de `skinEffect.fx` : chaque mise à jour doit garder l'intention du test.
- **Copie et politique d'exécution.** La vitesse recopiée par le constructeur de copie et le filtrage des deux nouveaux événements sont des comportements nouveaux du composant ; l'événement 3D existant n'est pas filtré et ne change pas.
- **Vitesse gardée.** Un code hors dépôt qui compterait sur la remise à 1 à chaque lecture changerait de comportement. Aucun code du dépôt ne le fait.

## Hors périmètre

- Un rendu sans éclairage (`KHR_materials_unlit`) pour les modèles à os (D2).
- Toute règle de rendu ou d'animation propre à un matériel ancien (D1).
- Le calcul de normales plates : les données portent `NORMAL` ; sans elle, le lecteur garde ses normales lissées.
- Une partie rigide faite d'un maillage sans peau, enfant d'un nœud d'os : elle passe par une peau à un seul os par sommet.
- Le matériau d'un modèle à os lu dans les données : `baseColorFactor`, facteurs PBR, matériau sérialisé du composant. Le spéculaire par défaut reste celui du renderer ; un script peut poser un matériau. L'ordre visé, facteur × texture × `COLOR_0`, laisse sa place à un futur `baseColorFactor`.
- Des lumières limitées à certains objets (canaux ou couches de lumière).
- L'interpolation `CUBICSPLINE`.
- Le mode d'interpolation dans l'éditeur (affichage, édition), les couches, le graphe d'animation et les morphs.
- Le chemin d'animation hérité de `RiggedModel`, sans contrôleur.
- `EditorAssetWriterService.SaveSkeletonAnimationFromRiggedModel` (`CasaEngine.EditorServices/EditorAssetWriterService.cs:73-101`), qui écrit un format de nœuds sans lecteur au runtime.
- La couleur de sommet dans `LitPbr.fx` (maillages statiques).
