# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

**Avant de commencer.** Chaque worktree a besoin des sous-modules `MGUI` et `NvgSharp` pour compiler ; ils sont vides dans l'arbre où ce plan a été écrit.

**Builds** : `dotnet build CasaEngine.MonoGame.sln` (moteur) et `dotnet build CasaEngine.Editor.MonoGame.sln` (éditeur).

**Tests** : ciblés, jamais la suite complète avant 6.1 (AGENTS.md §6) : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~CasaEngine.Tests.Splines."`, noté « tests Splines » ci-dessous.

**Documentation.** Les documents des tâches de code sont écrits par le lot F, pour qu'aucun fichier ne soit partagé entre lots parallèles. Chaque tâche de code écrit la doc XML de ses types publics.

## Lots et dépendances

| Tâche | Dépend de | Fichiers possédés |
|---|---|---|
| 1.1 | rien : **peut commencer tout de suite** | `Framework/Splines/Spline.cs`, `SplinePoint.cs`, `SplineLocation.cs`, `SplineEditSession.cs`, énumérations |
| 1.2 | 1.1 | `Spline.cs` (reprise), `Spline.Data.cs`, `SplineChannel.cs`, `SplineRange.cs`, `SplineMarker.cs` |
| 2.1 | 1.1 | `Spline.Evaluation.cs` |
| 2.2 | 2.1 | `Spline.ArcLength.cs` |
| 2.3 | 1.2, 2.1 | `Spline.Splitting.cs` |
| 3.1 | 1.2 | `SplineAsset.cs`, `SplineAssetLoader.cs`, `Constants.cs`, `AssetLoaderRegistry.cs` |
| 3.2 | 3.1 | `CasaEngine.EditorServices/Splines/`, `EditorAssetJsonSerializer.cs`, `AssetPreviewClassifier.cs` |
| 4.1 | 2.1, 3.1 | `SplineComponent.cs` |
| 5.1 | 2.2, 3.2, 4.1 | `CasaEngine.Demos/` |
| 5.2 | rien : **peut commencer tout de suite** | `docs/decisions/` |
| 5.3 | 5.1 | `docs/engine/`, `docs/architecture/`, `docs/documentation-coverage.md`, `docs/images/` |
| 6.1 | tout | aucun |

```text
1.1 ─┬─ 1.2 ─┬─ 3.1 ─┬─ 3.2 ─┐
     │       │       └─ 4.1 ─┤
     │       └─ 2.3          ├─ 5.1 ── 5.3 ── 6.1
     └─ 2.1 ─┬─ 2.2 ─────────┘
             └─ (2.3, 4.1)
5.2 (indépendante) ───────────────────────── 6.1
```

En parallèle : 1.2 et 2.1 ; puis 2.2, 2.3 et 3.1 ; puis 3.2 et 4.1. La tâche 5.2 avance à côté de toutes. Chaque tâche a son propre fichier de tests.

**Ce que chaque étape débloque ailleurs** : 1.2 et 2.1 suffisent pour coder l'outil de `add-viewport-component-handles`, 4.1 pour le brancher. La conversion de `convert-tracks-to-splines` peut commencer après 3.2.

## 1. Données et changements (lot A)

- [x] ✅ 1.1 Créer `Spline` avec ses points, son mode, son état fermé, `Revision`, `Changed`, `BeginEdit` et `SplineEditSession`, `Clone`, `CopyFrom` et `ContentEquals` (design, « Contrat public », décisions 1 et 7). La classe est `partial`. Le calcul des voisins d'un segment y vit, pour être commun à 1.2 et 2.1.

  Validation, `CasaEngine.Tests/Splines/SplineEditingTests.cs` :
  - nombre de segments pour 0, 1, 2 et N points, ouverte et fermée ;
  - une valeur identique ne change pas la révision ; 0 et -0 sont différents ; NaN et l'infini sont refusés sans effet ;
  - les quatre scénarios de session de la spec, plus `Dispose` après `Commit` ;
  - une modification faite depuis `Changed` est refusée ; une exception d'un abonné laisse la courbe cohérente ;
  - une copie n'a ni abonné ni session.

  Build moteur et tests Splines verts.
  Commit : `feat(splines): add the spline curve with revision and edit session`

  > Validation (2026-12-23) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur. Tests Splines : 26 réussis sur 26. Précision au contrat : `Commit` et `Cancel` sur une session déjà fermée lèvent `InvalidOperationException` ; `Dispose` est alors sans effet.

