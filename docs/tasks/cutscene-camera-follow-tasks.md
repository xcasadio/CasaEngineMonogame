# Plan agent IA — Une piste caméra qui suit une entité ou un os (`PlayCameraTrack` : `follow`, `bone`)

Plan approuvé par l'auteur le 2026-12-13 (« fais toute les taches de maniere autonome ») : le choix du plan aval Q-I7 = A est approuvé (une piste caméra est découpée en morceaux en amont, `PlayCameraTrack` gagne `follow` et `bone`, le format `.cameratrack` ne change pas), l'ADR est réservée sous le numéro 0320, et l'exécution est autonome, sans push ni fusion.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

`PlayCameraTrack` gagne deux clés facultatives :

- `follow` : une entité, par son nom ou par `$rôle` (ADR-0302) ;
- `bone` : un os de cette entité, selon la règle de l'ADR-0317 (P2) : l'os est cherché dans le maillage que `PlayClip` utiliserait, avec ses trois cas d'échec.

Tant que la piste joue, chaque clé garde son orientation, son champ de vision et ses plans ; sa position devient un **décalage, en axes du monde**, ajouté à la position courante de l'os (sans `bone` : de la racine de l'entité suivie). Sans `follow`, la piste se joue exactement comme avant. Les clés ne sont écrites dans le JSON que si elles sont données.

Pourquoi des axes du monde : la source ne fait tourner que la scène entière, déjà cuite dans les clés ; cela correspond au Follow de Cinemachine sans liaison de rotation. Une option « tourner avec l'entité » pourra s'ajouter plus tard (hors périmètre).

Pourquoi : une caméra de séquence qui accompagne un modèle en mouvement (un personnage qui court, une créature qui bondit) sans recalculer la piste pour chaque position du modèle. Les moteurs du marché le font avec une caméra virtuelle qui suit une cible (Follow de Cinemachine) ou avec une contrainte de position sur un os.

Ce que le plan ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-13)

