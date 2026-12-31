# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Avant de commencer** : approbation du plan et réponses aux questions de `proposal.md`.
- **Builds** : `dotnet build CasaEngine.Editor.MonoGame.sln`, sans erreur, à chaque tâche.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 4.1 seulement.
- **À l'écran** : chaque tâche de document lance l'éditeur sur une copie de projet et refait sa capture.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et `docs/documentation-coverage.md`.
- **Suppression** : l'ancien code part dans la tâche qui le remplace. Jamais de `[Obsolete]`.

## Voies et dépendances

| Voie | Tâches | Attend | Fichiers partagés |
|---|---|---|---|
| Base | 1.1 et 1.2 | rien | aucun entre elles |
| Documents | 2.1 à 2.5 | 1.1 et 1.2 | `timeline-playback.md`, table de couverture |
| Fin | 3.1, puis 4.1 | tous les documents | |

2.1 à 2.4 peuvent partir en même temps. 2.5 touche `GameEditor.cs`.

## 1. Base

- [x] ✅ 1.1 Ajouter `ITimelineTransport`, `TimelineTransportBar`, les touches communes et les cinq icônes (M ; D1, D2, D3, D5 ; Q2). Fichiers : `Controls/Timeline/`, `CutsceneTimelineControl.cs`, `EditorIcons.cs`, `download-icons.ps1`. Test rouge : `TimelineTransportBarTests`, avec un faux aperçu : chaque bouton, état grisé avec raison, temps tapé, borné et illisible, champ non changé pendant la frappe, unité, annulation, largeur de 400 pixels, clic puis Espace, aucun octet alloué en pause ; `TimelineControlTransportKeysTests`. Docs : ADR-0550, nouveau guide `timeline-playback.md` dans `docs/editor/`, `timeline_control_architecture.md`. Commit : `feat(editor): add a shared playback bar for timelines`
- [x] ✅ 1.2 Montrer la timeline à l'ouverture, ajouter `Windows > Timeline`, suivre une timeline détachée (M ; D6 ; Q1). Commencer par détacher une timeline à l'écran et écrire ici ce qui se passe. Fichiers : `GameEditor.cs`, `ContextualToolPanelRegistry`. Test rouge : `ContextualTimelinePanelTests`, ouverture, choix d'un autre onglet respecté, fermeture puis menu, panneau détaché sans double, noms de `--activate-panel`. Docs : ADR-0551, `editor-shell.md`, `editor-workspace-layouts.md`, `editor-remote-control.md`. Commit : `feat(editor): show the timeline of the opened document`
  - Observé à l'écran le 2026-12-26, avant le code : timeline de cutscene détachée, passage au World Viewport puis retour : un second onglet « Cutscene Timeline » apparaît dans le groupe du bas pendant que la fenêtre détachée reste ; `panel.list` ne cite pas le panneau détaché. La déduction du plan est confirmée, sans contradiction. Après le code : la timeline s'ouvre devant pour la cutscene, l'effet, les particules et l'animation 2D (captures) ; le non-doublon est vérifié par les tests, pas encore à l'écran (étape E5).

## 2. Documents