- [x] ✅ 1.2 Ajouter les canaux, les plages et les marqueurs, leur évaluation (`EvaluateChannel`, `IsInRange`), et la règle de déplacement quand les points changent (design, décisions 4 et 5). Étendre `Clone`, `CopyFrom`, `ContentEquals` et l'annulation à ces données.

  Validation, `CasaEngine.Tests/Splines/SplineDataTests.cs` :
  - chaque scénario de la spec sur les canaux, les plages, les marqueurs et les données conservées ;
  - renommage d'un canal (nom vide ou déjà pris refusé) et changement de son interpolation ;
  - insertion et retrait au début, au milieu et à la fin, ouverte et fermée, et ouverture d'une courbe fermée ;
  - annulation d'une session qui a retiré un point : canaux et plages reviennent bit à bit ;
  - `EvaluateChannel` n'alloue rien (`AllocationWindow`).

  Build moteur et tests Splines verts.
  Commit : `feat(splines): add named channels, ranges and markers`

  > Validation (2026-12-23) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur. Tests Splines : 53 réussis sur 53. Précisions : la fin d'un segment et le début du suivant sont le même endroit pour `IsInRange` ; un canal en palier rend la valeur du point d'arrivée à `t = 1` ; une plage qui couvre toute une courbe fermée continue de la couvrir quand un point est inséré ou retiré (la règle seule pouvait la réduire à un point).

## 2. Évaluation (lot B)

- [x] ✅ 2.1 Ajouter `EvaluatePosition`, `EvaluateDerivative` et `TryEvaluateDirection` pour les trois modes. Le mode Catmull-Rom appelle `Vector3.CatmullRom` (design, décisions 2 et 3).

  Validation, `CasaEngine.Tests/Splines/SplineEvaluationTests.cs` :
  - courbe fermée de points irréguliers à grandes coordonnées, échantillonnée à `i / (float)n` : mêmes bits que l'appel direct à MonoGame ;
  - quelques résultats comparés à des bits figés dans le test ;
  - contrôle négatif : un bit changé dans un point fait échouer la comparaison ;
  - bouts d'une courbe ouverte, courbe fermée de 2 points, points confondus (direction refusée) ;
  - dérivée comparée à une différence finie dans les trois modes ;
  - aucune allocation.

  Build moteur et tests Splines verts.
  Commit : `feat(splines): evaluate linear, Catmull-Rom and Bezier segments`

  > Validation (2026-12-23) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur. Tests Splines : 75 réussis sur 75, dont le contrôle négatif d'un bit et trois résultats figés. Précision : la direction est aussi refusée à un point de Bézier dont la tangente est nulle de ce côté.

- [x] ✅ 2.2 Ajouter la longueur d'arc et les conversions entre distance et position (design, décision 6).

  Validation, `CasaEngine.Tests/Splines/SplineArcLengthTests.cs` :
  - longueur exacte d'un tracé linéaire, à la précision du `float` ;
  - écart relatif d'au plus 1e-4 avec 4 096 cordes par segment, en Catmull-Rom et en Bézier ;
  - aller-retour distance, position, distance ; bornes et modulo ;
  - table refaite après une modification ; aucune allocation à révision constante.

  Build moteur et tests Splines verts.
  Commit : `feat(splines): add arc length queries`

  > Validation (2026-12-23) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur. Tests Splines : 161 réussis sur 161. Correction technique : avec une corde par valeur de la table, une courbe de Bézier très tournante du test dépassait la tolérance (1,7e-4). La table garde 64 valeurs par segment, mais chacune est mesurée sur deux cordes, soit 128 cordes par segment ; la tolérance de 1e-4 est alors tenue.