- **Base** : branche `chantier/cutscene-entity-presence` (worktree `D:/development/repo/CasaEngineMonogame-entity-presence`), rebasée sur la tête de la branche du rendu interpolé `b7db79f3a` (ADR-0318 : pas de logique dessinés interpolés ; T5.1 : pistes caméra au temps continu, `447f6617f` ; T5.2 : clés Hermite, ADR-0321), puis `fd528665c` (plan de `SetVisible` et `FadeEntity`), `bcd93f096`, `e0aaf7770`, `2b0e255f5` (démo, ADR-0319). Arbre de travail propre au départ.
- **Build après le rebase** (ce qui avait été validé pour E1/E2) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, 224 avertissements (310 avec `--no-incremental`) ; `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, 449 avertissements. Les nombres ne se comparent pas à « 182 et 4 » de E1/E2 (autre mesure) : ils sont la référence de départ de ce plan.
- **Tests après le rebase** : `dotnet build CasaEngine.Tests/CasaEngine.Tests.csproj` puis `dotnet test … --no-build` : sous-ensemble `Cutscene|CameraTrack|Interpolat|Video` : 2753 réussis, 0 échec ; suite complète : 12255 réussis, 1 échec, `SkinnedMeshRenderPoseTests.DrawingTheRenderPose_AllocatesNothing` (test d'allocation, sans lien avec ce chantier), qui réussit seul (18 sur 18 de la classe). Piège : `dotnet build CasaEngine.MonoGame.sln` ne reconstruit pas `CasaEngine.Tests` ; avec un `--no-build` sur l'ancienne DLL, `VideoCameraTrackSampleDataTests` échoue à tort (deux tests, `orbit` attendu au lieu de `orbit-smooth`). Toujours reconstruire le projet de tests avant `--no-build`.
- Modèles suivis : `docs/tasks/cutscene-sound-bone-tasks.md` et ADR-0317 (même nature : clés additives `bone` et `follow`, règle de l'os, validateur, éditeur, docs, démo), `docs/tasks/cutscene-entity-presence-tasks.md` (même base de code), ADR-0302 (rôles), ADR-0266 (piste caméra), ADR-0318 (rendu interpolé), ADR-0321 (Hermite). Dernier ADR du dépôt : 0321 ; **0320 est réservé à ce chantier** (il manque dans l'index entre 0319 et 0321).

### Résultats de E3.0 (lecture, aucun code)

Tout ce qui suit a été lu sur cette base, rien n'est supposé. Les chemins sont relatifs à `CasaEngine/` (sauf mention).

1. **Où `SetPose` écrit la caméra.** `Framework/Scene/Entities/Components/CameraTrackComponent.cs:290-312` : `LocalPosition` (`:293`), `LocalOrientation` (`:294`), `FieldOfView` (`:295`), les plans proche et lointain quand la clé en donne (`:296-309`), puis `_hasPose` (`:311`). `SetPose(in CameraTrackPose)` est l'entonnoir unique : `ApplyFrame(int)` (`:274-280`, `TrySample(int)`) et `ApplyPose(double)` (`:282-288`, `TrySample(double)`) l'appellent et rien d'autre. `CameraTrackPose` est une `readonly struct` (`Framework/Scene/Cameras/CameraTrackAsset.cs:26`) : elle se garde par copie, sans allocation. La caméra doit n'avoir aucun parent (`CameraTrackComponent.cs:13-14`) : sa position locale est sa position monde, donc un décalage de monde s'écrit tel quel.
2. **Quand `SetPose` est appelé.** Dans `Play()` (`:114-147`, première pose : `ApplyClock` `:141` ou `ApplyFrame(0)` `:145`) ; dans `Update` sans horloge vidéo (`:177-202`, `ApplyFrame` ou `ApplyPose` selon `step` ou non) ; et, avec une horloge vidéo, aux événements `FrameChanged` et `Advanced` de la vidéo (`:139-140`, `:228-242`, `:246-256`). **Avec une horloge, `Update` ne pose rien** (`:166-175` : il lit seulement la fin), et une piste `step` ne pose qu'au changement d'image : un suivi lu seulement dans `SetPose` ne bougerait qu'à ces instants. D'où la décision D4.
3. **Comment le `case` démarre et arrête le composant.** `Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:344-376` : `TryGetCameraTrackEntity` (`:1412-1438` : entité par `ResolveEntity`, composant `CameraTrackComponent`, `IsLoaded`) → `cameraTrack.Play()` (`:353`) → boucle `while (IsPlaying && PlayGeneration == génération)` (`:358-361`) → `finally` : `Stop()` si c'est encore la même génération, toujours en lecture et l'entité toujours dans le monde (`:366-372`). **État par lecture** : `Play()` n'a aucun paramètre ; `PlayGeneration` est `internal` (`:74`), `Play()` est publique, la fabrique est dans le même assemblage et `CasaEngine.Tests` voit les internes (`InternalsVisibleTo.Tests.cs`). Un `Play` sur la même instance remet l'état à zéro (`:122-128`). `StartCameraTrack` appelle aussi `Play()` (`:378-388`) et ne gagne pas de suivi. Ce `case` n'appelle pas `AttachForRendering`.
4. **L'ADR-0317 pour `PlaySound`, et ce qui se réutilise.** Dans la fabrique : `SoundSource` (`:1150-1170`, entité, maillage, squelette, joint), `TryGetSoundSource(PlaySoundCutsceneActionData, …)` (`:1176-1224`), `TryGetSoundSourcePosition(in SoundSource, …)` (`:1230-1260`), `FollowSoundSource` (`:1133-1145`, coroutine détachée, une lecture par pas du directeur). La règle du maillage : `entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>()` (`:1199`) ; les trois échecs (`:1203` pas de maillage, `:1210` pas de pose, `:1216` pas d'os) nomment l'entité et l'os. La position : origine du joint dans `mesh.CurrentModelPose` × `mesh.WorldMatrixWithScale` (`:1253`) ; sans os, `AudioScenePose.GetWorldPosition(racine)`. **Réutilisable sans changer le comportement** : `TryGetSoundSourcePosition` tel quel (il ne dépend d'aucune action ; conversion `System.Numerics` vers XNA sans allocation). **Pas tel quel** : `TryGetSoundSource` est typé sur l'action `PlaySound` et ses messages disent « PlaySound » et « to play the sound at » (`:1182-1216`). Retenu (D3) : couper la méthode à `:1192` en une aide privée « résoudre le joint d'une entité » qui prend le nom d'action, le nom d'entité et l'os, et que `PlaySound` appelle avec exactement ses messages d'aujourd'hui (les tests de `PlaySoundAtEntityCutsceneActionTests` le prouvent) ; pas de seconde recherche d'os.
5. **Comment `CutsceneRoles` résout une référence d'entité.** `Framework/Cutscenes/CutsceneRoles.cs:13-26` (`IsRoleReference`, `GetRoleName`) ; à l'exécution `ResolveEntity` (fabrique `:2049-2059`) : `$nom` → `owner.GetBoundEntity` (`CutsceneDirector.cs:444`) puis `IsEntityInWorld` par référence (`:2061`) ; sinon `FindEntityByName`. **Deux champs sont déjà des références de rôle** : `entity` (`CutsceneRoles.GetEntityReference` `:58-82`) et `toward` (`GetTowardReference` `:88-96`, `FaceEntity` et `MoveRelative`). Le validateur les contrôle tous deux (`CutsceneValidator.cs:466-470`) ; l'éditeur les compte comme usage d'un rôle (`CutsceneRoleEditing.cs:15`, `:18`, `Collect` `:199-223`) et `SetCutsceneRolesCommand` réécrit la référence par `FindProperty(action, clé)` (`SetCutsceneRolesCommand.cs:39-45`). **`follow` est donc un troisième champ de référence** : il demande un accesseur dans `CutsceneRoles`, une ligne dans le validateur, une clé dans `CutsceneRoleEditing` et une ligne de propriétés qui porte la clé `follow`.
6. **Patrons de clé facultative (ce qu'a fait ADR-0317 pour `PlaySound`).** Sérialiseur : écrite seulement si donnée (`Serialization/CutsceneAssetJsonSerializer.cs:150-158`), lue par `ReadString` (`:635`) ; pour `PlayCameraTrack` seul `entity` est écrit (`:311-317`) et lu (`:707-712`). Validateur : `ReportFormatError("bone", …)` (`CutsceneValidator.cs:91-92`), « bone needs an entity » (`:98-106`) ; `PlayCameraTrack` : `entity` requis (`:208-210`). Éditeur (`CasaEngine.EditorServices/Cutscenes/`) : `CutsceneActionPropertyEditor.cs:133-134` (`bone` texte, `follow` case) et `:209-212` (`PlayCameraTrack`, une seule ligne `entity`) ; carte des `FormatErrors` (`:78`, déjà branchée pour `PlayCameraTrack`) ; `CutsceneActionSummary.cs:63-66` (suffixe de la source du son) et `:42` ; `CutsceneReadOnlyDocumentBuilder.cs:214-221` (`bone` et `follow` seulement si donnés) et `:119-121` ; `CutsceneTimelineProjection.cs:219-220` : `PlayCameraTrack` est une barre mesurée sur la ligne de son entité, **sans lien avec `follow`** : aucun changement prévu (un test le prouve). Le chargeur ne contrôle aucune clé inconnue (aucun résultat à `rg "unknown (key|property)"` sous `Framework/Cutscenes`) : un moteur plus ancien **ignore** `follow` et `bone` et joue la piste sans suivi, contrairement à ce que dit la phrase de conséquence de l'ADR-0317 pour `PlaySound` (à ne pas répéter dans l'ADR-0320).
7. **Rendu interpolé et caméra qui suit (preuve par le code).**
   - **L'état dessiné n'existe que dans une portée de rendu ouverte.** `LocalTransform.LocalMatrix*` et `Position` rendent l'interpolation seulement si `_render.Scope.IsRenderScopeOpen` (`Core/Math/LocalTransform.cs:15-45`). Le jeu ouvre la portée autour de tout `Draw`, avant la construction des `RenderFrame` (`Framework/Application/CasaEngineGame.cs:737`, fermée `:812`), et **toute écriture d'un `LocalTransform` dans la portée lève en `DEBUG`** (`TransformWriteGuard.ThrowIfScopeOpen`, `Core/Math/TransformWriteGuard.cs:47-55`, appelée aux setters `LocalTransform.cs:48`, `:65`, `:82`). Une caméra qui suit ne peut donc ni se poser au dessin ni lire la pose dessinée de l'os depuis `Update` : elle lit l'état logique dans `Update`, et elle n'est dessinée entre ses deux états validés que **si son propriétaire l'a attachée à la même horloge que le modèle** (`SceneComponent.AttachRenderInterpolation`, `SceneComponent.cs:392`).
   - **Le directeur n'attache pas la caméra.** `AttachForRendering` n'est appelé que pour les racines que le directeur pose : `PlayClip` (fabrique `:460`), `FaceEntity` (`:518`), `MoveRelative` (`:550`), `MoveBy` (`:588`), `RestoreTransform` (`:628`). Le `case` `PlayCameraTrack` ne l'appelle pas (`:344-376`) et `SetPose` ne doit pas changer ce comportement : « sans `follow`, comme avant ». L'attache de la caméra reste au propriétaire de l'horloge (le jeu ou la démo).
   - **La pose logique de l'os et la pose dessinée de l'os ne sont pas du même instant.** `SkinnedMeshComponent.CurrentModelPose` est la pose logique (`SkinnedMeshComponent.cs:183`) ; la pose dessinée (`_drawnModel`) est privée (`Framework/Animations/SkinnedMeshRenderPose.cs:27`), sans accès public. Pour un clip posé par un directeur à horloge d'interpolation, l'état logique du pas k est à `(k + 0,5) / cadence` (`CutsceneActionCoroutineFactory.cs:1004`, `DriveAnimation` `:1009`, qui rafraîchit la pose tout de suite : `Framework/Animations/SkinnedMeshAnimationRuntime.cs:306-309`) alors que la pose dessinée au pas k est la clé k (`SetRenderAnimationTime`, `:1010-1014`) : **un demi-pas** d'écart pour le mouvement des os dû au clip.
   - **Les deux captures n'ont pas lieu au même moment.** Une transform est lue à `Commit` (`LocalTransform.cs:195-214`, `ReadCurrent`) ; la pose d'un maillage est prise une fois l'image finie (`SkinnedMeshRenderPose.cs:138-150`, `Flush` `:174`). Ordre d'un `World.Update` : horloges avancées (`World.cs:894`), mode de jeu, donc les pas et le `Commit` du jeu (`:895`), systèmes, puis les entités (`entity.Update`, `:923`). Une pose de caméra écrite par `CameraTrackComponent.Update` est donc écrite **après** le `Commit` de la même image : la capture du pas k contient la pose de l'image d'avant, c'est-à-dire un os du pas k − 1 : la caméra retarde d'**un pas** sur le modèle, constant à vitesse constante.
   - **`PlayCameraTrack` est refusé par un directeur à horloge pilotée par le jeu** (`CutsceneDirector.cs:560`, message `:574`), et un directeur du monde refuse une horloge d'interpolation (`:88-94`). La combinaison « piste suivie lue par un directeur à pas du jeu, dessinée interpolée » n'existe donc pas telle quelle ; ce qui existe : la caméra jouée par le directeur du monde, le modèle posé par un directeur à pas (ou par le jeu), les deux attachés à la même horloge par leur propriétaire.
   - **Ce que la lecture ne règle pas** : l'ampleur de l'écart dessiné (un pas, un demi-pas, l'erreur de corde de la mise à jour par os) et son éventuelle variation. Elle se mesure (E3.5, décision D8), elle ne se devine pas.
8. **Pas de blocage de départ** sur l'échantillonnage : `CameraTrackAsset`, `TrySample`, les modes `step`, `linear`, Hermite, `VideoSpriteComponent` et `MdecVideoPlayer` ne sont pas touchés (E3.5 s'arrêterait si le suivi en demandait un changement). Un blocage possible : E3.5 (gate de la preuve du rendu interpolé), D8.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | `PlayCameraTrack` gagne `follow` (texte : nom d'entité ou `$rôle`) et `bone` (texte). Un texte vide vaut « non donné » (comme `entity` de `PlaySound`). Les clés ne sont écrites que si elles sont données ; un fichier sans elles se lit et se réécrit comme avant. Le format `.cameratrack` ne change pas. Une valeur qui n'est pas un texte est une erreur de format nommée par sa clé (`FormatErrors`). `bone` sans `follow` est refusé (« PlayCameraTrack.bone needs follow »). |
| D2 | Pendant la lecture, la position posée est `position de la source (axes du monde) + position de la clé échantillonnée` ; l'orientation, le champ de vision et les plans de la clé ne changent pas. La source est l'origine de l'os dans la pose du maillage, sinon la position monde de la racine de l'entité suivie. Sans `follow` : le calcul est celui d'avant, sans lecture de source ni copie de la pose. |
| D3 | La source se résout au démarrage de l'action (`follow` : nom ou `$rôle`, `ResolveEntity`) ; l'os suit la règle de l'ADR-0317 P2 (maillage de `PlayClip`, trois échecs qui nomment l'entité et l'os), par l'aide de `PlaySound` coupée en deux (E0 point 4) et non par une seconde recherche. Entité non trouvée, ou égale à celle de la caméra (une caméra ne se suit pas elle-même : la position dériverait à chaque pose), ou source illisible au départ : la lecture échoue, avec un message qui commence par `PlayCameraTrack` et nomme l'entité et l'os. |
| D4 | État par lecture : `CameraTrackComponent` reçoit la source avec `Play` (surcharge `internal`) ; `Play()` sans source l'efface, ainsi que `Stop`, la fin de la piste et la libération. `SetPose` ajoute la position de la source avant d'écrire la caméra. **Avec suivi seulement**, le composant garde la dernière pose échantillonnée et la repose (par `SetPose`, le même entonnoir) à chaque `Update` tant que la piste joue et a une pose : une piste `step` ou liée à une horloge vidéo suit donc la source entre deux images. Sans suivi, ni copie ni repose. Aucune allocation par mise à jour. |
| D5 | Le suivi s'arrête, sans faire échouer la piste, au premier de : l'entité quitte le monde, la source ne se lit plus (le maillage perd sa pose ou change de squelette, l'entité perd sa racine). La caméra garde alors le dernier terme de suivi ajouté, la piste continue, et un seul avertissement est journalisé avec son contexte (jamais par image). |
| D6 | `follow` compte comme usage d'un rôle, comme `entity` et `toward` : le validateur refuse un `$rôle` non déclaré (`PlayCameraTrack.follow '$x' is not a declared role of the cutscene.`), un renommage de rôle réécrit `follow` dans la même entrée d'historique, une suppression est refusée tant que `follow` l'utilise. |
| D7 | Aucun changement d'échantillonnage : `CameraTrackAsset`, `TrySample`, `step`, `linear`, Hermite, `VideoSpriteComponent`, `MdecVideoPlayer` restent intacts. Avec une piste Hermite, le quaternion d'une clé peut avoir le signe opposé à celui du fichier (même rotation) : tout test qui compare des orientations les compare au signe près. |
| D8 | **Rendu interpolé.** Le suivi lit l'état logique (comme le suivi sonore de l'ADR-0317) : l'état dessiné n'existe que dans la portée, où l'écriture est interdite (E0 point 7). La caméra et l'entité suivie doivent être attachées à la même horloge par leur propriétaire (le directeur n'attache jamais la caméra) ; sans cela le suivi saccade (E3.5 le montre). Le décalage dessiné d'avec l'os est **mesuré** (E3.5) sur deux critères : la **saccade** (variation de `caméra dessinée − os dessiné − décalage` d'une image à l'autre et d'un pas à l'autre, à mouvement uniforme) doit rester sous 1e-3 dans la configuration prise en charge ; le **biais constant** (un pas ? un demi-pas ?) est mesuré et écrit dans l'ADR et la doc, il n'est pas corrigé ici. Si la saccade dépasse le seuil dans la configuration prise en charge : ⚠️ Blocked, avec la question de « Points ouverts ». |
| D9 | Sérialisation additive, sans changement de `schema_version`. Un moteur plus ancien ignore `follow` et `bone` (E0 point 6) et joue la piste sans suivi : l'ADR-0320 l'écrit tel quel. |
| D10 | Éditeur : `follow` est une ligne de texte de sens `Entity` (les `$rôle` puis les entités du monde d'aperçu, comme `toward`), `bone` une ligne de texte, après `entity` ; résumé `PlayCameraTrack  caméra  follows entité:os` ; document en lecture seule : les deux clés, chacune seulement si donnée. |

## Chevauchements (contraintes du coordinateur, 2026-12-13)

- **La piste suit `SetPose` (E3.0 points 1 et 2).** Le suivi s'appuie sur l'entonnoir unique `SetPose(in CameraTrackPose)` ; il n'ajoute ni second chemin de pose ni second échantillonnage. Si E3 demandait un changement d'échantillonnage, la tâche passerait en ⚠️ Blocked, rapport, et rien ne serait codé.
- **`CutsceneActionCoroutineFactory.cs`** : seuls le `case` `PlayCameraTrack` et l'aide de recherche de l'os (coupée en deux, comportement de `PlaySound` inchangé) sont touchés. La façon de traiter les entités posées (`ResetIfPlacement` ne réinitialise que la transform depuis T4.3) et `ClipDrive` ne sont pas touchés.
- **`CutsceneDirector.cs` n'est pas touché.** Son refus de `PlayCameraTrack` sur une horloge pilotée par le jeu (`:560`) reste. Si E3 en avait besoin, ⚠️ Blocked + rapport.
- Ni push ni fusion ; le travail reste sur `chantier/cutscene-entity-presence`. Le plan se range derrière `cutscene-entity-presence-tasks.md` (E4 🧪, démo à regarder par l'auteur) : aucun fichier commun hors `docs/tasks/README.md`, `docs/decisions/README.md`, `CutsceneActionCoroutineFactory.cs` (autres `case`), `CutsceneRoles.cs`, `CutsceneValidator.cs`, le sérialiseur et les fichiers de l'éditeur (autres `case`) : conflits de rebase attendus seulement sur les index.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-entity-presence`**, déjà créée depuis `main`, qui porte la base de ce plan. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`, qui se termine par la ligne `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Ne jamais pousser, ne jamais fusionner.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt. Toute API est lue avant d'être utilisée.
- **Build obligatoire** avant ✅ : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** : `dotnet build CasaEngine.Tests/CasaEngine.Tests.csproj` **puis** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build` (la solution ne reconstruit pas le projet de tests : voir « État vérifié »).
- **Ne jamais laisser une tâche en 🚧.** `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- **Dépôt public** : rien de ce qui est écrit (code, commentaires, docs, ADR, messages de commit, assets de démo, noms de tests) ne nomme un jeu porté, sa décompilation, ni un projet aval ; les fonctionnalités se décrivent de façon générique (« une entité », « un personnage », « une caméra qui suit un modèle en mouvement »). Avant chaque commit, `git diff --cached` est passé au crible des noms interdits par le coordinateur.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (le suivi se lit à chaque `Update`) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun nouvel avertissement dans les fichiers touchés (référence de départ : 224 et 449).
- `dotnet build CasaEngine.Tests/CasaEngine.Tests.csproj` puis `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build` : suite complète verte (un test d'allocation ou de minutage connu pour être instable se relance seul).
- `bash Tools/check-docs.sh --strict` sur les fichiers touchés.
- Démo : une caméra qui suit l'os d'un modèle animé qui se déplace, avec et sans interpolation ; construite, vue plus tard par l'auteur (🧪).

---

## Phase 0 — Lecture

### ✅ E3.0 — Lecture : pose de la caméra, `PlayCameraTrack`, os de l'ADR-0317, rôles, éditeur, rendu interpolé

- Objectif : les huit points de « Résultats de E3.0 » ci-dessus, chacun avec `fichier:ligne` sur cette base ; aucun code. Arrêt et rapport si le suivi demande un changement d'échantillonnage, de `CutsceneDirector.cs` ou de `ResetIfPlacement`.
- Fichiers : ce plan, `docs/tasks/README.md`.
- Validation : build des deux solutions et tests après le rebase (« État vérifié ») ; les huit points.
- Commit : `docs(cutscene): plan a camera track that follows an entity`
- Fait (2026-12-13) : aucun blocage de départ. Deux points sont portés par le plan : `follow` est un troisième champ de référence de rôle (D6), et l'ampleur du décalage dessiné d'avec l'os se mesure (E3.5, D8).

## Phase 1 — Données, validateur, composant, fabrique

### ⏳ E3.1 — Clés `follow` et `bone` de `PlayCameraTrack` (données et sérialisation)

- Objectif : D1, D9. Les deux propriétés de l'action, écrites seulement si données, lues avec leurs erreurs de format.
- Fichiers : `CasaEngine/Framework/Cutscenes/PlayCameraTrackCutsceneActionData.cs` (`FollowName`, `Bone`, résumés XML), `Serialization/CutsceneAssetJsonSerializer.cs` (écriture à côté de `:311-317`, lecture à côté de `:707-712`, par `ReadString`), tests dans `CasaEngine.Tests/Cutscenes/` (nouveau fichier `PlayCameraTrackFollowCutsceneActionTests`).
- Validation : aller-retour JSON (sans les clés : rien d'écrit en plus, octets identiques ; avec elles : écrites ; valeur qui n'est pas un texte : erreur de format nommée par la clé, sans levée à la lecture) ; build des deux solutions ; tests.
- Commit : `feat(cutscene): add follow and bone keys to PlayCameraTrack`

### ⏳ E3.2 — Validateur et références de rôle de `follow`

- Objectif : D1 (refus de `bone` sans `follow`, erreurs de format), D6 (rôle).
- Fichiers : `CutsceneValidator.cs` (`case PlayCameraTrack` `:208-210` : `ReportFormatError("follow")`, `("bone")`, `bone` sans `follow` ; `ValidateRoleReference` `:466-470` : une ligne pour `follow`), `CutsceneRoles.cs` (`GetFollowReference`, à côté de `GetTowardReference`), tests.
- Validation : `bone` sans `follow` refusé avec un message qui nomme la clé ; `follow` `$rôle` non déclaré refusé, déclaré accepté ; erreurs de format de `follow` et `bone` rapportées par leur clé ; une action sans les clés se valide comme avant ; `GetFollowReference` rend `null` pour les autres actions ; build ; tests.
- Commit : `feat(cutscene): validate the follow and bone of PlayCameraTrack`

### ⏳ E3.3 — Suivi dans `CameraTrackComponent`

- Objectif : D2, D4, D5, D7. Le composant ajoute la position d'une source à la position de la clé, par `SetPose`, et se repose à chaque `Update` quand il suit.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs` ; un contrat `internal` minimal pour la source (une interface à une méthode `TryGetWorldPosition(out Vector3)` ou un délégué mis en cache : choix local, rien d'alloué par image), `Play` : surcharge `internal`, `Play()` inchangée ; tests dans `CasaEngine.Tests/Video/` (à côté de `CameraTrackComponentTests`, avec `CameraTrackTestRig`).
- Étapes :
  1. `Play` avec source : la source est posée avant la première pose, donc la première image porte déjà le suivi. `Play()`, `Stop`, la fin (`End`), `OnDisable` et la libération l'effacent.
  2. `SetPose` : `position = pose.Position + source`, dans une variable locale (la pose reste intacte) ; la dernière pose échantillonnée est copiée seulement avec une source ; `Update` la repose, avec la lecture fraîche de la source, tant que `_isPlaying && _hasPose` (avec ou sans horloge vidéo, pistes `step` comprises).
  3. Source illisible ou entité sortie du monde : le suivi s'arrête, le dernier terme reste, un avertissement une seule fois (D5).
