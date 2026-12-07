# Restructuration des documents : mesure de départ

Sortie de `bash Tools/check-docs.sh` au commit `3406d694` (après le déplacement de `ai-agent/` dans `docs/`, avant tout autre changement). Rapport figé : il ne se met pas à jour.

Contrôle du script sur un export propre de `98ac0f57` (`git archive 98ac0f57 docs ai-agent`) : nombres de fichiers et de lignes identiques au tableau « État vérifié » du plan ([docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md)). Les octets diffèrent selon les fins de ligne de l'extraction et ne sont pas comparés.

## Tailles (information, sans seuil)

| Dossier | Fichiers `.md` | Lignes | Octets |
|---|---|---|---|
| `docs` | 2 | 223 | 25015 |
| `docs/audits` | 26 | 7430 | 622897 |
| `docs/audits/editor-remote-control-2-baseline` | 1 | 18 | 2115 |
| `docs/decisions` | 164 | 6839 | 842134 |
| `docs/editor` | 18 | 6202 | 255986 |
| `docs/editor/ui-screen-editor` | 5 | 838 | 46324 |
| `docs/engine` | 59 | 18004 | 885621 |
| `docs/tasks` | 89 | 32349 | 3557563 |
| `docs/tasks/archive` | 73 | 28549 | 2547699 |

## Violations par type

| Type | Nombre |
|---|---|
| `BROKEN-LINK` | 58 |
| `INFO-LINK` | 206 |
| `NO-HEADER` | 81 |
| `NO-README` | 4 |
| `NOT-INDEXED` | 1 |

`INFO-LINK` : lien cassé dans un fichier en lecture seule (audit, ADR numérotée), non compté.

## Détail hors `INFO-LINK` et `NO-HEADER`

```text
BROKEN-LINK	docs/plan-template.md	../audits/<analyse>.md
BROKEN-LINK	docs/tasks/archive/asset-handles-tasks.md	../audits/mgui-gaps-from-xaml-screens.md
BROKEN-LINK	docs/tasks/archive/content-browser.md	update-mgui.md
BROKEN-LINK	docs/tasks/archive/editor-remote-control-2-tasks.md	archive/editor-remote-control-tasks.md
BROKEN-LINK	docs/tasks/archive/mgui-desktop-frame-nonalloc-tasks.md	mgui-slider-nonalloc-tasks.md
BROKEN-LINK	docs/tasks/archive/mgui-nonalloc-suite-tasks.md	archive/mgui-desktop-frame-nonalloc-tasks.md
BROKEN-LINK	docs/tasks/archive/mgui-nonalloc-suite-tasks.md	archive/mgui-text-nonalloc-tasks.md
BROKEN-LINK	docs/tasks/archive/mgui-polygon-triangulation-tasks.md	archive/mgui-nonalloc-suite-tasks.md
BROKEN-LINK	docs/tasks/archive/mgui-text-nonalloc-tasks.md	mgui-slider-nonalloc-tasks.md
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example-analysis-report.md
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Samples/Content/Dude/Dude.fbx
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Samples/Samples/Samples/Animation/CharacterAnimation/05-CharacterCrossFadeSample.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Samples/Samples/Samples/Animation/CharacterAnimation/07-CompressionSample.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Samples/Samples/Samples/Animation/CharacterAnimation/08-MixingSample.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Samples/Samples/Samples/Animation/CharacterAnimation/10-SkeletonMappingSample.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Samples/Samples/Samples/Animation/CharacterAnimation/IK%20Samples
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/AnimationController.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/AnimationManager.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Animations/NBlendAnimation/BlendGroup.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Character/IK/LookAtIKSolver.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Character/IK/TwoJointIKSolver.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Character/Skeleton%20Animations/SkeletonKeyFrameAnimation_Compression.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Character/Skeleton%20Mapping/ChainBoneMapper.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Character/Skeleton%20Mapping/DirectBoneMapper.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Character/Skeleton%20Mapping/SkeletonMapper.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/IAnimationService.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/DigitalRune-master/Source/DigitalRune.Animation/Transitions/FadeInAndReplaceTransition.cs
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Assets/IKCourse.gltf
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Assets/Idle.animTex
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Assets/Running.animTex
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Assets/Walking.animTex
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Assets/Woman.gltf
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Assets/dq.gltf
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/AnimBaker.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/AnimTexture.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Blending.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/CCDSolver.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Chapter14Sample01.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Chapter15Sample01.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Clip.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/CrossFadeController.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Crowd.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/DualQuaternion.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/FABRIKSolver.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Pose.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Skeleton.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Track.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/Transform.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Code/TransformTrack.h
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Shaders/dualquaternion.vert
BROKEN-LINK	docs/tasks/archive/modern-animation-system-implementation-plan.md	animation-example/GameAnimationProgramming-master/AllChapters/Shaders/skinned.vert
BROKEN-LINK	docs/tasks/archive/skeletal-animation-blending-port-tasks.md	../../../treejs/examples/screenshots/webgl_animation_skinning_blending.jpg
BROKEN-LINK	docs/tasks/archive/skeletal-animation-blending-port-tasks.md	../../../treejs/examples/webgl_animation_skinning_blending.html
BROKEN-LINK	docs/tasks/archive/xaml-runtime-bridge-tasks.md	../audits/mgui-gaps-from-xaml-screens.md
BROKEN-LINK	docs/tasks/bound-screens-tasks.md	../../../docs/plan-bound-screens.md
BROKEN-LINK	docs/tasks/mgui-slider-nonalloc-tasks.md	mgui-desktop-frame-nonalloc-tasks.md
BROKEN-LINK	docs/tasks/mgui-slider-nonalloc-tasks.md	mgui-text-nonalloc-tasks.md
BROKEN-LINK	docs/tasks/save-game-service-tasks.md	?:[A-Za-z0-9
NO-README	docs/audits	
NO-README	docs/editor	
NO-README	docs/engine	
NO-README	docs/tasks/archive	
NOT-INDEXED	docs/tasks/pbr-ggx-back-facing-tasks.md	not cited by docs/tasks/README.md
```