- [x] ✅ 2.3 Ajouter `SplitSegment` et `ComputeSmoothTangents` (design, décision 5).

  Validation, `CasaEngine.Tests/Splines/SplineSplittingTests.cs` :
  - en Bézier et en linéaire, la courbe garde sa forme à une tolérance donnée ;
  - en Catmull-Rom, le nouveau point est exactement la position évaluée ;
  - `ComputeSmoothTangents` puis passage en Bézier redonne la forme Catmull-Rom, à une tolérance donnée ;
  - canaux et plages déplacés selon la règle, segment de jonction compris ;
  - une seule notification par appel.

  Build moteur et tests Splines verts.
  Commit : `feat(splines): split segments and compute smooth tangents`

  > Validation (2026-12-23) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur. Tests Splines : 172 réussis sur 172.

## 3. Asset (lot C)

- [x] ✅ 3.1 Ajouter `SplineAsset`, `SplineAssetLoader`, l'extension `.spline` et son enregistrement dans `AssetLoaderRegistry` (design, « Format `.spline` »).

  Validation, `CasaEngine.Tests/Splines/SplineAssetLoadTests.cs` :
  - l'exemple du design se charge avec toutes ses valeurs ; le fichier minimal prend les valeurs par défaut ;
  - un test par cas d'erreur de la spec, message compris (fichier, élément, champ) ;
  - `1e60`, `NaN` et un nombre écrit entre guillemets sont refusés ;
  - deux `Acquire` rendent la même instance.

  Build moteur et tests Splines verts.
  Commit : `feat(assets): load .spline assets`

  > Validation (2026-12-23) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur. Tests Splines : 119 réussis sur 119, dont 34 cas de champ invalide.

- [x] ✅ 3.2 Écrire l'asset dans `CasaEngine.EditorServices/Splines/EditorSplineAssetJsonWriter.cs`, avec l'écriture exacte des `float` (design, décision 9). Ajouter le cas dans `EditorAssetJsonSerializer` et l'extension dans `AssetPreviewClassifier`.

  Validation, `CasaEngine.Tests/Splines/SplineAssetRoundTripTests.cs` :
  - aller-retour bit à bit de `0x15AE43FD`, -0, la plus petite valeur dénormalisée, `float.MaxValue` et 100 000 motifs finis tirés avec une graine fixe ;
  - contrôle négatif : l'écriture par `Save(Vector3)` échoue sur `0x15AE43FD` ;
  - même texte après chargement et réécriture, et sous la culture `fr-FR` ;
  - enregistrement par `EditorAssetWriterService.SaveAsset`, événement compris ;
  - `.spline` n'est pas ouvert comme du texte (cas ajouté à `AssetPreviewTests`).

  Builds moteur et éditeur, tests Splines et `AssetPreviewTests` verts.
  Commit : `feat(editor): write .spline assets with exact floats`

  > Validation (2026-12-23) : `dotnet build` de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` : 0 erreur. Tests Splines et `AssetPreviewTests` : 211 réussis sur 211, dont 100 008 `float` relus sans aucune différence et le contrôle négatif de `Save(Vector3)`.

## 4. Composant (lot D)

- [x] ✅ 4.1 Ajouter `SplineComponent` (design, décision 10).

  Validation, `CasaEngine.Tests/Splines/SplineComponentTests.cs`, sur le modèle de `StaticModelComponentAssetHandleTests` :
  - chaque scénario de la spec sur le placement, les changements relayés et la courbe propre à une instance ;
  - le handle est rendu à `Detach`, et l'asset ne garde aucun abonné ;
  - changement de `SplineAssetId` dans un monde, asset introuvable (une seule erreur), identifiant vide ;
  - copie du composant et aller-retour par `EditorEntityJsonSerializer` ;
  - la boîte contient la courbe échantillonnée, y compris là où elle dépasse ses points ;
  - `EntityDetailsPanel.BuildAddableComponentTypes` propose « Spline ».

  Builds moteur et éditeur, tests Splines verts.
  Commit : `feat(scene): add SplineComponent`

  > Validation (2026-12-23) : `dotnet build` de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` : 0 erreur. Tests Splines : 133 réussis sur 133. Précisions : la première courbe reçue à l'entrée dans un monde est signalée comme un remplacement (`Committed`) ; à `Detach` la révision augmente mais aucun événement n'est levé ; sans courbe, `EvaluateWorldPosition` lève `InvalidOperationException` et `TryEvaluateWorldDirection` rend `false`.