- Validation : sans source, le comportement et les valeurs écrites sont ceux d'avant (les tests existants du composant passent inchangés) ; avec une source fixe, `position` = clé + source ; avec une source qui se déplace, la caméra la suit à chaque `Update`, même sur une piste `step` entre deux images et avec une horloge vidéo ; orientation, champ de vision et plans inchangés (orientations comparées au signe près, D7) ; arrêt du suivi sur source illisible, un seul message ; `Play()` après un `Play(source)` n'a plus de suivi ; aucune allocation par `Update` (mesure comme pour les pistes `linear`) ; build ; tests.
- Commit : `feat(camera-track): let a camera track follow a position`

### ⏳ E3.4 — `PlayCameraTrack` suit une entité ou un os (fabrique)

- Objectif : D3. Le `case` résout `follow` et `bone` avant de jouer, passe la source au composant, échoue clairement.
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` (le `case` `:344-376` et l'aide de l'os coupée en deux à `:1192`, `PlaySound` inchangé) ; tests dans `CasaEngine.Tests/Cutscenes/` et `CasaEngine.Tests/Video/` (GPU, comme `CameraTrackCutsceneActionGpuTests`).
- Étapes :
  1. Couper `TryGetSoundSource` : la partie entité-racine reste ; la partie maillage → pose → joint devient une aide privée qui prend le nom d'action, le nom d'entité et l'os. `PlaySound` l'appelle avec ses messages exacts. Aucune autre ligne de `PlaySound` ne change.
  2. `case` `PlayCameraTrack` : sans `follow`, le code actuel (`Play()`), à l'octet près ; avec `follow`, `ResolveEntity`, refus de l'entité de la caméra, aide de l'os, lecture de la source (`TryGetSoundSourcePosition`), échec par `FailPlay` si la lecture initiale échoue, puis `Play(source)`. Le reste du `case` (attente, `finally`, génération) ne change pas.
- Validation : `PlaySoundAtEntityCutsceneActionTests` passent inchangés (messages) ; `follow` par nom et par `$rôle` ; la caméra suit la racine, puis un os, d'un modèle déplacé par `MoveBy` ou animé ; os absent, maillage absent, pose absente, entité absente, entité de la caméra : échec nommant l'entité et l'os, la piste ne démarre pas ; une piste sans `follow` donne exactement les poses d'avant ; entité suivie qui quitte le monde en cours de lecture : suivi arrêté, piste jusqu'au bout ; arrêt de la lecture : la piste s'arrête, la caméra garde sa pose ; build des deux solutions ; tests.
- Commit : `feat(cutscene): make PlayCameraTrack follow an entity or a bone`

### ⏳ E3.5 — Preuve du rendu interpolé : une caméra qui suit ne saccade pas contre le modèle dessiné

- Objectif : D8. Mesurer, dans une portée de rendu ouverte, l'écart entre la caméra dessinée et l'os dessiné.
- Fichiers : tests dans `CasaEngine.Tests/Cutscenes/` (ou `Animation/`), qui s'appuient sur les outils de `SkinnedMeshRenderPoseTests` et de `RenderInterpolationDrawPathTests` ; aucun code de production.
- Étapes :
  1. Un modèle à squelette dont un os se translate à vitesse constante (clip à deux clés), sa racine déplacée par `MoveBy`, posé par un directeur à pas du jeu avec une `RenderInterpolationClock` ; une caméra dont la piste est jouée avec suivi de cet os ; les deux attachés à la même horloge.
  2. Dans la portée ouverte, pour `alpha` = 0, 0,25, 0,5, 0,75, 1 et plusieurs pas : la position monde de la caméra dessinée moins le décalage de la clé, moins la position monde de l'os dessiné (racine dessinée × palette dessinée de l'os, squelette de test à pose de liaison neutre).
  3. Trois ordres du `Commit` : avant les mises à jour des entités (comme `World.Update`, E0 point 7), après elles, et sans commit à l'image sans pas.
  4. Un cas témoin : la caméra non attachée à l'horloge, qui doit montrer la saccade (le test échoue si l'attache ne change rien : il prouve qu'il mesure quelque chose).
- Validation : pour chaque ordre, le **biais constant** et la **saccade** mesurés sont écrits dans la note de la tâche. Critère : saccade sous 1e-3 dans l'ordre pris en charge ; le biais constant est mesuré, non corrigé. Aucune écriture dans la portée (le test tourne en `DEBUG`). Si la saccade dépasse le seuil dans l'ordre pris en charge, ou si le suivi demande un changement d'échantillonnage, de `CutsceneDirector.cs` ou une lecture de la pose dessinée de l'os : ⚠️ Blocked, question O1 de « Points ouverts », arrêt.
- Commit : `test(cutscene): prove a following camera against the interpolated draw`

## Phase 2 — Éditeur

### ⏳ E3.6 — Éditeur : `follow` et `bone` de `PlayCameraTrack`

- Objectif : D6 (rôles dans l'éditeur), D10.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs` (`:209-212` : `follow` de sens `Entity`, `bone` texte), `CutsceneActionSummary.cs` (`:42`), `CutsceneReadOnlyDocumentBuilder.cs` (`:119-121`), `CutsceneRoleEditing.cs` (clé `follow`, `Collect`), `CutsceneTimelineProjection.cs` (aucun changement prévu : le test le prouve), tests dans `CasaEngine.Tests/EditorServices/Cutscenes/` (propriétés, résumé, document en lecture seule, renommage et suppression de rôle, perte de fidélité au chargement des clés mal formées).
- Validation : les deux lignes apparaissent dans le panneau (texte vide : clé non écrite à la sauvegarde) ; un renommage de rôle réécrit `entity` et `follow` d'un même `PlayCameraTrack` dans une seule entrée d'historique, et annule d'un coup ; la suppression d'un rôle utilisé par `follow` est refusée avec le décompte ; le résumé montre `follows entité:os` seulement quand `follow` est donné ; la projection de la timeline d'un `PlayCameraTrack` avec et sans `follow` est la même ; `bone` ou `follow` mal formés sont une perte de fidélité nommée par la clé ; build de `CasaEngine.Editor.MonoGame.sln` ; tests.
- Commit : `feat(editor): edit the follow and bone of PlayCameraTrack`

