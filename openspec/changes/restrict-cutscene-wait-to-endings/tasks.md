# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Avant de commencer** : réponses de l'auteur aux questions de `proposal.md` ; `integration/asset-picking` et `refactor/remove-psx-audio` fusionnées dans `main`. Branche `feat/cutscene-wait` créée depuis `main`.
- **Builds** : `dotnet build CasaEngine.Editor.MonoGame.sln`, sans erreur ; aussi `CasaEngine.MonoGame.sln` pour 4.3.
- **Test rouge d'abord**, sauf 1.1, qui décrit le comportement actuel.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 5.1 seulement.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et la ligne S22 de `docs/documentation-coverage.md`.

Ordre : 1.1, 2.1, 2.2, puis 2.3, 3.1 et 3.2 l'une après l'autre (elles partagent les panneaux de cutscene). 4.1 à 4.3 attendent 2.1 et peuvent se faire en parallèle de 2.2 à 3.2. 5.1 en dernier.

## 1. Preuve

- [ ] ⏳ 1.1 Prouver l'égalité entre `Wait` suivi d'actions et `At` (S). `CutsceneWaitAtEquivalenceTests` compare la trace complète des actions autres que `Wait` et `At` (début, fin, numéro de mise à jour) et la fin de la cutscene. Cas : tête de branche, milieu de séquence, après un `WaitSignal`, `Repeat` de trois tours et sans fin, plusieurs actions, `Wait` de suite, `Wait` de 0 s, dans un `At`. Horloges : monde à 1/60, 1/30 et pas irréguliers ; pilotée à 15 et 60 pas. Un cas montre aussi que 0,025 s + 0,025 s diffère de 0,05 s. Aucune tolérance. Au premier écart : ⚠️ et arrêt. Docs : aucune. Commit : `test(cutscenes): prove that At equals a wait before actions`

## 2. Conversion

- [ ] ⏳ 2.1 Ajouter `CutsceneWaitConversion` et `ConvertCutsceneWaitsCommand` (M ; D1 à D4 ; Q1, Q2). Test rouge : `CutsceneWaitConversionTests`, chaque ligne du tableau de D2, fins laissées, `Parallel`, imbrication, un par un égal à tout d'un coup, durée malformée, négative ou perdue, annuler et rétablir avec les mêmes instances ; plus 200 arbres tirés au hasard avec une graine fixe, même trace avant et après. Docs : ADR-0542 et son index. Commit : `feat(cutscenes): convert the waits before an action to At`
- [ ] ⏳ 2.2 Donner les deux conversions au document (S ; D7). Fichier : `CutsceneAssetInspectorPanel.cs`. Test rouge : `CutsceneWaitDocumentTests`, une seule entrée pour 1 et pour 300 `Wait`, sélection après conversion et après annulation, état modifié, refus pendant le Play, première action déplaçable puis glissée, fichier de version 1 avec `WaitFrames`. Docs : aucune, rien n'est encore visible. Commit : `feat(editor): convert cutscene waits in one undo step`
- [ ] ⏳ 2.3 Proposer les conversions dans le menu et l'automatisation (S). Fichiers : `CutsceneActionMenu.cs`, `GameEditor.cs` (opérations `convertwait` et `convertwaits` de `--cutscene-edit-ops`). Test rouge : `CutsceneActionMenuTests`, entrées présentes seulement si possibles, dans l'arbre et la timeline ; `EditorAutomationOptionsTests`. Validation : les deux opérations sur une copie d'exemple. Docs : `cutscene-editor.md`. Commit : `feat(editor): offer the wait conversion in the cutscene menus`

## 3. Signal et ajout

