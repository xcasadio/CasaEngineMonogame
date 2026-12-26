# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Builds** : les deux solutions, sans erreur, à chaque tâche qui touche du code. Aucun MCP `casa-editor` ouvert sur ce worktree : il verrouille des DLL.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Tests graphiques en série. Suite complète en 5.2 seulement.
- **Documentation** : dans le commit de la tâche, avec `README.md` et `docs/documentation-coverage.md`.
- Processus lancés pour un essai : arrêtés par leur numéro, jamais par leur nom.

## Voies et dépendances

| Voie | Tâches | Attend |
|---|---|---|
| Serveur | 1.1, 1.2, puis 2.1, 2.2 | fusion d'`integration/audit-majors` |
| Erreurs | 3.1 | fusion d'`integration/audit-majors` |
| Comparaison | 4.1, puis 4.2 | rien pour 4.1 ; 2.2 pour 4.2 |
| Constat | 4.3 | 2.2, 3.1 |
| Fin | 5.1, 5.2 | tout |

1.1, 3.1 et 4.1 peuvent avancer en même temps. 4.1 naît dans `CasaEngine.Remote` si 1.1 est faite, sinon dans `T/Internal` et 4.2 la déplace.

## 1. Serveur partagé

- [x] ✅ 1.1 Créer `CasaEngine.Remote` et y déplacer le serveur, la file, le registre et `debug.*`, sans rien changer au comportement (M ; D1). Pas de test rouge possible pour un déplacement : les tests de `CasaEngine.Tests/Editor/Remote/` passent, seuls leurs noms de types changent. Validation : essai réel par la CLI et le MCP sur une copie de projet, même liste de commandes qu'avant. Docs : ADR-0504, `overview.md`, `remote-control-and-automation.md`. Commit : `refactor(remote): share the remote server outside the editor`
  - Fait le 2026-12-25 : 654 tests de l'accès distant et des gestes verts, noms de types et construction du répartiteur changés (le gardien des gestes devient `EditorPointerGestureGuard`). L'interface partagée `IDebugRemoteHost` ne porte pour l'instant que `DebugTools` ; les autres membres de D1 arrivent avec les tâches qui les lisent. `EditorDebugToolState` est supprimé.
- [x] ✅ 1.2 Ajouter le genre à la découverte et `--target` à la CLI et au MCP (S ; D2). Test rouge : `RemoteProtocolTests.cs`, `CasaEditorCliTests.cs`, `EditorMcpServerTests.cs` : fiche sans genre lue comme un éditeur, jeu plus récent non choisi, deux jeux refusés avec leur liste. Docs : `editor-remote-control.md`. Commit : `feat(remote): name the target of a remote command`
  - Fait le 2026-12-25 : 623 tests de l'accès distant verts. Le verbe `editors` est remplacé par `targets`, sans alias (pas d'[Obsolete]). Les entrées `casa-game` des fichiers MCP viennent avec 2.1.

## 2. Jeu seul

