# Plan agent IA — Clip d'animation de l'entité d'aperçu d'un effet

Besoin de l'auteur du 2026-12-20. **Plan à approuver ; aucune exécution avant l'accord de lancement.** Décision à écrire : ADR-0350 (numéro réservé).

## Objectif

Dans l'aperçu d'un `.vfx`, jouer un clip choisi (vitesse, boucle) sur l'entité d'aperçu (**Preview entity**), sur la même horloge que l'effet (**Steps per second**, Play, Step, Restart, déplacement dans le temps), pour juger dans l'éditeur une ancre d'os qui suit (`follow`) ou qui lit la pose du début du pas (`bone_pose_sample: step_start`, ADR-0349). Aucun changement du runtime du jeu ni d'un format d'asset.

## Modern equivalent

- **Unity** — En mode édition, un Particle System sélectionné se simule dans la vue Scene (overlay : Play, Restart, Stop, vitesse et temps de lecture) ; l'Animator ne joue pas seul hors Play. Pour voir un effet sur un personnage animé, l'usage est une **Timeline** : une piste Animation liée à l'Animator du personnage et une piste Control qui pilote le système de particules, évaluées au même temps quand on lit ou déplace la tête de lecture ; le `PlayableDirector` peut aussi être évalué à la main (`DirectorUpdateMode.Manual`). Timeline et liaisons sont du contenu sauvé (asset et scène), pas un réglage de l'inspecteur de l'effet. Inconnue : un réglage « clip de prévisualisation » dans l'inspecteur du Particle System ou de VFX Graph ; je n'en connais pas.
- **Unreal** — L'éditeur d'animation (Persona) lit le clip sur le maillage d'aperçu, avec lecture, pas à pas et boucle ; une notify « Play Niagara Particle Effect » placée dans le clip lance le système Niagara attaché à un socket ou un os, donc l'effet se juge sur la pose animée, au temps du clip. La notify est du contenu du clip ; le maillage d'aperçu est, à ma connaissance, une donnée réservée à l'éditeur. Sequencer fait de même à l'échelle d'une séquence (piste d'animation et piste Niagara au même temps, lecture verrouillée sur les images possible). Inconnue : l'aperçu propre de l'éditeur Niagara (Preview Scene Settings) permet-il d'animer un maillage à squelette ? Je ne le sais pas.
- **Godot** — Dans l'éditeur, un `AnimationPlayer` lit et parcourt une animation de la scène éditée ; un `BoneAttachment3D` sous le `Skeleton3D` porte le nœud de particules ; `GPUParticles3D` a `fixed_fps`, et l'`AnimationMixer` peut être avancé à la main (`advance()`). Tout est du contenu de scène sauvé. Inconnue : la synchronisation de la simulation des particules avec le temps de l'animation quand on parcourt l'animation dans l'éditeur ; je ne la connais pas.

**CasaEngine** garde le principe commun : un seul temps fait avancer l'animation, puis l'effet qui la lit. Écart assumé : ici c'est un réglage de l'aperçu, pas un contenu, parce que le clip appartient au jeu (cutscene ou gameplay) et que le `.vfx` reste indépendant du personnage. L'aperçu applique le contrat d'hôte de l'ADR-0349 : le directeur du clip avance avant le lecteur de l'effet, sur le même pas.

## État vérifié du dépôt (2026-12-20)

- Base `main` `adb8d0b40`, MGUI `eef1f783` ; branche `chantier/vfx-preview-clip`, worktree `D:/development/repo/CasaEngineMonogame-vfx-preview-clip`.
- **Le réglage n'existe pas.** La catégorie `Preview` offre `Steps per second`, `Loop` et `Preview entity` (`VisualEffectAssetInspectorPanel.cs:1835-1875`). Aucun membre de clip dans `VisualEffectPreviewPlayback` ni `VisualEffectPreviewViewport` ; aucun plan ne le prévoit (`rg -i "PreviewClip|preview clip"`).
- **Aucun réglage d'aperçu `.vfx` n'est sauvé.** Les trois réglages vivent dans les champs du panneau (`VisualEffectAssetInspectorPanel.cs:108-110`), sans historique ni marque de modification ; l'aide de `Preview entity` dit « Not saved. ». Seul l'aperçu des cutscenes écrit une préférence (`CutscenePreviewSettings`, `.casaeditor/cutscene-preview.editor.json`, ADR-0135).
- `VisualEffectPreviewPlayback` crée un directeur par cadence (`CreateCutsceneDirector(rate)` sans échantillonnage, ou le directeur du monde pour 0, `EnsureDirector`, ligne 353). `Start` lie chaque `$role` et `preview_target` au stand-in puis appelle `PlayEffect` (ligne 129) ; `AdvanceStep` fait `Step()` puis `World.Update(1 / rate)` (ligne 319).
- Le viewport refait le stand-in à chaque départ, redémarrage et retour en arrière (`ResetStandIn`, `RestartPlayable`, lignes 188 et 217) : le déplacement dans le temps rejoue depuis le pas 0. `Probe` rejoue le départ dans un monde jetable (ligne 314).
- `VisualEffectPreviewAssessment.Check` dégrade toujours l'aperçu quand une ancre demande `step_start` (« the stand-in has no driven clip », lignes 42 et 88).
- Le jeu pilote un clip par l'action `PlayClip` sur un directeur à pas : le clip est mis en pause et posé par `ClipDrive` à chaque pas ; la pose de début de pas existe seulement avec `CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)` (ADR-0333) et se lit sur le maillage (`SkinnedMeshComponent.StepStartAnchorPose`, ligne 885). La pose s'arrête quand la lecture de la cutscene se termine (`PoseClipOnSteps`, `IsPlayingToken`, `CutsceneActionCoroutineFactory.cs:1032`). Le clip est cherché comme `PlayClip` le cherche : maillage racine, sinon premier `SkinnedMeshComponent` (`TryStartPlayClip`).
- La démo « Visual effect asset demo » fait déjà l'ordre voulu : `Play` d'une cutscene en mémoire contenant `PlayClip`, `Step()` du directeur du clip, puis `PlayEffect` ; à chaque pas, directeur du clip puis directeur de l'effet (`EffectAssetDemo.cs:842-848`, `933-934`). Le sample `Projects/SkinnedAnimationSample` contient `AnchorStepPose.vfx` et `AnchorPoseRig.entity` ; la démo y joue `Soldier_Walk` à la vitesse 3, 15 pas/s.
- `World.RuntimeSystems.CreateCutsceneDirector()` crée un directeur continu supplémentaire, avancé par le monde (`WorldRuntimeSystems.cs:33`).

## Décisions proposées (à approuver avec le plan)

| Réf | Proposition |
|---|---|
| P1 | Trois réglages dans `Preview`, sous `Preview entity` : `Preview clip` (liste « (none) » puis les clips du stand-in, trouvés comme `PlayClip` les trouve ; défaut « (none) »), `Clip speed` (> 0, défaut 1) et `Clip loop` (défaut non). Les défauts de vitesse et de boucle sont ceux de `PlayClip`. Sans clip, rien ne change : aucun directeur de plus, aucun pas de plus. |
| P2 | Réutiliser `PlayClip`, pas un second chemin d'animation : l'aperçu joue une cutscene en mémoire, liée au rôle du stand-in, sur un **directeur de clip propre à l'aperçu**. Cadence > 0 : `CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)`. Cadence 0 : `CreateCutsceneDirector()`, continu ; aucun échantillon de début de pas, l'avis actuel reste. La lecture de la cutscene dure au moins autant que l'effet, pour que la pose ne s'arrête pas avec elle (boucle comprise). |
| P3 | Ordre fixe, celui de l'ADR-0349 : `Start` fait `Play` du clip, un `Step()` du directeur du clip (pose du pas 0), puis `PlayEffect` ; `AdvanceStep` fait `Step()` du clip, `Step()` de l'effet, puis `World.Update(1 / rate)`. Le clip et l'effet partent ensemble à chaque départ, boucle, Restart et retour en arrière, sur un stand-in neuf : la même image à un pas donné, en lecture continue, pas à pas ou après un déplacement. |
| P4 | Un clip absent du stand-in (autre entité, clip renommé) reste affiché « (missing) » : l'effet joue sur la pose de liaison, l'aperçu est `Degraded` et nomme le clip et l'entité. L'avis `step_start` disparaît seulement si un clip piloté à pas est actif. |
| P5 | **Non sauvé**, comme les trois autres réglages de l'aperçu `.vfx` ; jamais dans le `.vfx`. Le clip n'a de sens que pour le stand-in choisi, qui n'est pas sauvé non plus. Mémoriser le groupe entier (entité, cadence, boucle, clip) par effet dans `.casaeditor/vfx-preview.editor.json`, sur le modèle de `CutscenePreviewSettings`, serait un autre plan (O1). |
| P6 | Pas d'Undo/Redo : ce ne sont pas des éditions du document, comme `Preview entity` et `Steps per second`. Changer un réglage redémarre l'aperçu au pas 0, en gardant la pause. |

## Règles d'exécution pour l'agent

- Branche `chantier/vfx-preview-clip`, jamais `main`, ni push ni fusion. Une tâche, un commit, `git add` fichier par fichier ; 🚧 au départ, statut et note de résultat dans le même commit ; jamais de 🚧 en fin de session. Inconnue bloquante : ⚠️, question dans « Points ouverts », arrêt.
- Suivre `AGENTS.md`. Code éditeur seulement (`CasaEngine.EditorServices`, `CasaEngine.Editor`) ; `CasaEngine` et les formats ne changent pas. Pas d'allocation ni de LINQ dans `AdvanceStep` ; la cutscene du clip se construit au départ. Docs, ADR et commits en anglais ; D-23 sur chaque commit.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

`dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet build CasaEngine.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `bash Tools/check-docs.sh --strict` sans nouvelle erreur. Recette de l'auteur dans l'éditeur sur `AnchorStepPose.vfx`, comparée à la démo.

## Phase 1 — Clip sur l'horloge de l'aperçu

### ⏳ T1.1 — Piloter le clip du stand-in dans la lecture de l'aperçu

- Objectif : P1 (données), P2, P3, P4 dans la lecture et le bilan de l'aperçu, et l'ADR-0350.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs`, `VisualEffectPreviewAssessment.cs`, `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs`, `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs` ; `docs/decisions/0350-*.md` et son index.
- Étapes :
  1. Ajouter à `VisualEffectPreviewPlayback` les membres additifs du clip (nom, vitesse, boucle ; pris au prochain `Start`, comme `StepsPerSecond`). Créer et libérer le directeur du clip avec celui de l'effet (`EnsureDirector`, `ReleaseDirector`, `Stop`) ; aucun directeur sans clip.
  2. Au départ, construire la cutscene en mémoire (rôle déclaré, `PlayClip` vitesse et boucle, attente « none » suivie d'une attente au moins égale à la durée de l'effet ; à vérifier dans le code des actions avant d'écrire), appliquer l'ordre de P3, puis `Step()` du clip avant celui de l'effet dans `AdvanceStep`. Un échec du clip ne bloque pas l'effet : il le dit (P4).
  3. Donner au bilan l'information « clip piloté à pas actif » par un paramètre additif ; garder l'avis `step_start` sinon. `Probe` n'a pas besoin du clip ; le dire en commentaire si ce n'est pas évident.
  4. ADR-0350 (`Proposed`) : directeur de clip propre à l'aperçu, ordre de P3, non sauvé (P5).
- Validation : tests ciblés.
  - Sans clip : positions et nombre d'appels au monde identiques bit pour bit à `adb8d0b40` sur les cas existants.
  - Avec un clip linéaire (joint de `0` à `0,44 m` en un pas, 15 pas/s) : au pas 0, l'ancre `step_start` est à `0` et l'ancre logique à `0,22 m` ; mêmes bits qu'un hôte manuel (directeur du clip puis directeur de l'effet) ; même image au pas n en lecture continue, en pas à pas et après `ReplayTo` ; `follow` suit, prise figée immobile.
  - Boucle du clip plus courte que l'effet ; clip non bouclé tenu à sa fin ; vitesse 3 ; clip absent (`Degraded`, message) ; cadence 0 (le clip avance avec le monde, l'avis `step_start` reste).
