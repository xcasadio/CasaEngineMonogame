# Éditeur d'animations 2D pour CasaEngine : notes de conception

> **Status:** Design only
> **Verified against:** `400d3b82`
> **Summary:** Conceptual Animation2D model and editor ideas that the code does not contain: sprite library, clips, interpolation modes, parameterised events, source metadata, a versioned open JSON format, a runtime player, a validation panel and later versions.
> **Code:** none; the real format and editor are in `CasaEngine/Framework/Assets/Animations/` and `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`

L'état réel est décrit dans [animation2d_editor_casaengine.md](animation2d_editor_casaengine.md). Les noms de types ci-dessous (`Animation2DAsset`, `AnimationClip2D`, `AnimationPlayer2D`, etc.) sont des repères de conception : aucun n'existe dans le dépôt (`rg` sur ces noms dans `*.cs` ne trouve rien). Le contrat réel est `Animation2dData` et le format `.anim2d` existant, qui reste la contrainte verrouillée (ADR-0015).

## Inspirations

- Godot AnimationPlayer : pistes qui animent des propriétés ; à reprendre : timeline claire, preview directe, scrubbing.
- Spine : slots, attachments, draw order.
- Unity Animation Window : timeline, keyframes, preview ; à reprendre : lecture temporelle, sélection visuelle sur la timeline, inspector synchronisé avec la sélection.
- Tiled : formats ouverts, JSON lisibles, propriétés personnalisées.
- PaperZD / Unreal Animation Blueprint : notifies typés et, plus tard, graphes d'animation, state machine, transitions gameplay.

## Modèle conceptuel de l'asset

```text
Animation2DAsset
 ├── SpriteLibrary          (attachments : id, nom, chemin de texture, rectangle source, pivot, offset par défaut, propriétés, métadonnées source)
 ├── SpriteComposition      (SpritePart : id, nom, attachment, position, draw order, visibilité, flip par défaut)
 ├── AnimationClips         (AnimationClip2D : nom, FrameRate, FrameCount, Loop, pistes, événements, propriétés)
 ├── Events / Notifies
 ├── Metadata
 └── ImportSourceData
```

Le modèle devait séparer les images disponibles, les parties visibles, les animations, les keyframes, les données source optionnelles et les données génériques utilisables par CasaEngine. Un `Animation2DAsset` regroupait toutes les animations d'une entité ; `AnimationClip2D` une animation (`Idle_Down`, `Walk_Down`, `Attack_Left`, `Hurt`, ...), avec `FrameRate` et `FrameCount` (le code réel est en secondes, sans clips multiples dans un même asset : un `.anim2d` est une animation).

Types de pistes cités à long terme : attachment, position, visibilité, draw order, flip, palette (CLUT si nécessaire), événements. Le code a les pistes `Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY`, `Rotation`, `Corners` (`Animation2dTrackProperty`) ; il n'a pas de piste de palette ni de piste d'événements séparée (les événements sont dans `Events`).

Les attachments pouvaient conserver, selon la source d'import : `originalSpriteId`, `originalTileIndex`, `originalClut`, `originalTPage`, `originalVramX`, `originalVramY`, `originalWidth`, `originalHeight`.

## Keyframes, interpolation et draw order

- Une keyframe générique `Keyframe2D { TimeSeconds, Value (object), Interpolation, CustomProperties }` ; le code a des keyframes typées par propriété (`Animation2dGuidKeyframeData`, `Animation2dVector2KeyframeData`, `Animation2dBoolKeyframeData`, `Animation2dIntKeyframeData`, `Animation2dFloatKeyframeData`, `Animation2dCornersKeyframeData`).
- Modes d'interpolation envisagés : `Step`, `Linear` (position, scale, rotation), `Cubic` (animations modernes). Le code n'a que `Animation2dInterpolationMode.Step`. Première version des pistes de propriétés : `Step` uniquement ; il ne fallait pas interpoler automatiquement les positions ou les sprites tant que le système reste centré sur des changements discrets.
- Draw order animable par liste ordonnée : `DrawOrderKeyframe { TimeSeconds, List<string> OrderedPartIds }` (une arme qui passe devant ou derrière le corps, un effet qui change de profondeur, une entité qui se retourne). Le code anime un entier par partie (`DrawOrderKeyframes`).
- Pour une première itération, un simple `drawOrder` par partie suffisait.

