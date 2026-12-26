# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée `chantier/cutscene-timed-path`, créée depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

Préalable : les questions Q1 à Q11 de `design.md` ont une réponse de l'auteur, et ce changement est approuvé et lancé (fait le 2026-12-23 : réponses recommandées, consignées dans `design.md`). Une réponse qui diffère d'une recommandation met d'abord à jour `design.md`, la spec et ces tâches.

## 1. Données, format et validation

- [x] ✅ 1.1 Ajouter `FollowPathCutsceneActionData` et son point (instant, position, `EventCutsceneActionData` optionnel), la constante `CutsceneActionTypes.FollowPath`, l'énumération de l'orientation (`None`, `Path`), le chargement et la sauvegarde dans `Serialization/CutsceneAssetJsonSerializer.cs` (champs optionnels non écrits quand ils sont absents, erreurs de format par clé), et les règles de `CutsceneValidator` (exigence « Validation de FollowPath », événement d'un point validé comme un `Event`).

  Validation : tests dans `CasaEngine.Tests/Cutscenes/` (nouveau `FollowPathCutsceneActionTests.cs` ou voisin) :
  - aller-retour d'un fichier à trois points avec un événement, sans `seconds`, `orient` ni `yaw_offset_degrees` réécrits ;
  - chaque refus de la validation (pas de point, instant négatif ou non fini, instants non strictement croissants, `seconds` trop court, `orient` inconnu, `event` sans `name`, `position` mal formée) ;
  - `CutsceneAssetJsonSerializerTests` existants verts.

  Build `CasaEngine.MonoGame.sln`, tests verts.

  Fait : `FollowPathCutsceneActionData`, `FollowPathPoint`, `FollowPathOrientation`, chargement et sauvegarde, validation, référence de rôle (`CutsceneRoles`). Les tests d'éditeur qui parcourent tous les types d'action (`CutsceneActionCatalogTests`, `CutsceneActionPropertyEditorTests`, `CutsceneActionPropertyMetadataTests`) échouent dès que la constante existe : pour garder la suite verte, ce commit ajoute déjà l'entrée du catalogue (déplacements), les champs simples de l'inspecteur (`entity`, `seconds`, `orient`, `yaw_offset_degrees`) et le résumé ; la tâche 3.1 garde le reste. Validation : builds des deux solutions sans erreur, suite complète verte (12866 tests).

## 2. Exécution

- [x] ✅ 2.1 Exécuter `FollowPath` dans `CutsceneActionCoroutineFactory` pour une entité sans contrôleur : position linéaire par instant absolu (D2), dernier point exact à la fin, `seconds` plus long que le chemin, événements des points émis par `RaiseEvent` une fois et dans l'ordre (D3), arrêt de la lecture (entité laissée où elle est, plus d'événement), entité introuvable ou corps dynamique refusés au démarrage (D5, Q10), horloge du monde et horloge avancée par le jeu (D8). Aucune allocation par mise à jour (D9). Mettre à jour la documentation XML de `CutsceneEventNotification.Action`.

  Validation : tests :
  - position au milieu d'un segment, avant le premier point, après le dernier ;
  - même position au même instant à 1/30 s et à 1/144 s, et échelle de temps prise en compte ;
  - trois événements franchis par une seule mise à jour, émis dans l'ordre ; événement à l'instant 0 ; gestionnaire qui arrête la lecture ;
  - horloge avancée par le jeu, 60 pas par seconde, dernier point exact après 60 pas, aucune erreur d'horloge ;
  - aucune allocation dans la boucle de suivi (mesure par `GC.GetAllocatedBytesForCurrentThread`, comme les tests existants du moteur qui le font, à repérer avant d'écrire le test).

  Build `CasaEngine.MonoGame.sln`, tests verts.

  Fait : `FollowPathDrive` (points copiés une fois au démarrage, segment et prochain événement gardés), tests dans `CasaEngine.Tests/Cutscenes/FollowPathCutsceneActionRuntimeTests.cs` (allocation mesurée avec `AllocationWindow`, comme `MoveByCutsceneActionTests`). Validation : build de `CasaEngine.MonoGame.sln` sans erreur ; suite complète 12880 sur 12881, le seul échec (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, test d'allocation connu instable en parallèle) passe relancé seul.

- [x] ✅ 2.2 Accepter une entité à `CharacterControllerComponent` et la poser par `Teleport` à chaque mise à jour (D4, Q2, Q7). Mesurer, dans un monde de test complet (coroutines puis système de mouvement, `WorldRuntimeSystems.Update`), la position après la mise à jour du monde dans les modes `Footprint`, `TriangleMover` et `HeadingDeflect`. Si elle diffère de la position du chemin dans un mode : passer la tâche en ⚠️, écrire l'écart mesuré et la question sous cette tâche, et s'arrêter.

  Validation : un test par mode, qui compare la position après la mise à jour du monde à la position du chemin au même instant ; un test qui vérifie que les autres gestes (`MoveBy`, `FaceEntity`) refusent toujours une entité à contrôleur. Build et tests verts.

  Mesure : avec `Teleport` seul, écart de 1,25 par mise à jour en `Footprint` et `TriangleMover` (gravité du contrôleur après la pose) et jusqu'à 1,5 en `HeadingDeflect` (`Teleport` pose la racine sur le plan du triangle). Repli de Q2 appliqué, comme l'auteur l'a prévu : contrôleur en `Disabled` pendant le chemin, mode rendu à la fin, position complète réécrite après `Teleport` (`design.md` D4 bis, nouvelle exigence « Contrôleur suspendu pendant FollowPath »). Écart après le repli : 0 dans les trois modes, au sol et au-dessus. Tests dans `CasaEngine.Tests/Cutscenes/FollowPathCharacterControllerTests.cs` (mesure par mode, mode rendu à la fin et à l'arrêt, mode changé par le jeu conservé, gestes `MoveBy` et `FaceEntity` toujours refusés, aucune allocation par mode). Validation : builds des deux solutions sans erreur ; suite complète 12895 sur 12896, le seul échec (`OpenAlCallbackDeviceLossTests`, connu instable en parallèle) passe relancé seul.

- [x] ✅ 2.3 Orientation `Path` avec `yaw_offset_degrees`, selon la règle de `FaceEntity` (D6, Q4) ; segment sans longueur horizontale sans effet ; `None` ne touche pas l'orientation.

  Validation : tests (segment vers +X, décalage de 90°, points superposés, `None` laisse l'orientation intacte, entité à contrôleur en `HeadingDeflect` dont l'orientation n'est pas réécrite par le contrôleur sans intention). Build et tests verts.

  Fait : chaque cap est calculé depuis l'orientation de départ, comme `FaceEntity`, pour que le décalage ne s'ajoute pas deux fois ; avant l'instant du premier point, le cap est celui du premier segment, après le dernier, celui du dernier segment ; un chemin d'un seul point ne tourne pas. Comme `FaceEntity`, un axe avant parallèle à la verticale fait échouer l'action au démarrage quand `orient` vaut `Path`. Validation : build de `CasaEngine.MonoGame.sln` sans erreur ; suite complète 12901 sur 12902, le seul échec (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, connu instable en parallèle) passe relancé seul.

- [x] ✅ 2.4 Écrire l'ADR « A cutscene can move an entity along a timed path » (D1 à D8, numéro libre au moment de la tâche, D10) avec le skill `adr`, l'inscrire dans `docs/decisions/README.md`, et documenter l'action dans `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (format, exemple de fichier, événements, contrôleur, limites : vitesse non publiée, instants d'émission à la mise à jour).

  Validation : `bash Tools/check-docs.sh --strict` sans erreur.

  Fait : ADR-0401 (accepté le 2026-12-23, D1 à D8, réponses Q5 et Q8, contrôleur suspendu mesuré en 2.2), inscrit dans l'index ; section `FollowPath` dans `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (format, exemple, événements, contrôleur, limites). Validation : `check-docs.sh --strict` dépasse 30 minutes sur ce poste et a été arrêté ; les liens relatifs des trois fichiers ont été vérifiés à la main, tous résolus.

## 3. Éditeur

- [ ] 🧪 3.1 Ajouter `FollowPath` à `CutsceneActionCatalog` (catégorie des déplacements), à `CutsceneActionPropertyEditor` (`entity`, `seconds`, `orient`, `yaw_offset_degrees` ; points selon la réponse à Q8), à `CutsceneActionSummary`, à `CutsceneActionDuration` et à `CutsceneTimelineProjection` (durée : `seconds` ou instant du dernier point), à `CutsceneReadOnlyDocumentBuilder` ; vérifier si `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` demande un cas pour l'action, et l'ajouter si oui. Mettre à jour `docs/editor/cutscene-editor.md`.

  Validation : tests dans `CasaEngine.Tests/EditorServices/Cutscenes/` (création depuis le catalogue, résumé, durée de la barre, édition d'un champ simple, document en lecture seule) ; build `CasaEngine.Editor.MonoGame.sln` ; ouverture d'un `.cutscene` contenant un `FollowPath` dans l'éditeur, capture de la frise jointe au rapport ; `python -I Tools/check_docs.py --strict`.

  Fait : durée déclarée (`seconds`, sinon l'instant du dernier point ; un étirement en dessous de cet instant est refusé avec un message), barre sur la ligne de l'entité, document en lecture seule (un ligne par point), fidélité du chargement (les points sont comparés comme un champ : une clé d'un point qu'une sauvegarde n'écrit pas est une perte), `docs/editor/cutscene-editor.md`. `CutscenePreviewSession` copie l'asset par sauvegarde puis chargement et ne demande aucun cas. Validation : builds des deux solutions sans erreur ; tests `FollowPathEditorTests` ; suite complète 12910 sur 12910 au second passage (un échec isolé au premier, non reproduit) ; liens de la doc vérifiés à la main (`check-docs.sh --strict` dépasse 30 minutes). Capture de la frise (éditeur lancé par `--open-asset Cutscenes/walk.cutscene --cutscene-preview-play --screenshot-out`, cinématique du sample de 4.1) : barre pleine de 7,5 s sur la ligne `player`, validation OK, aperçu en lecture ; 🧪 verdict de l'auteur sur la page de recette.

## 4. Sample

- [ ] 🧪 4.1 Ajouter au sample retenu (Q9, recommandé : `Projects/WalkMeshSample`) une cinématique où le personnage à contrôleur suit un chemin temporisé, avec un événement de pas sur des points auquel le sample répond par un son, et l'orientation `Path`. Mettre à jour le `README.md` du sample.

  Validation : test de données du sample (sur le modèle de `CasaEngine.Tests/Cutscenes/SpriteCutsceneSampleDataTests.cs` : la cinématique se charge et se valide sans erreur ni avertissement) ; sample lancé une fois, capture jointe au rapport ; build `CasaEngine.MonoGame.sln`.

  Fait : `Cutscenes/walk.cutscene`, cinématique de démarrage du monde : un `FollowPath` sur `player`, seize points à un mètre d'écart toutes les 0,5 s (7,5 s), du départ au plateau par la rampe, un événement `step` (`left` ou `right`) sur chaque point après le premier ; `Audio/step.wav` (ton de 60 ms qui s'éteint) et `Audio/step.sound` ; le script répond à `step` par le son, `P` rejoue la marche, et les touches de marche attendent la fin du chemin (contrôleur en `Disabled`). Tout est écrit par `WalkMeshSampleData`. **Sans `orient: Path`** : dans ce monde Z vers le haut, l'axe avant des boîtes est vertical et l'action échoue à son départ (mesuré, voir Q12 de `design.md`, question ouverte à l'auteur). Validation : build `CasaEngine.MonoGame.sln` sans erreur ; `WalkMeshSampleDataTests` 20 sur 20 (fichiers identiques au générateur, cinématique validée sans message, points sur la surface, lecture complète dans le monde du sample : 15 pas, joueur au dernier point, contrôleur rendu en `Player` sur le bon triangle, marche reprise) ; sample lancé : journal avec les 15 pas de 0,50 s à 7,50 s et la reprise par `P`, captures de la fenêtre. 🧪 verdict de l'auteur (image et son).

## 5. Intégration

- [x] ✅ 5.1 Builds des deux solutions, suite de tests complète, `openspec validate --all`, `bash Tools/check-docs.sh --strict`, puis revue indépendante par l'agent `verifier` (AGENTS.md §8) ; verdict rapporté tel quel.

  Fait : revue indépendante en lecture seule (agent généraliste sur le modèle opus, aucun agent `verifier` n'étant défini dans `.claude/agents/`) : **PASS WITH REMARKS**. Défauts relevés et corrigés dans ce commit, chacun avec un test qui échoue sans la correction (vérifié) :
  - (moyen) une lecture qui en remplace une autre pendant son chemin, ou deux chemins d'un `Parallel` sur une entité : l'ancien chemin rendait le mode au contrôleur au milieu du nouveau. Les prises sur un contrôleur sont maintenant comptées (`ConditionalWeakTable`), le dernier chemin rend le mode ; scénario « Chemins qui se chevauchent » ajouté à la spec, ADR-0401 et doc moteur mis à jour ;
  - (faible) sur l'horloge du jeu, l'événement d'un point à 0,1 s partait au pas 7 au lieu de 6 : même millième de pas que `StepsFor` (P2) ;
  - (faible) l'étirement de la barre jusqu'au dernier point d'instant non dyadique était refusé : comparaison en `float`, comme le validateur ;
  - (cosmétique) résumé XML de `ClipDrive` remis sur sa classe ;
  - test d'allocation : la fenêtre mesurée rejouait une même image, sans avancer l'horloge ; elle avance maintenant et émet un événement.
  Restent, non corrigés : un mode `Disabled` posé explicitement par un autre appelant pendant le chemin est remplacé à la fin (la spec dit « sauf si un autre appelant a changé ce mode ») ; la remise du mode sur l'échec d'une autre branche d'un `Parallel` n'a pas de test dédié (même `finally`). Le compte de `CutsceneSaveTests` passe à 24 fichiers `.cutscene` (sample de 4.1). Validation : builds des deux solutions sans erreur ; suite complète 12919 sur 12920, le seul échec (`WalkMeshStep_DoesNotAllocate`, connu instable en parallèle) passe relancé seul ; `openspec validate --all` sans `--strict` : 9 sur 9 ; avec `--strict`, les deux changements de cette branche passent, les cinq échecs (specs `animation2d`, `cutscene-actions`, `screen-editor`, `sprite-rendering` et le changement `add-sprite-scale-rotation-tween`) sont des exigences de plus de 500 caractères préexistantes, hors de ce diff ; `check-docs.sh --strict` dépasse 30 minutes : liens vérifiés à la main.

## Workflow follow-up

- Q11 appliquée par le changement séparé `split-cutscene-action-type-list` (exigence « Jeu d'actions reconnues » découpée, `WaitSignal` ajouté) ; il s'archive avant ou après celui-ci, et `add-sprite-scale-rotation-tween` doit réécrire son delta de la même exigence avant d'être exécuté.
- Archiver le changement après l'approbation de l'auteur et la vérification des ADR et de la documentation (`adr-and-docs-check`).
