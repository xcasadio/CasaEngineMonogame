# Plan agent IA — Caméra posée au pas d'une séquence, piste choisie par l'action, quart de tour de `MoveBy`

Plan approuvé par l'auteur le 2026-12-14 : « Oui, P1 à P10 = (a) ». Les numéros d'ADR sont réservés par le coordinateur le 2026-12-14 : ADR-0325, ADR-0326 et ADR-0327, `Proposed`.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Trois ajouts génériques aux cutscenes.

1. **ADR-0325 — Une séquence au pas du jeu peut jouer une piste caméra.** Aujourd'hui, un directeur dont le jeu avance l'horloge (`CreateCutsceneDirector(rate)` + `Step()`, ADR-0304) refuse `PlayCameraTrack` (`CutsceneDirector.cs:560`). Avec l'ajout, `PlayCameraTrack` sur un tel directeur pose la caméra **à chaque pas du directeur, après les autres actions de ce pas**, avec la clé que le pas désigne sur la piste. La caméra qui suit un os (ADR-0320) lit alors l'os posé dans ce même pas, sans retard d'une mise à jour du monde.
2. **ADR-0326 — La clé `track` de `PlayCameraTrack` et `StartCameraTrack`.** Une clé facultative qui nomme la piste (`.cameratrack` du catalogue, par nom ou par GUID) que la caméra joue pour cette lecture, au lieu de la piste chargée par le composant. Une même caméra joue ainsi plusieurs pistes l'une après l'autre.
3. **ADR-0327 — La clé `turn_degrees` de `MoveBy`.** Une clé facultative qui fait tourner l'entité autour de l'axe vertical du monde pendant le déplacement, l'angle positif dans le sens trigonométrique vu de dessus (règle de la main droite, comme `yaw_offset_degrees` de `FaceEntity`). Le décalage reste exprimé dans l'orientation de départ.

**Pourquoi.** Un jeu qui avance ses séquences à son propre pas (logique à cadence fixe) veut une caméra exacte à ce pas, qui suit un modèle animé par ce même pas, et une suite de plans sur une même caméra. Les moteurs du marché le font avec des clips de caméra sur une Timeline (Unity, Cinemachine) ou une Level Sequence (Unreal), échantillonnés au temps de la séquence, et avec des pistes de transformation qui portent position et rotation.

**Équivalent moderne.** Ajout 1 : le temps d'une piste caméra pilotée est le temps de la séquence (comme un clip Cinemachine piloté par sa Timeline), pas un temps propre au composant. Ajout 2 : une piste de caméra désigne son clip (Timeline). Ajout 3 : une piste de transformation porte la rotation en plus de la position.

Ce que le plan ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-14)

- **Base** : `main` local `2336c4484` (ADR-0319 et ADR-0320 `Accepted`, rendu interpolé ADR-0323, Hermite ADR-0321), égal au commit épinglé par le projet aval (règle A-15). Branche `chantier/cutscene-driven-camera` créée depuis ce commit.
- Avertissements et nombre de tests de départ, mesurés en T0.1 au commit de base `2336c4484`, avant tout changement de code (compte de la ligne de résumé de `dotnet build`, reconstruction complète `--no-incremental`) : **310** avertissements pour `CasaEngine.MonoGame.sln`, **563** pour `CasaEngine.Editor.MonoGame.sln`, 0 erreur dans les deux ; suite complète `CasaEngine.Tests` : **12390** tests, 12390 réussis, 0 échec, 0 ignoré (1 min 44 s). Ceux de `cutscene-camera-follow-tasks.md` (224, 449 et 12255) valaient pour une autre base.
- Les faits ci-dessous viennent d'une lecture de ce commit, contre-vérifiée par une seconde lecture indépendante. Chemins relatifs à `CasaEngine/` sauf mention.

