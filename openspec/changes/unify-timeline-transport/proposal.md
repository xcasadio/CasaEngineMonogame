# Proposal

## Why

L'auteur demande que les boutons de lecture soient dans la timeline, et qu'ils ne soient plus répétés dans les viewports. Aujourd'hui, chaque document a sa propre barre : à un autre endroit, avec d'autres boutons et d'autres touches. Les effets et les particules ont même deux barres à la fois.

## Ce que l'on pourra faire

- Lire, mettre en pause, avancer d'une image, aller au début ou à la fin avec les mêmes boutons, au même endroit, dans toutes les timelines.
- Régler la boucle et la vitesse dans cette barre, et taper un temps ou un numéro d'image.
- Utiliser partout les mêmes touches : Espace, Gauche, Droite, Début, Fin.
- Garder un viewport plus grand : il ne montre que ce qui concerne la vue.

Maquettes, dans `images/` : `bar.png` (la barre), `particles-before-after.png` et `cutscene-before-after.png` (avant : capture ; après : dessin).

## Faits vérifiés

Lus dans le code à `4c8815398`, et vus dans l'éditeur lancé sur des copies de projets. Les chemins sans dossier sont sous `CasaEngine.Editor/Controls/`.

| Document | Boutons au-dessus du viewport | Boutons dans la timeline | Dans l'Inspector | Touches de lecture | Temps affiché |
|---|---|---|---|---|---|
| Cutscene (`CutsceneAssetInspectorPanel.cs:1593-1650`) | Play/Pause, Stop, Restart, -1 frame, +1 frame, Sound, vitesse | aucun | aucun | Espace, flèches, Début, Fin (`CutsceneTimelinePanel.cs:651`) | secondes et images, au-dessus du viewport |
| Animation 2D (`Animation2dAssetInspectorPanel.cs:1183`) | aucun | Play, Pause, Stop | type de l'asset (Loop) | aucune | secondes et durée |
| Effet visuel (`VisualEffectAssetInspectorPanel.cs:362-392`, `VisualEffectTimelinePanel.cs:26-75`) | Play/Pause, Step, Restart, Frame effect | Play/Pause, Step, Cancel seek : **double** | Loop, pas par seconde | aucune | secondes et pas, dans le viewport |
| Particules (`ParticlePreviewViewport.cs:118-150`, `ParticleTimelinePanel.cs:28-73`) | Play, Pause, Stop, Restart, Frame effect | Play/Pause, Step, Cancel seek : **double** | Loop, Sim Speed (0 à 3) | aucune | secondes et pas |
| Clip de squelette (`AnimationClipPreviewPanel.cs:149-200`) | Play/Pause, Mode, Reset | pas de timeline | Loop, Speed, Blend Weight | aucune | secondes, dans l'Inspector |
| Écran UI animé (`UIScreenPreviewPanel.cs:307-338`) | nom, Play, Reset | pas de timeline | aucun | aucune | aucun |
| Son et fichier audio (`SoundAssetInspectorPanel.cs:177`, `AssetPreviewPanel.cs:628-660`) | Play, Stop : deux copies | pas de timeline | aucun | aucune | durée seulement |

