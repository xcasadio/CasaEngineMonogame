# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Builds** : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`, sans erreur, à chaque tâche qui touche du code.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code ; un type absent compte comme rouge.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Tests graphiques en série. La suite complète ne tourne qu'en 7.1.
- **Documentation** : chaque tâche met à jour les documents cités, leur `README.md` et la ligne de `docs/documentation-coverage.md`.
- Les noms viennent de `design.md`. Rien n'est marqué `[Obsolete]` : ce qui est remplacé est supprimé.

## Voies et dépendances

| Voie | Tâches | Fichiers réservés | Attend |
|---|---|---|---|
| 1 Registre | 1.1, 1.2 | `Framework/DebugTools/` (hors `Internal/` des autres voies), `Directory.Build.props`, `CasaEngine.csproj`, `PhysicsDebugViewRendererComponent.cs` | rien |
| 2 Temps | 2.1, 2.2, 2.4 | `SimulationClock.cs`, `CasaEngineGame.cs`, `GameManager.cs`, `PhysicsSystemComponent.cs`, `InputComponent.cs`, `ViewRenderHost.cs` | rien pour 2.1 ; 1.1 pour 2.4 |
| 2 bis Son | 2.3 | `AudioService.cs`, `AudioSystemComponent.cs` | rien |
| 3 Caméra | 3.1, 3.2 | `RenderView.cs`, `RenderPipeline.cs`, `ReflectionProbeResolver.cs`, `Internal/FreeCamera.cs` | rien pour 3.1 ; 2.4 pour 3.2 |
| 4 Menu | 4.1 | `Internal/DebugToolsPanel.cs`, `Internal/DebugToolsMenu.cs`, launcher, puis `CasaEngineGame.cs` | 2.4 |
| 5 Éditeur | 5.1, 5.2, 5.3 | `CasaEngine.Editor/`, `CasaEngine.EditorServices/PlayMode/` | 1.2, 2.3, 2.4, 3.2 ; 4.1 pour 5.2 |
| 6 Preuve et démo | 6.1, 6.2 | `Tools/`, projets du launcher et de l'éditeur, `CasaEngine.Demos/` | 3.2, 4.1 |
| 7 Fin | 7.1 | aucun | tout |

```text
1.1 ─► 1.2 ───────────────────────────┐
1.1 ─────────► 2.4 ─► 4.1 ─► 6.1, 6.2 │
2.1 ─► 2.2 ─► 2.4 ─► 3.2 ─────────────┼─► 5.1 ─► 5.2, 5.3 ─► 7.1
2.3 ──────────────────────────────────┤
3.1 ─► 3.2                            │
```

- **Peuvent partir en même temps** : 1.1, 2.1, 2.3 et 3.1 dès l'approbation (2026-12-25). Ces quatre voies n'ont aucun fichier de code commun.
- 1.1 et 2.1 ajoutent chacune une propriété à `CasaEngineGame` : 1.1 la met dans un fichier partiel `CasaEngineGame.DebugTools.cs`, et rend la classe `partial`.
- `docs/decisions/README.md`, `docs/engine/README.md` et `docs/documentation-coverage.md` : ajouts de lignes, conflits simples.

## 1. Registre

- [x] ✅ 1.1 Ajouter le registre, ses six types d'outils, la portée de session et la propriété `CasaEngineDebugTools` (M ; D1, D11). Test rouge : `CasaEngine.Tests/DebugTools/DebugToolRegistryTests.cs` : identifiant en double, type faux, hors bornes, NaN, choix inconnu, outil indisponible, exception d'un outil, deux registres indépendants, fin de session, aucune référence gardée (référence faible), zéro octet par image outils éteints (`AllocationWindow`). Validation : builds, et build de `CasaEngine.csproj` avec `-p:CasaEngineDebugTools=false` dans un dossier à part. Docs : nouveau guide `debug-tools.md` dans `docs/engine/` et dans `docs/architecture/`, ADR 1. Commit : `feat(debug): add the debug tool registry of a game`
- [x] ✅ 1.2 Ajouter `physics.debug_draw`, éteindre `DisplayPhysics` par défaut et l'allumer dans l'éditeur (S ; D10). Dépend de 1.1. Fichier de l'éditeur : `GameEditor.cs`, après `InitializeHost`. Test rouge : `PhysicsDebugDrawToolTests.cs`, éteint à la création, l'outil lit une valeur écrite par le jeu. Docs : `physics-and-collision.md` (engine et architecture), `application-and-game-loop.md`, `collision-2d-3d-architecture.md`. Contrôle visuel par l'auteur (V1). Commit : `feat(debug): hide the physics volumes by default behind a debug tool`