**Directeur à pas du jeu.**
- `Framework/Cutscenes/CutsceneDirector.cs:551-567` : `GetWorldTimeReason` refuse `PlayCameraTrack` et `StartCameraTrack` (« the camera track advances on the world's updates », `:560-561`) ; `ReportWorldTimeActions` (`:569-598`) parcourt l'arbre et l'erreur rend la lecture `Invalid` au `Play` (`:351-364`). Décision d'origine : ADR-0304 P4 ; ADR-0320 Context (ligne 18) le rappelle.
- `Step()` (`:165-196`) : détache les racines en attente, puis une mise à jour des coroutines (`delta = 1/StepsPerSecond`), puis `_manualStepIndex++`, puis `AdvancePlayClock` (`:697-714`, `PlayElapsedFrames++`, secondes calculées du compte, ADR-0304 D2). Il n'existe pas de phase « après toutes les poses » : l'ordre d'un pas est celui de `CoroutineManager.cs:205-211` (ADR-0306 P2).
- `PlayClip` au pas du jeu pose à l'instant (`CutsceneActionCoroutineFactory.cs:464-496`, `ClipDrive.Pose` `:1012-1035` → `DriveAnimation` → `RefreshEvaluatedPose`, post-traitements compris, `SkinnedMeshAnimationRuntime.cs:306-310`, `:432-447`). Un os lu après la pose, dans le même pas, voit ce pas.
- Un arrêt de coroutine sur un directeur à pas ne fait que la marquer ; son `finally` court à la fin d'une mise à jour suivante (`CoroutineManager.cs:77-84`, `:444-460`).

**Piste caméra.**
- `Framework/Scene/Entities/Components/CameraTrackComponent.cs` : `track` (`:63-65`) et `clock` (`:71-72`) sérialisés ; la piste est acquise une fois, dans `InitializeWithWorld` (`:114-120`, `AcquireTrack` `:466-494`, `ReleaseTrack` `:502-514`) ; un `track` vide, absent du catalogue ou d'un autre type lève `InvalidDataException`. `Play()` public (`:127`), `Play(follow)` interne (`:136`), `PlayCore` (`:141-176`) pose l'image 0 à l'instant ; `Update` (`:187-214`) et `UpdateTrack` (`:216-255`) : horloge propre `_time += elapsedTime`, `frame = (long)(_time·num/den)` ; quand `frame > LastFrame` : dernière clé posée encore, puis `End()`. `SetPose` (`:342-372`) est l'entrée unique de la pose (ADR-0320).
- `_asset` est relu à chaque mise à jour (`:235-244`, `:290-336`) ; `CameraTrackAsset` est immuable et partagé par le cache (`AssetContentManager.cs:67-89`, une instance par id).
- `PlayCameraTrack` (`CutsceneActionCoroutineFactory.cs:344-394`) : entité et composant (`TryGetCameraTrackEntity` `:1523-1548`, qui exige `IsLoaded`), suivi (`:1260-1303`), `Play`, attente tant que la même génération joue, `finally` qui arrête. `StartCameraTrack` (`:396-407`) laisse la piste jouer après la cutscene (ADR-0266 P6).
- Rendu interpolé : seule la transform locale de la racine attachée s'interpole (`SceneComponent.cs:428-445`) ; ADR-0320, ligne 55 : un directeur n'attache jamais une caméra, son propriétaire le fait.

**`MoveBy`.**
- `Framework/Cutscenes/MoveByCutsceneActionData.cs` : `entity`, `offset`, `seconds` (ADR-0303 P5, `0303-…md:42-43`).
- Départ (`CutsceneActionCoroutineFactory.cs:1971-2003`) : `from = root.Position`, `to = from + Transform(offset, root.Orientation)`, `moves = offset != 0`. Boucle (`:596-632`) : `Lerp` par `GestureProgress` (`:1059-1062`) ; fin exacte et `ResetIfPlacement` seulement si `moves` (`:625-629`).
- `FaceEntity` tourne autour de `ResolveUp(world)` (`:1666-1667`, l'axe haut de la physique, sinon `Vector3.Up`) : `to = Normalize(Concatenate(from, CreateFromAxisAngle(up, yaw)))` (`:1870`), clé `yaw_offset_degrees` toujours écrite (sérialiseur `:452`).
- `GetTransformDriverReason` (`:1675-1698`) refuse un corps dynamique ou un contrôleur de personnage ; un corps cinématique suit aussi l'orientation (`PhysicsBaseComponent.cs:114-115`, `:406-433`).
- Le test `MoveByCutsceneActionTests.cs:121-130` fige la liste des clés de l'éditeur ; `CutsceneEntityGestureFidelityTests.cs:34`, `:76-78` en a une table.

**Éditeur.** Lignes de propriétés : `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs:209-218` (caméra), `:265-270` (`MoveBy`) ; aucune sémantique « piste caméra » dans `CutsceneActionProperty.cs:42-70` ; listes d'assets : `CutsceneReferenceOptions.cs:22-31`, `:68-77`, `:84-121` ; liste déroulante avec « (none) » et « (missing) » : `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs:503-590`. L'aperçu de l'éditeur joue sur le directeur du monde (ADR-0304, ADR-0313).

**Docs à suivre.** `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (`:73`, `:171-201`, `:213`, `:281-283`, `:424-458` ; son en-tête « Verified against » `791d51426` n'est pas un ancêtre de `HEAD`) ; `docs/engine/camera-behaviour-components.md` (`:63-68`, `:84`, `:128`) ; `docs/editor/cutscene-editor.md` (`:112`, `:160-164`) ; `docs/engine/demos-check-notes.md`.

## Choix à faire approuver (la recommandation vient en premier)

| Réf | Question | Réponses |
|---|---|---|
| P1 | Quand la caméra pilotée est-elle posée dans un pas ? | **(a) Dans une phase de `Step()`, après la mise à jour des coroutines et avant l'avance de l'horloge : le directeur pose chaque piste qu'il pilote, donc après tous les `PlayClip` et `MoveBy` de ce pas, quel que soit l'ordre des branches.** (b) Dans la coroutine de `PlayCameraTrack` : l'ordre dépendrait de l'ordre de départ des branches (ADR-0306 P2). |
| P2 | Quelle clé le pas k montre-t-il ? | **(a) La position k·(num/den)/rate de la piste, k compté depuis le pas du `Play` (0 au pas du `Play`), calculée du compte, sans cumul : clé entière en `step`, valeur exacte en `linear` et `hermite`.** (b) (k + ½)/rate, comme le temps d'état des clips (ADR-0304 P3) : une piste à la cadence du directeur ne montrerait plus la clé k au pas k. |
| P3 | Quand une piste pilotée finit-elle ? | **(a) Au pas qui montre la dernière clé pour la dernière fois : à la phase du pas k, si la position du pas k + 1 atteint `LastFrame + 1`, la piste montre la dernière clé puis finit. Un `PlayCameraTrack` suivant dans une `Sequence` pose sa clé 0 au pas k + 1 : aucun pas n'est perdu entre deux morceaux.** (b) La règle du monde (finir au premier pas qui dépasse, en montrant la dernière clé une fois de plus) : un pas de trop à chaque coupe. |
| P4 | Que fait le composant entre deux pas ? | **(a) Rien : une lecture pilotée ne lit ni le temps du monde ni la source suivie dans `Update` ; seul le directeur la pose.** (b) Reposer la source suivie à chaque mise à jour du monde : la caméra bougerait entre deux pas du modèle. |
| P5 | `StartCameraTrack` sur un directeur à pas du jeu ? | **(a) Reste refusé, avec une raison nouvelle : la piste survit à la cutscene, et seul le directeur la ferait avancer.** (b) Posée tant que la lecture du directeur dure, figée ensuite (comme un `PlayClip` sans attente). |
| P6 | Une piste avec une horloge vidéo (`clock`) sur un directeur à pas ? | **(a) Le `PlayCameraTrack` échoue au départ, avec un message qui nomme l'action, l'entité et la raison.** (b) Ignorer l'horloge vidéo. |
| P7 | Rendu interpolé d'une caméra pilotée ? | **(a) Inchangé : le propriétaire attache la caméra (ADR-0320, ligne 55). Le départ d'un morceau est une coupe : si la racine de la caméra partage l'horloge du directeur, son interpolation est remise à zéro au pas du `Play`, comme `ResetIfPlacement`.** (b) Le directeur attache aussi la caméra : renverse l'ADR-0320. |
| P8 | Durée de vie de la piste donnée par `track` ? | **(a) Elle vaut pour cette lecture : acquise au `Play` (catalogue, puis type, puis chargement synchrone, partagé par le cache), tenue par le composant, rendue au `Play` suivant, à `Stop`, à `Detach` et à `Dispose`. Un `Play` sans `track` rejoue la piste du composant. Un échec fait échouer l'action avec un message qui nomme l'action et la valeur.** (b) Elle remplace la piste du composant jusqu'à nouvel ordre. |
| P9 | La piste propre du composant devient-elle facultative ? | **(a) Oui : `track` vide est permis, et le composant ne joue alors que par une clé `track` ; un `track` donné reste contrôlé à l'initialisation comme aujourd'hui ; un `Play` sans piste du tout échoue avec un message.** (b) Non : une caméra qui ne joue que des pistes données doit quand même en nommer une. |
| P10 | Axe, signe et écriture de `turn_degrees` ? | **(a) Axe `ResolveUp(world)`, comme `FaceEntity` (ADR-0303) ; positif dans le sens trigonométrique vu de dessus ; orientation écrite `Normalize(Concatenate(from, CreateFromAxisAngle(up, rad·p)))`, ce qui garde le sens et les tours de 360° et plus ; écrite seulement si l'angle n'est pas nul, pour ne pas défaire une rotation venue d'ailleurs ; valeur exacte à la fin ; `seconds = 0` tourne d'un coup ; clé écrite seulement si non nulle (patron de `stop_distance_add`) ; sans borne.** (b) Toujours écrite, comme `yaw_offset_degrees` : tous les fichiers existants changent au premier enregistrement. |

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Sérialisation additive, sans changement de `schema_version` : `track` et `turn_degrees` ne sont écrites que si données. Un moteur plus ancien ignore ces clés. |
| D2 | Le code du moteur ne nomme ni jeu ni projet aval (règle du dépôt public). |
| D3 | Aucune allocation par pas dans la phase de pose des pistes pilotées ni dans la boucle de `MoveBy` ; tests d'allocation à l'appui. |
| D4 | La caméra pilotée passe par `SetPose`, l'entrée unique de l'ADR-0320, et par `TrySample` de `CameraTrackAsset` : aucun second échantillonnage. |
| D5 | Le directeur du monde garde son comportement actuel pour `PlayCameraTrack` et `StartCameraTrack` ; seule la clé `track` s'y ajoute. Les tests existants de la lecture d'une piste sur le monde restent verts sans changement. **Seule exception voulue** : la ligne `""` de `CameraTrackComponentTests.cs:417` (`InitializeWithWorld_WithAnInvalidTrack_ThrowsWithItsContext`), qui exige qu'un `track` vide lève à l'initialisation ; P9 la remplace (T2.1). La théorie des actions refusées de `ManualClockCutsceneDirectorTests.cs:206-225` change aussi, en T3.1. |
| D6 | La caméra lit la source suivie à la phase de pose du directeur qui la pilote. Un modèle posé par un autre directeur à pas doit être avancé avant : c'est l'ordre des `Step()` du jeu. La doc le dit. |

## Chevauchements

- Fichiers partagés avec d'autres chantiers du moteur : `CutsceneDirector.cs`, `CutsceneActionCoroutineFactory.cs` (seulement les `case` `PlayCameraTrack`, `StartCameraTrack` et `MoveBy`), `CameraTrackComponent.cs`, le sérialiseur, le validateur, les fichiers de l'éditeur des actions, `docs/tasks/README.md`, `docs/decisions/README.md`. L'ordre avec un autre chantier qui touche ces fichiers est fixé par le coordinateur.
- Les ADR-0266, ADR-0303, ADR-0304 et ADR-0320 reçoivent chacune une mention « amended by » dans l'index ; leur texte n'est pas réécrit.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-driven-camera`**, créée depuis `main` `2336c4484`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** `⏳` → `🚧` au début ; à la fin, validation, puis `✅`, `🧪` ou `⚠️`, une courte note sous la tâche, et un commit dédié qui inclut ce fichier.
- **Un commit par tâche**, atomique et compilable, en anglais, `type(area): summary`, terminé par `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. `git add` fichier par fichier.
- **Ne jamais pousser, ne jamais fusionner.**
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** avant ✅ : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** : `dotnet build CasaEngine.Tests/CasaEngine.Tests.csproj` puis `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build`.
- **Langue** : ce plan en français ; code, commits, docs et ADR en anglais.
- **Dépôt public** : rien de ce qui est écrit ne nomme un jeu porté, sa décompilation ou un projet aval. Avant chaque commit, `git diff --cached` est passé au crible des noms interdits.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; le runtime ne dépend pas de l'éditeur (AGENTS.md §9.9) ; sérialisation additive ; API publique additive.

## Retour arrière

- **Par tâche** : `git revert <sha>`. Chaque commit compile. La sérialisation est additive (D1) : un fichier qui porte `track` ou `turn_degrees` reste lisible après un revert, les clés sont ignorées.
- **Tout le plan** : ne pas fusionner la branche, ou revert des commits du plus récent au plus ancien. Aucun historique n'est réécrit.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- Les deux solutions : 0 erreur, aucun nouvel avertissement dans les fichiers touchés (référence mesurée en T0.1).
- Suite de tests complète verte (un test d'allocation ou de minutage instable connu se relance seul).
- `bash Tools/check-docs.sh --strict` sur les fichiers touchés.
- **Gate de l'ajout 1 (mesuré en T3.2)** : sur un directeur à pas, un modèle animé déplacé par `MoveBy` et une caméra qui suit un de ses os ; à chaque pas, la position de la caméra égale la clé k de la piste plus la position de l'os **de ce même pas**, à 1e-5 près ; trois morceaux enchaînés sans pas perdu (clé 0 du morceau suivant au pas qui suit la dernière clé) ; témoin : la même scène jouée sur le directeur du monde montre l'os du pas précédent sur au moins une mise à jour.
- **Gate de l'ajout 3** : une rotation de −90° en 0 s et une de 450° en 1 s arrivent exactes ; à mi-course la seconde a tourné de 225° dans le bon sens ; une rotation nulle n'écrit pas l'orientation.
- Démo construite, à regarder par l'auteur (🧪).

---

## Phase 0 — Base et décisions

### ✅ T0.1 — Mesures de départ et ADR `Proposed`

- Objectif : mesurer les avertissements des deux solutions et le nombre de tests au commit de base ; écrire ADR-0325, ADR-0326 et ADR-0327 en `Proposed` (Context, Decision avec les réponses à P1 à P10, Consequences, Rejected alternatives), leurs lignes d'index, et les mentions « amended by » sur ADR-0266, ADR-0303, ADR-0304 et ADR-0320.
- Fichiers : `docs/decisions/0325-…md`, `0326-…md`, `0327-…md`, `docs/decisions/README.md`, ce plan, `docs/tasks/README.md`.
- Validation : `check-docs --strict` ; mesures écrites sous la tâche.
- Commit : `docs(cutscene): propose driven camera tracks, the track key and turn_degrees`.

- Fait (2026-12-14) : les trois ADR sont écrites en `Proposed` (ADR-0325 : P1 à P7 ; ADR-0326 : P8 et P9 ; ADR-0327 : P10), avec leurs lignes d'index, et les mentions « amended by » sont posées sur ADR-0266 (par 0325 et 0326), ADR-0303 (par 0327), ADR-0304 et ADR-0320 (par 0325). Mesures de départ au commit `2336c4484`, reconstruction complète : **310** avertissements (`CasaEngine.MonoGame.sln`), **563** (`CasaEngine.Editor.MonoGame.sln`), 0 erreur ; suite complète **12390** tests, 0 échec, 0 ignoré. La ligne de l'index `docs/tasks/README.md` est mise à jour. `check-docs --strict` sur les fichiers touchés (`--only`) : 0 violation. La section « sizes » du script, informative, est sautée dans un exemplaire temporaire du script : sur cette machine le script complet n'a pas fini en 40 min.

## Phase 1 — `turn_degrees` de `MoveBy` (ADR-0327)

### ✅ T1.1 — Donnée, format, validateur, exécution

- Objectif : `MoveByCutsceneActionData.TurnDegrees` (`turn_degrees`, défaut 0) ; écrite si non nulle, lue par `ReadNumber` ; erreur de format au validateur ; au départ, `turns = TurnDegrees != 0` et l'angle en radians ; dans la boucle, l'orientation écrite par la forme de P10 si `turns` ; à la fin, l'orientation exacte ; `ResetIfPlacement` si `moves || turns` ; la durée ne change pas.
- Fichiers : `MoveByCutsceneActionData.cs`, `CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutsceneActionCoroutineFactory.cs`, `CasaEngine.Tests/Cutscenes/MoveByCutsceneActionTests.cs`.
- Tests : aller-retour de la clé ; fichier sans la clé inchangé à l'écriture ; erreur de format ; −90° en 0 s ; 450° en 1 s, exact à la fin, 225° à mi-course, au pas du jeu et sur le monde ; rotation nulle qui laisse une rotation extérieure intacte ; décalage dans l'orientation de départ quand la rotation tourne ; aucune allocation pendant l'interpolation ; corps cinématique qui suit la rotation.
- Validation : builds et tests.
- Commit : `feat(cutscene): turn an entity during MoveBy with turn_degrees`.

- Fait (2026-12-14) : `MoveByCutsceneActionData.TurnDegrees` (`turn_degrees`, 0 par défaut) ; écrite par le sérialiseur seulement si non nulle, lue par `ReadNumber`, erreur de format nommée au validateur, aucune borne. `TryStartMoveBy` rend aussi l'orientation de départ, l'axe `ResolveUp(world)`, l'angle en radians et `turns = TurnDegrees != 0` ; la boucle écrit `Normalize(Concatenate(from, CreateFromAxisAngle(up, rad·p)))` seulement si `turns` (petite fonction `TurnedOrientation`, sans allocation) ; à la fin, l'orientation exacte (p = 1) ; `ResetIfPlacement` si `moves || turns` ; la durée ne change pas ; le décalage reste calculé une fois au départ avec l'orientation de départ. 14 tests ajoutés dans `MoveByCutsceneActionTests` : clé écrite seulement si non nulle et aller-retour, erreurs de format (3 valeurs) et absence de borne, −90° en 0 s, 450° en 1 s sur le monde et au pas du jeu (112,5° / 225° / 337,5° aux pas, exact à la fin, là où un slerp de 90° donnerait 22,5°), axe du monde après une orientation de départ inclinée, décalage dans l'orientation de départ avec une rotation de 180°, rotation nulle qui laisse une rotation extérieure intacte, rotation sans décalage qui dure sa durée, corps cinématique, aucune allocation. Mesures : `CasaEngine.MonoGame.sln` 310 avertissements, `CasaEngine.Editor.MonoGame.sln` 563 (comme au départ), 0 erreur ; aucun avertissement nouveau dans les fichiers touchés ; filtre `MoveByCutsceneActionTests` 44 réussis ; suite complète 12404 réussis, 0 échec, 0 ignoré. La ligne de l'index `docs/tasks/README.md` passe à T1.1 ✅.

### ✅ T1.2 — Éditeur de `turn_degrees`

- Objectif : ligne `Number("turn_degrees")` sans borne après `seconds`, document en lecture seule (seulement si non nulle), carte des erreurs de format.
- Fichiers : `CutsceneActionPropertyEditor.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, tests `MoveByCutsceneActionTests.cs:121-130`, `CutsceneEntityGestureFidelityTests.cs`, tests de l'éditeur qui listent les clés.
- Validation : builds et tests.
- Commit : `feat(editor): edit the turn of a MoveBy`.

- Fait (2026-12-14) : ligne `Number("turn_degrees")` sans borne après `seconds` dans `CutsceneActionPropertyEditor` ; le document en lecture seule (`CutsceneReadOnlyDocumentBuilder`) montre `turn_degrees` seulement si non nulle ; la carte des erreurs de format de l'éditeur est celle du dictionnaire `FormatErrors` de l'action, donc elle couvre la clé sans code de plus (elle est prouvée par la ligne `{ "MoveBy", "turn_degrees", "left" }` de la table de perte du test de fidélité). Tests mis à jour : liste des clés de l'éditeur de `MoveBy` (`entity`, `offset`, `seconds`, `turn_degrees`) et type `Number` de la ligne ; JSON de l'aller-retour de `CutsceneEntityGestureFidelityTests` avec `turn_degrees` (450 écrit en sortie) et ligne de format erroné ; `CutsceneReadOnlyDocumentBuilderTests` (une `MoveBy` qui tourne montre la clé, celle qui ne tourne pas ne la montre pas). Aucune ligne n'est nécessaire dans `CutsceneActionPropertyMetadataTests` (nombre sans borne : ses théories de limites et de valeur non rapportée couvrent la clé). Mesures : 310 et 563 avertissements (comme au départ), 0 erreur, aucun avertissement nouveau dans les fichiers touchés ; filtre `MoveBy|CutsceneEntityGestureFidelity|CutsceneReadOnlyDocumentBuilder|CutsceneActionPropertyMetadata|CutsceneActionPropertyEditor` 355 réussis ; suite complète 12407 réussis, 0 échec, 0 ignoré (les deux premières passes ont montré 2 puis 1 échec dans `SegmentTriggerTests` et `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, sans lien avec `MoveBy` : réussis seuls et à la troisième passe complète).

## Phase 2 — La clé `track` (ADR-0326)

### ✅ T2.1 — Composant : piste propre facultative, piste donnée pour une lecture

- Objectif : P8 et P9. `track` vide permis à l'initialisation ; une entrée interne `Play(trackAsset, follow)` qui tient une seconde poignée pour la lecture, rendue au `Play` suivant, à `Stop`, à `ReleaseTrack` ; un `Play` sans aucune piste échoue avec un message.
- Fichiers : `CameraTrackComponent.cs`, `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`.
- Changement voulu d'un test existant : la ligne `[InlineData("", "no track is named")]` de `CameraTrackComponentTests.cs:417` est retirée et remplacée par un test qui montre qu'un `track` vide est accepté à l'initialisation ; les deux autres lignes (absente du catalogue, mauvais type) restent telles quelles.
- Tests : `track` vide accepté ; poignée rendue dans chaque cas (compte du cache) ; reprise par une lecture plus récente ; piste propre rejouée après une piste donnée ; échec sans piste.
- Validation : builds et tests.
- Commit : `feat(camera): let a camera track component play a given track`.

- Fait (2026-12-14) : `CameraTrackComponent` sépare la piste propre (`_ownAsset` et sa poignée, acquises à l'initialisation seulement si `track` n'est pas vide) de la piste de la lecture (`_asset`, lue par `Update` comme avant). Un `track` vide est accepté à l'initialisation ; un `track` donné reste contrôlé comme avant (absent du catalogue, mauvais type). Nouvelle entrée interne `Play(AssetHandle<CameraTrackAsset>, ICameraTrackFollowSource)` : le composant prend la poignée avant toute autre chose, la rend au `Play` suivant, à `Stop` (donc `OnDisable`) et dans `ReleaseTrack` (donc `Detach` et `Dispose`) ; un `Play` sans piste donnée rejoue la piste propre ; sans aucune piste, `InvalidOperationException` (« no track to play », qui dit si `track` est vide ou non chargé), sans rien changer à l'état. `PlayGeneration` et le suivi (ADR-0320) passent par le même `PlayCore`. La résolution (GUID ou nom, catalogue, type, acquisition) devient `CameraTrackComponent.TryAcquire`, interne et statique, que l'action de T2.2 réutilisera ; `AcquireTrack` la rappelle avec les mêmes messages. `IsLoaded` désigne maintenant la piste propre. Le banc `CameraTrackTestRig` gagne `AddTrack`, `HandleCount` (lecture du compteur du cache) et le paramètre `track` de `AddCamera`. Test existant modifié comme prévu : la ligne `""` de `InitializeWithWorld_WithAnInvalidTrack_ThrowsWithItsContext` est retirée (les deux autres restent) et remplacée par `InitializeWithWorld_WithABlankTrack_IsAccepted_AndAPlayWithNoTrackFails`. 13 tests ajoutés (`CameraTrackComponentTests`) : piste donnée pour une lecture puis piste propre rejouée, caméra sans piste propre, poignée rendue dans six cas (prochain `Play` donné ou non, `Stop`, entité désactivée, `Detach`, `Dispose`, et un second `Dispose` sans effet), piste donnée qui est aussi la piste propre (deux prises, une rendue), lecture qui n'a pas pu démarrer (rendue au `Stop`), reprise par une lecture plus récente, suivi avec une piste donnée. Mesures : 310 et 563 avertissements (reconstruction complète, comme au départ), 0 erreur, aucun avertissement dans les fichiers touchés ; filtre `CameraTrack` 228 réussis ; suite complète 12419 réussis sur 12419 hors 2 échecs de minutage et d'allocation sans lien (`OpenAlCallbackDeviceLossTests...beyond_the_ring_capacity...`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`), réussis seuls. Contrôle des docs : exemplaire du script sans la boucle « sizes » (`check-docs-nosize.sh --strict --only`).

### ✅ T2.2 — Action : clé `track`

- Objectif : `TrackName` (`track`) sur `PlayCameraTrack` et `StartCameraTrack` ; écrite si donnée, lue par `ReadString` ; erreur de format au validateur ; au départ, résolution par GUID ou nom (règle du composant), contrôle du type, acquisition ; un échec fait échouer l'action en nommant l'action et la valeur ; `TryGetCameraTrackEntity` n'exige plus une piste propre chargée quand `track` est donné.
- Fichiers : les deux données, le sérialiseur, le validateur, `CutsceneActionCoroutineFactory.cs`, `CasaEngine.Tests/Cutscenes/CameraTrackCutsceneActionTests.cs`, un nouveau fichier de tests pour la clé.
- Tests : aller-retour ; fichier sans la clé inchangé ; absente du catalogue, mauvais type ; trois `PlayCameraTrack` enchaînés sur une même caméra, chacun avec sa piste, sur le directeur du monde.
- Validation : builds et tests.
- Commit : `feat(cutscene): choose the camera track a PlayCameraTrack plays`.

- Fait (2026-12-14) : `TrackName` (`track`) sur `PlayCameraTrackCutsceneActionData` et `StartCameraTrackCutsceneActionData` ; écrite seulement si non vide (après `entity`, avant `follow`), lue par `ReadString`, erreur de format nommée par sa clé au validateur pour les deux actions (le validateur ne lit pas le catalogue : l'absence du catalogue et le mauvais type se disent au départ). Dans la fabrique, `TryAcquireCameraTrack` appelle `CameraTrackComponent.TryAcquire` (règle du composant : GUID ou nom, catalogue, type `cameratrack`, acquisition par le cache de `world.Game`) et, en cas d'échec, rend « `<Action>`: track '`<valeur>`' cannot be played: `<raison>` » (monde sans jeu : message propre) ; l'action échoue par `FailPlay`. `TryGetCameraTrackEntity` reçoit `trackGiven` et n'exige plus la piste propre chargée quand `track` est donné ; sans `track` et sans piste propre, le message dit que le composant ne nomme aucun `track` et que l'action n'en donne pas. Aucune prise n'est perdue : la piste donnée est acquise en dernier (après l'entité et le suivi), juste avant `Play(givenTrack, follow)`, qui prend la poignée avant tout autre effet ; un échec de l'action ne peut donc plus survenir après l'acquisition, et un échec d'acquisition ne tient rien. `PlayCameraTrack` appelle un seul `Play(givenTrack, follow)` (même effet qu'avant sans `track`). `StartCameraTrack` laisse la piste donnée au composant, rendue au `Play` suivant, à `Stop`, `Detach` et `Dispose`. Une piste donnée à `PlayCameraTrack` qui finit d'elle-même reste tenue jusqu'à l'un de ces événements (l'action ne l'arrête pas : `Stop` remettrait `IsEnded` à faux, ce qui change le comportement existant). 28 tests ajoutés : `CameraTrackKeyCutsceneActionTests` (aller-retour des deux actions, ordre `entity`/`track`/`follow`/`bone`, fichier sans la clé réécrit à l'identique, clé vide non écrite, 6 formats erronés rapportés par clé et par le validateur, catalogue non consulté à la validation) et `CameraTrackKeyRuntimeTests` (trois `PlayCameraTrack` dans une `Sequence` sur une caméra sans piste propre, chacun avec sa piste, par nom puis par GUID : 100, 200, 300 dans l'ordre, génération 1, 2, 3 qui change au pas où la position change, cinq images au moins par morceau, prises 0, 0, 1 ; piste propre rejouée après une piste donnée ; caméra sans piste propre et action sans `track` ; `StartCameraTrack` avec `track` qui reste tenue après la cutscene, rendue par `Stop`, rendue par le `StartCameraTrack` suivant ; absente du catalogue, mauvais type et fichier illisible pour les deux actions, avec message et aucune prise ; suivi qui échoue avant l'acquisition ; suivi avec une piste donnée ; arrêt de la lecture). Mesures : 310 et 563 avertissements (reconstruction complète, comme au départ), 0 erreur, aucun avertissement dans les fichiers touchés ; filtre `CameraTrackKey` 28 réussis ; suite complète 12446 réussis sur 12447, l'échec étant `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (connu instable, sans lien), réussi seul (30 sur 30 de sa classe). Écart : les tests de la clé sont dans deux nouveaux fichiers au lieu d'un, l'un sans monde (format), l'autre sur un monde (collection `ProjectEnvironmentCollection`). Contrôle des docs : exemplaire du script sans la boucle « sizes » (`check-docs-nosize.sh --strict --only`).

