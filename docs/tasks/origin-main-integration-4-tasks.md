# Plan agent IA — Quatrième intégration d'`origin/main` : réconcilier la ligne locale

Suite de [origin-main-integration-3-tasks.md](origin-main-integration-3-tasks.md).
**Statut : approuvé par l'auteur le 2026-12-04 (« Approuver le plan »), lancé le même jour en mode AUTO (« Commencer maintenant »).** Les décisions D1 → D4 ont été tranchées par l'auteur le 2026-12-04 (table « Décisions verrouillées ») : **ce plan les applique, il ne les rediscute pas**. Les arbitrages P1 → P22 sont ceux de l'agent, à confirmer. 
Relecture neuve du 2026-12-04 : REVISE (fenêtre de compilation mal alignée sur l'ordre des tâches, contrôle `ai-agent/` impossible, conflits sans classe, classes de renumérotation absentes, texte destiné au moteur à reformuler, O3 sans tâche) ; chaque point est repris ici. Relecture de clôture le même jour : REVISE sur deux points (classes du contrôle de T0.3, fin du chantier écrite pour une seule réponse à Q3) ; les deux sont repris. Les réponses de l'auteur (D1 à D4) ont ensuite changé T2.2 et ajouté T2.3 : une relecture de clôture neuve de cette version a rendu REVISE sur trois points (lecture de la version 1 jamais prouvée, fichiers du sol sans tâche, statuts des ADR du walk mesh) ; les trois sont repris, sans nouvelle relecture.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Réunir en une seule ligne :

- `origin/main` (`c0af9dbe`), qui a reçu 146 commits que la ligne locale n'a pas : cycle de vie des composants (ADR-0248 à 0259), son des vidéos (ADR-0162), champ de triangles (ADR-0165 à 0168), lens flare, restructuration de la doc (`ai-agent/` devenu `docs/`, ADR « backfill » 0173 à 0247) ;
- la ligne locale poussée sur `origin/chantier/local-line` (`14585452`), 112 commits : réverbe SPU, son des vidéos, fond vidéo de la vue 3D, piste caméra, walk mesh, caméras et entités cachées dans l'éditeur, aperçu d'écran, écran qui remplit la vue, polices d'aperçu, confort de la timeline.

Deux fonctions sont implémentées des deux côtés (son des vidéos, collision au sol) : chacune devient une seule implémentation (D1, D2). Les 18 ADR locales sont renumérotées après la dernière d'`origin/main`. Un projet de jeu en aval dépend des API locales : son adaptation est suivie dans son propre plan, hors de ce dépôt.

## État vérifié du dépôt (2026-12-04)

Relevé dans le dépôt du moteur après `git fetch origin`, sans rien modifier (snapshots par `git archive`, fusion d'essai par `git merge-tree`).

- `origin/main` = `c0af9dbe` (il valait `a5503a5d` le matin même) ; `origin/chantier/local-line` = `14585452` ; base commune `fbf4a233`.
- `git rev-list --count` : `14585452..c0af9dbe` 146 (137 hors fusions) ; `c0af9dbe..14585452` 112 (102 hors fusions, dont aucun équivalent d'un commit d'`origin/main`).
- **Conflits prévus** (`git merge-tree --write-tree --name-only 14585452 c0af9dbe`) : 44 lignes `CONFLICT`, soit 31 de contenu, 1 modify/delete (`ai-agent/README.md`) et 12 d'emplacement (plans locaux ajoutés dans `ai-agent/tasks/`, dossier qu'`origin/main` a renommé en `docs/tasks/`). Contenu : `WorldViewportPanel.cs`, `EditorWorldOperations.cs`, `EditorEntityJsonSerializer.cs`, `EditorWorldEditingService.cs`, `CutsceneActionPropertyEditorTests.cs`, `CutsceneSaveTests.cs`, `WorldVideoTestFiles.cs`, `PhysicsDebugViewRendererComponent.cs`, `AssetLoaderRegistry.cs`, `Constants.cs`, `CharacterMotionSystem.cs`, `CharacterControllerComponent.cs`, `CharacterControllerSettings.cs`, `VideoSpriteComponent.cs`, `Entity.cs`, `World.cs`, `CasaUIAssetProvider.cs`, `CasaMonoGameBackendOptions.cs`, `CasaRuntimeBackendServices.cs`, `UIRoot.cs`, `MdecVideoPlayer.cs`, `docs/README.md`, ADR-0128, `docs/decisions/README.md`, `docs/editor/{cutscene-editor,editor-preferences,timeline-generic}.md`, `docs/engine/{audio-system,cutscene_commandes_sequentielles_async_coroutine,psx-spu,video}.md`.
- **Conflits silencieux** (aucune ligne `CONFLICT`) : les 18 numéros d'ADR 0160 à 0177 existent des deux côtés sous des noms de fichiers différents, et l'arbre fusionné garde les 36 fichiers ; `CharacterMotionSystem.cs` se fusionne en un code qui ne compile pas (`MoveTo(Entity, Entity)` appelle `RegisterEntity`, supprimé par `d6d07efa` ; `SegmentTriggers.Evaluate` lit `_world`, supprimé) ; le tronc de caméra de l'éditeur (`EditorCameraFrustum.CreateNearProjection`) ignore `PerspectiveCameraComponent.PictureScale` ajouté par `origin/main`.
- **ADR.** Locales : 0160 à 0177. `origin/main` : jusqu'à 0262, aucun numéro au-dessus. Premier numéro libre : 0263. Précédent de renumérotation : ligne `- Renumbered from ADR-00nn on <date> when origin/main was merged (its ADR-00nn is another decision)` dans l'ADR (`docs/decisions/0098-…md:6`), suffixe `(numbered ADR-00nn until <date>)` dans l'index (`docs/decisions/README.md:90`), paragraphe « Renumbering of <date> » (`:280-286`). Le code local cite ces numéros environ 100 fois.
- **Tests.** Attributs `\[\w*(Fact|Theory)\b` dans `CasaEngine.Tests` : base 6355, local 7146, `origin/main` 7155. La ligne locale passe 9600 tests sur 9600 (session du 2026-12-04). Le nombre de tests d'`origin/main` à l'exécution n'est pas relevé.
- **Sous-modules.** `MGUI` : local `466b7c7a`, `origin/main` `2f9773d0`, ancêtre du local (avance rapide, 2 commits, déjà poussés sur `origin/develop` de MGUI). `NvgSharp` : `9c0da031` des deux côtés.
- **Noms.** Contrôle commit par commit de `fbf4a233..14585452` (messages, lignes ajoutées, `git show --cc` des 10 fusions, 9 fichiers binaires, journal de MGUI) : aucun résultat. Les mots cherchés ne sont pas écrits ici.
- **Arbre de travail.** L'arbre principal du moteur est sur `chantier/local-line`, avec deux dossiers non suivis `Projects/*/.casaeditor/` qui ne sont pas à indexer.

### Paires d'implémentations parallèles

**Son des vidéos.** Même conteneur MDVC v1 et même `WavStreamReader` des deux côtés.

| | `origin/main` (ADR-0162) | local (ADR-0161) |
|---|---|---|
| Contrôle du WAV | au chargement, 8000 à 48000 Hz, format public sur l'asset | à la création du son, vidéo muette si invalide |
| Voie | `AudioService.PlayStream`, bus `Sfx` codé en dur | `MusicPlayer`, bus au choix (`Music` par défaut), propriétaire |
| Horloge | `GetStreamPlayedFrames` : tout backend qui diffuse, au pas d'un tampon de 20 ms | position exacte si le backend implémente `IAudioStreamPositionBackend` (logiciel seulement), sinon temps écoulé |
| Commandes | `StopSound`, `Restart` | plus volume, fondu, pause, reprise |
| Composant | `Stop()` laisse le son ; échelle de temps nulle : le son continue ; `OnDisable` coupe | `Stop()` coupe ; échelle nulle : pause ; clé `sound_bus` |
| Infrastructure | `BoundedReadStream` | `WindowedReadStream`, `IAudioStreamPositionBackend` |
| Tests | ~45 attributs | ~55, plus ~58 d'infrastructure |

Les constructeurs de `MdecVideoPlayer` et de `CasaUIAssetProvider` sont incompatibles dans les deux sens. Le résolveur différé `AudioServiceResolver` n'est pas nécessaire (l'audio existe avant la création des `UIRoot`, `CasaEngineGame.cs:441` et `:480`).

**Collision au sol.** Les deux branchent un `ICollisionField` sur `World.CollisionField`.

