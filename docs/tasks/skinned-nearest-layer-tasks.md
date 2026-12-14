# Plan agent IA — Une seule couche pour les primitives en mélange d'un modèle à squelette

Plan d'exécution d'une demande de l'auteur du 2026-12-13 : un modèle à squelette rendu translucide doit pouvoir montrer une seule couche par pixel, la surface la plus proche, au lieu d'additionner toutes ses couches qui se recouvrent à l'écran. Le rendu actuel reste le défaut.
**Statut : approuvé par l'auteur le 2026-12-13 (« Oui, lancer le moteur »), exécution en mode AUTO.** P1 → P4 = (a), tels qu'écrits ci-dessous. Relecture neuve : REVISE, repris ; relecture de clôture : READY.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Une propriété par composant, `SkinnedMeshComponent.BlendLayering` (`AllLayers` par défaut, ou `NearestLayer`). En `NearestLayer`, avant la première couleur d'une primitive en mélange du composant, le moteur écrit la profondeur de toutes les primitives en mélange du composant, sans couleur ; la couleur de chacune n'est ensuite écrite que là où elle est la surface la plus proche. Effet : un personnage translucide, en mélange alpha à opacité unique (`BlendModeOverride = Alpha`, `Opacity`, ADR-0295) ou additif, a la même intensité partout, sans surépaisseur là où un bras passe devant le torse. Le premier usage attendu est le mélange alpha.