### ✅ T2.3 — Éditeur de `track`

- Objectif : une sémantique `CameraTrack` (type `cameratrack`, valeur écrite = nom, recherche par nom puis GUID) ; ligne `Text("track").Means(CameraTrack)` sur les deux actions ; résumé et document en lecture seule.
- Fichiers : `CutsceneActionProperty.cs`, `CutsceneReferenceOptions.cs`, `CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, leurs tests (`CutsceneReferenceOptionsTests.cs`, `PlayCameraTrackFollowEditorTests.cs` ou un fichier voisin).
- Validation : builds et tests.
- Commit : `feat(editor): pick the camera track of a camera action`.

- Fait (2026-12-14) : nouvelle sémantique `CutsceneActionPropertySemantic.CameraTrack` ; `CutsceneReferenceOptions` : type de catalogue `cameratrack`, valeur écrite = nom de l'asset (comme Sprite), `Find` par valeur puis par GUID (règle du composant) ; ligne `Text("track").Means(CameraTrack)` après `entity` et avant `follow` sur `PlayCameraTrack`, après `entity` sur `StartCameraTrack`. Résumé : `  plays <piste>` seulement si `track` est donnée (avant `  follows`). Document en lecture seule : `track` seulement si donnée, après `entity`. La liste déroulante de `CutsceneDetailsPanel` (« (none) », « (missing) ») passe par `IsAssetReference` et `Find` : aucun code de plus dans `CasaEngine.Editor`. La clé entre dans le contrôle de perte au chargement par `GetProperties` (une valeur mal formée est une perte nommée). Tests mis à jour : `CutsceneActionPropertyMetadataTests` (deux lignes `track`), `PlayCameraTrackFollowEditorTests` (lignes des deux actions et leur ordre ; ajouts : écriture de la clé après `entity`, texte vide sans clé, annulation, résumé, document en lecture seule, chargement sans perte, valeur mal formée en perte, pour les deux actions) ; `CutsceneReferenceOptionsTests` (type, valeur écrite, `Find` par nom puis GUID, type différent écarté). Mesures : 310, 563 et 1496 (projet de tests) avertissements en reconstruction complète, 0 erreur, aucun avertissement nouveau dans les fichiers touchés (un `string?` ajouté dans un contexte sans `#nullable` en faisait un de plus : retiré) ; suite complète 12464 réussis, 0 échec, 0 ignoré. Contrôle des docs : exemplaire du script sans la boucle « sizes » (`check-docs-nosize.sh --strict --only`).