## Phase 3 — Démo, docs, ADR

### ⏳ E3.7 — Démo : une caméra qui suit l'os d'un modèle en mouvement

- Objectif : une démo `CasaEngine.Demos` (thème Cutscenes) où un modèle à squelette animé se déplace, et où une caméra joue une piste qui suit un de ses os (la tête), avec la piste en décalage de monde ; une touche active et coupe l'interpolation du rendu (comme `RenderInterpolationDemo`) pour voir la caméra rester accrochée au modèle dessiné.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneCameraFollowDemo.cs`, `CasaEngine.Demos/DemosGame.cs` (enregistrée en dernier, après `CutsceneEntityPresenceDemo`), une piste `.cameratrack` générique et son entrée dans `CasaEngine.Demos/Content/AssetInfos.json` (les démos lisent le catalogue du dossier `Content` ; `AssetCatalog.AddInternal` est interne), `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Le modèle de la démo de présence (`SkinnedMesh\Soldier.glb`, os `mixamorig:Head`), un `Walk` ou un clip en boucle et un `MoveBy` ; la caméra avec un `CameraTrackComponent` et un `PlayCameraTrack` avec `follow` et `bone`, jouée par le directeur du monde (E0 point 7 : un directeur à pas du jeu refuse la piste).
  2. Ordre des entités : la caméra est ajoutée après le modèle, pour qu'elle lise l'état de l'image courante (doc de E3.8).
  3. Trace à l'écran : os, position de la caméra, décalage ; touches `Cutscene.Restart`, `Cutscene.Stop`, une touche pour l'interpolation.
