# Proposal

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Why

Un ciel qui passe, une colline lointaine qui bouge moins vite que le décor, une brume fixe devant l'image : ces couches ne peuvent pas se poser dans un monde. Un sprite reste à sa place, ne se répète pas et n'avance pas seul. Un jeu doit donc déplacer des sprites depuis son code à chaque image, et rien ne se voit dans l'éditeur.

Godot a un nœud pour cela, `Parallax2D`. Unity et Unreal donnent les briques : un sprite répété, une texture qui défile, un ordre de dessin (citations dans `design.md`).

### Faits vérifiés (sur `origin/main` `f65e42c5a`)

- `StaticSpriteComponent` porte l'image, la teinte, le mélange, l'ordre et l'échelle de couleur. Il n'a ni part de la vue, ni vitesse, ni répétition.
- `StaticSpriteComponent.Draw` ne dessine pas ses enfants, et `Entity.Draw` ne dessine, hors de la racine, que les `PrimitiveComponent` : sur une entité dont la racine est un sprite, un second sprite ne se voit pas. Les actions de sprite des cutscenes exigent cette racine (`CutsceneActionCoroutineFactory.cs:2732`).
- Il sait déjà lire un composant voisin sur son entité : `DepthSortable2DComponent` change son tri (`StaticSpriteComponent.cs:207` et `:537`).
- `World.Draw` est appelé une fois par vue et donne la vue en cours, `CurrentRenderFrame` (`World.cs:2105`). Les sprites sont mis en file à ce moment (`StaticSpriteComponent.cs:491`), et la file est vidée vue par vue. Une place qui dépend de la vue peut donc se calculer là.
- L'entité n'est dessinée que si sa boîte touche la vue. Seuls les effets de particules peuvent demander à être toujours dessinés (`World.cs:2289`, ADR-0584).
- Le tri commun des sprites et des modèles translucides (ADR-0571) est dans ce commit (`SpriteDrawSort.cs`).
- Les sprites sont lus au texel le plus proche, sans répétition (`SpriteRendererComponent.cs:504`). Une image prise dans une planche ne peut pas se répéter par l'adressage de la texture : ses voisines apparaîtraient.
- `PerspectiveCameraComponent.PictureOffset` décale l'image par la projection, sans bouger la caméra (`:101`, `:196`). Sa page dit : « it is not a per-layer parallax ».
- Une secousse s'ajoute à la vue sans toucher la caméra (ADR-0417). Le cadre de rendu garde aussi la vue sans secousse, `UnshakenView` (`RenderFrame.cs:24`).
- Une image capturée depuis la caméra de la vue recadre sa projection (`SceneCaptureCamera.cs`).
- La caméra 3D de l'éditeur a un plan lointain infini (`EditorCameraFactory.cs:21`).
- Un matériau sait faire défiler sa texture (`uv_scroll_velocity`, ADR-0324), sans part de la vue.
- `ScrollingLayerService` fait défiler des couches, mais au pas entier, pour une seule caméra, avec des valeurs poussées par le jeu à chaque image, sans éditeur ni fichier. Sa page la classe parmi les imitations d'une ancienne machine. Dans le dépôt, seule `Layers2dDemo` la configure.
- Un monde ouvert dans l'éditeur n'a pas de mise à jour continue. L'aperçu dans le coin et la vue pilotée demandent une caméra perspective (`docs/editor/world-viewport-cameras.md`).

**Aucun changement ouvert ne couvre ce besoin.**

## What Changes