## Phase 3 — Caméra au pas du jeu (ADR-0325)

### ✅ T3.1 — Lecture pilotée et phase de pose du directeur

- Objectif : P1 à P7. Le composant gagne une lecture pilotée (interne) où `Update` ne fait rien et où une méthode interne pose la position donnée, avec la règle de fin de P3. Le directeur à pas garde une liste réutilisée des lectures qu'il pilote et les pose dans une phase de `Step()` entre les coroutines et `AdvancePlayClock`, à la position calculée du compte de pas (k = `PlayElapsedFrames` au moment de la phase moins sa valeur au pas du `Play` ; la phase vient après `_manualStepIndex++` et avant `AdvancePlayClock`, `CutsceneDirector.cs:188-190`). `PlayCameraTrack` n'est plus refusé au pas du jeu ; `StartCameraTrack` le reste avec la raison de P5 ; une horloge vidéo fait échouer l'action (P6) ; remise à zéro de l'interpolation au départ d'un morceau (P7).
- Fichiers : `CutsceneDirector.cs`, `CameraTrackComponent.cs`, `CutsceneActionCoroutineFactory.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCutsceneDirectorTests.cs` (la théorie qui liste les actions refusées), un nouveau fichier `ManualClockCameraTrackTests.cs`.
- Tests : clé k au pas k (`step`, `linear`, `hermite`) ; piste à une autre cadence que le directeur ; fin au pas de la dernière clé et morceau suivant au pas suivant ; arrêt et reprise par une autre lecture ; directeur arrêté ou rejoué ; `StartCameraTrack` refusé ; horloge vidéo refusée ; aucune mise à jour du monde ne bouge la caméra pilotée ; aucune allocation par pas.
- Validation : builds et tests.
- Commit : `feat(cutscene): pose camera tracks at the steps of a game-driven director`.

