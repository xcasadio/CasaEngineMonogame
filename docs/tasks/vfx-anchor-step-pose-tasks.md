# Plan agent IA — Pose de début de pas pour une ancre d'effet

Choix de l'auteur du 2026-12-20. **Plan vérifié, approuvé et lancé le 2026-12-20.** Décision : [ADR-0376](../decisions/0376-visual-effect-anchor-step-start-poses.md).

## Objectif

Permettre à une ancre d'articulation `.vfx` de lire la pose du début du pas du clip en cours, sans déplacer l'horloge du clip ni changer le résultat par défaut. À 15 pas/s, dans le cas mesuré, la lecture à `1/30 s` place un effet à environ 0,22 m de la première pose du clip qui vient de démarrer (`t = 0`).

## Modern equivalent

- **Unity** — Un effet enfant suit le `Transform` animé auquel il est parenté ; un effet détaché prend le transform disponible au moment de la lecture. Le [cycle normal d'une image](https://docs.unity3d.com/2023.2/Documentation/Manual/ExecutionOrder.html) place l'évaluation d'animation entre `Update` et `LateUpdate` : choisir le moment de la lecture importe. Le [parentage](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Transform.SetParent.html) ne choisit pas une pose historique. Cette comparaison ne suppose pas le même ordre en mode physique ou en évaluation manuelle.
- **Unreal** — Un [socket](https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-sockets-in-unreal-engine) est un point d'attache relatif à un os du composant squelettique. Une lecture ponctuelle dépend de la pose publiée par ce composant ; les [groupes de tick et leurs dépendances](https://dev.epicgames.com/documentation/en-us/unreal-engine/actor-ticking-in-unreal-engine) permettent d'ordonner le lecteur après le producteur. Le socket lui-même ne spécifie pas une phase de lecture.
- **Godot** — [`BoneAttachment3D`](https://docs.godotengine.org/en/stable/classes/class_boneattachment3d.html) recopie le transform d'un os. L'`AnimationPlayer` hérite du [mode de traitement d'`AnimationMixer`](https://docs.godotengine.org/en/stable/classes/class_animationmixer.html#enum-animationmixer-animationcallbackmodeprocess) : idle, physique ou avance manuelle par `advance()`. Une prise ponctuelle dépend de la pose déjà appliquée ; la documentation citée ne garantit pas l'ordre relatif de callbacks arbitraires.

**CasaEngine** garde cette séparation : l'animation produit une pose, l'ancre choisit laquelle elle lit. Un choix explicite par ancre est plus stable qu'un déplacement de `PlayEffect` dans la boucle : avant la pose du nouveau clip, on peut encore lire le clip précédent.

## État vérifié du dépôt (2026-12-20)

- Base `main` `6fad59280`, MGUI `eef1f783` ; branche `chantier/vfx-anchor-step-pose`. `CutsceneDirector.Play` programme le clip ; le premier `Step()` exécute `ClipDrive.Pose(0)`. Dans `Step`, les coroutines précèdent l'avance des effets ; `PlayEffect` appelé directement place les éléments de temps zéro immédiatement. Une action `PlayEffect` dans une séquence prend donc la pose disponible à sa lecture, selon l'ordre des actions (`CutsceneDirector.cs`, `CutsceneActionCoroutineFactory.cs`).
- `VisualEffectRuntime.BuildAnchor`, `Place` et `ReadIndependentPlacement` lisent l'ancre à l'activation puis selon `follow`. `TryReadRigidJoint` lit `CurrentModelPose` ; le chemin position seule passe par `TryGetSoundSourcePosition`, qui lit également `CurrentModelPose`. Aucun sélecteur de pose dans `EffectAnchorData`, `VisualEffectAssetJsonSerializer` ou l'inspecteur. Le sérialiseur écrit actuellement la version minimale : v1, v2 pour le placement étendu et v3 pour `velocity_frame` (ADR-0371 et ADR-0373 ; la politique de version minimale est aussi suivie par les ADR-0374 et ADR-0375).
- **L'échantillon existe déjà, mais ce n'est pas la pose précédente du rendu.** ADR-0360 : `CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)` fait évaluer par `ClipDrive.Pose` la pose modèle à `start + k / rate × speed`, dès `k = 0`, avec les règles de boucle et de fin du clip. `SkinnedMeshComponent.CameraAnchorPose` donne cette pose si elle reste valide ou `CurrentModelPose` sinon. Les instantanés du rendu (ADR-0348 à ADR-0350) dépendent des commits et de l'interpolation graphique ; ils ne sont pas une source pour la logique d'un effet.
- `VisualEffectAssetInspectorPanel.BuildAnchorRows` écrit via l'historique du document ; l'aperçu avance l'effet sur son propre directeur, avec une entité de substitution du monde d'aperçu, mais ne dirige pas de clip au pas sur celle-ci (`VisualEffectPreviewViewport`, `VisualEffectPreviewPlayback`). ADR-0372 laisse les raccourcis d'historique au document après validation de la saisie.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'ancre d'articulation peut demander la pose du début du pas. Sans demande, placement, rendu et temps du clip restent inchangés bit pour bit. |
| D2 | Revue indépendante du plan, puis accord de lancement ; recette de l'auteur avant toute fusion. |
| D3 | Réponse de l'auteur à O1 (2026-12-20) : au premier repli demandé par `step_start`, journaliser un avertissement qui nomme l'effet et l'élément, une seule fois par élément et par instance d'effet. Construire le message uniquement sur ce chemin. L'avis de l'aperçu reste visible. |

## Règles d'exécution pour l'agent

- Travailler sur `chantier/vfx-anchor-step-pose`, jamais sur `main`, sans push ni fusion. Une tâche et un commit atomique à la fois, indexation fichier par fichier ; passer à 🚧 au départ, puis noter le résultat et le statut dans le même commit. Ne pas laisser de 🚧 en fin de session. En cas d'inconnue bloquante : ⚠️, question dans « Points ouverts », arrêt.
- Suivre `AGENTS.md` ; garder le runtime indépendant de l'éditeur. Tests ciblés par tâche, build des solutions concernées avant ✅. Un contrôle manuel manquant laisse la tâche en 🧪. Documentation moteur, ADR et commits en anglais.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `python -I Tools/check_docs.py --strict` ; aucune nouvelle erreur. Lancer la démo et ouvrir son `.vfx` catalogué dans l'éditeur avant de soumettre la recette. La démo fournit la preuve visuelle du nouvel échantillonnage ; les tests établissent le placement exact et la stabilité des valeurs par défaut.

## Phase 1 — Contrat, runtime et édition

### ✅ T1.1 — Choisir et lire la pose de l'ancre

- Objectif : ajouter `anchor.bone_pose_sample: "step_start"` aux ancres explicites d'éléments `mesh` et `particles`. Ce nom décrit **quand lire l'os**, pas quand naît l'effet ni comment convertir son décalage. Le choix appartient à l'ancre, comme `bone` et `follow` : des éléments d'un même effet peuvent choisir des poses différentes. Champ absent : pose logique actuelle ; `step_start` est la seule valeur écrite. Un os nommé sur une cible unique est requis, y compris via `child_path`. Le même réglage peut être fourni par le code sur l'`EffectAnchorData` passé à `CutsceneDirector.PlayEffect`, pour les éléments sans ancre propre. Aucune nouvelle clé `.cutscene` ou `.particle` ; le lecteur `.cutscene` ne renseigne jamais le réglage.
- Fichiers : `VisualEffectElements.cs`, `VisualEffectAsset.cs`, `VisualEffectAssetJsonSerializer.cs`, `VisualEffectValidator.cs`, `VisualEffectRuntime.cs`, `SkinnedMeshComponent.cs` si nécessaire pour distinguer le repli d'un échantillon valide, tests d'effets et de caméra existants ; ADR-0376 `Proposed`, son index et [Visual effects](../engine/visual-effects.md).
- Étapes :
  1. Lire v1–v4. Écrire `version` et `schema_version` à 4 seulement si une ancre demande `step_start` ; sinon garder l'écriture minimale v1–v3, même après retrait du champ. Refuser la clé avant v4, hors d'une ancre admissible, sans os ou avec type/valeur invalide, avec le chemin du champ. Un lecteur v3 refuse v4. Dans `BuildAnchor`, appliquer les mêmes règles d'admissibilité à l'ancre effective, quelle que soit sa provenance, et refuser avec le contexte de l'élément les ancres fournies par le code sans os nommé, sans cible unique ou avec une valeur invalide.
  2. Pour `step_start` seulement, réutiliser l'échantillon déjà produit par le **directeur du clip** avec `sampleClipAnchorPoses: true`, sans deuxième évaluation ni allocation par pas. Employer la même source dans les lectures position seule et rigide, avec l'actuelle matrice monde du maillage ; garder les règles d'orientation, de décalage, de projection et de perte de cible. Le chemin par défaut ne consulte jamais `CameraAnchorPose` : ce getter peut effacer `_anchorState` lors d'une lecture invalide. Ne changer ni les caméras, ni le son, ni le temps du clip.
  3. Lire lors de la naissance effective de chaque élément, immédiate ou différée. `follow: false` conserve cette prise ; `follow: true` relit avant le placement et l'émission à chaque avance, sans déplacer les particules déjà nées en espace monde. **Contrat de l'hôte**, à écrire dans l'ADR et la doc : avancer le directeur du clip avant la prise de l'effet pour obtenir l'échantillon du même pas. Le moteur ne réordonne ni les directeurs ni les actions, et ne diffère pas l'activation. Le dernier échantillon valide reste disponible tant que le clip piloté reste figé. Si le lecteur passe avant le producteur au pas suivant, il lit donc encore le début du dernier pas produit, sans échec de lecture et sans calculer une pose future.
  4. Si `step_start` est demandé sans échantillon valide, relire la pose logique et appliquer D3 : au premier repli de l'élément dans cette instance d'effet, construire et journaliser l'avertissement avec leurs noms. Les prises suivantes ne construisent ni ne journalisent ce message. Le dernier échantillon encore valide n'est pas un repli. Ne pas prendre l'échantillon si la génération ou l'état d'animation a changé, si la révision de pose l'a invalidé, si l'état a repris sa lecture ou si son temps a changé. Les gardes existantes écartent aussi le graphe, le fondu, les couches actives, le root motion `Apply` et le post-traitement (foot lock ou contraintes actives). Un directeur d'effet continu peut lire une source pilotée valide ; un clip continu ou un producteur manuel sans l'option ne fournit pas d'échantillon.
  5. Documenter dans l'ADR et la doc que `velocity_frame` reste indépendant et lit toujours la pose logique. Même sur le même os, l'ancre peut prendre sa position au début du pas et le repère de vitesse son orientation au temps logique (milieu du pas pour le clip piloté).
- Validation :
  - `VisualEffectLegacyBaselineTests` et `VisualEffectAssetSerializationTests` : enregistrer les sorties UTF-8 des mêmes cas v1–v3 sur `6fad59280` et sur la branche (mêmes entrées, mise en forme et encodage), puis comparer les octets. Vérifier l'aller-retour v4, le retour à la version minimale et les rejets avec chemin. Comparer les placements par défaut aux valeurs de la base composante par composante sur les bits des flottants, sans tolérance. Vérifier qu'ajouter une ancre VFX par défaut dans le même pas, avant une ancre caméra sur le même os, ne modifie pas la lecture de la caméra.
  - `VisualEffectRuntimeTests` : à 15 pas/s, jouer un clip linéaire dont le joint passe de `0` à `0,44 m` en un pas, avec une ancienne pose distincte. `Play` → `Step` du producteur → `PlayEffect` dans le même pas : à la naissance `step_start` donne `0` et le témoin `0,22 m`, avec temps logique `1/30 s` dans les deux cas. Vérifier l'ordre inverse au pas suivant (début du dernier pas produit avant `Step`, début du nouveau après), les causes d'invalidation ci-dessus, la prise différée, le suivi et la prise figée, en position seule et en rigidité.
  - Sans échantillon valide, vérifier le placement sur la pose logique et exactement un avertissement nommant l'effet et chaque élément opt-in concerné, même après plusieurs avances. Une nouvelle instance avertit à son tour. Aucun avertissement pour le mode par défaut ni pour un échantillon encore valide.
  - Tester l'ancre passée par le code valide, son rejet sans os ou sans cible unique, et la priorité d'une ancre propre à l'élément. Avec un os dont l'orientation varie, vérifier que `step_start` change le placement des particules mais pas leur repère de vitesse indépendant sur ce même os.
- Commit : `feat(vfx): sample bone anchors at the start of a driven step`
- Résultat : deux solutions Debug sans erreur, 247 tests ciblés réussis. Sur les mêmes entrées que `6fad59280`, les sorties UTF-8 v1 à v3 (386, 426 et 475 octets) et les 15 composantes de placement historique sont identiques bit pour bit.

### ✅ T1.2 — Éditer le choix et préparer la recette

- Objectif : rendre le choix lisible, annulable et observable sans code d'exemple extérieur.
- Fichiers : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewAssessment.cs`, leurs tests d'inspecteur et d'aperçu, `EffectAssetDemo.cs`, `AnchorStepPose.vfx`, `AnchorPoseRig.entity`, `AssetInfos.json` et `README.md` sous `Projects/SkinnedAnimationSample`, [format et éditeur](../engine/visual-effects.md) et [notes de démo](../engine/demos-check-notes.md).
- Étapes :
  1. Dans `Anchor` des deux types d'élément, proposer `Bone pose sample` : `Current logical pose` (réinitialisation) / `Step start`, uniquement pour une cible unique avec os. Passer par l'historique du document ; retirer le réglage dans la même transaction si l'édition retire son os ou sa cible admissible.
  2. Garder le chemin runtime dans l'aperçu. Sur son entité de substitution ordinaire, afficher un avis non bloquant pour `step_start` : pose logique faute de clip piloté ; choisir une cadence de lecture pour l'effet ne suffit pas à produire l'échantillon. Ne pas substituer silencieusement une pose de rendu.
  3. Étendre « Visual effect asset demo » : au pas du déclenchement, lancer `PlayClip` pour la cible articulée avec `CreateCutsceneDirector(15, sampleClipAnchorPoses: true)`, puis avancer ce directeur avant `PlayEffect`. Comparer deux repères sur le même os (défaut et `step_start`), à la naissance et au pas suivant, en prise figée et suivie. Inscrire le `.vfx` dans `AssetInfos.json` et décrire l'ouverture de ce même asset dans le `README.md` du sample.
  4. Sélectionner la variante par `CASAENGINE_VFX_ANCHOR_STEP_POSE_SAMPLE` (chemin absolu du sample ou de sa copie). Documenter `CASAENGINE_EFFECT_DEMO_PAUSE_STEP` au pas de la naissance, **R** pour avancer d'un pas, **S** pour mettre en pause ou reprendre, **Espace** pour rejouer. Présenter la comparaison à l'auteur avant fusion.
- Validation : Undo/Redo et réinitialisation en une entrée, sauvegarde/réouverture v4 puis retour à la version minimale ; aperçu jouable avec avis et sans changement pour un effet témoin ; lancement de la démo et contrôle des deux prises.
- Commit : `feat(editor): edit and demonstrate vfx bone pose sampling`

- Recette de l'auteur (démo puis éditeur) : acceptée le 2026-12-20 (« recette OK »). L'aperçu de l'éditeur n'anime pas l'entité de prévisualisation : le mouvement se juge dans la démo. Vérification indépendante : CONFIRMED.
- Résultat : builds Debug éditeur et moteur à 0 erreur (4 et 189 avertissements) ; 328/328 tests ciblés, 13 448/13 449 dans la suite complète. Seul `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, déjà instable, a échoué (240 octets pour 0 attendu), puis réussi seul (1/1). Le `.vfx` s'ouvre dans l'éditeur ; le test d'aperçu passe aussi avec le sample final. La capture de la démo au pas 1 montre quatre repères distincts ; le journal des pas 0 et 1 confirme que la paire figée ne bouge pas et que les deux repères suivis changent de position. Reste la recette de l'auteur, avant fusion.

## Points ouverts

Aucun. O1 est clos par la réponse de l'auteur du 2026-12-20 (D3).

## Hors périmètre

- Modifier l'ordonnancement des directeurs, les poses de rendu, les clips ou leurs événements ; déplacer une ancre entière (racine comprise) à un instant passé ; réécrire les assets existants.
