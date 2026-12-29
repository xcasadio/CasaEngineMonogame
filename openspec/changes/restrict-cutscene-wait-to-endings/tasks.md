# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Approuvé par l'auteur le 2026-12-26** (voir `proposal.md`).
- **Avant de commencer** : `integration/asset-picking` et `refactor/remove-psx-audio` fusionnées dans `main`. Branche `feat/cutscene-wait` créée depuis `main`.
- **Builds** : `dotnet build CasaEngine.Editor.MonoGame.sln`, sans erreur ; aussi `CasaEngine.MonoGame.sln` pour 3.3.
- **Test rouge d'abord**, sauf 1.1, qui décrit le comportement actuel.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 4.1 seulement.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et la ligne S22 de `docs/documentation-coverage.md`.

Ordre : 1.1, 1.2, puis 2.1 et 2.2 l'une après l'autre. 3.1 à 3.3 attendent 1.2, et 3.2 attend aussi 2.1. 4.1 en dernier.

## 1. Preuve et règle

- [x] ✅ 1.1 Prouver l'égalité entre `Wait` suivi d'actions et `At` (S). `CutsceneWaitAtEquivalenceTests` compare la trace complète des actions autres que `Wait` et `At` (début, fin, numéro de mise à jour) et la fin de la cutscene. Cas : tête de branche, milieu de séquence, après un `WaitSignal`, `Repeat` de trois tours et sans fin, plusieurs actions, `Wait` de suite, `Wait` de 0 s, dans un `At`. Horloges : monde à 1/60, 1/30 et pas irréguliers ; pilotée à 15 et 60 pas. Un cas montre aussi que 0,025 s + 0,025 s diffère de 0,05 s. Aucune tolérance. Au premier écart : ⚠️ et arrêt. Docs : aucune. Commit : `test(cutscenes): prove that At equals a wait before actions`
  Fait le 2026-12-26 : 56 cas réussis (11 formes sur 5 horloges, et le cas des deux attentes de 0,025 s), aucune tolérance, aucun écart.
- [x] ✅ 1.2 Écrire la règle pour les auteurs de convertisseurs (S ; D1 à D7). ADR-0542 et son index ; section « Writing delays » de `docs/engine/cutscenes.md` : tableau de D2, départ du délai, actions qui partent ensemble, durées de suite, exemple JSON, test conseillé à un convertisseur ; renvoi depuis `cutscene_commandes_sequentielles_async_coroutine.md` et `architecture/cutscenes.md`. Validation : relecture par `doc-verifier`, `check_docs.py --strict`. Commit : `docs(cutscenes): tell how to write the delays of a cutscene`
  Fait le 2026-12-26 : ADR-0542 et guide écrits, avec l'exception des pistes parallèles ; relecture `doc-verifier` : un défaut majeur et trois mineurs, tous corrigés ; `check_docs.py --strict` sans violation.

## 2. Éditeur

- [x] ✅ 2.1 Signaler les `Wait` devant une action (M ; D1, D4, D5). Fichiers : `CutsceneWaitPlacement.cs` (nouveau), `CutsceneAssetInspectorPanel.cs`, `CutsceneDetailsPanel.cs`. Test rouge : `CutsceneWaitPlacementTests` (fins, `Parallel`, blocs imbriqués, `Wait` de suite) et `CutsceneWaitSignalTests` : 0, 1 et 300 `Wait`, compte après remplacement à la main, annulation et rétablissement, phrase de l'Inspector qui apparaît puis disparaît quand une action voisine est ajoutée ou retirée, fichier de version 1 avec `WaitFrames`, aucun message de validation. Docs : `cutscene-editor.md`, étapes 4 et suivantes de `tutorials/cutscene.md`, deux captures. Commit : `feat(editor): tell how many cutscene waits delay an action`
  Fait : CutsceneWaitPlacement, compte dans la ligne de statut et phrase de l'Inspector ; 11 tests rouges avant le code, puis Cutscene 3654/3654 ; build éditeur 0 erreur ; deux captures. Ligne S22 de documentation-coverage inchangée.
- [x] ✅ 2.2 Refuser l'ajout d'un `Wait` devant une action (S ; D6 ; Q3). Fichiers : `CutsceneAssetInspectorPanel.cs`, `CutsceneActionMenu.cs`. Test rouge : `CutsceneAddWaitTests`, milieu et fin de `Sequence`, `Repeat` et `At`, `Parallel`, `Add here`, autres types inchangés, action ajoutée après un `Wait` de fin acceptée et comptée. Docs : `cutscene-editor.md`. Commit : `feat(editor): add a cutscene wait only where it holds an end`
  Fait : refus dans AddAction et Wait absent du menu contextuel ; 4 tests rouges sans le refus, puis Cutscene 3665/3665. Deux tests de l'arbre ajoutaient un Wait devant une action comme action quelconque : ils ajoutent un FadeScreen.

## 3. Exemples et démos, à la main

- [x] ✅ 3.1 Réécrire les exemples de sprites et de vidéo (S ; D2, D8) : `SpriteCutsceneSample` (`loop`, `live`, `end`), `VideoSpriteSample` (`loop`, `end`), `VideoSpriteExitSample` (`exit`, `end`), soit 7 fichiers et 10 `Wait`. Validation : contrôle inverse de D8, `SpriteCutsceneSampleDataTests`, `VideoSpriteSampleDataTests`, `VideoSpriteExitSampleDataTests`, `LiveWorldSampleDataTests` mis à jour, chaque exemple lancé une fois. Docs : README des trois exemples. Commit : `refactor(samples): place the sprite cutscene actions with At`
  Correction faite avec la tâche 3.2 : au commit 3.1 je n'avais lancé que les tests de données ; la timeline (durée inchangée, mais les At de loop.cutscene sont déplaçables, donc marge après la fin) et les empreintes de sauvegarde avaient 13 échecs avec 3.2.
  Fait : 7 fichiers, 10 Wait réécrits ; contrôle inverse de D8 égal sur les 7 ; tests de données adaptés et SampleDataTests verts ; chaque exemple lancé 15 s sur une copie, sans erreur au journal. La touche de sortie n'a pas été pressée : exit et end n'ont pas été joués en jeu.