- Fait (2026-12-14) : `CameraTrackComponent` gagne une lecture pilotée interne (`PlayDriven`, `PoseDriven(step, stepsPerSecond)`, `ResetRenderInterpolation(clock)`, drapeau `_isDriven` effacé par `Stop` et `ReleaseTrack`) : `Update` n'y fait rien (ni temps du monde, ni relecture de la source suivie), `PlayDriven` ne pose rien (le directeur pose la clé 0 à la phase du pas du `Play`) et refuse une horloge vidéo (`InvalidOperationException`, rien n'est tenu). `PoseDriven` calcule la position `k·num/(den·rate)` du compte (jamais cumulée) et celle du pas k + 1 : si elle atteint `LastFrame + 1`, la dernière clé est posée, la lecture finit et le suivi est rendu (P3) ; sinon `step` pose la clé entière (plancher) et `linear` et `hermite` la valeur exacte de `TrySample(double)` ; tout passe par `SetPose` (D4). `CutsceneDirector` : liste réutilisée `_drivenCameraTracks` de petites structures (composant, génération, jeton de lecture, `PlayElapsedFrames` au départ), `PlayDrivenCameraTrack` (appelé par l'action) et la phase `PoseDrivenCameraTracks()` de `Step()`, entre `_manualStepIndex++` et `AdvancePlayClock` : k = `PlayElapsedFrames` − valeur au départ ; une lecture est retirée sans pose si sa lecture de directeur n'est plus la lecture courante (arrêtée, rejouée, échouée), si le composant ne joue plus (fin, `Stop`, entité sortie du monde par `Destroy`/`RemoveEntityImmediate`, qui désactivent le composant) ou si une autre lecture l'a repris (`PlayGeneration`) ; la liste est aussi vidée par `RaiseEnded` ; remise à zéro de l'interpolation de rendu de la caméra après la pose du pas 0 quand elle est sur l'horloge du directeur (P7 ; à la phase et non au `Play`, car `Reset` lit l'état logique courant, donc après la pose). `GetWorldTimeReason` : `PlayCameraTrack` n'est plus refusé, `StartCameraTrack` l'est avec la raison « the camera track outlives the cutscene, so only the world's updates, not the steps of the director, would advance it » (P5). Action `PlayCameraTrack` : sur un directeur à pas, une horloge vidéo du composant fait échouer l'action avant toute acquisition, avec « PlayCameraTrack: entity '<nom>' cannot play its camera track on a game-driven clock: its CameraTrackComponent is clocked by the video '<clock>', and a video plays on its own time. » (P6) ; sinon `owner.PlayDrivenCameraTrack(...)` à la place de `Play(...)` ; le directeur du monde garde exactement son chemin (D5). +29 tests au total : `ManualClockCameraTrackTests` (28 : clé k au pas k pour `step`, `linear`, `hermite` et fin au pas de la dernière clé ; première clé au pas du `Play` d'un `Sequence` ; piste plus rapide (24 images/s sous 15 pas/s) et plus lente (10 sous 20) que le directeur, clés attendues écrites à la main et position de la piste lue par `TrySample` ; trois morceaux enchaînés avec `track`, 12 pas, aucun perdu, générations 1, 2, 3 et prises rendues ; piste propre et piste donnée ; piste d'une seule clé ; directeur arrêté ; directeur rejoué ; reprise par un `Play()` du monde ; `Stop` par le propriétaire ; entité retirée du monde ; `StartCameraTrack` refusé seul et dans un `Parallel` ; horloge vidéo refusée, avant l'acquisition d'une piste donnée ; 9 mises à jour du monde entre deux pas sans effet, avec un témoin qui montre que la même piste jouée par le monde avance ; la caméra lit l'entité du même pas quel que soit l'ordre des branches ; aucune allocation sur 1000 pas avec suivi, `MoveBy` et piste `hermite` ; coupure de l'interpolation de rendu au départ de chaque morceau, avec un mutant qui retire la remise à zéro et fait échouer le test) ; `ManualClockCutsceneDirectorTests` : la ligne `PlayCameraTrack` sort de la théorie des actions refusées (−1 ; deux tests ajoutés : `StartCameraTrack` refusé avec sa nouvelle raison, `PlayCameraTrack` accepté). Écarts : (1) ADR-0325 D1 disait « une méthode pose la position donnée » ; le code donne au composant le pas et la cadence, car la règle de fin de P3 lit aussi la position du pas suivant : D1 et P7 de l'ADR sont réalignées sur le code (P7 : la caméra est le composant que la piste pose, à la phase, après la première pose). (2) La remise à zéro de l'interpolation a lieu à la phase du pas 0 et non au `Play`, pour la raison ci-dessus. Mesures : `CasaEngine.MonoGame.sln` 310 avertissements, `CasaEngine.Editor.MonoGame.sln` 563, projet de tests 1496 (reconstruction complète `--no-incremental`, comme au départ), 0 erreur, aucun avertissement dans les fichiers touchés ; filtre `ManualClockCameraTrackTests|ManualClockCutsceneDirectorTests` 54 réussis ; filtre `Cutscene|CameraTrack` 2544 réussis ; suite complète 12491 réussis sur 12493 : les deux échecs sont `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (instables connus, sans lien), réussis seuls (57 sur 57 de leurs classes) ; une passe de filtre a aussi montré `CutsceneDropTargetResolverTests.TheCalculationAllocatesNothing` en échec, réussi seul (56 sur 56) et sur six autres passes. Contrôle des docs : exemplaire du script sans la boucle « sizes » (`check-docs-nosize.sh --strict --only`).

### ✅ T3.2 — Gate : caméra qui suit un os au pas même

- Objectif : le gate de l'ajout 1 de la « Validation globale », avec le témoin sur le directeur du monde ; avec et sans horloge d'interpolation attachée par le test.
- Fichiers : `CasaEngine.Tests/Cutscenes/ManualClockCameraFollowTests.cs`.
- Validation : le gate passe ; le témoin montre l'écart ; nombres écrits sous la tâche. Si le gate échoue : ⚠️ Blocked, rapport, arrêt.
- Commit : `test(cutscene): prove a driven camera follows the bone posed in the same step`.

- Fait (2026-12-14) : `ManualClockCameraFollowTests` (4 tests, deux théories de deux cas : sans et avec une horloge d'interpolation de rendu que le test attache, le directeur attachant le modèle et le test la caméra). Scène du gate : un modèle à squelette (`Root`, `Hand`) animé par un `PlayClip` (« Reach », la main parcourt 4 unités en 1 s, 0,133 par pas à 30 pas/s ; `AddSkinnedActor` fixe cette valeur) et déplacé par un `MoveBy` (3 unités en 1 s, 0,1 par pas) sur un directeur à 30 pas/s ; la caméra, sans piste propre, joue trois morceaux d'un `Sequence` par la clé `track` (8, 10 et 8 clés à 30 clés/s, clé f du morceau en (base + f, 2, 5 + f/2)), chacun avec `follow` = le modèle et `bone` = `Hand` ; la branche de la caméra est la première du `Parallel`, donc elle démarre avant les actions qui posent le modèle. **Le gate passe.** Sur les 26 pas des trois morceaux, la position de la caméra égale exactement (écart maximal **0**, seuil 1e-5) la clé du pas plus la position de la main posée par ce même pas, avec et sans horloge ; la main elle-même est vérifiée contre ses constantes (racine 0,1 par pas, main (k + ½) × 0,133) à 9,5e-7 près ; `PlayGeneration` vaut 1, 2, 3 aux pas des morceaux, aucun pas n'est perdu entre deux morceaux. **Témoin** : la même scène, la caméra jouée par le directeur du monde (une seule piste de clés constantes, `follow` et `bone`) et le modèle avancé après `World.Update` : à chaque mise à jour la caméra suit la main telle qu'elle était avant le pas du modèle, soit la main du pas précédent à moins de 1e-4 près (25 mises à jour sur 25, avec et sans horloge) ; l'écart à la main du pas courant vaut **0,233334 unité**, un pas de déplacement du modèle (0,1 + 0,133). Le témoin n'est pas rejoué avec le proxy de jeu du monde : l'ordre « après `World.Update` » suffit à la mesure demandée (le proxy tourne aussi après la mise à jour des entités). Écart : l'écart du gate est mesuré par `caméra − (clé + main)` et non `caméra − clé − main` : à X ≈ 300 un `float` a un pas de 3e-5, au-dessus de 1e-5, et la caméra est calculée en `clé + suivi`. Aucun code du moteur n'est changé par cette tâche. Mesures : 310, 563 et 1496 avertissements (reconstruction complète, comme au départ), 0 erreur ; filtre `ManualClockCameraFollowTests` 4 réussis ; suite complète 12495 réussis sur 12497, les deux échecs étant `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (instables connus), réussis seuls (57 sur 57 de leurs classes). Contrôle des docs : exemplaire du script sans la boucle « sizes » (`check-docs-nosize.sh --strict --only`).

## Phase 4 — Démo, docs, vérification

### ⏳ T4.1 — Démo

- Objectif : une démo nouvelle : un directeur à pas du jeu joue une séquence où un modèle animé court puis bondit avec un quart de tour (`turn_degrees`), et où une même caméra enchaîne trois pistes (`track`), la deuxième suivant un os. La démo existante `CutsceneCameraFollowDemo` ne change pas.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneDrivenCameraDemo.cs`, `CasaEngine.Demos/DemosGame.cs`, ses assets (`Content/AssetInfos.json`, `Content.mgcb`), `docs/engine/demos-check-notes.md`.
- Validation : construite et lancée ; captures ; reste 🧪 jusqu'à ce que l'auteur l'ait vue.
- Commit : `feat(demos): show a driven camera, chained tracks and a turning move`.

### ⏳ T4.2 — Docs

- Objectif : `cutscene_commandes_sequentielles_async_coroutine.md` (table des actions, horloge pilotée par le jeu et sa liste de refus, `MoveBy`, `PlayCameraTrack` et `StartCameraTrack`, en-tête « Verified against » remis sur un commit réel), `camera-behaviour-components.md` (piste propre facultative, piste donnée, lecture pilotée), `cutscene-editor.md` (lignes `track` et `turn_degrees`).
- Validation : `check-docs --strict`.
- Commit : `docs(cutscene): document driven camera tracks, the track key and turn_degrees`.

### ⏳ T4.3 — Vérification indépendante et recette

- Objectif : un `verifier` neuf contre la « Validation globale » (CONFIRMED attendu), puis la recette de l'auteur sur la démo. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.
- Commit : la note de vérification dans ce plan.

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| — | Aucun à l'écriture du plan. | — |

## Hors périmètre

- L'aperçu de l'éditeur au pas du jeu (ADR-0313, Consequences) : l'éditeur continue de jouer les séquences sur le directeur du monde, où `track` et `turn_degrees` fonctionnent aussi.
- `StartCameraTrack` au pas du jeu (P5) et le suivi d'os pour `StartCameraTrack` (ADR-0320).
- Le format `.cameratrack` et l'échantillonnage (ADR-0320 D1, D7).
- Une rotation autour d'un autre axe que l'axe haut, ou une rotation sans déplacement sous un autre nom d'action.
- Le rendu interpolé du champ de vision et des plans de la caméra.
