# Plan agent IA — Gestes d'entité dans les cutscenes

Suite de [sequence-roles-events-tasks.md](sequence-roles-events-tasks.md) (ADR-0302). Une séquence d'action réutilisable, comme une attaque, doit savoir :
- jouer un clip d'un modèle à squelette ;
- tourner un acteur vers un autre ;
- l'approcher jusqu'à une distance ;
- le faire reculer ;
- le ramener à sa pose de départ ;
- jouer un son à sa position.

Ce plan ajoute ces gestes génériques aux cutscenes, sur le modèle des moteurs modernes : Anim Montage et tâches d'IA « Move To » ou « Rotate To » d'Unreal, pistes d'animation et de transform de la Timeline d'Unity, AnimationPlayer de Godot.

Les décisions de principe sont celles du plan précédent :
- actions génériques, le jeu répond par `Event` ;
- l'arbre d'actions reste le modèle sauvegardé ;
- les rôles sont liés au lancement.

Les choix propres à ce plan sont les points P1 à P8. **Plan approuvé par l'auteur le 2026-12-11 : P1 à P8 = (a). Le code ne commence que sur son signal de lancement.**

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le plan livre, en ajouts seulement :

1. **`PlayClip`** : jouer un clip nommé d'un modèle à squelette, avec :
   - la boucle ;
   - l'attente de la fin ou non ;
   - la tenue de la dernière image ;
   - la vitesse ;
   - le fondu d'entrée.
2. **`FaceEntity`** : tourner une entité vers une autre autour de l'axe vertical du monde, d'un coup ou sur une durée.
3. **`MoveRelative`** : approcher une entité d'une autre, jusqu'à une distance d'arrêt, sur une durée, en ligne droite. La distance peut dépendre de la cible (P3).
4. **`MoveBy`** : déplacer une entité d'un décalage exprimé dans son propre repère, d'un coup ou sur une durée.
5. **`RestoreTransform`** : ramener une entité liée à un rôle à sa position et/ou à son orientation du début de la lecture, d'un coup ou sur une durée.
6. **`PlaySound` sur une entité** : un champ `entity` facultatif. Le son est joué à la position de l'entité, avec le réglage spatial de l'asset son.
7. **Éditeur** :
   - catalogue, propriétés typées, résumé, document en lecture seule et fidélité du chargement pour chaque ajout ;
   - durées déclarées redimensionnables pour `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` ;
   - une barre à la durée du clip pour `PlayClip`, quand l'aperçu la connaît.
8. **ADR, démo, documentation, tests.**

## État vérifié du dépôt (2026-12-11)

Base : `chantier/sequence-roles-events` à `c6e1ad2d4` (plan précédent terminé, non fusionné dans `main`). Branche de ce plan : `chantier/sequence-entity-gestures`, créée de cette base (O1).

- **Clips à squelette.**
  - `SkinnedMeshComponent` offre :
    - `PlayAnimation(name, loop)`, `CrossFadeToAnimation(index, seconds, loop)` ;
    - `StopAnimation`, `PauseAnimation`, `ResumeAnimation`, `SeekAnimation(seconds)` ;
    - `AnimationPlaybackSpeed`, `AnimationTimeSeconds`, `IsAnimationPlaying`, `AnimationClips` ;
    - les événements `AnimationFinished`, `AnimationLooped` et `AnimationEventTriggered` (`CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:170-568`).
  - `AnimationClip` a `Name`, `DurationSeconds`, `LoopPeriodSeconds` et `EventTrack` (`CasaEngine/Framework/Animations/AnimationClip.cs:88-106`).
  - La fin d'un clip non bouclé est signalée une fois (`AnimationController.cs:504-510`). La pose tenue après la fin n'est pas relue ici (O2).
- **Son.**
  - `PlaySound` des cutscenes joue par `audioService.PlaySound(asset, overrides, owner)`, sans position (`CutsceneActionCoroutineFactory.cs:633-651`).
  - `AudioService.PlaySoundAt(asset, position, overrides, owner)` existe (`CasaEngine/Framework/Audio/AudioService.cs:681`), et `SoundEmitterComponent` l'emploie pour un asset dont le `SpatialMode` n'est pas `None` (`SoundEmitterComponent.cs:162-170`).
  - `SoundPlaybackOverrides` porte volume, pan, hauteur, boucle et bus (`SoundPlaybackOverrides.cs:7-51`).
- **Qui pilote le transform.** Trois écrivains peuvent écraser un geste :
  - un corps physique dynamique recopie sa pose dans son parent à chaque update (`PhysicsBaseComponent.cs:196-207`) ;
  - un corps cinétique, à l'inverse, suit la scène (`SyncTransformFromScene`, `PhysicsBaseComponent.cs:190-194`) ;
  - un `CharacterControllerComponent` écrit `Position` (`CharacterControllerComponent.cs:1168`), et sur un walk mesh aussi `Orientation` (`CharacterControllerComponent.WalkMesh.cs:356-375`) ; le pont de root motion écrit `Orientation` (`CharacterControllerRootMotionBridgeComponent.cs:93`).
- **Transform.** `SceneComponent` expose `LocalPosition`, `LocalOrientation`, `Position`, `Orientation` et `Forward` (= `Vector3.Forward` tourné, soit −Z local) (`SceneComponent.cs:95-222`). L'axe vertical d'un monde vient de sa politique d'espace (`SimulationSpacePolicy`, `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:21`) ; la façon de le lire depuis un monde est à établir en T1.2 (O3).
- **Cutscenes (après le plan précédent).**
  - Les rôles se lient au lancement, et une action résout `$nom` en référence d'entité à son démarrage.
  - Une lecture a sa propre horloge, plusieurs lecteurs coexistent sur un monde, et `Event` prévient le jeu.
  - Les actions de mouvement existantes (`MoveTo`, `NavigateTo`) passent par un `CharacterControllerComponent` ou un agent de navigation. `MoveSprite` déplace un sprite.
  - Aucune action ne pose directement le transform d'une entité quelconque.