## 5. Démo et documentation (lots E et F)

- [ ] 🧪 5.1 Ajouter `SplineDemo` à `CasaEngine.Demos`, enregistrée en dernier pour ne déplacer aucun index. Le fichier est `Content/Splines/demo.spline`, copié par le `.csproj`. La démo montre :
  - une courbe fermée tracée en lignes, avec une plage d'une autre couleur et des marqueurs ;
  - un cube qui la suit à vitesse constante, en unités par seconde, et dont la taille suit un canal ;
  - une action maintenue qui déplace un point dans une session : la ligne suit tout de suite, les bornes posées le long de la courbe ne sont replacées qu'à la validation ; une seconde action annule.

  La démo utilise `RuntimeSpline` avec une copie, comme le guide le recommande. Les deux actions vont dans `Content/demos-input.buttonsMapping`.

  Validation : `CasaEngine.Tests/Splines/SplineDemoDataTests.cs` (le fichier se charge et se réécrit à l'identique), `DemoInputConfigurationTests` et `DemoMainMenuTests` verts. Build moteur. Démo lancée, observations notées ici. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.
  Commit : `feat(demos): add the spline demo`

  > Validation (2026-12-23) : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur. Tests Splines, `DemoInputConfigurationTests` et `DemoMainMenuTests` : 199 réussis sur 199. Démo lancée quatre fois avec capture, code de sortie 0, aucune erreur ni alerte dans `log.txt`. Observé sur les captures : la courbe, la plage orange, les deux marqueurs et le cube qui change de taille ; pendant le geste, la ligne suit le point et les bornes restent sur l'ancien tracé ; après validation, les bornes sont sur le nouveau tracé ; après annulation, le point revient à (5 ; 1 ; -4,5) et le tracé est celui du départ. Les gestes ont été joués par la variable `CASAENGINE_SPLINE_DEMO_SAMPLE` (`hold`, `commit`, `cancel`), ajoutée à la démo comme dans les autres. Reste à faire : l'auteur essaie Espace et C (ou A et X) et regarde le cube avancer.

- [x] ✅ 5.2 Écrire ADR-0404 (modèle de données, marqueurs, format, écriture exacte des `float`) et ADR-0405 (révision, session d'édition, instance partagée et `RuntimeSpline`), avec le skill `adr`. Statut `Proposed`. Mettre à jour `docs/decisions/README.md`.

  Validation : `bash Tools/check-docs.sh --strict` sans violation sur les fichiers touchés.
  Commit : `docs(decisions): record the spline model and its change notification`

  > Validation (2026-12-23) : ADR-0404 et ADR-0405 ecrits (Proposed) et indexes. `bash Tools/check-docs.sh --strict` a ete lance sur tout l'arbre puis avec `--only` : arrete dans les deux cas sans resultat (plus de 30 min et 500 s, chaque processus lance coute environ 1,5 s sur la machine chargee). Les memes controles (index, liens, chemins cites, en-tetes, ligne Verification) refaits en un seul processus Python : aucune violation dans les ADR et leur index ; 20 violations ailleurs, toutes des documents encore a ecrire (5.3 et trois autres changements proposes) sauf un lien casse anterieur dans `docs/tasks/bound-screens-tasks.md`.

- [ ] 🧪 5.3 Écrire `docs/engine/splines.md` et `docs/architecture/splines.md` avec le skill `documentation-write`. Mettre à jour `docs/engine/assets.md`, `docs/engine/demos-and-samples.md` (nombre de démos compris), les deux index, `docs/images/README.md` et une nouvelle ligne de `docs/documentation-coverage.md`. Le guide couvre :
  - la création par code et par fichier, l'évaluation, la vitesse constante, les données libres ;
  - la règle de scrutation `Revision` et `IsEditing`, et `RuntimeSpline` en jeu ;
  - les limites : `t = 1`, longueur en espace local, forme changée par un partage en Catmull-Rom, un seul thread, clés inconnues perdues à la réécriture.

  Validation : extraits repris de la démo ou des tests, `python -I Tools/check_docs.py --strict` sans violation, verdict de l'agent `doc-verifier` noté ici.
  Commit : `docs(engine): document splines`

  > Validation (2026-12-23) : les deux pages, leurs index, le tableau des images, le suivi de couverture (S35) et la vue d'ensemble sont écrits ; les extraits viennent de `SplineDemo` et des tests cités. Contrôles de `check-docs.sh` refaits en un seul processus Python (le script lui-même est trop lent sur la machine chargée, voir 5.2) : aucune violation sur les fichiers touchés. Constat : 60 démos sont enregistrées, pas 46 ; le nombre est corrigé et les 13 démos absentes des tableaux sont nommées dans les limites de `demos-and-samples.md`. Reste à faire : le verdict de l'agent `doc-verifier`, laissé à l'orchestrateur ; les deux pages restent `incomplete` dans le suivi d'ici là.

## 6. Intégration

- [ ] 🧪 6.1 Validation finale sur l'arbre réuni :
  - les deux builds complets ;
  - la suite complète, par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`), après avoir vérifié qu'aucun autre `testhost` ne tourne ;
  - `openspec validate --all` ;
  - revue indépendante du code (action `independent-review`).

  Validation : sorties et verdict notés ici.
  Commit : `docs(openspec): record the final validation of add-spline-asset`

  > Validation (2026-12-23) : deux builds complets : 0 erreur. Tests ciblés (Splines, `AssetPreviewTests`, tests des démos, `AddComponentListTests`, propriétés sérialisées, `AllocationWindowGuardTests`) : 298 réussis sur 298. `openspec validate --all` : 14 réussis, 0 échec, puis `add-spline-asset --strict` valide après les corrections. `check-docs.sh --strict --only` sur les 13 documents touchés : 0 violation, avant les corrections de la revue ; ensuite, les mêmes contrôles refaits en Python : aucune violation sur ces fichiers. Revue indépendante menée par l'orchestrateur : 7 constats. Les six constats de code ont d'abord eu un test en échec (14 cas), puis ont été corrigés dans `4852a179e` : règle de scrutation (la dernière construction était un aperçu), signe d'un entier `-0`, entier très grand, abonné qui lève une exception, asset sans nom refusé à l'enregistrement, clé en double refusée. Les documents, ADR-0405 et la décision 7 du design sont corrigés dans le commit suivant. Démo relancée quatre fois après les corrections : code 0, aucune erreur. Limite : `SplineAsset.Load(JObject)` ne peut pas retrouver le signe d'un entier `-0`, déjà perdu par Newtonsoft. Reste à faire, par l'orchestrateur : la suite complète par groupes, prête à être lancée, et la relecture des corrections.

## Workflow follow-up

- Recette de `SplineDemo` par l'auteur, puis passage des deux ADR à `Accepted`.
- `openspec archive add-spline-asset` après la fusion.
- À proposer séparément : appliquer l'écriture exacte des `float` aux autres assets (design, Risks).
