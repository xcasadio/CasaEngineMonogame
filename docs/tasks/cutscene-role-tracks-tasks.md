# Plan agent IA — Pistes par rôle dans la timeline des cutscenes

Plan d'exécution du chantier « pistes par rôle » : la timeline d'une cutscene montre une ligne par rôle, les clips à leur durée et les événements par leur nom, et se modifie à la souris comme celle d'un moteur moderne.
Les décisions D1 → D6 ci-dessous ont été arbitrées avec l'auteur le 2026-12-11 et le 2026-12-12 : **ce plan les applique, il ne les rediscute pas**. Les choix P1 → P9 ont été tranchés par l'auteur le 2026-12-13 (réponses recommandées, (a) partout ; « Oui soit autonome », relayé par la session parente), et le plan approuvé le même jour.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- La timeline d'une cutscene qui déclare des rôles (ADR-0302) a **une ligne par rôle**, avant les lignes d'entités nommées.
- Une barre de `PlayClip` a la **durée de son clip**, y compris quand elle vise un rôle lié par le monde de démonstration de l'aperçu (ADR-0313), et elle est **nommée par son clip**.
- Une action `Event` est un **marqueur nommé** par son événement.
- Une barre **glissée vers une autre ligne** change l'entité ou le rôle que vise l'action, dans le même geste que son placement en temps (aujourd'hui, le glisser ne change que le temps).
- **Redimensionner une barre de `PlayClip` change sa vitesse.**
- **La sélection multiple** permet de déplacer ou de supprimer un groupe d'actions.
- `Add here` sur une ligne de rôle ou d'entité crée l'action déjà dirigée vers ce rôle ou cette entité.
- L'arbre d'actions reste le modèle sauvegardé : la timeline en est la projection, et le `.cutscene` ne change pas de format.

## État vérifié du dépôt (2026-12-13)

Base : `main` du moteur au 2026-12-13, `e53cec11e` (égal à `origin/main`). Références `fichier:ligne` sur ce commit. Abréviations : « Projection » pour `CasaEngine.EditorServices/Cutscenes/CutsceneTimelineProjection.cs`, « Layout » pour `CutsceneTimelineLayout.cs` du même dossier, « Panel » pour `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs`, « Inspector » pour `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`.

- **Lignes.** Une ligne d'entité a pour clé le texte brut du champ `entity` de l'action (`Builder.Add`, Projection:804-833). Les lignes sont construites dans cet ordre par `BuildRows` (Projection:864-898) : Loops, Flow, une ligne par clé d'entité dans l'ordre d'apparition (« (no entity) » pour une clé vide), Screen, Audio, World and input, Other. `CutsceneTimelineRow` n'a que `Kind`, `Label`, `EntityName` et `SubRowCount` (Layout:55-73).
- **Rôles.** Un rôle visé est le texte `$nom` dans `entity` (`CutsceneRoles.ReferencePrefix`, `CasaEngine/Framework/Cutscenes/CutsceneRoles.cs:10`), déclaré dans `CutsceneAsset.Roles` (`CutsceneAsset.cs:24`). `CutsceneTimelineProjection.Build` ne reçoit ni l'asset ni ses rôles : une action sur `$self` tombe sur une ligne d'entité nommée « $self », comme un nom d'entité. Un rôle déclaré que rien n'utilise n'a pas de ligne.
- **Durée d'un `PlayClip`** (`PlacePlayClip`, Projection:753-791). La barre vaut la longueur du clip divisée par `speed`, moins `start_seconds` pour un clip qui ne boucle pas, quand `CutsceneClipDurations.Find` trouve le clip sur l'entité de ce nom dans le monde d'aperçu (`CasaEngine.EditorServices/Cutscenes/CutsceneClipDurations.cs:24-49`). Pour un `$rôle`, la recherche est sautée (Projection:770) et la barre prend la durée mesurée par une lecture, ou 1 s estimée avant.
- **Liaison de l'aperçu.** `CutscenePreviewSession` résout la liaison du monde de démonstration au lancement d'une lecture (`CasaEngine.Editor/Runtime/CutscenePreviewSession.cs:561-573`) et ne la garde pas pour la timeline. La recherche des longueurs de clip est `_clipDurations` (`:73`, exposée par `ClipDurations` à `:205`).
- **Libellés.** Ils viennent de `CutsceneActionSummary.Describe` (`CasaEngine.EditorServices/Cutscenes/CutsceneActionSummary.cs`) : « PlayClip  {entity}: {clip} » (`:48`), « Event  {Name} » (`:47`). `Event` est un marqueur (losange) sur la ligne Flow (Projection:231-233), son libellé à droite (`CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineItemRenderer.cs:280`, `:326`).
- **Glisser.** Le contrôle générique ne lit que l'abscisse pendant un glisser (`CasaEngine.Editor/Controls/Timeline/TimelineViewport.cs:421-472`) et, au relâcher, lève `ItemTimeEditCommitted` avec le nouveau temps (`TimelineControl.cs:698-725`). Le Panel appelle `PlaceActionAt` (Panel:473-484 ; Inspector:686-699), qui écrit `seconds` d'un `At` (`CutscenePlacement`). Aucune règle ne refuse un changement de ligne : il n'existe pas. `ITimelineAdapter.MoveItem(itemId, targetTrackId, newStartTime)` existe mais la timeline des cutscenes n'a pas d'adaptateur (`TimelineControl.cs:717-724`). Le contrôle générique sert aussi l'éditeur Animation2D.
- **Redimensionner.** Bord droit seulement, pour les actions à durée déclarée (`CutsceneActionDuration.HasDeclaredDuration`, Panel:1037-1051), par `ResizeActionTo` (Inspector:719-738) et `CutsceneActionDuration.TryCreateResize` (`CutsceneActionDuration.cs:148-159`). `PlayClip` n'a pas de durée déclarée et son redimensionnement est refusé (`:21-22`, `:132`). `speed` est un nombre strictement positif (`CutsceneActionPropertyEditor.cs:237`).
- **Sélection.** Un seul élément : `TimelineViewState.SelectedItemId` (`CasaEngine.Editor/Controls/Timeline/TimelineViewState.cs:11`), une seule `SelectedAction` dans le document (Inspector:120, `SetSelection` à `:166`). Supprimer, glisser, redimensionner et Alt+flèche agissent sur cette seule action (Panel:499-519, 592-618). ADR-0141 et ADR-0280 ont différé la sélection multiple.
- **`Add here`.** Menu du vide des pistes (Panel:640-673, `CutsceneActionMenu.CreateAddHere`, `CasaEngine.Editor/Controls/Cutscenes/CutsceneActionMenu.cs:127-167`). Le catalogue offre déjà `Event`, `FaceEntity`, `MoveRelative`, `RestoreTransform` et `PlayClip` (`CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs:35-44`). La ligne sous le curseur n'est pas lue : l'action créée n'a pas d'entité (`AddActionAt`, Inspector:792-838).
- **Écriture d'un champ.** Le champ `entity` existe dans l'éditeur de propriétés de chaque action dirigée (par exemple `PlayClip`, `CutsceneActionPropertyEditor.cs:232` ; `FaceEntity` a aussi `toward`, `:245`), avec la sémantique `Entity`. Les changements passent par `SetCutsceneActionPropertyCommand` dans un `EditorCompositeCommand`, une entrée d'historique par geste (Inspector:895-899).
- **Structure et temps** (ADR-0310). Une mesure ne réécrit que les temps quand la structure (lignes, libellés, éléments) est la même (Panel:819-940) ; un changement de ligne ou de libellé reconstruit.
- **Tests existants** : `CutsceneTimelineProjectionTests`, `CutsceneTimelineSnapTests`, `CutsceneTimelinePanelTests`, `CutsceneTimelineLabelRoomTests`, `CutsceneTimelineItemHeightTests`, `CutsceneActionDurationTests`, `CutsceneClipDurationsTests` (sous `CasaEngine.Tests`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'arbre d'actions reste le modèle sauvegardé ; la timeline en est la projection, avec des lignes par rôle (ADR-0135, ADR-0141). Rien à migrer. |
| D2 | La timeline a une ligne par rôle, au lieu d'une ligne par nom d'entité pour les actions qui visent un rôle. |
| D3 | La barre d'un `PlayClip` a la durée du clip et porte son nom ; les `Event` sont des marqueurs nommés. |
| D4 | Une barre glissée vers une autre ligne change le rôle visé. Cela remplace, pour le changement de ligne, la phrase d'ADR-0141 P16 et la mention d'ADR-0280 P21. |
| D5 | Redimensionner un `PlayClip` change sa vitesse (il ne coupe pas le clip). |
| D6 | Le menu `Add here` s'enrichit des nouvelles actions, et la sélection multiple permet de déplacer un groupe. |

## Équivalent moderne

- Une ligne par objet lié et des clips à leur durée, nommés par leur animation : c'est la forme de la Timeline d'Unity (une piste par objet lié) et du Sequencer d'Unreal (une piste par liaison). Le moteur garde son arbre d'actions comme modèle (D1) ; la timeline en est une vue qui se modifie.
- Glisser un clip d'une piste à une autre change l'objet qu'il anime, comme dans ces deux éditeurs.
- Redimensionner un clip pour changer sa vitesse : choix de l'auteur (D5).
- Écart assumé : il n'y a pas de piste par type de propriété ni de courbes (prévues avec R4, ADR-0141 « curves and keyframes per property », différées).

## Choix tranchés

Réponse retenue par l'auteur le 2026-12-13 : (a), la première de chaque ligne, en gras.

| Réf | Question | Réponses possibles |
|---|---|---|
| P1 | Quelles lignes de rôle, et où ? | **(a) Une ligne par rôle déclaré, dans l'ordre de déclaration, avant les lignes d'entités nommées, libellée par le nom du rôle (« self »), affichée même quand aucune action ne la vise. Une action qui vise un rôle non déclaré (`$x`) garde sa ligne propre, libellée « $x (undeclared) ».** (b) Une ligne seulement pour les rôles utilisés. |
| P2 | La ligne d'un rôle montre-t-elle l'entité liée ? | **(a) Oui, quand le monde d'aperçu lie la cutscene : « self → Hero » ; sinon « self ».** (b) Le nom du rôle seulement. |
| P3 | La durée d'un `PlayClip` qui vise un rôle ? | **(a) L'aperçu résout la liaison du monde de démonstration dès que le monde est chargé (et non plus seulement au lancement d'une lecture) ; la recherche des longueurs de clip lit l'entité liée au rôle. Sans liaison, la barre garde la durée mesurée ou estimée d'aujourd'hui.** (b) La durée mesurée seulement. |
| P4 | Le libellé d'une barre de `PlayClip` ? | **(a) Le nom du clip seul (« Walk ») ; l'infobulle garde le résumé complet. Sur toutes les lignes : la ligne nomme déjà l'entité ou le rôle.** (b) Le résumé actuel, « PlayClip  self: Walk ». |
| P5 | Le libellé d'un marqueur `Event` ? | **(a) Le nom de l'événement seul (« impact »), sur la ligne Flow comme aujourd'hui ; l'infobulle donne le nom et la charge.** (b) Une ligne « Events » à part. |
| P6 | Quel glisser change la ligne ? | **(a) Une action qui a un champ `entity` (sémantique `Entity`), relâchée sur une ligne de rôle ou d'entité nommée : `entity` devient `$rôle` ou le nom de l'entité, et le temps est placé par le même relâcher, en une seule annulation. Le reste ne change pas (`toward` compris). Refusé, avec un message dans les diagnostics, vers une ligne de type (Flow, Screen, Audio…) et pour une action sans champ `entity`. Le changement de ligne est une option du contrôle générique, activée par la timeline des cutscenes seulement : l'éditeur Animation2D ne change pas. Pendant le glisser, la ligne visée est surlignée.** (b) Changer de rôle par un menu contextuel, sans glisser vertical. |
| P7 | Le redimensionnement d'un `PlayClip` ? | **(a) Le bord droit est offert sur la barre de tout `PlayClip` qui ne boucle pas, que sa longueur soit déjà connue ou non (le drapeau ne dépend donc pas des temps, ADR-0310). Au relâcher, la durée est alignée sur l'image, puis `speed` = (longueur du clip − `start_seconds`) / durée. Refusé au relâcher, avec un message, quand la longueur du clip est inconnue (sans aperçu ou sans liaison). Un clip qui boucle n'a pas de bord droit.** (b) Aussi pour un clip qui boucle, la durée d'un tour donnant la vitesse. |
| P8 | La sélection multiple ? | **(a) Ctrl+clic ajoute ou retire un élément ; l'Inspector montre le dernier cliqué ; la sélection survit à une reconstruction de la timeline tant que ses actions existent. Glisser un élément sélectionné déplace en temps tous les éléments sélectionnés, du même écart, en une seule annulation. Les départs visés sont tous calculés sur une seule projection, prise avant le déplacement. Essai : la commande composite est exécutée sur l'arbre vivant hors de l'historique, l'arbre est projeté de nouveau avec les mêmes mesures (elles sont rangées par instance d'action, et les instances restent), puis la commande est annulée ; elle n'entre dans l'historique, par le chemin ordinaire, que si l'essai passe. Le déplacement est refusé, avec un message qui nomme l'action, si l'un des éléments ne peut pas être placé ou si son départ final n'est pas son départ d'avant plus l'écart. Cette vérification couvre toute dépendance entre éléments sélectionnés, directe ou par un ancêtre (par exemple deux `Parallel` successifs d'un `Sequence`, dont le premier s'allonge). Avec plusieurs éléments, pas de changement de ligne. Suppr retire toutes les actions sélectionnées en une seule annulation ; une action contenue dans un conteneur sélectionné part avec lui et n'est pas retirée une seconde fois.** (b) Le déplacement seulement, sans suppression de groupe. |
| P9 | `Add here` sur une ligne ? | **(a) Sur une ligne de rôle ou d'entité, l'action créée a déjà son `entity` à `$rôle` ou au nom de l'entité quand son type a ce champ ; ailleurs, rien ne change. Le catalogue offre déjà les gestes et `Event` : pas de nouveau type.** (b) Pas de préremplissage. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-role-tracks`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** : construire `CasaEngine.Tests/CasaEngine.Tests.csproj` (les solutions ne le construisent pas), puis `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build`, dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; le runtime ne dépend pas de l'éditeur ; aucun fichier du runtime (`CasaEngine/`) ni de MGUI ne change ; le format `.cutscene` ne change pas.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe, dont les tests neufs des lignes de rôle, des durées et libellés, du changement de ligne, du redimensionnement d'un `PlayClip` et de la sélection multiple. Les tests de l'éditeur Animation2D passent sans changement.
- `python -I Tools/check_docs.py --strict` : 0 violation.
- Smoke : l'éditeur ouvert sur `Projects/SkinnedAnimationSample` (`Cutscenes/Approach.cutscene` dans `DemoWorld.world`) montre les lignes `self → Hero` et `target → Enemy`, les clips à leur durée et nommés, un marqueur d'événement nommé ; un clip glissé de `self` à `target` change de rôle et revient par Ctrl+Z ; un `PlayClip` redimensionné change de vitesse ; deux actions sélectionnées par Ctrl+clic se déplacent ensemble. Captures.
- Recette de l'auteur sur cet exemple.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR des pistes par rôle

- Objectif : une ADR (`Proposed`) qui fixe D1 à D6 et les réponses P1 à P9. Elle amende, sans les réécrire, en citant chaque phrase amendée : ADR-0141 P16 et sa liste « Deferred » (changement de ligne, sélection multiple) ; ADR-0280 P1 à P3 (un `PlayClip` se redimensionne et écrit `speed`, sans durée déclarée) et P21 (changement de ligne, sélection multiple) ; ADR-0313 « Preview » (la liaison est résolue au chargement du monde, plus seulement à chaque lancement) et sa liste différée (« a timeline row per role », faite ici). Prochain numéro libre de `docs/decisions/README.md` au moment de l'écrire.
- Fichiers : `docs/decisions/<n>-the-cutscene-timeline-has-a-row-per-role.md`, `docs/decisions/README.md`, ce plan.
- Validation : `bash Tools/check-docs.sh --strict` sans violation.
- Note de validation (2026-12-13) : ADR-0314 (`Proposed`), qui cite chaque phrase amendée d'ADR-0141, ADR-0280 et ADR-0313 ; index des ADR à jour ; approbation de l'auteur notée en tête du plan. Vérification de la documentation en fin de chantier (T3.3).
- Commit : `docs(decisions): record role rows on the cutscene timeline`

## Phase 1 — La projection

### ✅ T1.1 — Les lignes de rôle et les libellés

- Objectif : `CutsceneTimelineProjection.Build` reçoit les rôles déclarés de l'asset. Lignes de rôle selon P1, d'un nouveau type de ligne `Role` qui porte le nom du rôle ; libellés des `PlayClip` et des `Event` selon P4 et P5 ; infobulles avec le résumé complet.
- Fichiers : `CutsceneTimelineProjection.cs`, `CutsceneTimelineLayout.cs`, `CutsceneTimelinePanel.cs` (passage des rôles, libellé des pistes), tests de projection et du Panel.
- Validation : tests neufs (rôles déclarés dans l'ordre, rôle sans action, rôle non déclaré, entités nommées après les rôles, libellés et infobulles) ; les tests existants qui affirment l'ancien libellé « PlayClip  x: y » ou l'ordre des lignes changent, et seulement eux (la note les nomme) ; build et tests.
- Note de validation (2026-12-13) : type de ligne `Role` (`RoleName`, `EntityName` = `$rôle`), lignes des rôles déclarés dans l'ordre avant les entités nommées, rôle non déclaré « $x (undeclared) », libellé = clip ou nom d'événement, `Summary` dans l'infobulle. Tests neufs : `CutsceneRoleRowsTests` (6) et `CutsceneTimelinePanelTests.ADeclaredRole_HasItsOwnTrack_…`. Aucun test existant n'a changé : aucun n'affirmait l'ancien libellé ni l'ordre de lignes avec rôles. Build des deux solutions et des tests : 0 erreur ; tests `Cutscene` : 2093/2093.
- Commit : `feat(editor): give each cutscene role its own timeline row`

### ✅ T1.2 — La liaison de l'aperçu pour la timeline

- Objectif : selon P2 et P3, `CutscenePreviewSession` résout la liaison quand le monde d'aperçu est chargé ou change, et la garde ; **la recherche `ClipDurations` de la session traduit elle-même un `$rôle` par l'entité liée**, pour que tous les appelants de `CutsceneTimelineProjection.Build` (le Panel, Panel:809 et :831, et le document, `PreparePlace` Inspector:755 et `GetAddAtTarget` Inspector:857) calculent les mêmes départs ; la projection ne saute plus la recherche pour un `$rôle` (Projection:770) ; la ligne d'un rôle lié montre son entité. Une liaison en erreur (entité absente) laisse la ligne sans entité et la barre estimée. Un changement de liaison change les libellés de ligne : la timeline se reconstruit (ADR-0310 le prévoit pour un libellé changé).
- Fichiers : `CutscenePreviewSession.cs`, `CutsceneTimelineProjection.cs` (le saut du `$rôle`), `CutsceneTimelinePanel.cs`, `CutsceneAssetInspectorPanel.cs` (rien à passer de plus si la recherche de la session suffit ; vérifié par le test ci-dessous), tests.
- Validation : tests de la recherche par rôle (rôle lié, non lié, entité absente) et du libellé de ligne ; un test place, par `PlaceActionAt`, l'action qui suit un `PlayClip` de rôle lié en `wait: end`, et vérifie que les secondes écrites dans l'`At` utilisent la longueur du clip lié, comme le départ affiché par le Panel ; le temps d'une mesure reste « temps seulement » quand la liaison ne change pas (ADR-0310) ; build et tests.
- Note de validation (2026-12-13) : `CutscenePreviewSession.BoundCutsceneId` (posé par le document avant le monde), `Binding` résolu à chaque chargement du monde et à chaque lancement ; sa recherche de longueur passe par `CutscenePreviewBinding.ResolveEntityName` ; la projection ne saute plus un `$rôle` ; la ligne d'un rôle lié lit « self → Actor » (`EntityNames`). Le document et le Panel lisent une seule source, `TimelineClipDurations` (la recherche de l'aperçu, ou celle d'un test). Écart : le test de `PlaceActionAt` donne la recherche par `SetTimelineClipDurationsForTests`, car une session d'aperçu demande le moteur hébergé, absent des tests ; il vérifie l'`At` écrit (0,5 s après un clip lié de 1,5 s) et le départ projeté par la même source. Le « temps seulement » d'ADR-0310 reste couvert par les tests existants du Panel (libellés de ligne inchangés quand la liaison ne change pas). Tests neufs : 4 ; tests `Cutscene` : 2097/2097.
- Commit : `feat(editor): read the clip lengths of role actions from the preview binding`

## Phase 2 — Les gestes

### ✅ T2.1 — Le changement de ligne dans le contrôle générique

- Objectif : une option du contrôle générique (désactivée par défaut) qui, pendant un glisser, lit aussi l'ordonnée, surligne la piste visée, et au relâcher lève un événement avec l'élément, le temps et la piste visée. Avec l'option, un relâcher sur une autre piste est levé **même quand le temps n'a pas changé** (aujourd'hui, `CommitDraggedItemTime` s'arrête sur un temps inchangé, `TimelineControl.cs:706-715`), et la validation (`IsEditAllowed`, `ValidateMove`, `:783`) reçoit la piste visée. Sans l'option, le comportement est celui d'aujourd'hui, pour l'éditeur Animation2D et pour la timeline des cutscenes.
- Fichiers : `CasaEngine.Editor/Controls/Timeline/` (`TimelineViewport.cs`, `TimelineControl.cs`, l'état de vue si besoin), tests du contrôle.
- Validation : tests (option désactivée : même événement qu'aujourd'hui ; option activée : piste visée juste, même piste, hors des pistes, et **un glisser tout droit vers une autre piste au même temps** lève l'événement avec cet élément, cette piste et ce temps) ; les classes `Timeline*Tests` existantes (`TimelineEditingTests`, `TimelineGrabOffsetTests`, `TimelineEndGrabTests`…) passent sans modification ; build et tests.
- Note de validation (2026-12-13) : option `trackChange` du constructeur (`TrackChangeEnabled`, désactivée par défaut), événement `ItemTrackChangeCommitted(item, piste, temps)`, ou `Adapter.MoveItem` avec la piste visée ; la piste sous le curseur est surlignée pendant le glisser ; validation (`IsEditAllowed`) sur la piste visée ; hors des pistes (`GetTrackUnderY`, sans bornage), le relâcher ne change que le temps. Tests neufs `TimelineTrackChangeTests` (6, dont le glisser tout droit au même temps et un relâcher au-dessus des pistes : sans hauteur libre sous la dernière piste dans le banc, le cas « hors des pistes » est testé au-dessus). Tests `Timeline*` existants inchangés : 127/127 avec les neufs ; tests `Cutscene` et `Animation` passent.
- Commit : `feat(editor): let a timeline drag target another track when the control allows it`

### ✅ T2.2 — Changer le rôle d'une action en la glissant

- Objectif : selon P6, la timeline des cutscenes active l'option de T2.1 ; un relâcher sur une autre ligne de rôle ou d'entité écrit `entity` et place le temps en une seule commande composite ; les refus ont leur message. Opération d'automatisation `retarget:<$rôle ou nom d'entité>` dans `--cutscene-edit-ops`, sur le modèle de `place:` (ADR-0141 P14) : elle nomme la clé de la ligne, pas son libellé, qui change avec la liaison.
- Fichiers : `CutsceneTimelinePanel.cs`, `CutsceneAssetInspectorPanel.cs` (préparation et refus), `CutscenePlacement.cs` si besoin, l'exécution des opérations d'automatisation, tests.
- Validation : tests (rôle vers rôle, rôle vers entité nommée, vers une ligne de type refusé, action sans `entity` refusée, une annulation rend l'entité et le temps) ; build et tests.
- Note de validation (2026-12-13) : `CutsceneRetarget` (EditorServices) crée la commande composite (entité, puis placement quand le temps change) ; `RetargetActionAt` du document ; la timeline des cutscenes active `trackChange`, le Panel lit la ligne de chaque piste et refuse une ligne de type, avec un avertissement dans les diagnostics ; ligne d'automatisation « Last row change » ; opération `retarget:<clé>` (le temps reste celui de l'action). Tests neufs : `CutsceneRetargetTests` (5 : rôle vers rôle et annulation, rôle vers entité nommée au même temps, action sans `entity`, même entité au même temps et entité vide, temps refusé) et 2 tests du Panel (ligne de rôle avec une annulation, ligne de type refusée). Tests `Cutscene`, `Timeline`, `Animation` : 2567/2567. Limite notée en O4.
- Commit : `feat(editor): retarget a cutscene action by dragging it to another row`

### ✅ T2.3 — Redimensionner un `PlayClip` change sa vitesse

- Objectif : selon P7, la barre de tout `PlayClip` qui ne boucle pas a un bord droit (le drapeau est posé par `BuildModel` d'après le type et `loop`, qui sont de la structure ; il ne dépend pas de la longueur, qui est un temps) ; le relâcher écrit `speed` quand la longueur est connue au moment du relâcher, et refuse sinon. Le magnétisme (ADR-0280) s'applique comme aux autres barres. L'opération `resize:` d'automatisation l'accepte.
- Fichiers : `CutsceneActionDuration.cs` ou une classe voisine, `CutsceneTimelinePanel.cs` (drapeau de redimensionnement, Panel:1037-1051), `CutsceneAssetInspectorPanel.cs`, tests.
- Validation : tests (vitesse écrite, `start_seconds` pris en compte, clip qui boucle sans bord droit, longueur inconnue refusée au relâcher, une annulation) ; un test du Panel construit le modèle sans longueur de clip, applique une mise en page mesurée où la longueur est connue avec les mêmes lignes et libellés, vérifie que `ApplyMeasuredLayout` reste « temps seulement » et que le relâcher est alors accepté et écrit `speed` ; build et tests.
- Note de validation (2026-12-13) : `CutsceneActionDuration.ResizesClipSpeed` (type et `loop` seulement), `GetClipResizeRefusal` et `TryCreateClipResize` (durée alignée sur l'image, `speed` = (longueur − `start_seconds`) / durée) ; le drapeau du Panel l'ajoute aux durées déclarées ; `ResizeActionTo` du document lit la longueur par `TimelineClipDurations`, donc l'opération `resize:` l'accepte aussi. Tests neufs : `CutsceneClipResizeTests` (5) et un test du Panel (bord droit sans longueur, relâcher refusé, mesure avec la longueur « temps seulement », relâcher accepté qui écrit `speed`). Tests `Cutscene`, `Timeline`, `Animation` : 2573/2573.
- Commit : `feat(editor): resize a clip bar of the cutscene timeline to change its speed`

### ✅ T2.4 — La sélection multiple

- Objectif : selon P8, Ctrl+clic dans la timeline des cutscenes ; déplacement de groupe et suppression de groupe en une commande composite ; l'Inspector et l'arbre montrent l'élément principal ; la sélection est gardée par action à travers une reconstruction (aujourd'hui `SelectDocumentActionInTimeline` la ramène à un élément, Panel:751). Les départs visés d'un déplacement de groupe sont calculés sur une seule projection prise avant le déplacement ; la commande composite est essayée sur l'arbre vivant hors de l'historique (`IEditorCommand.Execute`, reprojection avec les mêmes mesures, puis `Undo`), sans lever de changement de document pendant l'essai, et enregistrée seulement si chaque départ final vaut son départ d'avant plus l'écart (P8). Pas de copie de l'arbre : les commandes de placement (`CutscenePlacement.TryCreatePlace`, `CutscenePlacement.cs:224-251`) visent les instances vivantes, et les mesures sont rangées par instance. La sélection multiple est une option du contrôle générique, désactivée pour Animation2D.
- Fichiers : `CasaEngine.Editor/Controls/Timeline/` (état de sélection, clic), `CutsceneTimelinePanel.cs`, `CutsceneAssetInspectorPanel.cs` (`PreparePlace` à `:740-768`, `RemoveSelectedAction` à `:391`, pour un groupe), `CutscenePlacement.cs` si besoin, tests.
- Validation : tests (ajout et retrait par Ctrl+clic, clic simple qui revient à un seul élément, sélection gardée après une reconstruction, déplacement de deux actions indépendantes : chaque départ final vaut son départ d'avant plus l'écart ; deux actions sélectionnées l'une après l'autre dans un même `Sequence` : refus nommé, arbre inchangé ; `Sequence[Parallel{At{A}}, Parallel{At{B}}]` avec A qui finit le dernier de son `Parallel`, A et B sélectionnés et déplacés plus tard : refus nommé, arbre inchangé ; un conteneur et son enfant sélectionnés : refus nommé au déplacement, et suppression du conteneur qui emporte l'enfant ; une action mesurée placée avant deux actions sélectionnées indépendantes : déplacement accepté, chaque départ final vaut son départ d'avant plus l'écart ; après un essai refusé, l'arbre et l'historique sont inchangés ; une annulation rend l'arbre) ; les classes `Timeline*Tests` existantes passent sans modification ; build et tests.
- Note de validation (2026-12-13) : option `multiSelect` du `TimelineControl` (désactivée par défaut, donc pour Animation2D) : Ctrl+clic ajoute ou retire au relâcher, un appui sur un élément d'un groupe garde le groupe pour le glisser, un clic simple revient à un élément ; événements `SelectedItemsChanged`, `ItemsMoveCommitted` (tous les éléments sélectionnés, pour que le propriétaire nomme celui qui ne peut pas bouger) et `ItemsDeleteRequested`. Service `CutsceneGroupEdit` : `TryCreateMove` (cibles sur une projection prise avant, essai sur l'arbre vivant hors de l'historique puis `Undo`, refus nommé si un départ final s'écarte de plus d'une demi-image) et `TryCreateRemove` (un enfant d'un conteneur sélectionné part avec lui). Le Panel garde les actions sélectionnées autres que celle du document, par action, à travers une reconstruction ; une sélection faite ailleurs (arbre, Inspector) quitte le groupe. Tests neufs : `CutsceneGroupEditTests` (6), `TimelineMultiSelectTests` (2), 4 tests du Panel (Ctrl+clic, glisser de groupe et reconstruction, refus nommé avec arbre et historique inchangés, suppression en une entrée). Les classes `Timeline*Tests` existantes passent sans modification. Tests `Cutscene`, `Timeline`, `Animation` : 2585/2585.
- Commit : `feat(editor): select several cutscene actions on the timeline and move or delete them together`
- Correctif de recette (2026-12-13) : l'auteur a vu, pendant un glisser de groupe, seul l'élément sous la souris suivre le curseur ; les autres ne bougeaient qu'au relâchement. Le viewport dessine désormais chaque élément sélectionné décalé du même écart pendant le glisser (`TimelineViewport.IsGroupDragMember`). Test neuf du Panel (glisser réel non relâché, puis relâché), qui échoue sans le correctif. Tests `Cutscene`, `Timeline`, `Animation`, `EditorAutomationOptions` : 2631/2631.

### ✅ T2.5 — `Add here` dirigé par la ligne

- Objectif : selon P9, le menu `Add here` lit la ligne sous le curseur ; sur une ligne de rôle ou d'entité, l'action créée a son `entity` rempli quand son type a ce champ. L'opération `addat:` d'automatisation prend la ligne en option.
- Fichiers : `CutsceneActionMenu.cs`, `CutsceneTimelinePanel.cs`, `CutsceneAssetInspectorPanel.cs` (`AddActionAt`), tests.
- Validation : tests (ligne de rôle, ligne d'entité, ligne de type, type sans champ `entity`) ; build et tests.
- Note de validation (2026-12-13) : `AddActionAt(type, seconds, entity)` ajoute, dans la même entrée, un `SetCutsceneActionPropertyCommand` sur l'`entity` de l'action créée quand son type a ce champ ; le menu `Add here` reçoit l'entité de la ligne sous le curseur (`CutsceneTimelinePanel.GetRowEntity` : rôle → `$rôle`, entité → son nom, autre ligne → rien). L'opération d'automatisation devient `addat:<Type>[@<entité>]:<secondes>` (`CutsceneEditOperation.SplitAddAtArgument`). Tests neufs : un test du Panel (ligne de rôle, ligne d'entité, ligne de type, type sans `entity`, une seule entrée) et une théorie de 4 cas sur le découpage. Tests `Cutscene`, `Timeline`, `Animation`, `EditorAutomationOptions` : 2626/2626.
- Commit : `feat(editor): add a cutscene action aimed at the row under the cursor`

### ✅ T2.6 — Changer de ligne une action non placée, à temps verrouillé (O4)

- Objectif : selon la réponse de l'auteur à O4 (option b, 2026-12-13), une action qu'aucun glisser ne place en temps mais qui a un champ `entity` change de ligne par un glisser vertical : son temps ne suit pas le curseur, le relâchement sur une ligne de rôle ou d'entité change son `entity` seul, en une entrée.
- Fichiers : `TimelineModel.cs` (`TimelineItem.CanChangeTrack`), `TimelineViewport.cs`, `TimelineControl.cs` (commentaire), `CutsceneTimelineEditPolicy.cs`, `CutsceneTimelinePanel.cs`, tests, `docs/editor/cutscene-editor.md`, `docs/editor/timeline-generic.md`, ADR-0314.
- Validation : tests (glisser vertical réel à la souris vers une ligne de rôle, une annulation ; ligne de type refusée ; temps différent refusé par la politique ; action sans `entity` et action déplaçable sans ce drapeau) ; build et tests.
- Note de validation (2026-12-13) : `TimelineItem.CanChangeTrack` (faux par défaut) ; avec `trackChange`, le viewport démarre pour un tel item un glisser `ChangeTrack` (pas pour un item d'un groupe sélectionné) qui garde le temps de l'item et suit seulement la piste sous le curseur ; au relâchement sur une autre piste, `CommitDraggedItem` à l'instant de l'item, sans duplication par Ctrl. La politique des cutscenes accepte ce déplacement seulement vers une autre piste et à l'instant de l'item. Le Panel met le drapeau sur une action principale non déplaçable qui a un champ `entity`, et l'infobulle le dit. Le document gardait déjà le temps d'une action non placée (`RetargetActionAt`). Tests neufs : 3 du Panel. Tests `Cutscene`, `Timeline`, `Animation`, `EditorAutomationOptions` : 2630/2630.
- Commit : `feat(editor): change the row of a cutscene action that no drag places, with its time locked`

## Phase 3 — Documentation, exemple et vérification

### ✅ T3.1 — Documentation

- Objectif : `docs/editor/cutscene-editor.md` (lignes de rôle, libellés, changement de ligne, redimensionnement d'un clip, sélection multiple, `Add here`), et la doc du contrôle générique si elle existe ; en-têtes « Verified against ».
- Validation : `bash Tools/check-docs.sh --strict` sans violation.
- Note de validation (2026-12-13) : `docs/editor/cutscene-editor.md` (en-tête vérifié contre `37f17913f`, ADR-0314 ; lignes de rôle et `(undeclared)`, libellés et infobulle, sélection multiple, changement de ligne, redimensionnement d'un clip, `Add here` dirigé, limites, opérations `retarget:` et `addat:<Type>@<entité>:<s>`, `resize:` sur un `PlayClip`, lignes de diagnostic) et `docs/editor/timeline-generic.md` (options `trackChange` et `multiSelect`). `bash Tools/check-docs.sh --strict` : 0 violation.
- Commit : `docs(editor): describe the role rows of the cutscene timeline`

### ✅ T3.2 — Exemple

- Objectif : `Projects/SkinnedAnimationSample/Cutscenes/Approach.cutscene` gagne un `Event` nommé, pour que l'exemple montre un marqueur ; README mis à jour. `CutsceneSaveTests` et `DemoWorldSampleDataTests` restent justes.
- Validation : l'éditeur ouvert sur l'exemple montre ce que décrit la validation globale ; captures ; build et tests.
- Note de validation (2026-12-13) : `Approach.cutscene` gagne `{ "type": "Event", "name": "contact" }` après la marche de `self` ; README : l'événement et une section « The rows of the timeline (ADR-0314) ». Éditeur lancé sur l'exemple (`--activate-panel cutscenetimeline --cutscene-preview-play`, capture hors dépôt) : lignes `Flow` (marqueur `contact` à 1,5 s), `self → Hero`, `target → Enemy`, barres nommées par leur clip, bord droit de `Soldier_Run` étirable. `CutsceneSaveTests`, `DemoWorldSampleDataTests` et la validation : 67/67. La recette visuelle par l'auteur reste à faire (T3.3).
- Commit : `feat(samples): show role rows and a named event in the cutscene sample`

### ✅ T3.3 — Vérification et recette

- Objectif : un vérificateur indépendant contre la validation globale ; puis la recette de l'auteur sur l'exemple.
- Validation : verdict CONFIRMED ; la recette reste 🧪 jusqu'à l'auteur.
- Note de validation (2026-12-13) : build de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` sans erreur ; suite complète : un seul échec, un test d'allocation de la physique (`CharacterControllerSolidTests` puis `CharacterControllerWalkMeshTests`, `*_DoesNotAllocate`), qui change de test d'un lancement à l'autre et passe seul ; la branche ne touche aucun code d'exécution (seulement Editor, EditorServices, Tests, docs et Projects), donc l'échec ne vient pas d'elle. Contrôle D-23 commit par commit : propre. Vérificateur neuf : **CONFIRMED**, avec cinq avis. A1 (P3, introduit : changer de ligne au même instant enveloppait un enfant de `Parallel` dans un `At(0)`, contre la doc) : corrigé en `0bb3ac678`, test ajouté, tests `Cutscene`, `Timeline`, `Animation`, `EditorAutomationOptions` 2627/2627. A2 (O2 absent de la doc) : corrigé dans le même commit. A3 et A4 (P4 : deux commentaires de doc déplacés, une liste du README) : corrigés dans le même commit. A5 (O4) : décision de produit laissée à l'auteur. Non revu après le correctif : le contrôle strict de la doc (une phrase sans lien ajoutée) et un second vérificateur (correctif borné, rejoué par son test). Reste la recette visuelle de l'auteur sur `SkinnedAnimationSample` (README, section « The rows of the timeline »).
- Recette de l'auteur (2026-12-13) : acceptée sur `SkinnedAnimationSample` (`Approach.cutscene`), après le correctif de l'aperçu du glisser de groupe (`734965659`) et le glisser vertical à temps verrouillé (T2.6, `81d5bdfc8`).
- Commit : `docs(plan): record the verification of role rows`

---

## Points ouverts

| Réf | Point | Tâches |
|---|---|---|
| O1 | La base : `main` du moteur au moment du lancement. S'il diffère de `e53cec11e`, demander la base à l'auteur (A-15 du projet qui l'utilise). | toutes |
| O3 | Relecture du plan (2026-12-13) : trois relectures indépendantes. La première a demandé cinq corrections (redimensionnement d'un `PlayClip` et mise à jour des seuls temps, glisser vers une autre piste au même temps, sélections dépendantes, ADR amendées, longueur des clips pour tous les appelants de la projection), faites ; la deuxième les a confirmées sauf la dépendance par un ancêtre, corrigée ; la troisième a demandé de dire sur quoi s'essaie un déplacement de groupe : corrigé par l'essai sur l'arbre vivant hors de l'historique (P8, T2.4). Cette dernière correction n'a pas été relue : la règle de revue arrête les relectures après celle de clôture. | T2.4 |
| O4 | **Répondu (b) par l'auteur le 2026-12-13.** Une action qu'aucun glisser ne place en temps (une action qui n'est pas la première d'un groupe) ne démarrait pas de glisser et ne changeait de ligne que par l'opération `retarget:`. Elle change désormais de ligne par un glisser vertical, à temps verrouillé : T2.6. | T2.2, T2.6 |
| O2 | Une liaison changée dans l'Inspector du composant, sans recharger le monde d'aperçu, ne met pas à jour les lignes de rôle jusqu'au rechargement suivant (comportement de la liaison d'ADR-0313). Noté dans la doc le 2026-12-13 (`docs/editor/cutscene-editor.md`, « Rows »). | T1.2, T3.1 |

## Hors périmètre

- Les pistes de propriétés avec clés et courbes (R4).
- Changer de ligne un groupe d'éléments (P8 : un seul élément change de ligne).
- Redimensionner par le bord gauche, et redimensionner un clip qui boucle (P7 (a)).
- La sélection par rectangle et Maj+clic.
- Changer `toward` (la cible d'un `FaceEntity` ou d'un `MoveRelative`) à la souris.