- **Éditeur.**
  - Les durées déclarées sont listées dans `CutsceneActionDuration` (huit types aujourd'hui). Les autres actions ont une durée mesurée par l'aperçu (`CutscenePlayTimings`).
  - Le catalogue, les propriétés, le résumé, le document en lecture seule et la fidélité suivent le patron qu'`Event` a suivi (T1.3 et T2.1 du plan précédent).
- **Démos à squelette** : `CasaEngine.Demos/Demos/AnimationBlendDemo.cs`, `AnimationIkDemo.cs`, `LoadingAModelDemo.cs`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Les gestes sont des actions génériques de cutscene. Ils visent une entité par nom ou par `$rôle`, comme les autres (ADR-0302). |
| D2 | Ajouts seulement : formats, API et comportements existants inchangés ; `PlaySound` sans `entity` joue comme avant. |
| D3 | Unités : secondes, mètres du monde, degrés pour les angles écrits dans l'asset. |
| D4 | Un geste interpolé suit l'horloge de la lecture (pas de la coroutine) et pose la valeur finale exacte à sa fin. |
| D5 | Les gestes calculent en coordonnées du monde et écrivent la pose du composant racine de l'entité. `RestoreTransform` relève et rend la pose **locale** du composant racine. L'horloge lue est `PlayElapsedSeconds`, avancée après les coroutines : un geste interpolé a une image de retard sur `Wait`, ce que l'ADR écrit. |

## Choix à faire approuver (la recommandation vient en premier)

| Réf | Question | Options |
|---|---|---|
| P1 | Quel composant joue le clip de `PlayClip` ? | **(a) Le `SkinnedMeshComponent` racine de l'entité, sinon le premier trouvé dans ses composants ; aucun, ou un clip absent, fait échouer l'action avec le nom de l'entité et du clip.** (b) Un champ `component` qui nomme le composant. |
| P2 | Que fait `PlayClip` avec `wait: "end"` quand la lecture est arrêtée ? | **(a) Rien : le clip continue, comme `MoveSprite` laisse son sprite (on n'annule pas un geste visuel).** (b) Le clip est arrêté. |
| P3 | Comment la distance d'arrêt de `MoveRelative` dépend-elle de la cible ? | **(a) Paramètres de lecture nommés.** `Play(asset, roles, parameters)` reçoit en plus des nombres nommés. `MoveRelative` a `stop_distance` (mètres) et `stop_distance_add` (nom d'un paramètre, facultatif), ajouté à la distance. Le jeu calcule, par exemple, la taille de la cible. C'est générique, comme les paramètres d'un Gameplay Cue d'Unreal. (b) Un rayon lu par le moteur sur l'entité cible (boîte englobante) : la valeur dépend du maillage, pas d'une règle du jeu. |
| P4 | Autour de quel axe `FaceEntity` tourne-t-il, et quel est l'avant d'un modèle ? | **(a) Autour de l'axe vertical du monde (O3).** L'avant est `Forward` (−Z local), avec un champ `yaw_offset_degrees` pour un modèle tourné autrement. (b) Un axe et un avant écrits dans chaque action. |
| P5 | Quelle pose rend `RestoreTransform` ? | **(a) La pose qu'avait l'entité liée au rôle au lancement de la lecture, relevée par `Play` pour chaque rôle lié.** L'action n'accepte qu'un `$rôle` : le validateur refuse un nom simple. (b) Une pose relevée au premier geste de la lecture sur l'entité. |
| P6 | `PlaySound` sur une entité suit-il l'entité ? | **(a) Non : position au départ du son.** Les sons d'action sont courts ; un son qui suit son entité reste le rôle de `SoundEmitterComponent`. (b) Oui, position mise à jour à chaque image. |
| P8 | Que fait un geste de transform (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) sur une entité dont le transform est piloté par un autre système ? | **(a) Il échoue au démarrage, avec l'entité et la raison nommées, si l'entité porte un corps physique dynamique ou un `CharacterControllerComponent` : le geste ne pourrait pas tenir D4, et le moteur n'a pas de règle pour suspendre ces systèmes.** Un corps cinétique suit la scène : le geste est permis. Root motion d'un `PlayClip` : hors périmètre, l'action ne l'active ni ne le consomme. Suspendre un contrôleur pendant un geste viendra, si besoin, dans un plan à part. (b) Le geste passe par l'API du contrôleur (déplacement demandé) : la valeur finale n'est plus garantie. |
| P7 | La timeline donne-t-elle à `PlayClip` la durée du clip ? | **(a) Oui quand l'aperçu a un monde où l'entité (nom simple) a le clip : durée du clip divisée par la vitesse.** Sinon la durée est mesurée par l'aperçu, comme aujourd'hui. Redimensionner un clip pour en changer la vitesse vient avec les lignes par rôle, dans un plan d'éditeur ultérieur. (b) Seulement la durée mesurée. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/sequence-entity-gestures`**, créée de `chantier/sequence-roles-events` (O1). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin :
  1. lancer la validation indiquée ;
  2. remplacer l'icône par `✅`, `🧪` ou `⚠️` ;
  3. ajouter une courte note de validation sous la tâche ;
  4. **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer.** Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. **Tests** : construire `CasaEngine.Tests/CasaEngine.Tests.csproj` explicitement, puis `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Les tests d'allocation instables connus, nommés dans le plan précédent, se relancent seuls avant d'être comptés.
- **Ajout d'un type d'action.** Il touche, dans la même tâche, les tests de l'éditeur qui parcourent tous les types (catalogue, propriétés, résumé), comme `Event` l'a fait (O4 du plan précédent). Une tâche runtime d'action inclut donc le cœur éditeur de cette action : entrée du catalogue, propriétés typées, résumé.
- **Chemins chauds** : un geste interpolé ne fait ni LINQ ni allocation par image. La cible est résolue au démarrage de l'action.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais. Les exemples restent génériques.
- **Ne jamais laisser une tâche en 🚧** ; `git add` fichier par fichier.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- Les deux solutions buildent. La suite de tests passe, et les tests de cutscene existants passent sans modification, hors tables des tests qui parcourent tous les types.
- La démo T3.1 montre une attaque générique jouée par deux paires d'acteurs, avec le même asset et deux lecteurs :
  - l'attaquant se tourne vers sa cible, l'approche en jouant un clip, déclenche `Event` à l'impact, recule et revient à sa pose ;
  - la cible joue un clip de réaction lancé par le code de la démo à l'`Event`.
- L'éditeur ouvre, édite et enregistre chaque nouvelle action sans perte de fidélité.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR des gestes d'entité

- Objectif : enregistrer P1 à P8 et D5, le compteur `AnimationPlayGeneration` tels que l'auteur les a tranchés, avec le format de chaque action et l'API des paramètres de lecture (P3), au statut `Proposed`.
- Fichiers : `docs/decisions/0303-<titre>.md` (numéro revérifié), `docs/decisions/README.md`.
- Validation : contrôle des docs (`bash Tools/check-docs.sh --strict`, ou sa copie sans la boucle d'information SIZE si le script dépasse le délai, comme en T3.1 du plan précédent ; le dire dans la note).
- Note (2026-12-11) : ADR-0303 `Proposed`, indexée. Contrôle des docs : le script du dépôt dépasse le délai dans sa boucle d'information SIZE ; sa copie sans cette boucle (`--root` du dépôt) donne 0 violation.
- Commit : `docs(decisions): record entity gestures in cutscenes`

## Phase 1 — Runtime (et cœur éditeur de chaque action)

### ✅ T1.1 — `PlayClip`

- Objectif : `PlayClip { entity, clip, loop (false), wait ("end" | "none", défaut "end"), hold (false), speed (1), fade_seconds (0) }`.
  - `wait: "end"` termine l'action à la fin du clip. Un clip en boucle avec `wait: "end"` est refusé par le validateur.
  - `wait: "end"` ne bloque jamais la lecture : si le composant ne joue plus le clip lancé par cette action (un autre `PlayAnimation` ou `PlayClip` l'a remplacé, ou `StopAnimation` l'a arrêté), l'action se termine à l'update où elle le constate. Si l'entité quitte le monde, l'action échoue comme pour une entité introuvable. Le constat lit un compteur ajouté au composant (ajout d'API) : `SkinnedMeshComponent.AnimationPlayGeneration`, augmenté par chaque `PlayAnimation`, `CrossFadeToAnimation`, `PlayAnimationGraph` et `StopAnimation`, comme le `PlayGeneration` des sprites vidéo et des pistes caméra que lisent leurs attentes (`CutsceneActionCoroutineFactory.cs:276-283`, `327-334`). L'action note la valeur après son propre appel ; toute autre valeur signifie qu'un autre appelant a pris le composant. `CurrentAnimationIndex`, qui rend encore le clip sortant pendant un fondu, n'est pas employé.
  - `hold: true` garde la dernière image après la fin.
  - Échec si aucun composant ou clip (P1). Arrêt de la lecture : P2.
- Fichiers : `SkinnedMeshComponent.cs` (le compteur), `CutsceneActionTypes.cs`, `PlayClipCutsceneActionData.cs` (nouveau), sérialiseur, validateur, fabrique, `CutsceneRoles.cs` (le champ `entity`) ; cœur éditeur (`CutsceneActionCatalog.cs`, `CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`) ; tests.
- Étapes :
  1. O2 : lire si le contrôleur tient la dernière pose d'un clip non bouclé après sa fin. S'il ne la tient pas, `hold` met l'animation en pause sur la dernière image ; écrire la preuve dans la note.
  2. Données, validation, exécution, tests :
     - fin attendue ;
     - `wait: "none"` ;
     - boucle ;
     - vitesse : la fin attendue arrive à durée / vitesse ;
     - fondu ;
     - clip absent ;
     - entité sans squelette ;
     - lecture arrêtée ;
     - par `$rôle` ;
     - compteur : chaque `PlayAnimation`, `CrossFadeToAnimation`, `PlayAnimationGraph` et `StopAnimation` l'augmente ;
     - son propre fondu (`fade_seconds` > 0) ne termine pas l'action au début du fondu ;
     - clip remplacé par un autre clip, clip arrêté par `StopAnimation`, même clip relancé en boucle par un autre appelant : l'action se termine dans l'update suivante ;
     - entité retirée du monde : l'action échoue dans l'update suivante.
  3. `fade_seconds` passe par `CrossFadeToAnimation`, qui prend un index : le nom est résolu dans `AnimationClips` (`TryGetAnimationIndex` est sur le runtime d'animation, pas sur le composant).
- Validation : build et tests ; les tests de clip utilisent un modèle de test existant du dépôt, ou un `RiggedModel` construit en code. Si aucun des deux n'est possible sans GPU, test GPU comme ceux de `CasaEngine.Tests/Video/`.
- Note (2026-12-11) : fait, sans GPU (le `SkinnedMesh` de test est construit en code, comme dans `SkinnedMeshComponentPlaybackTests`).
  - **O2, répondu : la dernière pose est déjà tenue.** `AnimationState.Update` cale un clip non bouclé sur sa durée et passe `IsPlaying` à faux (`AnimationState.cs:71-72`) ; `AnimationController.EvaluateStateTransition` rééchantillonne le même état à chaque update, même à l'arrêt (`AnimationController.cs:420-425`). `hold` n'ajoute donc aucun code d'exécution : le champ est lu, validé, sauvegardé, et un test fige la pose tenue après la fin, `hold` vrai ou faux. Ce que `hold: false` devrait faire de plus (par exemple revenir à la pose de référence) n'est écrit nulle part : à trancher si l'auteur le veut.
  - Ajouts : `SkinnedMeshComponent.AnimationPlayGeneration` (public, +1 par `PlayAnimation(nom, boucle)` qui trouve son clip, `PlayAnimation(index, boucle)`, les deux `CrossFadeToAnimation(..., boucle)`, `PlayAnimationGraph`, `StopAnimation`, ce qui couvre les surcharges qui les appellent ; conservé quand le runtime d'animation est recréé) et `HasAnimationEnded` (interne, sans allocation : fin atteinte de l'état courant, et aucun fondu en cours, sinon la fin du clip sortant ferait finir l'action au début de son propre fondu ; vrai aussi sans état ni graphe). L'action sonde ces deux valeurs, après avoir vérifié par référence que l'entité est dans le monde.
  - Choix de l'agent, hors texte du plan : `speed` doit être strictement positif et `fade_seconds` positif ou nul (validateur) ; `speed` est toujours appliqué à `AnimationPlaybackSpeed`, même à 1, et le composant le garde pour les clips suivants (aucune restauration) ; catégorie `Animation` ajoutée au catalogue.
  - Tests : 35 dans `PlayClipCutsceneActionTests` (dont les cas du plan et un test d'allocation de l'attente), plus les tables des tests éditeur qui parcourent tous les types. Builds des deux solutions : 0 erreur. Suite complète : 11386 réussis, 0 échec, aucun test instable rejoué.
- Commit : `feat(cutscenes): play a skeletal clip from a cutscene`

### ✅ T1.2 — `FaceEntity`

- Objectif : `FaceEntity { entity, toward, seconds (0), yaw_offset_degrees (0) }`. L'entité tourne autour de l'axe vertical du monde (P4, O3) pour que son avant vise `toward`. Le chemin est le plus court, interpolé sur `seconds`, avec la valeur exacte à la fin (D4).
- Fichiers : comme T1.1 pour un nouveau type ; tests.
- Étapes :
  1. O3 : établir comment une action lit l'axe vertical du monde. Si aucune source n'est sûre, ⚠️ et question.
  2. Tests :
     - instantané ;
     - interpolé à mi-temps ;
     - décalage d'angle ;
     - cible au même point (aucune rotation, pas de NaN) ;
     - par `$rôle` pour les deux entités.
     - P8 : entité à corps dynamique, entité à `CharacterControllerComponent` (échec nommé, pose inchangée), entité à corps cinétique (pose finale exacte).
- Note (2026-12-11) : fait, sans GPU.
  - **O3, répondu : l'axe vertical d'une action vient de `world.PhysicsWorld?.SpacePolicy?.Up ?? Vector3.Up`**, la règle de `CharacterControllerComponent.ResolveUp` (`CharacterControllerComponent.cs:768`). Elle est dans l'aide interne `CutsceneActionCoroutineFactory.ResolveUp(World)`, que T1.3 reprend.
  - Calcul : le vecteur vers `toward` et l'avant de l'entité (`Vector3.Forward` tourné) sont projetés sur le plan perpendiculaire à l'axe vertical ; le lacet est l'angle signé entre les deux, plus `yaw_offset_degrees` (positif : sens trigonométrique vu d'en haut, règle de la main droite), appliqué autour de l'axe vertical à l'orientation courante (le reste de l'orientation est conservé). Même point dans le plan : aucune rotation, durée respectée. L'interpolation est un `Quaternion.Slerp` sur l'horloge de la lecture (`PlayElapsedSeconds`, lue après un `yield return null`), sans allocation par update (test d'allocation). Aucune action existante ne suit cette horloge (`FadeScreen` somme le `DeltaTime` de la coroutine, `MoveSprite` et `TintSprite` confient le temps au sprite) : l'action lit donc `PlayElapsedSeconds` directement, comme D4 et D5 le demandent.
  - **P8 : l'aide interne `GetTransformDriverReason(Entity)`** (réutilisable par T1.3 et T1.4) rend la raison ou null. Dynamique : un `PhysicsBaseComponent` dont `PhysicsType` est `Dynamic`, cherché dans l'arbre du composant racine puis dans les composants de l'entité (et leurs enfants). Contrôleur : un `CharacterControllerComponent` parmi les composants de l'entité. Un corps `Kinetic` ou `Static` passe. L'action échoue au démarrage, la pose est inchangée, le message nomme l'entité et la raison.
  - Ajouts de l'agent, hors texte du plan : (1) `CutsceneRoles.GetTowardReference` et le validateur refusent un `$rôle` non déclaré dans `toward` (`FaceEntity.toward '$x' is not a declared role of the cutscene.`) ; (2) dans un monde où l'avant de l'entité est parallèle à l'axe vertical (par exemple l'identité en Z vers le haut, dont l'avant -Z regarde vers le bas), aucun lacet ne peut le viser : l'action échoue en nommant l'entité, au lieu de ne rien faire en silence ; (3) catégorie `Movement` du catalogue, placée après `NavigateTo` : le menu d'ajout regroupe les catégories par séries contiguës.
  - Limites connues : le renommage d'un rôle dans l'éditeur (`CutsceneRoleEditing`, `SetCutsceneRolesCommand`) ne lit que `entity` ; une référence `$rôle` dans `toward` n'est ni suivie au renommage ni comptée comme usage du rôle. À traiter avec T2.1 ou un plan d'éditeur. De plus, `SceneComponent.Orientation` additionne les quaternions du parent au lieu de les composer : le geste est correct pour une entité sans entité parente, ce que les tests couvrent.
  - Tests : 32 dans `FaceEntityCutsceneActionTests` (Z vers le haut construit avec un vrai `PhysicsWorld` et `Identity3dZUpSimulationSpacePolicy`, donné au monde comme le font les tests du contrôleur), plus les trois tables des tests éditeur. Builds des deux solutions : 0 erreur. Suite complète : 11428 tests, 11427 réussis au premier passage ; l'échec restant, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (instable connu), réussit relancé seul. Un premier passage avait révélé le test du menu d'ajout (catégories contiguës), corrigé.
- Commit : `feat(cutscenes): turn an entity toward another from a cutscene`

### ✅ T1.3 — Paramètres de lecture et `MoveRelative`

- Objectif (P3 (a)) :
  - `Play(asset, roles, parameters)`, avec `parameters` en `IReadOnlyDictionary<string, float>` ; les surcharges existantes restent.
  - `MoveRelative { entity, toward, stop_distance, stop_distance_add (facultatif), seconds, keep_height (true) }`. L'entité va en ligne droite vers le point situé à la distance d'arrêt de `toward`, sur la droite qui les joint, en `seconds`, avec interpolation linéaire et la valeur exacte à la fin.
  - `keep_height` garde sa hauteur selon l'axe vertical (O3).
  - Un paramètre nommé mais non fourni rend la lecture `Invalid` avec un message qui le nomme, comme un rôle non lié.
- Fichiers : `CutsceneDirector.cs` (paramètres copiés, contrôlés, rendus à la fin comme les liaisons), nouveau type d'action comme T1.1 ; tests.
- Étapes : tests :
  - arrivée exacte ;
  - mi-parcours ;
  - distance augmentée d'un paramètre ;
  - paramètre manquant ;
  - déjà plus près que la distance d'arrêt (aucun mouvement, durée respectée) ;
  - même point ;
  - lecture arrêtée en cours de route (l'entité reste où elle est) ;
  - deux lectures avec des paramètres différents.
  - P8 : corps dynamique et `CharacterControllerComponent` refusés.
- Note (2026-12-11) : fait, sans GPU.
  - **Paramètres de lecture.** `CutsceneDirector.Play(asset, roles, parameters)` (`IReadOnlyDictionary<string, float>`, ajout ; les trois autres surcharges sont inchangées et ne passent aucun paramètre). Les paramètres sont copiés dans un dictionnaire ordinal du directeur avant la validation, vidés à chaque `PlayCore`, après une lecture invalide et dans `RaiseEnded` avant les gestionnaires, comme les liaisons de rôles. Le contrôle (`ReportMissingParameters`) parcourt l'arbre d'actions (`Sequence`, `Parallel`, `Repeat`, `At`) et ajoute une erreur par action qui nomme un paramètre non fourni, avec son chemin : `Play parameter 'x' of cutscene 'y' is not supplied, and MoveRelative reads it.` La lecture est alors `Invalid`. Un paramètre que personne ne lit est ignoré. Accès des actions : `CutsceneDirector.TryGetPlayParameter` (interne). Règles de nom et lecture du champ d'une action : nouvelle classe publique `CutscenePlayParameters` (`IsValidName`, `GetParameterReference`), que T2.2 réutilisera pour l'aperçu.
  - **`MoveRelative`** (champs `entity`, `toward`, `stop_distance` (0), `stop_distance_add` (facultatif, écrit seulement s'il est non nul), `seconds` (0), `keep_height` (true)). Calcul au démarrage : `d = stop_distance + paramètre` ; avec `keep_height`, le décalage `position de départ - position de toward` est projeté sur le plan perpendiculaire à `ResolveUp(world)` et la composante selon l'axe vertical est gardée ; la cible est `toward + décalage_plan * d / |décalage_plan| + composante verticale`. Une entité déjà à `d` ou plus près, ou confondue avec `toward` dans le plan de mesure, ne bouge pas, et l'action dure quand même `seconds` (aucune écriture de position). Interpolation `Vector3.Lerp` sur `PlayElapsedSeconds` lu après `yield return null`, position finale exacte (D4), sans allocation par update (test). La pose écrite est `Position` du composant racine (D5) ; une entité enfant reste une limite documentée (O6). P8 : `GetTransformDriverReason`, comme `FaceEntity`. Une lecture arrêtée laisse l'entité où elle est.
  - Choix de l'agent, hors texte du plan : (1) règle de nom d'un paramètre = celle des rôles (lettres ASCII, chiffres, `-`, `_`), faute de meilleure règle existante ; un nom vide vaut « aucun paramètre » (écrit tel quel, il fait l'aller-retour) ; (2) la distance finale (`stop_distance` plus paramètre) négative ou non finie fait échouer l'action en nommant l'entité, au lieu d'être ramenée à 0 en silence ; (3) la nouvelle surcharge refuse, comme celle des rôles, `roles` et `parameters` nuls (un asset sans rôle passe un dictionnaire vide) ; (4) `CutsceneRoles.GetEntityReference` et `GetTowardReference` lisent `MoveRelative` (le validateur contrôle donc `$rôle` dans les deux champs) ; (5) catégorie `Movement` du catalogue, après `FaceEntity` ; le champ `stop_distance_add` est un texte simple dans l'éditeur (aucune sémantique de paramètre n'existe).
  - Limite connue : l'édition des rôles (`CutsceneRoleEditing`) ne suit toujours pas `toward` (T2.1).
  - Tests : 38 cas dans `MoveRelativeCutsceneActionTests` (26 tests, la table de validation compte 12 lignes) et 11 dans `CutscenePlayParameterTests`, plus les trois tables des tests éditeur. Builds des deux solutions : 0 erreur. Suite complète : 11492 tests, 11491 réussis au premier passage ; l'échec restant, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (instable connu), réussit relancé seul.
- Commit : `feat(cutscenes): move an entity relative to another, with play parameters`

### ✅ T1.4 — `MoveBy` et `RestoreTransform`

- Objectif :
  - `MoveBy { entity, offset { x, y, z }, seconds (0) }`, un décalage dans le repère de l'entité au démarrage de l'action ;
  - `RestoreTransform { entity, position (true), rotation (true), seconds (0) }` (P5 (a)). `Play` relève la pose de départ de chaque entité liée à un rôle. Le validateur refuse un nom simple et une action où `position` et `rotation` sont tous deux faux.
- Fichiers : `CutsceneDirector.cs` (poses de départ relevées et rendues avec les liaisons), deux nouveaux types ; tests.
- Étapes : tests :
  - recul instantané ;
  - décalage interpolé ;
  - retour de la position seule, de l'orientation seule, des deux ;
  - retour interpolé ;
  - deux lectures sur deux entités ;
  - pose relevée au lancement et non au premier geste.
  - entité enfant : la pose rendue est la pose locale ;
  - P8 : corps dynamique et `CharacterControllerComponent` refusés pour les deux actions.
- Note (2026-12-11) : fait, sans GPU.
  - **`MoveBy`** (champs `entity`, `offset` (zéro), `seconds` (0)). Au démarrage : résolution (rôle ou nom), contrôle P8 (`GetTransformDriverReason`), lecture de la position et de l'orientation du monde du composant racine ; cible = position de départ + `offset` tourné par l'orientation de départ (le repère de l'entité à ce moment : une entité qui tourne pendant le déplacement arrive quand même au point calculé). `Vector3.Lerp` sur `PlayElapsedSeconds` lu après `yield return null`, position finale exacte (D4), sans allocation par update (test). Un décalage nul n'écrit rien et l'action dure quand même `seconds`. Écrit `Position` du composant racine. Une lecture arrêtée laisse l'entité où elle est.
  - **Format de `offset`** : objet JSON `{ "x", "y", "z" }`, la forme de `destination` (`MoveTo`, `NavigateTo`), écrit par `SaveVector3` et lu par `GetVector3` ; une valeur mal formée est une erreur de format nommant le champ (première version en tableau `[x, y, z]`, corrigée).
  - **`RestoreTransform`** (champs `entity`, `position` (true), `rotation` (true), `seconds` (0)). **Stockage des poses** : `CutsceneDirector` garde un dictionnaire ordinal `_rolePoses` (nom de rôle vers `RolePose`, structure de `LocalPosition` et `LocalOrientation`), conservé d'une lecture à l'autre (aucune allocation une fois agrandi). `RecordRolePoses` le remplit à `Play`, après la copie des liaisons et seulement si la lecture est valide, pour chaque entité liée qui a un composant racine ; il est vidé au début de chaque `PlayCore`, après une lecture invalide et dans `RaiseEnded` avant les gestionnaires. Accès des actions : `TryGetRolePose` (interne). Le validateur refuse un nom simple (`RestoreTransform.entity 'x' is not a role...`) et `position` et `rotation` tous deux faux. Au démarrage : résolution du rôle, contrôle P8, lecture de la pose locale courante, puis `Vector3.Lerp` et `Quaternion.Slerp` vers la pose enregistrée sur `PlayElapsedSeconds`, valeurs finales exactes ; seuls les composants cochés changent.
  - **O6** : `RestoreTransform` écrit `LocalPosition` et `LocalOrientation`, jamais `Orientation` du monde : il ne passe donc pas par l'addition de quaternions de `SceneComponent.Orientation` et rend exactement la pose enregistrée, y compris pour un composant racine qui a un parent. `MoveBy` lit `Orientation` du monde pour tourner le décalage et écrit `Position` : il reste juste pour une entité sans parent, et la limite d'O6 (T3.1) vaut pour une entité enfant dont la parenté tourne.
  - Ajout de l'agent, hors texte du plan : si l'entité liée n'avait pas de composant racine à `Play`, aucune pose n'est enregistrée pour son rôle et l'action échoue en nommant l'entité (garde de `TryStartRestoreTransform`, sans test dédié : une entité sans composant racine échoue avant, au contrôle du composant racine).
  - Tests : 65 cas dans `MoveByCutsceneActionTests` et `RestoreTransformCutsceneActionTests` (dont les tables de validation), plus les trois tables des tests éditeur (la liste des classes à `FormatErrors` passe à vingt et une). Builds des deux solutions : 0 erreur. Suite complète : 11575 tests ; premier passage, deux échecs, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` et `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` ; second passage, 11574 réussis et un seul échec (le premier cité). Les deux sont des instables connus et réussissent relancés seuls.
- Commit : `feat(cutscenes): offset an entity and restore its pose from a cutscene`

### ✅ T1.5 — `PlaySound` sur une entité

- Objectif : champ `entity` facultatif de `PlaySound`, écrit seulement s'il est donné (un fichier existant s'écrit à l'identique).
  - Avec une entité, le son est joué par `PlaySoundAt` à sa position au départ (P6).
  - Une entité introuvable fait échouer l'action comme les autres.
  - Sans entité, rien ne change.
- Fichiers : `PlaySoundCutsceneActionData.cs`, sérialiseur, validateur, `CutsceneRoles.cs`, fabrique, propriétés de l'éditeur ; tests (`CasaEngine.Tests/Audio/CutsceneAudioActionsTests.cs` et voisins).
- Note (2026-12-11) : fait, sans GPU ni périphérique audio (backend factice).
  - **Champ** : `PlaySoundCutsceneActionData.EntityName` (clé `entity`), facultatif. Écrit seulement s'il n'est ni nul ni vide : un fichier existant se réécrit à l'identique (test : un asset sans la clé se sauve sans la clé, et se recharge et se resauve identique ; un nom vide n'est pas écrit). Chargé comme les autres `entity` (`ReadString` : une valeur vide, blanche ou non textuelle est une erreur de format `PlaySound.entity must be a non-empty string`, relevée par le validateur). `CutsceneRoles.GetEntityReference` rend `entity` pour `PlaySound` : le validateur refuse un `$rôle` non déclaré, et l'édition des rôles (renommage, suppression) retrouve l'action par la propriété `entity` de l'éditeur.
  - **Exécution** : sans `entity`, le chemin `PlaySound(action, world, audioService)` est celui d'avant, inchangé. Avec `entity`, au démarrage de l'action : résolution par rôle ou par nom (`ResolveEntity`), puis lecture de la position du monde du composant racine (`AudioScenePose.GetWorldPosition`, comme `SoundEmitterComponent`), puis `AudioService.PlaySoundAt(asset, position, overrides, owner)` avec les mêmes `overrides` (volume de l'asset fois celui de l'action, bus) et le même propriétaire de voix (durée de vie `World` ou `Game`). Une entité introuvable, sortie du monde, ou sans composant racine fait échouer la lecture avec un message qui la nomme (`FailPlay`, comme `MoveBy`) : rien n'est joué. Action non bloquante comme avant ; la voix ne suit pas l'entité (P6).
  - **Asset non spatial** : `PlaySoundAt` sur un asset dont `SpatialMode` est `None` joue comme `PlaySound` (le mode spatial de la voix n'est pris de l'asset que si une position est donnée et que l'asset est spatial, `AudioService.cs:256-258`) : la position est alors sans effet, et le test le vérifie (volume plein à 40 m).
  - **Éditeur** : propriété `entity` de `PlaySound` (texte, sémantique `Entity`, facultative : une chaîne vide est permise et n'est pas écrite) ; le résumé ajoute `  at <entité>` seulement si l'entité est donnée (sans elle, le texte est identique). Le document en lecture seule et la fidélité de chargement restent à T2.1.
  - **Tests** : 12 dans `CasaEngine.Tests/Cutscenes/PlaySoundAtEntityCutsceneActionTests.cs`, 6 cas dans `CutsceneAudioActionsTests` (sérialisation avec et sans clé, nom vide, entité mal formée), et la ligne `PlaySound.entity` du tableau des métadonnées de l'éditeur. La position est vérifiée par le volume et le panoramique que le backend factice reçoit pour la voix : écouteur à l'origine regardant −Z, asset spatial en modèle inverse borné (distance de référence 1), donc une voix lancée à 4 m arrive à 0,25 et sans panoramique, une voix à droite a un panoramique positif ; sans entité, ou avec un asset non spatial, le volume est 1.
  - Builds des deux solutions : 0 erreur. Suite complète : 11595 tests, tous réussis au premier passage.
- Commit : `feat(cutscenes): play a cutscene sound at an entity`

## Phase 2 — Éditeur

### ✅ T2.1 — Document en lecture seule, fidélité, durées

- Objectif :
  - le document en lecture seule montre les champs des cinq nouvelles actions et l'`entity` de `PlaySound`, et la fidélité les couvre ;
  - `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` ont une durée déclarée (`seconds`), redimensionnable sur la timeline (ADR-0280) ;
  - `PlayClip` reçoit la durée du clip selon P7.
  - l'édition des rôles (`CutsceneRoleEditing`, `SetCutsceneRolesCommand`) couvre aussi le champ `toward` de `FaceEntity` et de `MoveRelative` : un renommage le réécrit, une suppression est refusée tant qu'il emploie le rôle (relevé en T1.2).
- Fichiers : `CutsceneReadOnlyDocumentBuilder.cs`, `CutsceneLoadFidelity.cs`, `CutsceneActionDuration.cs`, `CutsceneTimelineProjection.cs` et le lien avec l'aperçu pour P7 ; tests de `CasaEngine.Tests/EditorServices/Cutscenes/`.
- Validation : build, tests. Contrôle à l'œil (🧪 si l'agent ne peut pas voir l'éditeur) : redimensionner un `MoveRelative`, voir la barre d'un `PlayClip` à la durée du clip dans un monde d'aperçu.
- Note (2026-12-11) : code fait, builds et tests verts ; le contrôle à l'œil dans l'éditeur lancé reste à l'auteur (🧪).
  - **Document en lecture seule.** `CutsceneReadOnlyDocumentBuilder` montre tous les champs de `PlayClip`, `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` (nombres en `0.###`, booléens `true`/`false`, `wait` en `end`/`none`, `offset` comme les autres vecteurs). `PlaySound` n'avait pas de cas : il tombait dans `runtime_type`. Il garde cette ligne et gagne `entity` seulement s'il est donné (une ligne de plus, rien de retiré).
  - **Fidélité.** Aucun changement de code : `CutsceneLoadFidelity` compare les clés de `CutsceneActionPropertyEditor.GetProperties`, que T1.1 à T1.5 ont déjà remplies. Les tests le prouvent champ par champ (`CutsceneEntityGestureFidelityTests` : un fichier complet sans perte et réécrit à l'identique ; 26 cas où la valeur illisible de chaque champ, `PlaySound.entity` compris, est relevée comme perte avec la clé, l'action et le chemin, et bloque la sauvegarde ; `offset` écrit en tableau).
  - **Durées déclarées.** `CutsceneActionDuration` : `seconds`, en secondes, pour `FaceEntity`, `MoveRelative`, `MoveBy` et `RestoreTransform` (douze types au total ; la doc XML de la classe et le message de refus sont à jour). Elles sont redimensionnables par la commande annulable existante (`Resize MoveRelative to 2.5 s`, alignée sur 1/60 s, une entrée d'historique). Pour que la barre existe, `CutsceneTimelineProjection` place maintenant ces quatre actions (elles tombaient dans la ligne « Other » en marqueur) : une barre sur la ligne de leur entité, de `seconds` secondes, que la séquence attend comme le runtime.
  - **Durée nulle.** Une durée déclarée à 0 donne un marqueur instantané (`CutsceneTimelineItemShape.Marker`), comme un `Wait` ou un `TintSprite` à 0 : `AddBar` choisit `Marker` quand la durée n'est pas strictement positive, et le panneau n'autorise `CanResizeEnd` que sur une `Bar`. Un `FaceEntity` fraîchement ajouté (`seconds` = 0) est donc un marqueur qui ne se redimensionne pas à la souris ; la valeur se règle dans le panneau de détails.
  - **P7, câblé.** Choix du plus petit ajout, sans toucher au runtime :
    - `CutsceneClipDurations` (EditorServices) : délégué `CutsceneClipDurationLookup(entité, clip)` et `Find(world, entité, clip)`, qui résout comme `PlayClip` (entité de ce nom exact parmi les entités du monde, composant racine `SkinnedMeshComponent` ou le premier trouvé, clip de ce nom, `DurationSeconds`). Un `$rôle`, un nom vide, un clip absent ou pas de monde rendent null.
    - `CutsceneTimelineProjection.Build(root, timings, clipDurations = null)` : paramètre facultatif. `PlayClip` passe par une nouvelle méthode : si l'entité est un nom simple et que la recherche donne une durée, la barre dure `clip / speed` (non estimée, non mesurée) ; sinon, durée mesurée par l'aperçu (`PlaceMeasured`, avec `PlayClip` ajouté à `UsesMeasuredDuration`), ou 1 s estimée si rien n'est mesuré. La séquence n'attend la barre que pour `wait: "end"`. Vitesse nulle ou négative : durée mesurée.
    - `CutscenePreviewSession.ClipDurations` (délégué mis en cache) relie la recherche au monde de l'aperçu ; `TimingsVersion` change aussi quand le monde d'aperçu est choisi ou vidé, pour que la timeline se reconstruise. Les trois appels de `Build` des panneaux (`CutsceneTimelinePanel`, `CutsceneAssetInspectorPanel` ×2) passent ce délégué.
  - **Rôles et `toward`.** `CutsceneRoleEditing.FindUsers` retrouve les actions qui visent le rôle par `entity` ou par `toward` (une action une seule fois), donc le refus de suppression et le compte « used by N action(s) » les incluent. `SetCutsceneRolesCommand` réécrit chaque champ concerné (un nouvel aide interne, `FindReferences`, rend les couples action et clé), annulable. `RestoreTransform.entity`, `PlaySound.entity`, `PlayClip.entity` et `MoveBy.entity` étaient déjà couverts par `GetEntityReference` : un test le prouve (renommage, annulation, compte).
  - Tests : 66 de plus que le passage précédent. Builds des deux solutions : 0 erreur. Suite complète : 11661 tests, tous réussis au premier passage.
  - **Reste à l'auteur, dans l'éditeur lancé** : (1) ajouter un `MoveRelative` avec `seconds` > 0, tirer le bord droit de sa barre et voir la valeur de `seconds` changer, puis annuler ; (2) choisir un monde d'aperçu qui a une entité à squelette et un clip, ajouter un `PlayClip` sur cette entité (nom simple) et voir sa barre à la durée du clip divisée par `speed`, sans lancer l'aperçu ; vérifier que la barre se met à jour au changement de monde ; (3) renommer un rôle utilisé dans `toward` d'un `FaceEntity` ou d'un `MoveRelative` et voir `toward` suivre, puis tenter de le supprimer. Doute à lever en (2) : le moteur du monde d'aperçu a-t-il déjà chargé le modèle (`AnimationClips` non vide) quand le monde est choisi, avant tout lancement ? Si non, la barre reste à la durée mesurée jusqu'au premier lancement, et P7 est à compléter.
- Note (2026-12-11, recette) : l'auteur a fait les contrôles (1) à (3) dans l'éditeur lancé sur le build de `0b60d1bf3` : « recette OK ». Tâche à ✅.
- Commit : `feat(editor): show and size the entity gestures of a cutscene`

### ✅ T2.2 — Paramètres de lecture dans l'aperçu

- Objectif : l'aperçu d'un asset qui nomme un paramètre de lecture le signale comme un rôle non lié, sans exception (comme T2.3 du plan précédent).
- Fichiers : `CutscenePreviewRoleReport.cs` ou son voisin, `CutscenePreviewSession.cs` ; tests.
- Note (2026-12-11) : code fait, builds et tests verts ; un contrôle à l'œil reste à l'auteur (🧪).
  - **Cause.** L'aperçu joue une copie de l'asset par `Play(copy)`, sans paramètre : le directeur refuse déjà la lecture (`Invalid`, message `Play parameter 'x' of cutscene 'y' is not supplied, and MoveRelative reads it.`, T1.3). L'aperçu ne l'affichait pas, puisque `CutscenePreviewRoleReport.Describe` ne retenait que les messages dont le chemin est `roles[i]`.
  - **Changement minimal.** `Describe` reconnaît aussi les erreurs dont le message commence par `Play parameter '` (le texte du directeur, que les tests lisent sur le vrai directeur : un changement de ce texte les casse) et les fait suivre de `The preview does not supply play parameters.` Rôles et paramètres peuvent se cumuler : les messages des rôles et leur raison viennent d'abord, puis ceux des paramètres et leur raison. Rien ne change pour un asset sans paramètre nommé, ni pour une lecture invalide pour une autre raison (chaîne vide, comme avant). `CutscenePreviewSession.Launch` n'a pas changé : il met déjà `Describe` dans `Error`, que la ligne d'état de l'inspecteur ajoute à son texte. Aucune exception, aucun changement du runtime ; le nom du paramètre est dans le message.
  - **Choix.** La classe garde son nom (`CutscenePreviewRoleReport`) : la renommer toucherait la session, les tests et l'ADR-0302 pour peu de gain.
  - Tests : 4 de plus dans `CutscenePreviewRoleReportTests` (paramètre et rôles cumulés, deux paramètres sans rôle, `MoveRelative` sans nom de paramètre qui se lance, avertissement qui ne ressemble pas à une erreur).
  - **Reste à l'auteur** : dans l'éditeur lancé, ouvrir un asset dont un `MoveRelative` a `stop_distance_add`, choisir un monde d'aperçu, lancer, et lire le nom du paramètre dans la ligne d'état. L'aperçu n'a aucun moyen de fournir un paramètre (hors périmètre ici) : il en faudrait un pour jouer un tel asset.
- Note (2026-12-11, recette) : contrôle (4) fait par l'auteur dans l'éditeur lancé, « recette OK ». Tâche à ✅.
- Commit : `feat(editor): report missing play parameters in the cutscene preview`

## Phase 3 — Démo, documentation, vérification

### ✅ T3.1 — Démo et documentation

- Objectif : une démo d'attaque générique sur deux paires de modèles à squelette, un même asset et deux lecteurs (voir « Validation globale »). Le document du moteur et celui de l'éditeur décrivent chaque geste, les paramètres de lecture et leurs limites (P2, P6, P8, une image de retard de D5).
- Fichiers : `CasaEngine.Demos/Demos/` (sur le modèle d'`AnimationBlendDemo.cs` et de `CutsceneRolesDemo.cs`), `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/editor/cutscene-editor.md`, les `README.md` et listes de démos concernés.
- Validation : démo lancée une fois, journal sans erreur ; contrôle des docs.
- Note (2026-12-11) : démo construite, en attente de son lancement par la session principale (🧪).
  - **Démo** `CutsceneGesturesDemo` (`CasaEngine.Demos/Demos/`, thème Cutscenes, enregistrée en dernier dans `DemosGame` pour ne déplacer aucun index de `CASAENGINE_START_DEMO`) : un asset construit en code (comme `CutsceneRolesDemo`, pas d'entrée de catalogue) déclare les rôles `attacker` et `target` et lit le paramètre `reach`. Racine `Sequence` : `FaceEntity` (0,3 s), `Parallel` (`MoveRelative` 0,6 s, `stop_distance` 1, `stop_distance_add` `reach` ; `PlayClip` `Walk` en boucle, `wait: none`), `Event` `arrived`, `PlayClip` `Run` (`wait: end`), `Event` `hit`, `PlaySound` `entity: $target`, `MoveBy` de 0,8 m vers l'arrière (0,4 s), `RestoreTransform` (0,4 s), `Event` `done`. Deux paires d'acteurs, un même asset : la paire avant sur le directeur du monde (`reach` 0, cible à l'échelle 1), la paire arrière sur un directeur en plus (`reach` 1,5, cible à l'échelle 1,6). Les acteurs sont des entités à `SkinnedMeshComponent` racine, sans corps dynamique ni `CharacterControllerComponent` (P8).
  - **Modèle et clips** : `SkinnedMesh/Soldier.glb` (déjà utilisé par `SkeletalAnimationBlendingDemo`), partagé par les quatre acteurs, avec ses quatre clips `Idle`, `Walk`, `Run` et `TPose` (noms et durées vérifiés par un test jetable, supprimé : 1,97 s, 1,03 s, 0,7 s, 0,03 s). Aucun clip d'attaque ni de réaction : `Run`, joué une fois, tient lieu d'attaque, et `TPose` (une seule image, tenue après sa fin) de réaction. Au `hit`, le code de la démo joue `PlayAnimation("TPose", false)` sur la cible de ce lecteur. Aucun asset ajouté.
  - **Son** : `Audio/menu_click.sound` (id `b41f0a6c-…`, déjà utilisé par `AudioDemo`). Il n'est pas spatial : la position est sans effet audible.
  - **Trace** : texte à l'écran (`PostDraw`) et journal, une ligne par événement avec l'horloge de sa lecture. Chaque paire repart 1,5 s après un `Ended` à l'état `Completed` (le redémarrage se fait dans `Update`, jamais dans le gestionnaire) ; les touches `Cutscene.Restart`, `Cutscene.Stop` et `Cutscene.Reset` agissent sur les deux.
  - **Docs** (en-têtes mis à jour, `Verified against` `09f78dab0`) : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (section « Entity gestures » : champs et défauts, paramètres de lecture, pose de `RestoreTransform`, limites P2, P6, P8, D5, O6, `speed`, `hold`), `docs/editor/cutscene-editor.md` (section « Entity gestures », durées déclarées, marqueur à zéro, barre de `PlayClip` (P7), rôles et `toward`, rapport de paramètre manquant), les deux `README.md`, `demos-check-notes.md` et `demos-main-menu.md`. Compte des actions : 32 (valeur du code).
  - **Reste à faire** : lancer la démo une fois (journal sans erreur, effet visible de `reach`), puis passer la tâche à ✅.
- Note (2026-12-11, lancement) : démo lancée 40 s par la session principale (`CASAENGINE_START_DEMO="Cutscene gestures demo"`), journal sans erreur ni avertissement ; les deux paires bouclent, `arrived` à 0,92-0,94 s, `hit` à 1,62-1,64 s, `done` à 2,42-2,46 s, avec `reach` 0 et 1,5 m. Reste le contrôle à l'œil de l'auteur : arrêt à 1 m et 2,5 m, pose de réaction au coup, recul et retour.
- Note (2026-12-11, recette) : contrôle à l'œil fait par l'auteur, « recette OK » (note de T3.2). Tâche à ✅.
- Commit : `docs(cutscenes): document entity gestures, with a demo`

### ✅ T3.2 — Vérification indépendante et recette

- Objectif : une vérification neuve (rôle `verifier`) de la validation globale. Puis la recette de l'auteur : démo, et éditeur avec chaque nouvelle action.
- Note (2026-12-11) : vérification neuve **CONFIRMED** sur `ede19049b` (diff `c6e1ad2d4..HEAD`, 14 commits) : deux builds sans erreur ; suite complète 11 665 tests, 1 échec instable connu (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, passe seul) ; 17 sondes hors dépôt (vitesse 0,5, fondu plus long que le clip, même clip lancé par un autre lecteur, cible qui bouge pendant `MoveRelative`, demi-tour sans NaN, paramètres ordinaux, poses relevées au `Play`) ; code de la démo cohérent avec son journal ; aucun nom de produit. Avis non bloquants, différés :
  - A1 (P3) : `wait: "end"` reste en attente si un autre appelant met le clip en pause (`PauseAnimation`) ou sa vitesse à 0, car ces appels ne changent pas `AnimationPlayGeneration` ; la doc du moteur dit « never blocks » : à préciser ou à corriger.
  - A2 (P3) : `CutsceneTimelineProjection.Build` (publique, EditorServices) a reçu un paramètre facultatif plutôt qu'une surcharge : compatible en source, pas en binaire.
  - A3 (P4) : une entité rattachée à une autre entité n'est plus trouvée par la cutscene (règle existante) ; un composant racine reparenté rend bien sa pose locale.
  - A4 (P4) : la ligne de l'index des plans disait encore « O1 ouvert » ; corrigée dans ce commit.
  - Corrigés le 2026-12-11 à la demande de l'auteur : A1 (`PauseAnimation` et tout changement de `AnimationPlaybackSpeed` augmentent `AnimationPlayGeneration` ; un `wait: "end"` se termine alors ; ADR-0303 et doc du moteur alignées) et A2 (la signature d'origine `Build(root, timings = null)` est rendue, la recherche de durée de clip passe par une surcharge à trois paramètres).
  - Reste la recette de l'auteur : démo à l'œil, contrôles de T2.1 et T2.2 dans l'éditeur.
- Note (2026-12-11, recette) : démo regardée par l'auteur (lancement sans limite de temps, journal : 90 lignes d'événements, aucune erreur ni avertissement), puis éditeur lancé sur le build de `0b60d1bf3` pour les quatre contrôles de T2.1 et T2.2 : « recette OK ». ADR-0303 reste `Proposed` jusqu'à son acceptation par l'auteur.
- Commit : `docs(plan): record the verification of entity gestures`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Répondu le 2026-12-11 : le plan part de la branche du plan précédent (`c6e1ad2d4`), lancé en mode AUTO. | toutes |
| O2 | Répondu le 2026-12-11 : le contrôleur tient la dernière pose d'un clip non bouclé (preuve dans la note de T1.1), `hold` n'a rien à ajouter à l'exécution. | T1.1 |
| O3 | Répondu le 2026-12-11 : `world.PhysicsWorld?.SpacePolicy?.Up ?? Vector3.Up`, la règle de `CharacterControllerComponent.cs:768` (aide `CutsceneActionCoroutineFactory.ResolveUp`, note de T1.2). | T1.2, T1.3 |
| O4 | Répondu le 2026-12-11 : P1 à P8 = (a). | toutes |
| O6 | Limite relevée en T1.2 : `SceneComponent.Orientation` additionne les quaternions du parent au lieu de les composer (`SceneComponent.cs:149-165`), défaut antérieur à ce plan. Les gestes qui écrivent la pose du monde (`FaceEntity`, `MoveRelative`, `MoveBy`) sont donc justes pour une entité sans entité parente ; une entité enfant est une limite documentée en T3.1. Corriger `Orientation` est un changement à part, hors de ce plan. | T1.3, T1.4, T3.1 |

## Hors périmètre

- Lignes de timeline par rôle, barre de clip redimensionnée en vitesse, aperçu 3D et liaisons d'aperçu dans un monde de démonstration : plans d'éditeur ultérieurs.
- Effets visuels attachés à un os, caméra de combat, `WaitSignal`, durée d'un asset au runtime.
- Arbitrage entre deux lectures qui animent la même entité.
