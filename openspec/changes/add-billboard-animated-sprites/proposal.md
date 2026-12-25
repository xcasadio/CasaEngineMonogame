# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Why

Un jeu 3D peut utiliser des personnages et des décors en images 2D. Il faut alors que l'image tourne vers la caméra. Unity, Unreal et Godot offrent cette fonction, souvent appelée « billboard ». CasaEngine ne l'offre pas pour ses sprites.

L'origine du besoin est le dépôt dbz-legends-decomp, changement prévu `add-fighter-sprite-conversion` (non créé), décrit dans `docs/CASAENGINE_BATTLE_STUDY.md` §6 et §7. Le besoin est formulé ici de façon générique.

### Faits vérifiés (commit `5ad7c518a`)

- `AnimatedSpriteComponent` dessine avec sa position et son échelle, mais ignore son orientation (`CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:519`, `docs/engine/oriented-sprites.md`, section « Limits »).
- `StaticSpriteComponent` suit toute la transformation du monde (ADR-0151), mais rien ne le tourne vers la caméra. L'ADR-0151 dit que faire face à la caméra est une option, pas la règle.
- Seules les particules savent faire face à la caméra (`CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:230`).
- Le monde se dessine une fois par vue et expose la vue en cours (`CasaEngine/Framework/Scene/World/World.cs:1520`, `CasaEngine/Framework/Rendering/RenderFrame.cs`).
- Aucun changement ouvert ne couvre ce besoin. Le seul changement ouvert, `add-sprite-scale-rotation-tween`, anime l'échelle et la rotation par cinématique.

## What Changes

- **Un mode d'orientation**, `orientation_mode`, sur les deux composants de sprite :

  | Mode | Effet |
  |---|---|
  | `Planar` | Dessin du sprite animé avant ce changement : l'orientation est ignorée |
  | `World` | Le sprite suit toute la transformation de son entité |
  | `FaceCamera` | Le sprite reste parallèle à l'écran |
  | `FaceCameraUpright` | Le sprite tourne vers la caméra autour de l'axe vertical seulement, et reste debout |

- **Valeur par défaut** : `World` pour les deux composants. Décision de l'auteur du 2026-12-25 (ADR-0484) ; le sprite animé avait d'abord `Planar`. Les fichiers du dépôt enregistrés sans la clé portent maintenant `Planar`, pour garder leur aspect.
- **Calcul par vue** : deux caméras qui regardent le même sprite le voient chacune de face.
- **Animations composées complètes** : positions, rotations, retournements et coins des parties restent justes dans le plan tourné.
- **Éditeur** : le mode se règle dans l'inspecteur et se voit dans la vue du monde.
- **Un sample, de la documentation et un ADR.**

### Hors périmètre

- Le choix d'une image selon l'angle de vue : changement `add-directional-sprite-animations`.
- `VideoSpriteComponent`, les cartes de tuiles et l'interface.
- Les ombres et l'éclairage des sprites.
- L'orientation des volumes de collision : ils gardent la pose de l'entité.
- La transparence et les modes de fusion de `AnimatedSpriteComponent`.

## Capabilities

### New Capabilities

- `sprite-orientation` : modes d'orientation des sprites statiques et animés, dont les deux modes face à la caméra.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `AnimatedSpriteComponent`, `StaticSpriteComponent`, `SpriteRendererComponent` (surcharges ajoutées, aucune modifiée).
- **Éditeur** : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`.
- **Tests** : `CasaEngine.Tests/Animation/`, tests de sprites orientés existants.
- **Sample** : `Projects/OrientedSpriteSample`.
- **Docs** : `docs/engine/oriented-sprites.md`, `docs/engine/static-sprite-component.md`, `docs/engine/animation2d-composed-format-v1.md`, un ADR.
- **Coordination** : `add-sprite-scale-rotation-tween` modifie aussi `StaticSpriteComponent.cs`. Les deux changements sont indépendants, mais il vaut mieux les exécuter l'un après l'autre.
- Aucune nouvelle dépendance.

## Un ou deux changements ?

Ce changement reste séparé de `add-directional-sprite-animations`, pour trois raisons :

- il sert seul : arbres, nuages, objets à ramasser, effets ;
- il touche le rendu, alors que l'autre ajoute un format d'asset et un éditeur ;
- chacun se relit et se teste seul.

Ordre conseillé : celui-ci d'abord.

## Questions pour l'auteur

**Décision de l'auteur du 2026-12-23 : plan approuvé, avec toutes les options recommandées ci-dessous.** Elles sont appliquées dans le design.

1. **Le sprite est-il parallèle à l'écran, ou tourné vers la position de la caméra ?** Recommandation : parallèle à l'écran. L'image n'est jamais déformée, même au bord de l'écran.
2. **Faut-il aussi ces modes sur `StaticSpriteComponent` ?** Recommandation : oui. Le calcul est le même, et les décors simples en ont besoin.