- [x] ✅ 3.2 Réécrire les autres exemples et garder la règle (S ; D2, D8) : `TimedScreenSample` (3 fichiers), `CutsceneAudioLifetimeSample` (2), `UnboundPreview`, `move_to_direct`, `navigate_to_grid`, soit 8 fichiers et 11 `Wait`. Ajouter `RepositoryCutsceneWaitTests`, qui lit tous les `.cutscene` suivis avec `CutsceneWaitPlacement`. Validation : comme 3.1, avec `CutsceneAudioLifetimeSampleDataTests` et `TimedScreenSampleDataTests`. Docs : README touchés ; exemples JSON de `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md` et `data-driven-screens.md`. Commit : `refactor(samples): place the remaining cutscene actions with At`
  Fait : 8 fichiers, 11 Wait ; contrôle inverse égal sur les 8 ; RepositoryCutsceneWaitTests rouge sur ces 8 puis vert ; Cutscene et SampleDataTests 3786/3786. Les huit fichiers réécrits de la table des empreintes en sortent, comme ceux de TimedScreenSample avant eux (il en reste 4). TimedScreenSample et CutsceneAudioLifetimeSample lancés 22 s sur une copie, chaîne complète au journal ; les deux démos sont lancées à la tâche 3.3.
- [x] ✅ 3.3 Réécrire les 23 `Wait` des 9 démos C# (M ; D2) : `CameraOccluderDemo`, `CameraShakeDemo`, `CutsceneCameraShotDemo`, `RenderGroupTintDemo`, `EntityTransformTrackDemo`, `CutsceneEntityPresenceDemo`, `CutsceneManualClockDemo.PlacementCut`, `CutsceneGesturesDemo`, `CutsceneRolesDemo`. Les 6 `Wait` de fin des démos restent. Validation : build des deux solutions, chaque démo lancée une fois, relecture du diff `Wait` par `Wait`. Docs : `demos-and-samples.md` et `demos-check-notes.md` si une ligne change. Commit : `refactor(demos): place the cutscene actions with At`
  Fait : 23 Wait réécrits dans les 9 démos, 6 Wait de fin gardés ; les deux solutions compilent sans erreur ; 11 démos (les 9 et MoveTo, NavigateTo) lancées 16 s, aucune erreur ni avertissement au journal, diff relu. Rendu non comparé à l'écran. Aucune ligne de demos-and-samples.md ni de demos-check-notes.md ne change.

## 4. Fin

- [x] ✅ 4.1 Valider l'ensemble (S). Les deux solutions, suite complète par groupes sous le chien de garde, `openspec validate restrict-cutscene-wait-to-endings --strict`, `python -I Tools/check_docs.py --strict`, revue indépendante du code et des documents. Essai de l'auteur ci-dessous ; 🧪 tant qu'il manque. Commit : `docs(openspec): record the validation of the cutscene wait change`
  Fait : les deux solutions compilent sans erreur ; tests ciblés qui lisent les fichiers touchés 3946/3946 en un seul testhost ; openspec validate --strict valide ; check_docs.py --strict sans violation ; relecture indépendante (opus) : aucun défaut dans le code, les .cutscene ni les démos, cinq défauts de documents et de test, corrigés (225/225 ensuite, sans seconde relecture). Manquent : la suite complète par groupes, faite par l'intégrateur après relecture, et l'essai de l'auteur, préparé dans E:\temp-ai\CasaEngineMonogame\essai-wait-20261226\.
  Intégration du 2026-12-26 (branche `integration/cutscene-wait`, `47bdfa3f4`, MGUI `4e33c324`) : les deux solutions et le build sans outils réussis ; suite moteur par groupes 21509 réussis et 1 échec, `GpuFrameTimerGpuTests` (mesure de temps GPU, fichier non touché par le lot), réussi ensuite rejoué une fois seul ; suite MGUI 5647 sur 5647 ; `check_docs.py --strict` sans violation ; `openspec validate --all` 69/69. Essai de l'auteur validé le 2026-12-26, avec le push, réponse rapportée par le coordinateur : « 1 oui ».
  Échec isolé à corriger à part : `GpuFrameTimerGpuTests.AHeavierPass_CostsMore_AndLeavesNoOpenGlError`, passe légère 5,0605326 ms, passe lourde 4,8911796 ms (attendu : lourde supérieure à trois fois la légère) ; rejoué seul une fois, vert.
  Corrigé à part le 2026-12-26 (`67eb8f282`, le seul fichier du test : durée la plus courte de chaque passe au lieu de la moyenne) ; groupe `DebugTools` 247 sur 247, graphique compris, lancé une fois sans autre `testhost`.

### Essai de l'auteur (5 minutes, sur une copie de `SpriteCutsceneSample`)

1. Ouvrir `stagger.cutscene`, choisir le `Wait` de la fin et ajouter un `FadeScreen` : la ligne d'état annonce un `Wait` devant une action et dit quoi faire.
2. Suivre la phrase : `Wrap in > At` sur le `FadeScreen`, la durée du `Wait` dans `Seconds`, retirer le `Wait`. L'annonce disparaît.
3. Dans une `Sequence`, choisir une action suivie d'une autre et ajouter un `Wait` : lire le message de refus.

À dire : la phrase est-elle claire, et assez visible sans gêner ?