- Un composant `ParallaxLayerComponent` (« Parallax Layer ») se pose sur une entité dont la racine est un sprite statique. Il règle la **part de la vue**, la **vitesse**, le **décalage** et la **taille de répétition**, en x et en y.
- Chaque vue calcule la place de la couche avec sa propre caméra, 2D ou perspective, image décalée comprise.
- L'image est répétée autant qu'il faut pour couvrir la vue, sans couture, en un seul dessin, dans la vue de l'éditeur aussi.
- Pendant une secousse de la caméra, toutes les couches tremblent avec le décor (O6).
- L'inspecteur prévient quand l'entité ne peut pas porter la couche : racine qui n'est pas un sprite, plusieurs sprites, deux composants.
- Le jeu change la vitesse, d'un coup ou en douceur ; la couche ne saute jamais.
- Une action de cutscene `ScrollLayer` fait de même.
- La vue d'édition montre la couche à sa place, avec sa répétition ; un bouton y montre aussi le mouvement.
- Un monde sans ce composant est dessiné et enregistré comme avant.

### Hors périmètre

- Étendre, migrer ou supprimer `ScrollingLayerService` (O4).
- Les sprites animés, les vidéos, les cartes de tuiles et les modèles comme couches.
- Une couche faite de plusieurs sprites d'une même entité : une entité par image.
- Une couche qui suit une caméra qui tourne : c'est le rôle du ciel ou d'un sprite qui fait face à la caméra.
- Les bords où le défilement s'arrête (`limit_begin`, `limit_end` de Godot) : aucun besoin connu.
- Garder l'avance d'une couche dans une sauvegarde de partie.

## Capabilities

### New Capabilities

- `parallax-layer` : couche de parallaxe posée dans le monde, calcul par vue, secousses, répétition, défilement, action de cutscene, édition.

### Modified Capabilities

Aucune. L'action est ajoutée par sa propre exigence, comme le prévoit `split-cutscene-action-type-list`.

## Impact

- **Runtime** : `ParallaxLayerComponent` et son calcul (neufs), `StaticSpriteComponent.cs`, `SpriteRendererComponent.cs`, un shader `LayerSprite.fx` et `Content.mgcb`, `World.cs` (entités toujours dessinées, réglage de la vue), `Entity.cs`, `RenderFrame.cs` et la capture (`SceneCaptureCamera.cs`, `SceneCaptureShot.cs`, `SceneCapturePass.cs`) ; pour l'action, `CutsceneActionTypes.cs`, une classe neuve, `CutsceneActionCoroutineFactory.cs`, `CutsceneRoles.cs`, `CutsceneValidator.cs`, `CutsceneDirector.cs`, `CutsceneAssetJsonSerializer.cs`.
- **Éditeur** : `WorldViewportPanel.cs`, `OverlayViewPipeline`, les préférences, `EditorDrawnBounds.cs`, une classe neuve pour l'inspecteur du composant et `ComponentEditorRegistry.cs` ; pour l'action, le catalogue, les propriétés, le résumé, l'écriture, le document en lecture seule et la timeline de `CasaEngine.EditorServices/Cutscenes`.
- **Format** : un type de composant et un type d'action de plus. Aucune version ne change.
- **API publique** : ajouts seulement.
- **Fichiers existants** : aucun à convertir.
- **Autre travail ouvert** : voir « Croisement » dans `design.md`.

## Documentation Impact

- **Engine** : une page neuve, `parallax-layers.md`, dans `docs/engine/` ; renvois depuis `static-sprite-component.md`, `scrolling-layers.md`, `perspective-camera-component.md` et `material-uv-transform.md` ; l'action dans `cutscenes.md` et `cutscene_commandes_sequentielles_async_coroutine.md` ; l'index `docs/engine/README.md`.
- **Editor** : `world-viewport-cameras.md` (bouton), `editor-preferences.md`, `cutscene-editor.md` (champs de l'action).
- **Architecture** : `docs/architecture/sprites.md` (entrée répétée).
- **Tutorials** : aucun changement.
- **ADR** : ADR-0612, `Proposed`, écrite avec ce plan.
- **Screenshots** : une capture de la démo et une de l'inspecteur.
- **Examples** : une démo `ParallaxLayersDemo`, décrite dans `docs/engine/demos-and-samples.md`.
- **Documentation validation** : `docs/documentation-coverage.md` et `python -I Tools/check_docs.py --strict`.