C'est l'option « Transparent Depth Prepass » de Unity HDRP ([Lit-Shader, HDRP 14](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@14.0/manual/Lit-Shader.html)), construite comme une passe `ColorMask 0` et `ZWrite On` de ShaderLab ([ColorMask](https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-color-mask), [ZWrite](https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-zwrite)) ; Godot 4 a une pré-passe voisine ([Standard Material 3D](https://docs.godotengine.org/en/stable/tutorials/3d/standard_material_3d.html), « Depth Pre-Pass »).

## État vérifié du dépôt (2026-12-13, `main` = `37298d31`)

- Une primitive en mélange d'un modèle à squelette est dessinée en `DepthStencilState.DepthRead` : testée contre la profondeur déjà écrite, elle n'écrit pas la sienne (`CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:774`). Toutes les couches d'un même composant qui se recouvrent sont donc mélangées : en `Additive` (`One/One`, `CasaEngine/Framework/Rendering/Models/SkinnedMaterialCoverage.cs:18-27`), elles s'additionnent.
- Elle n'entre pas dans la pré-passe de profondeur de la vue (ADR-0116) : `DrawSceneDepth` l'écarte si `coverage.IsBlend` (`SkinnedMeshRendererComponent.cs:504-507`). Cette pré-passe écrit une profondeur de vue dans une cible à part, pas dans le tampon de profondeur : elle ne sert pas ici.
- Les primitives en mélange sont mises en file dans `DrawRiggedModel` (`:639-645`), puis dessinées soit dans `Flush` triées par `TransparentOrder` (`:313-323`), soit par la file de la vue `ViewTransparentQueue` qui appelle `DrawTransparent` (`:367-383`).
- `SkinnedMeshInfo` est une classe, créée à chaque `AddMesh` (`:131-149`, déclaration `:1001-1035`) ; les propriétés par composant des ADR-0295 et 0296 y passent déjà (`BlendModeOverride`, `Opacity`, `BaseTint*`).
- `SkinnedMeshComponent` porte `BlendModeOverride` (`CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:155`), `Opacity` (`:163`), les copie (`:318`) et les passe à `AddMesh` (`:417`). Ces propriétés ne sont pas sérialisées ni montrées dans l'éditeur (`:160`).
- Démo du voisinage : `CasaEngine.Demos/Demos/SkinnedTintBlendDemo.cs`. Tests du voisinage : `CasaEngine.Tests/Animation/SkinnedMeshComponentTintBlendTests.cs`, `CasaEngine.Tests/Rendering/SkinnedMeshBlendOverrideGpuTests.cs`.
- Dernier ADR : 0314. Le numéro de ce chantier est le prochain libre à la fusion.
- Arbre de travail de `main` : deux dossiers non suivis `Projects/*/.casaeditor/` de l'auteur, à ne pas indexer.

## Décisions verrouillées (P1 → P4 = (a), 2026-12-13)

| Réf | Proposition |
|---|---|
| P1 | (a) Une énumération `SkinnedBlendLayering { AllLayers, NearestLayer }` plutôt qu'un booléen : une autre manière de garder une couche (cible à part) pourra s'y ajouter sans changer l'API. (b) Un booléen `TransparentDepthPrepass`. |
| P2 | (a) La pré-passe a lieu au premier dessin en couleur d'une primitive du composant, dans la file des transparents : les transparents déjà dessinés derrière restent visibles. **Limite** : la file trie chaque primitive par la profondeur de vue de son centre (`ViewTransparentQueue.cs:127-151`), toutes sources mélangées ; un transparent d'un autre composant situé derrière mais trié après la première primitive du composant est rejeté par la profondeur écrite, et caché là où le composant le couvre. (b) Avec les opaques, dans `DrawRiggedModel` : plus simple, mais un transparent placé derrière et dessiné plus tard (une ombre au sol, par exemple) serait caché. |
| P3 | (a) La pré-passe garde la technique, les paramètres et l'état de rastérisation de la passe de couleur, avec `ColorWriteChannels.None` et `DepthStencilState.Default` ; la passe de couleur se teste en `LessEqual` sans écriture. Les deux passes donnent ainsi la même profondeur. (b) Technique de profondeur seule : moins de coût de pixel, risque de profondeurs différentes. |
| P4 | (a) Propriété de runtime seulement, comme ADR-0295 et ADR-0296 ; la sérialisation et l'Inspector sont un point ouvert (O1). (b) Sérialisée et montrée dans l'Inspector dès ce chantier. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/skinned-nearest-layer`**, créée depuis `main`. Si `main` a bougé depuis `37298d31`, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Une seule tâche à la fois**, icône à jour, note de validation, **un commit par tâche** incluant ce fichier, message en anglais `type(area): summary`.
- **Ne jamais pousser.** La fusion reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` avant ✅ ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- `git add` fichier par fichier ; les dossiers `.casaeditor/` non suivis ne sont jamais indexés.
- Chemins chauds : aucune allocation, ni LINQ, ni closure dans le dessin ; l'état GPU modifié est restauré.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux.
- Démo : `SkinnedTintBlendDemo`, un état `Alpha` à opacité unique en plus de l'état `Additive`, et une touche de bascule `AllLayers` / `NearestLayer` ; en `NearestLayer`, plus de surépaisseur là où le modèle se recouvre (le disque devant le plan du modèle de la démo) ; un quad transparent d'un autre composant, placé derrière et dessiné avant le modèle, reste visible au travers.

---

## Phase 0 — API et ADR

### ✅ T0.1 — ADR et propriété du composant

- Objectif : la décision écrite et la propriété posée, sans effet sur le rendu.
- Fichiers : `docs/decisions/<prochain numéro>-skinned-meshes-can-blend-their-nearest-layer-only.md` (nouveau, modèle `docs/decisions/template.md`, statut `Proposed`) et `docs/decisions/README.md` ; `CasaEngine/Framework/Rendering/Models/SkinnedBlendLayering.cs` (nouveau, si P1 = (a)) ; `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs` (propriété, copie, passage à `AddMesh`) ; `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (champ de `SkinnedMeshInfo`, nouvelle surcharge d'`AddMesh` ; les surcharges existantes passent `AllLayers`) ; `CasaEngine.Tests/Animation/SkinnedMeshComponentTintBlendTests.cs` (défaut, copie).
- Étapes :
  1. Écrire l'ADR : contexte (couches additionnées), décision (P1 à P4), conséquences (coût d'une passe ; profondeur écrite dans le tampon principal, donc un transparent d'un autre composant dessiné après la pré-passe et situé derrière est caché là où le composant le couvre), sources citées ci-dessus.
  2. Ajouter la propriété et son transport, défaut `AllLayers`.
  3. Tests : défaut, copie par le constructeur de copie, valeur reçue par `SkinnedMeshInfo`.
- Validation : build, tests ; aucun test existant ne change.
- Commit : `feat(rendering): add a nearest-layer blend option to skinned mesh components`
- Note de validation (2026-12-13) : ADR-0316 `Proposed` ; `SkinnedBlendLayering` dans `CasaEngine/Framework/Rendering/Models/SkinnedBlendLayering.cs`. Build `CasaEngine.MonoGame.sln` : 0 erreur. Tests : 11 943 réussis sur 11 946 ; les 3 échecs (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, deux tests d'`OpenAlCallbackDeviceLossTests`) changent d'une exécution à l'autre et passent à la relance filtrée : instables, hors du périmètre. La valeur reçue par `SkinnedMeshInfo` est prouvée par les tests GPU de T1.1, qui passent par `AddMesh`.

## Phase 1 — Rendu

### ✅ T1.1 — Pré-passe de profondeur du composant et test de profondeur de la couleur

- Objectif : en `NearestLayer`, une seule couche par pixel.
- Fichiers : `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (dans `Flush` `:313-323` et `DrawTransparent` `:365-383`, avant la couleur du premier élément d'un `SkinnedMeshInfo` en `NearestLayer`, dessin de profondeur de toutes ses primitives en mélange ; un drapeau par `SkinnedMeshInfo` pour ne le faire qu'une fois par image ; état de profondeur de la couleur à `:774`) ; un état `DepthStencilState` en cache, `LessEqual` sans écriture, et un `BlendState` en cache avec `ColorWriteChannels.None`, à côté des états de `CasaEngine/Framework/Rendering/Models/SkinnedMaterialCoverage.cs:18-39` ; nouveau `CasaEngine.Tests/Rendering/SkinnedMeshNearestLayerGpuTests.cs`.
- Étapes :
  1. Pré-passe selon P2 et P3, sans allocation (drapeau dans `SkinnedMeshInfo`, aucune liste temporaire). Ses états (`BlendState` à `ColorWriteChannels.None`, `DepthStencilState.Default`) passent par `_stateCache.Apply` (`:775`), par les surcharges `blendOverride` et `depthOverride`, par exemple par un paramètre de `DrawRiggedMesh` : jamais d'écriture directe sur le device, que le cache (comparaison par référence, `RenderStateCache.cs:68-80`) ne verrait pas.
  2. Couleur en `LessEqual` sans écriture, par le même cache, pour les primitives d'un composant en `NearestLayer` ; `DepthRead` inchangé sinon.
  3. État GPU : `Flush` le restaure déjà dans son `finally` ; sur le chemin de la file, c'est la file qui restaure (`ViewTransparentQueue.cs:98-104`) ; `DrawTransparent` ne restaure rien de plus.
  4. Tests GPU, fond connu, chaque cas joué **par les deux chemins** : `Flush` sans file, et `FlushForView` suivi de `queue.Draw`, avec au moins deux éléments consécutifs du même composant dans la file (comme `SkinnedMeshBlendOverrideGpuTests.cs:303-309`) :
     - deux quads d'un même composant qui se recouvrent, en `Additive` : `AllLayers` donne fond + 2c, `NearestLayer` fond + c ;
     - les mêmes en `Alpha`, opacité a : `NearestLayer` donne fond·(1 − a) + c·a (une seule couche), `AllLayers` le mélange de deux couches ;
     - `AllLayers` identique au bit près à `main` dans tous les cas existants ;
     - un quad transparent d'un autre composant, derrière, trié **avant** la première primitive du composant : visible au travers (fond + c_autre + c en `Additive`) ;
     - le même trié **après** : caché là où le composant le couvre (fond + c en `Additive`), comme l'écrit la limite de P2 (a).
- Validation : build, tests ; tests existants de `SkinnedMeshBlendOverrideGpuTests` et `SceneDepthPrepassGpuTests` inchangés.
- Commit : `feat(rendering): draw only the nearest blended layer of a skinned mesh on request`
- Note de validation (2026-12-13) : `DrawNearestLayerDepth` écrit la profondeur des primitives en mélange du composant avant la couleur du premier de ses éléments, sur les deux chemins (`Flush`, `DrawTransparent`), par `DrawRiggedMesh(..., depthOnly: true)` : même technique et mêmes paramètres, `SkinnedMaterialCoverage.DepthOnlyBlendState` (`ColorWriteChannels.None`) et `DepthStencilState.Default`, par `_stateCache.Apply`. Écart à l'étape 2, sans effet sur le résultat : aucun état de profondeur nouveau pour la couleur, car `DepthStencilState.DepthRead` teste déjà en `LessEqual` sans écrire (test `TheColourPassDepthState_TestsLessEqual_WithoutWritingDepth`). Tests GPU `SkinnedMeshNearestLayerGpuTests` : `Additive` et `Alpha`, opacité 1 et 0,5, `AllLayers` et `NearestLayer`, chacun par `Flush` et par `FlushForView` + `queue.Draw` ; autre composant derrière trié avant (visible) et après (caché). Contre-essai : pré-passe désactivée, les deux tests GPU échouent. Build : 0 erreur. Tests : 11 947 réussis sur 11 949 ; les 2 échecs (`SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, `OpenAlCallbackDeviceLossTests`) passent à la relance filtrée : instables, hors du périmètre.

## Phase 2 — Démo et documentation

### ✅ T2.1 — Démo

- Objectif : voir la différence.
- Fichiers : `CasaEngine.Demos/Demos/SkinnedTintBlendDemo.cs` (un état `Alpha` à opacité unique dans `StateLabels`, `:50-57` ; une touche de bascule `AllLayers` / `NearestLayer` ; le libellé à l'écran ; un quad transparent d'une seconde entité, placé derrière le modèle) ; `CasaEngine.Demos/Content/demos-input.buttonsMapping` (nouvelle action `SkinnedTintBlend.Layering`, à côté de `SkinnedTintBlend.Next` et `SkinnedTintBlend.Mode`) ; `CasaEngine.Tests/Animation/SkinnedTintBlendDemoDataTests.cs` (obligatoire : nouvel état, nouvelle action).
- Validation : tests ; lancer la démo ; capture avant et après la bascule, en `Additive` et en `Alpha`, le quad de derrière visible.
- Commit : `feat(demos): toggle nearest-layer blending in the skinned tint and blend demo`
- Note de validation (2026-12-13) : sixième état « alpha, opacité 0,5, teinte rouge 1 » avant l'entité cachée ; copie du modèle à l'échelle 0,5, un mètre derrière, teinte finale bleue, `Alpha` à opacité 1, visible dans cet état seulement ; action `SkinnedTintBlend.Layering` (L, manette Y), libellé à l'écran ; variable de capture `CASAENGINE_SKINNED_TINT_LAYERING=1`. Tests de données : 4 réussis. Captures dans le dossier de travail hors dépôt (1024 × 768), pixels relevés au centre, sur le disque de gauche (x = 0,32) et sur celui de droite (x = 0,68) : `Additive`, toutes les couches (132, 116, 68), (4, 116, 68), (164, 116, 164) ; couche la plus proche (132, 116, 68), (0, 20, 20), (52, 20, 116). `Alpha`, toutes les couches (128, 0, 128), (64, 0, 128), (192, 0, 128) ; couche la plus proche (128, 0, 128), (0, 0, 255), (64, 0, 255) : la copie bleue reste visible sous le disque. Vue par l'auteur et acceptée à la recette T2.3 (2026-12-13).

### ✅ T2.2 — Documentation

- Fichiers : `docs/engine/pbr-rendering.md` (section `Transparency`), `docs/engine/skinned-mesh-animation.md`, `docs/engine/demos-check-notes.md` ; en-têtes `Verified against` à jour.
- Commit : `docs(rendering): document nearest-layer blending of skinned meshes`
- Note de validation (2026-12-13) : section `Transparency` de `pbr-rendering.md`, section du teint de `skinned-mesh-animation.md`, fiche de la démo dans `demos-check-notes.md` (six états, touche L, valeurs relevées sur les captures du 2026-12-13, teinte de base de l'état 5 comprise) ; en-têtes `Verified against` à `225eafe42`. Après la vérification indépendante (CONFIRMED, trois avis non bloquants) : limites ajoutées dans l'ADR et la doc (la profondeur reste jusqu'à la fin de l'image et cache aussi les particules et les lignes 3D placées derrière ; les texels d'alpha 0 écrivent la profondeur) ; point de relevé de la démo déplacé loin des bords des régions, ce qui corrige la valeur de la teinte de base de l'état 5, toutes couches, à gauche : (0, 0, 128).

### ✅ T2.3 — Recette de l'auteur

- Objectif : l'auteur voit la démo et accepte. Vérification indépendante avant (vérificateur neuf, contre la phrase « en `NearestLayer` une seule couche par pixel, `AllLayers` sans changement »).
- Note de validation (2026-12-13) : vérification indépendante CONFIRMED sur `d20b494d5` ; ses trois avis non bloquants sont repris dans `c860c4027`. Recette de l'auteur : « recette ok ». Pendant la recette, l'auteur a vu qu'en `AllLayers` la couleur du disque soustractif change avec l'angle de la caméra. Cause : le tri des transparents par le centre de chaque primitive (`TransparentOrder`, inchangé par ce chantier) inverse l'ordre disque/plan vu de biais, et une soustraction suivie d'une addition, bornées, ne commutent pas. Comportement existant avant ce chantier, hors périmètre ; `NearestLayer` n'en dépend pas.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Sérialiser `BlendLayering` et le montrer dans l'Inspector (P4 (b)), ou plus tard avec les autres propriétés de runtime des ADR-0295 et 0296 ? | T0.1 |
| O2 | Un composant en `NearestLayer` dont des primitives sont opaques : elles écrivent déjà leur profondeur ; la pré-passe ne touche que les primitives en mélange. À confirmer par le test. | T1.1 |

## Hors périmètre

- La composition dans une cible à part et la transparence tramée.
- Les modèles statiques (`StaticMeshRendererComponent`).
- La pré-passe de profondeur de la vue (ADR-0116) : inchangée.