- [x] ✅ 2.1 Ouvrir l'accès dans le launcher par `CASAENGINE_DEBUG_REMOTE` (M ; D3). Test rouge : `GameRemoteHostTests.cs` avec `HeadlessGameRig` : rien sans la variable, `debug.*` servies en marche et en pause, trois avances, fiche retirée à la fin. Compléter `Tools/publish-launcher.sh` : ni DLL ni tuyau. Validation : essai réel sur `VideoSample`, jeu arrêté par son numéro. Docs : guide `debug-tools.md` du moteur, `application-and-game-loop.md`, entrées `casa-game` de `.mcp.json` et `.vscode/mcp.json`. Commit : `feat(launcher): reach the debug tools of a running game`
  - Fait le 2026-12-25 : `GameRemoteHostTests` 6 sur 6 (écrits avant le code, non lancés en rouge : ils ne compilaient pas sans le type) ; les deux solutions compilent ; essai réel sur une copie de `VideoSample`, pause et avance de trois images par la CLI, lecture par le MCP `--target game`, fiche retirée à la fermeture de la fenêtre ; `Tools/publish-launcher.sh` passe (aucune DLL d'accès distant, aucun tuyau).
- [x] ✅ 2.2 Ajouter `capture.game` et `logs.read` au jeu (M ; D4). Test rouge : `[GpuFact]`, image égale au back buffer, menu absent puis présent sur demande, état du `GraphicsDevice` rendu ; `DebugLogBufferTests.cs`, tampon plein et lignes perdues annoncées. Validation : image reçue par le MCP. Docs : guide, `remote-control-and-automation.md`. Commit : `feat(remote): read the picture and the log of a running game`
  - Fait le 2026-12-25 : `GameCaptureGpuTests` (vrai appareil : image égale au back buffer, menu absent puis présent, état rendu) et `DebugLogBufferTests` verts ; sur une copie de `VideoSample`, image reçue par le MCP `--target game` et journal lu. Les deux commandes sont celles d'un jeu seul : l'éditeur garde les siennes ; la capture de l'éditeur pour le constat vient avec 4.3, comme les membres `RequestCapture` et `ReadLogs` de `IDebugRemoteHost`.

## 3. Erreurs

- [x] ✅ 3.1 Ajouter `errors.*`, `RequestPause` et rendre `Logs` sûr entre fils (M ; D5). Test rouge : `ErrorPauseToolsTests.cs` : arrêt avant l'image suivante, erreur d'un autre fil, même message ignoré après reprise, message différent, décoché par défaut, raison d'un script, outils éteints sans effet ; `LogsTests.cs`, ajout et retrait pendant l'écriture. Ajouter le type à `Tools/publish-launcher.sh`. Docs : ADR-0505, guide. Commit : `feat(debug): pause a game on its first error`
  - Fait le 2026-12-25, avant la fusion d'`integration/audit-majors` : aucun de ses fichiers n'est touché (`git diff --name-only`), la pause passe par `SimulationClock` au lieu de `CasaEngineGame.cs`. `ErrorPauseToolsTests` et `LogsTests` verts ; la répétition et la fin de session tombent quand leur code est retiré ; les deux solutions et `CasaEngine` sans les outils compilent ; la publication n'a pas été relancée.

## 4. Constat et comparaison

- [x] ✅ 4.1 Ajouter `ImageComparison` (S ; D7). Test rouge : `ImageComparisonTests.cs` : identiques, écart sous puis au-dessus de la tolérance, objet déplacé avec son rectangle, tailles différentes, image de différence. Docs : aucune avant 4.2. Commit : `feat(debug): compare two pictures with a tolerance`
  - Fait le 2026-12-25 : `ImageComparisonTests`, rouge à la compilation (types absents), puis 13 sur 13 ; les deux solutions et `CasaEngine` sans les outils compilent. La fonction est dans `CasaEngine/Framework/DebugTools/Internal/ImageComparison.cs`, faute de `CasaEngine.Remote` : la tâche 4.2 la déplace. Les quatre canaux comptent, l'alpha compris.
- [x] ✅ 4.2 Ajouter `capture.compare` au jeu et à l'éditeur (S ; D7). Test rouge : `CaptureCompareCommandTests.cs` : résultat, chemin réseau refusé, fichier trop grand ou illisible nommé, cartes différentes signalées, écriture dans le seul dossier prévu. Docs : guide, `editor-remote-control.md`, image de différence. Commit : `feat(remote): compare two captures`
  - Fait le 2026-12-25 : `CaptureCompareCommandTests` et `ImageComparisonTests` (déplacés) verts ; la commande est servie par l'éditeur (67 commandes) et par le jeu ; `ImageComparison` est dans `CasaEngine.Remote`, l'image de différence est écrite par `PngWriter`, sans appareil graphique. Essai réel sur une copie de `VideoSample` : la zone de la courbe d'images est signalée. La capture de l'éditeur écrit sa carte à côté, non essayé à l'écran.
- [x] ✅ 4.3 Ajouter `debug.report` au jeu et à l'éditeur (M ; D6). Test rouge : `DebugReportTests.cs` : même numéro d'image partout, outils ajoutés par un jeu compris, outil qui lève signalé sans perdre le reste, journal coupé sous 1 Mo, monde absent. Docs : guide. Commit : `feat(remote): report the state of a game in one command`
  - Fait le 2026-12-25 : `DebugReportTests` et le constat d'un jeu sur vrai appareil (dans `GameCaptureGpuTests`) verts ; les deux solutions compilent. La commande est servie par le jeu et par l'éditeur (68 commandes) ; l'interface `IRemoteReportSource` porte le monde, l'image et le journal. Une image absente n'annule pas le constat (`picture_error`). Dans l'éditeur, le constat n'a pas été essayé à l'écran.

## 5. Démo et validation

- [ ] 🧪 5.1 Ajouter à `DebugToolsDemo` une erreur à la demande, et écrire dans le guide une séance complète d'un agent (S). Test rouge : `DebugToolsDemoTests.cs`, l'action part avec la démo. Validation : la séance du guide rejouée telle quelle. Docs : guide, `demos-and-samples.md`. Commit : `feat(demos): raise an error on demand in the debug tools demo`
  - Fait le 2026-12-25 : action `demo.error`, `DebugToolsDemoTests` vert, séance du guide rejouée telle quelle sur une copie de `VideoSample` (toutes les commandes en code 0). Reste à voir à l'écran : `errors.pause` coché puis `demo.error` dans le menu de la démo (essai E2).
- [ ] ⏳ 5.2 Validation finale : builds ; suite complète par groupes sous le chien de garde, graphiques en série, aucun autre `testhost` ; `Tools/publish-launcher.sh` ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture par un agent indépendant, sécurité de l'accès comprise ; documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the standalone debug remote`
  - Validation technique le 2026-12-26 à `46ade18d5` (MGUI `68e40592`) : build des deux solutions et de `CasaEngine.Tests` sans erreur ; `CasaEngine.csproj` avec `-p:CasaEngineDebugTools=false` dans un dossier à part, 0 erreur ; suite complète du moteur par groupes sous le chien de garde, sans autre `testhost`, 21113 tests sur 21113, `Diagnostics` vide ; tests MGUI non relancés, MGUI inchangé ; `Tools/publish-launcher.sh` réussi sur `VideoSample` ; `openspec validate --all` 65 sur 65 ; `bash Tools/check-docs.sh --strict` 0 violation. La relecture indépendante du code et des documents n'est pas attestée ici et les essais à l'écran de l'auteur restent à faire : la case n'est pas cochée.

## Essais à l'écran de l'auteur, en une fois

- **E1** Jeu lancé avec la variable : pause, avance et caméra libre depuis la ligne de commande.
- **E2** `errors.pause` coché, erreur de la démo : le jeu se fige et le message est clair.
- **E3** Constat lu dans son dossier : l'image et les valeurs correspondent à l'écran.

## Workflow follow-up

- Archiver après la fusion et les essais, avec `openspec-archive-change`.
