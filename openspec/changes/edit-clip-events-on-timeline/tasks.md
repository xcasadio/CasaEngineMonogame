# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Avant de commencer** : approbation du plan, réponses Q1 à Q5, fusion de `fix/timeline-bar-polish` et de `origin/main`.
- **Builds** : `dotnet build CasaEngine.Editor.MonoGame.sln`, sans erreur, à chaque tâche.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 4.1 seulement.
- **À l'écran** : les tâches 2.1 et 3.1 à 3.3 lancent l'éditeur sur une copie de `Projects/SkinnedAnimationSample`.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et la ligne S14 de `docs/documentation-coverage.md`.
- **Suppression** : l'ancien code part dans la tâche qui le remplace. Jamais de `[Obsolete]`.

## Ordre

| Tâches | Attend | Fichiers partagés |
|---|---|---|
| 1.1, 1.2, 2.1 | rien ; peuvent partir ensemble | aucun entre elles |
| 2.2, puis 2.3 | 1.1 et 2.1 | `AnimationClipPreviewPanel.cs`, `GameEditor.cs` |
| 3.1 | 1.2 et 2.3 | `AnimationClipTimelinePanel.cs` |
| 3.2, puis 3.3 | 3.1 | `AnimationClipPreviewPanel.cs` |
| 4.1 | tout | |

## 1. Base

- [x] ✅ 1.1 Ajouter les opérations pures sur une liste d'événements (S ; D1 ; Q4). Fichiers : `CasaEngine.EditorServices/Animations/`. Test rouge : `AnimationEventListEditsTests` : tri stable au même instant, limites à 1/60 s et à la durée, clip plus court qu'une image, groupe arrêté en bloc, écarts gardés au collage, doublon refusé, événement hors limites laissé tel quel, son et surfaces gardés. Docs : aucune, rien de visible. Commit : `feat(editor): add the edits of an animation event list`
- [x] ✅ 1.2 Donner au contrôle commun l'insertion par double-clic et le temps affiché pendant un glisser, éteints par défaut (M ; D2). Fichiers : `TimelineControl.cs`, `TimelineViewport.cs`. Test rouge : `TimelineDoubleClickInsertTests` : dans le vide, sur un élément, sur une piste en lecture seule, option éteinte ; `TimelineDragLabelTests` : texte, bord de la vue, aucun octet alloué quand la valeur ne change pas. Docs : `timeline-generic.md`, `timeline_control_architecture.md`. Commit : `feat(editor): insert on double-click and show the time of a drag in a timeline`

## 2. Document

- [x] ✅ 2.1 Mettre Root Motion et Blend Weight au-dessus du viewport, hors de l'historique (S ; D4 ; Q2). Supprimer la catégorie Playback et `SetPlaybackSetting`. Test rouge : `AnimationClipToolbarTests` : Blend Weight visible en mélange seulement, aucune entrée d'historique, aperçu suivi, option `AnimationClipBlend` toujours valable. Adapter `AnimationClipPreviewPanelTests` ; `SliderGestureTests` passe à un autre document qui a un curseur. Docs : ADR-0558, `skeletal-animation-editor.md`, `editor-inspector.md`, tutoriel `skinned-character.md`, deux captures. Commit : `feat(editor): move the clip preview settings above the viewport`
- [x] ✅ 2.2 Donner au document la liste de travail, le choix et l'annulation (M ; D1, D5). « Last Event » lit cette liste. Test rouge : `AnimationClipEventEditingTests` : une entrée par geste, groupe compris ; annuler et rétablir remettent liste et choix ; changer de choix n'ajoute rien ; un événement ajouté est vu par la lecture. Docs : aucune, aucun geste n'existe encore. Commit : `feat(editor): let the clip document edit its events`
- [x] ✅ 2.3 Enregistrer le clip (M ; D5). Fichiers : `GameEditor.cs`, écrivain dans `CasaEngine.EditorServices/Animations/`. Test rouge : `AnimationClipDocumentSaveTests` : seule la clé `events` change, clés inconnues gardées, fichier changé entre-temps, refus nommé pour un os inconnu, un son vide et deux surfaces égales, fichier intact après un refus ; onglet ` *`, question à la fermeture, réouverture sans perte, asset renommé ou supprimé ; réimport refusé puis document relu ; modèle ouvert à jour ; Play en cours. Docs : ADR-0557, `skeletal-animation-editor.md`, `asset-documents.md`. Commit : `feat(editor): save the events of a skeletal clip`
  Complété après la revue indépendante : le câblage de `GameEditor` est testé par `GameEditorAnimationClipWiringTests` (titre, document proposé à la fermeture et à la sortie, seconde ouverture, asset renommé, réimport, rechargement, Play). Non testés, faute de périphérique graphique ou de fenêtre : la boîte de question elle-même et le personnage d'un `.model` ouvert qui prend les nouveaux événements (le clip chargé, lui, est vérifié) ; l'essai E7 couvre la question.