- [x] ✅ 2.1 Animation 2D : passer à la barre commune, ajouter boucle d'aperçu, vitesse et pas à pas (M ; D4 ; Q6). Supprimer les trois boutons, `ITimelinePlaybackController` et `Animation2dTimelinePlaybackController`. Test rouge : `Animation2dTransportTests`, pas de clé en clé, boucle sans modifier l'asset, vitesse à deux cadences. Docs : `animation2d_editor_casaengine.md`, `timeline-generic.md`, tutoriel `animation2d.md`, capture. Commit : `feat(editor): use the shared playback bar for 2D animations`
- [x] ✅ 2.2 Particules : garder une seule barre (M ; D3, D4 ; Q2, Q5). Supprimer celle du viewport sauf Frame effect, la barre copiée de la timeline, et Loop et Sim Speed de l'Inspector. Test rouge : `ParticleTransportTests`, un seul jeu de boutons, pas 0 au début, recul d'un pas, annulation, boucle et vitesse sans modifier l'asset ; `ParticleAssetInspectorPanelTests` mis à jour. Docs : `particles-editor.md`, `docs/architecture/particles.md`, tutoriel `particles.md`, capture. Commit : `feat(editor): keep one playback bar for particles`
- [x] ✅ 2.3 Effet visuel : garder une seule barre et ajouter la vitesse (M ; D4). Supprimer celle du viewport sauf Frame effect, la barre copiée, et Loop de la section d'aperçu de l'Inspector. Pas par seconde reste dans l'Inspector. Test rouge : `VisualEffectTransportTests`, un seul jeu de boutons, recul d'un pas, même image à un temps donné pour deux vitesses, annulation ; `VisualEffectPreviewOpeningGpuTests` mis à jour. Docs : `docs/engine/visual-effects.md`, capture. Commit : `feat(editor): keep one playback bar for visual effects`
- [x] ✅ 2.4 Cutscene : déplacer les boutons dans la timeline et ajouter la boucle (M ; D2, D3, D4 ; Q2). Il reste au-dessus du viewport le monde d'aperçu, 2D ou 3D et la caméra du monde. Sound, `Press` et `Signal` passent dans la timeline. Test rouge : `CutsceneTransportTests`, plus aucun bouton de lecture dans le document, boucle, son réservé à x1, options `--cutscene-preview-*` timeline fermée ; `CutsceneAssetInspectorPanelTests` mis à jour. Docs : `cutscene-editor.md`, `docs/architecture/cutscenes.md`, tutoriel `cutscene.md`, captures. Commit : `feat(editor): move the cutscene playback buttons to the timeline`
- [x] ✅ 2.5 Clip de squelette : ajouter la timeline en lecture seule et sa barre (M ; D7 ; Q4, Q5). Supprimer Play et Reset du document, Loop et Speed de l'Inspector. Test rouge : `AnimationClipTimelinePanelTests`, durée, événements, aucune modification possible, déplacement en pause, boucle, mode Blend. Docs : `skeletal-animation-editor.md`, tutoriel `skinned-character.md`, captures. Commit : `feat(editor): add a timeline to the skeletal clip preview`

## 3. Cohérence

- [x] ✅ 3.1 Espace dans le viewport des cinq documents, et garde contre un nouveau double (S ; D5). Test rouge : `DocumentViewportPlaybackKeyTests`, Espace avec timeline fermée, champ de texte actif, dialogue ouvert, mode Play ; `TimelineTransportGuardTests`, aucun des cinq documents ne crée un bouton de lecture hors de la barre. Docs : `timeline-playback.md`. Commit : `feat(editor): play a preview with Space from its viewport`

## 4. Validation

- [x] ✅ 4.1 Validation finale : builds des deux solutions ; suite complète par groupes sous le chien de garde, aucun autre `testhost` ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture du code par un agent indépendant et des documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the timeline playback bar`
  - Fait le 2026-12-26 : builds des deux solutions (0 erreur), 4206 tests ciblés, `openspec validate --all`, `check_docs.py --strict`, relecture indépendante par un sous-agent opus (code et documents, 14 constats, corrigés en `772175c25` sauf la relance d'un aperçu bloqué, notée dans ADR-0550).
  - Suite complète non lancée ici, sur consigne : l'intégrateur la fera.
  - Essai à l'écran : l'auteur a validé la barre de lecture le 2026-12-31 et autorisé son push.
  - Validation finale : suite complète par groupes sur `78bf22835` le 2026-12-31 : 22486 réussis, 5 échecs, 0 ignoré (`Diagnostics` vide, connu). Les 5 échecs, dans `CutsceneRandomPreviewPanelTests`, venaient du test, qui cherchait les boutons dans le document ; corrigés par `e86695858`. Ensuite, groupe `Editor` relancé sans les tests graphiques (`Category!=Graphics`) sur `e86695858` : 3281 réussis, 0 échec ; les tests graphiques n'ont pas été relancés, le correctif ne touchant qu'un fichier de test. Les deux solutions et le build sans outils réussis ; `check_docs.py --strict` sans violation ; `openspec validate --all` 80/80.

## Essai à l'écran de l'auteur, en une fois

Environ dix minutes, sur une copie de `Projects/SkinnedAnimationSample` et de `Projects/SpriteCutsceneSample`.

- **E1** Ouvrir des particules, un effet, une cutscene, une animation 2D et un clip : la timeline est devant, avec la même barre, et le viewport n'a plus de bouton de lecture.
- **E2** Dans chacun : Espace, Droite trois fois, Gauche, Fin, Début, taper `0.5` puis Entrée.
- **E3** Activer la boucle et choisir x0.5 : l'onglet ne se marque pas « modifié ».
- **E4** Fermer la timeline, cliquer le viewport, appuyer sur Espace. La rouvrir par `Windows > Timeline`.
- **E5** Détacher une timeline, passer d'un document à l'autre : jamais deux.
- **E6** Rétrécir la fenêtre : aucun bouton coupé.
- **E7** Ouvrir deux cutscenes, régler deux vitesses, passer de l'une à l'autre.
