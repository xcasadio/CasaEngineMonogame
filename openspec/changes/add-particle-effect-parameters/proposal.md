# Proposal

## Why

Un jeu ne peut pas dire à un effet de particules « plus dense », « plus rouge » ou « plus loin ». Il n'a que la vitesse, l'échelle d'émission et la teinte de tout le composant. Pour une variante, il faut copier le `.particle`.

Équivalent moderne, lu dans la documentation officielle de Niagara : des paramètres utilisateur (« User Parameters »), nommés et typés, que les modules lisent et que le jeu, le niveau ou Sequencer modifient ([Overview of Niagara Effects](https://dev.epicgames.com/documentation/en-us/unreal-engine/overview-of-niagara-effects-for-unreal-engine)).

## What Changes

- **Un effet déclare ses paramètres** : nom, type (`number`, `vector`, `color`), valeur par défaut.
- **Un réglage d'un module peut être lié à un paramètre**, qui le multiplie ou le remplace.
- **La valeur vient** du code du jeu, de l'Inspector d'une entité, d'un effet `.vfx` ou d'une cutscene.
- **Format** : clés facultatives dans `.particle`, `.vfx`, le composant d'entité et une action de cutscene.
- **Éditeur** : liste des paramètres, choix du lien, valeurs d'essai dans l'aperçu, annulation, commande à distance.

Un effet sans paramètre garde ses particules au bit près.

### Faits vérifiés (code de `32b6742fe`)

- Un `.vfx` déclare des paramètres, qui sont des nombres ; une piste peut en porter un qui la multiplie, bouton « Multiply by parameter » (`VisualEffectAsset.cs:68`, `:95`, `VisualEffectRuntime.cs:241-250`, `EffectTrackRows.cs:146`).
- Les paramètres d'une cutscene et de `PlayEffect` sont des nombres, copiés au départ (`VisualEffectRuntime.cs:184`, `:198`).
- Un élément `particles` ne transmet qu'un paramètre : `camera_offset_parameter`, qui remplace le décalage vers la caméra (`VisualEffectElements.cs:734`, `VisualEffectRuntime.cs:692`).
- Un nom de paramètre est fait de lettres ASCII, chiffres, `-` et `_` (`CutscenePlayParameters.cs:17`).
- `ParticleSystemComponent` partage l'asset entre entités et construit son propre calcul ; l'asset ne doit donc pas porter la valeur d'une entité (`ParticleSystemComponent.cs`).
- Aucune action de cutscene ne règle un système de particules posé dans le monde (`CasaEngine/Framework/Cutscenes/*ActionData.cs`).

### Hypothèses

- Lire un paramètre une fois par pas et par émetteur ne se voit pas dans la mesure. Preuve : tâche 1.2.

### Hors périmètre (suites possibles)

- Types texture, modèle et booléen ; paramètres calculés ; formules entre paramètres.
- Paramètres de vecteur ou de couleur dans un `.vfx` ou une cutscene : leurs paramètres restent des nombres.
- Une piste de `.vfx` qui anime un paramètre de particules.

## Capabilities

### New Capabilities

- `particle-effect-parameters` : déclarer, lier et régler les paramètres d'un effet de particules.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** (`CasaEngine`) : `Framework/Particles/`, `ParticleSystemComponent.cs`, `Framework/Effects/` (élément `particles`), `Framework/Cutscenes/` (une action).
- **Éditeur** : `ParticleEffectAssetJsonWriter.cs`, `VisualEffectAssetJsonWriter.cs`, `EditorEntityJsonSerializer.cs` ; les Inspectors de particules, d'effet, d'entité et de cutscene ; `EditorRemoteParticleCommands.cs`.
- **Dépend de** `add-particle-module-stack`, tâches 1.6 à 2.2.

## Documentation Impact

- **Engine** : `particles.md`, `particle-system-features.md`, `visual-effects.md`, `cutscenes.md`.
- **Editor** : `particles-editor.md`, `cutscene-editor.md`, `editor-remote-control.md`.
- **Architecture** : `docs/architecture/particles.md`.
- **Tutorials** : une étape dans `docs/tutorials/particles.md`.
- **ADR** : [ADR-0657](../../../docs/decisions/0657-a-particle-effect-declares-typed-parameters.md), `Proposed`.
- **Screenshots** : les paramètres dans l'Inspector de l'effet et dans celui d'une entité.
- **Examples** : un état de `ParticleModulesDemo` et son `.particle`.
- **Documentation validation** : ligne S19 de `docs/documentation-coverage.md`, `python -I Tools/check_docs.py --strict`, relecture indépendante.
