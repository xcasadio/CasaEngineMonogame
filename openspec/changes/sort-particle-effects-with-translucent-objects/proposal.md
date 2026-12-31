# Proposal

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Why

Une fumée, un faisceau ou une traînée placés derrière un sprite mélangé ou un maillage translucide s'affichent devant lui. Leurs quads passent après toute la file commune des sprites et des maillages (ADR-0571), et un objet translucide n'écrit pas la profondeur qui les cacherait. L'auteur a demandé le 2026-12-31 de les faire entrer dans l'ordre commun par ce changement séparé, juste après l'ADR-0571.

Équivalent moderne : Unity, Unreal et Godot trient un système de particules **en entier** contre les autres objets translucides, puis ses particules à l'intérieur (`design.md`, § 1).

### Faits vérifiés (sur `2e0151106`)

- **Un paquet ne sait pas à quel effet il appartient.** `ParticleRenderPacket` a `EmitterIndex` et `ParticleIndex`, sans lien avec son composant (`CasaEngine/Framework/Particles/Rendering/ParticleRenderPacket.cs`).
- **Tous les paquets d'une vue sont triés ensemble** : `RenderQueue`, `Layer`, puis distance si l'un des deux paquets comparés la demande (`ParticleRenderPacketSorter.Compare`). Le tri est par insertion, sur tous les paquets de la vue.
- **Trois composants soumettent des paquets** : `ParticleSystemComponent.Draw` (tous ses émetteurs, rubans compris, en un appel), `EffectTrailComponent.Submit` (un paquet par segment), `EffectBeamComponent.Submit` (un paquet pour le faisceau et ses branches). Les deux derniers ont la file 3000 et la couche 0.
- **`ParticleRendererComponent.Submit` est public** : un jeu peut soumettre ses propres paquets.
- **Le rendu passe après les sprites et avant les lignes 3D** (`CasaEngineGame.cs`, liste donnée à `RenderPipeline`).
- **Un effet visuel (`.vfx`) crée un composant par élément** (`VisualEffectRuntime.cs:591` et `:671`). Ses éléments `mesh` sont déjà triés un par un, avec les autres maillages.
- **`ParticleSystemComponent` n'a pas de `draw_order`.** `StaticSpriteComponent` et `VideoSpriteComponent` en ont un.

## What Changes

- Chaque système de particules, chaque traînée et chaque faisceau devient **un objet** de l'ordre commun de l'ADR-0571, à la profondeur dans la vue du centre de ce qu'il dessine.
- `RenderQueue`, `Layer` et `SortMode` d'un émetteur ordonnent les particules **à l'intérieur** de leur système. Ils ne classent plus deux systèmes entre eux.
- `ParticleSystemComponent` reçoit `draw_order` (entier, défaut 0), la même priorité que celle d'un sprite, comparée avant la distance (question P2).
- Un effet visuel (`.vfx`) reçoit aussi `draw_order`, donné à ses particules, à ses traînées et à ses faisceaux. C'est leur seul réglage possible : une traînée et un faisceau n'existent que dans un `.vfx` (`VisualEffectRuntime.cs:739` et `:774`).
- Les quads des particules passent par un tampon de la carte graphique, rempli une fois par vue (`design.md`, § 4).
- Aucun réglage pour revenir à l'ancien ordre.

### Hors périmètre

- Trier un effet visuel composé (`.vfx`) comme un seul objet (question P1).
- `draw_order` sur les maillages, ceux d'un effet visuel compris : aucun composant de maillage n'a de priorité aujourd'hui. Celui d'un `.vfx` ne s'applique donc pas à ses éléments `mesh`.
- `draw_order` élément par élément dans un `.vfx`.
- La clé de tri d'un `DepthSortable2DComponent` sur un effet (`design.md`, § 7).
- Les lignes 3D, qui restent après.
- Un film qui teste et écrit la profondeur : c'est une autre suite de l'ADR-0571 (`design.md`, § 5).
- Une transparence indépendante de l'ordre, un découpage d'un grand effet en morceaux.

## Capabilities

### New Capabilities

- `particle-rendering` : ordre des particules à l'intérieur d'un système, priorité d'un système.

### Modified Capabilities

- `scene-draw-order` : les systèmes de particules, les traînées et les faisceaux entrent dans l'ordre commun. À écrire après l'archivage de `sort-blended-sprites-with-translucent-meshes`.

## Impact

- **Runtime** : `ParticleRendererComponent.cs`, `ParticleRenderPacketSorter.cs`, `ParticleSystemComponent.cs`, `EffectTrailComponent.cs`, `EffectBeamComponent.cs`, `VisualEffectRuntime.cs`, `VisualEffectAsset.cs` et son sérialiseur, `ViewTransparentQueue.cs`, `DefaultViewPipeline.cs`.
- **Éditeur** : le champ `draw_order` du composant et celui de l'effet visuel, leur lecture et leur écriture (`EditorEntityJsonSerializer`, `VisualEffectAssetJsonWriter`). Les vues de l'éditeur passent par `DefaultViewPipeline.FlushRenderers`.
- **Format** : une clé facultative `draw_order` sur `ParticleSystemComponent`, et une à la racine d'un `.vfx`, avec la version suivante du format (15 aujourd'hui ; numéro à réserver au moment du code). Un fichier sans la clé se lit comme avant.
- **Images existantes** : relevé et règles au § 7 de `design.md`.

## Documentation Impact

- **Engine** : `docs/engine/particles.md` (tri, limites des lignes 199, 210 et 219), `particle-system-features.md`, `visual-effects.md` (`draw_order`, traînées, faisceaux, particules et maillages d'un même effet), `render-pipeline.md`, `sprites.md` et `static-sprite-component.md` (la limite « une fumée derrière s'affiche devant » disparaît).
- **Editor** : la page qui décrit les propriétés du composant, à trouver pendant la tâche 3.1.
- **Architecture** : `docs/architecture/render-pipeline.md`.
- **ADR** : ADR-0572, `Proposed`, écrite avec ce plan. Acceptée, elle amende l'ADR-0571.
- **Screenshots** : captures de la démo.
- **Examples** : `TranslucentDrawOrderDemo`, avec une fumée derrière puis devant le sprite mélangé.
- **Documentation validation** : `docs/documentation-coverage.md` et `Tools/check_docs.py --strict`.