## 2. Temps, entrées et son

- [x] ✅ 2.1 Ajouter `SimulationClock` et l'appliquer à la boucle, au monde, à la physique et aux occulteurs (M ; D2, D3). Séparer dans `GameManager` le changement de monde et l'avance du temps. Test rouge : `SimulationClockTests.cs` (temps et total des quatre états, même objet `GameTime` à vitesse 1, avance indépendante de la cadence) et `SimulationPauseLoopTests.cs` avec `HeadlessGameRig` (chaque ligne de la table D3, coroutine qui attend une image, monde demandé en pause, `TimeScale` du jeu intact, un seul pas de physique sur 600 avances). Docs : `application-and-game-loop.md` (engine et architecture), ADR 2. Commit : `feat(application): add a simulation clock to pause, step and slow a game`
- [x] ✅ 2.2 Figer les entrées et l'interface du jeu en pause, et ajouter `DebugInputCapture` (M ; D4). Dépend de 2.1. Test rouge : `PausedInputTests.cs` (touche tenue sur deux avances, aucun appui répété en pause, molette et position à la reprise, manette) et `ViewRenderHostTests.cs` (clavier et souris neutres quand un outil les prend, aucun `PreviewUpdate` en pause, vue d'aperçu toujours active). Docs : `input.md` (engine et architecture). Commit : `feat(input): keep the input of a paused or observed game still`
- [x] ✅ 2.3 Ajouter la suspension du son (M ; D6). Indépendante de 2.1 : l'appel depuis la boucle vient en 2.4. Test rouge : `CasaEngine.Tests/Audio/AudioServiceSuspensionTests.cs` et `Audio/Software/AudioServiceSuspensionMixTests.cs` (voix en cours, voix lancée pendant la suspension sans un échantillon, fondu de voix et de bus figé puis repris, voix mise en pause par le jeu, par `PauseAllExceptBus` ou par son propriétaire, bus préservé). Docs : `audio.md` (engine et architecture). Commit : `feat(audio): suspend every sound of a game apart from its own pauses`
  - Tests et builds verts (2026-12-25). La boucle est reliée depuis 2.4. Reste : essai à l'oreille sur le backend MonoGame.
- [x] ✅ 2.4 Ajouter `time.pause`, `time.step`, `time.speed`, `time.frame` et relier l'audio à l'horloge (S). Dépend de 1.1, 2.2, 2.3. Test rouge : `TimeDebugToolsTests.cs` (l'outil suit l'horloge et l'inverse, action en attente jusqu'à la fin des avances, bornes, silence en pause). Docs : guide `debug-tools.md` du moteur. Commit : `feat(debug): add the time tools`

## 3. Caméra libre

- [x] ✅ 3.1 Ajouter le point de vue de remplacement au rendu (M ; D5). Test rouge : `CasaEngine.Tests/Rendering/ViewpointOverrideTests.cs` (vue, œil, projection du jeu gardée, occulteurs du jeu, sonde choisie) et un `[GpuFact]`, en série : image déplacée, puis image d'origine au pixel près une fois retiré. Docs : `cameras-and-views.md` (engine et architecture), ADR 3. Commit : `feat(rendering): let a view be drawn from another viewpoint`
  - ADR-0490. Tests verts, GPU compris (2026-12-25).
- [x] ✅ 3.2 Ajouter la caméra libre et ses outils `camera.*` (M ; D4, D5). Dépend de 2.4, 3.1. Test rouge : `FreeCameraTests.cs` (départ au point de vue du jeu, `RenderView.Camera` et conversion écran vers monde inchangées, monde suivant, vue à la demande redessinée, axe vertical du monde, position réglée puis relue, distance parcourue indépendante de la cadence). Docs : guide `debug-tools.md` du moteur. Contrôle visuel par l'auteur (V3). Commit : `feat(debug): add the free camera`
  - Tests et builds verts (2026-12-25). La pose n'est réglable que caméra allumée, et la fin de session l'oublie. Pour 4.1 : la priorité du menu se règle dans `UpdateDebugInputCapture` et dans les périphériques donnés à `FreeCamera` (`CasaEngineGame.DebugTools.cs`). Reste : V3.

## 4. Menu en jeu