## 3. Édition

- [x] ✅ 3.1 Rendre la piste Events modifiable (M ; D2 ; Q5). Piste toujours visible, menu, bouton **+ Event** à la hauteur des boutons de lecture, choix multiple, aimant, copier et coller entre clips. Test rouge : `AnimationClipTimelinePanelTests`, réécrit : chaque geste du tableau de D2, clip sans événement, mêmes touches que l'animation 2D, deux événements au même instant, collage dans un autre clip, deux documents ouverts ; `TimelineBarHeightTests` avec **+ Event**. Docs : `skeletal-animation-editor.md`, `timeline-playback.md`. Commit : `feat(editor): edit the events of a clip in its timeline`
- [x] ✅ 3.2 Montrer dans l'Inspector l'événement choisi ou le clip (M ; D3 ; Q1, Q4). Supprimer la liste en lecture seule ; sortir `PreviewJointProperty` dans son fichier. Test rouge : `AnimationClipEventInspectorTests` : un, plusieurs, rien ; retour au clip par le bouton et Échap sans bouger la tête de lecture ; chaque champ est une entrée d'historique ; surfaces ajoutées et retirées ; erreur sous la ligne ; ni durée ni nombre d'événements ; Loop period seulement si elle dépasse la durée ; avertissement à 0 s ; saisie en cours validée avant de changer de choix. Docs : `skeletal-animation-editor.md`, `editor-inspector.md`, `docs/engine/skinned-mesh-animation.md`, `docs/architecture/skeletal-animation.md`, tutoriel `skinned-character.md`, captures. Commit : `feat(editor): show the selected clip event in the Inspector`
- [x] ✅ 3.3 Jouer les sons des événements dans l'aperçu, à la demande (M ; D6 ; Q3). Partager le bouton haut-parleur de la cutscene. Test rouge : `AnimationClipEventSoundPreviewTests`, avec un service audio de test : coupé au départ, icône et infobulle selon l'état, hauteur de la barre, joué au franchissement et au tour de boucle, volume, rien en pause ni pendant un déplacement, onglet inactif, sons rendus à la fermeture, **Play sound**, aucun octet alloué en lecture. Docs : `skeletal-animation-editor.md`, `timeline-playback.md`. Commit : `feat(editor): play the event sounds in the clip preview`

## 4. Validation

- [x] ✅ 4.1 Validation finale : builds des deux solutions ; suite complète par groupes sous le chien de garde, aucun autre `testhost` ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture du code par un agent indépendant et des documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the clip event editing`
  Fait le 2026-12-31 après la fusion de `origin/main` (b95e86bec) : builds des deux solutions, build sans les outils, `CasaEngine.Tests`, `check_docs`, `openspec validate --all` ; relecture indépendante du code et des documents, ses points corrigés (`doc-verifier` n'a pas été lancé à part). Suite complète lancée le 2026-12-31 sur a6d6e6979, 42 groupes sous le chien de garde : 22619 réussis, 0 échec, 0 ignoré ; le script sort en 1 pour le seul groupe `Diagnostics`, qui ne contient aucun test.
  Reste à la main : la capture `skeletal-animation-event-selected.png`. Aucune option de démarrage ni commande à distance ne choisit un événement, et un test graphique du panneau seul ne montrerait pas la fenêtre de l'éditeur comme les autres captures. Aucun document ne la cite.

## Essai à l'écran de l'auteur, en une fois

**Validé par l'auteur le 2026-12-31** (« événements ok »).

Dix minutes au plus, sur une copie de `Projects/SkinnedAnimationSample`, avec `Soldier_Walk` puis `Soldier_Run`.

- **E1** Cliquer sur le premier événement : l'Inspector ne montre que lui. Revenir au clip par le bouton, puis par Échap.
- **E2** Ajouter un événement par double-clic, un par clic droit, un par **+ Event**. En renommer un et lui donner un son et un os.
- **E3** Déplacer un événement : le temps s'affiche et l'aimant accroche la tête de lecture. En choisir deux avec Ctrl, les déplacer, les supprimer.
- **E4** Ctrl+Z jusqu'au début, puis Ctrl+Y. Copier un événement et le coller dans `Soldier_Run`.
- **E5** Cliquer sur le haut-parleur barré, puis lire en boucle.
- **E6** Passer en mode mélange, bouger Blend Weight et Root Motion : l'onglet ne se marque pas « modifié » pour cela.
- **E7** Enregistrer, fermer, rouvrir : tout est là. Modifier puis fermer : la question est posée.
- **E8** Lancer le jeu : les pas s'entendent aux nouveaux instants.
