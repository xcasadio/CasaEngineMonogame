# Proposal

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Why

Un maillage translucide placé devant un sprite opaque disparaît. La file translucide commune des maillages est dessinée après les maillages à squelette et **avant** les sprites. Un maillage translucide n'écrit pas la profondeur : le sprite opaque, dessiné ensuite, le recouvre, même s'il est plus loin. Un jeu qui pose de grands sprites opaques en décor derrière des modèles 3D perd tous les maillages translucides placés devant eux. Le défaut a été reproduit dans un jeu en marche : le même maillage apparaît quand on retire le sprite.

Unity, Unreal et Godot dessinent tout l'opaque, puis tout le translucide (citations dans `design.md`).

### Faits vérifiés (sur `18700af92`)

Revérifiés le 2026-12-31 sur `origin/main` `9e2c23d70`, fusionnée dans la branche : les faits tiennent. `DefaultViewPipeline.cs` n'a pas changé, les lignes citées de `SpriteRendererComponent.cs` ont descendu de 1 à 6 lignes.

**L'ordre aujourd'hui**

- La liste des moteurs de rendu est : image derrière la vue, maillages statiques, maillages à squelette, sprites, particules, lignes 3D, reflets d'objectif (`CasaEngine/Framework/Application/CasaEngineGame.cs`, construction de `_renderPipeline`).
- `DefaultViewPipeline.FlushRenderers` les vide dans cet ordre et dessine la file translucide juste après le dernier moteur de maillages (`CasaEngine/Framework/Rendering/DefaultViewPipeline.cs:229-233`), comme le dit l'ADR-0163.

**Ce qu'un sprite écrit**

- Une entrée de sprite porte trois informations : `BlendMode`, `Translucent` (ADR-0170) et `IgnoresDepth` (ADR-0034). L'état de profondeur vient des deux dernières seulement (`SpriteRendererComponent.cs:456-462`).

| Entrée | Qui décide | Couleur | Profondeur |
|---|---|---|---|
| Opaque ou découpée : `BlendMode` = `Opaque`, sans drapeau | défaut de tous les sprites, tuiles et films | remplace | teste et écrit |
| Mélangée sans drapeau : `AlphaBlend`, `Additive`, `Subtractive` | `blend_mode` du composant ou l'appelant | mélange | teste **et écrit** |
| Translucide : `Translucent` | `translucent` de `StaticSpriteComponent`, sans clé de tri | mélange | teste sans écrire |
| Sans profondeur : `IgnoresDepth` | film (`VideoSpriteComponent`), voile d'écran, appel direct | selon le mode | ni test ni écriture |

- « Opaque » et « découpé » sont le même cas : le shader rejette tout texel d'alpha inférieur ou égal à 0,01, et un texel rejeté n'écrit pas la profondeur (`CasaEngine/Content/Shaders/SpriteBatch.fx`, `PS`).
- L'ADR-0151 donne au sprite la transformation complète de son composant : un sprite tourné ou loin a donc une vraie profondeur, comparable à celle d'un maillage.

**Les sprites savent déjà être dessinés en deux fois**

- `SpriteRendererComponent.EntryPass` (ADR-0333) sépare les entrées qui écrivent la profondeur des autres, sur une file triée et envoyée une seule fois (`SpriteRendererComponent.cs:23-33`, `:300-346`). Le mode `LayeredIntegerFit` s'en sert.
- Ce partage **ne convient pas tel quel** à une vue ordinaire. Un film ignore la profondeur et compte sur sa place dans le tri pour passer derrière un sprite dessiné après lui (`docs/engine/video.md`, § 9.3). Dessiner d'abord tout ce qui écrit la profondeur mettrait le film par-dessus ce sprite.

**Un cas déjà juste**

- Les blocs statiques d'une carte de tuiles sont dessinés pendant `World.Draw`, avant tous les moteurs (`SpriteRendererComponent.DrawStaticBatch`). Un maillage translucide placé devant eux est donc déjà visible. Le défaut touche les sprites de la file.

## What Changes

- Les sprites opaques et découpés sont dessinés **avant** la file translucide des maillages. Les sprites mélangés, translucides ou sans profondeur restent **après**, comme aujourd'hui, quand le tri les place après le dernier sprite opaque. Les autres cas (deux régressions connues, places d'un film) sont dans `design.md`, § 2.
- L'ordre des sprites entre eux ne change pas : la file triée est coupée en un point, jamais réordonnée.
- La file translucide passe de « après le dernier moteur de maillages » à « à la place des sprites, entre leurs deux parties ». L'ordre des autres moteurs ne change pas.
- Une vue sans maillage translucide donne la même image, avec les mêmes appels.
- Aucune clé, aucun format, aucune API publique, aucun réglage de compatibilité.

C'est une première étape : Unity et Godot trient en plus ensemble les sprites mélangés et les maillages translucides.

### Hors périmètre

- Trier ensemble les sprites mélangés et les maillages translucides (option B de `design.md`, question O1).
- Transmettre `translucent` aux sprites à clé de tri (`DepthSortable2DComponent`), où il n'a aucun effet aujourd'hui : un autre plan.
- Le tri commun avec les particules, les faisceaux et les traînées, et les particules qui écrivent la profondeur (`DepthWrite`) ou qui sont des maillages opaques : elles restent après tout le reste.
- Rendre `translucent` automatique quand `blend_mode` n'est pas `Opaque` : cela changerait l'image de fichiers existants.
- L'ordre d'un film en `LayeredIntegerFit` (« Suites » de `tasks.md`).

## Capabilities

### New Capabilities

- `scene-draw-order` : ordre de dessin entre les sprites et les maillages translucides d'une vue.

### Modified Capabilities

Aucune. `sprite-rendering` décrit l'ordre des sprites entre eux, qui ne change pas.

## Impact

- **Runtime** : `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs`, `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs`.
- **Éditeur** : aucun fichier. `OverlayViewPipeline` passe par `FlushRenderers` et reçoit l'ordre corrigé.
- **Tests** : une classe neuve dans `CasaEngine.Tests/Rendering/`, et `SpriteRendererComponentDrawOrderTests`.
- **Branche en cours** : `feat/effect-captures` arrive sur `main` avant ce changement et modifie `SpriteRendererComponent.cs` (détail dans `design.md`, § 6).
- **Images existantes** : aucun projet d'exemple ni aucune démo trouvés ne changent (relevé dans `design.md`, § 4). Un jeu change là où un maillage translucide recouvre un sprite opaque plus éloigné : c'est la correction.

## Documentation Impact

- **Engine** : `docs/engine/render-pipeline.md` (points 4 et 5 du cycle visible, limites), `docs/engine/pbr-rendering.md` (section Transparency), `docs/engine/sprites.md`, `docs/engine/static-sprite-component.md` (quand mettre `translucent`, sans effet avec une clé de tri), `docs/engine/video.md` (les places d'un film et les maillages translucides).
- **Editor** : aucun changement.
- **Architecture** : `docs/architecture/render-pipeline.md` (schéma d'une image, ordre des moteurs), `docs/architecture/sprites.md`.
- **Tutorials** : aucun changement.
- **ADR** : ADR-0570, `Proposed`, écrite avec ce plan ; elle complète l'ADR-0163, dont le statut est annoté quand elle est acceptée.
- **Screenshots** : une capture de la démo.
- **Examples** : une démo neuve (tâche 2.1), décrite dans `docs/engine/demos-and-samples.md`.
- **Documentation validation** : `docs/documentation-coverage.md` et `Tools/check_docs.py --strict`.
