# Plan agent IA — Performance de la timeline des cutscenes pendant la lecture

Plan d'exécution demandé par l'auteur le 2026-12-12 : supprimer les micro-coupures de la timeline des cutscenes pendant la lecture de l'aperçu, et dessiner les items qui entrent par le bord droit de la vue.
Les décisions D1 → D5 ci-dessous ont été arbitrées avec l'auteur le 2026-12-12 : **ce plan les applique, il ne les rediscute pas**. L'auteur a demandé l'exécution autonome de toutes les tâches.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

- Pendant la lecture, une durée mesurée ne fige plus l'éditeur : la mise à jour de la timeline passe d'environ 100 ms à quelques millisecondes sur une cutscene de 1367 items.
- La reconstruction complète (ouverture, modification du document) devient elle aussi rapide : plus aucun calcul en n² sur les items.
- Une mesure de durée ne met à jour que les temps de la timeline ; la structure (pistes, items, règles de placement, en-tête des pistes) n'est reconstruite que quand elle change.
- Un item qui arrive par le bord droit de la vue est dessiné dès qu'il y entre, coupé par le bord, au lieu d'apparaître d'un bloc 12 px avant.

## État vérifié du dépôt (2026-12-12)

- Branche `fix/cutscene-timeline-performance` créée depuis `main` = `9c4b1b79c` (intégration d'`origin/main`, après la fusion de `fix/timeline-label-height`).
- Arbre de travail : `Projects/PixelUiSample/.casaeditor/` et `Projects/SpriteCutsceneSample/.casaeditor/` non suivis, préexistants : ne pas les indexer.
- Mesure (sonde `CASA_EDITOR_PERF_PROBE`, chronos temporaires non committés, cutscene de 1367 items jouée par `--cutscene-preview-play`) : `CutsceneTimelinePanel.Rebuild` = 105 ms en moyenne (max 157 ms), dont `BuildModel` 52 ms (`CutscenePlacement.Resolve` 26 ms, placement des labels 23 ms), `TimelineControl.SetModel` 50 ms (max 104 ms), projection 3 ms. Le défilement qui suit la tête de lecture coûte 0,03 ms.
- Déclencheur : `CutsceneTimelinePanel.Update` reconstruit tout dès que `CutscenePreviewSession.TimingsVersion` change (`CutsceneTimelinePanel.cs:214`) ; la version augmente à chaque action terminée (`CutscenePlayTimings.cs`, `Version++`).
- `CutscenePlacement.Resolve` (`CutscenePlacement.cs:73`) appelle `CutsceneActionTree.TryFindParent`, qui parcourt l'arbre depuis la racine : n² sur l'ensemble des items.
- Placement des labels (`CutsceneTimelinePanel.BuildModel`, boucle « Labels never meet ») : double boucle sur tous les items.
- `TimelineControl.SetModel` appelle `TimelineTrackHeaderPanel.RefreshRows`, qui détruit et recrée tous les éléments MGUI de l'en-tête ; `BuildModel` crée des pistes aux `Guid` neufs à chaque reconstruction.
- `TimelineViewport.DrawItems` écarte un item dont le début dépasse `timeAreaBounds.Right`, 12 px (`TimeAreaPaddingRight`) avant le bord de la vue.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Corriger la cause (complexité) avant d'ajouter une mise à jour partielle : la tranche 1 rend la reconstruction complète en n log n. |
| D2 | Séparer la structure de la timeline (pistes, items, règles, en-tête) de ses temps (débuts, durées, place des labels, durée totale). Une mesure de durée ne recalcule que les temps ; une seule fonction calcule les temps, utilisée par la reconstruction complète et par la mise à jour des temps. Si la projection change la structure (nombre d'items, ligne, sous-ligne, forme), la reconstruction complète est faite. |
| D3 | L'en-tête des pistes n'est recréé que si la liste des pistes change ; les pistes gardent leur identifiant d'une reconstruction à l'autre quand les lignes sont les mêmes. |
| D4 | Les items sont dessinés jusqu'au bord réel de la vue, coupés par ce bord. |
| D5 | La décision D2 est enregistrée en ADR (`docs/decisions/`). |
| D6 | (Ajoutée le 2026-12-12, choix de l'auteur « Estimer par la distance » après le constat de T4.1.) Un `MoveSprite` pas encore mesuré a pour durée sa distance divisée par sa vitesse, quand la cutscene donne la position du sprite à son début (un `ShowSprite` avec x, y, puis les déplacements suivants) ; il est coupé par le `ShowSprite`, le `HideSprite` ou le `MoveSprite` suivant du même sprite. Sinon il garde l'estimation de 1 s. Une durée mesurée reste prioritaire. Enregistrée en ADR. |

## Règles d'exécution pour l'agent

- **Branche dédiée `fix/cutscene-timeline-performance`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et s'arrêter.
- **Build** `dotnet build CasaEngine.Editor.MonoGame.sln` et **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` avant de passer une tâche en ✅.
- **Mesure** : les chronos de mesure ne sont jamais committés ; ils sont appliqués le temps d'une mesure puis retirés.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (le dessin de la timeline en est un).

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : aucun échec.
- Mesure avant/après avec la sonde de l'éditeur sur une cutscene d'environ 1400 items jouée par `--cutscene-preview-play` : temps de mise à jour de la timeline par mesure de durée.
- Smoke : ouvrir une cutscene, la jouer, observer que la vue défile sans à-coup et que les items entrent progressivement par le bord droit.

---

## Phase 1 — Reconstruction en n log n

### ✅ T1.1 — Règles de placement par une table des parents

- Objectif : `CutscenePlacement.Resolve` n'a plus à chercher le parent dans tout l'arbre pendant la construction du modèle.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionTree.cs` (ou un nouveau `CutsceneActionParentIndex.cs`), `CasaEngine.EditorServices/Cutscenes/CutscenePlacement.cs`, `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs`, tests dans `CasaEngine.Tests`.
- Étapes :
  1. Table enfant → (parent, indice) construite par un seul parcours de l'arbre.
  2. Surcharge de `CutscenePlacement.Resolve` qui lit cette table ; même logique que la version existante, partagée.
  3. `BuildModel` construit la table une fois par reconstruction.
- Validation : tests de la table (parent et indice de chaque nœud, racine sans parent) et égalité des règles des deux surcharges sur un arbre avec `At`, `Parallel`, `Sequence`, `Repeat` ; build ; tests.
- Commit : `perf(editor): resolve the placement rules of the cutscene timeline from a parent index`
- Validation faite (2026-12-12) : `CutsceneActionParentIndex` (un parcours, même ordre que `TryFindParent`), surcharges `CutscenePlacement.Resolve(index, …)` sur la même logique ; les tests de placement vérifient les deux surcharges ; build de l'éditeur 0 erreur ; tests `Cutscene` 2034 réussis.

### ✅ T1.2 — Place des labels en n log n

- Objectif : le calcul de la place des labels (voisin suivant sur la piste, marqueur sur une barre, retrait et fin du label d'une barre) trie les items par piste au lieu de comparer chaque paire.
- Fichiers : nouveau calcul pur dans `CasaEngine.Editor/Controls/Cutscenes/`, `CutsceneTimelinePanel.cs`, tests.
- Étapes :
  1. Extraire le calcul dans une fonction pure qui rend, pour chaque item, `NextStartSeconds`, `LabelInset` et `LabelEndSeconds`.
  2. Tri par piste puis par début ; recherche binaire et index du prochain marqueur.
  3. Test d'équivalence avec l'algorithme d'origine sur des données aléatoires (égalités de début, marqueurs sur des barres, marqueurs à moins de 0,05 s).
- Validation : test d'équivalence ; build ; tests.
- Commit : `perf(editor): place the labels of the cutscene timeline in n log n`
- Validation faite (2026-12-12) : `CutsceneTimelineLabelRoom` (tri par piste puis par début, préfixe de la fin des barres, prochain marqueur, buffers gardés) ; test d'équivalence avec l'ancienne double boucle sur 5 tirages de 400 items (débuts égaux, marqueurs à moins de 0,05 s) ; build 0 erreur ; tests de la timeline 84 réussis.

### ✅ T1.3 — En-tête des pistes gardé quand les pistes ne changent pas

- Objectif : `SetModel` ne recrée plus l'en-tête des pistes si les pistes sont les mêmes (D3).
- Fichiers : `CutsceneTimelinePanel.cs` (identifiants de pistes gardés), `CasaEngine.Editor/Controls/Timeline/TimelineTrackHeaderPanel.cs`, `TimelineControl.cs`, tests.
- Étapes :
  1. `BuildModel` réutilise les pistes de la reconstruction précédente quand les lignes (nombre, libellé, nombre de sous-lignes) sont les mêmes.
  2. `RefreshRows` ne recrée les rangées que si la liste des pistes (identifiants, libellés, édition) diffère de celle déjà affichée ; sinon il ne rafraîchit que la sélection.
- Validation : test qu'un second `SetModel` avec les mêmes pistes garde les mêmes éléments d'en-tête et qu'un changement de pistes les recrée ; build ; tests ; mesure de `Rebuild`.
- Commit : `perf(editor): keep the track headers of the timeline when its tracks do not change`
- Validation faite (2026-12-12) : `BuildModel` garde ses pistes tant que les lignes (libellé, nombre de sous-lignes) sont les mêmes, et les oublie quand le document change ; `RefreshRows` garde les rangées si les pistes sont les mêmes objets, libellés et état d'édition ; tests `TimelineTrackHeaderReuseTests` ; build 0 erreur ; tests de l'éditeur 3163 réussis. Mesure : voir T4.1.

---

## Phase 2 — Structure et temps séparés

### ✅ T2.1 — Une mesure de durée ne met à jour que les temps

- Objectif : appliquer D2.
- Fichiers : `CutsceneTimelinePanel.cs`, `CutsceneTimelineItemRenderer.cs` (`CutsceneTimelineItemInfo`), `TimelineControl.cs` (notification de temps changés sans nouveau modèle), tests.
- Étapes :
  1. Fonction des temps : à partir de la projection, écrit début, durée, infobulle, info de rendu (largeurs de labels gardées) et place des labels des items existants, et la durée totale du modèle.
  2. Contrôle de structure : mêmes items dans le même ordre (action, rôle), même ligne, sous-ligne et forme ; sinon reconstruction complète.
  3. `Update` : quand `TimingsVersion` change, projection puis mise à jour des temps si la structure est la même.
  4. `TimelineControl` : méthode qui prend en compte des temps changés (temps courant borné, barre de défilement, présentation) sans toucher à l'en-tête.
- Validation : tests (mêmes valeurs qu'une reconstruction complète après une mesure ; reconstruction complète quand la structure change) ; build ; tests ; mesure.
- Commit : `perf(editor): update only the times of the cutscene timeline when a duration is measured`
- Validation faite (2026-12-12) : `BuildModel` ne construit plus que la structure (règle de placement gardée dans `CutsceneTimelineItemInfo.PlacementRule`) puis appelle `ApplyTimes`, la seule fonction des temps ; `RefreshTimes` reprojette et, si `HasSameStructure`, n'appelle que `ApplyTimes` et `TimelineControl.NotifyItemTimesChanged` ; tests : une mesure qui garde la structure garde le modèle, ses items et ses pistes, avec les mêmes valeurs qu'une reconstruction ; une structure différente reconstruit ; build 0 erreur ; tests de l'éditeur 3165 réussis. Mesure (1367 items, lecture automatique) : 25 mesures de durée, toutes en mise à jour des temps, 3,2 à 4,7 ms chacune, aucune reconstruction pendant la lecture.

### ✅ T2.2 — ADR de la séparation structure / temps

- Objectif : D5.
- Fichiers : `docs/decisions/0310-…md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record the split of the cutscene timeline into structure and times`
- Validation faite (2026-12-12) : ADR-0310 écrite et indexée ; `docs/editor/cutscene-editor.md` la cite et décrit la mise à jour des temps ; `bash Tools/check-docs.sh --strict` 0 violation.

---

## Phase 3 — Dessin jusqu'au bord de la vue

### ✅ T3.1 — Items dessinés jusqu'au bord réel de la vue

- Objectif : D4.
- Fichiers : `CasaEngine.Editor/Controls/Timeline/TimelineViewport.cs`.
- Étapes :
  1. Écarter un item seulement s'il est entièrement hors de la vue (bords de l'élément), pas de la zone du temps.
  2. Vérifier que le dessin est coupé par le bord de l'élément.
- Validation : build ; tests ; capture de l'éditeur pendant la lecture.
- Commit : `fix(editor): draw the timeline items up to the edge of the view`
- Validation faite (2026-12-12) : `TimelineViewport` écarte un item (et un trait de la grille) seulement s'il est hors des bords de l'élément, coupé par `ClipToBounds` ; capture pendant la lecture automatique : les items qui commencent au curseur sont dessinés jusqu'au bord droit et coupés par lui ; build 0 erreur ; tests complets 11764 réussis, 1 échec hors périmètre (`CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, test d'allocation de la physique, qui passe seul trois fois de suite).

---

## Phase 4 — Vérification

### ✅ T4.1 — Mesure finale et vérification indépendante

- Objectif : prouver le gain et la non-régression.
- Étapes : mesure avec la sonde (chronos non committés) ; vérification indépendante (`verifier`) ; mise à jour de la doc de la timeline si elle décrit la reconstruction.
- Validation : mesure notée sous la tâche ; verdict du vérificateur.
- Commit : `docs(plan): record the verification of the cutscene timeline performance`
- Validation faite (2026-12-12) :
  - Mesure (sonde non committée, cutscene de 1367 items, lecture automatique, code de T2.1 ; T3.1 ne touche que le tri des items au dessin) : avant, une reconstruction par mesure de durée, 105 ms en moyenne, 157 ms au plus, en rafales de 300 à 500 ms ; après, 25 mesures, toutes en mise à jour des temps, 3,2 à 4,7 ms, aucune reconstruction pendant la lecture. La première construction à l'ouverture reste à 85 ms (création de l'en-tête).
  - Vérificateur indépendant (`verifier`, opus) : CONFIRMED sur les six points (table des parents et règles identiques sur 169 118 cas aléatoires ; place des labels identique bit à bit à l'ancienne boucle sur 400 000 cas ; temps écrits seulement par `ApplyTimes` ; en-tête gardé sans état périmé ; tri au bord de la vue ; aucune allocation par frame ajoutée) ; build 0 erreur ; tests Cutscene et Timeline 2119 réussis.
  - Remarques P4 du vérificateur, reportées sans correction : `HasSameRows` ne compare pas le genre de la rangée (aucun cas trouvé où il change seul) ; les pistes, gardées quand leurs libellés ne changent pas, gardent aussi la piste sélectionnée après un rechargement du document ; `Array.Sort` avec un `IComparer<int>` peut allouer un délégué à chaque calcul (hors frame, seulement à une mesure ou une reconstruction).

---

## Phase 5 — Durée calculée des déplacements de sprite (D6)

Constat (T4.1, sonde temporaire) : pendant la lecture, chaque `MoveSprite` est dessiné en barre estimée de 1 s, puis s'allonge d'un coup à sa durée mesurée (5,333 s pour `intro-slot-00`, début 12,508 s, mesure reçue à 17,85 s) quand le déplacement finit : la barre « apparaît » derrière la tête de lecture. Le comportement existait avant ce chantier (projection inchangée sur la branche). Les 131 `ShowSprite` de la cutscene de mesure donnent tous x, y.

### ✅ T5.1 — La projection calcule la durée d'un `MoveSprite` par la distance

- Objectif : D6.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneTimelineProjection.cs`, `CutsceneTimelineLayout.cs` ; tests de la projection et du panneau (la doc de l'éditeur, qui cite l'ADR, va avec T5.2).
- Étapes :
  1. Après le placement, parcourir par sprite, dans l'ordre des débuts (puis de l'arbre), les `ShowSprite`, `HideSprite` et `MoveSprite` : position connue après un `ShowSprite` avec x, y ; un `MoveSprite` part de la position courante, dure distance / vitesse, et s'arrête au début de l'action suivante du même sprite (position interpolée) ; une position inconnue reste inconnue jusqu'au prochain `ShowSprite` avec x, y.
  2. Un `MoveSprite` non mesuré dont la durée est calculée devient une barre pleine (non estimée), un repère si la distance est nulle ; sinon il garde 1 s estimée.
  3. Calcul fait avant la durée totale de la projection.
- Validation : build ; tests (position connue, inconnue, coupure, distance nulle, mesure prioritaire) ; sonde temporaire pendant la lecture : la durée calculée égale la mesure, la mise à jour reste « temps seulement ».
- Commit : `feat(editor): compute the duration of a sprite move on the cutscene timeline from its distance`
- Validation faite (2026-12-12) : `ComputeSpriteMoves` en fin de projection (`Shape` et `IsEstimated` de `CutsceneTimelineItem` deviennent modifiables dans l'assembly) ; tests : position connue, déplacement coupé (position interpolée), position inconnue, distance nulle (repère), mesure prioritaire, branches parallèles dans l'ordre des débuts ; l'exemple `loop.cutscene` donne 130 / 120 s au lieu de 1 s estimée ; la fausse mesure du test du panneau raccourcit les barres de 0,05 s au lieu de les allonger de 0,25 s, ce qui faisait déborder le `MoveSprite` calculé sur le `TintSprite` suivant (changement de structure, reconstruction normale) ; build 0 erreur ; tests complets 11769 réussis, 1 échec hors périmètre (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, déjà connu). Sonde temporaire pendant la lecture : les 24 `MoveSprite` mesurés avaient déjà leur durée calculée, égale à la mesure (5,3333 s) ; les 25 mesures sont des mises à jour des temps seulement ; plus aucune barre ne s'allonge derrière la tête de lecture.
- Vérification indépendante (`verifier`, opus) : REFUTED, une P2 corrigée. Un `MoveSprite` dans un `Repeat` qui boucle n'était pas coupé par le tour suivant (10 s au lieu de 2 s, marqué exact) et la position après le `Repeat` était fausse. Correction (`fix(editor): cut a sprite move by the next lap of its repeat on the cutscene timeline`) : chaque action de sprite retient le `Repeat` à plusieurs tours le plus proche ; quand toutes les actions d'un sprite sont dans le même `Repeat`, non imbriqué dans un autre qui boucle, le tour suivant est ajouté, décalé d'un tour et non dessiné, pour couper les déplacements du premier tour ; un sprite dont les actions sont dedans et dehors, ou dans plusieurs `Repeat`, garde l'estimation ; un `Repeat` d'un seul tour ne compte pas. Tests ajoutés (boucle sans fin, ×3, actions avant et après, un seul tour) ; tests Cutscene et Timeline 2128 réussis. Sonde pendant la lecture : 126 `MoveSprite` calculés, 0 estimé ; 25 mesures, toutes en mise à jour des temps, aucune durée changée de plus de 0,1 ms.
- Remarques du vérificateur reportées : P3, préexistante, la mesure d'un `MoveSprite` coupé par un autre `MoveSprite` du même sprite dure jusqu'à la fin du second (`CutscenePreviewSession.UpdateMoveTracks` attend `IsMoving` faux) et remplace la durée calculée, juste ; P4, l'aimantation ignore encore la fin d'une barre de `MoveSprite` calculée (`CutsceneTimelineSnap.HasNoMeasureYet`, même limite qu'un `PlayClip` calculé) ; P4, un rôle et un nom désignant le même sprite sont suivis séparément.
- Vérification de clôture (`verifier`, opus) : CONFIRMED (les deux entrées du constat donnent 2 s calculées, puis l'estimation pour le cas mixte ; 14 cas de régression bornée conformes ; tests Cutscene et Timeline 2128 réussis). Remarques P4 reportées : un `Repeat` sans `count` (refusé par le validateur) est lu comme un tour ; un déplacement coupé par le tour suivant n'hérite pas de l'estimation d'une durée du tour (par exemple `WaitFrames`).

### ✅ T5.2 — ADR de la durée calculée des déplacements de sprite

- Objectif : D6.
- Fichiers : `docs/decisions/0311-…md`, `docs/decisions/README.md`, `docs/editor/cutscene-editor.md`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record the computed duration of sprite moves on the cutscene timeline`
- Validation faite (2026-12-12) : ADR-0311 écrite et indexée ; `docs/editor/cutscene-editor.md` décrit la durée calculée, la règle des `Repeat` et cite l'ADR ; `bash Tools/check-docs.sh --strict` 0 violation.

### ✅ T5.3 — La mesure d'un `MoveSprite` coupé s'arrête à l'action qui le coupe

- Objectif : demandé par l'auteur le 2026-12-12 (« C'est possible de calculer le bon temps ? », puis « Oui »). La mesure suit la règle de D6 : un `MoveSprite` coupé par un autre `MoveSprite` du même sprite était mesuré jusqu'à la fin du second (`UpdateMoveTracks` attend `IsMoving` faux) et sa barre s'allongeait après une lecture.
- Fichiers : `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` ; `docs/editor/cutscene-editor.md` ; ADR-0311 (conséquences).
- Étapes : dans `OnActionStarted`, un `ShowSprite`, `HideSprite` ou `MoveSprite` clôt le suivi du déplacement en cours de son sprite à son instant de début, avant de suivre un nouveau déplacement.
- Validation : build ; tests ; lecture dans l'éditeur d'une copie temporaire de `SpriteCutsceneSample` (hors dépôt) où un déplacement est coupé par un autre.
- Commit : `fix(editor): end the measure of a sprite move when the next action of its sprite starts`
- Validation faite (2026-12-12) : la session de prévisualisation n'a pas de test unitaire (elle demande un monde qui tourne) ; copie temporaire de `loop.cutscene` avec `MoveSprite orb-left` coupé à 0,5 s par un second `MoveSprite` : mesure 0,5000 s, égale au calcul (avant : jusqu'à la fin du second, environ 1,30 s) ; le second, calculé 0,7960 s, est mesuré 0,8000 s (pas d'une frame) ; build 0 erreur ; tests complets 11774 réussis.

### ✅ T5.4 — Position de départ lue dans le monde de prévisualisation

- Objectif : demandé par l'auteur le 2026-12-12 (« Oui, les deux »). Un sprite que la cutscene ne place pas (aucun `ShowSprite` avec x, y avant son déplacement) part de sa position dans le monde de prévisualisation.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/` (délégué de recherche de position, surcharge de `CutsceneTimelineProjection.Build`) ; `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` (relevé des positions juste après la reconstruction du monde depuis son asset, l'état au temps 0 d'une lecture depuis le début) ; `CutsceneTimelinePanel.cs` (passe la recherche à la projection) ; tests.
- Étapes : relevé des positions des entités du monde dont la racine est un `StaticSpriteComponent`, par nom exact, la première d'un nom ; un rôle `$nom` n'est pas résolu ; sans monde, la position reste inconnue.
- Validation : build ; tests (projection avec recherche ; sans recherche) ; lecture dans l'éditeur.
- Commit : `feat(editor): start a sprite move of the cutscene timeline from the position of the sprite in the preview world`

### ✅ T5.5 — Les tours des `Repeat` déroulés dans le temps

- Objectif : demandé par l'auteur le 2026-12-12 (« Oui, les deux »). Un sprite dont les actions sont dans un `Repeat` et en dehors, ou dans plusieurs `Repeat`, a ses déplacements calculés.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneTimelineProjection.cs` ; tests.
- Étapes : chaque action de sprite retient la chaîne des `Repeat` à plusieurs tours qui la contiennent ; ses occurrences sont ses débuts décalés de chaque combinaison de tours, jusqu'à un horizon de temps ; à instant égal, le tour le plus ancien passe d'abord, puis l'ordre de l'arbre ; la simulation donne la durée des seules occurrences du premier tour, celles qui sont dessinées et mesurées ; l'horizon double tant qu'un déplacement dessiné n'est ni arrivé ni coupé avant lui et que des occurrences restent au-delà ; au-delà d'un plafond d'occurrences, ou pour un tour de durée nulle, le déplacement garde l'estimation.
- Validation : build ; tests (dedans et dehors, imbriqués, plafond) ; sonde pendant la lecture de l'intro.
- Commit : `feat(editor): follow the laps of repeats in time for the sprite moves of the cutscene timeline`
- Validation faite (2026-12-12), T5.4 et T5.5 ensemble : le code des deux tâches est dans la même fonction de la projection, elles partagent donc ce commit. Délégué `CutsceneSpritePositionLookup` et surcharge de `Build` à quatre paramètres (ajout, les surcharges existantes restent) ; `CutscenePreviewSession.SpritePositions` relève les positions juste après `TryLoadWorld` et les oublie quand le monde est vidé. Chaque action de sprite retient la chaîne des `Repeat` à plusieurs tours ; ses occurrences sont déroulées jusqu'à un horizon (premier début + un tour de chaque `Repeat`, doublé tant qu'un déplacement dessiné court encore à l'horizon, 16 fois au plus), avec un plafond de 100 000 occurrences par sprite ; un tour de durée nulle garde l'estimation. Tests : position du monde (rôle non résolu, nom inconnu, sans recherche), après un `Repeat` (2 s depuis x = 20), branche parallèle coupée par le deuxième tour d'un `Repeat`, `Repeat` imbriqués, tour de durée nulle ; le test « dedans et après un `Repeat` garde l'estimation » devient « part de là où le dernier tour l'a arrêté ». Tests Cutscene et Timeline 2132 réussis ; tests complets 11776 réussis, 2 échecs hors périmètre (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` et `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, tests d'allocation qui passent seuls deux fois de suite). Éditeur : copie temporaire de `SpriteCutsceneSample` sans x, y au `ShowSprite` d'`orb-left` : calculé 1,0833 s depuis le monde, mesuré 1,0833 s, aucun estimé ; intro : 126 `MoveSprite` calculés, 25 mesures en mise à jour des temps, aucune durée changée.
- Vérification indépendante (`verifier`, opus) : REFUTED, trois P2 corrigées (`fix(editor): order the sprite actions of the cutscene timeline as the flow reaches them`) :
  - F3 : le panneau ne passait pas `SpritePositions` à la projection (la modification avait été effacée par le `git checkout` qui retirait la sonde ; la validation dans l'éditeur avait été faite avant) ; les deux appels du panneau et les deux de `CutsceneAssetInspectorPanel` la passent.
  - F1 : à instant égal, « moins de tours d'abord » plaçait l'action qui suit un `Repeat` avant son dernier tour ; l'ordre est maintenant celui du déroulement : numéro de placement de chaque `Repeat` et son tour, de l'extérieur vers l'intérieur, puis celui de l'action.
  - F2 : une action placée après un `Repeat` sans fin (dans une `Sequence`, ou après un `Parallel` dont une branche ne finit pas) ne s'exécute jamais ; elle est ignorée par le calcul et garde l'estimation ; un `Repeat` dont le tour ne finit pas ne joue qu'un tour.
  - Tests ajoutés (action juste après le dernier tour, avec et sans `ShowSprite` ; action après un `Parallel` qui ne finit pas) ; tests complets 11781 réussis ; éditeur : sample sans x, y pour `orb-left` calculé depuis le monde et inchangé à la mesure, intro 126 calculés, 25 mises à jour des temps.

### ✅ T5.6 — ADR-0311 et doc mises à jour

- Fichiers : ADR-0311, `docs/editor/cutscene-editor.md`.
- Validation : `bash Tools/check-docs.sh --strict` ; vérification indépendante (`verifier`).
- Commit : `docs(decisions): record the world position and the repeat laps of computed sprite moves`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| — | Aucun à l'écriture du plan. | — |

## Hors périmètre

- La marge de suivi de la tête de lecture (`PlayheadFollowMargin`) et la façon de suivre (défilement continu) ne changent pas.
- Les deux pics de layout MGUI de 240 à 830 ms observés à l'ouverture d'une cutscene ne sont pas traités ici.
- Aucun changement du format des cutscenes ni du runtime.
- Validation faite (2026-12-12) : ADR-0311 (position de départ lue dans le monde de prévisualisation, tours des `Repeat` déroulés, ordre du déroulement à instant égal, actions après un `Repeat` sans fin jamais exécutées) et `docs/editor/cutscene-editor.md` mis à jour ; `bash Tools/check-docs.sh --strict` : 0 violation ; vérification de clôture (`verifier`, opus) : CONFIRMED, 23 cas, aucun défaut.

## Intégration

- 2026-12-12 : `main` porte déjà une ADR-0307 et une ADR-0308 (aperçus d'assets, inspecteur). Les ADR de ce plan sont renumérotées ADR-0310 (temps à part de la structure) et ADR-0311 (durée calculée d'un `MoveSprite`) avant la fusion dans `main`, accord de l'auteur du 2026-12-12 pour fusionner et pousser.