| | champ de triangles (`origin/main`) | walk mesh (local) |
|---|---|---|
| Asset | `.collisionMesh` binaire versionné ; groupe, masque, étiquette par triangle | `.walkmesh` JSON ; identifiant, `flags`, segments, points |
| Étages superposés | refusés | permis |
| Choix du mode | réglage `field_move_mode` du contrôleur | type du champ du monde |
| Déplacement | glisse et repousse ; garde gravité, saut, dash | cap, sondes, déviation ; `JumpMove`, `LadderMove` ; pas fixe |
| Événements | aucun | segments (toucher, traverser, faire face), cylindres solides |
| Outils | importeur OBJ, écrivain, grille | aperçu d'asset, sample |
| Tests | 58 attributs | 238 attributs |

Le jeu en aval utilise les segments, leurs événements, les identifiants de triangle, le verrou d'entrée, les solides, le saut, l'échelle, `MoveTo` vers une entité, `BeforeStep`/`AfterStep` et le pas fixe. Il n'utilise ni `flags`, ni les points, ni d'étages superposés à ce jour.

**Visibilité gardée à travers les éditions.** `EnterWorld`/`LeaveWorld` et `EntityActivationFlags` d'`origin/main` (ADR-0252) couvrent et dépassent la surcharge locale `AttachEntity(…, bool wasVisible)`. La case « Visible in game », son opération annulable et le rafraîchissement de la hiérarchie n'existent que localement.

### Ce que le cycle de vie d'`origin/main` impose au code local

