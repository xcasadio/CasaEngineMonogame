# Plan agent IA — Axes de la racine pour une ancre à os, position d'un `mesh` d'effet et couleurs HDR

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan d'un chantier moteur qui ajoute trois capacités aux effets visuels `.vfx` ([ADR-0351](../decisions/0351-visual-effect-assets.md) et suivantes) et aux particules `.particle` :

1. une **ancre placée sur un os mais orientée par la racine** de l'entité cible, avec un décalage exprimé dans les axes de la racine (par exemple « en arrière d'un rayon ») ;
2. un **`mesh` d'effet qui grandit autour d'un pivot décalé de l'ancre**, le décalage n'étant pas multiplié par l'échelle du modèle (deux échelles : celle du modèle et celle du décalage) ;
3. des **couleurs HDR** : une valeur de couleur au-delà de 1 (2,0 = lumière doublée) pour les particules et les `mesh`, afin qu'une gerbe additive soit plus claire que le blanc, canal par canal.

Demande du coordinateur du 2026-12-22, d'après le besoin générique d'un jeu qui utilise le moteur. ADR réservées : **ADR-0396** (placement, points 1 et 2) et **ADR-0397** (couleurs HDR, point 3), voir O17.

**État : approuvé par le coordinateur en l'absence de l'auteur, 2026-12-22, sur EFFECT-ANCHOR-AXES-HDR-PV** (vérification indépendante du plan : APPROVE avec réserves R1 à R6, appliquées dans ce fichier ; O1 à O19 pris à leur recommandation, O10 avec R1 à R3, la citation Unity vérifiée en T0.1 sur la documentation officielle). Lancement ordonné par le coordinateur le même jour : exécution dans l'ordre du plan, arrêt à la recette sur captures (T4.2) ou sur un blocage.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Livrer, en trois phases livrables séparément :

- **Phase 1 (point 1), les axes de l'ancre** : une clé d'ancre `axes` qui choisit la source des axes rigides, indépendamment de la source de la position : l'os (défaut, comportement actuel), la racine de la cible (`root`), ou le seul cap de la racine autour de l'axe vertical (`root_yaw`). La position reste celle de l'os (fixe ou tiré par une marche d'os, ADR-0385) ; `inherit_bone_rotation` et `offset_in_bone_space` lisent les axes choisis.
- **Phase 2 (point 2), la position d'un `mesh`** : une piste `position` sur les éléments `mesh`, en mètres, ajoutée à la position de l'ancre dans les axes du décalage de l'ancre, ni multipliée par la piste `scale`, ni tournée par `rotation_degrees` ou la piste `rotation`. Le modèle grandit et tourne autour de son origine, posée au pivot.
- **Phase 3 (point 3), les couleurs HDR** : une loi unique « couleur × facteur HDR » dans les shaders des `mesh` d'effet et des particules ; une piste `color` sur les éléments `particles` du `.vfx` ; une intensité par clé de couleur des gradients `.particle` ; une ligne de couleur HDR avec intensité dans l'éditeur.

