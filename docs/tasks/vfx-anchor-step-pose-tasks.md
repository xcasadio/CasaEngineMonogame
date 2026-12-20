# Plan agent IA — Pose de début de pas pour une ancre d'effet

Choix de l'auteur du 2026-12-20. **Plan à vérifier et à approuver ; exécution non lancée.** ADR-0349 réservée.

## Objectif

Permettre à une ancre d'articulation `.vfx` de lire la pose du début du pas du clip en cours, sans déplacer l'horloge du clip ni changer le résultat par défaut. À 15 pas/s, dans le cas mesuré, la lecture à `1/30 s` place un effet à environ 0,22 m de la première pose du clip qui vient de démarrer (`t = 0`).

## Modern equivalent

- **Unity** — Un effet enfant suit le `Transform` animé auquel il est parenté ; un effet détaché prend le transform disponible au moment de la lecture. Le [cycle normal d'une image](https://docs.unity3d.com/2023.2/Documentation/Manual/ExecutionOrder.html) place l'évaluation d'animation entre `Update` et `LateUpdate` : choisir le moment de la lecture importe. Le [parentage](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Transform.SetParent.html) ne choisit pas une pose historique. Cette comparaison ne suppose pas le même ordre en mode physique ou en évaluation manuelle.
- **Unreal** — Un [socket](https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-sockets-in-unreal-engine) est un point d'attache relatif à un os du composant squelettique. Une lecture ponctuelle dépend de la pose publiée par ce composant ; les [groupes de tick et leurs dépendances](https://dev.epicgames.com/documentation/en-us/unreal-engine/actor-ticking-in-unreal-engine) permettent d'ordonner le lecteur après le producteur. Le socket lui-même ne spécifie pas une phase de lecture.
- **Godot** — [`BoneAttachment3D`](https://docs.godotengine.org/en/stable/classes/class_boneattachment3d.html) recopie le transform d'un os. L'`AnimationPlayer` hérite du [mode de traitement d'`AnimationMixer`](https://docs.godotengine.org/en/stable/classes/class_animationmixer.html#enum-animationmixer-animationcallbackmodeprocess) : idle, physique ou avance manuelle par `advance()`. Une prise ponctuelle dépend de la pose déjà appliquée ; la documentation citée ne garantit pas l'ordre relatif de callbacks arbitraires.

**CasaEngine** garde cette séparation : l'animation produit une pose, l'ancre choisit laquelle elle lit. Un choix explicite par ancre est plus stable qu'un déplacement de `PlayEffect` dans la boucle : avant la pose du nouveau clip, on peut encore lire le clip précédent.

## État vérifié du dépôt (2026-12-20)

- Base `main` `6fad59280`, MGUI `eef1f783` ; branche `chantier/vfx-anchor-step-pose`. `CutsceneDirector.Play` programme le clip ; le premier `Step()` exécute `ClipDrive.Pose(0)`. Dans `Step`, les coroutines précèdent l'avance des effets ; `PlayEffect` appelé directement place les éléments de temps zéro immédiatement. Une action `PlayEffect` dans une séquence prend donc la pose disponible à sa lecture, selon l'ordre des actions (`CutsceneDirector.cs`, `CutsceneActionCoroutineFactory.cs`).
- `VisualEffectRuntime.BuildAnchor`, `Place` et `ReadIndependentPlacement` lisent l'ancre à l'activation puis selon `follow`. `TryReadRigidJoint` lit `CurrentModelPose` ; le chemin position seule passe par `TryGetSoundSourcePosition`, qui lit également `CurrentModelPose`. Aucun sélecteur de pose dans `EffectAnchorData`, `VisualEffectAssetJsonSerializer` ou l'inspecteur. Le sérialiseur écrit actuellement la version minimale : v1, v2 pour le placement étendu et v3 pour `velocity_frame` (ADR-0344 et ADR-0346 ; la politique de version minimale est aussi suivie par les ADR-0347 et ADR-0348).
- **L'échantillon existe déjà, mais ce n'est pas la pose précédente du rendu.** ADR-0333 : `CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)` fait évaluer par `ClipDrive.Pose` la pose modèle à `start + k / rate × speed`, dès `k = 0`, avec les règles de boucle et de fin du clip. `SkinnedMeshComponent.CameraAnchorPose` donne cette pose si elle reste valide ou `CurrentModelPose` sinon. Les instantanés du rendu (ADR-0321 à ADR-0323) dépendent des commits et de l'interpolation graphique ; ils ne sont pas une source pour la logique d'un effet.
- `VisualEffectAssetInspectorPanel.BuildAnchorRows` écrit via l'historique du document ; l'aperçu avance l'effet sur son propre directeur, avec une entité de substitution du monde d'aperçu, mais ne dirige pas de clip au pas sur celle-ci (`VisualEffectPreviewViewport`, `VisualEffectPreviewPlayback`). ADR-0345 laisse les raccourcis d'historique au document après validation de la saisie.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'ancre d'articulation peut demander la pose du début du pas. Sans demande, placement, rendu et temps du clip restent inchangés bit pour bit. |
| D2 | Revue indépendante du plan, puis accord de lancement ; recette de l'auteur avant toute fusion. |

## Règles d'exécution pour l'agent

- Travailler sur `chantier/vfx-anchor-step-pose`, jamais sur `main`, sans push ni fusion. Une tâche et un commit atomique à la fois, indexation fichier par fichier ; passer à 🚧 au départ, puis noter le résultat et le statut dans le même commit. Ne pas laisser de 🚧 en fin de session. En cas d'inconnue bloquante : ⚠️, question dans « Points ouverts », arrêt.
- Suivre `AGENTS.md` ; garder le runtime indépendant de l'éditeur. Tests ciblés par tâche, build des solutions concernées avant ✅. Un contrôle manuel manquant laisse la tâche en 🧪. Documentation moteur, ADR et commits en anglais.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `bash Tools/check-docs.sh --strict` ; aucune nouvelle erreur. Lancer la démo et ouvrir son `.vfx` catalogué dans l'éditeur avant de soumettre la recette. La démo fournit la preuve visuelle du nouvel échantillonnage ; les tests établissent le placement exact et la stabilité des valeurs par défaut.

## Phase 1 — Contrat, runtime et édition

### ⏳ T1.1 — Choisir et lire la pose de l'ancre

- Objectif : ajouter `anchor.bone_pose_sample: "step_start"` aux ancres explicites d'éléments `mesh` et `particles`. Ce nom décrit **quand lire l'os**, pas quand naît l'effet ni comment convertir son décalage. Le choix appartient à l'ancre, comme `bone` et `follow` : des éléments d'un même effet peuvent choisir des poses différentes. Champ absent : pose logique actuelle ; `step_start` est la seule valeur écrite. Un os nommé sur une cible unique est requis, y compris via `child_path`. Aucune nouvelle clé `.cutscene` ou `.particle`.
- Fichiers : `VisualEffectElements.cs`, `VisualEffectAsset.cs`, `VisualEffectAssetJsonSerializer.cs`, `VisualEffectValidator.cs`, `VisualEffectRuntime.cs`, tests d'effets existants ; ADR-0349 `Proposed`, son index et [Visual effects](../engine/visual-effects.md).
- Étapes :
  1. Lire v1–v4. Écrire `version` et `schema_version` à 4 seulement si une ancre demande `step_start` ; sinon garder l'écriture minimale v1–v3, même après retrait du champ. Refuser la clé avant v4, hors d'une ancre admissible, sans os ou avec type/valeur invalide, avec le chemin du champ. Un lecteur v3 refuse v4.
  2. Pour `step_start` seulement, réutiliser l'échantillon déjà produit par le **directeur du clip** avec `sampleClipAnchorPoses: true`, sans deuxième évaluation ni allocation par pas. Employer la même source dans les lectures position seule et rigide, avec l'actuelle matrice monde du maillage ; garder les règles d'orientation, de décalage, de projection et de perte de cible. Ne pas toucher aux lecteurs par défaut, à `velocity_frame`, aux caméras, au son ni au temps du clip.
  3. Lire lors de la naissance effective de chaque élément, immédiate ou différée. `follow: false` conserve cette prise ; `follow: true` relit avant le placement et l'émission à chaque avance, sans déplacer les particules déjà nées en espace monde. À deux directeurs, avancer le producteur avant la lecture pour obtenir son échantillon du même pas ; ne pas réordonner les actions ni différer l'activation. Si le clip n'est pas produit au pas avec l'option, ou si l'échantillon est indisponible (pose composite, contraintes actives, root motion appliqué, animation remplacée), relire la pose logique. Un directeur d'effet continu suit cette même règle : il peut lire un échantillon valide d'une source pilotée, mais un clip continu n'en produit pas.
- Validation : `VisualEffectAssetSerializationTests`, `VisualEffectRuntimeTests`, `VisualEffectLegacyBaselineTests` et tests d'ancre caméra concernés. Vérifier les versions et rejets ; comparer au témoin de base les fichiers et les placements par défaut bit pour bit. À 15 pas/s, jouer un clip linéaire dont le joint passe de `0` à `0,44 m` en un pas, avec une ancienne pose distincte. `Play` → `Step` du producteur → `PlayEffect` dans le même pas : à la naissance `step_start` donne `0` et le témoin `0,22 m`, avec temps logique `1/30 s` dans les deux cas. Vérifier prise différée, suivi et prise figée au pas suivant, ancre rigide et position seule, repli sans échantillon et rejet d'une pose devenue périmée.
- Commit : `feat(vfx): sample bone anchors at the start of a driven step`

### ⏳ T1.2 — Éditer le choix et préparer la recette

- Objectif : rendre le choix lisible, annulable et observable sans code d'exemple extérieur.
- Fichiers : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewAssessment.cs`, leurs tests d'inspecteur et d'aperçu, `EffectAssetDemo.cs`, `Projects/SkinnedAnimationSample` et [notes de démo](../engine/demos-check-notes.md).
- Étapes :
  1. Dans `Anchor` des deux types d'élément, proposer `Bone pose sample` : `Current logical pose` (réinitialisation) / `Step start`, uniquement pour une cible unique avec os. Passer par l'historique du document ; retirer le réglage dans la même transaction si l'édition retire son os ou sa cible admissible.
  2. Garder le chemin runtime dans l'aperçu. Sur son entité de substitution ordinaire, afficher un avis non bloquant pour `step_start` : pose logique faute de clip piloté ; choisir une cadence de lecture pour l'effet ne suffit pas à produire l'échantillon. Ne pas substituer silencieusement une pose de rendu.
  3. Étendre « Visual effect asset demo » avec une cible articulée et deux repères distincts, même os et même clip, ancre par défaut contre `step_start` au déclenchement puis au pas suivant. Charger le `.vfx` catalogué également ouvrable dans l'éditeur. Noter comment mettre la démo en pause et avancer d'un pas ; vérifier le placement figé et suivi, puis présenter le cas à l'auteur.
- Validation : Undo/Redo et réinitialisation en une entrée, sauvegarde/réouverture v4 puis retour à la version minimale ; aperçu jouable avec avis et sans changement pour un effet témoin ; lancement de la démo et contrôle des deux prises.
- Commit : `feat(editor): edit and demonstrate vfx bone pose sampling`

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| P1 | Valider en revue le nom, la porte de production déjà existante et le repli documenté dans l'aperçu. | T1.1, T1.2 |

## Hors périmètre

- Modifier l'ordonnancement des directeurs, les poses de rendu, les clips ou leurs événements ; déplacer une ancre entière (racine comprise) à un instant passé ; réécrire les assets existants.
