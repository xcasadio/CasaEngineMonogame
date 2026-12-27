# Design

## Context

Faits lus dans le code, au commit `4c8815398` de `main` :

- `Repeat` rejoue ses enfants et fait échouer la lecture si un tour sans fin passe sans qu'une image s'écoule (`CutsceneActionCoroutineFactory.cs:1127-1196`). `Parallel` lance une coroutine par branche et attend la plus longue (`:1198-1222`).
- `Stop`, l'échec et `ExitOnInput` arrêtent la lecture par son jeton (`CutsceneDirector.IsPlayAborted`). Il n'y a ni action `Skip`, ni saut dans le temps au runtime.
- L'éditeur déplace la tête de lecture en rejouant depuis le début, dans un monde et avec un directeur neufs (ADR-0138, `CutscenePreviewSession.Launch`).
- La frise est une projection pure de l'arbre : premier tour de chaque `Repeat`, puis « ×n more » (`CutsceneTimelineProjection.PlaceRepeat`).
- Deux précédents de hasard : le maintien des flipbooks, tiré entre deux bornes avec une graine (ADR-0451), et `ScreenTransitionGeometry.Draw(seed, piece, draw)`, un tirage sans état (finaliseur de SplitMix64).

## Sources

| Moteur | Choix pondéré | Attente variable | Graine |
|---|---|---|---|
| Unity | Paquet Behavior, nœud [`Random`](https://docs.unity3d.com/Packages/com.unity.behavior@1.0/manual/node-types.html) : joue une branche au hasard. Animator : un script d'état tire un entier qui choisit la transition ([exemple officiel](https://docs.unity3d.com/ScriptReference/Animations.AnimatorController.FindStateMachineBehaviourContext.html)) | [`ParticleSystem.MinMaxCurve`](https://docs.unity3d.com/ScriptReference/ParticleSystem.MinMaxCurve.html) : valeur entre deux constantes. Visual Scripting : [`Wait For Seconds`](https://docs.unity3d.com/Packages/com.unity.visualscripting@1.7/manual/vs-time.html), durée en entrée | Timeline : [`particleRandomSeed`](https://docs.unity3d.com/Packages/com.unity.timeline@1.8/api/UnityEngine.Timeline.ControlPlayableAsset.html) garde la lecture déterministe. [`useAutoRandomSeed`](https://docs.unity3d.com/ScriptReference/ParticleSystem-useAutoRandomSeed.html) : graine neuve à chaque lecture |
| Unreal | [`MultiGate`, `Is Random`](https://dev.epicgames.com/documentation/en-us/unreal-engine/flow-control-in-unreal-engine) : sorties dans un ordre tiré, sans poids. Sequencer : la logique passe par une [piste d'événements](https://dev.epicgames.com/documentation/en-us/unreal-engine/fire-blueprint-events-during-cinematics-in-unreal-engine) vers un Blueprint | Non vérifié | [Random Streams](https://dev.epicgames.com/documentation/en-us/unreal-engine/random-streams-in-unreal-engine) : même graine, même suite ; [Niagara, `determinism`](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraSystem) : graine du système plus décalage par composant |
| Godot | [`AudioStreamRandomizer`](https://docs.godotengine.org/en/stable/classes/class_audiostreamrandomizer.html) : un poids par élément, 1 par défaut ; [`rand_weighted`](https://docs.godotengine.org/en/stable/classes/class_randomnumbergenerator.html) : un poids 0 n'est jamais tiré | [`AnimationNodeOneShot`](https://docs.godotengine.org/en/stable/classes/class_animationnodeoneshot.html) : `autorestart_random_delay`, délai tiré entre 0 et cette valeur, ajouté au délai fixe | `RandomNumberGenerator.seed` |

Aucun clip ni aucune piste à tirage pondéré n'a été trouvé dans la documentation de Timeline et de Sequencer ; la recherche n'était pas exhaustive. La forme retenue est celle de Godot pour les données, celle d'Unity et d'Unreal pour la graine.

## Décisions

**D1. Une action et un champ.** `RandomChoice` choisit, `random_extra_seconds` fait varier une durée. Une action `RandomWait` ferait une seconde façon d'attendre et contredirait ADR-0542.

```json
{ "type": "Repeat", "count": 0, "actions": [
  { "type": "SetVisible", "entity": "lamp", "visible": false },
  { "type": "At", "seconds": 0.05, "random_extra_seconds": 0.15, "actions": [
    { "type": "SetVisible", "entity": "lamp", "visible": true } ] },
  { "type": "RandomChoice", "actions": [
    { "type": "Wait", "seconds": 0.1, "weight": 3 },
    { "type": "Wait", "seconds": 1, "random_extra_seconds": 2 } ] } ] }
```

**D2. Le poids est porté par l'enfant** (`weight`, nombre fini supérieur ou égal à 0). Une liste de poids à côté de `actions` se décalerait à chaque ajout, déplacement ou annulation. Un poids 0 désactive la branche. Hors d'un `RandomChoice`, le poids n'est ni lu, ni montré, ni écrit. Le poids et son erreur de format vivent dans la classe de base `CutsceneActionData`, remplis par le chargeur du `RandomChoice`, qui seul connaît ses enfants ; `CutsceneLoadFidelity` le compare avec les enfants d'un `RandomChoice`. Une branche de plusieurs actions est une `Sequence` ; une `Sequence` vide est une branche qui ne fait rien, sans avertissement à cette place.

**D3. Un supplément plutôt qu'un maximum.** Les bornes sont `seconds` et `seconds + random_extra_seconds`. Déplacer un `At` ou étirer un `Wait` sur la frise change `seconds` et garde l'écart ; avec un `max_seconds`, le même geste pourrait passer le maximum et rendre le fichier invalide. Le tirage est uniforme et exclut 0 : une durée variable dure toujours au moins une mise à jour.

**D4. Un tirage sans état partagé.** Valeur = f(graine de la lecture, rang de l'action parmi les actions à hasard dans l'ordre de l'arbre, numéro de son passage). Deux branches simultanées ne se prennent pas leurs tirages : le résultat ne dépend ni de la cadence, ni de l'ordre des coroutines. Une action sans hasard ajoutée ne décale rien ; une action à hasard décale les suivantes. La fonction de `ScreenTransitionGeometry.Draw` passe dans `CasaEngine/Core/Randomization/`, avec les mêmes valeurs, et sert aux deux. `RibbonGeometry` et `CameraShakeLaw` ont la même finalisation avec d'autres entrées : ils ne changent pas. Une lecture arrêtée ou remplacée ne tire plus et ne compte plus : `Play` appelé depuis `ActionStarted` ne prend aucun tirage à la nouvelle lecture. Aucune allocation par tirage ; les compteurs sont créés au départ d'une lecture qui a du hasard.

**D5. La graine appartient à la lecture.** `CutsceneDirector.RandomSeed` (`int?`, null par défaut) vaut pour les lectures suivantes : null tire une graine neuve à chaque `Play`, une valeur donne toujours les mêmes tirages. `CutsceneDirector.PlayRandomSeed` rend la graine de la lecture en cours ou de la dernière, à noter pour un rejeu. Chaque directeur a la sienne : une cutscene ne change jamais les tirages d'une autre. Deux directeurs qui reçoivent la même graine tirent les mêmes valeurs. Pas de graine dans le fichier : une seule façon de la donner. Limite, écrite dans la doc de `PlayRandomSeed` : les graines des effets lancés par `PlayEffect` n'en dépendent pas. Le lien se fera après la fusion de `feat/visual-effect-beam`.

**D6. Exécution.** `RandomChoice` tire quand il démarre et joue la branche comme une `Sequence` d'une action : mêmes règles d'arrêt, d'échec et d'attente dans un `Parallel`. Un `ExitOnInput` armé dans une branche reste armé, comme ailleurs. Une branche non tirée ne démarre pas et n'émet aucune notification. Rôles, paramètres et horloge pilotée sont contrôlés dans **toutes** les branches au départ : un tirage ne révèle jamais une référence manquante. L'action marche sur les deux horloges.

**D7. Validation.** Erreurs : poids négatif ou non fini, somme des poids nulle, `random_extra_seconds` négatif ou non fini, et `Repeat` sans fin dont un tour peut être instantané par une branche de poids positif, car il échouerait au hasard en jeu. Ce dernier cas n'est signalé que si toutes les actions du tour sont **connues comme instantanées** :

- `Event`, `SetVisible`, `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `PlaySound`, `StopSound`, `PlayMusic`, `StopMusic`, `StartVideoSprite`, `StartCameraTrack`, `ExitOnInput` ;
- `Wait` sans durée ; `At` sans durée, `Sequence` et `Repeat` fini dont tous les enfants le sont ; `RandomChoice` dont un enfant de poids positif l'est ; `Parallel` vide.

Un `Parallel` non vide n'y est jamais : sur l'horloge du monde, il laisse passer une image et la boucle est valable. Sur une horloge pilotée, le contrôle reste celui de l'exécution. Un `RandomChoice` sans enfant donne l'avertissement des autres conteneurs et se termine aussitôt. Un son nommé relancé par un `Repeat` garde son avertissement si son `StopSound` n'est pas dans la même branche, hors de tout choix, ou dans toutes les branches.

**D8. Format : version 2 conservée**, comme pour les actions ajoutées depuis (`FollowPath`, `CameraShake`). `weight` et `random_extra_seconds` ne sont pas écrits à leur valeur par défaut. Un moteur plus ancien refuse `RandomChoice` (type inconnu), mais ignore `random_extra_seconds` en silence. Un ancien éditeur qui enregistre le fichier **efface** ce champ sans avertir ; un `Wait` à `seconds` 0, seul dans une boucle sans fin, y fait alors échouer la lecture.

**D9. L'aperçu tient une graine.** Elle vaut 0 à l'ouverture du document, et seul le bouton `Restart` la change (graine suivante). `Play`, la reprise après une pause ou depuis l'instant 0, le déplacement de la tête de lecture, le recul d'une image, `Stop` et la modification du document, même pendant la lecture, la gardent. `Restart` et la relance après une modification appelaient la même méthode : ils sont séparés. Les cutscenes compagnes reçoivent une graine dérivée de celle-ci et de leur rang.

**D10. La frise montre les tirages de cette graine.** Elle calcule les durées et la branche du premier passage avec la fonction de D4 ; sans monde d'aperçu, avec la graine 0. Ces tirages ne dépendent d'aucune mesure, mais les positions après une action mesurée (`MoveTo`, `WaitSignal`) restent estimées jusqu'à sa mesure, comme aujourd'hui.
`RandomChoice` est une plage de la rangée `Loops`, « Random: 2 of 3 (25 %) ». Les autres branches restent dessinées au même départ, estompées et sélectionnables. Elles ne comptent ni dans la durée, ni dans la boucle dessinée, ni dans le trajet des sprites, ni dans l'aimantation. Un `Wait` variable a la longueur tirée, et son info-bulle donne les deux bornes.
Dans une boucle sans fin qui contient du hasard, les tours diffèrent : la tête de lecture s'arrête à la fin du tour dessiné au lieu de se replier, et la ligne d'état dit que la lecture continue. Des boucles sans fin côte à côte n'ont pas de tour commun : la tête s'arrête à la fin du dessin entier. Après un `Repeat` fini, la durée totale suppose tous les tours égaux au premier : limite écrite dans le guide.

**D11. Édition.** L'Inspector d'un enfant direct de `RandomChoice` montre `Weight` et la part en pourcentage ; celui de `Wait` et `At`, `Random Extra Seconds`. Envelopper une branche transmet son poids au conteneur. Dégrouper une branche de plusieurs actions est refusé : elles deviendraient des branches. Déplacer une barre ou étirer un `Wait` change `seconds` du même écart, sans descendre sous 0. Une branche ne se déplace pas dans le temps : l'auteur l'enveloppe dans un `At`. Chaque geste est une entrée d'annulation.

## Écarté

- Un champ `random` sur `Repeat` : il mêlerait le nombre de tours et le choix.
- Un générateur unique par directeur : l'ordre des tirages dépendrait de la cadence dès que deux boucles tournent ensemble.
- Frise à la durée minimale ou moyenne : la tête de lecture ne correspondrait plus aux barres.
- Durée mesurée après lecture, comme `MoveTo` : la graine permet de la connaître avant.

## Risques

- Les barres ne valent que pour le premier tour d'une boucle.
- Modifier l'arbre peut changer les tirages suivants (D4).
- Dans une boucle dont les tours diffèrent, le calcul du trajet d'un sprite (ADR-0311) suppose des tours égaux : estimation, écrite dans le guide.
- `feat/effect-captures` et `feat/visual-effect-beam` touchent aussi les dossiers des cutscenes : conflits probables dans les documents seulement (index des ADR, couverture).

## Points ouverts

Aucun. Les choix D1, D2, D3, D5 et D10 sont acceptés le 2026-12-26.

## Documentation Impact

`docs/engine/cutscenes.md`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/architecture/cutscenes.md`, `docs/editor/cutscene-editor.md`, README de l'exemple, ligne S22 de `docs/documentation-coverage.md`, un ADR et son index.