- Les pistes de caméra, les pistes de transformation et les effets joués par une cutscene sont des lignes de sa timeline : ils n'ont pas de lecteur à eux. Aucun document de l'éditeur n'ouvre un `.cameratrack`.
- **Pas de contrôle partagé.** `TimelineControl` est commun, mais les barres ne le sont pas. Celles des effets et des particules sont deux copies. `ITimelinePlaybackController` ne sert qu'à l'animation 2D, et sa méthode `Update` y est vide (`Animation2dTimelinePlaybackController.cs`).
- **Place perdue.** Effets et particules prennent trois lignes au-dessus de la règle. La barre de la cutscene est déjà coupée : dans une fenêtre de 1600 pixels, le bouton Sound sort du document.
- **Timeline cachée à l'ouverture.** Seule la cutscene met sa timeline devant (`GameEditor.cs:7096`, ADR-0137). Les autres l'ajoutent derrière Content Browser (`GameEditor.cs:4686-4692`).
- **Timeline fermée.** Aucun menu ne la rouvre (`GameEditor.cs:708-721`). Elle ne revient qu'au prochain changement de document actif, ou avec Reset Layout.
- **Timeline détachée.** `EnsureContextualToolPanelPresent` ne cherche que dans la fenêtre principale (`GameEditor.cs:4663`), alors qu'un panneau détaché est dans une autre liste (`GameEditor.cs:3042`). Déduit du code : une deuxième timeline apparaît au changement de document, et la détachée reste là. À confirmer à l'écran en tâche 1.2.
- **Plusieurs documents.** Il y a une timeline par type, liée au document actif. Les aperçus des documents en arrière-plan continuent d'avancer (`GameEditor.cs:8814-8850`) ; le son d'une cutscene s'y coupe (`GameEditor.cs:4613`).
- **Automatisation.** Les options `--cutscene-preview-*` appellent les méthodes du document, pas les boutons (`GameEditor.cs:11148-11245`). Aucune commande à distance ne lance l'aperçu d'un asset.
- **MGUI** a déjà ce qu'il faut : bouton, bouton à deux états, liste, champ, panneau qui passe à la ligne (`MGWrapPanel`).

### Ce que font les autres éditeurs