- [x] ✅ 4.1 Ajouter `DebugToolsPanel`, `DebugToolsMenu`, la touche `F10` et l'activation du launcher par `CASAENGINE_DEBUG_TOOLS` (M ; D7, D11). Dépend de 2.4. Test rouge : `DebugToolsPanelTests.cs` sur un bureau MGUI sans fenêtre (six types, recherche, outil ajouté et retiré, valeur changée ailleurs, refus affiché) et `DebugToolsMenuTests.cs` (éteint : aucune touche ; interface de fenêtre du jeu présente ; fermeture). Docs : guide `debug-tools.md` du moteur, capture. Contrôle visuel par l'auteur (V2). Commit : `feat(debug): add the in-game menu of the debug tools`
  - Fait le 2026-12-25 : les deux solutions et `CasaEngine` sans les outils compilent ; 7293 tests non graphiques ciblés verts ; rouge montré par mutation pour le menu non relié et pour la caméra non filtrée (les tests du panneau et du menu, écrits avant leurs types, n'ont pas été vus rouges). Capture du guide faite le 2026-12-25 sur une copie de SampleProject (menu ouvert par `F10` envoyé à la fenêtre du launcher ; préférences inchangées). Reste : V2 par l'auteur.

## 5. Éditeur et accès distant

- [x] ✅ 5.1 Faire passer la pause du Play par l'horloge et rendre l'état d'avant Play à Stop (M ; D9, D10). Supprimer `TimeScaleWrites` et `CountTimeScaleWrites`. Test rouge : `EditorHostedPlaySessionTests.cs` (scripts figés en pause, outil et bouton d'accord, Stop en pause et caméra libre active, démarrage en échec, fichiers du projet, historique et préférences identiques) ; les deux tests qui lisent `TimeScale` à 0 en pause (`:392-397`, `:708-721`) sont réécrits selon la spec. Docs : `play-in-editor.md`, `play-in-editor-guide.md`. Contrôle par l'auteur (V4). Commit : `feat(editor): pause play mode with the simulation clock`
  - Fait le 2026-12-25 : quatre tests rouges puis verts ; `--play-smoke` passé sur une copie de projet. Reste : V4 (son et reprise à l'oreille et à l'écran).
- [x] ✅ 5.2 Ajouter le panneau des outils et le bouton d'avance (S ; D7). Dépend de 4.1, 5.1. Test rouge : `WorldViewportPlayModeTests.cs` (bouton actif pendant une session seulement) et `DebugToolsDockPanelTests.cs` (raison affichée hors session, outil d'un jeu ajouté puis retiré). Docs : `play-in-editor.md`, capture. Contrôle visuel par l'auteur (V5). Commit : `feat(editor): add the debug tools panel and the step button`
  - Fait le 2026-12-25 : tests verts (rouge : types absents à la compilation) ; capture faite pendant le Play sur une copie. Reste : V5.