- Validation : build de `CasaEngine.MonoGame.sln` ; lancement de quelques secondes sans erreur dans le journal ; ce qu'il faut voir est écrit dans `demos-check-notes.md` : l'auteur la regarde (🧪).
- Commit : `feat(demos): show a camera following a bone in a cutscene`

### ⏳ E3.8 — Docs et ADR-0320

- Objectif : documenter l'action, ses limites et la mesure de E3.5 ; l'ADR-0320 `Proposed` et sa ligne d'index.
- Fichiers : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (section « PlayCameraTrack and StartCameraTrack » : tableau des champs, `follow` et `bone`, axes du monde, ordre de mise à jour, rôle, échec, fin du suivi, interpolation du rendu et attache des deux entités), `docs/engine/camera-behaviour-components.md` (`CameraTrackComponent` : suivi), `docs/editor/cutscene-editor.md` (champs, résumé, rôle `follow`), `docs/decisions/0320-a-camera-track-may-follow-an-entity-or-a-bone.md`, `docs/decisions/README.md` (ligne `ADR-0320`, entre 0319 et 0321), ce plan, `docs/tasks/README.md`.
- Contenu de l'ADR : contexte (faits de E3.0), décision (D1 à D10), alternatives écartées (recalculer la piste par position ; rotation liée à l'entité, hors périmètre ; suivi lu à l'état dessiné, impossible dans la portée), conséquences (un moteur plus ancien ignore les clés ; décalage mesuré en E3.5 ; l'entité suivie et la caméra doivent être attachées à la même horloge ; `StartCameraTrack` sans suivi).
- Validation : `bash Tools/check-docs.sh --strict` ; relire l'ADR, la doc et la démo pour les noms interdits ; build.
- Commit : `docs(decisions): record that a camera track may follow an entity or a bone`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | **Question au coordinateur si E3.5 bloque ou si la mesure surprend.** (a) Dans le jeu aval, où se joue `PlayCameraTrack` ? Un directeur à horloge pilotée par le jeu le refuse (`CutsceneDirector.cs:560`) : la piste suivie doit se jouer par un directeur du monde, alors que le modèle est posé par un directeur à pas. (b) Le jeu fait-il son `Commit` avant ou après la mise à jour des entités, et pose-t-il ses clips par `PlayClip` (temps de rendu : un demi-pas d'avance de l'état logique sur le dessiné) ou par `SeekAnimation` ? Si la saccade n'est pas nulle dans l'ordre réel, les options sont : une lecture de la pose de rendu de l'os (accès interne à `SkinnedMeshComponent`, hors des fichiers annoncés), ou un changement de `CutsceneDirector.cs` ; aucune n'est faite sans accord. | E3.5, E3.8 |
| O2 | `StartCameraTrack` ne gagne pas de suivi (le plan aval ne le demande pas) : à confirmer si le jeu aval en a besoin. | hors de ce plan |

## Hors périmètre

- Une option « tourner avec l'entité » (décalage dans les axes de l'entité ou de l'os) : à ajouter plus tard.
- Le suivi pour `StartCameraTrack`, un suivi par plusieurs entités, un os choisi dans un maillage autre que celui de `PlayClip`.
- Tout changement du format `.cameratrack`, de l'échantillonnage (`step`, `linear`, Hermite), de `VideoSpriteComponent`, de `MdecVideoPlayer`, de `CutsceneDirector.cs`.
- Un amortissement, un retard ou une anticipation du suivi (lissage de la cible).
- Corriger le biais constant de rendu mesuré en E3.5 (un pas ou un demi-pas) : il est écrit, pas corrigé.
- Un éditeur des clés de piste caméra (ADR-0266).
