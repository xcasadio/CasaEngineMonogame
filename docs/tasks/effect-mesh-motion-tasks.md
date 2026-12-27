# Plan agent IA — Mouvements et tirages des éléments d'effet `.vfx`

Plan d'un chantier moteur qui ajoute cinq capacités aux effets visuels `.vfx` ([ADR-0351](../decisions/0351-visual-effect-assets.md) et suivantes) :

1. une **piste de rotation** d'un élément `mesh`, évaluée à chaque pas (trois axes) ;
2. une **texture animée par cases** (flipbook) sur un élément `mesh` : une case par image, une page toutes les N images ;
3. le **tirage, par particule, de la rangée** du flipbook d'un `.particle` (« Random Row ») ;
4. l'**orientation héritée de la racine** d'une entité cible, et pas seulement d'un os ;
5. une **ancre dont l'os est tiré au hasard** sur le squelette de la cible, avec une loi réglable, au moins « os suivant = (précédent + entier tiré dans [1, K]) modulo nombre d'os ».

Demande du coordinateur du 2026-12-22, d'après les réponses de l'auteur du même jour : un projet hôte a besoin de ces cinq capacités et s'arrête tant que le moteur ne les a pas. ADR réservée : **ADR-0384**. La phase 2 a sa propre ADR, **ADR-0385**, réservée par le coordinateur le 2026-12-22 (O16).

Réponses de l'hôte du 2026-12-22, prouvées sur ses données et transmises par le coordinateur : O2, O8, O12 et O13 sont tranchés (voir « Points ouverts »).

**État : approuvé le 2026-12-22** par le coordinateur, sur délégation de l'auteur, après la vérification indépendante du plan (APPROVE avec réserves R1 à R4, appliquées dans ce fichier). Les points ouverts encore ouverts sont pris à leur recommandation. Lancement ordonné par l'auteur, cité mot pour mot : « Oui, lance — Les réserves sont appliquées, puis le code commence, phase 1 puis phase 2. La recette se fera sur captures. »

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Livrer, en deux phases livrables séparément :

- **Phase 1 (points 1 à 3), le mouvement et l'image** : une piste `rotation` sur les éléments `mesh` ; un objet `flipbook` sur les éléments `mesh` (grille de cases d'un atlas, cadence, pages) ; un mode « une rangée » du flipbook des particules, avec une rangée fixe ou tirée à la naissance de chaque particule.
- **Phase 2 (points 4 et 5), l'ancre** : `inherit_bone_rotation` et `offset_in_bone_space` admis sans `bone`, pour lire les axes rigides de la racine de la cible ; des marches d'os (`bone_walks`) déclarées dans l'effet, que l'ancre d'un `mesh` ou d'un `particles` cite pour tirer son os à l'activation de l'élément.

