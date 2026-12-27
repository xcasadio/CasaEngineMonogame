# Plan agent IA — Clip d'animation de l'entité d'aperçu d'un effet

Besoin de l'auteur du 2026-12-20 ; révision 1 du même jour après vérification indépendante (REVISE, cinq corrections). **Plan approuvé (relecture de clôture APPROVE) ; exécution lancée par l'auteur le 2026-12-20.** Décision à écrire : ADR-0377 (numéro réservé).

## Objectif

Dans l'aperçu d'un `.vfx`, jouer un clip choisi (vitesse, boucle) sur l'entité d'aperçu (**Preview entity**), sur la même horloge que l'effet (**Steps per second**, Play, Step, Restart, déplacement dans le temps), pour juger dans l'éditeur une ancre d'os qui suit (`follow`) ou qui lit la pose du début du pas (`bone_pose_sample: step_start`, ADR-0376). Aucun changement du runtime du jeu ni d'un format d'asset.

## Modern equivalent

- **Unity** — En mode édition, un Particle System sélectionné se simule dans la vue Scene (overlay : Play, Restart, Stop, vitesse et temps de lecture) ; l'Animator ne joue pas seul hors Play. Pour voir un effet sur un personnage animé, l'usage est une **Timeline** : une piste Animation liée à l'Animator du personnage et une piste Control qui pilote le système de particules, évaluées au même temps quand on lit ou déplace la tête de lecture ; le `PlayableDirector` peut aussi être évalué à la main (`DirectorUpdateMode.Manual`). Timeline et liaisons sont du contenu sauvé (asset et scène), pas un réglage de l'inspecteur de l'effet. Inconnue : un réglage « clip de prévisualisation » dans l'inspecteur du Particle System ou de VFX Graph ; je n'en connais pas.
- **Unreal** — L'éditeur d'animation (Persona) lit le clip sur le maillage d'aperçu, avec lecture, pas à pas et boucle ; une notify « Play Niagara Particle Effect » placée dans le clip lance le système Niagara attaché à un socket ou un os, donc l'effet se juge sur la pose animée, au temps du clip. La notify est du contenu du clip ; le maillage d'aperçu est, à ma connaissance, une donnée réservée à l'éditeur. Sequencer fait de même à l'échelle d'une séquence (piste d'animation et piste Niagara au même temps, lecture verrouillée sur les images possible). Inconnue : l'aperçu propre de l'éditeur Niagara (Preview Scene Settings) permet-il d'animer un maillage à squelette ? Je ne le sais pas.
- **Godot** — Dans l'éditeur, un `AnimationPlayer` lit et parcourt une animation de la scène éditée ; un `BoneAttachment3D` sous le `Skeleton3D` porte le nœud de particules ; `GPUParticles3D` a `fixed_fps`, et l'`AnimationMixer` peut être avancé à la main (`advance()`). Tout est du contenu de scène sauvé. Inconnue : la synchronisation de la simulation des particules avec le temps de l'animation quand on parcourt l'animation dans l'éditeur ; je ne la connais pas.

**CasaEngine** garde le principe commun : un seul temps fait avancer l'animation, puis l'effet qui la lit. Écart assumé : ici c'est un réglage de l'aperçu, pas un contenu, parce que le clip appartient au jeu (cutscene ou gameplay) et que le `.vfx` reste indépendant du personnage. L'aperçu applique le contrat d'hôte de l'ADR-0376 : le directeur du clip avance avant le lecteur de l'effet, sur le même pas.

## État vérifié du dépôt (2026-12-20)

- Base `main` `adb8d0b40`, MGUI `eef1f783` ; branche `chantier/vfx-preview-clip`, worktree `D:/development/repo/CasaEngineMonogame-vfx-preview-clip`.
- **Le réglage n'existe pas.** La catégorie `Preview` offre `Steps per second`, `Loop` et `Preview entity` (`VisualEffectAssetInspectorPanel.cs:1835-1875`). Aucun membre de clip dans `VisualEffectPreviewPlayback` ni `VisualEffectPreviewViewport` ; aucun plan ne le prévoit (`rg -i "PreviewClip|preview clip"`).
- **Aucun réglage d'aperçu `.vfx` n'est sauvé.** Les trois réglages vivent dans les champs du panneau (`VisualEffectAssetInspectorPanel.cs:108-110`), sans historique ni marque de modification ; l'aide de `Preview entity` dit « Not saved. ». Seul l'aperçu des cutscenes écrit une préférence (`CutscenePreviewSettings`, `.casaeditor/cutscene-preview.editor.json`, ADR-0135).
- `VisualEffectPreviewPlayback` crée un directeur par cadence (`CreateCutsceneDirector(rate)` sans échantillonnage, ou le directeur du monde pour 0, `EnsureDirector`, ligne 353). `Start` lie chaque `$role` et `preview_target` au stand-in puis appelle `PlayEffect` (ligne 129) ; `AdvanceStep` fait `Step()` puis `World.Update(1 / rate)` (ligne 319).
- Le viewport refait le stand-in à chaque départ, redémarrage et retour en arrière (`ResetStandIn`, `RestartPlayable`, lignes 188 et 217) : le déplacement dans le temps rejoue depuis le pas 0. `Probe` rejoue le départ dans un monde jetable (ligne 314).
- `VisualEffectPreviewAssessment.Check` dégrade toujours l'aperçu quand une ancre demande `step_start` (« the stand-in has no driven clip », lignes 42 et 88).
- Le jeu pilote un clip par l'action `PlayClip` sur un directeur à pas : le clip est mis en pause et posé par `ClipDrive` à chaque pas ; la pose de début de pas existe seulement avec `CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)` (ADR-0360) et se lit sur le maillage (`SkinnedMeshComponent.StepStartAnchorPose`, ligne 885). La pose s'arrête quand la lecture de la cutscene se termine (`PoseClipOnSteps`, `IsPlayingToken`, `CutsceneActionCoroutineFactory.cs:1032`). Le clip est cherché comme `PlayClip` le cherche : maillage racine, sinon premier `SkinnedMeshComponent` (`TryStartPlayClip`).
- La démo « Visual effect asset demo » fait déjà l'ordre voulu : `Play` d'une cutscene en mémoire contenant `PlayClip`, `Step()` du directeur du clip, puis `PlayEffect` ; à chaque pas, directeur du clip puis directeur de l'effet (`EffectAssetDemo.cs:842-848`, `933-934`). Le sample `Projects/SkinnedAnimationSample` contient `AnchorStepPose.vfx` et `AnchorPoseRig.entity` ; la démo y joue `Soldier_Walk` à la vitesse 3, 15 pas/s.
- `World.RuntimeSystems.CreateCutsceneDirector()` crée un directeur continu supplémentaire, avancé par le monde (`WorldRuntimeSystems.cs:33`).

## Décisions verrouillées

P1 à P6 sont approuvées avec le plan le 2026-12-20. Réponses de l'auteur du même jour :

| Réf | Décision |
|---|---|
| D1 | O1 : non. Le clip n'est pas sauvé (P5 tel quel) et aucun plan de persistance du groupe `Preview` n'est ouvert. |
| D2 | O2 : accepter et écrire le pas de retard à cadence 0, s'il existe ; l'ordre du monde ne change pas. |

## Décisions proposées, approuvées avec le plan

| Réf | Proposition |
|---|---|
| P1 | Trois réglages dans `Preview`, sous `Preview entity` : `Preview clip` (liste « (none) » puis les clips du stand-in ; défaut « (none) »), `Clip speed` (> 0, défaut 1) et `Clip loop` (défaut non). Les défauts de vitesse et de boucle sont ceux de `PlayClip`. Sans clip, rien ne change : aucun directeur de plus, aucun pas de plus. Le maillage du stand-in se cherche par une seule règle, celle que `CutsceneClipDurations.Find` applique déjà comme `PlayClip` (`CasaEngine.EditorServices/Cutscenes/CutsceneClipDurations.cs:32` : `RootComponent as SkinnedMeshComponent ?? GetComponent<SkinnedMeshComponent>()`), extraite en un petit helper éditeur partagé par la durée des clips, la liste de l'inspecteur et le contrôle « clip absent » ; pas de nouvelle copie de `TryStartPlayClip`. |
| P2 | Réutiliser `PlayClip`, pas un second chemin d'animation : l'aperçu joue une cutscene en mémoire, liée au rôle du stand-in, sur un **directeur de clip propre à l'aperçu**. Cadence > 0 : `CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)`. Cadence 0 : `CreateCutsceneDirector()`, continu ; aucun échantillon de début de pas, l'avis actuel reste. La lecture de la cutscene dure au moins autant que l'effet, pour que la pose ne s'arrête pas avec elle (boucle comprise). |
| P3 | **Cadence > 0 seulement** : ordre fixé par l'aperçu, celui de l'ADR-0376. `Start` fait `Play` du clip, un `Step()` du directeur du clip (pose du pas 0), puis `PlayEffect` ; `AdvanceStep` fait `Step()` du clip, `Step()` de l'effet, puis `World.Update(1 / rate)`. Deux chemins de reprise : (a) départ, Restart, retour en arrière et boucle pilotée par le viewport (`VisualEffectPreviewViewport.Update`, lignes 385-388) passent par `RestartPlayable`, donc par un stand-in neuf ; (b) la boucle propre de `VisualEffectPreviewPlayback.Update` (lignes 252-254, `Start(_asset)`, utilisée sans viewport) repart sur le **même** stand-in : `Start` y rejoue aussi la cutscene du clip, après l'arrêt de la précédente. Dans les deux cas, clip et effet repartent ensemble au pas 0 ; le chemin (a) donne la même image à un pas donné en lecture continue, pas à pas ou après un déplacement. |
| P3b | **Cadence 0 : l'aperçu ne fixe pas l'ordre.** `World.Update` fait d'abord `RuntimeSystems.Update` (coroutines, horloge du directeur du monde, directeurs continus en plus ; `World.cs:905`, `WorldRuntimeSystems.cs:175-200`), puis met à jour les entités dans l'ordre de la liste (`World.cs:910-925`). Le clip continu avance dans l'`Update` du maillage ; où l'effet relit une ancre `follow` dans ce même passage n'est pas établi par ce plan. **Inconnue** : l'effet peut lire la pose de l'image courante ou celle de l'image précédente. T1.1 la mesure par un test `follow` à cadence 0 et l'écrit dans la doc ; la suite dépend de O2. |
| P4 | Un clip absent du stand-in (autre entité, clip renommé) reste affiché « (missing) » : l'effet joue sur la pose de liaison, l'aperçu est `Degraded` et nomme le clip et l'entité. Chemin du message : le bilan est calculé avant `Playback.Start` (`VisualEffectPreviewViewport.cs:146-149`), et un échec de lecture passe par `MarkPlaybackFailure`, qui met l'aperçu en `Blocked` (lignes 398-402). Donc (1) le clip est cherché sur le stand-in après `ResetStandIn` et avant `VisualEffectPreviewAssessment.Check`, et son absence est passée au bilan par un paramètre additif, comme `contextError` (→ `Degraded`) ; (2) un échec de la cutscene du clip pendant `Start` (ou plus tard pendant la lecture) est porté par un champ distinct de `Failure`, par exemple `ClipFailure`, que le viewport ajoute aux problèmes en `Degraded` sans appeler `MarkPlaybackFailure` ; l'effet continue. L'avis `step_start` disparaît seulement si un clip piloté à pas est actif. |
| P5 | **Non sauvé**, comme les trois autres réglages de l'aperçu `.vfx` ; jamais dans le `.vfx`. Le clip n'a de sens que pour le stand-in choisi, qui n'est pas sauvé non plus. Mémoriser le groupe entier (entité, cadence, boucle, clip) par effet dans `.casaeditor/vfx-preview.editor.json`, sur le modèle de `CutscenePreviewSettings`, serait un autre plan (O1). |
| P6 | Pas d'Undo/Redo : ce ne sont pas des éditions du document, comme `Preview entity` et `Steps per second`. `Preview clip`, `Clip speed` et `Clip loop` passent par `RestartPreview(false)`, donc par `viewport.Start` (nouveau bilan, avis `step_start` mis à jour), comme `SetPreviewCadence` : pas 0, pause gardée. Deux différences avec l'existant, voulues : (1) `Clip loop` redémarre, alors que `SetPreviewLoop` ne redémarre pas ; la boucle de l'effet ne compte qu'à sa fin, mais celle du clip change déjà les poses affichées après la fin du clip, donc l'image d'un pas donné. Redémarrer garde la règle « même image au même pas ». (2) Changer `Preview entity` garde son chemin actuel (`ApplyPreviewEntity` → `OpenPreview` : recherche de la première image visible, puis pause), et relit la liste des clips du nouveau stand-in. |

## Règles d'exécution pour l'agent

- Branche `chantier/vfx-preview-clip`, jamais `main`, ni push ni fusion. Une tâche, un commit, `git add` fichier par fichier ; 🚧 au départ, statut et note de résultat dans le même commit ; jamais de 🚧 en fin de session. Inconnue bloquante : ⚠️, question dans « Points ouverts », arrêt.
- Suivre `AGENTS.md`. Code éditeur seulement (`CasaEngine.EditorServices`, `CasaEngine.Editor`) ; `CasaEngine` et les formats ne changent pas. Pas d'allocation ni de LINQ dans `AdvanceStep` ; la cutscene du clip se construit au départ. Docs, ADR et commits en anglais ; D-23 sur chaque commit.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

`dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet build CasaEngine.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `python -I Tools/check_docs.py --strict` sans nouvelle erreur. Recette de l'auteur dans l'éditeur sur `AnchorStepPose.vfx`, comparée à la démo.

## Phase 1 — Clip sur l'horloge de l'aperçu

### ✅ T1.1 — Piloter le clip du stand-in dans la lecture de l'aperçu

- Objectif : P1 (données et recherche du maillage), P2, P3, P3b (mesure), P4 dans la lecture et le bilan de l'aperçu, et l'ADR-0377.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs`, `VisualEffectPreviewAssessment.cs`, `CasaEngine.EditorServices/Cutscenes/CutsceneClipDurations.cs` (extraction du helper de P1, comportement inchangé), `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs`, `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs` et `CasaEngine.Tests/EditorServices/Cutscenes/CutsceneClipDurationsTests.cs` ; `docs/decisions/0377-*.md` et son index.
- Étapes :
  1. Extraire de `CutsceneClipDurations.Find` la recherche du maillage et du clip (P1) en un helper éditeur ; `Find` l'appelle et rend les mêmes valeurs.
  2. Ajouter à `VisualEffectPreviewPlayback` les membres additifs du clip (nom, vitesse, boucle ; pris au prochain `Start`, comme `StepsPerSecond`) et le champ d'échec du clip distinct de `Failure` (P4). Créer et libérer le directeur du clip avec celui de l'effet (`EnsureDirector`, `ReleaseDirector`, `Stop`) ; aucun directeur sans clip.
  3. Au départ, arrêter la cutscene du clip précédente, construire la nouvelle en mémoire (rôle déclaré, `PlayClip` vitesse et boucle, attente « none » suivie d'une attente au moins égale à la durée de l'effet ; à vérifier dans le code des actions avant d'écrire), appliquer l'ordre de P3, puis `Step()` du clip avant celui de l'effet dans `AdvanceStep`. Le même `Start` sert à la boucle propre de la lecture (P3 b).
  4. Dans le viewport, chercher le clip sur le stand-in par le helper après `ResetStandIn` et avant `Check` ; passer au bilan, par paramètres additifs, l'absence du clip (→ `Degraded`, message qui nomme clip et entité) et « clip piloté à pas actif » (sinon l'avis `step_start` reste). Après `Playback.Start`, ajouter un échec du clip aux problèmes en `Degraded`, sans `MarkPlaybackFailure`. `Probe` n'a pas besoin du clip ; le dire en commentaire si ce n'est pas évident.
  5. ADR-0377 (`Proposed`) : directeur de clip propre à l'aperçu, ordre de P3 à cadence > 0, ordre mesuré à cadence 0 (P3b, O2), chemin des messages (P4), non sauvé (P5).
- Validation : tests ciblés.
  - Sans clip : positions et nombre d'appels au monde identiques bit pour bit à `adb8d0b40` sur les cas existants.
  - Avec un clip linéaire (joint de `0` à `0,44 m` en un pas, 15 pas/s) : au pas 0, l'ancre `step_start` est à `0` et l'ancre logique à `0,22 m` ; mêmes bits qu'un hôte manuel (directeur du clip puis directeur de l'effet) ; même image au pas n en lecture continue, en pas à pas et après `ReplayTo` ; `follow` suit, prise figée immobile.
  - Boucle du clip plus courte que l'effet ; clip non bouclé tenu à sa fin ; vitesse 3.
  - Boucle propre de la lecture, sans viewport (P3 b) : le test part d'un stand-in déjà posé par le tour précédent ; au pas 0 du nouveau tour, le clip est rejoué depuis son début et l'image égale celle du premier tour.
  - Clip absent du stand-in : aperçu `Degraded`, message qui nomme le clip et l'entité, effet joué, jamais `Blocked`. Échec de la cutscene du clip pendant `Start` : `Failure` vide, échec du clip renseigné, problème ajouté en `Degraded`.
  - Cadence 0 : le clip avance avec le monde, l'avis `step_start` reste ; un test `follow` mesure si l'ancre lit la pose de l'image courante ou de l'image précédente (P3b), et le résultat est écrit dans la note de la tâche et dans la doc.
  - `CutsceneClipDurations` : mêmes résultats qu'avant l'extraction.