- Commit : `feat(editor): drive a stand-in clip on the vfx preview clock`

### ⏳ T1.2 — Réglages de l'inspecteur, docs et recette

- Objectif : P1, P5 et P6 dans l'inspecteur ; recette prête.
- Fichiers : `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs`, `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`, `docs/engine/visual-effects.md`, `Projects/SkinnedAnimationSample/README.md`.
- Étapes :
  1. Ajouter les trois lignes ; la liste vient du stand-in courant et se relit quand `Preview entity` change ; valeur absente gardée et marquée « (missing) », comme `CutsceneChoiceValueEditor`. Changer une ligne redémarre l'aperçu (P6), sans historique ni marque de modification.
  2. Docs : ce que fait le clip de l'aperçu, l'ordre, la cadence 0, la non-sauvegarde. Recette du sample : ouvrir `Effects/AnchorStepPose.vfx`, `Preview entity` `AnchorPoseRig`, `Preview clip` `Soldier_Walk`, vitesse 3, 15 pas/s ; Step, Restart, déplacement dans le temps ; plus d'avis `step_start`, les quatre repères se séparent comme dans la démo.
- Validation : tests d'inspecteur (lignes présentes, liste du stand-in, « (missing) », aucune entrée d'historique, document non modifié, redémarrage) ; deux builds, suite de tests, `check-docs` ; lancement de l'éditeur sur le sample. La tâche reste 🧪 jusqu'à la recette de l'auteur.
- Commit : `feat(editor): choose the vfx preview stand-in clip`

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | P5 : l'auteur veut-il plutôt mémoriser tout le groupe `Preview` d'un effet dans `.casaeditor/vfx-preview.editor.json` ? Si oui, plan séparé, car l'entité, la cadence et la boucle ne sont pas sauvées aujourd'hui non plus. | T1.2 |

## Hors périmètre

- Runtime du jeu, `ClipDrive`, `CutsceneDirector`, formats `.vfx`, `.cutscene`, `.entity` ; ordre des directeurs dans un jeu ; plusieurs clips, fondu, instant de départ du clip ; un clip par rôle (le stand-in porte tous les rôles) ; aperçu des cutscenes.
