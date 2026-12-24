# Proposal

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Why

Une cinématique sait jouer un clip sur un maillage à squelette, mais pas une animation sur un sprite animé. Elle sait teinter un sprite fixe, mais pas un sprite animé. Un personnage dessiné en 2D ne peut donc pas être mis en scène depuis les données.

Origine : dépôt dbz-legends-decomp, changement `add-battle-super-scenes`, décision 5, manque 1. Le besoin est formulé ici de façon générique : rien de propre à ce jeu ni à la PSX n'entre dans le moteur.

### Faits vérifiés (commit `b0c683740`)

- `PlayClip` cherche un `SkinnedMeshComponent` et échoue sans lui : `CutsceneActionCoroutineFactory.TryStartPlayClip`, vers `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:2159`.
- `TintSprite` exige un `StaticSpriteComponent` à la racine : `TryGetSpriteEntity`, `CutsceneActionCoroutineFactory.cs:2001`.
- `AnimatedSpriteComponent` sait déjà choisir une animation simple ou directionnelle par son nom (`CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:230`) et se placer à un temps donné (`:372`). Il n'a ni vitesse de lecture, ni choix de boucle par lecture, ni teinte progressive (`Color` est une simple propriété, `:73`).
- La boucle vient seulement de l'asset (`CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs`).
- La spec `cutscene-actions` annonce « exactement 32 types » ; le code en a 37 (`CutsceneActionTypes.cs`). L'écart existait avant ce changement.

### Équivalents modernes (pages lues le 2026-12-23)

- Unity Timeline, [Animation clip properties](https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/insp-clip-anim.html) : `Clip In` (départ dans la source), `Speed Multiplier` (strictement positif), `Loop` à trois valeurs (selon l'asset, oui, non).
- Godot, [AnimatedSprite2D](https://docs.godotengine.org/en/stable/classes/class_animatedsprite2d.html) : `play(name, custom_speed)`, et `animation_finished` n'est jamais émis par une animation en boucle. [Tween](https://docs.godotengine.org/en/stable/classes/class_tween.html) : l'exemple teinte un sprite par `modulate` en une durée.
- Unreal : aucune page officielle trouvée sur une piste de flipbook Paper2D dans Sequencer. Rien n'en est déduit.

## What Changes

- **Nouvelle action `PlaySpriteAnimation`** : joue une animation nommée, simple ou directionnelle, du sprite animé d'une entité. Champs : `entity`, `animation`, `wait`, `loop`, `speed`, `start_seconds`.
- **`TintSprite` vise aussi un sprite animé.** Son format ne change pas.
- **`AnimatedSpriteComponent`** gagne une lecture avec options (boucle, vitesse, départ) et une teinte progressive.
- **Validation, éditeur, aperçu, sample, documentation et ADR.**

Aucun fichier existant ne change de sens.

### Hors périmètre

- Le fondu entre deux animations de sprite et la lecture à l'envers.
- `ShowSprite`, `HideSprite` et `MoveSprite` sur un sprite animé : `SetVisible` et le changement `add-cutscene-transform-tracks` couvrent ces besoins.
- La lecture sur l'horloge avancée par le jeu (question 3).

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `cutscene-actions` : nouvelle action, cible de TintSprite élargie, et liste des types sans nombre figé.

## Impact

- **Runtime** : `CasaEngine/Framework/Cutscenes/` (données, types, fabrique, validation, rôles, sérialisation), `AnimatedSpriteComponent`, `Animation2dCompositionSampler`, `StaticSpriteComponent` (teinte partagée).
- **Éditeur** : `CasaEngine.EditorServices/Cutscenes/` et la timeline de `CasaEngine.Editor`.
- **Tests** : `CasaEngine.Tests/Cutscenes/`, `CasaEngine.Tests/EditorServices/Cutscenes/`, tests des sprites animés.
- **Sample** : `Projects/OrientedSpriteSample`.
- **Conflit prévu** : `add-sprite-scale-rotation-tween`, ouvert et non implémenté, modifie les exigences « Jeu d'actions reconnues » et « Actions de sprite ». Le second changement archivé devra reprendre le texte du premier.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/engine/cutscenes.md`, `docs/engine/animation2d.md`, `docs/engine/directional-animations.md`, `docs/engine/README.md` (nombre d'actions).
- **Editor** : `docs/editor/cutscene-editor.md`.
- **Architecture** : `docs/architecture/cutscenes.md`.
- **Tutorials** : aucun.
- **ADR** : ADR-0477 (numéro provisoire réservé par le coordinateur), statut `Proposed`.
- **Screenshots** : aucune.
- **Examples** : `Projects/OrientedSpriteSample` et son README.
- **Documentation validation** : contrôle ciblé des liens et des index ; ligne S22 de `docs/documentation-coverage.md`.

## Questions pour le coordinateur

1. **Nouvelle action, ou `PlayClip` étendu ?** Recommandation : nouvelle action. `PlayClip` porte `fade_seconds`, `hold` et `start_seconds_add`, sans sens pour un sprite, et son `loop` ne sait pas dire « selon l'asset ».
2. **Image de départ : en secondes ou en numéro d'image ?** Recommandation : `start_seconds`. Les clés d'un `.anim2d` sont en secondes, et un numéro d'image n'a pas de sens unique pour un sprite à plusieurs parties.
3. **Horloge avancée par le jeu : refuser ou gérer ?** Recommandation : refuser, avec un message, comme `MoveSprite` et `TintSprite`. L'ajouter plus tard ne casse aucun fichier.