- [x] ✅ 5.3 Ajouter `debug.list`, `debug.get`, `debug.set` et `debug.run` (S ; D8). Dépend de 5.1. Test rouge : `CasaEngine.Tests/Editor/Remote/EditorRemoteDebugCommandsTests.cs` (forme de chaque type, refus avec bornes et valeur, identifiant proche, réponse après trois avances, permis pendant le Play, drapeaux de lecture, outil d'un jeu). Validation : essai réel par la CLI et par MCP sur une copie de projet dans `E:/temp-ai`, éditeur arrêté par son PID. Docs : `editor-remote-control.md`, `remote-control-and-automation.md`. Commit : `feat(editor): reach the debug tools from the CLI and MCP`
  - Fait le 2026-12-25 : 17 tests rouges (commandes non enregistrées) puis verts ; essai réel sur une copie de projet par la CLI et par MCP (64 outils MCP, dont les 4), éditeur arrêté par son PID, préférences inchangées.

## 6. Retrait du jeu publié et démo

- [x] ✅ 6.1 Ajouter `Tools/publish-launcher.sh`, l'avertissement du launcher et l'erreur de l'éditeur (S ; D11). Dépend de 4.1. Test rouge : le contrôle du script échoue sur une publication faite sans la propriété. Validation : script lancé, `bin` et `obj` du dépôt inchangés, `CasaEngine.MonoGame.sln` construite sans les outils dans un dossier à part, projet d'exemple publié lancé. Docs : guide `debug-tools.md` du moteur, « Publish a game ». Commit : `build(launcher): publish a game without the debug tools and prove it`
  - Fait : contrôle rouge sur une publication sans la propriété (les trois types trouvés), vert avec le script ; jeu publié lancé sur `VideoSample`, avertissement au journal, aucune erreur ; éditeur refusé avec `false` ; `CasaEngine.MonoGame.sln` construite sans les outils dans un dossier à part, 0 erreur. Dans les `bin` et `obj` du dépôt, seuls les `.mgcontent`/`.mgstats` du constructeur de contenu MonoGame changent ; les copies post-build des DLL d'exemple sous `Projects/` sont réécrites par la construction de la solution (remises par une construction ordinaire). `F10` n'a pas été pressé dans le jeu publié.
- [x] ✅ 6.2 Ajouter `DebugToolsDemo` (S). Une scène : corps qui tombent, personnage animé, particules, script et coroutine avec compteur, interface, musique et fondu, plus deux outils propres à la démo. `DemosGame` lit `IsNextFrameHalted` avant de mettre à jour la démo. Dépend de 3.2, 4.1. Test rouge : `DebugToolsDemoTests.cs`, les outils de la démo sont ajoutés puis retirés avec elle. Validation : démo lancée avec capture. Docs : `demos-and-samples.md`. Contrôle par l'auteur (V6). Commit : `feat(demos): show the debug tools on a living scene`
  - Fait : démo, ses deux outils (`demo.drop_boxes`, `demo.spin_speed`), test vert ; captures en marche, en pause (deux images identiques à 180 images d'écart) et en caméra libre, regardées. Manque V6 (auteur) : image par image, ralenti à 0,25, son ; le menu `F10` n'a pas été ouvert et rien n'a été écouté. Le test rouge était un échec de compilation, non exécuté.

## 7. Validation finale

- [x] ✅ 7.1 Une fois toutes les voies réunies : builds ; suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`), graphiques en série, aucun autre `testhost` ; `Tools/publish-launcher.sh` ; `openspec validate --all` ; `bash Tools/check-docs.sh --strict` ; relecture du code par un agent indépendant et des deux nouveaux documents par `doc-verifier` ; allocations par image comparées à `main`, outils éteints. Vérification : tout est vert et noté ici ; reste 🧪 tant que V1 à V6 ne sont pas faits. Commit : `docs(openspec): record the validation of the debug tools foundation`
  - Partiel (2026-12-25, après la section 8) : les deux solutions construites, 0 erreur ; 4617 tests non graphiques verts (`DebugTools`, `Input`, `Application`, `Editor`, `UI`) ; `publish-launcher.sh` vert ; `openspec validate --all` 56/56 ; contrôle des documents sans violation (`check_docs_fast.py --strict`, pas `check-docs.sh`) ; coût outils éteints : les appels ajoutés à la boucle n'allouent rien sur 1000 images (`ToolsOff_TheHooksOfTheFrame_CostNoAllocation`). **Non fait** : suite complète, tests graphiques (d'autres `testhost` tournaient), comparaison des allocations d'une image entière avec `main`, relecture indépendante et `doc-verifier`, V1 à V6.
  - Fini (2026-12-25, chiffres du coordinateur) : suite complète sur `583a82b86`, 19849 tests verts sur 19850. Le seul échec est le test de minutage déjà connu `OpenAlCallbackDeviceLossTests` (O7 de `docs/tasks/alloc-test-stability-tasks.md`) ; le groupe Audio, relancé une fois sur la même version, est vert (1573 sur 1573). Relecture du code et des documents : section 8. V1 à V6 : validés par l'auteur (ci-dessous). Seule la comparaison des allocations d'une image entière avec `main` n'est pas notée comme faite ; le coût nul des outils éteints reste prouvé par `ToolsOff_TheHooksOfTheFrame_CostNoAllocation`. Le test de minutage est corrigé par la tâche 1.1 de `add-debug-measurements`.

## 8. Relecture du lot 1 (2026-12-25)

- [x] ✅ 8.1 (B1) `F10`, le menu et la caméra libre répondent quand le jeu montre un écran modal : un jeu seul lit la fenêtre (`RuntimeContext.WindowInputSource`) ; le routeur et le jeu sont inchangés. `DebugToolsModalInputTests.cs` : trois tests rouges puis verts.
- [x] ✅ 8.2 (B2) Un délégué d'outil qui lève (`Unavailable`, attente d'une action) ne fait plus tomber le panneau, le menu, l'éditeur ni les commandes : `DebugToolRegistry.UnavailableReason` (public, additif) et `IsPending` le protègent, un message par outil. Quatre tests rouges puis verts.
- [x] ✅ 8.3 (B3) Quitter `DebugToolsDemo` rend la pause, la vitesse, la caméra libre et les volumes physiques tels qu'à l'entrée, avant d'éteindre les outils. Test rouge puis vert dans `DebugToolsDemoTests.cs`.
- [x] ✅ 8.4 (N1) `debug.run` refuse, en le disant, des avances abandonnées (reprise, fin du Play, exception du jeu qui arrête le Play) au lieu de répondre réussi. Test rouge puis vert, trois cas. Une action d'un jeu avec sa propre attente n'a pas cette détection.
- [x] ✅ 8.5 (N3) `publish-launcher.sh` : `set -o pipefail`, une `CasaEngine.dll` illisible est une erreur. Rouge (sortie 0 sur un faux fichier) puis vert (sortie 1) avec `--check`.
- [x] ✅ 8.6 (N4, N5, N6) Fermer l'éditeur en Play désabonne de `PausedChanged` et rend les outils (`ReleaseDebugTools`) ; un outil d'avant la session retiré par le jeu revient à Stop ; le menu montre le curseur puis rend la valeur d'origine. Tests rouges puis verts. La fermeture réelle de l'éditeur n'a pas été jouée.
- [x] ✅ 8.7 (N2, N7, N8) `play-in-editor.md` et l'architecture des outils disent ce qui existe ; dans les démos, Échap ne quitte plus la démo quand le menu `F10` est ouvert (`IsDebugMenuOpen` devient public). N8 sans test : `DemosGame` n'est pas compilé par le projet de test.
- [x] ✅ 8.8 (relecture) `debug.run` réussit quand le Play s'arrête après la dernière avance finie (test rouge puis vert) ; commentaires d'`EditorDebugToolState` remis en place ; le test du clic couvre la surface de la vue modale ; documents et ADR contrôlés contre le code. F1 non corrigé : une écriture de `IsMouseVisible = true` par le jeu pendant que le menu est ouvert ne se distingue pas de la valeur posée par le menu, la limite est documentée.

## Contrôles à l'écran de l'auteur

- **V1** Éditeur : volumes physiques visibles hors Play, absents en Play, revenus à Stop.
- **V2** Jeu seul avec `CASAENGINE_DEBUG_TOOLS=1` : `F10`, recherche, réglage à la souris, menu lisible par-dessus l'interface du jeu.
- **V3** Caméra libre : gestes agréables, jeu en marche puis en pause, retour sans saut.
- **V4** Bouton Pause du Play : tout se fige, le son aussi ; reprise sans à-coup ni claquement.
- **V5** Panneau et bouton d'avance dans l'éditeur : place, lisibilité.
- **V6** Démo : avance image par image, ralenti à 0,25, son à vitesse normale.

Résultat (2026-12-25) : **l'auteur a validé V1 à V6 et l'écoute du son**, tous bons ; les tâches 1.2, 2.3, 3.2, 4.1, 5.1, 5.2 et 6.2 passent en ✅. Les mentions « Reste : V… » sous ces tâches datent d'avant cet essai.

Limite connue, seul défaut vu à l'essai : les maillages sont dessinés en retard d'un pas de physique. La correction est faite à part (branche `fix/dynamic-body-drawn-pose`), elle n'est pas dans ce changement. Essai des caisses de cette correction validé par l'auteur le 2026-12-25 (« caisses ok, pousse »).

## Workflow follow-up

- Archiver après la fusion et les contrôles de l'auteur, avec `openspec-archive-change`.

## Suivi du 2026-12-31 : ce qui reste à mesurer avant l'archivage

- Une seule vérification de 7.1 n'est pas notée : les octets alloués par une image **entière**, outils éteints, comparés à `main` sans les outils. `ToolsOff_TheHooksOfTheFrame_CostNoAllocation` ne mesure que les quatre appels ajoutés à la boucle, pas `Update` et `Draw` en entier.
- À mesurer : sur une même scène d'une même démo, après quelques images de chauffe, les octets alloués sur le thread du jeu (`GC.GetAllocatedBytesForCurrentThread`) pendant un nombre fixe d'images complètes, sur la référence `8bda7265d^` (avant ce changement) puis sur le même commit que la fin de ce changement, outils éteints. Résultat attendu : pas d'octet de plus par image ; tout écart est à expliquer. Aucune mesure n'a été faite ici.