- Commit : `feat(editor): drive a stand-in clip on the vfx preview clock`
- Résultat : `PreviewClipLookup` (extrait de `CutsceneClipDurations.Find`), membres `ClipName`, `ClipSpeed`, `ClipLoop`, `ClipFailure`, `HasDrivenClip` et `CheckClip` de `VisualEffectPreviewPlayback`, paramètres additifs `clipProblem` et `hasDrivenClip` du bilan, `SetPreviewClip` du viewport, qui relaie aussi un échec du clip survenu pendant la lecture dans `Update` (remarque de la relecture de clôture). Builds Debug des deux solutions à 0 erreur (4 et 189 avertissements, comme la base) ; 62/62 tests de `VisualEffectPreviewPlaybackTests` et `CutsceneClipDurationsTests`, puis 2841/2841 sur les filtres `VisualEffect` et `Cutscene`. Placements identiques bit pour bit à un hôte manuel (directeur du clip puis directeur de l'effet) aux pas 0 à 4. **P3b mesuré (D2)** : à cadence 0, aucune image de retard ; une ancre `follow` lit la pose de la même mise à jour du monde, qui avance ses effets après ses entités. ADR-0377 `Proposed`, indexée.

### ✅ T1.2 — Réglages de l'inspecteur, docs et recette

- Objectif : P1, P5 et P6 dans l'inspecteur ; recette prête.
- Fichiers : `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs`, `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`, `docs/engine/visual-effects.md`, `Projects/SkinnedAnimationSample/README.md`.
- Étapes :
  1. Ajouter les trois lignes ; la liste vient du stand-in courant par le helper de P1 et se relit quand `Preview entity` change (chemin `OpenPreview` gardé, P6) ; valeur absente gardée et marquée « (missing) », comme `CutsceneChoiceValueEditor`. Les trois lignes redémarrent l'aperçu par `RestartPreview(false)` (P6), sans historique ni marque de modification.
  2. Docs : ce que fait le clip de l'aperçu, l'ordre à cadence > 0, le résultat mesuré à cadence 0, les messages d'un clip absent, la non-sauvegarde. Recette du sample : ouvrir `Effects/AnchorStepPose.vfx`, `Preview entity` `AnchorPoseRig`, `Preview clip` `Soldier_Walk`, vitesse 3, 15 pas/s ; Step, Restart, déplacement dans le temps ; plus d'avis `step_start`, les quatre repères se séparent comme dans la démo.
- Validation : tests d'inspecteur (lignes présentes, liste du stand-in, « (missing) », aucune entrée d'historique, document non modifié, redémarrage au pas 0 par chacune des trois lignes, `Clip loop` compris, avec bilan refait ; changement d'entité par `OpenPreview` avec liste relue) ; deux builds, suite de tests, `check-docs` ; lancement de l'éditeur sur le sample. La tâche reste 🧪 jusqu'à la recette de l'auteur.
- Commit : `feat(editor): choose the vfx preview stand-in clip`

- Recette de l'auteur (éditeur, sur captures du vérificateur) : acceptée le 2026-12-20 (« Recette. Éditeur ok »). Vérification indépendante : CONFIRMED. Remarques mineures relevées : étape 7 de la recette (stand-in sans maillage à squelette : aperçu bloqué) et validation par Entrée des champs numériques de l'inspecteur (comportement général, hors tâche).
- Résultat : lignes `Preview clip` (« (none) » puis les clips du stand-in, valeur absente gardée « (missing) »), `Clip speed` (refuse 0, négatif et NaN) et `Clip loop` ; chacune redémarre par `RestartPreview(false)`, sans entrée d'historique ni marque de modification ; un changement de `Preview entity` garde `OpenPreview` et reconstruit l'inspecteur pour relire la liste. Builds Debug des deux solutions à 0 erreur (4 et 189 avertissements) ; 255/255 tests `VisualEffect`, dont le test GPU du sample catalogué (`AnchorStepPose`, `AnchorPoseRig`, `Soldier_Walk` vitesse 3 à 15 pas/s : bilan prêt sans avis, repères fixes séparés ; clip absent : dégradé, effet joué ; cadence 0 : avis gardé) ; suite complète 13 462/13 462 ; `check-docs --strict` sans violation. Non vérifié par l'agent : le redémarrage par l'inspecteur dans l'éditeur lancé (les tests de panneau tournent sans runtime d'éditeur) et l'image à l'écran. **Reste la recette de l'auteur dans l'éditeur, sur une copie du sample** (`Projects/SkinnedAnimationSample/README.md`, section ADR-0376, étape 1).

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | P5 : l'auteur veut-il plutôt mémoriser tout le groupe `Preview` d'un effet dans `.casaeditor/vfx-preview.editor.json` ? Si oui, plan séparé, car l'entité, la cadence et la boucle ne sont pas sauvées aujourd'hui non plus. **Clos par D1 : non.** | T1.2 |
| O2 | P3b : si le test de T1.1 montre qu'à cadence 0 une ancre `follow` lit la pose de l'image précédente, faut-il l'accepter et l'écrire (la cadence 0 est déjà affichée comme approximative, « World time (60 Hz seek; approximate) »), ou l'aperçu doit-il l'empêcher ? Proposition : l'accepter et l'écrire, sans changer l'ordre du monde, qui est hors périmètre. Sans réponse, T1.1 écrit le résultat et la tâche reste 🧪 sur ce point. **Clos par D2.** | T1.1 |

## Hors périmètre

- Runtime du jeu, `ClipDrive`, `CutsceneDirector`, formats `.vfx`, `.cutscene`, `.entity` ; ordre des directeurs dans un jeu ; plusieurs clips, fondu, instant de départ du clip ; un clip par rôle (le stand-in porte tous les rôles) ; aperçu des cutscenes.
