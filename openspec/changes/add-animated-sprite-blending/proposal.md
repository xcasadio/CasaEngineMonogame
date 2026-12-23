# Proposal

**Statut : plan approuvé le 2026-12-23 par le coordinateur, sous le mandat de l'auteur, avec les deux recommandations.**

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Why

`AnimatedSpriteComponent` dessine toutes ses parties en opaque. Une flamme, une lueur ou une image rémanente animée ne peut donc ni se fondre dans le décor, ni s'y ajouter. `StaticSpriteComponent` a déjà ces réglages. Le besoin est générique : tout jeu avec des effets en images animées le rencontre.

### Faits vérifiés (commit `97bcd3295`)

- `StaticSpriteComponent` porte `BlendMode` (`Opaque`, `AlphaBlend`, `Additive`, `Subtractive`) et `Translucent` (`CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:67` et `:79`). Clés `blend_mode` et `translucent`, facultatives, écrites seulement si elles diffèrent du défaut (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`).
- `Translucent` place le sprite après les sprites opaques, le plus lointain d'abord ; il teste la profondeur sans l'écrire. Il est sans effet sur un sprite trié par une clé (ADR-0170).
- `AnimatedSpriteComponent` envoie chaque partie par l'une de huit méthodes de dessin (rectangle ou quatre coins, `Planar` ou orienté, avec ou sans clé de tri). Aucune ne reçoit de mélange.
- `SpriteRendererComponent` sait déjà modifier après coup les entrées envoyées depuis un repère (`QueuedCount`, `BringNearer`), et chaque entrée porte déjà `BlendMode` et `Translucent`.

### Ce que font les autres moteurs (documentations officielles lues le 2026-12-23)

- **Unity** : le mélange vient du matériau du [Sprite Renderer](https://docs.unity.com/en-us/engine/current/manual/unity2d/sprite/sprite-renderer-reference) (propriété Material), le même composant pour une image fixe ou animée.
- **Unreal** : le composant de flipbook de Paper2D accepte des [matériaux de remplacement](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/PaperFlipbookComponent) (`override_materials`) ; un matériau a un [mode Translucent ou Additive](https://dev.epicgames.com/documentation/en-us/unreal-engine/material-blend-modes-in-unreal-engine), le second étant conseillé pour le feu, la vapeur et les hologrammes.
- **Godot** : [SpriteBase3D](https://docs.godotengine.org/en/stable/classes/class_spritebase3d.html), base des sprites fixes et animés, règle la transparence ; l'additif passe par le `blend_mode` du [matériau](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html) (`BLEND_MODE_MIX`, `BLEND_MODE_ADD`, `BLEND_MODE_SUB`).

Dans les trois, le sprite animé a les mêmes choix de mélange que le sprite fixe.

## What Changes

- `AnimatedSpriteComponent` reçoit `BlendMode` et `Translucent`, avec les mêmes noms, clés, défauts, refus de valeurs et règles de tri que `StaticSpriteComponent`.
- Les réglages valent pour toutes les parties et tous les modes d'orientation, sprites directionnels et parties à quatre coins compris.
- Avec les valeurs par défaut, le rendu et les fichiers ne changent pas.
- Tests, sample, documentation, ADR.

### Hors périmètre

- Un mélange par partie ou par image de l'animation.
- `ColorScale`, `DrawOrder` et les autres réglages propres au sprite statique.
- Un changement du tri des sprites statiques ou des sprites triés par une clé.

## Capabilities

### New Capabilities

- `animated-sprite-blending` : mélange d'un sprite animé avec ce qui est derrière lui.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `AnimatedSpriteComponent`, `SpriteRendererComponent` (une méthode interne), lecture partagée avec `StaticSpriteComponent`.
- **Éditeur** : `EditorEntityJsonSerializer`. L'inspecteur générique montre déjà les énumérations et les booléens.
- **Dépendance** : `add-sprite-depth-offset`, sur la même branche.
- Aucun shader modifié, aucune dépendance externe.

## Documentation Impact

- **Engine** : `docs/engine/animation2d.md` (clés du composant), `docs/engine/static-sprite-component.md` (renvoi), `docs/engine/oriented-sprites.md`.
- **Editor** : aucun document ; réglages de l'inspecteur générique.
- **Architecture** : `docs/architecture/sprites.md`, une phrase.
- **Tutorials**, **Screenshots** : aucun.
- **ADR** : un ADR, numéro libre au moment de l'écriture, statut `Proposed`.
- **Examples** : `Projects/OrientedSpriteSample`.
- **Documentation validation** : contrôle ciblé des liens ; ligne S15 de `docs/documentation-coverage.md`.

## Questions

**Réponse du 2026-12-23 : les deux recommandations sont retenues.** `BlendMode` remplace la semi-transparence par texel dès qu'il n'est pas `Opaque`. `BlendMode` et `Translucent` restent indépendants, et la documentation donne le couple `Additive` + `Translucent` pour les effets.

1. **Les parties qui ont une semi-transparence par texel (`PsxSemiTransparency`)** : que devient-elle quand `BlendMode` n'est pas `Opaque` ? Recommandation : `BlendMode` s'applique au sprite entier et remplace la semi-transparence par texel, comme la documentation du sprite statique le dit déjà. Avec `Opaque`, rien ne change.
2. **`Additive` sans `Translucent`** écrit la profondeur, et peut donc cacher un effet dessiné derrière lui. Recommandation : garder les deux réglages indépendants, comme sur le sprite statique, et documenter le couple `Additive` + `Translucent` pour les effets.
