# Proposal

## Why

Quand une image est fausse, il faut deviner quelle partie du rendu l'abîme. Aujourd'hui, on ne peut ni couper un effet, ni voir les triangles ou les normales d'un jeu en marche. Ce lot permet d'isoler le défaut en quelques clics, à l'auteur comme à un agent.

Source : lot 4 de l'étude [debug-tools-study.md](../../../docs/audits/debug-tools-study.md), approuvée le 2026-12-25 (T16 à T20, T22, T23, T24).

### Ce que l'on pourra faire

- Couper un effet dans l'image affichée : ombres, bloom, occlusion ambiante, brouillard, lissage, conversion des couleurs ; corriger l'exposition.
- Cacher une famille d'objets : ciel, opaques, transparents, particules, interface du jeu.
- Changer de vue : fil de fer, sans éclairage, éclairage seul, sans texture, normales, profondeur, pixels peints plusieurs fois.
- Figer la liste des objets visibles, puis tourner autour avec la caméra libre pour voir ce qui est écarté.
- Un agent fait de même avec `debug.set`, et compare les images avec le lot 2.

### Faits vérifiés dans le code (`583a82b86`)

- **L'environnement d'une vue est lu à plusieurs endroits** : ombres (`CasaEngine/Framework/Rendering/RenderPipeline.cs:406`), mode de couleur (`:791`), résolution (`Environment/EnvironmentResolver.cs:28`) et son cache.
- **Le résultat de cette résolution est une structure**, avec les réglages de bloom, d'occlusion, de brouillard, d'exposition et de lissage (`Environment/ResolvedEnvironmentSettings.cs`).
- **Trois chemins dessinent les maillages** : statiques (`Draw/RenderPass.cs`), instances (`Draw/InstanceBatcher.cs`) et skinnés (`SkinnedMeshRendererComponent`).
- **Une technique « normales » trompeuse existe**, sans appelant : `RiggedModelNormalDraw` (`CasaEngine/Content/Shaders/skinEffect.fx:858`). `SkinedDebugModelDraw` (`:895`) n'a pas d'appelant non plus.
- **La prépasse de profondeur ne tourne qu'avec l'occlusion ambiante**, en couleurs linéaires et en perspective (`RenderPipeline.RenderHdrView`).
- **Le tri des objets visibles vient de la caméra dessinée** (`CasaEngine/Framework/Scene/World/World.cs`, `Draw`).

## What Changes

- **Outils `render.*`** : interrupteurs d'effets, interrupteurs par famille, choix d'une vue, tri figé.
- **Un état de débogage par vue**, interne, absent d'un jeu publié. Il ne modifie ni le monde, ni ses réglages, ni un matériau.
- **Un shader `DebugView`** pour les vues sans éclairage, normales, profondeur et surdessin, plus ses techniques skinnées.
- **Supprimées** : les techniques `RiggedModelNormalDraw` et `SkinedDebugModelDraw`, sans appelant.

**Hors périmètre :** canaux de matière (T21) ; coût des shaders (T25) ; sprites et tuiles (lot 8) ; images intermédiaires et valeur d'un pixel (lot 5) ; allumer un effet que le monde n'utilise pas ; menu de vues dans la barre de l'éditeur, le panneau des outils suffit.

## Capabilities

### New Capabilities

- `debug-render-views` : couper, cacher ou remplacer une partie du rendu 3D pour isoler un défaut.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `RenderView`, `RenderPipeline`, `EnvironmentResolver`, `DefaultViewPipeline`, `ForwardRenderPipeline`, `RenderPass`, `InstanceBatcher`, `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent`, `World.Draw`, `Framework/DebugTools/`.
- **Contenu** : `DebugView.fx`, `skinEffect.fx`.
- Aucun changement de format, aucune API publique, aucune dépendance.

## Documentation Impact

- **Engine** : `debug-tools.md` (section « Find a wrong picture »), `render-pipeline.md`, `shader-naming-convention.md` si le nom d'un shader y est listé.
- **Editor** : `play-in-editor.md`, un renvoi.
- **Architecture** : `debug-tools.md`, `render-pipeline.md`, `materials-and-shaders.md`.
- **Tutorials** : aucun.
- **ADR** : 0508 et 0509.
- **Screenshots** : une planche des vues, dans `docs/images/engine/`.
- **Examples** : `DebugToolsDemo`.
- **Documentation validation** : `bash Tools/check-docs.sh --strict`, `doc-verifier`, lignes S10, S12 et S37 de `docs/documentation-coverage.md`.

## Questions à l'auteur

Aucune. Trois choix pris ici, à corriger au besoin : un interrupteur sait couper un effet, pas en ajouter un ; un objet caché garde son ombre ; ces outils marchent aussi dans l'éditeur hors du Play, car ils ne changent rien au monde.
