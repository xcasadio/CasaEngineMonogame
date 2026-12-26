# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Builds** : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`, sans erreur, à chaque tâche qui touche du code. Pour les tâches 2.x à 5.x, aussi `CasaEngine.csproj` avec `-p:CasaEngineDebugTools=false`, dans un dossier à part.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Tests graphiques en série. Suite complète en 6.2 seulement.
- **Documentation** : dans le commit de la tâche, avec `README.md` et `docs/documentation-coverage.md`.

## Voies et dépendances

| Voie | Tâches | Attend |
|---|---|---|
| Test audio | 1.1 | rien |
| Mesure | 2.1, puis 2.2 | 2.2 : fusion d'`integration/audit-majors` et de `fix/dynamic-body-drawn-pose` |
| Outils | 3.1, puis 3.2 et 4.1 | 2.2 |
| Carte graphique | 5.1, puis 5.2 | rien pour 5.1 ; 3.1 pour 5.2 |
| Fin | 6.1, 6.2 | tout |

1.1, 2.1 et 5.1 peuvent partir en même temps. 3.2 et 4.1 aussi, une fois 3.1 faite.

## 1. Test insensible à la charge

- [x] ✅ 1.1 Rendre `OpenAlCallbackDeviceLossTests` indépendant de l'horloge (S ; D7). Fichier : ce test seulement. Test rouge par mutation : sans l'appel à `Drain`, le test échoue ; avec lui, chaque commande au-delà de la capacité passe en un seul nouvel essai, aucune n'est perdue, la sortie reste disponible. Garder un essai avec un second fil qui vérifie seulement que toutes les commandes passent, sans borne de durée. Validation : classe lancée 50 fois avec tous les cœurs occupés, au plus une minute, 0 échec ; groupe `Audio`. Docs : note de fin sous O7 dans `docs/tasks/alloc-test-stability-tasks.md`. Commit : `test(audio): prove the device loss drain without a clock`
  - Fait le 2026-12-25 : deux essais. Rouge par mutation, les deux fois « Command 4095 needed 30 new attempts » : `OpenAlCallbackFeeder.Drain` du moteur neutralisé (les deux essais rouges), puis l'appel à `Drain` retiré de la sortie de test (l'essai à un fil rouge). Cinquante répétitions des deux essais (théorie temporaire, non committée), 52 sur 52 en 105 s, les 24 cœurs occupés pendant les 60 premières secondes seulement. Groupe `Audio` non graphique : 1574 sur 1574.

## 2. Mesure

- [x] ✅ 2.1 Ajouter `FrameProfiler` et `FrameRecorder` (M ; D1). Test rouge : `FrameRecorderTests.cs`, horloge de test : étapes imbriquées, temps propre, nombre d'appels, image avec étape ouverte écartée, dépassement compté, second fil ignoré, deux enregistreurs séparés, zéro octet éteint et allumé (`AllocationWindow`). Docs : ADR-0506, `docs/architecture/debug-tools.md`. Commit : `feat(debug): add the nested frame profiler`
  - Fait le 2026-12-25 : `FrameRecorderTests`, rouge à la compilation (types absents), puis 8 sur 8 ; `CasaEngine.csproj` sans les outils compile. Rien ne pose encore d'étape (2.2). Le coût de la mesure allumée, que `design.md` demande d'écrire dans le guide, reste à mesurer en 2.2 sur une vraie image.
- [x] ✅ 2.2 Poser les étapes dans la boucle, la physique et le rendu, et garder `ClearCpuMilliseconds` (M ; D1, D2). Test rouge : `RenderStatsTests.cs` et un `[GpuFact]`, le temps d'effacement est supérieur à 0 après une image ; `FrameProfilerStepsTests.cs`, une image de `HeadlessGameRig` donne les étapes attendues dans l'ordre. Docs : `docs/architecture/render-pipeline.md`. Commit : `feat(rendering): time the steps of a frame`
  - Fait le 2026-12-25 : rouge à la compilation (`CasaEngineGame.FrameRecorder` absent) ; le temps d'effacement rouge en remettant `Reset` après l'effacement, vert sinon. Étapes arrêtées d'après le code : voir `docs/architecture/debug-tools.md` (« Frame steps ») ; les scripts d'entité et les animations sont dans `entities`, faute d'étape par objet. Une image va du premier `Update` à la fin du `Draw`, pas à la présentation (un jeu hébergé ne présente pas). Coût de l'enregistrement : environ 60 ns par paire `Begin`/`End`, 4,5 contre 4,2 us pour 2000 rendus d'un monde vide ; à reporter dans le guide en 3.1. Test ajusté : `SsaoShaderCoverageTests` acceptait moins de 80 caractères entre la condition et l'appel.

## 3. Outils à l'écran

- [x] ✅ 3.1 Ajouter `perf.measure`, `perf.frame`, `perf.steps`, `perf.draws`, `perf.memory`, `perf.hitch_ms` et `perf.hitches` (M ; D2, D3). Test rouge : `MeasurementToolsTests.cs`, à-coup retenu avec son étape, script qui alloue visible, textes refaits quatre fois par seconde au plus ; `[GpuFact]`, menu ouvert ou fermé : même total pour le jeu. Ajouter `MeasurementTools` et `FrameRecorder` à `Tools/publish-launcher.sh`. Docs : guide `debug-tools.md` du moteur. Commit : `feat(debug): show time, draws and memory of a game`
  - Fait le 2026-12-25 : `MeasurementToolsTests` (7) rouge à la compilation puis vert, `MeasurementDrawsGpuTests` : même total pour le jeu, menu ouvert ou fermé. `perf.overlay` est la tâche 3.2. Le coût de la mesure est dans le guide. Le temps de travail va du premier `Update` à la fin du `Draw` ; les images par seconde comptent d'une image à la suivante.
