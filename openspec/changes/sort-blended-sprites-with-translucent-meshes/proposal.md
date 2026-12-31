# Proposal

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Why

Un sprite mélangé passe toujours par-dessus un maillage translucide, même quand le maillage est devant lui. Le changement `draw-translucent-meshes-after-opaque-sprites` (ADR-0570) a mis les sprites opaques avant les maillages translucides ; il a laissé les sprites mélangés après eux, tous ensemble. L'auteur a demandé le tri commun le 2026-12-31.

Équivalent moderne : dans Unity et Godot, un sprite mélangé et un maillage translucide sont dans la même file, du plus loin au plus proche. Dans Unreal, c'est aussi le cas d'un sprite au matériau translucide ; le matériau par défaut d'un sprite y est découpé, donc hors de cette file (citations dans `design.md`, § 1).

### Faits vérifiés (sur `85d88e53c`)

- **Les maillages** ont leur file, `ViewTransparentQueue` : `Overlay` en dernier, puis profondeur dans la vue du centre du sous-maillage, puis soumission (`CasaEngine/Framework/Rendering/Draw/ViewTransparentQueue.cs`, `CompareOrder`).
- **Les sprites** ont la leur, triée par `CompareSpriteDisplayData` (`CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:849`) : clé de tri si l'un des deux en a une, sinon `translucent` en dernier, puis Z du monde, `draw_order`, soumission. Le Z est celui du monde, pas une profondeur dans la vue : le tri est faux pour une caméra qui regarde vers les Z croissants ou de biais (limite écrite dans l'ADR-0170).
- **`translucent` et la clé de tri** : `StaticSpriteComponent.Queue` ne transmet pas le drapeau à un sprite qui a un `DepthSortable2DComponent`. Il est lu, sauvé et sans effet.
- **`blend_mode` sans `translucent`** : le sprite est mélangé mais écrit la profondeur et reste trié parmi les opaques.
- **La clé d'un sprite sans clé** est `RenderSortKey2D.Default` : passe `YSortedWorld`, zéros ailleurs. Un `DepthSortable2DComponent` par défaut a `SortingLayer` 300 (`DepthSortable2DComponent.cs:19`) : il est donc après tout sprite sans clé.
- **Le sommet et l'index** d'une entrée viennent de sa place dans la file triée : une plage d'entrées se dessine sans nouvel envoi (`DrawEntries(…, start, end)`, ajouté par l'ADR-0570).

## What Changes

- Les sprites `translucent` et les maillages translucides d'une vue sont dessinés dans **un seul ordre**, du plus loin au plus proche dans la vue.
- Les sprites `translucent` se trient par **profondeur dans la vue**, plus par Z du monde. Le tri est juste pour toute caméra.
- `draw_order` devient, pour les sprites `translucent`, une **priorité comparée avant la distance** (question Q2).
- Toute la file des sprites suit une seule suite de critères : le résultat ne dépend plus du tri instable quand des sprites avec et sans clé se mêlent.
- `translucent` a un effet sur un sprite **à clé de tri** : il n'écrit plus la profondeur et entre dans l'ordre commun, à la place que donne sa clé.
- Un sprite **sans clé** dont `blend_mode` n'est pas `Opaque` est traité comme `translucent` (question Q1). Conséquence : une particule, un faisceau, une traînée ou une ligne 3D derrière lui s'affiche devant lui.
- Aucune clé JSON neuve, aucun format, aucune API publique, aucun réglage.

### Hors périmètre

- Les particules, les faisceaux et les traînées : ils restent après (raison dans `design.md`, § 6 ; question Q3).
- Les films : un film garde sa règle, il ignore la profondeur (`design.md`, § 5).
- Une priorité de tri sur les maillages, une transparence indépendante de l'ordre, un tri par triangle.
- `translucent` sur les tuiles, les quads libres et les appels directs à `DrawSprite` sans le drapeau : même image qu'aujourd'hui.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `scene-draw-order` : le tri commun remplace « sprites mélangés après les maillages translucides ». Cette capacité vient de `draw-translucent-meshes-after-opaque-sprites`, à archiver avant ce changement.
- `sprite-rendering` : ordre des sprites translucides, effet du drapeau avec une clé, sprites mélangés.

## Impact

- **Runtime** : `SpriteRendererComponent.cs`, `StaticSpriteComponent.cs`, `CasaEngine/Framework/Rendering/Draw/ViewTransparentQueue.cs`, `DefaultViewPipeline.cs`.
- **Éditeur** : aucun fichier. Ses vues passent par `DefaultViewPipeline.FlushRenderers`.
- **Images existantes** : six mondes des projets ont des sprites mélangés ; un seul peut changer d'image, `SpriteCutsceneSample/LiveWorld` (relevé dans `design.md`, § 7). Un jeu change dans les cas du § 7.

## Documentation Impact

- **Engine** : `docs/engine/render-pipeline.md`, `pbr-rendering.md`, `sprites.md`, `static-sprite-component.md` (`translucent`, `draw_order`, `blend_mode` ; deux sprites mélangés superposés peuvent s'échanger, remède `draw_order` ; ce qui est dessiné devant un sprite mélangé), `video.md`, `rendering-2d-3d-spaces.md`.
- **Editor** : aucun changement.
- **Architecture** : `docs/architecture/render-pipeline.md`, `docs/architecture/sprites.md`.
- **Tutorials** : `docs/tutorials/sprites.md`, à relire (il modifie `draw_order` et `blend_mode`).
- **ADR** : ADR-0571, `Proposed`, écrite avec ce plan. Acceptée, elle amende les ADR-0131, 0163, 0170 et 0570.
- **Screenshots** : captures de la démo.
- **Examples** : la démo `TranslucentDrawOrderDemo`, complétée.
- **Documentation validation** : `docs/documentation-coverage.md` et `Tools/check_docs.py --strict`.
