# Proposal

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Why

Une cinématique lance un son puis le perd : elle ne peut ni baisser son volume, ni l'arrêter. Un son en boucle lancé par une cinématique continue donc jusqu'à la fin du monde.

Origine : dépôt dbz-legends-decomp, changement `add-battle-super-scenes`, décision 5, manque 4. Le besoin est formulé ici de façon générique : rien de propre à ce jeu ni à la PSX n'entre dans le moteur.

### Faits vérifiés (commit `b0c683740`)

- `PlaySound` jette la référence de la voix qu'il lance ; la version placée dans le monde ne la garde que pour suivre sa source (`CutsceneActionCoroutineFactory.cs:1361` et `:1384`).
- Le service audio sait déjà changer le volume d'une voix en un temps donné et l'arrêter en fondu : `FadeVoice` et `StopWithFade` (`CasaEngine/Framework/Audio/AudioService.cs:1385` et `:1530`).
- `FadeMusic` et `StopMusic` n'agissent que sur la musique.
- `lifetime` vaut `World` ou `Game` (`CasaEngine/Framework/Cutscenes/CutsceneAudioLifetime.cs`) : aucun choix n'arrête un son avec la cinématique.

### Équivalents modernes (pages lues le 2026-12-23)

- Unreal, [Adjust Volume](https://dev.epicgames.com/documentation/unreal-engine/BlueprintAPI/Audio/Components/Audio/AdjustVolume) : durée et volume visé, sans arrêt. [Fade Out](https://dev.epicgames.com/documentation/unreal-engine/BlueprintAPI/Audio/Components/Audio/FadeOut) : arrêt différé avec une courbe de volume.
- Unity Timeline, [Audio clip properties](https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/insp-clip-audio.html) : durées de fondu d'entrée et de sortie, volume de 0 à 1.
- Godot, [AudioStreamPlayer](https://docs.godotengine.org/en/stable/classes/class_audiostreamplayer.html) : `volume_linear` et `stop()` ; [Tween](https://docs.godotengine.org/en/stable/classes/class_tween.html) anime une propriété en une durée.

## What Changes

- **`PlaySound` gagne un champ facultatif `name`** : le nom du son dans cette lecture de la cinématique.
- **Nouvelle action `FadeSound`** : `name`, `target_volume`, `duration_seconds`.
- **Nouvelle action `StopSound`** : `name`, `fade_out_seconds`.
- **`lifetime` gagne la valeur `Cutscene`** : le son s'arrête avec la cinématique (question 1).
- **Validation, éditeur, aperçu, sample, documentation et ADR.**

Un fichier existant garde son sens.

### Hors périmètre

- Changer la hauteur, le panoramique ou le bus d'un son en cours.
- Des courbes de fondu autres que linéaires.
- Agir sur un son lancé par une autre cinématique ou par le jeu.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `cutscene-actions` : sons nommés, deux nouvelles actions, nouvelle valeur de `lifetime`.

## Impact

- **Runtime** : `CasaEngine/Framework/Cutscenes/`. Le service audio ne change pas.
- **Éditeur** : `CasaEngine.EditorServices/Cutscenes/` et timeline.
- **Tests** : `CasaEngine.Tests/Audio/CutsceneAudioActionsTests.cs`, `CasaEngine.Tests/Cutscenes/`, `CasaEngine.Tests/EditorServices/Cutscenes/`.
- **Sample** : `Projects/CutsceneAudioLifetimeSample`.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/engine/cutscenes.md`, `docs/engine/audio-system.md` (renvoi), `docs/engine/README.md`.
- **Editor** : `docs/editor/cutscene-editor.md`.
- **Architecture** : `docs/architecture/cutscenes.md`.
- **Tutorials** : aucun.
- **ADR** : ADR-0479 (numéro provisoire réservé par le coordinateur), statut `Proposed`.
- **Screenshots** : aucune.
- **Examples** : `Projects/CutsceneAudioLifetimeSample` et son README.
- **Documentation validation** : contrôle ciblé des liens et des index ; ligne S22 de `docs/documentation-coverage.md`.

## Questions pour le coordinateur

1. **Ajouter `lifetime: "Cutscene"` ?** Recommandation : oui. Si le joueur passe la scène, l'action `StopSound` n'est jamais atteinte : un son en boucle continuerait alors jusqu'à la fin du monde. Le défaut reste `World`.
2. **`FadeSound` attend-il la fin du fondu ?** Recommandation : oui, comme `FadeMusic` ; dans un `Parallel`, il ne bloque pas le reste. `StopSound` n'attend pas, comme `StopMusic`.

## Après la fusion de `main` (2026-12-24)

`main` avait ajouté en parallèle les sons nommés et `StopSound` (changement `add-held-cutscene-sounds`, ADR-0419). Un seul système reste, celui de `main` : un son nommé finit avec sa lecture quelle que soit sa durée de vie, les sons de même nom sont arrêtés ou fondus ensemble, un arrêt dure au moins 10 ms. Ce changement n'apporte plus que `FadeSound` et `"lifetime": "Cutscene"` pour un son sans nom (ADR-0479) ; le delta de spécification est réduit à cela. La proposition et la conception ci-dessus décrivent l'état d'avant la fusion.