- [ ] 🧪 3.2 Ajouter la courbe `perf.overlay` (S ; D3). Test rouge : `DebugOverlayTests`, le réglage du jeu n'est pas écrit, la courbe survit à un changement de monde, zéro octet par image une fois chaude. Docs : guide, capture. Essai à l'écran E1. Commit : `feat(debug): draw the frame time curve`
  - Fait le 2026-12-25 : `DebugOverlayCurveGpuTests` (courbe dessinée par-dessus le jeu, réglage des vues intact, courbe gardée après un changement de monde, zéro octet par image une fois chaude). Manquent la capture du guide et l'essai à l'écran E1.

## 4. Comparaison et export

- [x] ✅ 4.1 Ajouter `perf.period_seconds`, `perf.measure_a`, `perf.measure_b`, `perf.comparison`, `perf.export` et `perf.last_export` (M ; D4, D5). Test rouge : `MeasurementComparisonTests.cs`, séries fixées : écart réel, écart non prouvé, période invalidée ; export relu à l'identique, écrit dans le seul dossier de sortie, nombres écrits avec un point quelle que soit la langue du système. Validation : essai réel par la CLI sur une copie de projet dans `E:/temp-ai`. Docs : guide, `docs/editor/editor-remote-control.md`. Commit : `feat(debug): compare two settings and export the measures`
  - Essai réel par la CLI le 2026-12-25 sur une copie de `SpriteDrawOrderSample` dans `E:/temp-ai` : A et B mesurés, comparaison et fichiers CSV et JSON relus ; `%APPDATA%/CasaEngine` inchangé.

## 5. Carte graphique

- [x] ✅ 5.1 Essai jetable des horodatages OpenGL, hors du dépôt, selon les critères de D6 (S). Aucun test rouge : rien n'entre dans le moteur. Validation : chiffres de l'essai écrits sous cette tâche. En cas d'échec, passer 5.2 en « abandonnée ». Docs : ADR-0507. Commit : `docs(adr): record the GPU timer trial`
  - **Réussi** le 2026-12-25 sur la AMD Radeon RX 9060 XT (OpenGL 4.6.0, pilote 2026.11.23), programme jetable supprimé ensuite. Fonctions chargées par `SDL_GL_GetProcAddress` ; 476 résultats, tous 3 images plus tard, lus seulement une fois disponibles ; 0 erreur OpenGL. Passe légère puis lourde (100 puis 400 rectangles plein écran) : 1,260 ms puis 7,110 ms, pour des images de 1,573 et 7,537 ms (l'autre passe : 0,198 et 0,197 ms). 5.2 reste à faire.
- [x] ✅ 5.2 Seulement si 5.1 réussit : ajouter `perf.gpu` (M ; D6). Test rouge : `[GpuFact]`, une passe plus lourde coûte plus, aucune lecture bloquante, état OpenGL rendu ; carte sans la fonction : outil indisponible avec sa raison. Ajouter le type à `Tools/publish-launcher.sh`. Docs : guide. Commit : `feat(debug): time the render passes on the GPU`
  - Test `[GpuFact]` vert le 2026-12-25 (AMD Radeon RX 9060 XT) ; lecture de `perf.gpu` par la CLI dans l'éditeur sur une copie de `SpriteDrawOrderSample` (étapes `draw`, `clear`, `shadows` ; les vues de l'éditeur sont dessinées hors de l'image enregistrée), `%APPDATA%/CasaEngine` inchangé. Lecture dans un jeu lancé seul : avec la démo, tâche 6.1.

## 6. Démo et validation

- [x] 🧪 6.1 Ajouter à `DebugToolsDemo` une charge réglable, pour voir un à-coup et une comparaison (S). Test rouge : `DebugToolsDemoTests.cs`, l'outil part avec la démo. Docs : `docs/engine/demos-and-samples.md`. Essais E1 à E3. Commit : `feat(demos): give the debug tools demo an adjustable load`
  - Fait le 2026-12-25 : `demo.load_ms` (attente active dans le script du cube), outils `perf.measure` et `perf.overlay` rendus en quittant la démo ; `DebugToolsDemoTests` verts, solution compilée. Restent les essais à l'écran E1 à E3 dans la démo, dont la lecture de `perf.gpu` dans un jeu lancé seul.
- [ ] ⏳ 6.2 Validation finale : builds ; suite complète par groupes sous le chien de garde, graphiques en série, aucun autre `testhost` ; `Tools/publish-launcher.sh` ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture du code par un agent indépendant et des documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the debug measurements`
  - Validation technique le 2026-12-26 à `46ade18d5` (MGUI `68e40592`) : build des deux solutions et de `CasaEngine.Tests` sans erreur ; `CasaEngine.csproj` avec `-p:CasaEngineDebugTools=false` dans un dossier à part, 0 erreur ; suite complète du moteur par groupes sous le chien de garde, sans autre `testhost`, 21113 tests sur 21113, `Diagnostics` vide ; tests MGUI non relancés, MGUI inchangé ; `Tools/publish-launcher.sh` réussi sur `VideoSample` ; `openspec validate --all` 65 sur 65 ; `bash Tools/check-docs.sh --strict` 0 violation. La relecture indépendante du code et des documents n'est pas attestée ici et les essais à l'écran de l'auteur restent à faire : la case n'est pas cochée.

## Essais à l'écran de l'auteur, en une fois

- **E1** Courbe lisible par-dessus le jeu, sans gêner.
- **E2** Charge de la démo montée : l'à-coup apparaît avec la bonne étape.
- **E3** Mesure A, changement, mesure B : la conclusion est claire à lire.

## Workflow follow-up

- Archiver après la fusion et les essais, avec `openspec-archive-change`.
