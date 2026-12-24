# Proposal

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Why

Une cinématique sait déplacer une entité d'un point à un autre, mais pas lui faire suivre une longue suite de poses. Une chorégraphie demanderait des milliers d'actions, sans échelle animée et avec un cumul d'écarts entre elles.

Origine : dépôt dbz-legends-decomp, changement `add-battle-super-scenes`, décision 5, manque 2. Le besoin est formulé ici de façon générique : rien de propre à ce jeu ni à la PSX n'entre dans le moteur. Ses scènes comptent jusqu'à plusieurs milliers de commandes, et toutes leurs positions sont données par rapport au décor.

### Faits vérifiés (commit `b0c683740`)

- `MoveBy`, `MoveRelative`, `FaceEntity` et `RestoreTransform` vont chacune vers une seule cible. Aucune action ne porte de clés pour une entité, et aucune n'anime l'échelle (`CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`).
- Le moteur a déjà une piste de clés pour les caméras : `CameraTrackAsset` (`CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs`), immuable, lue par recherche dichotomique, avec des erreurs qui nomment l'asset, la clé et le champ. Ses temps sont en images et son interpolation est globale : elle ne convient pas telle quelle.
- `EffectTrack` a des clés en secondes, mais il appartient à un effet et n'a pas de rotation par quaternion (`CasaEngine/Framework/Effects/EffectTrack.cs`).
- `GetTransformDriverReason` refuse déjà une entité dont la pose appartient à la physique ou au contrôleur de personnage (`CutsceneActionCoroutineFactory.cs`).

### Équivalents modernes (pages lues le 2026-12-23)

- Unreal Sequencer, [Transform and Property Tracks](https://dev.epicgames.com/documentation/unreal-engine/cinematic-transform-and-property-tracks-in-unreal-engine) : un canal retiré n'est plus évalué ; interpolation par quaternion entre les clés. [Animation Keyframes](https://dev.epicgames.com/documentation/en-us/unreal-engine/creating-animation-keyframes-in-unreal-engine) : interpolation linéaire ou constante, choisie par clé.
- Unity, [Editing curves](https://docs.unity.com/en-us/engine/current/manual/animation-section/animation-mecanim/animation-clips/animation-editor-guide/editing-curves) : avec une tangente constante, la clé de gauche donne la valeur du segment.
- Godot, [Animation](https://docs.godotengine.org/en/stable/classes/class_animation.html) : pistes 3D de position, de rotation (quaternion) et d'échelle ; l'interpolation y est choisie par piste.
- La page d'Unreal sur la piste d'attache (`Attach`) s'est chargée vide : elle n'est pas citée comme source.

## What Changes

- **Nouvel asset `.transformtrack`** : jusqu'à trois canaux (position, rotation, échelle), clés en secondes, interpolation linéaire ou saut par clé.
- **Nouvelle action `PlayTransformTrack`** : `entity`, `track`, `relative_to` facultatif, `wait`.
- **Validation, éditeur, aperçu, sample, documentation et ADR.**

### Hors périmètre

- Un éditeur de clés pour `.transformtrack` : il n'en existe pas non plus pour `.cameratrack`.
- Les courbes à tangentes, la boucle, la vitesse et le départ décalé : ajouts possibles sans casser le format.
- Le mélange de deux pistes sur une même entité.
- Le chargement anticipé des assets d'une cinématique.

## Capabilities

### New Capabilities

- `transform-tracks` : format, chargement et échantillonnage de l'asset `.transformtrack`.

### Modified Capabilities

- `cutscene-actions` : nouvelle action ; l'exigence « Aucune action n'anime l'échelle ni la rotation d'un sprite » devient fausse et est retirée.

## Impact

- **Runtime** : l'asset et son chargeur (`Constants.cs`, `AssetLoaderRegistry.cs`), `CasaEngine/Framework/Cutscenes/` dont `CutsceneDirector`.
- **Éditeur** : `CasaEngine.EditorServices/Cutscenes/`, timeline, choix de l'asset, `AssetPreviewClassifier` si le type y est requis.
- **Tests** : `CasaEngine.Tests/Scene/`, `CasaEngine.Tests/Cutscenes/`, `CasaEngine.Tests/EditorServices/Cutscenes/`.
- **Conflit prévu** : `add-sprite-scale-rotation-tween` retire la même exigence.
- **Dépend de** `add-cutscene-sprite-animations`, qui passe d'abord (consigne) et rend libre la liste des types.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : nouvelle page `docs/engine/transform-tracks.md`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/engine/cutscenes.md`, `docs/engine/README.md`.
- **Editor** : `docs/editor/cutscene-editor.md`.
- **Architecture** : `docs/architecture/cutscenes.md` (moment où les pistes posent les entités).
- **Tutorials** : aucun.
- **ADR** : ADR-0424 (numéro provisoire réservé par le coordinateur), statut `Proposed`.
- **Screenshots** : aucune.
- **Examples** : `Projects/OrientedSpriteSample` et son README.
- **Documentation validation** : contrôle ciblé des liens et des index ; ligne S22 de `docs/documentation-coverage.md`.

## Questions pour le coordinateur

1. **Clés dans un asset séparé, ou dans le `.cutscene` ?** Recommandation : asset séparé. Des milliers de clés rendraient la cinématique illisible dans l'éditeur, et la piste se partage.
2. **`relative_to` : pose de référence lue à chaque mise à jour, ou figée au départ ?** Recommandation : à chaque mise à jour. L'entité suit alors une référence qui bouge, comme un enfant suit son parent.
3. **L'échelle de la référence s'applique-t-elle ?** Recommandation : non, seulement sa position et sa rotation. Les distances de la piste restent en unités du monde. Une référence à l'échelle 1 donne le même résultat dans les deux cas.