Pour chaque capacité : format additif (les fichiers existants sont relus et réécrits à l'octet près), validation avec le chemin de la clé fautive, runtime exact au pas d'une horloge du jeu et sans allocation par pas, dessin au temps de rendu de l'horloge (ADR-0378), éditeur (inspecteur, timeline, aperçu, annulation), tests, échantillon catalogué, documentation et recette de l'auteur sur captures.

Ce qui n'est pas livré est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-22, `main` local `a065f1ec1`)

Lu dans le worktree `chantier/effect-mesh-motion`, créé depuis `a065f1ec1`. Aucune modification préexistante dans l'arbre de travail.

### Point 1 — rotation d'un `mesh` : absente, une rotation fixe existe

- `VisualEffectProperty` (`CasaEngine/Framework/Effects/VisualEffectElements.cs:23`) n'a que `Scale`, `Color`, `Opacity`, `TintColor`, `TintAmount`, `Blend`, `Layering`, `Visible`. Aucune piste de rotation.
- `VisualEffectMeshElement.RotationDegrees` (`VisualEffectElements.cs:351`) est une rotation fixe. `BuildMesh` la compose une fois par `Quaternion.CreateFromYawPitchRoll(Y, X, Z)` dans `model.LocalOrientation` et la garde dans `state.ElementOrientation` (`VisualEffectRuntime.cs:442-451`).
- `Place` n'écrit l'orientation de la racine que si l'ancre hérite de l'os : `Concatenate(ElementOrientation, anchor.Last.Rotation)` (`VisualEffectRuntime.cs:1168-1172`). Sans héritage, l'orientation n'est jamais réécrite après la construction.
- `EffectTrackKind.Vector3` existe (`EffectTrack.cs`) et sert déjà à `scale` vectoriel : une piste de trois nombres interpolée `step`, `linear` ou `ease` est disponible telle quelle.
- Au temps de rendu, l'orientation de la racine est interpolée par `Quaternion.Slerp` entre deux pas (`CasaEngine/Core/Math/LocalTransform.cs:229`, `:260`, ADR-0378).

### Point 2 — flipbook sur un `mesh` : absent

- `StaticModelEffectDraw` (`CasaEngine/Framework/Rendering/Models/StaticModelEffectDraw.cs`) porte le mode de mélange, l'opacité, la couleur, la teinte de base et `DoubleSided`, pas de transformation d'UV.
- `StaticEffectMaterial.Bind` (`CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs:84-96`) pose les matrices, la couleur, l'opacité, la teinte et la texture ; les techniques `UnlitEffect_*` de `CasaEngine/Content/Shaders/UnlitTexture.fx` (constantes à partir de la ligne 85, compilées par `CasaEngine/Content/Content.mgcb:163-167`) recopient l'UV du sommet sans le transformer (`output.TexCoord = input.TexCoord`, `UnlitTexture.fx:117`, `:126`).
- Le renderer de particules garde **son propre clone** de `UnlitTexture.fx` pour les particules `Mesh` (`ParticleRendererComponent.cs:68-75`) : une constante ajoutée garde sa valeur par défaut tant qu'il ne la pose pas.
- Précédent de format : ADR-0351 P10 a déjà ajouté quatre techniques et deux constantes à ce shader sans toucher aux techniques canoniques.
- Le dessin par pas d'ADR-0378 garde un état avant (P) et après (L) des valeurs du `StaticModelEffectDraw` (`EffectElementRenderState.cs:219`, `StepState(bool Visible, StaticModelEffectDrawValues Values)`) : une valeur d'UV ajoutée doit entrer dans ces valeurs, sinon la case serait dessinée un pas avant la pose.
- Contournement possible sans moteur : un modèle par case, montré tour à tour par des pistes `visible`. Lourd à éditer et contraire à la règle d'un format éditable (« Équivalent moderne »).

### Point 3 — rangée tirée par particule : absente, une case de départ tirée existe

- `ParticleFlipbookModule` (`CasaEngine/Framework/Particles/Authoring/ParticleEmitterDefinition.cs:566-600`) : `Columns`, `Rows`, `FrameCount`, `RandomStartFrame`, `FramesPerSecond`, `FrameOverLifetime`. Les cases se suivent sur toute la planche ; il n'y a pas de mode « une rangée ».
- À la naissance, `RandomStartFrame` tire une case de départ dans `[0, EffectiveFrameCount - 1]` (`ParticleRuntimeModuleInterfaces.cs:75-79`). La case courante vient de `ResolveFlipbookFrame` et `ResolveFlipbookFrameStep` (`ParticleEmitterRuntime.cs:821-870`), qui bouclent par modulo sur `EffectiveFrameCount`.
- Le renderer convertit l'indice de case en colonne et rangée (`column = index % columns`, `row = index / columns`, `ParticleRendererComponent.cs:483-495`) : une case calculée comme `rangée × colonnes + case dans la rangée` se dessine sans changer le renderer ni le paquet.
- Précédent de tirage : le module `flip` est tiré en dernier et seulement pour une probabilité non nulle, « so an emitter without flips keeps the random sequence it always had » (`ParticleRuntimeModuleInterfaces.cs:81-87`).
- `.particle` : `CurrentVersion = 5` (`ParticleEffectAsset.cs:12`).

### Point 4 — orientation de la racine : absente pour l'ancre, déjà lue ailleurs

- `inherit_bone_rotation` et `offset_in_bone_space` exigent une cible unique **et** un os (`EffectAnchorData.RequiresBonePose`, `HasSingleBone`, `VisualEffectElements.cs:290-295` ; refus au démarrage `VisualEffectRuntime.cs:819-823` et à la validation `VisualEffectValidator.cs:396`).
- Le moteur lit déjà les **axes rigides de la racine** d'une entité sans os à deux endroits : `AnchorState.TryReadRigidFrame` pour le `trail` (`VisualEffectRuntime.cs:1640-1663`, `root.WorldMatrixWithScale` puis `TryReadRigidRotation`, échelle et cisaillement retirés) et `velocity_frame` sans `bone` (« the entity root supplies the rotation », `docs/engine/visual-effects.md`, section « Initial particle velocity frame »).
- Une ancre sans os ne transmet donc aujourd'hui que la position de la racine ; l'élément garde l'orientation de son modèle.

### Point 5 — os tiré au hasard : absent

- L'os d'une ancre est un nom fixe (`EffectAnchorData.Bone`), résolu une fois au démarrage par `CutsceneActionCoroutineFactory.TryGetJointSource` (`CutsceneActionCoroutineFactory.cs:1334-1362`) sur le `SkinnedMeshComponent` racine, sinon le premier trouvé, et sa `CurrentModelPose`.
- Le squelette (`SkeletonDefinition`, `CasaEngine/Framework/Animations/SkeletonDefinition.cs`) compte **tous les nœuds** du glTF ; un joint est un os de la peau quand `SkinPaletteIndex >= 0`, un point d'attache sinon (`SkeletonJointDefinition.cs:5-10`, `docs/editor/world-viewport-joints-and-attach-points.md`). « Le nombre d'os » doit donc être défini (O12).
- Le lecteur glTF réserve l'indice de palette 0 à un os factice (« Bone palette index 0 is a dummy, exactly like the Assimp loader », `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:153`, `CreateDummyFlatListNodeZero`, `:315-323`). Ce nœud entre dans `FlatListToBoneNodes`, pas dans `FlatListToAllNodes` (`:180`, `:385`), dont `RiggedModel` tire les joints du squelette (`CasaEngine/Framework/Rendering/Models/RiggedModel.cs:940-961`) : aucun joint n'a la palette 0, et les os de la peau ont les palettes 1 à n. L'hôte a mesuré sur trois modèles que son os i a la palette i + 1.
- Aléa disponible : `ParticleRandom` (xorshift32, `NextInt(min, max)` inclusif, `Authoring/ParticleRandom.cs:53-63`) ; la graine d'un jeu d'effet est celle de l'asset ou le paramètre réservé `seed`, et la graine des particules d'un élément est « graine + indice de l'élément » (ADR-0351 P9, P11).
- Contournement possible : l'hôte tire l'os et joue un effet par élément avec une ancre qu'il donne (`CutsceneDirector.PlayEffect`). L'auteur a choisi le module moteur le 2026-12-22.

### Format `.vfx`

- `VisualEffectAsset.CurrentVersion = 5` (`VisualEffectAsset.cs:14-19`) ; l'écrivain pose la plus petite version qui représente l'asset (1 à 5) et le lecteur refuse une clé employée sous une version trop ancienne (`VisualEffectAssetJsonSerializer.cs:110-175`). Aucune branche en cours ne passe le `.vfx` ou le `.particle` au-delà de 5 (vérifié dans les worktrees `particle-overlife`, `particle-events`, `attach-points`, `vfx-editor`, `gestures-hit`).

## Équivalent moderne

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. (Règle de l'auteur du 2026-12-22, transmise par le coordinateur.)

| Point | Unity (Shuriken, VFX Graph, Shader Graph) | Unreal (Niagara) | Godot 4 | Choix de ce plan |
|---|---|---|---|---|
| 1. Rotation à clés | Angles d'Euler d'un `Transform` animés ; ordre documenté : « rotations are performed around the Z axis, the X axis, and the Y axis, in that order » ([Transform.eulerAngles](https://docs.unity3d.com/ScriptReference/Transform-eulerAngles.html)) | Orientation des maillages de particules par les modules de mise à jour ([Particle Update group reference](https://dev.epicgames.com/documentation/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine) ; contenu exact du module non relu pour ce plan) | Propriété `rotation` de `Node3D` animable, composée selon `rotation_order` (six ordres, défaut YXZ) ([Node3D](https://docs.godotengine.org/en/stable/classes/class_node3d.html)) | Piste `rotation` en degrés, trois axes, interpolée comme les autres pistes, composée comme `rotation_degrees`. Écart assumé : pas de vitesse angulaire intégrée (une piste linéaire à deux clés donne une vitesse constante, exacte au pas). |
| 2. Flipbook sur un maillage | Nœud Flipbook du Shader Graph (UV, Width, Height, Tile ; [Flipbook Node](https://docs.unity3d.com/Packages/com.unity.shadergraph@12.1/manual/Flipbook-Node.html)) | Sub UV du renderer de maillages : `UNiagaraMeshRendererProperties.SubImageSize`, un `FVector2D` qui donne les colonnes en X et les rangées en Y ([référence de l'API](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/Niagara/UNiagaraMeshRendererProperties), R3) | `uv1_offset` et `uv1_scale` de `BaseMaterial3D` animables, `particles_anim_h_frames` / `_v_frames` ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)) | Grille de cases d'un seul atlas, transformation d'UV par instance (échelle et décalage), case par la cadence, page par blocs de cases. Écart assumé : les « pages » sont des blocs de cases du même atlas, pas des textures séparées ni un `Texture2DArray`. |
| 3. Rangée tirée | Texture Sheet Animation, `Animation: Single Row`, `Row Mode: Random` (une rangée par particule) ou `Custom` (rangée fixe) ([module](https://docs.unity3d.com/Manual/PartSysTexSheetAnimModule.html), [rowMode](https://docs.unity3d.com/2023.2/Documentation/ScriptReference/ParticleSystem.TextureSheetAnimationModule-rowMode.html)) | — | — | Même modèle que Unity : `animation: single_row`, `row_mode: random` ou `fixed` avec `row`. |
| 4. Rotation de la racine | — | `AttachToComponent(Parent, Rules, SocketName)` : la règle de rotation (`KeepRelative`, `KeepWorld`, `SnapToTarget`) vaut pour un socket ou pour le composant lui-même ([FAttachmentTransformRules](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/FAttachmentTransformRules), [EAttachmentRule](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/EAttachmentRule)) | Enfant d'un `Node3D` : hérite de sa transformation | L'os devient facultatif pour les deux options d'axes rigides : sans os, la racine de la cible, comme `velocity_frame` et `trail` le font déjà. |
| 5. Os tiré au hasard | — | Interface de données Skeletal Mesh : os filtrés (« Filtered Bones »), accès aléatoire `RandomFilteredBone` ([NiagaraDataInterfaceSkeletalMesh](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraDataInterfaceSkeletalMesh)) | — | Marche d'os déclarée dans l'effet, lois `uniform` et `walk`, liste d'os candidats. Écart assumé : la marche `walk` n'est pas un module Niagara (elle s'y écrit en module personnalisé) ; le tirage se fait par élément, pas par particule. |

## Format proposé

### Phase 1 — `.vfx` version 6, `.particle` version 6

Piste `rotation` (élément `mesh` seulement) et objet `flipbook` d'un `mesh` :

```json
{
    "type": "mesh",
    "name": "Crystal",
    "model": "00000000-0000-0000-0000-000000000000",
    "blend": "additive",
    "rotation_degrees": { "x": 0, "y": 0, "z": 0 },
    "flipbook": { "columns": 2, "rows": 4, "cells_per_page": 4, "frames_per_page": 8, "frames_per_second": 15 },
    "tracks": {
        "rotation": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0, "z": 0 } }, { "t": 1, "v": { "x": 337.5, "y": 168.75, "z": 84.375 } } ] }
    }
}
```

- **`rotation`** : `{x,y,z}` en degrés, ajoutés axe par axe à `rotation_degrees`, puis composés comme `rotation_degrees` (O1) ; `step`, `linear` (défaut) ou `ease` ; `scale_by`, `min`, `max` admis. Avec `inherit_bone_rotation`, la rotation de l'élément reste appliquée avant celle de l'ancre.
- **`flipbook`** (O4 à O7) : `columns`, `rows` (grille de l'atlas, 1 par défaut), `frames_per_second` (> 0, requis), `cells_per_page` (C, défaut `columns × rows`), `frames_per_page` (N, défaut C), `start_frame` (défaut 0). À l'image `f = floor(âge × fps)` de l'élément (`floor(k × fps / c)` au pas, tolérance 1e-9 comme les particules), la case dans la page est `f mod C`, la page `floor(f / N) mod (columns × rows / C)`, la case de l'atlas `page × C + case`, rangée par rangée à partir du haut comme les particules. Les UV du modèle couvrent une case, de 0 à 1 (O5). `columns × rows` doit être un multiple de C.
- `.particle`, module `flipbook` : `animation` (`whole_sheet` par défaut, `single_row`), `row_mode` (`fixed` par défaut, `random`), `row` (défaut 0). En `single_row`, `frame_count` compte les cases d'une rangée (au plus `columns`) et la case dessinée est `rangée × columns + case`. La rangée `random` est tirée à la naissance, après tous les tirages existants (O9).
- Version : 6 seulement si un `rotation`, un `flipbook` de `mesh` (`.vfx`) ou un `single_row` (`.particle`) existe ; sinon version et octets inchangés. Un lecteur de version 5 refuse un fichier de version 6 (`CanMigrate`) ; une clé de version 6 lue sous une version plus ancienne est refusée avec « requires visual effect version 6 » (ou « particle version 6 »).

### Phase 2 — `.vfx` version 7 (O15)

```json
{
    "bone_walks": { "sparks": { "target": "$target", "law": "walk", "step_min": 1, "step_max": 16, "initial": 0 } },
    "elements": [
        { "type": "particles", "particle": "…", "anchor": { "target": "$target", "bone_walk": "sparks", "follow": false } },
        { "type": "mesh", "model": "…", "anchor": { "target": "$target", "inherit_bone_rotation": true, "offset_in_bone_space": true, "offset": { "x": 0, "y": 0, "z": 1.2 } } }
    ]
}
```

- **Racine** (O10) : `inherit_bone_rotation` et `offset_in_bone_space` admis sans `bone`. Sans os, ils lisent les axes rigides de la racine de la cible (ou de son descendant par `child_path`), échelle et cisaillement retirés, par le même calcul que `trail` et `velocity_frame`. Avec un os, rien ne change. Une cible unique reste requise.
- **`bone_walks`** (O11 à O14) : objet de l'asset, nom → marche. `target` (nom ou `$rôle`, `child_path` facultatif), `law` (`uniform` : indice tiré dans `[0, n − 1]` ; `walk` : `(précédent + entier tiré dans [step_min, step_max]) mod n`), `step_min` (défaut 1), `step_max` (requis pour `walk`), `initial` (rang « précédent » avant le premier tirage, défaut 0 ; l'hôte l'emploie à 0, O13), `bones` (`skin` par défaut : les joints dont `SkinPaletteIndex >= 0`, rangés par palette croissante ; ou une liste de noms). **Numérotation (O12)** : la loi tire un **rang** dans la liste des candidats, de 0 à n − 1, jamais un indice de palette ni un indice de joint ; avec `skin`, n est le nombre d'os de la peau, et le rang r désigne l'os de palette r + 1 quand la palette 0 est l'os factice du lecteur glTF. Une ancre cite une marche par `bone_walk`, à la place de `bone` ; la cible de l'ancre doit être celle de la marche. Chaque élément qui la cite tire un os à son activation, dans l'ordre des pas d'activation puis des indices d'éléments. Un flux aléatoire par marche, de graine dérivée de la graine du jeu et de l'indice de la marche (O14).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un seul plan moteur pour les cinq capacités (réponse de l'auteur du 2026-12-22, transmise par le coordinateur). |
| D2 | L'os d'une ancre tiré au hasard est un module du moteur, avec une loi réglable, au moins « os suivant = (précédent + entier tiré dans [1, K]) modulo nombre d'os », sur le modèle de l'échantillonnage d'un squelette de Niagara (réponse de l'auteur du 2026-12-22). |
| D3 | L'auteur valide la recette sur captures. |
| D4 | ADR réservées : ADR-0384 (phase 1) et ADR-0385 (phase 2), par le coordinateur le 2026-12-22. |
| D5 | Branche `chantier/effect-mesh-motion` depuis `main` `a065f1ec1`. Si `main` a bougé au lancement, demander la base à l'auteur avant tout code. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/effect-mesh-motion`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` pour les tâches d'éditeur) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Nommage** : aucun fichier, commit, asset d'échantillon ni texte ne nomme le projet hôte ni sa source ; contrôle par `git show <sha> | grep -niE` avec le motif du coordinateur avant chaque commit.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (pas d'effet, commit, dessin, naissance de particule) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 0 échec ; les tests de zéro allocation passent en suite filtrée et en suite complète (voir [alloc-test-stability-tasks.md](alloc-test-stability-tasks.md) pour l'instabilité connue).
- Compatibilité : chaque `.vfx` et `.particle` de `Projects/` est relu puis réécrit à l'octet près (test golden).
- `python -I Tools/check_docs.py --strict` : 0 erreur.
- Recette : captures de l'échantillon catalogué aux pas listés dans T1.6 et T2.5, regardées par l'auteur.

---

## Phase 0 — Décisions

### ✅ T0.1 — ADR-0384 (phase 1)

- Objectif : enregistrer les choix approuvés des points ouverts de la phase 1 (O1 à O9, O15, O16) en anglais, avec l'équivalent moderne cité. ADR-0385 est écrite en tête de la phase 2 (T2.0), pour que la phase 1 se fusionne seule sans ADR sans code (détail non bloquant de la vérification du plan).
- Fichiers : `docs/decisions/0384-effect-mesh-rotation-flipbook-and-particle-rows.md` (titre indicatif), `docs/decisions/README.md`.
- Étapes :
  1. Écrire ADR-0384 (`Proposed`) : piste `rotation`, `flipbook` de `mesh`, `single_row` des particules, versions, limites.
  2. L'indexer dans `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` ; relecture du contrôle de nommage.
- Commit : `docs(decisions): record effect mesh rotation, mesh flipbooks and particle rows`
- Fait (2026-12-22) : ADR-0384 `Proposed`, indexée. Elle ajoute une précision issue de la validation du format : `row_mode` et `row` sont refusés hors `single_row`, `row` est refusé avec `random`. `check-docs.sh --strict --only` sur l'ADR, l'index et ce plan : 0 violation.

---

## Phase 1 — Rotation, flipbook de `mesh`, rangée des particules (points 1 à 3)

### ✅ T1.1 — Format `.vfx` v6 et `.particle` v6

- Objectif : modèle, sérialisation et validation des trois ajouts de la phase 1.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectElements.cs` (`VisualEffectProperty.Rotation` ajouté en dernier, `IsAllowed` : `mesh` seulement ; `VisualEffectMeshFlipbook`, `VisualEffectMeshElement.Flipbook`), `VisualEffectAsset.cs` (`MeshMotionVersion = 6`, `CurrentVersion = 6`), `Serialization/VisualEffectAssetJsonSerializer.cs`, `VisualEffectValidator.cs` ; `CasaEngine/Framework/Particles/Authoring/ParticleEmitterDefinition.cs` (`ParticleFlipbookModule.Animation`, `RowMode`, `Row`, validation), `ParticleEffectAsset.cs`, `Serialization/ParticleEffectAssetJsonSerializer.cs` ; tests `CasaEngine.Tests/Effects/VisualEffectMeshMotionFormatTests.cs`, `CasaEngine.Tests/Particles/ParticleFlipbookRowFormatTests.cs`.
- Étapes :
  1. Ajouter les types et clés ; les valeurs par défaut ne s'écrivent pas.
  2. Version écrite : 6 seulement si un ajout est employé ; refus sous une version plus ancienne avec le chemin de la clé.
  3. Validation : `frames_per_second` fini et > 0 ; `columns`, `rows`, `cells_per_page`, `frames_per_page` entiers > 0 ; `columns × rows` multiple de `cells_per_page` ; `start_frame` ≥ 0 ; `rotation` sur un autre type que `mesh` refusé ; `single_row` avec `frame_count > columns` refusé ; `row` dans `[0, rows − 1]`.
  4. Tests : aller-retour, refus sous v5, fichiers de `Projects/` réécrits à l'octet près, messages d'erreur.
  5. **Empreinte des `.particle` (R4).** Aucun test d'empreinte des `.particle` de `Projects/` n'existe à `a065f1ec1` (celui des `.vfx` est `VisualEffectTrailFormatTests.ProjectEffects_AreWrittenBackWithTheBytesOfTheBaseCommit`) : T1.1 le crée, sur le même modèle (SHA-256 du texte que le sérialiseur de la base écrit pour chaque `.particle`, version relue égale, deux écritures identiques). Les échantillons créés par ce plan (`MeshMotion.vfx` et son `.particle` en T1.6, `AnchorDraws.vfx` en T2.5) n'ont pas d'empreinte de la base : ils entrent dans la liste des fichiers des deux tests comme le `HandTrail.vfx` d'ADR-0380, relus et réécrits à leur version (6 ou 7) avec les octets de leur fichier.
- Validation : build moteur ; tests du format et suite `Effects` et `Particles`.
- Commit : `feat(effects): add mesh rotation tracks, mesh flipbooks and particle row modes to the formats`
- Fait (2026-12-22) : formats, validation et tests (`VisualEffectMeshMotionFormatTests`, `ParticleFlipbookRowFormatTests`, `ParticleProjectFilesFormatTests` pour R4, 16 `.particle` de `Projects/` avec les empreintes du sérialiseur de la base). Corrections liées : les tests qui attendaient la version 5 comme version courante (`ParticleEffectAssetJsonSerializerTests`, `VisualEffectTrailFormatTests`) et `VisualEffectAssetEditing.GetDefaultValue`, qui doit connaître la nouvelle propriété (défaut zéro, 8 pistes au lieu de 7). Build des deux solutions : 0 erreur ; suite complète : 13 912 réussis, 0 échec.

### ✅ T1.2 — Piste de rotation au runtime

- Objectif : l'orientation d'un `mesh` suit sa piste `rotation` à chaque pas, exacte au pas et sans allocation.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` (`ResolveTracks`, `BuildMesh`, `ApplyMesh` ou `Place`) ; tests `CasaEngine.Tests/Effects/VisualEffectMeshRotationTests.cs`.
- Étapes :
  1. Garder les degrés de base (`rotation_degrees`) dans l'état de l'élément ; à chaque avance, `ElementOrientation = Compose(base + piste(t))` par la même fonction que `BuildMesh`.
  2. Écrire `Root.LocalOrientation` à chaque avance quand une piste existe, avec ou sans héritage d'os (`Concatenate(ElementOrientation, rotation de l'ancre)` inchangé).
  3. Test qui fixe l'ordre de composition existant (O2, tranché) : l'orientation de `rotation_degrees` (x, y, z) et de la piste est égale à M = Ry·Rx·Rz en vecteurs colonnes, Z appliqué d'abord à un sommet, à 1e-6 près, sur plusieurs triplets d'angles dont des angles au-delà de 180° ; le résultat va en mots dans ADR-0384 et `visual-effects.md`.
  4. Tests : valeur au pas k pour `step`, `linear`, `ease` ; `scale_by` ; héritage d'os ; **`follow: false` + `inherit_bone_rotation` + piste `rotation` (R2)** : l'ancre garde son `Last` et l'orientation de l'élément est quand même réécrite à chaque pas, composée avec la rotation gardée de l'ancre ; horloge de rendu (orientation interpolée par slerp entre deux pas) ; zéro allocation sur 200 pas.
- Validation : build ; tests `Effects`.
- Commit : `feat(effects): drive the orientation of effect meshes with a rotation track`
- Fait (2026-12-22) : `ComposeRotation` partagée par `BuildMesh` et la piste, orientation réécrite à chaque pas dans `ApplyMesh` (avec la rotation gardée de l'ancre, `follow: false` compris). L'ordre Ry·Rx·Rz est écrit dans ADR-0384 ; `visual-effects.md` le reçoit en T1.6 avec la documentation de la phase. Tests `Effects` : 329 réussis, 0 échec. Le test d'horloge de rendu lit P et L après le commit du pas 2 (un commit au même instant garde l'état P, comme `AtAlphaOne_TheLastStepIsDrawn_AndACommitAtTheSameInstantKeepsTheStateBefore`).

### ✅ T1.3 — Flipbook d'un `mesh` : shader, matériau et runtime

- Objectif : la case de l'atlas d'un `mesh` change selon la loi du flipbook, dessinée par pas avec la pose (ADR-0378).
- Fichiers : `CasaEngine/Content/Shaders/UnlitTexture.fx` (constante `EffectUvTransform`, `float4` échelle xy et décalage zw, défaut `(1, 1, 0, 0)`, lue par les seuls sommets des techniques `UnlitEffect_*`), `CasaEngine/Framework/Rendering/Shaders/ShaderParameterNames.cs`, `StaticEffectMaterial.cs` (`UvTransform` posé à **chaque** `Bind`, identité sans flipbook), `StaticModelEffectDraw.cs` et `StaticModelEffectDrawValues` (valeur ajoutée, donc P et L), `VisualEffectRuntime.cs` (loi de case) ; tests `CasaEngine.Tests/Effects/VisualEffectMeshFlipbookTests.cs`, `CasaEngine.Tests/Rendering/StaticModelEffectGpuTests.cs`.
- Étapes :
  1. Ajouter la constante et la transformation `uv × échelle + décalage` aux deux sommets d'effet ; les techniques canoniques ne changent pas.
  2. Poser la transformation dans tous les emplacements texturés du modèle (O7).
  3. Calculer l'image par l'âge de l'élément (O6), la case et la page par la loi du format ; aucune allocation.
  4. Tests : case et page aux pas 0 à 2N + 1 ; `start_frame` ; transformation identité bit à bit sans flipbook (pixels inchangés) ; pixels d'un atlas à cases de couleurs unies sur un vrai périphérique ; P et L au commit ; le renderer de particules `Mesh` reste à l'identité.
- Validation : build ; tests `Effects` et `Rendering`.
- Commit : `feat(effects): animate effect mesh textures with a cell flipbook`
- Fait (2026-12-22) : constante `EffectUvTransform` lue par les deux sommets d'effet, `UvTransform` de `StaticEffectMaterial` posé à chaque `Bind`, valeur de `StaticModelEffectDrawValues` (P et L), image comptée depuis l'activation de l'élément (pas du jeu ou temps du monde). Constat : le clone du shader que garde le renderer de particules part des valeurs du shader partagé, case comprise ; l'identité vient de ce que chaque particule `Mesh` lie le `StaticModelEffectDraw` de son émetteur, qui ne pose jamais de case. Le test GPU le prouve sur le clone. Tests `Effects`, `Rendering` et particules : 0 échec ; build des deux solutions.

### ✅ T1.4 — Rangée fixe ou tirée du flipbook des particules

- Objectif : `single_row` avec `row_mode` `fixed` ou `random`, exact au pas.
- Fichiers : `CasaEngine/Framework/Particles/Runtime/Particle.cs` (`FlipbookRow`), `ParticleRuntimeModuleInterfaces.cs` (tirage), `ParticleEmitterRuntime.cs` (`ResolveFlipbookFrame`, `ResolveFlipbookFrameStep`) ; tests `CasaEngine.Tests/Particles/ParticleFlipbookRowTests.cs`.
- Étapes :
  1. À la naissance, en `single_row` : rangée fixe, ou `random.NextInt(0, rows − 1)` tiré après tous les tirages existants.
  2. Case dessinée : `rangée × columns + (case de départ + avance) mod frame_count` ; le mode `whole_sheet` ne change pas.
  3. Tests : séquence aléatoire d'un émetteur sans `single_row` inchangée (mêmes valeurs pour la même graine) ; rangées tirées identiques pour une graine ; couverture des rangées sur 1 000 naissances ; cadence et courbe ; copie P et L d'ADR-0378 ; zéro allocation.
- Validation : build ; tests `Particles`.
- Commit : `feat(particles): play one flipbook row per particle, fixed or drawn at birth`
- Fait (2026-12-22) : `Particle.FlipbookRow` posé à chaque naissance, la rangée `random` tirée en dernier, après l'orientation du mesh ; `FlipbookFrame` porte la case de l'atlas (`rangée × columns + image`), donc l'instantané d'ADR-0378 la copie sans code de plus. La case de naissance est calculée à la fin de la naissance (elle ne tire rien). Les séquences existantes sont gardées par `ParticleLegacyBaselineTests`, inchangés. Tests `Particle` : 528 réussis, 0 échec.

### ✅ T1.5 — Éditeur de la phase 1

- Objectif : éditer, annuler et prévisualiser les trois ajouts.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs`, `ParticleAssetEditing.cs`, `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs`, `ParticleAssetInspectorPanel.cs` ; tests `CasaEngine.Tests/EditorServices/Effects/VisualEffectAssetEditingTests.cs`, `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`, `ParticleAssetInspectorPanelTests.cs`.
- Étapes :
  1. `mesh` : `rotation` offerte dans **Tracks** et sur la timeline (clé `{x,y,z}`) ; groupe **Flipbook** (activer, colonnes, rangées, cases par page, images par page, images par seconde, image de départ).
  2. `.particle` : lignes **Animation** et **Row mode** (et **Row** en `fixed`) du module flipbook.
  3. Chaque édition passe par `EditorHistoryService` ; une valeur refusée laisse l'effet inchangé et donne la raison.
  4. Aperçu : l'aperçu existant joue les ajouts sans code de plus (vérifié par un test de lecture au pas).
- Validation : build éditeur ; tests `EditorServices` et `Editor`.
- Commit : `feat(editor): edit mesh rotation tracks, mesh flipbooks and particle row modes`
- Fait (2026-12-22) : la piste `rotation` est offerte par `GetAddableProperties` et éditée comme toute piste vectorielle (la timeline est générique, sans code de plus) ; groupe **Flipbook** du `mesh` par `VisualEffectAssetEditing.TrySetMeshFlipbook` et `TryEditMeshFlipbook` (édition sur une copie, refusée avec la raison du format) ; `cells_per_page` et `frames_per_page` égaux à leur défaut repassent à la clé absente ; un flipbook activé part de 10 images par seconde (`DefaultMeshFlipbookFramesPerSecond`, valeur d'éditeur : le format exige une valeur). Particules : lignes **Flipbook Animation**, **Flipbook Row Mode** et **Flipbook Row** ; `single_row` plus long que les colonnes est refusé avec sa raison, revenir à `whole_sheet` efface `row_mode` et `row` (que le format refuse hors `single_row`), la rangée est bornée à `rows − 1`. Aperçu : test de lecture au pas sans code d'aperçu. Build des deux solutions : 0 erreur ; tests `Editor` et `EditorServices` : 0 échec.

### ✅ T1.6 — Échantillon, documentation et recette sur captures

- Objectif : un effet catalogué que l'éditeur ouvre et prévisualise, et les captures de recette.
- Fichiers : `Projects/SkinnedAnimationSample/Effects/MeshMotion.vfx`, un modèle statique et un atlas de cases numérotées créés pour l'échantillon (aucune donnée tierce), un `.particle` à deux rangées, `Projects/SkinnedAnimationSample/README.md`, `docs/engine/visual-effects.md`, `docs/engine/particle-system-features.md`, `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Effet : un `mesh` qui tourne sur trois axes avec un flipbook de 2 pages × 4 cases, et des particules à deux rangées tirées.
  2. Captures de l'aperçu à 15 pas par seconde, aux pas 0, 1, 2, 3, 4, 8, 9 et 16, par la commande de capture de l'éditeur (ADR-0092) ; un tableau donne pour chaque pas l'angle attendu et la case attendue.
  3. Documentation : clés, lois, limites, ordre de composition (T1.2).
- Validation : `bash Tools/check-docs.sh --strict` ; échantillon ouvert dans l'éditeur ; captures remises à l'auteur. La tâche reste 🧪 jusqu'à sa recette.
- Commit : `docs(effects): sample and document mesh rotation, mesh flipbooks and particle rows`
- Fait (2026-12-22) : `Tools/generate-mesh-motion-sample.py` écrit une carte de 1 m (`Models/MeshMotion/`), un atlas de 4 × 2 cases numérotées de 1 à 8 (filtrage point), une bande de deux rangées (`Textures/MeshMotion/`), `Particles/MeshMotionRows.particle` (v6, `single_row` + `random`) et `Effects/MeshMotion.vfx` (v6, piste `rotation` de (0, 0, 0) à (180, 720, 90) en 2 s, flipbook 2 pages × 4 cases à 15 images/s), dans la forme exacte du sérialiseur ; les deux fichiers entrent dans les tests d'aller-retour (`VisualEffectTrailFormatTests`, `ParticleProjectFilesFormatTests`). Documentation : `visual-effects.md` (clés, lois, ordre Ry·Rx·Rz, limites), `particle-system-features.md`, `demos-check-notes.md`, README de l'échantillon (tableau des angles et cases attendus). Build des deux solutions : 0 erreur ; suite complète : 13 953 réussis, 0 échec ; `check-docs.sh --strict --only` sur les docs touchées. Captures de l'éditeur aux pas 0, 1, 2, 3, 4, 8, 9 et 16 (15 pas/s, commande `capture.window`) dans `D:/development/r7-runs/effect-mesh-motion-20261222/` avec leur README : chaque case vue est la case attendue, les deux rangées de particules sont présentes. Reste : la recette de l'auteur sur ces captures.
- Recette (2026-12-22, l'auteur, sur les captures de `D:/development/r7-runs/effect-mesh-motion-20261222/`) : validée, « OK ». La tâche passe en ✅.

### ✅ T1.7 — Vérification indépendante de la phase 1

- Objectif : relecture par un vérificateur (rôle `verifier`) du diff de la phase 1 : lois au pas, format, zéro allocation, état GPU, compatibilité.
- Validation : verdict CONFIRMED, ou constats corrigés dans une tâche ajoutée.
- Commit : `docs(tasks): record effect mesh motion phase 1 verification`
- Vérification (2026-12-22, vérificateur indépendant) : **CONFIRMED avec réserves.** build des deux solutions 0 erreur ; suite complète `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (sans `--no-build`) 14 016 réussis, 0 échec ; check-docs par le port Python des contrôles de `check-docs.sh` (le script bash reste bloqué dans la section des tailles) : 780 fichiers, 0 violation ; D-23 : 0 résultat sur les 16 commits de `a065f1ec1..ca580e981`. 20 mutations sur le code nouveau, 17 tuées. Captures, README et journaux : `D:/development/r7-runs/effect-mesh-motion-20261222/verify/`. Phase 1 : formats v6 (`.vfx` et `.particle`), refus sous v5 avec le chemin de la clé, rotation Ry·Rx·Rz réécrite à chaque pas avec la rotation gardée de l'ancre (R2), flipbook de `mesh` porté par les valeurs P et L du dessin, rangée des particules tirée en dernier : conformes au plan et à ADR-0384 ; mutants tués sur la composition, l'ordre de concaténation, l'âge de l'élément, la page, le décalage d'UV, l'UV posée au matériau, la case et le tirage des rangées. Compatibilité : `RenderClockImpact.vfx` dans l'aperçu à 15 pas/s, éditeur de la base contre celui de la tête, pas 0, 3, 8 et 14 : 0 pixel différent. Réserve (nit) : la tolérance 1e-9 de `FloorNear` (`VisualEffectRuntime.cs:1497`) n'est couverte par aucun test (mutant remplacé par `Math.Floor` survivant). Nit : sur le temps du monde, l'image du flipbook compte depuis le temps de la frame d'activation, pas depuis `start` de l'élément (`VisualEffectRuntime.cs:1489`) : conforme à l'ADR (« from its activation »), mais décalé d'au plus une frame par rapport aux pistes.

---

## Phase 2 — Orientation de la racine et os tiré (points 4 et 5)

### ✅ T2.0 — ADR-0385 (phase 2)

- Objectif : enregistrer les choix approuvés de la phase 2 (O10 à O14, O17, O18) en anglais, avec l'équivalent moderne cité.
- Fichiers : `docs/decisions/0358-effect-anchors-root-rotation-and-bone-walks.md` (titre indicatif), `docs/decisions/README.md`.
- Étapes : écrire ADR-0385 (`Proposed`) : racine sans os, `bone_walks`, numérotation des rangs, ordre des tirages (R1), version, limites ; l'indexer.
- Validation : `bash Tools/check-docs.sh --strict` ; contrôle de nommage.
- Commit : `docs(decisions): record root-axes anchors and bone walks`
- Fait (2026-12-22) : ADR-0385 `Proposed` (`0385-effect-anchors-root-axes-and-bone-walks.md`), indexée : axes rigides de la racine sans os, `bone_walks` (lois `uniform` et `walk`, rang dans la liste des candidats, `skin` rangé par palette ou liste de noms), ordre des tirages avec le pas 0 tiré avant les placements initiaux (R1), flux par marche, version 7, éditeur et aperçu. liens relatifs et index de l'ADR, de l'index et de ce plan vérifiés par les règles de `check-docs.sh` : 0 violation (le `check-docs.sh --strict` complet, lent sur la machine partagée, est refait en fin de phase).

### ✅ T2.1 — Format `.vfx` v7

- Objectif : racine sans os et `bone_walks`.
- Fichiers : `VisualEffectElements.cs` (`EffectAnchorData.BoneWalk`, `RequiresBonePose` sans exigence d'os pour une cible unique), `VisualEffectAsset.cs` (`BoneWalks`, `AnchorDrawVersion = 7`), sérialiseur, validateur ; tests `CasaEngine.Tests/Effects/VisualEffectAnchorDrawFormatTests.cs`.
- Étapes :
  1. Clés et valeurs par défaut non écrites ; version 7 seulement si un ajout est employé.
  2. Validation : `bone` et `bone_walk` exclusifs ; `bone_walk` sur `trail` ou `velocity_frame` refusé ; marche inconnue ; cible de l'ancre différente de celle de la marche ; `step_min` ≤ `step_max`, entiers ≥ 0 ; `initial` ≥ 0 ; liste `bones` vide ou en double.
  3. Tests : aller-retour, refus sous v6, fichiers de `Projects/` inchangés.
- Validation : build ; tests `Effects`.
- Commit : `feat(effects): add root-axes anchors and bone walks to the visual effect format`
- Fait (2026-12-22) : `EffectAnchorData.BoneWalk`, `VisualEffectBoneWalk` et `VisualEffectBoneWalkLaw`, `VisualEffectAsset.BoneWalks`, `AnchorDrawVersion = 7` (`CurrentVersion = 7`), lecture et écriture de `bone_walks` et de `bone_walk`, version 7 écrite seulement avec une marche ou une ancre sur la racine, refus sous v6 avec le chemin de la clé. Validation : `bone` et `bone_walk` exclusifs, marche inconnue, cible ou `child_path` différents de ceux de la marche, cible unique, `law` requise, `step_max` requis par `walk` et au moins `step_min`, entiers ≥ 0, `step_min`, `step_max` et `initial` refusés avec `uniform`, `bones` vide, en double ou blanc refusé (`"skin"` admis, non écrit), clé inconnue refusée ; `bone_walk` refusé dans l'ancre d'un `trail` et dans un `velocity_frame`. Les options d'axes demandent une cible unique, plus un os. `step_start` admet une marche à la place d'un os. `CopyAnchor` de l'édition copie `BoneWalk`. Tests mis à jour : versions courantes (7), message d'ancre sans os (`VisualEffectAssetSerializationTests`). Build des deux solutions : 0 erreur ; tests `Effects` et `EditorServices.Effects` : 446 réussis, 0 échec. Le runtime lit la racine en T2.2 et tire les os en T2.3.

### ✅ T2.2 — Axes de la racine au runtime

- Objectif : `inherit_bone_rotation` et `offset_in_bone_space` sans os lisent la racine de la cible.
- Fichiers : `VisualEffectRuntime.cs` (`BuildAnchor`, `AnchorState.TryRead`, réemploi de `TryReadRigidRotation`) ; tests `CasaEngine.Tests/Effects/VisualEffectRootAnchorTests.cs`.
- Étapes :
  1. Sans source d'os, lire `RootComponent.WorldMatrixWithScale`, position et rotation rigide.
  2. Particules : `WorldEmissionRotation` comme avec un os.
  3. Tests : cible tournée de 90° en lacet, décalage `(0, 0, r)` devant elle ; `follow` vrai et faux ; `child_path` ; racine à échelle non uniforme (échelle retirée) ; horloge de rendu ; ancres avec os inchangées.
- Validation : build ; tests `Effects`.
- Commit : `feat(effects): let effect anchors take the rigid axes of the target root`
- Fait (2026-12-22) : une ancre qui hérite de la rotation ou décale en axes d'os lit, sans os, le cadre rigide de la racine de sa cible (ou du descendant de `child_path`) par `AnchorState.TryReadRigidFrame`, déjà employé par le `trail` (échelle et cisaillement retirés) ; le refus au démarrage demande une cible unique, plus un os. Les particules reçoivent la rotation par `WorldEmissionRotation` comme avec un os, sans changement. Tests `VisualEffectRootAnchorTests` : décalage `(0, 0, 2)` devant une racine tournée de 90° en lacet, `follow` vrai et faux, `child_path`, échelle non uniforme retirée, émission des particules, refus de plusieurs cibles (effet et ancre donnée par le jeu), ancre avec os inchangée, slerp au temps de rendu. Build des deux solutions : 0 erreur ; tests `Effects` et `EditorServices.Effects` : 456 réussis, 0 échec.

### ✅ T2.3 — Marches d'os au runtime

- Objectif : chaque élément qui cite une marche tire son os à l'activation, selon la loi, de façon déterministe pour une graine.
- Fichiers : `VisualEffectRuntime.cs` (état de marche par jeu d'effet : liste d'indices de joints candidats construite au démarrage, `ParticleRandom` par marche, indice précédent) ; tests `CasaEngine.Tests/Effects/VisualEffectBoneWalkTests.cs`.
- Étapes :
  1. Au démarrage : résoudre la cible, la liste des candidats (`skin` dans l'ordre de `SkinPaletteIndex`, ou les noms), refuser une liste vide en nommant l'élément.
  2. À l'activation de chaque élément, dans l'ordre (pas, puis indice) : tirer, poser la source de joint, puis lire l'ancre comme avec un os fixe (`bone_pose_sample`, `inherit_bone_rotation` admis).
  2 bis. **Pas 0 (R1).** `TrySampleInitialPlacements` (`VisualEffectRuntime.cs:348-372`) lit, au démarrage, l'ancre des éléments qui commencent à 0 et ont un placement étendu, avant `Apply` ; ensuite `Place(starting)` ne relit pas une ancre qui a déjà `HasLast` (`:1148`). L'os des marches de **tous** les éléments du pas 0 est donc tiré en un seul endroit, **avant** `TrySampleInitialPlacements`, dans l'ordre des indices d'éléments, qu'ils aient un placement étendu ou non. Les éléments des pas suivants tirent à leur activation, après tous ceux du pas 0.
  3. Tests : loi `walk` vérifiée pas à pas contre une réécriture indépendante de la formule ; **décalage de numérotation** (O12) : sur un modèle glTF lu par le lecteur du moteur, la liste `skin` a n entrées, le rang r désigne le joint de palette r + 1, aucun candidat n'a la palette 0, et `initial: 0` suivi d'un pas d tire le rang d mod n ; `uniform` ; **deux éléments du pas 0 sur la même marche, l'un avec `inherit_bone_rotation`, l'autre sans, dans les deux ordres d'indices (R1)** : les os tirés suivent l'ordre des indices ; même graine, même suite ; graine changée, suite changée ; graines des particules inchangées ; relance de l'effet ; aucune allocation par pas (le tirage a lieu à l'activation, sans allocation).
- Validation : build ; tests `Effects`.
- Commit : `feat(effects): draw anchor bones from bone walks`
- Fait (2026-12-22) : une marche est résolue par la première ancre qui la cite (`SkinnedMeshComponent` racine, sinon le premier trouvé, comme `TryGetJointSource`), avec ses candidats (os de la peau rangés par palette, ou joints nommés) et son flux `ParticleRandom` de graine `seed XOR ((indice de la marche + 1) × 0x9E3779B9)` (`VisualEffectRuntime.GetBoneWalkSeed`) ; les ancres qui la citent partagent flux et rang précédent. Le tirage pose la source de joint de l'ancre, lue ensuite comme un os fixe. Les éléments du pas 0 tirent dans `TrySampleInitialPlacements`, avant toute lecture d'ancre, dans l'ordre des indices (R1) ; les autres à leur activation. Une marche sans candidat ou un joint nommé absent refuse le démarrage en nommant l'élément. `TryGetDrawnBone` donne l'os tiré d'un élément (aperçu, tests). Tests `VisualEffectBoneWalkTests` : loi `walk` contre une réécriture de la formule (ordre pas puis indice), `uniform`, joints nommés, os tiré lu comme un os fixe, pas 0 dans les deux ordres d'indices avec et sans `inherit_bone_rotation`, même graine même suite, graine changée suite changée, relance dans le même monde, graines des particules inchangées, refus sans candidat, zéro allocation sur 200 pas avec activations, décalage de numérotation sur `Soldier.glb` lu par le lecteur glTF (aucun joint de palette 0, rang r = palette r + 1, pas d depuis 0 = rang d mod n). Build des deux solutions : 0 erreur ; tests `Effects` et `EditorServices.Effects` : 470 réussis, 0 échec.

### ✅ T2.4 — Éditeur de la phase 2

- Objectif : éditer la racine sans os et les marches ; voir les os tirés dans l'aperçu.
- Fichiers : `VisualEffectAssetEditing.cs`, `VisualEffectPreviewAssessment.cs`, `VisualEffectAssetInspectorPanel.cs` ; tests d'édition et d'inspecteur.
- Étapes :
  1. Les cases « inherit rotation » et « offset in bone axes » ne demandent plus d'os ; libellé « bone or root ».
  2. Catégorie **Bone walks** de l'effet (ajouter, renommer, supprimer, lois et bornes) ; ligne **Bone source** de l'ancre : os fixe ou marche.
  3. Aperçu : les os candidats de la marche citée surlignés comme les joints cités (ADR-0381), et l'os tiré au pas montré (O18).
- Validation : build éditeur ; tests `EditorServices` et `Editor`.
- Commit : `feat(editor): edit root-axes anchors and bone walks`
- Fait (2026-12-22) : édition (`VisualEffectAssetEditing`) : `AddBoneWalk` (nom libre `walk1`, `walk2`…, sur `$target`, loi `walk` de 1 à 1, rang initial 0, os de la peau), `TryRenameBoneWalk` (nom requis et unique, les ancres qui citent la marche sont renommées avec elle), `TryRemoveBoneWalk` (refusé tant qu'un élément la cite), `TryEditBoneWalk` (essai sur une copie contrôlée par le validateur ; les ancres qui la citent prennent sa cible et son `child_path`, remis en place en cas de refus ; le nom ne change que par le renommage). L'évaluation de l'aperçu remet aussi `bone_walk` à zéro dans son placement neutre. Inspecteur : groupe **Bone walks** de l'effet (nom, cible, `child_path`, loi, `step_min`, `step_max` et rang initial en loi `walk` seulement, liste d'os, Remove, Add bone walk ; passer en `uniform` remet les champs de `walk` à leurs défauts) ; ligne **Bone source** de l'ancre à cible unique (Bone ou Walk ; Walk est refusé sans marche) ; en Walk, liste des marches de l'effet et ligne en lecture seule **Drawn bone**, l'os tiré au pas montré par l'aperçu (`VisualEffectPreviewPlayback.TryGetDrawnBone`), « (not drawn yet) » avant le tirage ; choisir une marche donne à l'ancre sa cible et son `child_path` et efface l'os fixe. Les options d'axes sont libellées « bone or root ». Le surlignage des joints cités montre les candidats de la marche citée (joints nommés, sinon os de la peau). Tests : quatre d'édition (`VisualEffectAssetEditingTests`), trois d'inspecteur (`VisualEffectAssetInspectorPanelTests` : lignes de la marche et annulation, source d'os vers une marche et retour par l'annulation, refus de suppression et renommage d'une marche citée, surlignage des candidats). Build des deux solutions : 0 erreur ; tests `Effects` et `CasaEngine.Tests.Editor` : 4 349 réussis, 0 échec. La ligne « Drawn bone » sur un aperçu réel est vue à la recette de T2.5.

### ✅ T2.5 — Échantillon, documentation et recette sur captures

- Fichiers : `Projects/SkinnedAnimationSample/Effects/AnchorDraws.vfx`, README de l'échantillon, `docs/engine/visual-effects.md`, `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Effet : un `mesh` posé devant la racine de l'entité d'aperçu et tourné avec elle ; trois éléments `particles` sur une marche `walk` (`step_min` 1, `step_max` 16).
  2. Captures de l'aperçu avec deux orientations de l'entité d'aperçu et deux graines ; un tableau donne les os attendus pour chaque graine.
- Validation : `bash Tools/check-docs.sh --strict` ; captures remises à l'auteur ; 🧪 jusqu'à sa recette.
- Commit : `docs(effects): sample and document root-axes anchors and bone walks`
- Fait (2026-12-22) : `Effects/AnchorDraws.vfx` (version 7, catalogué) : sur `$actor` sans os, une barre orange (`Box`, échelle 0,06 × 0,06 × 0,4) à 1 m de haut et 0,5 m devant la racine, `inherit_bone_rotation` et `offset_in_bone_space` sur la racine ; trois `PreviewSparks` à 0, 0,4 et 0,8 s sur la marche `sparks` (`walk`, 1 à 16, os de la peau). Fichier égal à la sortie du sérialiseur, ajouté à `WrittenSamples` (version 7). Os attendus calculés par le runtime sur `Soldier.glb` (49 os de peau) et figés par `VisualEffectBoneWalkTests.AnchorDrawsSample_DrawsTheBonesItsReadmeLists` : graine 1 → `LeftHand`, `RightForeArm`, `LeftUpLeg` ; graine 7 → `LeftHandMiddle1`, `RightForeArm`, `RightHandMiddle3`. README de l'échantillon (étapes et tableau), `visual-effects.md` (version 7, sections « Root axes » et « Bone walks », éditeur, tests, limites), `demos-check-notes.md` (« Anchor draws sample »). **Défaut de T2.4 trouvé à la recette et corrigé ici** : la ligne « Drawn bone » ne se relisait pas quand l'aperçu avançait ; le panneau appelle `MGInspector.RefreshValues()` à chaque image quand l'effet a une marche ; test GPU `VisualEffectPreviewOpeningGpuTests.TheCataloguedBoneWalkSampleShowsTheBoneEachSparkDrewAtThePreviewedStep` (l'échantillon dans l'aperçu, texte affiché de la ligne avant et après 6 pas ; échoue sans le correctif). Captures de l'éditeur dans `D:/development/r7-runs/effect-mesh-motion-20261222/t25/` (README commun) : deux orientations (0° et 90° autour de Y) × deux graines (1 et 7), pas 0, 2, 8 et 14, plus le surlignage des 49 candidats ; os affichés et barre devant la racine conformes. Build des deux solutions : 0 erreur ; suite complète : 14 016 réussis, 0 échec ; check-docs strict complet : 0 violation (lancé sur une copie du script sans la section informative des tailles, trop lente sur la machine partagée). En attente de la recette de l'auteur.
- Recette (2026-12-22, l'auteur, sur les captures de `D:/development/r7-runs/effect-mesh-motion-20261222/`) : validée, « OK ». La tâche passe en ✅.

### ✅ T2.6 — Vérification indépendante de la phase 2

- Validation : verdict CONFIRMED, ou constats corrigés.
- Commit : `docs(tasks): record effect mesh motion phase 2 verification`
- Vérification (2026-12-22, vérificateur indépendant) : **CONFIRMED avec réserves.** build des deux solutions 0 erreur ; suite complète `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (sans `--no-build`) 14 016 réussis, 0 échec ; check-docs par le port Python des contrôles de `check-docs.sh` (le script bash reste bloqué dans la section des tailles) : 780 fichiers, 0 violation ; D-23 : 0 résultat sur les 16 commits de `a065f1ec1..ca580e981`. 20 mutations sur le code nouveau, 17 tuées. Captures, README et journaux : `D:/development/r7-runs/effect-mesh-motion-20261222/verify/`. Phase 2 : format v7, axes de la racine sans os, marches d'os (graine, lois, rang dans les candidats, palette r + 1 sur `Soldier.glb`), éditeur et correctif de la ligne **Drawn bone** (mutant sans `RefreshValues` tué par `TheCataloguedBoneWalkSampleShowsTheBoneEachSparkDrewAtThePreviewedStep`) : conformes. Captures de `AnchorDraws.vfx` aux pas 0 à 20 et en lecture continue : os tirés égaux au tableau du README (graine 1), barre devant la racine. Réserve 1 (R1, test) : le code tire bien les os du pas 0 avant les placements initiaux, mais aucun test ne le protège. Le mutant qui retire ce tirage survit, car `ElementsOfStep0_DrawInTheOrderOfTheirIndices_WithOrWithoutAnExtendedPlacement` (`VisualEffectBoneWalkTests.cs:125`) ne vérifie que les rangs. Un test ajouté hors dépôt (`inherit_bone_rotation`, `follow: false`, pas 0) passe sur la tête et échoue sous le mutant : l'élément est posé sur l'os de rang 0 (y = 1) au lieu de l'os tiré (y = 2). Réserve 2 (test) : le tri des os de la peau par palette (`VisualEffectRuntime.cs:1028`) n'est testé sur aucun squelette dont l'ordre des joints diffère de celui des palettes (mutant sans tri survivant). Non fait : capture « dans le sample en marche », car aucun monde ni aucune cinématique de l'échantillon ne joue `AnchorDraws.vfx` ; l'aperçu en lecture continue la remplace. Règle moderne : rien ne la contredit ; la loi `walk` et les pages du flipbook sont des généralisations paramétrées, écrites comme écarts assumés, sans reproduction d'un fonctionnement de plateforme.

---

## Points ouverts

Approuvés le 2026-12-22 à leur recommandation (en gras), par le coordinateur sur délégation de l'auteur. Une question nouvelle s'ajoute ici et passe sa tâche en ⚠️ Blocked.

| Réf | Sujet | Options | Recommandation | Tâche |
|---|---|---|---|---|
| O1 | Composition de la piste `rotation` avec `rotation_degrees` | (a) degrés ajoutés axe par axe, puis composés comme `rotation_degrees` ; (b) piste composée après la rotation fixe (deux quaternions) ; (c) piste qui remplace `rotation_degrees` | **(a)** : une piste linéaire à deux clés donne une vitesse constante sur chaque axe, exacte au pas, et `rotation_degrees` sert d'angle initial. | T1.1, T1.2 |
| O2 | Ordre de composition des trois angles | (a) l'ordre actuel de `rotation_degrees`, fixé et écrit par le test de T1.2 ; (b) clé `rotation_order` à six valeurs, comme `Node3D.rotation_order` de Godot | **Tranché (a), réponse de l'hôte du 2026-12-22** : l'hôte compose M = Ry·Rx·Rz en vecteurs colonnes, Z appliqué d'abord ; le moteur pose `Quaternion.CreateFromYawPitchRoll(Y, X, Z)` (`VisualEffectRuntime.cs:442-449`), mesuré par l'hôte égal à Ry·Rx·Rz à 3,9e-8 près. Pas de clé `rotation_order`. Le changement d'axes et le signe des angles restent du côté du convertisseur de l'hôte. | T1.1, T1.2 |
| O3 | Piste `rotation` sur d'autres éléments | `mesh` seulement ; aussi `particles` (orientation de l'émetteur) | **`mesh` seulement** : c'est le besoin ; ajouter ensuite reste additif. | T1.1 |
| O4 | Loi du flipbook de `mesh` | (a) grille d'un atlas, cadence, cases par page, images par page ; (b) suite simple de cases ; (c) piste `uv_frame` en marches ; (d) pages en textures séparées | **(a)** : couvre « une case par image, une page toutes les N images » sans clé par image ; avec ses défauts, (a) se réduit à (b). (c) demande une clé par image ; (d) change de texture par page dans le matériau. | T1.1, T1.3 |
| O5 | Convention des UV du modèle | (a) les UV couvrent une case, de 0 à 1 ; transformation échelle et décalage ; (b) les UV pointent la case 0 de l'atlas ; décalage seul | **(a)**, comme le nœud Flipbook de Unity ; le convertisseur de l'hôte écrit ses UV ainsi. | T1.1, T1.3 |
| O6 | Horloge du flipbook | âge de l'élément ; temps de l'effet | **Âge de l'élément**, comme l'âge d'une particule ; `start_frame` décale. | T1.3 |
| O7 | Emplacements touchés | tous les emplacements texturés du modèle ; un emplacement choisi | **Tous** ; un filtre par emplacement viendrait plus tard si un besoin réel suit. | T1.3 |
| O8 | Rangées de longueurs différentes | (a) même longueur (`frame_count`) ; (b) liste de longueurs par rangée | **Tranché (a), réponse de l'hôte du 2026-12-22** : ses deux rangées ont la même longueur, 8 cases, et chaque particule vit 8 images. | T1.1, T1.4 |
| O9 | Combinaisons de `single_row` | avec `random_start_frame` et la courbe `frame_over_lifetime` ; refusées | **Admises** : la case de départ est tirée dans la rangée ; la rangée est tirée après tous les tirages existants, c'est-à-dire à la fin de la fonction de naissance, après les tirages de vitesse qui suivent le `flip`, et seulement en `single_row` + `random` (précision de la vérification du plan). | T1.4 |
| O10 | Clés de la racine | (a) mêmes clés, os facultatif ; (b) nouvelles clés `inherit_rotation`, `offset_in_target_axes` ; (c) énumération `rotation_source` | **(a)** : aucun champ sérialisé renommé (AGENTS §9.7), comme le socket facultatif d'Unreal et la racine de `velocity_frame` et `trail`. | T2.1, T2.2 |
| O11 | Où déclarer la loi d'os | (a) `bone_walks` de l'asset, citées par les ancres ; (b) loi dans chaque ancre, avec un nom de chaîne commun | **(a)** : une loi déclarée une fois, l'état « précédent » partagé par les éléments qui la citent. | T2.1, T2.3 |
| O12 | Que compte « le nombre d'os », et sur quelle numérotation la loi tire | (a) os de la peau, ordre de la palette ; (b) tous les joints (points d'attache compris), ordre du squelette ; (c) liste de noms | **Tranché (a) par défaut, (c) en option, réponse de l'hôte du 2026-12-22** : l'ordre de ses os est celui de la palette, décalé de 1 ; il tire un os dans [0, nombre d'os), l'os 0 étant sa racine, et son os i a la palette i + 1 (mesuré sur trois modèles), la palette 0 étant l'os factice du lecteur glTF, qui n'est pas un joint (« État vérifié », point 5). La loi tire un **rang** de 0 à n − 1 dans la liste des candidats rangés par palette croissante ; le test de T2.3 couvre le décalage. | T2.1, T2.3 |
| O13 | Premier tirage et ordre | `initial` entier (défaut 0) ; aussi un paramètre de jeu ; ordre d'activation | **Tranché, réponse de l'hôte du 2026-12-22** : l'os de départ est une constante, 0, qu'aucun paramètre ne change. `initial` reste un entier (défaut 0), sans paramètre de jeu ; ordre des tirages : pas d'activation, puis indice d'élément. | T2.1, T2.3 |
| O14 | Flux aléatoire des marches | graine dérivée de la graine du jeu et de l'indice de la marche, formule écrite et figée par un test ; flux des particules | **Graine dérivée**, sans toucher aux graines des particules (graine + indice de l'élément). | T2.3 |
| O15 | Versions | (a) phase 1 en v6, phase 2 en v7 ; (b) tout en v6 | **(a)** : les phases se livrent séparément et la règle « la plus petite version qui représente l'asset » reste exacte ; (b) si les deux phases sont fusionnées ensemble. | T1.1, T2.1 |
| O16 | Nombre d'ADR | une ADR pour les cinq points ; deux | **Tranché : deux.** ADR-0384 pour la phase 1 (pistes et rendu), ADR-0385 pour la phase 2 (ancres), réservées par le coordinateur le 2026-12-22. | T0.1 |
| O17 | Marche d'os sur un `trail` ou un `velocity_frame` | refusée ; admise | **Refusée** : le besoin porte sur `mesh` et `particles`. | T2.1 |
| O18 | Aperçu des os tirés | candidats surlignés ; os tiré au pas montré ; rien | **Les deux**, par le surlignage existant des joints cités (ADR-0381). | T2.4 |

## Suites de la vérification (2026-12-22)

- Fait : trois tests tuent les trois mutants survivants de T1.7 et T2.6, chacun prouvé en appliquant la mutation, en voyant le test échouer, puis en la retirant (tests seulement, aucun changement de comportement). `VisualEffectBoneWalkTests.ElementOfStep0_WithAnExtendedPlacement_IsPlacedOnTheBoneItDrew` (tirage du pas 0, R1 ; sans lui l'élément est posé sur l'os de rang 0, y = 1 au lieu de y = 2) ; `VisualEffectBoneWalkTests.SkinRanks_FollowThePaletteOrder_NotTheOrderOfTheJoints` (tri par palette, sur un squelette dont les palettes sont à l'envers de l'ordre des joints) ; `VisualEffectRuntimeTests.MeshFlipbook_CountsAValueWithin1e9OfAWholeNumber_AsThatNumber` (tolérance de `FloorNear` : 180 pas à 1,4 image par seconde sur 4 pas par seconde valent 62,99999999999999 images, la case est celle de l'image 63).
- Note ouverte (nit, non corrigé) : sur le temps du monde, l'image du flipbook compte depuis le temps de la frame d'activation, pas depuis `start` de l'élément ; conforme à ADR-0384 (« from its activation »), décalé d'au plus une frame par rapport aux pistes.
- Note ouverte : pas de capture « dans l'échantillon en marche », car aucun monde ni aucune cinématique de `SkinnedAnimationSample` ne joue `AnchorDraws.vfx` ; l'aperçu en lecture continue la remplace, et la recette de l'auteur s'est faite sur ces captures.
- ADR-0384 et ADR-0385 restent `Proposed` (le statut `Accepted` est une décision de l'auteur).

## Limites connues (écrites dans les ADR et la documentation)

- **Rotation au temps de rendu** : entre deux pas, l'orientation est interpolée par slerp sur le plus court chemin ; un saut de plus de 180° en un pas tourne dans l'autre sens à l'écran. La logique, elle, est exacte.
- **Angles d'Euler** : trois angles composés gardent le blocage de cardan habituel ; la piste est faite pour des vitesses constantes par axe, comme le besoin.
- **Atlas** : avec un filtrage linéaire ou des mipmaps, une case peut baver sur sa voisine ; l'échantillon de l'atlas est celui du matériau du modèle (gardé par `StaticEffectMaterial`), et l'auteur de l'atlas laisse une marge ou choisit un filtrage point.
- **Marche d'os** : un tirage par élément à son activation ; pas de tirage par particule ni de nouvelle tirée en cours de vie.

## Hors périmètre

- Piste `rotation` sur `particles`, `bound_meshes` ou `trail` ; vitesse angulaire intégrée ; pistes de Bézier.
- Flipbook par emplacement, textures séparées par page, `Texture2DArray`, flipbook d'un `bound_meshes`.
- Rangées de longueurs différentes (O8 : l'hôte n'en a pas besoin).
- Naissance de particules sur les os d'un squelette (« Skeletal Mesh Location » par particule) ; marche d'os pour `trail` et `velocity_frame`.
- Fusion dans `main`, push, statut `Accepted` des ADR : décisions de l'auteur.