- **Unity.** La fenêtre Animation met les boutons en haut à gauche : début, clé précédente, lecture, clé suivante, fin, puis un champ de temps modifiable ([Animation view](https://docs.unity3d.com/Manual/animeditor-UsingAnimationEditor.html)). Timeline a les mêmes boutons, une plage de lecture et un champ en images, timecode ou secondes ; Espace lance ou met en pause ([Timeline Playback Controls](https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/tl-play-ctrls.html)).
- **Unreal.** Sequencer met les boutons en bas à gauche, avec la lecture à l'envers, la boucle et les bornes ; la vitesse est dans un menu à part ([Sequencer](https://dev.epicgames.com/documentation/en-us/unreal-engine/sequencer-cinematic-editor-unreal-engine)). Espace, Gauche et Droite servent à lire et avancer d'une image, et une touche change l'unité ([Hotkeys](https://dev.epicgames.com/documentation/en-us/unreal-engine/sequencer-hotkeys-in-unreal-engine)). L'éditeur d'animation a aussi première et dernière image, pas à pas, boucle et lecture à l'envers dans sa timeline ([Animation Sequence Editor](https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-sequence-editor?application_version=4.27)).
- **Godot.** Le panneau Animation est en bas de l'éditeur, avec lecture depuis le début, lecture à l'envers et boucle ([Introduction](https://docs.godotengine.org/en/stable/tutorials/animation/introduction.html)).

**Unreal fait mieux** : flèches pour une image, boucle dans la barre, choix de l'unité. **Unreal fait moins bien** : la vitesse est cachée dans un menu, la barre est riche en boutons rares, et Espace ne lance la lecture que si Sequencer a le focus ([astuces 4.27](https://dev.epicgames.com/documentation/en-us/unreal-engine/tips-tricks-and-shortcuts?application_version=4.27)). On garde la place d'Unity (en haut, près de la règle), les touches et la boucle d'Unreal, et la vitesse visible.

## What Changes

- Une barre commune en haut de chaque timeline : début, image précédente, lecture ou pause, image suivante, fin, boucle, temps modifiable, unité, durée, vitesse, état avec annulation.
- Les timelines de la cutscene, de l'animation 2D, des effets et des particules l'utilisent.
- Le clip de squelette reçoit une timeline en lecture seule : sa durée, ses événements et la barre.
- Les boutons de lecture, la boucle et la vitesse quittent les viewports et l'Inspector.
- Restent près du viewport : monde d'aperçu, 2D ou 3D, caméra du monde, Frame effect, Mode du clip, fond, et les messages de l'aperçu.
- Ouvrir un de ces documents met sa timeline devant ; un menu la rouvre si elle est fermée.
- L'ancien code est supprimé : barres, copies, `ITimelinePlaybackController` et `Animation2dTimelinePlaybackController`.
- Aucun format de fichier et aucun fichier du runtime ou de MGUI ne change.

## Hors périmètre

- Lecture à l'envers, plage de lecture, enregistrement de clés, déplacement de clé en clé.
- Édition des événements du clip de squelette dans sa timeline.
- Son, fichier audio et écran UI : ils n'ont pas de timeline (Q3).
- Boutons Play, Pause et Step du jeu dans World Viewport.
- Commandes à distance pour lire un aperçu : utile plus tard, l'interface commune le rendra simple.

## Capabilities

### New Capabilities

- `timeline-transport` : la barre de lecture commune des timelines, ses touches, et la façon dont une timeline se montre.

### Modified Capabilities

Aucune : les specs actuelles ne décrivent pas ces boutons.

## Impact

- **Éditeur** : `Controls/Timeline/`, les cinq documents du tableau qui ont ou reçoivent une timeline, `GameEditor.cs` (panneaux et menu), `EditorIcons.cs` et cinq icônes.
- **Services d'édition** : `CutscenePreviewTransport.SupportedSpeeds` reste la liste des vitesses, à partager ; lecture d'effet à vitesse réglable.
- **Tests à adapter** : `CutsceneAssetInspectorPanelTests`, `ParticleAssetInspectorPanelTests`, `VisualEffectPreviewOpeningGpuTests`.
- **Changement d'habitude** : boucle et vitesse du clip ne sont plus des entrées de l'historique ; la vitesse des particules passe d'un curseur à quatre valeurs (Q5).

## Documentation Impact

- **Engine** : `visual-effects.md`, dont la partie Transport décrit les deux barres (`:544`).
- **Editor** : nouveau `timeline-playback.md` ; `cutscene-editor.md`, `particles-editor.md`, `animation2d_editor_casaengine.md`, `skeletal-animation-editor.md`, `timeline-generic.md`, `timeline_control_architecture.md`, `editor-shell.md`, `editor-workspace-layouts.md`, `editor-remote-control.md`.
- **Architecture** : `editor-shell.md`, `cutscenes.md` et `particles.md`, là où ils citent les boutons.
- **Tutorials** : `animation2d.md`, `cutscene.md`, `particles.md`, `skinned-character.md`, là où ils citent les boutons.
- **ADR** : 0550 (barre commune et ses règles), 0551 (timeline montrée à l'ouverture).
- **Screenshots** : images de `docs/images/editor/` pour les cinq documents.
- **Examples** : aucun nouveau ; les projets d'exemple suffisent, sur des copies.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, relecture par `doc-verifier`, lignes S14, S16, S19, S22 et S28 de `docs/documentation-coverage.md`.

## Questions à l'auteur

Réponses de l'auteur le 2026-12-26 (« d'accord partout », maquettes vues) : le plan est approuvé avec les six conseils, Q1 oui, Q2 non, Q3 non, Q4 oui en lecture seule, Q5 oui, Q6 oui.

Le plan suit le conseil ; une autre réponse change les tâches citées.

- **Q1 — La timeline doit-elle passer devant Content Browser à l'ouverture ?** Conseil : oui, comme la cutscene aujourd'hui ; sinon on ne voit aucun bouton de lecture. Si l'on revient ensuite sur Content Browser, l'éditeur respecte ce choix. Tâche 1.2.
- **Q2 — Faut-il un bouton Stop ?** Conseil : non. « Début » met en pause et revient à 0, ce qui fait la même chose. Restart devient Début puis Lecture. Tâches 1.1 et 2.1 à 2.4.
- **Q3 — Que faire du son et des écrans UI, qui n'ont pas de timeline ?** Conseil : les laisser comme ils sont. Le lecteur de son ne donne pas sa position, et un écran n'a que Play et Reset. Aucune tâche.
- **Q4 — Donner une timeline au clip de squelette ?** Conseil : oui, en lecture seule, pour avancer image par image et voir ses événements. Sinon il garde sa barre actuelle. Tâche 2.5.
- **Q5 — Quatre vitesses suffisent-elles (x0.25, x0.5, x1, x2) ?** Les particules vont aujourd'hui de 0 à 3 par curseur. Conseil : oui, la même liste partout. Tâches 2.2 et 2.5.
- **Q6 — Pour l'animation 2D, « image suivante » va-t-elle à la prochaine clé ou avance-t-elle de 1/60 s ?** Conseil : à la prochaine clé, car c'est là que le dessin change. Tâche 2.1.
