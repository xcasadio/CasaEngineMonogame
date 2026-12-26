# Plan agent IA — Son de cutscene placé sur un os

Ce plan est la demande de l'auteur du 2026-12-13 : « écris le plan moteur et lance le », sur la proposition de donner à l'action `PlaySound` un os optionnel de l'entité, et une option « suivre ». Les propositions P1 à P5 ci-dessous attendent l'accord de l'auteur ; aucun code n'est écrit avant.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Une action `PlaySound` de cutscene qui a une `entity` peut nommer un os du squelette de cette entité (`bone`) : le son part à la position de l'origine de cet os au départ de l'action, là où l'animation a mis le corps, au lieu de la racine de l'entité. Avec `follow` à vrai, la position de la voix suit ensuite cet os (ou la racine, sans os) tant que la voix joue. C'est ce que font les moteurs du marché : un événement d'animation qui joue un son à un point d'ancrage (*socket*) du squelette, attaché ou non.

Pourquoi : un modèle qui avance par le mouvement des os de son clip garde sa racine en place ; un son placé à la racine est alors entendu là où le modèle n'est plus.

## État vérifié du dépôt (2026-12-13, `main` = `37298d319`)

- `PlaySoundCutsceneActionData` a `SoundAssetId`, `Volume`, `BusName`, `Lifetime`, `EntityName` et `FormatErrors` (`CasaEngine/Framework/Cutscenes/PlaySoundCutsceneActionData.cs:7-32`). La doc de `EntityName` dit : position de la racine au départ, pas de suivi (ADR-0303).
- Au départ, la lecture résout l'entité et lit `AudioScenePose.GetWorldPosition(entity.RootComponent)` (`CutsceneActionCoroutineFactory.cs:1040-1059`, `TryGetSoundPosition`), puis appelle `AudioService.PlaySoundAt` (`:1019-1034`) ; une entité absente fait échouer la lecture (`FailPlay`, `:105-109`).
- `PlayClip` trouve le maillage d'une entité ainsi : `entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>()` (`:1259`).
- `SkinnedMeshComponent.CurrentModelPose` donne la pose du modèle (`SkinnedMeshComponent.cs:171`) ; un jeu lit déjà l'origine d'un os par `pose.Skeleton.TryGetJointIndex(nom, out joint)` puis `pose.GetTransform(joint).Translation` transformé par `mesh.WorldMatrixWithScale`.
- `AudioService.SetVoicePosition(voice, position)` déplace une voix lancée par `PlaySoundAt` (`AudioService.cs:1148`) ; `IsAlive(voice)` dit si elle existe encore (`:1056`).
- Le directeur lance des coroutines détachées sur son propre gestionnaire (`Coroutines.StartCoroutine(..., this, nom)`, `CutsceneDirector.cs:531`, la surveillance des entrées), arrêtées avant chaque `Ended` (`:534-541`) ; un directeur à horloge manuelle les avance à chaque `Step` (ADR-0304).
- JSON : `CutsceneAssetJsonSerializer.cs:139-145` écrit `entity` de `PlaySound` ; `LoadPlaySound` le lit. Validateur : `CutsceneValidator.cs:79-91`. Éditeur : lignes de propriétés `CutsceneActionPropertyEditor.cs:124-130`, résumé (`CutsceneActionSummary`), document en lecture seule (`CutsceneReadOnlyDocumentBuilder`).
- Docs : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md:61` (table des actions) et sa section « Entity gestures » ; `docs/editor/cutscene-editor.md:115, 161-163`.
- Tests existants : `CasaEngine.Tests/Cutscenes/PlaySoundAtEntityCutsceneActionTests.cs` (voix au départ à la racine, sur un backend factice).
- ADR-0303 P6 (`Accepted`, `docs/decisions/0303-cutscenes-drive-entity-gestures.md:45`) dit : « The sound does not follow the entity », et la doc moteur renvoie un son qui suit à `SoundEmitterComponent` (`docs/engine/cutscene_commandes_sequentielles_async_coroutine.md:247`). `SoundEmitterComponent` est un composant de scène : sa voix suit sa propre transformation (son en-tête), donc une entité, pas un os ; il est posé dans le monde d'avance, pas lancé par une action. Une décision ne se réécrit pas : un changement est un nouvel ADR qui remplace l'ancien en partie (`docs/decisions/README.md:11`, exemple `:30`).
- La fabrique jette aujourd'hui la poignée de voix que rend `AudioService.PlaySoundAt` (`CutsceneActionCoroutineFactory.cs:1019-1034`) ; le suivi en aura besoin. Le `PlayClip` détaché s'arrête déjà de lui-même par `IsPlayAborted(playToken) || !IsPlayingToken(playToken)` (`:848`), et `StopOwnedWork` arrête toutes les coroutines du directeur (`CutsceneDirector.cs:544-549`).
- Dernier ADR : 0314. Arbre de travail propre ; d'autres branches peuvent prendre un numéro : à revérifier à la fusion. Renuméroté 0315 → 0316 le 2026-12-13 à la demande du coordinateur (0315 est pris par une autre branche du moteur) ; les messages des commits d'avant ce renumérotage disent encore ADR-0315. Renuméroté de nouveau 0316 → 0317 le 2026-12-13, quand origin/main, qui avait publié l'adoption de l'inspecteur sous ADR-0315, a été intégré (le BlendLayering passe de 0315 à 0316).

## Propositions à faire approuver

| Réf | Proposition | Recommandation |
|---|---|---|
| P1 | Deux clés optionnelles de `PlaySound` : `bone` (texte, le nom d'un os du squelette) et `follow` (booléen, `false` par défaut). Absentes, rien ne change (sérialisation additive). Toutes deux exigent `entity`. | (a) oui |
| P2 | L'os se cherche dans le maillage que trouve `PlayClip` (racine, sinon premier `SkinnedMeshComponent`). Un os absent, ou une entité sans maillage, fait échouer la lecture avec un message qui nomme l'entité et l'os, comme une entité absente. | (a) échec, comme `entity` ; (b) repli silencieux sur la racine |
| P3 | La position est l'origine de l'os dans la pose courante du maillage, au moment où l'action démarre (après les clips de la même image déjà posés). | (a) oui |
| P4 | `follow` : une coroutine détachée du directeur relit la position (l'os, ou la racine sans os) à chaque mise à jour du directeur et la pousse par `SetVoicePosition` ; elle s'arrête quand la voix n'existe plus, quand l'entité quitte le monde, ou quand la lecture se termine (comme la surveillance des entrées : rien ne survit à sa lecture ; la voix, elle, continue à sa dernière position). | (a) arrêt à la fin de la lecture ; (b) suivre jusqu'à la fin de la voix, même après la lecture |
| P5 | Éditeur : `bone` en champ texte, `follow` en case à cocher, après `entity` ; résumé `PlaySound ... at entity:bone`, suivi de `(follow)` ; document en lecture seule avec les deux champs. | (a) oui |

## Décisions verrouillées

P1 à P5, option (a) chacune, approuvées par l'auteur le 2026-12-13 : « Oui, (a) partout ». Elles valent D1 à D5 de ce plan.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-sound-bone`**, créée depuis `main` (`37298d319`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine (et passe par la session qui coordonne les fusions).
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** avant ✅ (`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` pour l'éditeur) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (filtrés sur les suites touchées, puis la suite complète en fin de chantier).
- **Ne jamais laisser une tâche en 🚧.** `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs et ADR en anglais. Aucun nom de jeu dans le code, les docs, l'ADR ou les messages.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (la coroutine de suivi tourne à chaque image : aucune allocation par image) ; sérialisation additive.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : suite complète verte.
- `python -I Tools/check_docs.py --strict` : 0 violation.
- Démo : un son placé sur un os d'un modèle animé, entendu du côté de l'os et non de la racine (T3.1).

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0317 et index

- Objectif : l'ADR `Proposed` « A cutscene sound may be placed on a bone of its entity, and may follow it », avec P1 à P5 tels qu'approuvés. Il remplace en partie l'ADR-0303 P6 : « the sound does not follow the entity » ne vaut plus que sans `follow`. Alternatives rejetées, avec leur raison : le repli silencieux sur la racine (P2) ; un `SoundEmitterComponent` (sa voix suit une transformation de scène, donc une entité et pas un os, et il est posé dans le monde avant la lecture, alors qu'un son de séquence est un tir unique lancé par une action).
- Fichiers : `docs/decisions/0317-a-cutscene-sound-may-be-placed-on-a-bone-and-follow-it.md`, `docs/decisions/0303-cutscenes-drive-entity-gestures.md` (seule sa ligne `Status` change, au même texte que l'index ; le texte de la décision reste tel quel, `README.md:11`), `docs/decisions/README.md` (la ligne de 0316, et celle de 0303, dont l'état devient « Accepted (P6 no-follow superseded in part by ADR-0317) », sur le modèle de `README.md:30`), ce plan, `docs/tasks/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` sur les fichiers touchés ; la ligne `Status` de l'ADR-0303 (`0303-cutscenes-drive-entity-gestures.md:3`) et sa ligne dans l'index portent le même texte de remplacement partiel, et aucune autre ligne de l'ADR-0303 ne change ; l'ADR-0317 cite l'ADR-0303 P6 et écarte `SoundEmitterComponent` avec sa raison.
- Commit : `docs(cutscene): decide the bone and follow of a cutscene sound (ADR-0317)`
- Fait (2026-12-13) : ADR-0317 `Proposed`, ligne `Status` de l'ADR-0303 et sa ligne d'index au même texte de remplacement partiel ; `bash Tools/check-docs.sh --strict --only` sur les cinq fichiers touchés : code de sortie 0.

## Phase 1 — Runtime

### ✅ T1.1 — Données, JSON et validation

- Objectif : `Bone` (string, null par défaut) et `Follow` (bool) sur `PlaySoundCutsceneActionData` ; lecture et écriture de `bone` et `follow` ; erreurs de format (texte attendu, booléen attendu) ; le validateur refuse `bone` ou `follow` sans `entity`.
- Fichiers : `PlaySoundCutsceneActionData.cs`, `Serialization/CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, tests de sérialisation et de validation.
- Validation : aller-retour JSON avec et sans les clés (un fichier sans elles est réécrit à l'identique) ; tests du validateur.
- Commit : `feat(cutscene): add an optional bone and follow to a cutscene sound`
- Fait (2026-12-13) : tests `CutsceneAudioActionsTests` (aller-retour, clés absentes réécrites à l'identique, valeurs mal formées refusées par leur nom, `bone` et `follow` sans `entity` refusés) ; `dotnet test --filter Cutscene` : 2133 réussis, 0 échec. Les sous-modules `MGUI` et `NvgSharp` de ce worktree ont été initialisés depuis les clones locaux, aux commits épinglés.

### ✅ T1.2 — Le son part à l'os

- Objectif : avec `bone`, la position de départ est l'origine de l'os (P2, P3) ; sans `bone`, rien ne change.
- Fichiers : `CutsceneActionCoroutineFactory.cs` (`TryGetSoundPosition`), `PlaySoundAtEntityCutsceneActionTests.cs`.
- Validation : tests : un os déplacé par la pose donne la position de l'os, pas celle de la racine ; un os absent fait échouer la lecture avec le message attendu ; une entité sans maillage aussi, et un maillage sans pose (`CurrentModelPose` nul). Le test fixe aussi quelle pose est lue quand un `PlayClip` part dans la même image (directeur à horloge manuelle et directeur du monde), et P3 est écrit comme le test le montre.
- Commit : `feat(cutscene): play a cutscene sound at a bone of its entity`
- Fait (2026-12-13) : `TryGetSoundSource` et `TryGetSoundSourcePosition` (origine du joint dans `CurrentModelPose`, placée par `WorldMatrixWithScale` comme le rendu skinné). Sept tests dans `PlaySoundAtEntityCutsceneActionTests` : départ à l'os et pas à la racine ; os lu dans la pose du départ, sans suivi ; après un `PlayClip` attendu dans la même lecture, l'os est lu dans la pose atteinte par le clip ; os absent, entité sans maillage, maillage sans pose : échec avec le message attendu. Directeur du monde seulement : un directeur à horloge manuelle passe par le même code, et lit la pose que son `ClipDrive` a posée à ce pas ; T1.3 le teste avec le suivi. `dotnet test --filter Cutscene|Audio` : 4027 réussis, 0 échec.

### ✅ T1.3 — Le son suit

- Objectif : `follow` (P4). La fabrique garde la poignée de voix que rend `AudioService.PlaySoundAt` (aujourd'hui jetée, `:1019-1034`) ; une voix refusée (`AudioVoiceHandle.None`) ne lance pas de suivi. La coroutine de suivi n'alloue rien par image et, pour P4 (a), s'arrête comme le `PlayClip` détaché (`IsPlayAborted(playToken) || !IsPlayingToken(playToken)`, `:848`).
- Fichiers : `CutsceneActionCoroutineFactory.cs` ; tests. `CutsceneDirector.cs` n'est touché que si les tests montrent qu'il le faut (alors O2 d'abord).
- Validation : tests : la voix suit l'os pas à pas (directeur à horloge manuelle) ; le suivi s'arrête quand la voix finit, quand l'entité est retirée, et à la fin de la lecture (P4 a) ; sans `follow`, la voix ne bouge plus après le départ.
- Commit : `feat(cutscene): let a cutscene sound follow its entity or bone`
- Fait (2026-12-13) : `PlaySoundAt` rend la voix ; `FollowSoundSource`, coroutine détachée nommée `Cutscene.PlaySound.Follow`, lancée seulement si la voix a démarré. `CutsceneDirector.cs` n'est pas touché (O2 sans objet). Cinq tests : directeur à horloge manuelle, la voix suit l'os pas à pas (gain qui baisse, pan qui monte) ; sans os, elle suit la racine ; le suivi s'arrête à l'arrêt de la lecture, au retrait de l'entité et à la fin de la voix, la voix gardant sa dernière position. `dotnet test --filter Cutscene|Audio` : 4032 réussis, 0 échec.

## Phase 2 — Éditeur et docs

### ✅ T2.1 — Éditeur des cutscenes

- Objectif : P5 : lignes de propriétés, résumé, document en lecture seule, fidélité de chargement (une valeur de mauvais type est une perte au chargement).
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, leurs tests.
- Validation : tests de l'éditeur ; build de l'éditeur.
- Commit : `feat(editor): edit the bone and follow of a cutscene sound`
- Fait (2026-12-13) : lignes `bone` (texte) et `follow` (case) après `entity` ; résumé `... at entity:bone  (follow)` ; document en lecture seule avec `bone` et `follow` quand ils sont donnés ; fidélité de chargement : `bone` et `follow` mal formés sont des pertes au chargement, un aller-retour garde les deux clés. `dotnet test --filter Cutscene` : 2152 réussis, 0 échec ; build de `CasaEngine.Editor` : 0 avertissement, 0 erreur.

### ✅ T2.2 — Docs

- Objectif : la table des actions (`:61`) et la section « Entity gestures » de `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, dont le paragraphe « The sound does not follow the entity (P6) » (`:247`), réécrit pour dire ce qui vaut sans et avec `follow` ; et `docs/editor/cutscene-editor.md`.
- Validation : `bash Tools/check-docs.sh --strict` ; dans ce fichier, plus aucune phrase « does not follow the entity » sans la mention de `follow`.
- Commit : `docs(cutscene): document the bone and follow of a cutscene sound`
- Fait (2026-12-13) : table des actions, liste du validateur, ligne `PlaySound` et paragraphe P6 réécrit (sans et avec `follow`, toutes les conditions d'arrêt) ; doc de l'éditeur (lignes, champ texte `bone`, résumé, document en lecture seule). Le statut de cette tâche n'a pas été mis à jour dans son commit ; il l'est ici, avec la vérification.

## Phase 3 — Démo et recette

### ✅ T3.1 — Démo

- Objectif : dans une démo de cutscene qui a un modèle animé (à choisir parmi celles qui en ont un, `CutsceneGesturesDemo` d'abord), un son sur un os qui s'écarte de la racine, avec un écouteur ; un second avec `follow`.
- Validation : build des démos ; lancement ; ce qu'on doit entendre est écrit dans la note de la tâche. Recette de l'auteur : 🧪 jusqu'à son accord.
- Commit : `feat(demos): play a cutscene sound on a bone`
- Fait (2026-12-13), recette de l'auteur OK le 2026-12-13 (« Recette OK ») : `CutsceneGesturesDemo` joue le son d'impact sur `mixamorig:Head` de la cible, avec `follow`, un seul son au lieu des deux prévus (l'os et le suivi sur la même action). Son nouvel asset `cutscene_hit_spatial` est spatial (atténuation de 2 m à 50 m) ; un écouteur est posé sous la caméra. L'ancien son, `menu_click`, n'était pas spatial : la position ne s'entendait pas. Ce qu'on doit entendre est écrit dans `docs/engine/demos-check-notes.md` : le clic de la paire avant plus fort que celui de la paire arrière, un peu à droite de l'image. Recette de l'auteur faite le 2026-12-13 : « Recette OK ».

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Résolu : le modèle de `CutsceneGesturesDemo` a `mixamorig:Head`, à environ 1,7 m au-dessus de la racine ; l'écart s'entend surtout par la distance entre les deux paires, peu par le côté. | T3.1 |
| O2 | Sans objet : `CutsceneDirector.cs` n'est pas touché. | T1.3 |

## Vérification indépendante (2026-12-13)

- Branche rebasée sur le `main` local du moteur `655601887` (fusion de l'ADR-0316 d'un autre chantier), à la demande du coordinateur ; conflit d'index résolu en gardant les deux lignes.
- Trois vérificateurs en parallèle : exécution (CONFIRMED, une remarque P3), format et éditeur (CONFIRMED, deux remarques), cohérence d'ensemble (REFUTED : une P2, deux P3, deux P4).
- Corrigé : P2, le son spatial de la démo n'était pas copié avec les démos (`Content.mgcb`), le clic ne jouait plus ; P3, un suivi gardait l'index d'un joint d'un ancien squelette après un changement de modèle (il s'arrête désormais, test ajouté) ; P3, les icônes de ce plan et la note de recette des démos ; P4, les conditions d'arrêt de la doc et de l'ADR-0317 (source illisible).
- Reporté, convention existante du format : un `"follow": false` écrit à la main est signalé comme perte au chargement par l'éditeur, comme `"lifetime": "World"` ; un `bone` fait d'espaces est refusé au rechargement, comme `entity`. Écart assumé : la démo joue un seul son (os et suivi), pas deux.
- Commits hors tâche : `fix(demos)` (clés du `.sound` que l'éditeur réécrit), `fix(cutscene)` (changement de squelette), `fix(demos)` (déploiement du son), et ce commit de plan.

## Hors périmètre

- Un os pour les autres actions (sprites, caméra, effets).
- Un décalage depuis l'os (point d'ancrage décalé) : seulement l'origine de l'os.
- Le choix de l'os dans une liste dans l'éditeur (champ texte seulement).
- Ce que le jeu met dans ses fichiers : le convertisseur d'un projet écrira `bone` dans ses propres cutscenes après la fusion.
Relecture (2026-12-13) : une première relecture indépendante a rendu REVISE (P2 : `follow` revient sur l'ADR-0303 P6 sans le remplacer en partie ni écarter `SoundEmitterComponent`), corrigé ; la relecture de clôture a rendu REVISE (P2 : la ligne `Status` du fichier de l'ADR-0303 manquait à T0.1), corrigé comme elle le proposait. Cette dernière correction n'est pas relue : la règle de revue arrête là.