## Événements paramétrés

`AnimationEvent2D { TimeSeconds, EventType, EventName, Parameters }` pour déclencher à un temps précis : `PlaySound("step")`, `EnableHitbox("sword")`, `SpawnEffect("slash")`, `DisableHitbox("sword")` ; usages envisagés : sons, effets visuels, hitboxes, flags gameplay, appels de scripts, moments de collision. Le code a `AnimationEventAsset(timeSeconds, eventName, spriteAssetId, targetPartId)` sans type séparé ni dictionnaire de paramètres.

## Données source optionnelles

Une source d'import peut garder des informations brutes pour le round-trip ou le diagnostic, dans un bloc optionnel séparé du contrat runtime : identifiants de source, chemin ou nom du fichier source, propriétés brutes non mappées, valeurs utiles au debug.

```csharp
public sealed class SourceAnimationMetadata
{
    public string SourceId { get; set; }
    public string SourceFile { get; set; }
    public Dictionary<string, string> RawProperties { get; set; }
}
```

Le format réel n'a pas de tel bloc.

## Format JSON ouvert envisagé

Philosophie inspirée de Tiled : lisible, stable, versionné, extensible, compatible avec des outils externes, sans donnée cachée réservée à l'éditeur. L'exemple de la conception avait des clés `formatVersion`, `spriteLibrary.attachments`, `composition.parts`, `clips[].tracks[].keyframes` avec `frame` entier, `targetPartId`, `propertyName`, `valueType`. Le format réel est différent : voir la section « Format `.anim2d` » du document principal (clés en `snake_case`, temps en `time_seconds`, pas de `formatVersion`).

## Runtime envisagé

```csharp
public sealed class AnimationPlayer2D { /* Asset, CurrentClip, CurrentFrame, CurrentTime, IsPlaying, Play(clip), Stop(), Update(dt), ApplyFrame(frame) */ }
public sealed class SpriteCompositionRenderer { public void Draw(SpriteCompositionInstance instance); }
public sealed class SpriteCompositionInstance { /* Asset, Parts */ }
public sealed class SpritePartInstance { /* PartId, CurrentAttachmentId, Position, DrawOrder, Visible, FlipX, FlipY */ }
```

Le renderer devait respecter attachment courant, position, visibilité, draw order, flips, palette éventuelle, couleur et opacité. Dans le code, l'équivalent est `Animation2dCompositionSampler` et `Animation2dPartRuntimeState` (côté données) joués par `AnimatedSpriteComponent` ; `Animation2dPartRuntimeState` ne porte ni palette, ni couleur, ni opacité.

## Panneau de validation

Contrôles envisagés, affichés dans un panneau d'avertissements : animation vide, événement avec temps négatif, événement non trié, type d'événement inconnu, `changeSprite` sans sprite cible, référence de sprite introuvable. Exemple d'affichage :

```text
Warnings
 ├── Time 0.000s: changeSprite has no sprite target
 ├── Time 0.233s: sprite reference was not found
 ├── Time 0.400s: unknown event type
 └── Timeline: events are not sorted by time
```

Le code a une méthode `BuildValidationMessages` dans `Animation2dAssetInspectorPanel` (animation sans partie, sans piste, événements non triés, piste ou événement ciblant une partie absente) qui n'est appelée par aucun code : aucun panneau de validation n'est affiché. Les contrôles sur le temps négatif, le type inconnu et la référence de sprite introuvable n'y sont pas. La seule alerte de sprite non résolu est un message d'état de la preview.

## Versions suivantes envisagées

- V2 : composition de plusieurs sprites, parties et slots, pistes de propriétés, visibilité, draw order animé, authoring de la timeline, édition des événements dans l'inspector, validation plus détaillée. (Une grande partie de ceci est déjà dans le code : parties, pistes, visibilité, draw order, authoring de la timeline, édition dans l'inspector.)
- V3 : `AnimationGraph2D`, state machine, blend entre animations, conditions de transition, paramètres, preview gameplay, intégration `CharacterController`, intégration dialogue et cutscene, animation d'UI MGUI, effets 2D modernes. Aucun graphe ni state machine d'animation 2D n'existe dans `CasaEngine/Framework/Assets/Animations/`.