- [ ] ⏳ 3.1 Afficher le compte et les boutons (M ; D5 ; Q4). Fichiers : `CutsceneAssetInspectorPanel.cs`, `CutsceneDetailsPanel.cs`. Test rouge : `CutsceneWaitSignalTests`, 0, 1 et 300 `Wait`, phrase retirée après conversion, bouton qui apparaît puis disparaît quand une action voisine est ajoutée ou retirée, `Wait` refusés annoncés, aucun message de validation. Docs : `cutscene-editor.md`, étapes 4 et suivantes de `tutorials/cutscene.md`, deux captures. Commit : `feat(editor): tell which cutscene waits delay an action`
- [ ] ⏳ 3.2 Refuser l'ajout d'un `Wait` devant une action (S ; D6 ; Q3). Fichiers : `CutsceneAssetInspectorPanel.cs`, `CutsceneActionMenu.cs`. Test rouge : `CutsceneAddWaitTests`, milieu et fin de `Sequence`, `Repeat` et `At`, `Parallel`, `Add here`, autres types inchangés, action ajoutée après un `Wait` de fin acceptée et comptée. Docs : `cutscene-editor.md`. Commit : `feat(editor): add a cutscene wait only where it holds an end`

## 4. Exemples et démos

- [ ] ⏳ 4.1 Convertir les exemples de sprites et de vidéo (S ; D9) : `SpriteCutsceneSample` (`loop`, `live`, `end`), `VideoSpriteSample` (`loop`, `end`), `VideoSpriteExitSample` (`exit`, `end`), soit 7 fichiers et 10 `Wait`. Validation : arbre égal à la conversion de l'ancien fichier, `SpriteCutsceneSampleDataTests`, `VideoSpriteSampleDataTests`, `VideoSpriteExitSampleDataTests`, `LiveWorldSampleDataTests` mis à jour, chaque exemple lancé une fois. Docs : README des trois exemples. Commit : `refactor(samples): place the sprite cutscene actions with At`
- [ ] ⏳ 4.2 Convertir les autres exemples et garder la règle (S ; D9) : `TimedScreenSample` (3 fichiers), `CutsceneAudioLifetimeSample` (2), `UnboundPreview`, `move_to_direct`, `navigate_to_grid`, soit 8 fichiers et 11 `Wait`. Ajouter `RepositoryCutsceneWaitTests`, qui lit tous les `.cutscene` suivis. Validation : comme 4.1, avec `CutsceneAudioLifetimeSampleDataTests` et `TimedScreenSampleDataTests`. Docs : README touchés ; rôle de `Wait` et exemples JSON de `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md`, `data-driven-screens.md` et `architecture/cutscenes.md`. Commit : `refactor(samples): place the remaining cutscene actions with At`
- [ ] ⏳ 4.3 Convertir les 23 `Wait` des 9 démos C# (M ; D2) : `CameraOccluderDemo`, `CameraShakeDemo`, `CutsceneCameraShotDemo`, `RenderGroupTintDemo`, `EntityTransformTrackDemo`, `CutsceneEntityPresenceDemo`, `CutsceneManualClockDemo.PlacementCut`, `CutsceneGesturesDemo`, `CutsceneRolesDemo`. Les 6 `Wait` de fin des démos restent. Validation : build des deux solutions, chaque démo lancée une fois, mêmes événements au même moment. Docs : `demos-and-samples.md` et `demos-check-notes.md` si une ligne change. Commit : `refactor(demos): place the cutscene actions with At`

## 5. Fin

- [ ] ⏳ 5.1 Valider l'ensemble (S). Les deux solutions, suite complète par groupes sous le chien de garde, `openspec validate restrict-cutscene-wait-to-endings --strict`, `python -I Tools/check_docs.py --strict`, revue indépendante du code et des documents. Essai de l'auteur ci-dessous ; 🧪 tant qu'il manque. Commit : `docs(openspec): record the validation of the cutscene wait change`

### Essai de l'auteur (5 minutes, sur une copie de `SpriteCutsceneSample`)

1. Ouvrir `stagger.cutscene`, choisir le `Wait` de la fin et ajouter un `FadeScreen` : la ligne d'état annonce un `Wait` devant une action.
2. Choisir ce `Wait`, cliquer `Convert to At`, puis Ctrl+Z et Ctrl+Y.
3. Glisser le `FadeScreen` dans la timeline : le délai de l'`At` change.
4. Dans une `Sequence`, choisir une action suivie d'une autre et ajouter un `Wait` : lire le message de refus.
5. Ouvrir une cutscene avec beaucoup de `Wait`, convertir toute la cutscene, lire l'arbre, puis annuler une fois.

À dire : le signal est-il assez visible sans gêner, et le délai se règle-t-il facilement sans la barre du `Wait` ?