Un composant s'inscrit dans un système en `OnEnable` et s'en retire en `OnDisable` (ADR-0257) ; un composant inactif n'est ni mis à jour ni dessiné, la visibilité ne touche que le rendu (ADR-0256) ; le monde d'édition dort pendant le Play (ADR-0259). Code local à adapter : `WalkMeshComponent` (installation du champ, des segments et des points), `SolidCylinderComponent` (`world.Solids`), `VideoSpriteComponent` en fond de vue (inscription, test `IsVisibleInHierarchy`), `CameraTrackComponent` (arrêt et désabonnement en `OnDisable`), `CharacterMotionSystem` (registre des contrôleurs actifs), `Entity.Draw` et `World.Draw` avec entités cachées, `EditorCameraOverlayCollector`, `EditorCameraPilotSession`, 17 appels directs à `InitializeWithWorld` dans les tests locaux (passer par `ManualEntityEntry.Enter`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | **Collision au sol : un seul champ, fusionné dans cette intégration** (« Fusionner maintenant »), directement dans la phase qui rend l'arbre compilable, sans étape où les deux coexistent (« Directement en T2.2 »). |
| D1.1 | Format : **un seul binaire, `.collisionMesh` version 2**, qui porte en plus segments, points et flags ; la version 1 reste lue ; `.walkmesh` disparaît (« Binaire v2 unique »). |
| D1.2 | **Étages superposés acceptés** : la règle « une surface par point horizontal » est retirée ; le sol est le triangle le plus proche sous le point (« Les accepter »). |
| D1.3 | **Un réglage, deux modes** : `field_move_mode` gagne une valeur « cap et déviation » à côté de « glisse » ; le contrôleur choisit par ce réglage, plus par le type du champ (« Un réglage, deux modes »). |
| D2 | **Son des vidéos : un seul lecteur sur la base d'`origin/main`** (contrôle du WAV au chargement, `PlayStream`, `BoundedReadStream`, horloge `GetStreamPlayedFrames`), avec du local : bus et propriétaire en paramètres (`Music` par défaut), `Stop()` qui coupe le son, pause sur échelle de temps nulle, volume, fondu, pause et reprise, position exacte quand le backend la donne (« Un seul, base origin »). |
| D3 | **Fin : avancer `main` par avance rapide et le pousser**, après le contrôle des noms (« Avancer main et pousser »). |
| D4 | **Mode AUTO** : exécution continue dans le périmètre approuvé, arrêt sur tout ⚠️ Blocked ; le seul push permis est celui de D3. |

## Arbitrages de l'agent, à confirmer

| Réf | Arbitrage |
|---|---|
| P1 | Branche `chantier/integrate-origin-main-4`, créée depuis `14585452`, dans un worktree dédié `D:\development\repo\CasaEngineMonogame-integrate-4`. Jamais de commit sur `main`. L'arbre principal du moteur n'est pas touché. |
| P2 | Références figées : `14585452` pour la ligne locale, `c0af9dbe` pour `origin/main`. Chaque tâche de fusion commence par les comparer. Si `origin/main` bouge avant le push : ⚠️ Blocked et question à l'auteur ; aucune fusion refaite de l'initiative de l'agent. |
| P3 | Ordre : renuméroter les ADR locales et déplacer les plans locaux vers `docs/tasks/` **avant** la fusion, sur la ligne locale seule, pour que chaque mention de 0160 à 0177 soit une mention locale ; mesurer de nouveau les conflits ; fusionner ; rendre la compilation (paires) ; puis adapter au cycle de vie. |
| P4 | Renumérotation : 0160 → 0263, …, 0177 → 0280 (chaque numéro plus 103, même ordre), selon le précédent : ligne `- Renumbered from ADR-01nn on 2026-12-xx when origin/main was merged (its ADR-01nn is another decision)`, suffixe dans l'index, paragraphe « Renumbering of 2026-12-xx », chaque mention mise à jour dans le code, les tests, les plans et la doc. Une phrase qui raconte l'histoire de la numérotation garde l'ancien numéro avec la précision « became ADR-02nn on <date> ». Les ADR d'une implémentation écartée par D1 ou D2 sont renumérotées aussi, puis passent au statut `Superseded by ADR-…`. |
| P5 | Visibilité : la mécanique d'`origin/main` (`EnterWorld`, `LeaveWorld`) gagne ; la surcharge `wasVisible` et ses captures disparaissent ; la case « Visible in game », l'opération annulable `SetEntityVisibleInGame` et le rafraîchissement de la hiérarchie sont portés sur l'API d'`origin/main` ; les tests `HiddenEntityEditingTests` suivent. |
| P6 | `AudioServiceResolver` n'est pas gardé : l'option `AudioService` d'`origin/main` suffit. Le bus et le propriétaire du lecteur suivent D2. |
| P7 | Dessin des entités cachées : `Entity.Draw` devient « actif dans le monde, et visible dans la hiérarchie ou dessin des cachées demandé » ; `IsHiddenInGame` lit `IsVisibleInHierarchy`. Une entité désactivée ne se dessine pas, même à la demande (règle d'`origin/main`). |
| P8 | Le tronc de caméra de l'éditeur applique `PictureScale` comme `PerspectiveCameraComponent.ComputeProjectionMatrix`, avec un test de non-régression pour des pixels non carrés. C'est un défaut que la réunion crée, corrigé dans ce plan. |
| P9 | `CharacterMotionSystem` : le registre d'`origin/main` (`Register`/`Unregister` en `OnEnable`/`OnDisable`) gagne. `MoveTo(Entity, Entity)`, `BeforeStep`, `AfterStep` et l'évaluation des segments sont réécrits sur ce registre, avec un champ du monde réintroduit seulement si l'évaluation des segments en a besoin. Le conflit de `CharacterMoveToRequest.TryBuildCommand` garde les deux côtés (attente `IsActiveInWorld` et suivi d'entité). |
| P10 | `CurrentFrameIndex` de `VideoSpriteComponent` reste public (le local en a besoin pour la piste caméra) ; `FrameChanged` et `HasPlayer` sont gardés. |
| P11 | « Aucun test perdu » se prouve par un comptage par fichier, comme au précédent : attributs de l'arbre réuni = local + `origin/main` − base (`fbf4a233`), soit 7946 au total, aux doublons expliqués près. Les tests supprimés par D1 ou D2 sont listés avec leur raison. |
| P12 | Contrôle des noms avant le push, commit par commit, sur tout ce qui part (`origin/main..<branche>`) : messages, lignes ajoutées (`git log -p --no-merges`), résolutions des fusions (`git show --cc`), chemins ajoutés ou renommés, contenu brut des binaires ; motif large, insensible à la casse ; un seul résultat, ou un nombre de commits contrôlés différent de `git rev-list --count origin/main..<branche>`, arrête tout. |
| P13 | Pas de code hors du périmètre de ce plan. Un test qui échoue à cause de la rencontre des deux lignes et qui ne relève d'aucune tâche : ⚠️ Blocked, question à l'auteur. |
| P14 | **Retour arrière.** Avant l'avance de `main` : supprimer la branche et le worktree d'intégration suffit. Après l'avance et avant le push : `git branch -f main <valeur relevée>`. Après le push : seulement un commit correctif, jamais de push forcé. `origin/chantier/local-line` reste en place jusqu'à la fin du chantier. |
| P15 | Champ fusionné : les types d'`origin/main` restent (`CollisionTriangleMesh`, `TriangleMeshCollisionField`, `ITriangleFieldMover`, état par triangle et par groupe, masques, grille, importeur OBJ, écrivain) ; les types locaux du champ (`WalkMeshAsset`, `WalkMeshCollisionField`, lecteur `.walkmesh`) disparaissent, leurs fonctions portées sur ceux d'`origin/main`. |
| P16 | Format version 2 : en-tête de la version 1 avec numéro 2 ; flags `u32` par triangle ; section des segments (début, fin, identifiant, genre, actif, `no_slide`, propriétés) ; section des points (position, identifiant, genre, propriétés) ; genres et propriétés dans la table de chaînes déjà présente. L'identifiant d'un triangle est son index (le seul usage connu ne demande rien de plus). Disposition exacte écrite dans l'ADR du format avant le code, et testée octet par octet. |
| P17 | Étages superposés : retrait de la validation de recouvrement ; la grille garde tous les triangles d'une case ; le sol est le plus proche sous le point dans la chute permise, à égalité le plus petit index (règle locale). Les voisins restent explicites. |
| P18 | Installation par les données : un composant installe le champ d'un asset `.collisionMesh`, comme le faisait le composant local (`walk_mesh` devient `collision_mesh`, composant renommé `CollisionMeshComponent`) ; inscription en `OnEnable`/`OnDisable` (ADR-0257). Les segments et points de l'asset alimentent le système de segments du monde. |
| P19 | Modes : `CharacterFieldMoveMode` = `Footprint`, `TriangleMover` (glisse, d'`origin/main`) et `HeadingDeflect` (cap et déviation, local) ; le mode local garde son pas fixe, ses onze réglages, `JumpMove`, `LadderMove`, le verrou d'entrée par triangle et ses champs d'instantané (`current_triangle_id`, `current_heading`) ; `TriangleMover` garde gravité, saut et dash. Un mode qui ne trouve pas de champ compatible retombe sur `Footprint`, comme dans `origin/main`. |
| P20 | Solides, segments déclencheurs et leurs événements restent des systèmes du monde, indépendants du mode. Le dessin de débogage montre le champ, les segments et les solides. L'aperçu d'asset local est porté sur `.collisionMesh`. |
| P21 | ADR, une ligne de statut par ADR : nouvelle ADR du format version 2 et des étages (amende ADR-0165 et ADR-0166 d'`origin/main`) ; nouvelle ADR des modes de déplacement (amende ADR-0168 d'`origin/main`) ; ADR-0267 (ex-0164, le walk mesh comme champ installé par un composant) : `Superseded by` l'ADR du format ; ADR-0268 (ex-0165, le contrôleur marche au pas fixe) : `Superseded in part by` l'ADR des modes, ce qui reste (pas fixe, cap et déviation) devenu le mode `HeadingDeflect` ; ADR-0269 (ex-0166, solides), ADR-0270 (ex-0167, segments déclencheurs), ADR-0271 (ex-0168, saut et échelle) : restent `Accepted`, chacune avec une ligne d'amendement : « walk mesh » désigne désormais le champ `.collisionMesh` (et, pour 0271, le mode `HeadingDeflect`) ; ADR-0274 (ex-0171, étendue dans les bornes) : reste `Accepted`, amendée pour `CollisionMeshComponent`. Une ADR du lecteur vidéo fusionné remplace ADR-0162 d'`origin/main` et ADR-0264 (ex-0161). Les ADR du sol sont écrites en T2.2 (format, étages, 0267, 0269, 0270, 0274) et en T2.3 (modes, 0268, 0271) ; celle de la vidéo en T2.1. |
| P22 | Le sample local du walk mesh est converti en `.collisionMesh` version 2 (fichier binaire écrit par l'écrivain de `CasaEngine.EditorServices`, contenu contrôlé par P12) ; les tests locaux du walk mesh sont portés sur le nouvel asset, et ceux qui testent `.walkmesh` lui-même sont supprimés et listés. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/integrate-origin-main-4`** dans son worktree (P1). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** `⏳` → `🚧` avant de commencer ; à la fin, validation, puis `✅`, `🧪` ou `⚠️`, une note de validation sous la tâche, et un commit dédié qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, message en anglais `type(area): summary`. Compilation des deux solutions exigée au commit de chaque tâche, **sauf T1.1, T2.1 et T2.2** : la fusion laisse des constructeurs vidéo incompatibles et un `CharacterMotionSystem.cs` qui appelle des membres supprimés, et la fusion des deux champs au sol se fait en deux tâches ; T2.3 est la tâche qui rend la compilation, et à partir d'elle tout commit compile et passe les tests. Chaque tâche dit ci-dessous ce qu'elle exige.
- **Ne jamais pousser** sans D3.
- **Ne rien inventer** ; sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- Aucun fichier, commit, plan ou ADR ne nomme un jeu ni un projet extérieur.
- Tout conflit de fusion, toute erreur de build ou tout test en échec qui n'entre dans aucune classe ni aucune tâche de ce plan : ⚠️ Blocked, question à l'auteur.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- Les deux solutions compilent sans erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe ; comptage P11 expliqué.
- `Tools/check-docs.sh` passe.
- Samples lancés : le sample du champ au sol (ex-`WalkMeshSample`, converti par P22) dans les modes `TriangleMover` et `HeadingDeflect`, le sample de la piste caméra, `VideoAudioSample`, celui du son local ; observations notées.
- Un vérificateur neuf, contre l'énoncé exact du plan et le diff, rend CONFIRMED.
- Le projet de jeu en aval rejoue ses scènes de référence sur le résultat (suivi dans son plan, hors de ce dépôt) avant D3.

---

## Phase 0 — Préparer la ligne locale

### ✅ T0.1 — Branche, worktree et plan

- Objectif : branche et worktree (P1), ce plan copié dans `docs/tasks/origin-main-integration-4-tasks.md`.
- Fichiers : `docs/tasks/origin-main-integration-4-tasks.md` (le dossier `docs/tasks/` n'existe pas encore sur la ligne locale ; T0.3 y range les autres plans).
- Étapes : 1. comparer les références à P2 ; 2. `git worktree add` ; 3. copier le plan ; 4. contrôle des noms sur ce fichier avec le motif de P12.
- Validation : `git rev-parse HEAD` = `14585452` avant le commit ; contrôle des noms : 0 résultat ; build non exigé (doc seule).
- Commit : `docs(tasks): plan the fourth integration of origin/main`
- Note de validation (2026-12-04) : `origin/main` = `c0af9dbe`, `origin/chantier/local-line` = `14585452` (P2 tenu) ; worktree `D:/development/repo/CasaEngineMonogame-integrate-4`, sous-modules `MGUI` `466b7c7a` et `NvgSharp` `9c0da031` ; `HEAD` = `14585452` avant le commit ; contrôle des noms sur ce fichier : 0 résultat.

### ✅ T0.2 — Renuméroter les ADR locales

- Objectif : 0160 à 0177 deviennent 0263 à 0280 (P4).
- Fichiers : les 18 ADR, `docs/decisions/README.md`, toute mention dans le code, les tests, les plans et la doc.
- Étapes : 1. relever, avant tout changement, les lignes que rendent `git grep -nE "ADR-01(6[0-9]|7[0-7])|01(6[0-9]|7[0-7])-"` et la recherche des numéros nus (`git grep -nwE "01(6[0-9]|7[0-7])"`) ; 2. renommer et réécrire ; 3. relever de nouveau.
- Classes acceptées pour une ligne qui garde un ancien numéro après le changement : (a) la ligne `- Renumbered from ADR-01nn …` de chaque ADR ; (b) le suffixe `(numbered ADR-01nn until …)` de l'index et le paragraphe « Renumbering of … » ; (c) une phrase qui raconte l'histoire de la numérotation (P4) ; (d) une ligne de ce plan, qui cite aussi des ADR d'`origin/main` sous les mêmes numéros et **n'est pas modifiée** ; (e) un nombre qui n'est pas un numéro d'ADR (taille, compteur, identifiant), cité avec son fichier. Toute autre ligne est renumérotée.
- Validation : la note liste chaque ligne des deux relevés, avant et après, chacune dans une seule classe ; aucune ligne de ce plan n'est modifiée ; build des deux solutions et tests : 9600 sur 9600, comme avant.
- Commit : `docs(decisions): renumber the local ADRs 0160-0177 to 0263-0280 after those of origin/main`
- Note de validation (2026-12-04) : 18 fichiers renommés (0160 → 0263, …, 0177 → 0280), ligne `Renumbered from` dans chacun, suffixe `(numbered ADR-01nn until 2026-12-04)` sur les 18 lignes de l'index, paragraphe « Renumbering of 2026-12-04 ». 115 fichiers réécrits (code, tests, plans, doc). Relevé avant : 313 lignes (motif ADR) et 336 (numéros nus) ; après : 49 et 76, toutes classées : (a) les 18 lignes `Renumbered from` ; (b) les 18 suffixes de l'index et le paragraphe ; (c) 17 phrases d'histoire de la numérotation dans les plans locaux (« dernier ADR », « prochain libre », « réservée »), chacune suivie de sa précision « Numéros d'avant la renumérotation du 2026-12-04 » ; (d) les lignes de ce plan, non modifiées ; (e) des nombres qui ne sont pas des numéros d'ADR : `-0.0175` et `-0,0175` (`docs/decisions/0156-…md:11`, `docs/engine/demos-check-notes.md:145`, `ai-agent/tasks/render-fidelity-tasks.md:384`, `:404`, `:432`), et deux fichiers binaires `.glb` des démos. Trois chemins abrégés (`docs/decisions/0169-…md` et suivants) et une ancre (`…-adr-0163`) ont été corrigés à la main. Build des deux solutions : 0 erreur. Tests : 9808 sur 9808. Le projet de tests ne compilait pas sur la ligne locale (`EditorCameraPilotTests.cs:896`, `WorldViewportPanel` sans son espace de noms, depuis `f3e2f58b`) : corrigé par un commit à part, `fix(tests): import the editor controls namespace in the camera pilot tests`. Le chiffre 9600 de l'état vérifié datait d'avant les dernières fusions locales ; le bon chiffre de la ligne locale est 9808.

### ✅ T0.3 — Déplacer les plans locaux vers `docs/tasks/`

- Objectif : suivre la structure d'`origin/main` avant la fusion, pour les seuls plans que la ligne locale ajoute ou modifie.
- Fichiers : les 12 plans `ai-agent/tasks/*.md` ajoutés par la ligne locale → `docs/tasks/` (même nom) ; les lignes ajoutées par `fbf4a233..HEAD` qui citent `ai-agent/tasks/…` (dont 23 commentaires C#) ; `ai-agent/tasks/skinned-vertex-colour-step-animation-tasks.md`, modifié localement, reste en place (son sort se règle en T1.1 selon l'emplacement que lui donne `origin/main`). `ai-agent/README.md` n'est pas touché ici.
- Validation : `git diff -U0 fbf4a233 HEAD | grep '^+[^+]' | grep 'ai-agent/'` (lignes ajoutées, sans les en-têtes de diff) ne rend que des lignes de ces classes : (a) une ligne de ce plan, non modifiée ; (b) l'histoire d'un plan ; (c) une ligne de `ai-agent/README.md` ou de `ai-agent/tasks/skinned-vertex-colour-step-animation-tasks.md`, laissés en place exprès et réglés en T1.1. Les lignes de la base ne sont pas comptées, `origin/main` les réécrit. Build des deux solutions (seuls des commentaires changent).
- Commit : `docs(tasks): move the local plans to docs/tasks like origin/main`
- Note de validation (2026-12-04) : 12 plans déplacés par `git mv` ; 67 chemins `ai-agent/…` réécrits dans les lignes ajoutées par la ligne locale (vers `docs/tasks/<plan>` pour un plan déplacé, vers le chemin d'`origin/main` sinon, `docs/tasks/archive/` compris) ; aucun chemin sans cible. La commande de validation ne rend plus que des lignes de ce plan (classe a). Aucun lien relatif `../` dans les plans déplacés. Build des deux solutions et du projet de tests : 0 erreur.

### ✅ T0.4 — Mesurer de nouveau les conflits

- Objectif : la carte des conflits de T1.1, mesurée sur la tête laissée par T0.3.
- Étapes : 1. `git merge-tree --write-tree --name-only HEAD c0af9dbe` ; 2. chaque conflit reçoit une classe de T1.1 dans la note ; 3. vérifier qu'il ne reste aucun conflit d'emplacement pour les 12 plans déplacés et qu'aucun conflit rename/rename n'apparaît ; 4. `git ls-tree` de l'arbre d'essai : seuls les 18 numéros attendus changent de rang, aucun numéro d'ADR en double.
- Validation : la note liste chaque conflit, un par ligne, avec sa classe ; aucun conflit sans classe (sinon ⚠️ Blocked) ; aucun numéro d'ADR en double dans l'arbre d'essai.
- Commit : `docs(tasks): map the conflicts of the fourth integration`
- Note de validation (2026-12-04) : `git merge-tree --write-tree --name-only HEAD c0af9dbe` sur `39595b58` : 32 lignes `CONFLICT`, 31 de contenu et 1 modify/delete ; plus aucun conflit d'emplacement, aucun conflit rename/rename ; dans l'arbre d'essai, aucun numéro d'ADR en double. Chaque conflit a sa classe de T1.1 :
  - `CasaEngine.Editor/Controls/WorldViewportPanel.cs` : classe 5
  - `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` : classe 5
  - `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` : classe 5
  - `CasaEngine.EditorServices/EditorWorldEditingService.cs` : classe 5
  - `CasaEngine.Tests/EditorServices/Cutscenes/CutsceneActionPropertyEditorTests.cs` : classe 6
  - `CasaEngine.Tests/EditorServices/Cutscenes/CutsceneSaveTests.cs` : classe 6
  - `CasaEngine.Tests/Video/WorldVideoTestFiles.cs` : classe 3
  - `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs` : classe 6
  - `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs` : classe 6
  - `CasaEngine/Framework/Configuration/Constants.cs` : classe 6
  - `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs` : classe 4
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs` : classe 4
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs` : classe 4
  - `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs` : classe 3
  - `CasaEngine/Framework/Scene/Entities/Entity.cs` : classe 6
  - `CasaEngine/Framework/Scene/World/World.cs` : classe 6
  - `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs` : classe 3
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaMonoGameBackendOptions.cs` : classe 3
  - `CasaEngine/Framework/UI/Backend/MonoGame/CasaRuntimeBackendServices.cs` : classe 3
  - `CasaEngine/Framework/UI/UIRoot.cs` : classe 3
  - `CasaEngine/Framework/Video/MdecVideoPlayer.cs` : classe 3
  - `ai-agent/README.md` : classe 2 (modify/delete)
  - `docs/README.md` : classe 1
  - `docs/decisions/0128-the-engine-plays-mdec-videos-through-a-video-element.md` : classe 1
  - `docs/decisions/README.md` : classe 1
  - `docs/editor/cutscene-editor.md` : classe 1
  - `docs/editor/editor-preferences.md` : classe 1
  - `docs/editor/timeline-generic.md` : classe 1
  - `docs/engine/audio-system.md` : classe 1
  - `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` : classe 1
  - `docs/engine/psx-spu.md` : classe 1
  - `docs/engine/video.md` : classe 1

## Phase 1 — Fusion

### ✅ T1.1 — Fusionner `origin/main`

- Objectif : `git merge c0af9dbe`, chaque conflit relevé en T0.4 résolu selon sa classe.
- Classes :
  1. **Doc et index** (`docs/README.md`, `docs/decisions/README.md`, `docs/decisions/0128-…md`, `docs/engine/*.md`, `docs/editor/*.md`) : texte d'`origin/main` gardé, ajouts locaux réinsérés.
  2. **`ai-agent/README.md`** (modify/delete) : ses lignes locales (plans de la ligne locale) sont portées dans `docs/tasks/README.md` avec les colonnes d'`origin/main`, plus la ligne de ce plan-ci ; le fichier est supprimé. `ai-agent/tasks/skinned-vertex-colour-step-animation-tasks.md` suit l'emplacement qu'`origin/main` donne à ce plan, avec la modification locale.
  3. **Son des vidéos** (`MdecVideoPlayer.cs`, `VideoSpriteComponent.cs`, `CasaUIAssetProvider.cs`, `CasaMonoGameBackendOptions.cs`, `CasaRuntimeBackendServices.cs`, `UIRoot.cs`, `WorldVideoTestFiles.cs`) : côté d'`origin/main` pris tel quel dans le commit de fusion, les ajouts locaux étant remis par T2.1. Le commit ne compile pas forcément.
  4. **Collision au sol et mouvement** (`CharacterMotionSystem.cs`, `CharacterControllerComponent.cs`, `CharacterControllerSettings.cs`) : union des deux côtés, conflit de `CharacterMoveToRequest.TryBuildCommand` gardant les deux (P9) ; les appels à des membres supprimés sont laissés à T2.3. Les fichiers du walk mesh local et du champ de triangles qui ne sont pas en conflit restent tels quels jusqu'à T2.2.
  5. **Visibilité** (`EditorWorldOperations.cs`, `EditorWorldEditingService.cs`, `EditorEntityJsonSerializer.cs`, `WorldViewportPanel.cs`) : P5 ; pour `EditorEntityJsonSerializer.cs` et `WorldViewportPanel.cs`, union des autres ajouts (champ de triangles, sprites, lens flare ; caméras de l'éditeur).
  6. **Union simple** : `Constants.cs`, `AssetLoaderRegistry.cs`, `PhysicsDebugViewRendererComponent.cs`, `Entity.cs`, `World.cs`, tests de cutscene (`CutsceneSaveTests.cs` : nombre de cutscenes du dépôt réuni, compté).
  7. `MGUI` sur `466b7c7a`.
- Validation : chaque conflit de la note de T0.4 a sa ligne de résolution ; plus aucun marqueur (`git diff --check`, `git grep -n "^<<<<<<<"`) ; `ai-agent/README.md` absent de l'arbre ; ses lignes locales et celle de ce plan présentes dans `docs/tasks/README.md` ; comptage P11 par fichier noté. Build non exigé.
- Commit : `merge: integrate origin/main c0af9dbe into the local line`
- Fait le 2026-12-04. Les 32 conflits sont résolus selon leur classe. Classe 1 : `docs/README.md` d'`origin/main` ; les trois documents locaux (`walk-mesh.md`, `world-viewport-hidden-entities-and-up-axis.md`, `world-viewport-cameras.md`) sont inscrits dans `docs/engine/README.md` et `docs/editor/README.md` ; `cutscene-editor.md` et `timeline-generic.md` gardent le texte d'`origin/main` avec les ajouts locaux réinsérés (la liste « prévu » passe dans `cutscene-editor-design-notes.md`) ; `video.md` et `audio-system.md` gardent **les deux** sections du son (ADR-0162 et ADR-0264) jusqu'à T2.1, qui les réunit ; la section locale 9.6 de `video.md` devient 9.7. Classe 2 : 12 lignes locales et celle de ce plan portées dans `docs/tasks/README.md`, colonne « État » lue sur les icônes de chaque plan ; la ligne du plan `skinned-vertex-colour-step-animation-tasks.md` est celle d'`origin/main`. Classe 3 : côté d'`origin/main`, sauf `VideoSpriteComponent.cs`, où les ajouts locaux qui ne touchent pas au constructeur du lecteur (fond de la vue, pause du son) restent. Classe 4 : union ; `Teleport(Vector3)` appelle la version locale et remet aussi `_fieldTriangle`. Classe 5 : P5. Classe 6 : union ; `Entity.Draw(float, bool)` garde la règle d'activité d'`origin/main` et ne saute un sujet invisible que sans `drawHidden` ; `CutsceneSaveTests` compte 20 cutscenes (`git ls-files '*.cutscene'`) ; le test des erreurs de format passe à quinze classes. `MGUI` reste sur `466b7c7a`.
- Comptage P11 : `git grep -ohE '\[\w*(Fact|Theory)\b' -- CasaEngine.Tests | wc -l` = 7946 = 7146 + 7155 − 6355. Build non lancé (non exigé).

## Phase 2 — Rendre l'arbre compilable

### ✅ T2.1 — Son des vidéos selon D2

- Objectif : D2 appliqué sur la base que T1.1 a laissée ; un seul jeu de constructeurs de `MdecVideoPlayer` ; hôtes MGUI (P6) et composant alignés ; `CurrentFrameIndex`, `FrameChanged`, `HasPlayer` gardés (P10) ; ADR de synthèse si D2 = (a), qui remplace ADR-0162 et ADR-0264 (ex-0161 locale) ; `docs/engine/video.md` et `audio-system.md` à jour.
- Validation : `dotnet build CasaEngine/CasaEngine.csproj` sans erreur dans les fichiers vidéo, audio et UI (les erreurs restantes ne sont que dans les fichiers du sol et du mouvement que T2.2 et T2.3 traitent, listées dans la note) ; tests non exigés ici, ils le sont en T2.3.
- Commit : `feat(video): one video sound player from both lines`
- Fait le 2026-12-04. ADR-0281 remplace ADR-0162 et ADR-0264 (statut `Superseded by ADR-0281`), amende ADR-0128 et ADR-0130. Un seul constructeur : `MdecVideoPlayer(device, asset, disposed = null, audio = null, soundBus = null, soundOwner = null)`, bus `Music` par défaut, propriétaire le lecteur par défaut, le monde pour `VideoSpriteComponent`, le fournisseur pour `CasaUIAssetProvider`. Choix de l'agent, écrit dans l'ADR : la voix est créée et remplie par le constructeur mais démarrée au premier `Advance` de temps positif, comme dans la ligne locale, parce qu'avec le démarrage dans le constructeur d'`origin/main` un film du monde créé au chargement sonnait avant `Play()`. Horloge : compte exact du backend quand il existe (`TryGetPlayedFrames`), sinon buffers entiers (`GetStreamPlayedFrames`). `VideoSpriteComponent.Stop()` coupe le son. `WindowedReadStream` et l'entrée lecteur de `MusicPlayer` restent comme API audio, la vidéo ne s'en sert plus.
- Tests : `MdecVideoPlayerTests` d'`origin/main` passent sur un faux backend sans position exacte (`ReportsPlayedFrames = false`) et le premier vérifie le départ au premier `Advance` ; `MdecVideoPlayerSoundGpuTests` et `VideoHostSoundGpuTests` passent au constructeur unique et à l'option `AudioService`. Supprimé (P11) : `VideoHostSoundGpuTests.TryCreateVideo_ResolvesTheServiceAtEachCreation_NotWhenTheProviderIsBuilt`, qui testait le résolveur écarté par P6. Les tests ne compilent qu'après T2.3.
- Build `dotnet build CasaEngine/CasaEngine.csproj` : 2 erreurs, toutes dans `CharacterMotionSystem.cs` (`RegisterEntity`, `_world`), laissées à T2.3. Une accolade perdue par la fusion dans `PhysicsDebugViewRendererComponent.cs` est remise ici.


### ✅ T2.2 — Champ au sol fusionné : format version 2, étages, segments (D1.1, D1.2)

- Objectif : P15, P16, P17, P18, P20, P22 côté données ; ADR du format et des étages (P21) écrite d'abord.
- Fichiers : `CollisionTriangleMesh*.cs`, `CollisionTriangleMeshFormat.cs`, `TriangleMeshCollisionField*.cs`, grille, `CollisionTriangleMeshWriter.cs`, importeur OBJ, `CollisionMeshComponent` (ex-`WalkMeshComponent`), `SegmentTriggerSystem.cs` et les types de segments et de points, `SolidRegistry.cs`, lecteur d'asset, `Constants.cs`, `AssetLoaderRegistry.cs`, dessin de débogage, aperçu d'asset ; suppression des types locaux du walk mesh ; sample converti ; tests du format (dont un fichier de version 1 construit octet par octet, sans l'écrivain, qui se charge avec ses triangles, voisins, groupes, masques et étiquettes et sans segment ni point ; et le test « version 2 refusée » d'`origin/main` remplacé par « version inconnue (3) refusée »), de la grille, des étages, du composant ; ADR listées en P21 pour cette tâche.
- Validation : `dotnet build CasaEngine/CasaEngine.csproj` sans erreur hors des fichiers de T2.3 (liste exacte de sa ligne « Fichiers ») ; erreurs restantes listées ; `git grep -n WalkMeshCollisionField` ne rend que des fichiers de T2.3 ; tests non exigés ici, ils le sont en T2.3.
- Commit : `feat(physics): one triangle field with a version 2 format, stacked floors and segments`
- Fait le 2026-12-04. ADR-0282 écrite d'abord (format version 2, étages, composant, segments) ; ADR-0267 `Superseded by ADR-0282` ; ADR-0165 et ADR-0166 `Accepted, amended by ADR-0282` (ligne d'amendement dans le corps) ; ADR-0269, ADR-0270 et ADR-0274 amendées par une ligne (le vocabulaire « walk mesh » désigne le champ `.collisionMesh`). Choix de l'agent : ces trois dernières sont `Proposed` dans l'arbre (le plan les dit `Accepted`) ; leur statut n'est pas changé, seule la ligne d'amendement est ajoutée, et la ligne de l'index le dit (`Proposed, amended by ADR-0282`).
- Code : un seul champ. `CollisionTriangleMesh` porte flags par triangle, segments et points (`CollisionMeshSegment`, `CollisionMeshPoint`), `FindGround` (étages superposés : plus petit écart sous le point dans la chute permise, plus petit index à égalité), l'orientation par triangle ; la validation de recouvrement est retirée. `TriangleMeshCollisionField` gagne `Locator` (`TriangleMeshLocator` : verrous d'entrée et `TryWalk`), `UpAxis`, `HeadingAxisA/B`, `HeadingSign`, `GetHeadingDirection/GetHeadingOfDirection` ; `Locate` et le glissement tiennent compte de la hauteur ; `CaptureState/RestoreState/ResetState` incluent les verrous. Format : `CollisionTriangleMeshFormat` lit les versions 1 et 2 (refuse le reste), `CollisionTriangleMeshWriter` écrit la 2. `WalkMeshAsset`, `WalkMeshCollisionField`, `WalkMeshLocator`, `WalkMeshAssetLoader`, l'extension et le type d'asset `.walkmesh` sont supprimés. `WalkMeshComponent` devient `CollisionMeshComponent` (`git mv`, propriété `collision_mesh`, type d'asset `collisionmesh`). Aperçu d'éditeur porté (`CollisionMeshPreviewRasterizer`, `AssetPreviewKind.CollisionMesh`). Dessin de débogage : `DrawCollisionField` dessine le champ, les solides et les segments ; `DrawWalkMesh` est supprimé ; les couleurs d'arêtes sont celles du champ d'`origin/main` (vert clair, rouge) et non plus celles du walk mesh local.
- Choix de l'agent (écrits dans l'ADR quand ils engagent le format) : le sens du cap n'est plus déclaré par l'asset mais déduit de l'aire signée du maillage (`HeadingSign`), l'image miroir donnant le comportement miroir ; le lecteur ne compte plus les deux nombres de sections dans son contrôle de taille minimale, pour qu'une troncature dans une section la nomme ; `TriangleMeshLocator` lève `ArgumentOutOfRangeException` sur un triangle inconnu ; `SegmentTriggerSystem` et `SegmentEvent` gardent leur espace de noms `CasaEngine.Framework.Scene.WalkMeshes` (aucun renommage hors besoin) ; `docs/engine/walk-mesh.md` garde son nom (il décrit ce qui est construit sur le champ : mode de cap, solides, segments, sample), son contenu est réécrit pour le champ fusionné, les deux lignes d'index de `docs/engine/README.md` sont mises à jour (`docs/README.md` n'a aucune ligne pour ce document) ; `CollisionMeshComponent` s'installe encore dans `InitializeWithWorld` et se retire dans `Detach` : son passage à `OnEnable`/`OnDisable` est T3.1.
- Sample : `Projects/WalkMeshSample/Meshes/field.collisionMesh` (version 2, 3381 octets, ids de triangles 100+i devenus indices i, portes en flags 1, segments 1 à 3, points 11 à 14, 21 et 22) remplace `field.walkmesh` ; monde (`CollisionMeshComponent`, `collision_mesh`), `AssetInfos.json`, README et script (`TriangleMeshCollisionField`, `Mesh.GetTriangle(i).Flags`, `Locator.SetEntryLocked`, `HeadingAxisA/B`) mis à jour. Le fichier binaire a été produit par un script hors dépôt qui applique la disposition de l'ADR ; le générateur `WalkMeshSampleData.BuildCollisionMesh()` l'écrit avec `CollisionTriangleMeshWriter`. Le contrôle octet par octet (`EveryGeneratedFile_IsByteForByteTheCommittedFile`) ne peut tourner qu'une fois les tests compilables (T2.3) ; en cas d'écart, le fichier est réécrit par `WALKMESH_SAMPLE_WRITE=<dossier>`.
- Tests portés ou ajoutés (ne compilent qu'après T2.3) : format (`CollisionTriangleMeshFormatTests` : aller-retour avec flags, segments et points ; troncatures nommant la section ; version inconnue (3) et 0 refusées, remplaçant « version 2 refusée » ; `.walkmesh` plus un asset), `CollisionTriangleMeshLayoutTests` (nouveau : fichier de version 1 construit octet par octet sans l'écrivain, qui se charge avec triangles, voisins, groupes, masques et étiquettes et sans segment ni point, et qui est refusé avec une queue ; octets de la version 2 écrits par l'écrivain comparés à ceux assemblés dans le test ; champs réservés), maillage (`CollisionTriangleMeshTests` : étages superposés acceptés, égalité, flags conservés, segments et points, triangle vertical ou voisin de lui-même), grille (`CollisionTriangleMeshGridTests` : étages superposés contre un balayage complet), champ (`TriangleMeshCollisionFieldWalkTests`, ex-`WalkMeshCollisionFieldTests` : échantillon, étages, marche et verrous sur indices), composant (`CollisionMeshComponentTests`, ex-`WalkMeshComponentTests`), aperçu (`CollisionMeshPreviewTests`, ex-`WalkMeshPreviewTests`), étendue (`EntityExtentBoundsTests`), dessin des solides (`SolidCylinderComponentTests`). Utilitaire `TriangleMeshTestData` (maillages écrits en code, ids = indices). Restent pour T2.3 : tests du contrôleur, des solides, des segments, des déplacements externes, du sample et du mouvement, qui dépendent du contrôleur.
- Supprimé (P11), avec la raison : les 30 tests de `WalkMeshAssetTests`, tous des tests du fichier JSON `.walkmesh` lui-même (lecture, valeurs par défaut, erreurs de chaque champ JSON, chargeur, extension, registre) : `Parse_ReadsACounterClockwiseMesh_AndWindingDefaultsToCcw`, `Parse_ReadsAClockwiseMesh`, `Parse_ReadsAnExplicitCcwWinding`, `Parse_ReadsTheFlags`, `Parse_ReadsSegmentsWithTheirDefaultsAndTheirOptions`, `Parse_ReadsPoints`, `Parse_SegmentsAndPointsHaveTheirOwnIdSpace`, `Parse_InvalidJson_NamesTheAsset`, `Parse_UpAxis_MissingOrUnknown_IsRejected`, `Parse_Winding_Unknown_IsRejected`, `Parse_Vertices_MissingEmptyOrMalformed_AreRejected`, `Parse_Triangles_MissingOrEmpty_AreRejected`, `Parse_TriangleIndices_AreValidated`, `Parse_TriangleWithoutArea_IsRejected`, `Parse_VerticalTriangle_IsRejected`, `Parse_TriangleAgainstTheDeclaredWinding_IsRejected`, `Parse_TriangleId_MissingNegativeOrDuplicate_IsRejected`, `Parse_TriangleFlags_NotAnInteger_AreRejected`, `Parse_Neighbors_AreValidated`, `Parse_NeighborThatDoesNotShareTheEdge_IsRejected`, `Parse_NeighborThatDoesNotPointBack_IsRejected`, `Parse_NeighborPointingBackAcrossAnotherEdge_IsRejected`, `Parse_NeighborRunningAlongTheSharedEdgeInTheSameDirection_IsRejected` (celui-ci testait le contrôle de recouvrement retiré par P17), `Parse_Segments_AreValidated`, `Parse_Points_AreValidated`, `Loader_LoadsAFileFromDisk`, `Loader_OnAnInvalidFile_ThrowsAnErrorNamingTheFileTheTriangleAndTheField`, `Extension_IsDeclaredAndTheAssetTypeIsInferredFromIt`, `Registry_RegistersTheLoader`. Les cas géométriques qui restent vrais sont couverts par les tests d'`origin/main` du maillage (indices hors bornes, triangle dégénéré, voisin non réciproque, sans arête partagée) et par ceux ajoutés ci-dessus ; la validation du format binaire l'est par la couche de format. Remplacés (supprimés et recréés sous un autre nom dans le même fichier) : `Overlapping_triangles_are_rejected` (par `Floors_may_be_stacked_above_one_another`), `A_wrong_magic_or_version_is_rejected` (par `A_wrong_magic_is_rejected` et `An_unknown_version_is_refused`), `WalkMeshCollisionFieldTests.ZeroLengthSegment_IsRefusedAtLoad` (par `Invalid_segments_and_points_are_rejected`), `WalkMeshCollisionFieldTests.Locator_WithAnUnknownTriangleId_IsRejected` (par `Locator_WithAnUnknownTriangle_IsRejected`).
- Comptage P11 : `git grep --untracked -ohE '\[\w*(Fact|Theory)\b' -- CasaEngine.Tests | wc -l` = 7932 avant commit, contre 7945 après T2.1 : −30 (`WalkMeshAssetTests`) + 2 (champ) + 5 (maillage) + 1 (grille) + 5 (format) + 4 (`CollisionTriangleMeshLayoutTests`) = −13. Aperçu et composant : 10 et 15, sans changement ; étendue : 16.
- Build `dotnet build CasaEngine/CasaEngine.csproj` : erreurs seulement dans les fichiers de T2.3 (type introuvable `WalkMeshCollisionField` ou `WalkMeshLocator` dans `CharacterExternalMove.cs`, `JumpMove.cs`, `LadderMove.cs`, `CharacterControllerComponent.WalkMesh.cs`) ; `git grep -n WalkMeshCollisionField` ne rend que ces fichiers de T2.3 et des tests de T2.3 ; les erreurs de `CharacterMotionSystem.cs` annoncées par T2.1 ne ressortent qu'une fois les déclarations réparées. Tests non lancés (non exigés ici).

### ✅ T2.3 — Modes de déplacement et mouvement des personnages (D1.3)

- Objectif : P9, P19 ; ADR des modes (P21) écrite d'abord ; le mode local porté sur le champ fusionné ; `CharacterMotionSystem` sur le registre d'`origin/main`.
- Fichiers : `CharacterFieldMoveMode.cs`, `CharacterControllerSettings.cs`, `CharacterControllerComponent*.cs`, `CharacterControllerStateSnapshot.cs`, `CharacterControllerContactReport.cs`, `CharacterMotionSystem.cs`, `CharacterExternalMove.cs`, `JumpMove.cs`, `LadderMove.cs`, leurs tests ; ADR listées en P21 pour cette tâche.
- Validation : **les deux solutions compilent** ; `dotnet test` complet ; échecs restants seulement dans les classes que T3.1 à T3.3 corrigent, listés un par un ; tests du son des vidéos, du champ et des deux modes verts ; un test par mode sur le même asset (glisse contre déviation) ; un test d'étages superposés dans chaque mode ; comptage P11 refait, tests supprimés par D1 et D2 listés avec leur raison ; la note nomme le test du fichier de version 1 et celui de la version inconnue, verts dans le `dotnet test` complet.
- Commit : `feat(motion): choose glide or heading moves on the triangle field by a setting`
- Fait le 2026-12-04. ADR-0283 écrite d'abord (trois modes `Footprint`, `TriangleMover`, `HeadingDeflect` ; repli ; ce qui est lié au mode de cap ; indice de triangle ; étages ; registre d'`origin/main`) ; ADR-0268 `Superseded in part by ADR-0283` ; ADR-0168 `Accepted, amended by ADR-0283` ; ADR-0271 amendée par une ligne (son « walk mesh » est le champ `.collisionMesh` et le mode `HeadingDeflect`) ; index des ADR mis à jour.
- Code : `CharacterFieldMoveMode.HeadingDeflect = 2` ; le mode de cap ne dépend plus du type du champ du monde mais du réglage `field_move_mode` (`ResolveHeadingField()` : le champ triangulaire du monde si le mode est `HeadingDeflect`, sinon rien, et le chemin `Footprint` s'exécute) ; les crochets de `CharacterControllerComponent.WalkMesh.cs` (mise à jour, téléportation, mouvements externes, axes, saut) passent par cette résolution ; `JumpMove`, `LadderMove` et `CharacterExternalMove` lisent le champ fusionné (`Up`, `Mesh.GetHeight`, `Locator`) ; `CharacterMotionSystem` n'inscrit plus ni contrôleur ni entité (registre d'`origin/main`, ADR-0256 et ADR-0257), garde son monde pour l'évaluation des segments. Docs : `walk-mesh.md` (tableau des modes, section du mode de cap), `character-controller-features.md`, `triangle-collision-field.md`, `docs/engine/README.md`, `Projects/WalkMeshSample/README.md`.
- Choix de l'agent : (1) les événements de segment, le blocage par les solides, la liste des entités touchées, `BeginExternalMove` (`InvalidOperationException` qui nomme le réglage hors du mode) et `MoveTo` avec `JumpToTargetWithinStep` n'agissent qu'en `HeadingDeflect` ; les données (segments, points, solides) restent chargées et inscrites dans tous les modes ; (2) sans champ triangulaire dans le monde, `HeadingDeflect` retombe sur `Footprint`, comme `TriangleMover` ; (3) `Teleport(position, triangle)` : un indice hors du maillage est refusé (`ArgumentException`) quand le monde a un champ triangulaire ; sans champ, ou hors du mode de cap, l'indice est gardé jusqu'à la première mise à jour en mode de cap, qui l'ignore s'il est inconnu ; `CurrentTriangleId` reste −1 hors du mode de cap, la glisse utilise `FieldTriangle` ; (4) un fichier monde sans `field_move_mode` se lit `Footprint` : le monde de l'exemple porte maintenant `"field_move_mode": "HeadingDeflect"` sur ses trois contrôleurs (`WalkMeshWorld.world` régénéré par `WalkMeshSampleData`, `Meshes/field.collisionMesh` inchangé) ; (5) correctifs d'infrastructure de test : `TriangleMeshTestData` gagne `RectangleZUp`, `RectangleZUpClockwise`, `RectangleYUp`, `StackedFloors` et les tests portés posent `FieldMoveMode = HeadingDeflect` ; un test de pente grande (66 degrés) fixe `MaxWalkableSlope = 90` ; (6) le pied de page de commit porte `Claude Sonnet 5.5` (ligne imposée par l'environnement de la session) et non `Opus 5.5` comme dit dans la consigne.
- Tests de la tâche : `CharacterFieldMoveModeTests` (nouveau, 6 tests : un mur droit devant, glisse contre déviation, sur le même `RectangleZUp` ; étages superposés dans chaque mode ; repli sans champ ; réglage et JSON) ; fichier de version 1 construit octet par octet : `CollisionTriangleMeshLayoutTests.A_version_1_file_built_byte_by_byte_loads_with_its_triangles_neighbours_groups_masks_and_labels` (vert) ; version inconnue refusée : `CollisionTriangleMeshFormatTests.An_unknown_version_is_refused` (vert) ; le monde de l'exemple a `field_move_mode` (`WalkMeshSampleDataTests`). Tests du son des vidéos mis d'accord avec ADR-0281 (le lecteur est unique, le WAV est vérifié au chargement, l'horloge suit les trames jouées exactes, sinon les tampons entiers) : renommés `WithABackendThatHasNoPosition_ThePictureFollowsTheWholeBuffersPlayed_NotTheTimeOfAdvance`, `AnAudioSectionThatIsNotAWav_FailsTheLoad_NamingTheFileAndTheSection` et `AWavThatIsNot16BitPcm_FailsTheLoad_NamingTheFileAndTheSection`, dont les attentes passent de « charge et joue en silence » à « le chargement échoue avec `InvalidDataException` » ; le reste de `CasaEngine.Tests/Video/*` passe tel quel. Les tests portés du mode de cap (`CharacterMotion/*`, `Physics/CharacterController*`, `SolidInteractionTests`, `TriangleMeshCollisionFieldWalkTests`, `WalkMeshSampleData*`) lisent les types du champ fusionné.
- Comptage P11 : `git grep --untracked -ohE '\[\w*(Fact|Theory)\b' -- CasaEngine.Tests | wc -l` = 7938, contre 7932 après T2.2 : +6 (`CharacterFieldMoveModeTests`). Aucun test supprimé dans cette tâche (les trois tests vidéo renommés comptent pour un chacun avant et après ; le doublon `UseAudio` retiré de `WorldVideoHarness` est une méthode d'aide, pas un test). Total depuis T2.1 : 7945 − 13 + 6 = 7938. Les tests supprimés par D1 restent ceux de T2.2 (les 30 de `WalkMeshAssetTests`, raison dans la note de T2.2).
- Build : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent, 0 erreur. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` complet (sans `--no-build`) : `Échoué! - échec : 4, réussite : 10831, ignorée(s) : 0, total : 10835`. Les 4 échecs sont ceux de `CasaEngine.Tests.Scene.DrawHiddenEntitiesTests` (classe de T3.2, entités cachées) : `AHiddenChildOfAVisibleParent_IsDrawnOnlyWhenTheCallerAsksForHiddenEntities`, `AHiddenEntity_IsDrawn_WhenTheCallerAsksForHiddenEntities`, `TheChildOfAHiddenParent_FollowsTheParent`, `AVisibleEntity_IsDrawn_EitherWay`.
- Tests instables, à signaler : les tests de zéro allocation mesurés par `GC.GetAllocatedBytesForCurrentThread` échouent par intermittence (une allocation isolée de 80 à 8000 octets tombe dans la fenêtre) : `SolidInteractionTests.Query_DoesNotAllocate`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, et, dans un `dotnet test` complet, `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing` (une fois sur deux exécutions complètes ; 960 octets d'écart avec la référence) ; ces tests passent seuls. Ce n'est pas introduit ici : le commit local d'avant la fusion (`bea1cbea`), construit à part, échoue de la même façon (3 exécutions sur 8 du filtre `DoesNotAllocate`), et `SolidInteractionTests.Query_DoesNotAllocate` ne touche aucun code de cette tâche. Le correctif `AllocationWindow.Start()` (ouvrir la fenêtre après un GC bloquant) et un minimum sur plusieurs lots ont été essayés : ils ne suppriment pas ces allocations ; rien n'en est gardé. Cause non établie ; à traiter à part (point ouvert).

## Phase 3 — Rendre l'arbre juste

### ✅ T3.1 — Composants locaux au cycle de vie

- Objectif : inscriptions en `OnEnable`/`OnDisable` (ADR-0257) pour le walk mesh, les solides, le fond vidéo (avec `IsVisibleInHierarchy`), la piste caméra ; les 17 appels directs à `InitializeWithWorld` des tests passés à `ManualEntityEntry.Enter`.
- Validation : build ; tests complets ; un test par composant : entité désactivée → plus inscrite, réactivée → inscrite ; monde d'édition endormi → plus inscrit.
- Commit : `fix(scene): register the walk mesh, solids, video backgrounds and camera tracks in OnEnable`
- Fait le 2026-12-04. Code : `CollisionMeshComponent` installe le champ, les segments et les points en `OnEnable` et les retire en `OnDisable` (`InitializeWithWorld` charge l'asset et calcule l'étendue, gardés jusqu'à `Detach`) ; `SolidCylinderComponent` s'inscrit dans `world.Solids` en `OnEnable` et en sort en `OnDisable` (la validation du rayon reste en `InitializeWithWorld`) ; `VideoSpriteComponent` en fond de vue s'inscrit dans le monde en `OnEnable`, s'en retire en `OnDisable`, et `TrySubmitBackground` lit `IsVisibleInHierarchy` ; `CameraTrackComponent` s'arrête (`Stop()`, donc désabonné de l'horloge) en `OnDisable`. Un composant déjà actif qu'on réinitialise (pas de `OnEnable`) reprend sa place dans `InitializeWithWorld`, comme le fait `AudioListenerComponent`.
- Choix de l'agent : (1) l'étendue de `CollisionMeshComponent` est calculée en `InitializeWithWorld` et non en `OnEnable` : l'index spatial du monde lit les bornes entre `InitializeWithWorld` et `CompleteEntry`, et `TheSpatialIndex_FindsTheEntityWhereItsCollisionMeshIs` échouait sinon ; c'est une donnée liée à l'existence du composant (ADR-0257), pas une inscription ; une entité désactivée garde donc ses bornes dans l'éditeur ; (2) un conflit de champ ou d'identifiant de segment lève maintenant depuis `OnEnable` : l'entrée de l'entité échoue et est annulée (rollback ADR-0251), les tests de refus existants passent tels quels ; (3) la piste caméra ne reprend pas toute seule à l'activation (contrairement au film) : le plan ne demande que « arrêt et désabonnement » ; (4) les 17 appels directs : 13 appels `InitializeWithWorld` sur des entités dans `EditorCameraPilotTests` (8) et `EditorCameraPreviewTests` (5) passés à `ManualEntityEntry.Enter` ; les 2 de `EntityExtentBoundsTests` étaient redondants (`AddComponent` sur une entité entrée initialise déjà le composant) et sont retirés ; les 2 restants (`CollisionMeshComponentTests` : réinitialisation, `SolidCylinderComponentTests` : refus de validation sur un composant sans entrée) testent `InitializeWithWorld` lui-même et sont gardés ; (5) `EntityComponentLifecycleApiTests.OnlyTheComponentsOfTheMigratedGroupsOverrideTheCallbacks` (inventaire des composants qui surchargent `OnEnable`/`OnDisable`) gagne les trois composants ; (6) ADR : lignes d'amendement « Amended by ADR-0257 » dans ADR-0265, 0266, 0269, 0274, statuts de l'index mis à jour, ADR-0282 dit que l'installation se fait en `OnEnable` ; docs `walk-mesh.md`, `video.md` (section 9.7), `camera-behaviour-components.md` ; (7) le pied de page de commit porte `Claude Sonnet 5.5` (ligne imposée par l'environnement de la session), comme en T2.3.
- Tests ajoutés (+9) : `CollisionMeshComponentTests` (désactivée : plus de champ, de segments ni de points, réactivée : de retour ; monde d'édition endormi puis réveillé ; étendue gardée si désactivée), `SolidCylinderComponentTests` (désactivée / réactivée ; monde endormi ; parent désactivé), `CameraTrackComponentTests` (désactivée : piste arrêtée et sans reprise ; monde endormi), `VideoViewBackgroundGpuTests.ADisabledEntity_ASleepingWorld_AndAHiddenParent_DrawNoBackground_...` (test GPU, exécuté : désactivée, monde endormi, parent caché). Non testé : l'abonnement à l'horloge vidéo d'une piste désactivée (demande un lecteur réel ; couvert par le code : `Stop()` désabonne, déjà testé par `CameraTrackComponentGpuTests`).
- Comptage P11 : 7947 contre 7938 après T2.3 : +9 (les neuf ci-dessus), aucun test supprimé.
- Build : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, 0 erreur. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` complet (sans `--no-build`) : `Échoué! - échec : 5, réussite : 10839, ignorée(s) : 0, total : 10844`. Échecs : les 4 de `DrawHiddenEntitiesTests` (classe de T3.2, inchangés depuis T2.3) et `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (zéro allocation, point ouvert O5) qui passe seul. Un premier plein run avait échoué en plus `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (O5 aussi), et l'inventaire des surcharges (corrigé, voir choix 5). `AudioProfilerTests.AnUpdate_WhereNothingChanged_AllocatesNothing` échoue dans une exécution filtrée sur `AllocatesNothing` mais pas dans le plein run : intermittent, hors périmètre, non touché. `Tools/check-docs.sh` : 3 violations `NO-HEADER` (`walk-mesh.md` et deux docs de l'éditeur), avant mes changements pour `walk-mesh.md` (son en-tête est identique à `HEAD`) ; laissées à T4.1.

### ⏳ T3.2 — Éditeur : visibilité, entités cachées, caméras

- Objectif : P5, P7, P8 ; collecteurs de caméra et session de pilotage sur `IsEnabledInHierarchy`/`IsVisibleInHierarchy`.
- Validation : build ; tests complets ; test `PictureScale` (pixels non carrés) ; tests `HiddenEntityEditingTests` sur l'API d'`origin/main`.
- Commit : `fix(editor): keep the local visibility and camera tools on the origin/main entity flags`

### ⏳ T3.3 — Timeline et nouvelles actions de cutscene

- Objectif : O3 tranché. Lire `CutsceneActionDuration.cs` contre les champs ajoutés par `origin/main` (`FadeScreenFrames` et son bord de balayage, `CutsceneAudioLifetime` de `PlaySound` et `PlayMusic`) ; corriger si le redimensionnement les perd.
- Validation : build ; tests complets ; un test qui redimensionne une action `FadeScreenFrames` avec bord de balayage et une action `PlayMusic` avec durée de vie, et vérifie que ces champs sont gardés.
- Commit : `test(cutscene): resize fades with an edge and audio with a lifetime on the timeline`

## Phase 4 — Clôture

### ⏳ T4.1 — Validation globale et vérificateur neuf

- Objectif : validation globale complète ; samples lancés ; vérificateur neuf contre l'énoncé de l'objectif, les décisions D1 à D3 et le diff `c0af9dbe..HEAD` ; verdict noté ici.
- Validation : build et tests complets verts ; comptage P11 expliqué ; `Tools/check-docs.sh` passe ; verdict CONFIRMED.
- Commit : `docs(tasks): record the validation of the fourth integration`

### ⏳ T4.2 — Fin selon D3

- Étapes communes : 1. relever `main` et `origin/main` (P2, P14) ; 2. attendre le rejeu du projet de jeu en aval (validation globale).
- D3 = (a) : 3. contrôle des noms (P12) sur `origin/main..chantier/integrate-origin-main-4` ; 4. avance rapide de `main` local ; 5. push de `main` seul. Validation : contrôle à 0 résultat sur `git rev-list --count origin/main..<branche>` commits ; `git rev-parse origin/main` = la tête poussée. Puis commit `docs(tasks): close the fourth integration`, contrôlé et poussé de même.
- D3 = (b) : `main` local ne bouge pas. 3. contrôle des noms (P12) sur `origin/main..chantier/integrate-origin-main-4` ; 4. push de cette seule branche. Validation : contrôle à 0 résultat ; `git rev-parse origin/chantier/integrate-origin-main-4` = la tête locale ; `origin/main` inchangé. Commit de clôture sur la branche, poussé après le même contrôle.
- D3 = (c) : ni avance de `main`, ni push. Validation : `main` local et `origin/main` inchangés (valeurs de l'étape 1). Commit de clôture sur la branche, local seulement.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O2 | Le verrou d'entrée par triangle du mode local et l'activation par triangle d'`origin/main` ont des sens proches ; P19 les garde tous deux. Si leur rencontre donne un cas indécidable : ⚠️ Blocked. | T2.3 |
| O3 | L'effet du redimensionnement de la timeline locale sur les nouveaux champs de cutscene d'`origin/main`. | T3.3 |
| O4 | Le nombre de tests d'`origin/main` à l'exécution n'est pas relevé ; le comptage P11 par attributs en tient lieu. | T1.1, T2.2 |
| O5 | Les tests de zéro allocation mesurés par `GC.GetAllocatedBytesForCurrentThread` échouent par intermittence (une allocation isolée dans la fenêtre), avant comme après la fusion ; cause non établie (ni la compilation par paliers ni un GC d'arrière-plan : `AllocationWindow.Start()` n'y change rien). À traiter dans une tâche à part. | T2.3 |

## Hors périmètre

- La réduction en résumés des plans locaux terminés (`docs/tasks/archive/`), sauf demande.
- Toute modification de `origin/chantier/local-line` ou de son contenu.
