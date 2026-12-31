# Proposal

## Why

L'auteur demande d'ajouter, de supprimer et de modifier les événements d'un clip de squelette directement dans sa timeline, comme dans l'animation 2D : un événement choisi montre ses seuls paramètres dans l'Inspector. Aujourd'hui, la seule façon de les modifier est d'éditer le fichier `.skeletonAnim` à la main.

## Ce que l'on pourra faire

- Ajouter un événement par double-clic, clic droit, bouton **+ Event** ou touche Inser.
- En choisir un ou plusieurs, les déplacer avec un aimant et le temps affiché, les supprimer, dupliquer, copier et coller, même d'un clip à l'autre.
- Modifier dans l'Inspector le temps, le nom et le son de l'événement choisi, puis revenir au clip d'un clic.
- Annuler, rétablir et enregistrer. L'onglet montre ` *` tant que le clip n'est pas enregistré.
- Entendre les sons des événements pendant la lecture, si on le demande.
- Trouver Root Motion et Blend Weight au-dessus du viewport, à côté de **Mode**.

Maquettes, dans `images/` (avant : capture de l'éditeur ; après : dessin) : `event-selected.png`, `nothing-selected.png`, `blend-mode.png`.

## Faits vérifiés

Lus à `9067f50b5` et comparés à `origin/main` (`b5873d75b`) : ses 34 commits ne touchent ni le clip, ni ses événements, ni le contrôle de timeline. Les sons par surface (ADR-0545, ADR-0546) étaient déjà dans la base. Les chemins sans dossier sont sous `CasaEngine.Editor/Controls/`.

**Le clip aujourd'hui**

- La piste Events et ses éléments sont en lecture seule (`AnimationClipTimelinePanel.cs:127-141`). L'Inspector liste les événements sans permettre de les modifier (`AnimationClipPreviewPanel.cs:324`).
- **Apply Root Motion et Blend Weight sont de purs réglages d'aperçu.** Ils ne sont dans aucun champ de `AnimationClipAsset`, et chaque ouverture les remet à leur valeur de départ (`AnimationClipPreviewPanel.cs:504-506`). Mais ils passent par l'historique (`:391`, ADR-0315) : dès que le clip pourra être enregistré, bouger Blend Weight le marquerait « modifié » à tort.
- Le document du clip ne s'enregistre pas : il est absent de `TryGetSavableDocument` et de `CollectSavableDocuments` (`GameEditor.cs:7881`, `:7944`). Le rouvrir relit le fichier sans condition (`GameEditor.cs:7391`).
- `fix/timeline-bar-polish` retire déjà de l'Inspector le temps et la durée, que la barre montre (ADR-0552), donne la même hauteur à toute la barre et remplace le bouton de son de la cutscene par un haut-parleur.
- Le format et ses écrivains existent déjà (`AnimationEventAssetJsonWriter`). **Aucun changement de format n'est nécessaire.**

**Règles du moteur**

- Les événements doivent être triés par temps : sinon le clip ne se charge pas (`AnimationEventTrack.cs:31`). Un nom vide, un temps négatif, un son sans asset, un os inconnu ou deux surfaces égales sont refusés aussi (`AnimationAssetDataConverter.cs`), et le modèle qui utilise ce clip ne se charge plus.
- Un événement à 0 s n'est jamais déclenché, même en boucle ; un événement à la durée exacte l'est (`AnimationController.cs:1091`, ADR-0444).
- L'aperçu ne joue aucun son d'événement : c'est un monde d'aperçu (`AnimationEventSoundPlayer.cs:147`), et il joue un graphe, qui ne déclenche pas d'événement (ADR-0444).

**Réimport**

- **Les événements survivent** : le réimport recopie `events` et toute clé qu'il n'écrit pas (`EditorAssetImportService.RiggedReimport.cs:370`). Si l'os d'un son a disparu, il est refusé avant d'écrire.
- Il refuse aussi quand un document concerné n'est pas enregistré, mais sa liste ne connaît que matières, textures et modèles statiques (`GameEditor.cs`, `ModifiedModelDocuments`). Il faudra y ajouter le clip.

**L'animation 2D, le modèle demandé**

- Clic : l'élément est choisi et l'Inspector montre ses champs. Échap ou clic dans le vide : plus de choix.
- Touches, communes à toutes les timelines (`Timeline/TimelineControl.cs:1508`) : Inser, Suppr ou Retour arrière, Ctrl+D, Ctrl+C, Ctrl+V, Échap ; Ctrl pendant un glisser duplique.
- Pas de double-clic, pas de choix multiple, aimant éteint (`Animation2dAssetInspectorPanel.cs:1123`), et l'Inspector ne montre pas le son d'un événement.
- Le choix multiple et le déplacement en groupe existent dans le contrôle commun, activés pour la cutscene seulement.

### Ce que font les autres éditeurs

| | Ajouter | Déplacer | Inspector | Aperçu |
|---|---|---|---|---|
| **Unreal** | clic droit sur une piste de notifies, à l'endroit du curseur | glisser ; aimant sur les images ou les autres notifies ; le menu donne le temps et l'image | Details montre le notify choisi : son, volume, os... | une option par notify le déclenche dans l'éditeur |
| **Unity**, fenêtre Animation | bouton Event à la tête de lecture, ou clic droit | glisser, un ou plusieurs (Maj+clic ou cadre) ; Suppr | la fonction de l'événement choisi | non dit par la page |
| **Unity**, clip importé | onglet Animation de l'import, **Add Event** à la tête de lecture | non dit | fonction et paramètres ; réglé dans l'import, pas dans le fichier source | non dit |
| **Godot** | clic droit sur une Call Method Track, **Insert Key** | temps modifiable | méthode et arguments de la clé choisie | jamais exécuté dans l'éditeur, par sécurité |

Sources : [Unreal, Animation Notifies](https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-notifies-in-unreal-engine) ; Unity, [Animation events](https://docs.unity.com/en-us/engine/current/manual/animation-section/animation-mecanim/animation-clips/animation-editor-guide/script-animation-window-event) et [clips importés](https://docs.unity.com/en-us/engine/current/manual/animation-section/animation-mecanim/animation-clips/animation-events-on-imported-clips) ; Godot, [types de pistes](https://docs.godotengine.org/en/stable/tutorials/animation/animation_track_types.html) et [introduction](https://docs.godotengine.org/en/stable/tutorials/animation/introduction.html).

**Retenu** : le clic droit au curseur (les trois), le bouton à la tête de lecture et le choix multiple (Unity), l'aimant sur les images et les voisins (Unreal), l'Inspector réservé à l'élément choisi (les trois), le son d'aperçu à la demande (entre Unreal et Godot). **Non retenu** : plusieurs pistes d'événements et événements avec une durée (Unreal), car le format n'en a pas.

## What Changes

- La piste Events est toujours visible et modifiable.
- L'Inspector montre soit l'événement choisi, soit le clip, sans répéter ce que la barre ou la piste montrent déjà.
- Root Motion et Blend Weight passent au-dessus du viewport et sortent de l'historique.
- Le clip devient un document que l'on enregistre ; l'enregistrement ne réécrit que ses événements.
- La liste en lecture seule des événements et la catégorie Playback de l'Inspector sont supprimées.
- Le format des fichiers, le runtime et MGUI ne changent pas.

## Hors périmètre

- Événements d'un clip lu directement dans un `.glb` : ils sont dans le `.model` (`animation_events`, ADR-0445), qui n'a pas de document. La timeline du clip ne les montre pas.
- Événements avec une durée, plusieurs pistes, couleur par événement.
- Déclencher un événement placé à 0 s (Q4).
- Animation 2D : ni double-clic, ni choix multiple, ni son dans l'Inspector. Utile plus tard, le contrôle commun le permettra.
- Commandes à distance pour ces événements.

## Capabilities

### New Capabilities

- `skeletal-clip-event-editing` : modifier les événements d'un clip dans sa timeline et dans l'Inspector, et les enregistrer.

### Modified Capabilities

Aucune dans `openspec/specs/`. Le changement `unify-timeline-transport`, pas encore archivé, contient l'exigence « Timeline du clip de squelette », en lecture seule : celle-ci la remplace. À retirer lors de son archivage.

## Impact

- **Éditeur** : `AnimationClipPreviewPanel.cs`, `AnimationClipTimelinePanel.cs`, `Timeline/TimelineControl.cs` et `TimelineViewport.cs`, `GameEditor.cs` (documents), `VisualEffectAssetInspectorPanel.cs` (choix d'os à partager).
- **Services d'édition** : opérations sur une liste d'événements et écriture des seuls événements.
- **Tests à adapter** : `AnimationClipTimelinePanelTests`, `AnimationClipPreviewPanelTests`, `SliderGestureTests` (utilise Blend Weight).
- **Ordre** : partir après la fusion de `fix/timeline-bar-polish`, qui touche la même barre et le même Inspector, et de `origin/main`.
- **Changement d'habitude** : Ctrl+Z ne revient plus sur Root Motion ni sur Blend Weight.

## Documentation Impact

- **Engine** : `skinned-mesh-animation.md`, une phrase et un lien là où il décrit les événements.
- **Editor** : `skeletal-animation-editor.md` (gestes, Inspector, enregistrement ; il dit aujourd'hui « edits nothing ») ; `timeline-generic.md`, `timeline_control_architecture.md`, `timeline-playback.md`, `asset-documents.md`, `editor-inspector.md`.
- **Architecture** : `skeletal-animation.md`, là où il cite l'aperçu.
- **Tutorials** : `skinned-character.md` : ajouter un événement de pas dans la timeline ; Playback n'est plus dans l'Inspector.
- **ADR** : 0557 (événements modifiés dans la timeline, seuls les événements sont écrits), 0558 (Root Motion et Blend Weight sont des réglages de vue ; amende ADR-0315).
- **Screenshots** : refaire `skeletal-animation-clip-preview.png` et `skeletal-animation-blend-mode.png` ; ajouter `skeletal-animation-event-selected.png` (reste à prendre à la main, voir `tasks.md` 4.1).
- **Examples** : aucun nouveau ; `Projects/SkinnedAnimationSample` suffit, sur une copie.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, relecture par `doc-verifier`, ligne S14 de `docs/documentation-coverage.md`.

## Questions à l'auteur

Le plan suit le conseil ; une autre réponse change les tâches citées.

**Réponses de l'auteur (2026-12-31)** : « d'accord partout ». Q1 à Q5 suivent le conseil ; le plan est approuvé tel quel.

- **Q1 — Que peut-on modifier dans l'Inspector d'un événement ?** Conseil : tout ce que le fichier contient, c'est-à-dire le temps, le nom, et le son avec son volume, son os, son suivi, son groupe et ses sons par surface. Sinon il faudrait encore ouvrir le fichier à la main. Tâche 3.2.
- **Q2 — Root Motion et Blend Weight vont-ils au-dessus du viewport, à côté de « Mode » ?** Blend Weight ne s'y voit qu'en mode mélange. Conseil : oui. Ils ne règlent que l'aperçu et ne sont jamais enregistrés ; Ctrl+Z ne les annule donc plus, comme la boucle et la vitesse. Tâche 2.1.
- **Q3 — Veux-tu entendre les sons des événements pendant la lecture ?** Conseil : oui, avec un haut-parleur dans la barre, barré quand le son est coupé, et coupé au départ comme pour la cutscene. Limites : un seul son à la fois, sans position dans l'espace, et le son par défaut, car l'aperçu n'a pas de sol. Rien ne sonne quand on déplace un événement ou la tête de lecture. Tâche 3.3.
- **Q4 — Que faire d'un événement placé à 0 s ?** Le jeu ne le déclenche jamais. Conseil : à la souris, on s'arrête à la première image (1/60 s) ; 0 reste possible au clavier, avec un avertissement. L'autre choix, le déclencher à 0 s, change le comportement des jeux et demande un travail séparé. Tâches 1.1 et 3.2.
- **Q5 — L'aimant est-il toujours actif ?** Il pose l'événement sur une image (1/60 s) et l'attire vers la tête de lecture et les autres événements. Conseil : oui, comme la cutscene ; pour un temps précis, on le tape dans l'Inspector. Tâche 3.1.