Pour chaque capacité : format additif (les fichiers existants sont relus et réécrits à l'octet près, une clé nouvelle est refusée sous une version ancienne avec le chemin de la clé), validation, runtime exact au pas d'une horloge du jeu et sans allocation par pas, dessin au temps de rendu de l'horloge ([ADR-0378](../decisions/0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)), éditeur (inspecteur, timeline, aperçu, annulation), tests, échantillon catalogué, documentation, recette de l'auteur sur captures et vérification indépendante.

Ce qui n'est pas livré est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-22, `main` local `0dbbce38d`)

Lu dans le worktree `chantier/effect-anchor-axes-hdr` (`D:/development/repo/CasaEngineMonogame-effect-anchor-axes`), créé depuis `0dbbce38d`. Aucune modification préexistante dans l'arbre de travail. Le sous-module `MGUI` n'est pas initialisé dans ce worktree (`git ls-tree HEAD MGUI` : `eef1f783`) ; ses fichiers ont été lus dans le checkout principal du moteur, au même commit `eef1f783`. L'exécution commence par `git submodule update --init MGUI` dans le worktree.

### Point 1 — position et axes d'une ancre viennent de la même source

- `EffectAnchorData` (`CasaEngine/Framework/Effects/VisualEffectElements.cs:273`) : `Bone`, `BoneWalk`, `InheritBoneRotation` (`:301`), `OffsetInBoneSpace` (`:307`). `RequiresBonePose` (`:330`) vaut `InheritBoneRotation || OffsetInBoneSpace` ; `UsesRootAxes` (`:342`) vaut ces options **sans** os ni marche d'os (ADR-0385). Aucune clé ne sépare la source des axes de celle de la position.
- Runtime : `AnchorState.TryRead` (`CasaEngine/Framework/Effects/VisualEffectRuntime.cs:1832-1865`) lit, quand `RequiresBonePose`, **un seul** repère par `TryReadRigidFrame` (`:1917-1941`) : le joint de l'os (`TryReadRigidJoint`, `:1983-1994`, `pose.GetTransform(joint) * mesh.WorldMatrixWithScale`) ou, sans os, `root.WorldMatrixWithScale` de l'entité ; la rotation sort de `TryReadRigidRotation` (échelle et cisaillement retirés). Le décalage est tourné par cette même rotation (`position += OffsetInBoneSpace ? Vector3.Transform(Offset, rotation) : Offset`, `:1851`).
- La rotation de l'ancre oriente l'élément (`Concatenate(ElementOrientation, anchor.Last.Rotation)`, `:1349-1357`) et la direction d'émission des émetteurs (`WorldEmissionRotation`, même bloc).
- Le paramètre `offset_turn` tourne le décalage autour de `Vector3.Up` quand `offset_in_bone_space` (axe local +Y), autour de l'`up` du monde sinon (`CutsceneActionCoroutineFactory.ResolveUp`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:2123`, appelé par `BuildAnchor`, `VisualEffectRuntime.cs:318`, `:891-897`).
- Contournement possible sans moteur : le jeu calcule chaque pas la position de l'os et la rotation de la racine et joue un effet par élément avec une ancre fixe qu'il redonne. C'est le contournement que la règle moderne interdit.

### Point 2 — le modèle d'un `mesh` est posé à l'ancre et grandit autour d'elle

- `BuildMesh` (`VisualEffectRuntime.cs:478-512`) fait d'un `StaticModelComponent` la racine de l'élément ; `Place` écrit `Root.LocalPosition = anchor.Last.Position` (`:1347`) ; `ApplyScale` écrit `Root.LocalScale` depuis la piste `scale` (`:1444-1455`) ; `ApplyRotation` écrit `Root.LocalOrientation` (`:1488-1496`). L'origine du modèle est donc toujours à l'ancre ; aucune piste ne la déplace pendant la vie de l'élément.
- `VisualEffectProperty` (`VisualEffectElements.cs:23-59`) n'a pas de position ; `scale` accepte un nombre ou un vecteur.
- Le décalage d'ancre (`offset`, ses paramètres `offset_scale`, `offset_turn`, `offset_add`) est fixe pour la vie de l'élément ; `ground_height` est posé après le décalage (`:1857-1860`).
- Au temps de rendu, la position de la racine est interpolée entre deux pas comme celle de toute racine d'élément (ADR-0378).

### Point 3 — couleurs : les `mesh` admettent déjà plus de 1, les particules sont sur 8 bits

- `mesh` : la piste `color` est lue comme trois nombres finis quelconques (`VisualEffectAssetJsonSerializer.cs:1408-1419`), sans borne au validateur (seul `dissolve_edge_color` est borné, `VisualEffectValidator.cs:758-762`). `StaticModelEffectDraw.ColorMultiplier` ramène les composantes à 0 ou plus, sans borne haute (`CasaEngine/Framework/Rendering/Models/StaticModelEffectDraw.cs:41-50`). Le shader ne sature pas : `ShadeEffect` calcule `DecodeColor(texel.rgb * modulation)` (`CasaEngine/Content/Shaders/UnlitTexture.fx:135-141`), où `DecodeColor` élève **toute** la valeur à la puissance 2,2 dans le pipeline linéaire et la laisse telle quelle sinon (`CasaEngine/Content/Shaders/ColorPipeline.fxh`). Une valeur 2,0 double donc la couleur dans le pipeline hérité, mais la multiplie par 2^2,2 ≈ 4,6 en lumière linéaire.
- Éditeur : la couleur d'une clé passe par l'éditeur `color` de MGUI (`InspectorColorEditor`, `MGUI/MGUI.Core/UI/Inspector/InspectorValueEditors.cs:599-620`), qui ne pose pas `AllowHdr` ; `ColorPickerConstraints.AllowHdr` vaut `false` par défaut et borne les canaux à 1 (`MGUI/MGUI.Core/UI/Color/ColorPickerConstraints.cs:6,15`). ADR-0386 (P7) a contourné cette borne pour la seule piste `dissolve_edge_color` par une ligne de trois nombres (`CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:2225-2235`). Le sélecteur de MGUI sait faire du HDR avec intensité (`ColorPickerOptions.IsHdr`, `ShowIntensity`, `UseExposureSlider`) : `CasaEngine.Editor/Controls/Vector3ColorEditor.cs:39-60` s'en sert déjà. Le registre d'éditeurs de l'éditeur ajoute ses propres clés (`EditorInspectorOptions.CreateEditorRegistry`, `CasaEngine.Editor/Inspector/EditorInspectorOptions.cs:96-100`).
- Particules : un élément `particles` du `.vfx` n'anime que `scale` et `visible` (`VisualEffectProperties.IsAllowed`, `VisualEffectElements.cs:160`). Les couleurs d'un `.particle` sont des `Color` XNA sur 8 bits par canal à chaque étage : clés de gradient (`ColorGradientKey.Color`, `CasaEngine/Framework/Particles/Authoring/ColorGradient.cs:8-23`), évaluation (`ColorGradient.Evaluate`, `:114-126`), particule (`Particle.StartColor`, `Particle.Color`, `CasaEngine/Framework/Particles/Runtime/Particle.cs:17-18`), teinte du composant (`ParticleSystemComponent.ColorTint`, `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs:78`), paquet (`ParticleRenderPacket.Color`, `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacket.cs:22`, produit octet par octet par `ApplyTint`, `ParticleRenderPacketExtractor.cs:114-121`), sommets `VertexPositionColorTexture` (`CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:31`, `:296-299`) et particules `Mesh` (`draw.ColorMultiplier = packet.Color / 255`, `:406`). Le format écrit chaque clé par `SaveColor` et la relit par `GetColor` (`CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:967-1014`).
- Shader des particules : clone de `TexturedPrimitive.fx` (`ParticleRendererComponent.cs:68`), `DecodeColor4(texel * vertexColor)` (`CasaEngine/Content/Shaders/TexturedPrimitive.fx:66-69`). Ce fichier sert aussi au backend UI de MGUI (en-tête du fichier) : sa technique existante ne doit pas changer.
- Modes de mélange des particules : `AlphaBlend`, `Additive`, et un `Multiply` (`DestinationColor`, `Zero`) (`ParticleRendererComponent.cs:17-25`, `:570-576`).
- Cible : le pipeline linéaire dessine la scène dans une cible HDR `HalfVector4`, repli `HdrBlendable` puis `Color` si le périphérique refuse (`CasaEngine/Framework/Rendering/RenderPipeline.cs:69`, `:1100-1104`). Sur une cible 8 bits, la sortie est bornée à [0, 1] par canal : une valeur au-delà de 1 ne garde son effet que tant qu'elle multiplie une couleur sombre (0,3 × 2 = 0,6). Le pipeline hérité, sans cible HDR, est dans ce cas (à confirmer par lecture de `RenderPipeline` en T3.3).
- Versions : `.vfx` `CurrentVersion = 8` (`CasaEngine/Framework/Effects/VisualEffectAsset.cs:17-25`, `DissolveVersion = 8` posé en dernier dans `Save`, `VisualEffectAssetJsonSerializer.cs:21-60`) ; `.particle` `CurrentVersion = 6` (`CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs:12`, `FlipbookRowVersion = 6`).

## Équivalent moderne

Les pages citées sont relues en T0.1 ; une page qui ne dit pas ce que ce tableau lui prête est retirée de l'ADR et le point revient en « Points ouverts ».

| Point | Unity | Unreal | Godot 4 | Choix de ce plan |
|---|---|---|---|---|
| 1. Position d'une source, axes d'une autre | `PositionConstraint` et `RotationConstraint` posés sur le même objet avec des sources différentes ; `RotationConstraint.rotationAxis` limite la rotation à certains axes (cap seul : Y) ([PositionConstraint](https://docs.unity3d.com/ScriptReference/Animations.PositionConstraint.html), [RotationConstraint](https://docs.unity3d.com/ScriptReference/Animations.RotationConstraint.html)) | `UNiagaraFunctionLibrary::SpawnSystemAtLocation(…, Location, Rotation, …)` avec la position d'un socket (`GetSocketLocation`) et la rotation de l'acteur ; règles d'attache séparées pour la position et la rotation ([FAttachmentTransformRules](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/FAttachmentTransformRules)) | `RemoteTransform3D` : `update_position`, `update_rotation`, `update_scale` séparés ([RemoteTransform3D](https://docs.godotengine.org/en/stable/classes/class_remotetransform3d.html)) | Clé d'ancre `axes` : `bone` (défaut), `root`, `root_yaw`. La position ne change pas de source. |
| 2. Pivot décalé, échelle du modèle seule | Objet enfant : la `localPosition` de l'enfant est dans l'espace du parent, l'échelle de l'enfant ne la change pas ([Transform](https://docs.unity3d.com/ScriptReference/Transform.html)) | `RelativeLocation`, `RelativeRotation`, `RelativeScale3D` d'un `USceneComponent` | `Node3D.position`, `rotation`, `scale` d'un enfant | Piste `position` d'un `mesh` : la translation locale d'une transformation TRS ordinaire, appliquée avant l'échelle et la rotation de l'élément. Écart assumé : pas de clé `pivot` dans l'espace du modèle (O8). |
| 3. Couleur HDR | `ColorUsageAttribute(showAlpha, hdr)` et `GradientUsageAttribute(hdr)` : sélecteur avec intensité ([ColorUsageAttribute](https://docs.unity3d.com/ScriptReference/ColorUsageAttribute.html), [GradientUsageAttribute](https://docs.unity3d.com/ScriptReference/GradientUsageAttribute.html)) | `FLinearColor` sans borne dans Niagara ; « Emissive Color » au-delà de 1 dans les matériaux | `Color` au-delà de 1 (« overbright ») ([Color](https://docs.godotengine.org/en/stable/classes/class_color.html)) | Couleur de base (0 à 1) et intensité linéaire (O10) ; une piste `color` par élément de particules ; intensité par clé de gradient `.particle`. |

## Format proposé

### Phases 1 et 2 — `.vfx` version 9

```json
{
    "type": "mesh",
    "name": "Ring",
    "model": "00000000-0000-0000-0000-000000000000",
    "blend": "additive",
    "anchor": {
        "target": "$actor",
        "bone": "Hand_L",
        "axes": "root_yaw",
        "inherit_bone_rotation": true,
        "offset_in_bone_space": true,
        "offset": { "x": 0, "y": 0, "z": 0.5 },
        "offset_scale": [ "radius", "radius", "radius" ]
    },
    "tracks": {
        "scale": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.5, "v": 2 } ] },
        "position": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0, "z": 0 } }, { "t": 0.5, "v": { "x": 0, "y": 1, "z": 0 } } ] }
    }
}
```

- **`axes`** (O1 à O6) : `bone` (défaut, non écrit), `root` ou `root_yaw`.
  - `root` : la rotation rigide de la racine de l'entité résolue (cible, ou descendant `child_path`), `WorldMatrixWithScale` sans échelle ni cisaillement, par le calcul de l'ancre sans os d'ADR-0385.
  - `root_yaw` : le seul cap de cette rotation autour de l'`up` du monde (`ResolveUp`) : rotation d'angle θ autour de `up`, θ étant l'angle signé, autour de `up`, de la projection de l'avant du monde à la projection de l'avant de la racine sur le plan orthogonal à `up`. Une projection de longueur inférieure à 1e-6 rend l'ancre illisible (avertissement unique, politique existante).
  - La position reste celle de l'os (fixe ou tiré, ADR-0385), lue dans la pose choisie par `bone_pose_sample`. `inherit_bone_rotation` oriente l'élément par les axes choisis ; `offset_in_bone_space` y exprime le décalage et `offset_turn` tourne autour de leur +Y.
  - Refus (validateur et démarrage) : `axes` sur un `trail` ; `axes` sans `inherit_bone_rotation` ni `offset_in_bone_space` (« has no effect ») ; `axes: root` sans `bone` ni `bone_walk` (ce sont déjà les axes de l'ancre sans os) ; une valeur inconnue. `root_yaw` est admis sans os (cap de la racine à la position de la racine).
- **Piste `position`** (O7 à O9) : `VisualEffectProperty.Position`, ajoutée en dernier ; trois nombres en mètres `{x, y, z}` ; `step`, `linear` (défaut) ou `ease` ; `scale_by`, `min` et `max` par axe. Éléments `mesh` seulement. À chaque pas, `Root.LocalPosition = position de l'ancre + R × piste(t)`, où R est la rotation de l'ancre quand `offset_in_bone_space`, l'identité (axes du monde) sinon ; ajoutée après `ground_height` ; ni l'échelle (`scale`) ni la rotation de l'élément (`rotation_degrees`, `rotation`) ne la changent. Avec `follow: false`, l'ancre garde sa dernière position et la piste est quand même appliquée à chaque pas (comme la rotation, ADR-0384 R2). **Sans ancre** (ni ancre de l'élément ni ancre de l'action, R5) : la base est la position de la racine de l'élément à son activation, dans les axes du monde ; testé.
- Version : 9 (`PlacementVersion = 9`, nom indicatif) seulement si `axes` ou une piste `position` existe ; sinon version et octets inchangés. Une clé de version 9 lue sous une version plus ancienne est refusée avec « requires visual effect version 9 » et le chemin de la clé ; un lecteur de version 8 refuse un fichier de version 9.

### Phase 3 — `.vfx` version 10, `.particle` version 7

```json
{
    "type": "particles",
    "particle": "00000000-0000-0000-0000-000000000000",
    "tracks": {
        "color": { "keys": [ { "t": 0, "v": [ 2, 1.2, 0.4 ] }, { "t": 0.3, "v": [ 1, 1, 1 ] } ] }
    }
}
```

```json
"color_over_lifetime": {
    "color_keys": [
        { "time": 0, "color": "#FFC080FF", "intensity": 2 },
        { "time": 1, "color": "#FF4000FF" }
    ]
}
```

(Les noms exacts des clés existantes du gradient sont ceux de `SaveColorGradient`, relus en T3.2 ; seule `intensity` est ajoutée.)

- **Loi HDR unique** (O10, R1 à R3) : pour un facteur HDR `c` (couleur d'un `mesh`, ou facteur d'une particule), `k = max(1, max(c.r, c.g, c.b))` et `base = c / k`, **calculés sur le CPU** (R3) et passés au shader ; le pixel vaut `DecodeColor(texel × base × …) × k`. Pour `c ≤ 1`, `k = 1`, `base = c` et le calcul est celui d'aujourd'hui, bit pour bit, quelle que soit l'optimisation du compilateur de shaders. Dans le pipeline hérité, `DecodeColor` est l'identité et la loi donne `texel × c`, comme aujourd'hui ; dans le pipeline linéaire, 2,0 double la lumière linéaire. L'alpha ne change pas.
  - **Particules (R1)** : `k` vient du **seul facteur HDR** de la particule (intensité × piste `color` de l'élément), jamais du produit avec la couleur 8 bits ; `base = couleur 8 bits × facteur / k`. Une particule `Mesh` reçoit la couleur 8 bits et le facteur **séparément** (une intensité de `StaticModelEffectDraw`, à côté de `ColorMultiplier`), pas leur produit : une même particule donne la même valeur en quad et en `Mesh` (test).
  - **Teinte de base d'un `mesh` (R2)** : `ShadeEffect` mélange `lerp(base × vc, EffectBaseTintColor, EffectBaseTintAmount)` puis décode ; le facteur final est `lerp(k, 1, EffectBaseTintAmount)`, pour que la teinte de base garde sa loi (exact pour `k = 1` ; testé avec `tint_amount` 0, 0,5 et 1).
- **`mesh`** : la piste `color` garde son format (déjà sans borne) ; seule la loi du shader change au-delà de 1 (O10, R2). Le validateur ne change pas pour elle (O16).
- **`particles` du `.vfx`** (O12) : piste `color` (`EffectTrackKind.Color`, trois nombres finis, 0 ou plus, au-delà de 1 admis), qui multiplie canal par canal la couleur de toutes les particules de l'élément, après la teinte `ColorTint` du composant. Pas de version `.vfx` nouvelle pour une piste `color` de `mesh` ; version 10 (`ParticleColorVersion = 10`, nom indicatif) seulement si un élément `particles` a une piste `color`.
- **`.particle` version 7** (O11, O14) : `intensity` sur une clé de couleur de `start_color` et de `color_over_lifetime`, nombre fini, 0 ou plus, sans borne haute, 1 par défaut (non écrit). L'intensité d'un gradient à l'instant t est l'interpolation linéaire des intensités des clés de couleur qui encadrent t. Intensité d'une particule = `start_color.EvaluateIntensity(0)` (évaluée à t = 0, comme la couleur de départ, `ParticleRuntimeModuleInterfaces.cs:51`, R4) × intensité de `color_over_lifetime` à l'âge relatif. Version 7 seulement si une intensité différente de 1 existe.
- **Dessin des particules** : la couleur 8 bits reste dans le sommet (aucun pixel existant ne change) ; un facteur HDR `float3` par sommet porte `intensité de la particule × piste color de l'élément`, appliqué par une technique nouvelle du shader des particules selon la loi HDR ; la technique de l'UI ne change pas. Les particules `Mesh` reçoivent la couleur 8 bits dans `ColorMultiplier` et le facteur par l'intensité de `StaticModelEffectDraw` (R1). Les quads explicites (traînées) passent le facteur 1.
- Modes de mélange : la loi s'applique avant le mélange, identique pour `alpha`, `additive`, `multiply` (particules) et `alpha`, `additive`, `subtractive` (`mesh`). Sur une cible 8 bits, chaque canal est borné à 1 par la cible ; sur la cible HDR, la valeur au-delà de 1 reste jusqu'au tone mapping et au bloom (O19).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | O1 à O19 pris à leur recommandation (approbation du coordinateur du 2026-12-22, EFFECT-ANCHOR-AXES-HDR-PV). |
| D2 | R1 : `k` vient du seul facteur HDR d'une particule ; particule `Mesh` : couleur 8 bits et intensité séparées. |
| D3 | R2 : facteur final `lerp(k, 1, tint_amount)` dans `ShadeEffect`. |
| D4 | R3 : `base = c / k` et `k` calculés sur le CPU. |
| D5 | R4 : intensité de départ = `start_color.EvaluateIntensity(0)`. |
| D6 | R5 : piste `position` sans ancre : position de la racine à l'activation, axes du monde. Constat de T2.1 : ce cas n'existe pas au runtime, un élément sans ancre prend celle du jeu et, sans les deux, le jeu est déjà refusé ; ADR-0396 l'écrit, le refus est testé. |
| D7 | R6 : la clé `hdr_color` enregistre l'éditeur existant `Vector3ColorEditor` ; une seule borne d'édition, écrite dans ADR-0397. |
| D8 | Deux ADR : ADR-0396 (placement), ADR-0397 (couleurs HDR). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/effect-anchor-axes-hdr`**, créée depuis `0dbbce38d` (`main` local, non poussé), worktree `D:/development/repo/CasaEngineMonogame-effect-anchor-axes`. Ne jamais committer sur `main`. Si `main` a avancé au lancement, demander la base au coordinateur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` pour les tâches d'éditeur et de shader) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Nommage** : le dépôt est public ; aucun fichier, commit, asset d'échantillon ni texte ne nomme le jeu hôte, sa source ni le projet hôte. Contrôle par `git show <sha> | grep -niE` avec le motif du coordinateur avant chaque commit (faux positifs connus : `Matrix.Decompose`, empreintes, `Co-Authored-By`).
- **Captures** : pilotage de l'éditeur par la commande à distance (ADR-0092, `capture.window`) seulement ; jamais de clic ni de touche synthétiques.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (pas d'effet, commit, naissance et mise à jour de particule, extraction, dessin) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 0 échec ; les tests de zéro allocation passent en suite filtrée et en suite complète (instabilité connue : [alloc-test-stability-tasks.md](alloc-test-stability-tasks.md)).
- Compatibilité : chaque `.vfx` et `.particle` de `Projects/` est relu puis réécrit à l'octet près (`VisualEffectTrailFormatTests.ProjectEffects_AreWrittenBackWithTheBytesOfTheBaseCommit`, `ParticleProjectFilesFormatTests`) ; un effet existant rendu avant et après le chantier donne 0 pixel différent (pipeline hérité et pipeline linéaire).
- `python -I Tools/check_docs.py --strict` : 0 erreur.
- Recette : captures de l'échantillon aux pas listés en T4.2, regardées par l'auteur.

---

## Phase 0 — Décisions

### ✅ T0.1 — ADR-0396 (placement) et ADR-0397 (couleurs HDR)

- Objectif : enregistrer en anglais les choix approuvés des points ouverts, avec l'équivalent moderne cité. Si O17 est tranché pour une seule ADR, ADR-0396 couvre les trois points et ADR-0397 n'est pas créée.
- Fichiers : `docs/decisions/0396-effect-anchor-axes-and-mesh-position-tracks.md`, `docs/decisions/0397-hdr-colours-for-effect-meshes-and-particles.md` (titres indicatifs), `docs/decisions/README.md`.
- Étapes :
  1. Relire chaque page citée dans « Équivalent moderne » ; retirer ce qu'une page ne dit pas, et remonter le point en « Points ouverts » s'il en dépendait.
  2. Écrire ADR-0396 (`Proposed`) : clé `axes` (trois valeurs, définition du cap, refus), piste `position` (repère, ordre avec `ground_height`, `follow: false`), `.vfx` v9, limites (pose de début de pas, O5).
  3. Écrire ADR-0397 (`Proposed`) : loi HDR, piste `color` des particules, intensité des clés `.particle`, facteur par sommet, cibles 8 bits, `.vfx` v10 et `.particle` v7, éditeur HDR, écarts (bord de dissolution et teinte de base inchangés, O10).
  4. Les indexer.
- Validation : `bash Tools/check-docs.sh --strict` ; contrôle de nommage.
- Commit : `docs(decisions): record effect anchor axes, mesh position tracks and HDR effect colours`
- Fait (2026-12-22) : ADR-0396 et ADR-0397 `Proposed`, indexées. Pages relues (copies hors dépôt dans `D:/development/r7-runs/effect-anchor-axes-hdr-20261222/docs-pages/`) : Unreal `FAttachmentTransformRules` (règles séparées de position, rotation, échelle), Unity `PositionConstraint`, `RotationConstraint` (`rotationAxis` : « The axes affected »), `Transform.localPosition`, Godot `RemoteTransform3D` (`update_position`, `update_rotation`, `update_scale`) ; Unity `ColorUsageAttribute.hdr`, `GradientUsageAttribute.hdr` et le manuel du sélecteur HDR (« each positive step along the slider provides twice as much light ») ; Godot `Color` (« values greater than 1.0, for overbright or HDR »). Retirés de l'ADR faute de lecture : `SpawnSystemAtLocation` d'Unreal, l'« Emissive Color » des matériaux Unreal. Constat sur la citation Unity (O10) : les pages lues ne disent pas dans quel espace une couleur HDR est stockée ; l'ADR-0397 l'écrit et ne dit pas « comme Unity » pour l'espace, seulement pour l'intensité qui double la lumière. Borne d'édition retenue (R6) : 100 par canal, celle de `Vector3ColorEditor`. Contrôle docs par le port Python de `check-docs.sh --strict` (`D:/development/r7-runs/camera-orbit-20261222/verify/check-docs/check_docs_port.py`) : 789 fichiers, 0 violation.

---

## Phase 1 — Axes de la racine pour une ancre à os (point 1)

### ✅ T1.1 — Format `.vfx` v9 : clé `axes`

- Objectif : modèle, sérialisation et validation de `axes`.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectElements.cs` (`EffectAnchorAxes { Bone, Root, RootYaw }`, `EffectAnchorData.Axes`, défaut `Bone`), `VisualEffectAsset.cs` (`PlacementVersion = 9`, `CurrentVersion = 9`), `Serialization/VisualEffectAssetJsonSerializer.cs` (écriture seulement hors défaut ; version 9 posée après `DissolveVersion` dans `Save`, la plus haute gagnant), `VisualEffectValidator.cs` ; tests `CasaEngine.Tests/Effects/VisualEffectAnchorAxesFormatTests.cs`.
- Étapes :
  1. Ajouter le type et la clé ; `bone` ne s'écrit pas.
  2. Refus sous v8 avec le chemin `elements[i].anchor.axes` ; refus du validateur : `trail`, sans option d'axes, `root` sans os ni marche, valeur inconnue.
  3. Tests : aller-retour des trois valeurs ; refus sous v8 ; un fichier v1 à v8 de `Projects/` relu et réécrit à l'octet près ; messages d'erreur avec le chemin.
- Validation : build moteur ; tests `Effects`.
- Commit : `feat(effects): add the anchor axes source to the visual effect format`
- Fait (2026-12-22) : `EffectAnchorAxes` (`Bone`, `Root`, `RootYaw`) et `EffectAnchorData.Axes` ; `PlacementVersion = 9`, `CurrentVersion = 9`, posée en dernier dans `Save` ; refus sous v8 à `elements[i].anchor.axes` (trail compris, pour que le validateur le dise) ; `VisualEffectValidator.GetAxesError` partagé par le validateur et le démarrage (`BuildAnchor`, qui contrôle aussi l'ancre donnée par le jeu) ; refus sur `trail`. Tests `VisualEffectAnchorAxesFormatTests` (10) ; les tests qui figeaient la version courante 8 (`VisualEffectTrailFormatTests`, `VisualEffectDissolveFormatTests`, `VisualEffectMeshMotionFormatTests`) suivent la version 9. Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 216 réussis, 0 échec.

### ✅ T1.2 — Runtime : position de l'os, axes de la racine ou de son cap

- Objectif : une ancre lit sa position et ses axes de deux sources, exacte au pas et sans allocation.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` (`BuildAnchor`, `AnchorState`, `TryRead`, `TryReadRigidFrame` ou une lecture voisine de la rotation de la racine, cap autour de `up`) ; tests `CasaEngine.Tests/Effects/VisualEffectAnchorAxesTests.cs`.
- Étapes :
  1. Garder `Axes` et `up` dans `AnchorState` ; avec `root` ou `root_yaw`, lire la position de l'os (logique ou début de pas) puis la rotation rigide de la racine de l'entité résolue (`TryReadRigidRotation` sur `root.WorldMatrixWithScale`), réduite à son cap pour `root_yaw`.
  2. Le décalage, `offset_turn`, l'orientation de l'élément et `WorldEmissionRotation` prennent cette rotation ; une marche d'os (ADR-0385) se combine sans code de plus.
  3. Tests : os qui tourne alors que la racine ne tourne pas (l'élément garde l'orientation de la racine) ; racine tournée de 90° (décalage `z = 0,5` en arrière dans le repère de la racine) ; `root_yaw` sur une racine inclinée de 30° (seul le cap reste, à 1e-6) ; racine dont l'avant est parallèle à `up` (ancre illisible, un avertissement) ; `bone_walk` + `root` ; `follow: false` ; `bone_pose_sample: step_start` (position du début de pas, axes de la racine à la matrice de logique, O5) ; horloge de rendu (orientation interpolée par slerp) ; zéro allocation sur 200 pas.
- Validation : build ; tests `Effects`.
- Commit : `feat(effects): read the anchor axes from the target root while the position follows a bone`
- Fait (2026-12-22) : `AnchorState` garde `Axes` et l'`up` résolu ; la position vient toujours de `TryReadRigidFrame` (mêmes nombres qu'avec `axes: bone`), puis la rotation est remplacée par celle de la racine de l'entité résolue (`TryReadRootAxes`), réduite à son cap pour `root_yaw` (`TryReduceToHeading`, angle signé autour de `up`, projection < 1e-6 illisible). Constat : au démarrage, une ancre illisible sur des axes rigides refuse le jeu (règle existante d'ADR-0385) ; plus tard elle garde son dernier placement et avertit une fois. Tests `VisualEffectAnchorAxesTests` (14 : position de l'os et axes de la racine, décalage de 0,5 m dans le repère de la racine pendant que l'os tourne, cap d'une racine inclinée, cap pour quatre angles, avant parallèle à `up`, marche d'os, `follow`, pose de début de pas, slerp de l'horloge de rendu, zéro allocation sur 200 pas). Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 229 réussis, 1 échec, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available`, test audio de temps sans lien avec la tâche, réussi trois fois sur trois relancé seul.

### ✅ T1.3 — Éditeur de la phase 1

- Objectif : éditer, annuler et prévisualiser `axes`.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs`, `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs` (ligne **Axes** près de « Inherit rotation (bone or root) », `:1959-1965`), `VisualEffectPreviewViewport.cs` si le repère d'ancre de l'aperçu montre les axes ; tests `CasaEngine.Tests/EditorServices/Effects/VisualEffectAssetEditingTests.cs`, `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`.
- Étapes :
  1. Ligne **Axes** (`Bone`, `Root`, `Root yaw`), visible pour un `mesh` ou un `particles` avec une option d'axes ; une valeur que le format refuse est refusée avec sa raison.
  2. Chaque édition passe par `EditorHistoryService`.
  3. Aperçu : l'aperçu existant joue l'ancre sans code de plus (test de lecture au pas avec le clip de remplacement, ADR-0377).
- Validation : build éditeur ; tests `EditorServices` et `Editor`.
- Commit : `feat(editor): choose the axes source of an effect anchor`
- Fait (2026-12-22) : ligne **Axes** (`Bone`, `Root`, `Root yaw`) sous « Offset in bone or root axes », montrée pour une cible unique avec une option d'axes (`VisualEffectAssetEditing.HasAnchorAxesChoice`) ; `TrySetAnchorAxes` refuse avec la raison du validateur (`GetAxesError`), écrite dans la ligne d'état ; `ResetAnchorAxesIfUnusable` remet `Bone` dans la même entrée d'historique quand une édition de l'os, de la source d'os, de la marche, de la cible ou des options laisse une valeur refusée ; un changement de source d'ancre remet `Bone`. Les deux options reconstruisent l'inspecteur. L'aperçu n'a pas de repère d'ancre : `VisualEffectPreviewViewport.cs` n'est pas touché. Tests : `VisualEffectAssetEditingTests` (2), `VisualEffectAssetInspectorPanelTests.TheAxesRow_…` (mesh et particles : ligne cachée puis montrée, refus de `Root` sans os, annuler et refaire, version 9 écrite, os vidé puis rendu, option coupée qui cache la ligne et revient à la version 1), `VisualEffectPreviewPlaybackTests.AnAnchorWithTheYawOfTheRoot_PlaysInThePreview_WithoutPreviewCode` (clip de remplacement, racine inclinée : même position, cap seul). Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 235 réussis, 0 échec.

---

## Phase 2 — Position d'un `mesh` d'effet (point 2)

### ✅ T2.1 — Format et runtime de la piste `position`

- Objectif : le modèle d'un `mesh` est posé au pivot que donne la piste, et grandit et tourne autour de lui.
- Fichiers : `VisualEffectElements.cs` (`VisualEffectProperty.Position` en dernier, `GetFixedKind` : `Vector3`, `IsAllowed` : `mesh` seulement), sérialiseur (refus sous v8 avec `elements[i].tracks.position`), validateur, `VisualEffectRuntime.cs` (`ResolveTracks`, `Place`, `ApplyMesh`), `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs` (`GetDefaultValue` connaît la propriété, défaut zéro) ; tests `CasaEngine.Tests/Effects/VisualEffectMeshPositionTests.cs`, ajout aux tests de format.
- Étapes :
  1. Garder la position d'ancre lue (`anchor.Last`) et écrire `Root.LocalPosition = Last.Position + R × piste(t)` à chaque avance ; R comme le décalage de l'ancre (O7).
  2. Sans ancre (R5) : base = position de la racine à l'activation, axes du monde.
  3. Tests : modèle d'échelle 0 → 2 autour d'un pivot à 1 m (le pivot ne bouge pas avec l'échelle, un sommet à (0, 1, 0) du modèle passe de 1 m à 3 m) ; `scale_by` sur la piste seule (deuxième échelle, celle du décalage) ; `offset_in_bone_space` avec `axes: root` (pivot dans le repère de la racine) ; `ground_height` puis piste ; `follow: false` ; piste `rotation` sans effet sur la position ; horloge de rendu (position interpolée entre deux pas) ; refus sur `particles`, `bound_meshes` et `trail` ; `mesh` sans ancre (R5) ; zéro allocation sur 200 pas.
- Validation : build ; tests `Effects`.
- Commit : `feat(effects): place effect meshes with a position track around their pivot`
- Fait (2026-12-23) : `VisualEffectProperty.Position` (`position`, `Vector3`), permise sur `mesh` seulement (`bound_meshes` l'exclut, `particles` et `trail` ne la listent pas) ; `UsesPlacement` la compte pour la version 9, refus sous v8 à `elements[i].tracks.position` ; `ApplyPosition`, appelée en tête d'`ApplyMesh` : `Root.LocalPosition = Last.Position + R × piste`, R = rotation de l'ancre avec `offset_in_bone_space`, identité sinon, à chaque pas depuis le placement gardé (`follow: false` compris) ; défaut zéro dans `GetDefaultValue`. Constat sur R5 : `BuildAnchor` refuse déjà un élément sans ancre quand le jeu n'en donne pas (« the element has no anchor and the play gives none ») ; il n'y a donc pas de base « racine à l'activation » à écrire. ADR-0396 corrigée dans ce sens ; tant que l'ancre n'a jamais été lue, l'élément garde sa place et la piste n'est pas appliquée. Une ancre `position` fixe est dessinée sur l'horloge du directeur (règle existante) : le test d'horloge de rendu la lui donne. Tests `VisualEffectMeshPositionTests` (10 : pivot et échelle 0 → 2, `scale_by` sur le décalage seul, repère de la racine, après `ground_height`, `follow` vrai et faux, rotation sans effet, refus sans ancre et ancre du jeu, zéro allocation sur 200 pas, position interpolée entre deux pas) ; format dans `VisualEffectAnchorAxesFormatTests` (+5 : aller-retour v9, refus sous v8, refus sur `particles`, `bound_meshes`, `trail`) ; `VisualEffectAssetEditingTests.AddTrack_…` compte 9 pistes. Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 249 réussis, 1 échec, `VideoSpriteComponentGpuTests.InitializeWithWorld_WhenTheFirstPictureCannotBeDecoded_ThrowsDisposesThePlayer_AndReleasesTheHold` (test GPU vidéo sans lien), 14 sur 14 trois fois relancé seul.

### ✅ T2.2 — Éditeur de la phase 2

- Objectif : ajouter, éditer, annuler la piste `position` dans **Tracks** et sur la timeline.
- Fichiers : `VisualEffectAssetEditing.cs` (`GetAddableProperties`), `VisualEffectAssetInspectorPanel.cs` si une ligne propre est nécessaire (la clé `{x, y, z}` passe déjà par `EffectTrackKind.Vector3`, `:2213-2217`) ; tests `Editor` et `EditorServices`.
- Étapes : offrir la piste pour `mesh` seulement ; vérifier la timeline générique ; test de lecture au pas dans l'aperçu.
- Validation : build éditeur ; tests `EditorServices` et `Editor`.
- Commit : `feat(editor): edit the position track of effect meshes`
- Fait (2026-12-23) : `GetAddableProperties` offre déjà `position` aux `mesh` seuls (table `IsAllowed` de T2.1, sans code de plus) ; la clé d'une piste `position` s'affiche « Pivot (m) » avec son aide, les autres vecteurs gardent « Value ». La timeline générique montre la piste et y ajoute des clés sans code de plus. Tests : `VisualEffectAssetInspectorPanelTests.A_Mesh_Places_Its_Pivot_With_A_Position_Track_In_The_Inspector_And_On_The_Timeline` (ajout, édition, clé de timeline à 0,25 s qui garde la valeur, version 9 écrite, trois annulations et une reprise), `VisualEffectAssetEditingTests.AnElement_OffersOnlyTheTracksItsTypeAllows` (`position` pour `mesh`, ni `bound_meshes` ni `trail`), `VisualEffectPreviewPlaybackTests.APositionTrack_PlaysInThePreview_WithoutPreviewCode` (pas 2 puis un pas de plus). Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 251 réussis, 1 échec, `MusicPlayerTests.AnUnreadableFile_IsRefusedInsteadOfThrowing` (« Collection was modified » dans `Logs.WriteWarning` : liste de loggers statique modifiée par un test parallèle, sans lien avec la tâche), 20 sur 20 trois fois relancé seul.

---

## Phase 3 — Couleurs HDR (point 3)

### ✅ T3.1 — Format : piste `color` des particules (`.vfx` v10) et intensité des clés (`.particle` v7)

- Objectif : stocker et valider les valeurs HDR.
- Fichiers : `VisualEffectElements.cs` (`IsAllowed` : `Color` admis pour `particles`), `VisualEffectAsset.cs` (`ParticleColorVersion = 10`), sérialiseur et validateur du `.vfx` (piste `color` des particules : composantes finies, 0 ou plus) ; `CasaEngine/Framework/Particles/Authoring/ColorGradient.cs` (`ColorGradientKey.Intensity`, constructeur surchargé, défaut 1 ; `ColorGradient.EvaluateIntensity(float)`), `ParticleEffectAsset.cs` (`HdrColorVersion = 7`), `ParticleEffectAssetJsonSerializer.cs` (`SaveColorGradient`, `LoadColorGradient`), validation de l'émetteur ; tests `CasaEngine.Tests/Effects/VisualEffectParticleColorFormatTests.cs`, `CasaEngine.Tests/Particles/ParticleHdrColorFormatTests.cs`.
- Étapes :
  1. Clés et valeurs par défaut non écrites ; versions 10 et 7 seulement si employées ; refus sous la version précédente avec le chemin de la clé.
  2. Validation : intensité finie et ≥ 0 ; composantes de la piste finies et ≥ 0.
  3. Tests : aller-retour ; refus sous v9 (`.vfx`) et v6 (`.particle`) ; fichiers de `Projects/` inchangés à l'octet ; `ColorGradient.Evaluate` inchangé (mêmes octets) ; interpolation de l'intensité entre deux clés.
- Validation : build ; tests `Effects` et `Particles`.
- Commit : `feat(effects): store HDR colours for effect particles and particle gradients`
- Fait (2026-12-23) : `.vfx` : `CurrentVersion = 10`, `ParticleColorVersion = 10` ; `IsAllowed` admet `color` sur `particles` ; version 10 écrite seulement si un élément `particles` a une piste `color`, refus sous v9 à `elements[i].tracks.color` ; composantes finies et 0 ou plus pour les particules (le lecteur refuse déjà un nombre non fini avec son propre message), règle du `mesh` inchangée (O16). `.particle` : `CurrentVersion = 7`, `HdrColorVersion = 7` ; `ColorGradientKey.Intensity` (stockée en écart à 1, pour que `default` vaille 1 ; constructeur à trois arguments qui refuse une intensité non finie ou négative ; égalité qui la compte), `ColorGradient.HasIntensity`, `EvaluateIntensity` (interpolation linéaire entre les clés de couleur, tenue avant la première et après la dernière, 1 sans clé) ; `intensity` écrite seulement si différente de 1 ; refus sous v6 et refus d'une valeur non finie ou négative, avec le chemin `emitters[i].initial.start_color.color_keys[k].intensity` ou `emitters[i].simulation.color_over_lifetime.color_keys[k].intensity`. `Evaluate` inchangé (même couleur sur 65 instants avec et sans intensité). Les tests qui figeaient les versions courantes 9 (`.vfx`) et 6 (`.particle`) suivent 10 et 7 ; `GetAddableProperties` d'un `particles` offre `color`. Constat pour T3.4 : `ParticleAssetInspectorPanel` refait une clé éditée par `new ColorGradientKey(time, color)` (`:2299`), qui perdrait l'intensité ; corrigé avec l'éditeur. Tests `VisualEffectParticleColorFormatTests` (5), `ParticleHdrColorFormatTests` (7) ; fichiers de `Projects/` réécrits aux mêmes octets (tests existants). Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 263 réussis, 1 échec, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_…` (le même test audio de temps qu'en T1.2), réussi trois fois sur trois relancé seul.

### ✅ T3.2 — Runtime des particules : intensité par particule et facteur de l'élément

- Objectif : chaque particule porte son intensité ; chaque élément `particles` porte son facteur HDR.
- Fichiers : `CasaEngine/Framework/Particles/Runtime/Particle.cs` (`ColorIntensity`, champ ajouté), `ParticleRuntimeModuleInterfaces.cs` (naissance `:51-72`, mise à jour `:235-236`), `ParticleSystemComponent.cs` (`ColorScale`, `Vector3`, runtime seulement, non sérialisé, copié par le constructeur de copie, défaut (1, 1, 1)), `ParticleRenderPacket.cs` (`ColorScale`), `ParticleRenderPacketExtractor.cs`, `ParticleRenderSnapshot.cs` et `EffectElementRenderState.cs` (le facteur fait partie de l'état P et L, ADR-0378), `VisualEffectRuntime.cs` (`ResolveTracks`, `ApplyParticles`, valeur rendue à la fin de l'élément comme les autres pistes) ; tests `CasaEngine.Tests/Particles/ParticleHdrColorTests.cs`, `CasaEngine.Tests/Effects/VisualEffectParticleColorTests.cs`.
- Étapes :
  1. Lire en premier comment `ParticleRenderSnapshot` copie les particules (le champ ajouté suit-il sans code ?) et noter le constat.
  2. Intensité = `start_color.EvaluateIntensity(0)` (R4) × `color_over_lifetime` à l'âge relatif ; aucun tirage aléatoire ajouté (la séquence d'un émetteur ne change pas).
  3. Paquet : `ColorScale = intensité × facteur de l'élément`.
  4. Tests : intensité de départ à t = 0 (R4) ; intensité au pas k ; séquence aléatoire inchangée (`ParticleLegacyBaselineTests`) ; piste `color` de l'élément évaluée au pas ; P et L au commit ; zéro allocation (naissance, mise à jour, extraction).
- Validation : build ; tests `Particles` et `Effects`.
- Commit : `feat(particles): carry an HDR colour scale per particle and per effect element`
- Fait (2026-12-23) : constat de l'étape 1 : `ParticleRenderSnapshot.Capture` copie la structure `Particle` entière (`particles[i] = source[i]`), le champ ajouté suit sans code. `Particle.ColorIntensity` (lecture publique, écriture interne, 1 pour une particule qui n'en a pas, `default` compris, grâce à un drapeau) : `start_color.EvaluateIntensity(0)` à la naissance (R4), fois `color_over_lifetime.EvaluateIntensity(âge relatif)` à chaque mise à jour, sans tirage ajouté. `ParticleSystemComponent.ColorScale` (interne, runtime seulement, non sauvé, copié par le constructeur de copie, défaut (1, 1, 1)) ; `ParticleRenderPacket.ColorScale` (interne, (1, 1, 1) pour un paquet qui n'en a pas) = intensité × facteur ; `Extract` public inchangé (facteur 1), surcharges internes avec le facteur ; `EffectElementRenderState` garde le facteur dans l'état par pas et `TryGetDrawnParticles` le rend avec les particules du pas dessiné ; `ApplyParticles` écrit la piste `color` à chaque pas. Les éléments `particles` détruisent leur entité à la fin : rien à rendre. Tests `ParticleHdrColorTests` (5 : intensité de départ à t = 0, suivi de l'âge relatif en temps et au pas, séquence aléatoire et couleurs 8 bits inchangées, paquet, zéro allocation sur 200 pas avec naissances et extraction), `VisualEffectParticleColorTests` (4 : facteur au pas, facteur 1 sans piste et copie, zéro allocation, état P puis L sur l'horloge de rendu) ; `ParticleLegacyBaselineTests` inchangés et verts. Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 273 réussis, 0 échec.

### ✅ T3.3 — Rendu : loi HDR des `mesh` et des particules

- Objectif : la loi HDR dans les deux shaders, sans changer un seul pixel des effets existants.
- Fichiers : `CasaEngine/Content/Shaders/UnlitTexture.fx` (`ShadeEffect`), `CasaEngine/Content/Shaders/TexturedPrimitive.fx` (technique nouvelle à facteur par sommet ; la technique de l'UI inchangée), `CasaEngine/Content/Content.mgcb` si nécessaire, un sommet de particule `Position, Color, TextureCoordinate, ColorScale` (déclaration de sommets), `ParticleRendererComponent.cs` (sommets, quads explicites à facteur 1, particules `Mesh` : `ColorMultiplier` × facteur) ; tests `CasaEngine.Tests/Rendering/StaticModelEffectGpuTests.cs`, `CasaEngine.Tests/Particles/ParticleHdrColorGpuTests.cs`.
- Étapes :
  1. Confirmer par lecture de `RenderPipeline` la cible du pipeline hérité (8 bits ou non) ; l'écrire dans la note de tâche et dans la doc.
  2. Passer `base` et `k` calculés sur le CPU (R3) ; `k` des particules depuis leur seul facteur (R1) ; facteur final `lerp(k, 1, EffectBaseTintAmount)` pour les `mesh` (R2) ; une intensité sur `StaticModelEffectDraw` pour les particules `Mesh` (R1).
  3. Tests GPU : un effet existant avant et après (0 pixel différent, pipeline hérité et linéaire) ; une même particule HDR en quad et en `Mesh`, même valeur lue (R1) ; `mesh` HDR avec `tint_amount` 0, 0,5 et 1 (R2) ; facteur 2 en additif sur une cible HDR (valeur lue ≈ 2 × la valeur du facteur 1, à la précision du demi-flottant) ; même facteur sur une cible 8 bits (canal borné à 1) ; modes `alpha`, `additive`, `multiply` et `subtractive` ; l'UI rend les mêmes pixels ; état GPU restauré ; zéro allocation par dessin.
- Validation : build des deux solutions (shaders compilés) ; tests `Rendering` et `Particles`.
- Commit : `feat(rendering): draw HDR colours of effect meshes and particles with a linear intensity`
- Fait (2026-12-23) : constat de l'étape 1 : le pipeline de couleur hérité ne prend jamais la cible HDR (`RenderPipeline.Render`, `ColorPipelinePlanner`) ; il dessine directement dans la cible de la vue (le back buffer, ou la cible de rendu de sa surface, `SurfaceFormat.Color` par défaut), où une valeur au-delà de 1 est bornée ; écrit dans ADR-0397 (« Targets »), la doc d'usage suit en T4.1. `UnlitTexture.fx` : `EffectColorIntensity` (défaut 1) multiplie la couleur décodée ; `StaticEffectMaterial.ColorIntensity` le lie ; `StaticModelEffectDraw.Resolve` divise le multiplicateur par son k et l'intensité HDR d'une particule `Mesh` (`ColorIntensity`, nouvelle) par le sien, et donne `k + (1 − k) × tint_amount` (R2, R3). `TexturedPrimitive.fx` : technique `TexturedPrimitive_HdrScale` (sommet `ParticleVertex` : position, couleur, UV, facteur `(c / k, k)` en `TEXCOORD1`, non interpolé), prise par le clone du renderer de particules seulement ; la technique de l'UI et son code ne changent pas. Quads explicites (traînées) au facteur 1 ; particules `Mesh` : couleur 8 bits dans `ColorMultiplier`, facteur dans `ColorIntensity` (R1). Constat : dans le pipeline linéaire, k est le même pour les trois canaux, un canal de facteur 1 voisin d'un canal au-delà de 1 vaut k × decode(c / k) (écrit dans ADR-0397). Tests : `StaticModelEffectDrawTests` (modulation d'avant bit pour bit et intensité exactement 1 sur 2 000 couleurs ≤ 1, tous montants de teinte ; k composés et teinte, 3 cas ; un test existant suit la loi pour son multiplicateur 2) ; `StaticModelEffectGpuTests` (15 cas : loi dans les deux pipelines, teinte 0, 0,5 et 1, double lumière en additif sur cible HDR, modes alpha, additif et soustractif, bornage sur cible 8 bits, facteur d'une particule `Mesh`) ; `ParticleHdrColorGpuTests` (13 cas : technique HDR au facteur 1 et technique de base bit pour bit, deux pipelines, cibles 8 bits et demi-flottant, trois modes ; même valeur en quad et en `Mesh` ; facteur 2 = double lumière ; bornage 8 bits ; modes alpha, additif et multiplicatif ; l'UI garde la première technique de l'effet partagé ; états du périphérique rendus et zéro allocation). Les tests GPU existants (`StaticModelEffectGpuTests`, `ParticleMeshTests`, `ParticleLegacyBaselineTests`) passent sans changement. Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 305 réussis, 0 échec.

### ✅ T3.4 — Éditeur : ligne de couleur HDR avec intensité

- Objectif : éditer une couleur au-delà de 1 sans saisir trois nombres.
- Fichiers : `CasaEngine.Editor/Inspector/EditorInspectorOptions.cs` (clé `hdr_color` enregistrée dans `CreateEditorRegistry` sur l'éditeur existant `CasaEngine.Editor/Controls/Vector3ColorEditor.cs`, R6, adapté à l'interface d'éditeur de valeur de l'inspecteur si nécessaire) ; `VisualEffectAssetInspectorPanel.cs` (clés des pistes `color` de `mesh` et de `particles`) ; `ParticleAssetInspectorPanel.cs` (clés de gradient : couleur et intensité, `CreateGradientEditor`, `:1338`) ; `ParticleAssetEditing.cs` ; tests `Editor` et `EditorServices`.
- Étapes :
  1. Vérifier d'abord, par un test, que `MGColorField` en HDR rend et rend à l'inspecteur des canaux au-delà de 1 ; s'il faut changer MGUI, ⚠️ Blocked et question au coordinateur (le sous-module a ses propres règles).
  2. Borne d'édition : une seule valeur (64 comme la ligne d'ADR-0386 P7, ou 100 comme `Vector3ColorEditor`), écrite dans ADR-0397 (R6) ; aucune borne dans le format.
  3. La ligne `Color (r, g, b)` de `dissolve_edge_color` (ADR-0386) ne change pas.
  4. Chaque édition passe par `EditorHistoryService`.
- Validation : build éditeur ; tests `Editor` et `EditorServices`.
- Commit : `feat(editor): edit HDR effect and particle colours with an intensity`
- Fait (2026-12-23) : étape 1 : aucun changement de MGUI ; les options HDR de `MGColorField` (`IsHdr`, `AllowHdr`, bornes) sont publiques et `Vector3ColorEditor` les pose déjà ; un test ouvre le sélecteur, y prévisualise (3 ; 1,5 ; 0,25) comme ses contrôles, valide, et la propriété reçoit ces valeurs. Étape 2 : borne d'édition 100 par canal, celle de `Vector3ColorEditor`, déjà écrite dans ADR-0397 (« Editor ») ; aucune borne dans les formats. `EditorHdrColorValueEditor` (éditeur de valeur de l'inspecteur autour de `Vector3ColorEditor`, composantes affichées) enregistré sous `EditorInspectorOptions.HdrColorEditorKey = "hdr_color"`. `.vfx` : la clé des pistes `color` des éléments `mesh` et `particles` prend `hdr_color` ; `tint_color`, la couleur d'une traînée (pas de HDR, ADR-0397) et `dissolve_edge_color` (avec sa ligne « Color (r, g, b) », étape 3) gardent la leur. `.particle` : chaque clé de couleur d'un gradient s'édite avec le sélecteur HDR, qui montre couleur × intensité et sépare une valeur éditée par son plus grand canal (`SplitHdr` : intensité = max(1, plus grand canal), couleur = valeur / intensité, alpha de la clé gardé) ; le constat de T3.1 est corrigé : déplacer une clé (`ReplaceGradientColorKey`) garde son intensité, et « Add Color » copie la dernière clé, intensité comprise. Étape 4 : chaque édition passe par l'historique existant (une entrée par édition, testé). Tests : `EditorHdrColorValueEditorTests` (3), `VisualEffectAssetInspectorPanelTests` (+1 : clés, éditeur résolu, valeurs au-delà de 1, annulation), `ParticleAssetInspectorPanelTests` (+1 test et une théorie de 4 cas : valeur montrée, séparation, intensité gardée au déplacement et à l'ajout, trois entrées d'historique). Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 314 réussis, 0 échec.

---

## Phase 4 — Échantillon, documentation, recette, vérification

### ✅ T4.1 — Échantillon et documentation

- Objectif : un effet catalogué qui montre les trois points, et la documentation.
- Fichiers : `Tools/generate-anchor-axes-hdr-sample.py` (sur le modèle de `Tools/generate-mesh-motion-sample.py`), `Projects/SkinnedAnimationSample/Effects/AnchorAxesHdr.vfx`, un `.particle` à intensité, un modèle et une texture créés pour l'échantillon (aucune donnée tierce), `Projects/SkinnedAnimationSample/README.md`, `docs/engine/visual-effects.md`, `docs/engine/particle-system-features.md`, `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Effet sur `$actor` : (a) une barre sur la main gauche avec `axes: root`, à 0,5 m en arrière dans le repère de la racine, et une seconde avec `axes: bone` pour comparer ; (b) un `mesh` qui passe d'une échelle 0 à 2 autour d'un pivot monté de 0 à 1 m par la piste `position` ; (c) trois gerbes additives côte à côte, intensité 1, 2 et 4, et un `mesh` additif de couleur 2,0.
  2. Les fichiers entrent dans les tests d'aller-retour, relus et réécrits à leur version avec les octets du fichier.
  3. Documentation : clés, lois, repères, limites, cibles 8 bits.
- Validation : `bash Tools/check-docs.sh --strict` ; échantillon ouvert dans l'éditeur ; suite complète.
- Commit : `docs(effects): sample and document anchor axes, mesh position tracks and HDR colours`
- Fait (2026-12-23) : `Tools/generate-anchor-axes-hdr-sample.py` écrit `Effects/AnchorAxesHdr.vfx` (v10, 2 s, huit éléments : barres sur `mixamorig:LeftHand` avec `axes: root` puis avec les axes de l'os, 0,5 m en arrière dans le repère de l'ancre, orange et cyan ; boîte d'échelle 0 → 2 autour d'un pivot monté de 0 à 1 m par la piste `position`, à 2 m sur le côté ; trois gerbes additives de piste `color` 0,5, 1 et 2 sur des clés d'intensité 2, soit 1, 2 et 4 ; deux boîtes additives de couleur 1 et 2) et `Particles/AnchorAxesHdrSparks.particle` (v7), et les inscrit au catalogue. Écart assumé sur les fichiers : pas de modèle ni de texture nouveaux, l'échantillon reprend `Entities/Box.staticModel` (cube unité) et la texture `soft_particle` du même projet, déjà créés pour lui (aucune donnée tierce). Le chargement puis l'écriture par le moteur rendent les deux fichiers aux mêmes octets ; ils entrent dans `VisualEffectTrailFormatTests.WrittenSamples` (version 10) et `ParticleProjectFilesFormatTests.WrittenSamples`. Échantillon ouvert dans l'aperçu de l'éditeur par `VisualEffectPreviewOpeningGpuTests.TheCataloguedAnchorAxesHdrSampleIsReadyAndPlaysOnItsStandIn` (doublure `AnchorPoseRig`, clip `Soldier_Run`, 15 pas par seconde : état prêt sans problème, clip piloté ; sur 29 pas, barre `axes: root` à l'orientation de la racine, barre de l'os qui tourne avec la main, boîte d'échelle k / 15 et de pivot k / 30) ; l'ouverture dans l'éditeur lui-même est faite en T4.2. Documentation : `visual-effects.md` (version 10, clé `axes`, piste `position`, couleurs HDR, cibles 8 bits, limites), `particle-system-features.md` (version 7, `intensity`, rendu HDR, limites), `demos-check-notes.md` (échantillon, acceptation en attente de T4.2), `README.md` de l'échantillon (six étapes et régénération). Docs : port Python de `check-docs` (`check_docs_port.py`, admis par le coordinateur à la place de `bash Tools/check-docs.sh --strict`), 789 fichiers, 2 390 liens, 0 violation. Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 314 réussis, 1 échec, `AudioEffectDspTests.RenderingADecayedTail_IsNotSlowerThanRenderingTheSignal` (mesure de temps audio sans lien), réussi trois fois sur trois relancé seul.

### 🧪 T4.2 — Recette sur captures

- Objectif : captures de l'aperçu remises à l'auteur.
- Étapes :
  1. Éditeur lancé avec `--remote` ; captures par `capture.window` (ADR-0092) aux pas 0, 3, 8 et 15 de l'aperçu à 15 pas par seconde, pipeline hérité puis pipeline linéaire, sans entrée synthétique.
  2. Un tableau donne pour chaque pas l'orientation attendue des deux barres, la hauteur du pivot, l'échelle du modèle et la luminance relative des trois gerbes.
- Validation : captures et README dans un dossier de recette hors dépôt ; la tâche reste 🧪 jusqu'à la recette de l'auteur.
- Commit : `docs(tasks): record the anchor axes and HDR colour captures`
- Bloqué (2026-12-23), voir O20 : l'aperçu d'un `.vfx` se règle seulement dans son inspecteur (`VisualEffectAssetInspectorPanel` : entité d'aperçu, vide par défaut, clip, pas par seconde, bouton **Step**), et rien n'y mène sans entrée synthétique. Le contrôle à distance n'a aucune commande `.vfx` (`asset.open` couvre les `.material`, `.particle`, `.uiscreen`, `.sound` et `.entity`, `docs/editor/editor-remote-control.md`) et `EditorAutomationOptions` n'a aucune option d'aperçu d'effet (les options `--cutscene-preview-*` visent les cutscenes). Les recettes d'effet précédentes cliquaient à la souris Win32, ce qui n'est plus admis. Aucune capture faite ; le tableau des valeurs attendues aux pas 0, 3, 8 et 15 est prêt dans le README du dossier de recette.
- Fait (2026-12-23), décision du coordinateur sur O20 (auteur absent) : pas de commandes d'aperçu dans ce chantier ; captures prises dans le jeu par `EffectAssetDemo`, qui se capture lui-même, et lignes de l'éditeur décrites d'après le code de l'inspecteur et les tests. Sélection générique ajoutée à la démo, sans API publique : `CASAENGINE_VFX_SAMPLE_EFFECT` joue un autre effet catalogué du projet de `CASAENGINE_VFX_TRAIL_SAMPLE` sur la même doublure qui court (journal : position et échelle de chaque élément à chaque pas) ; `CASAENGINE_EFFECT_DEMO_CAMERA` (six nombres) place la caméra de tout échantillon ; documentées dans `demos-check-notes.md`. Défaut trouvé par les captures et corrigé : `Entities/Box.staticModel`, repris en T4.1, n'a ni texture ni matériau et se dessine en magenta (matériau manquant) dans un effet, ce qui faussait les couleurs des boîtes additives ; l'échantillon a maintenant son modèle (`Models/AnchorAxesHdr/white-box.staticModel`, géométrie de cette boîte, image blanche à bord gris `Textures/AnchorAxesHdr/white-box.png` et sa `.texture`), comme le plan le prévoyait ; « behind » remplacé par « along −Z » dans la doc. Captures : 18 images (pas 0, 3, 8 et 15, pipelines hérité et linéaire, barres de près, vue large, gros plan HDR au pas 15) et deux planches. Vu : barre `axes: root` de même direction aux quatre pas, barre de l'os qui tourne ; pivot 0 / 0,1 / 0,267 / 0,5 m et côté 0 / 0,2 / 0,533 / 1 m, le bas au sol ; gerbes 1 : 1,98 : 3,91 sur le bleu dans le pipeline hérité (rouge et vert bornés, O19), rapports compressés par le tone mapping dans le pipeline linéaire ; boîtes additives : bleu ajouté 62 puis 127. Aucun rendu de test ajouté : `StaticModelEffectGpuTests` et `ParticleHdrColorGpuTests` mesurent déjà la loi dans une cible non bornée. Dossier : `D:/development/r7-runs/effect-anchor-axes-hdr-20261222/` (README). Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 315 réussis, 0 échec ; docs : port Python de `check-docs`, 0 violation. Reste 🧪 jusqu'à la recette du coordinateur, après la vérification indépendante (T4.3).

### ✅ T4.3 — Vérification indépendante

- Objectif : relecture par un vérificateur (rôle `verifier`) du diff complet : lois au pas, format et migrations, zéro allocation, état GPU, pixels inchangés des effets existants, mutations sur le code nouveau.
- Validation : verdict CONFIRMED, ou constats corrigés dans une tâche ajoutée.
- Commit : `docs(tasks): record the anchor axes and HDR colour verification`
- Fait (2026-12-23), vérificateur indépendant EFFECT-ANCHOR-AXES-HDR-V : **CONFIRMED avec réserves**. Le travail a été refait sur des worktrees détachés de `0782da257` et de `0dbbce38d` ; la base n'a reçu que le fichier de démo de la tête.
  - Build des deux solutions : 0 erreur. Suite complète, sans `--no-build` : 14 315 réussis, 0 échec. Port Python de `check-docs` : 0 violation. D-23 : 0 occurrence sur les 15 commits.
  - Code conforme au plan et à R1 à R6 : clé `axes`, décalage et piste `position` dans les axes de l'ancre, loi `DecodeColor(texel × c / k) × k` (k calculé sur le CPU, exactement 1 pour c ≤ 1), facteur final `lerp(k, 1, tint_amount)`, facteur des particules séparé de la couleur 8 bits en quad et en `Mesh`, intensité de départ prise à t = 0, clé `hdr_color` sur `Vector3ColorEditor`. Versions écrites au plus petit utile, refus sous l'ancienne version avec le chemin de la clé ; le générateur de l'échantillon redonne les mêmes contenus.
  - Mutations : 19 sur 20 tuées.
  - Captures prises par la démo elle-même, au pas 8, base contre tête : MeshMotion et AnchorDraws donnent 0 pixel différent, pipelines hérité et linéaire ; HandTrail donne 0 pixel en linéaire.
  - Mesures HDR recomputées : gerbes 1 : 1,975 : 3,913 sur le bleu du pipeline hérité ; bleu ajouté aux boîtes 65 puis 128.
- Réserves, à trancher par le coordinateur :
  1. La mutation « `root` traité comme `root_yaw` » survit : aucun test ne vérifie que `axes: root` garde l'inclinaison de la racine (`VisualEffectRuntime.cs:1995`).
  2. HandTrail, pipeline hérité, pas 8 : un pixel diffère d'un niveau, en (549, 431). L'écart est stable (trois images par build) et invisible, mais la validation globale demande 0 pixel. Cause probable : les traînées passent par `TexturedPrimitive_HdrScale` au facteur 1 ; elle n'est pas isolée.
  3. Une piste `color` de particules multipliée par un `scale_by` négatif n'est pas ramenée à 0 (`VisualEffectRuntime.cs:1596`, `ParticleVertex.cs:40`), alors que la particule `Mesh` l'est (`StaticModelEffectDraw.cs:169-170`).
  4. ADR-0397 dit que la piste `color` des particules est rendue à la fin de l'élément ; le code ne remet pas `ColorScale` (sans effet, l'entité est détruite).
  5. `SplitHdr` replie l'intensité dans la couleur 8 bits quand couleur × intensité ≤ 1 (`ParticleAssetInspectorPanel.cs:2375`).
- Dossier : `D:/development/r7-runs/effect-anchor-axes-hdr-20261222/verify/` (README, captures, mutations).

### ✅ T4.4 — Réserves de la vérification indépendante

- Objectif : corriger les cinq réserves de T4.3, à la demande du coordinateur (EFFECT-ANCHOR-AXES-HDR-V, verdict `a4667d599`), tests d'abord.
- Commits : `test(effects): check that root axes keep the tilt of the root`, `fix(editor): round the colour of a split HDR key to the nearest level`, `fix(particles): draw quads of the HDR factor 1 with the base technique and clamp negative factors`.
- Fait (2026-12-23) :
  1. Test `RootAxes_KeepTheTiltOfTheRoot_NotOnlyItsHeading` : racine inclinée de 30° et tournée d'un quart de tour ; `axes: root` garde la rotation entière et y tourne son décalage, `root_yaw` n'en garde que le cap. La mutation « `root` traité comme `root_yaw` » (`TryReadRootAxes`) le fait échouer, et lui seul.
  2. Cause du pixel de HandTrail prouvée : sur OpenGL (DesktopGL), `nointerpolation` n'existe pas (`FLAT_ATTRIBUTE` vide), le facteur de `TexturedPrimitive_HdrScale` est interpolé et un 1 interpolé peut décaler un pixel d'un niveau. Correctif : les quads de facteur 1 (traînées, particules sans HDR) sont dessinés avec la technique de base, dans des dessins à part (un segment est coupé là où le facteur passe de 1 à une autre valeur). Captures de la démo au pas 8 refaites avec le correctif et comparées à celles de la base du vérificateur : HandTrail, MeshMotion et AnchorDraws, hérité et linéaire, 0 pixel différent (deux fois pour HandTrail hérité) ; le pixel (549, 431) revient à (255, 233, 174). Tests GPU : technique de base au facteur 1 sur 4 cas, segments coupés seulement là où le facteur change (1, 1 et 3 dessins). Le test d'avant, qui comparait les deux techniques sur une cible de 32 × 32 en projection orthographique, ne voyait pas l'écart.
  3. `ParticleVertex.HdrScale` ramène à 0 une composante négative ou non finie, comme `StaticModelEffectDraw` pour une particule `Mesh` ; test CPU (5 cas) et cas négatifs ajoutés au test GPU quad contre `Mesh`.
  4. ADR-0397 alignée sur le code, pas l'inverse : le composant de particules d'un élément appartient à l'entité que l'effet crée et détruit à sa fin, rien n'est à remettre ; remettre `ColorScale` serait du code mort. L'ADR dit aussi la technique de base au facteur 1 et le bornage à 0.
  5. `SplitHdr` gardé comme forme unique d'une valeur (l'intensité d'un sélecteur HDR se déduit de la valeur, comme celui d'Unity cité par l'ADR) : une clé dont couleur × intensité reste à 1 ou moins revient avec l'intensité 1 et la même lumière, et son fichier n'a pas besoin d'`intensity`. Défaut corrigé : la couleur était tronquée (`new Color(Vector3)`), (96, 64, 24) × 2 devenait (191, 128, 48) ; elle est maintenant arrondie, (192, 128, 48). Test : les 256 niveaux d'une clé d'intensité 1 reviennent identiques, (96, 64, 24) × 2 revient (192, 128, 48) × 1, (255, 128, 0) × 3 revient identique. ADR et doc d'usage le disent.
- Fusion de `main` intégré à `origin` (`977287a20`, 2026-12-23) : les ADR du chantier deviennent ADR-0389 (placement, ex-0362) et ADR-0390 (couleurs HDR, ex-0363), puis ADR-0396 et ADR-0397 à la dixième intégration d'`origin/main` (même jour) ; les citations des ADR locales du chantier suivent le décalage de +27 de cette intégration (ex-0319 à ex-0360), celles des ADR d'`origin` 0319 à 0345 ne changent pas. MGUI suit `b40f4ceb9`. Après la fusion : build des deux solutions, 0 erreur ; suite complète (sans `--no-build`), 15 165 réussis, 0 échec ; docs, port Python de `check-docs`, 828 fichiers, 0 violation.
- URL de `submodule.NvgSharp` dans la configuration partagée du dépôt du moteur : `https://github.com/xcasadio/NvgSharp.git`, celle de `.gitmodules` et celle de l'`origin` du module NvgSharp ; laissée telle quelle.
- Build des deux solutions : 0 erreur ; suite complète (sans `--no-build`) : 14 327 réussis, 0 échec ; docs : port Python de `check-docs`, 0 violation. Captures : `D:/development/r7-runs/effect-anchor-axes-hdr-20261222/fixes/`.

---

## Points ouverts

À trancher à l'approbation, ou à remonter en ⚠️ Blocked si la réponse manque. Une recommandation par point.

| Réf | Sujet | Recommandation | Tâche |
|---|---|---|---|
| O1 | Forme de la clé qui sépare les axes de la position. | Une clé d'ancre `axes`, chaîne `bone` (défaut, non écrit), `root` ou `root_yaw` : une seule clé, éditable, extensible ; les clés `inherit_bone_rotation` et `offset_in_bone_space` gardent leur nom, comme ADR-0385. | T1.1 |
| O2 | Offrir le cap seul (`root_yaw`), puisque le besoin parle des axes de lacet de la racine. | Oui : équivalent de `RotationConstraint.rotationAxis` limité à Y ; il garde le décalage horizontal quand la racine s'incline. Défini autour de l'`up` du monde (`ResolveUp`). | T1.2 |
| O3 | `axes: root` sans os ni marche d'os. | Refusé (ce sont déjà les axes de l'ancre sans os, ADR-0385) : une seule écriture par sens, fichiers stables. `root_yaw` reste admis sans os. | T1.1 |
| O4 | `axes` sans `inherit_bone_rotation` ni `offset_in_bone_space`. | Refusé, « has no effect ». | T1.1 |
| O5 | Pose de début de pas (`bone_pose_sample: step_start`) avec les axes de la racine. | Admis : position de l'os au début de pas, axes de la racine à la matrice de logique courante (il n'existe pas d'échantillon de début de pas d'une racine) ; limite écrite dans l'ADR, comme celle d'ADR-0380. | T1.2 |
| O6 | `axes` sur `trail` et sur `velocity_frame`. | Refusé sur `trail` (base et pointe sont dans les axes de l'os) ; `velocity_frame` inchangé, il a déjà son os facultatif. | T1.1 |
| O7 | Repère de la piste `position`. | Celui du décalage de l'ancre : axes de l'ancre quand `offset_in_bone_space`, axes du monde sinon ; ajoutée après `ground_height` ; ni échelle ni rotation de l'élément. C'est la translation locale d'une transformation TRS. | T2.1 |
| O8 | Piste `position` ou clé `pivot` dans l'espace du modèle (point du modèle autour duquel il grandit). | Piste `position` seule : elle couvre « pivot décalé non multiplié par l'échelle » et « deux échelles » (la piste et son `scale_by`) ; un pivot intérieur au modèle se règle par l'origine du modèle. Une clé `pivot` seulement si un besoin la demande. | T2.1 |
| O9 | Piste `position` sur `particles` aussi. | Non dans ce chantier : le besoin vise les `mesh` ; une particule a déjà le décalage d'ancre. | T2.1 |
| O10 | Loi d'une valeur au-delà de 1 dans le pipeline linéaire : décoder toute la valeur (loi actuelle des `mesh`, 2,0 → × 4,6 en linéaire) ou couleur de base décodée × intensité linéaire. | Intensité linéaire (`k = max(1, max canal)`, `DecodeColor(texel × c / k) × k`) : 2,0 double la lumière dans les deux pipelines, comme l'intensité HDR de Unity ; bit pour bit identique pour `c ≤ 1`. Change le rendu linéaire des seuls `mesh` dont une couleur dépasse déjà 1 (l'éditeur ne permet pas de l'écrire aujourd'hui). Le bord de dissolution (ADR-0386) et la teinte de base (ADR-0296) gardent leur loi ; écart écrit dans ADR-0397, alignement en suite possible. | T3.3 |
| O11 | Stockage HDR des gradients `.particle` : intensité par clé ou couleurs flottantes. | Intensité par clé (`intensity`, défaut 1) : la couleur 8 bits reste partout, aucun pixel ni octet existant ne change, modèle du sélecteur HDR de Unity. | T3.1 |
| O12 | Une piste `color` sur les éléments `particles` du `.vfx`, en plus des intensités du `.particle`. | Oui : facteur HDR par élément, canal par canal ; sans lui, un jeu dupliquerait un `.particle` par couleur (contournement). Multiplié après `ColorTint`. | T3.1, T3.2 |
| O13 | HDR des traînées (`trail`). | Hors périmètre : facteur 1 dans les quads explicites ; à ajouter par la même voie si un besoin vient. | T3.3 |
| O14 | Interpolation de l'intensité. | Linéaire entre les clés de couleur qui encadrent l'instant ; intensité de la particule = départ × durée de vie, comme la couleur. | T3.1, T3.2 |
| O15 | Éditeur HDR : changer MGUI ou ajouter une clé d'éditeur côté éditeur. | Clé `hdr_color` enregistrée par `EditorInspectorOptions.CreateEditorRegistry`, bâtie sur les options HDR existantes de `MGColorField` ; aucun changement de MGUI sauf blocage constaté en T3.4. Borne d'édition 64. | T3.4 |
| O16 | Validation des composantes négatives de la piste `color` d'un `mesh`. | Inchangée (le runtime les ramène à 0, des fichiers existants restent valides) ; la nouvelle piste `color` des particules refuse les négatives. | T3.1 |
| O17 | Une ADR ou deux. | Deux : ADR-0396 pour le placement (points 1 et 2), ADR-0397 pour les couleurs HDR (point 3) — deux sous-systèmes (ancre et transformation d'un élément ; shaders, format `.particle`, éditeur de couleur) livrables séparément. Numéro 0397 à réserver par le coordinateur ; sinon tout en ADR-0396. | T0.1 |
| O18 | Numéros de version. | `.vfx` v9 pour les phases 1 et 2 (`axes`, `position`), `.vfx` v10 pour la phase 3 (piste `color` des particules), `.particle` v7 (intensité) : chaque phase se fusionne seule. Si une autre branche prend 9 ou 10 avant la fusion, renuméroter à la fusion (constantes, ordre dans `Save`, tests, échantillon, doc, ADR). | T1.1, T3.1 |
| O19 | Cibles 8 bits. | Documenter seulement : sur une cible 8 bits chaque canal est borné à 1 après la loi ; sur la cible HDR la valeur reste jusqu'au tone mapping et au bloom. Pas de changement du pipeline. | T3.3, T4.1 |
| O20 | Recette T4.2 sans entrée synthétique : l'aperçu d'un `.vfx` (entité d'aperçu, clip, pas par seconde, pas à pas) n'est atteint ni par le contrôle à distance ni par les options d'automatisation. Choix : (a) tâche moteur ajoutée avant T4.2 : commandes génériques du contrôle à distance pour l'aperçu d'effet (ouvrir un `.vfx`, poser l'entité d'aperçu, le clip et les pas par seconde, avancer ou aller à un pas, lire l'état), avec ADR (suite d'ADR-0093) ; (b) recette faite à la main par l'auteur sur le tableau préparé ; (c) images rendues hors éditeur par un test, en complément seulement. Le passage du pipeline hérité au pipeline linéaire dans l'éditeur reste aussi à vérifier. | Décision du coordinateur (2026-12-23, auteur absent) : pas de (a) dans ce chantier, pour garder son périmètre ; captures prises dans le jeu par `EffectAssetDemo` (T4.2). (a), commandes génériques du contrôle à distance pour l'aperçu d'effet avec une ADR qui suit ADR-0093, reste ouvert pour un plan moteur ultérieur. | T4.2 |

## Hors périmètre

- Piste `position` sur `particles`, `bound_meshes` ou `trail` ; clé `pivot` dans l'espace du modèle.
- Axes de la racine pour `velocity_frame` ; échantillon de début de pas d'une racine.
- HDR des traînées, de la teinte de base (ADR-0296), du bord de dissolution (ADR-0386) et de la teinte `ColorTint` du composant de particules.
- Changement du tone mapping, du bloom ou du format des cibles du pipeline.
- Changement du format `.cutscene` ; changement de MGUI (sauf blocage remonté en T3.4).
