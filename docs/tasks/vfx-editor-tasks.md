# Plan agent IA — Éditeur d'effets visuels

Plan approuvé par l'auteur le **2026-12-16** avec les recommandations O1 à O4. L'auteur a lancé **S1** le même jour, puis **S2** et **S3** le **2026-12-18**. S3 est lancé avant la recette de S2, qui reste à faire. Décision d'architecture : [ADR-0364](../decisions/0364-visual-effect-editor-workspace.md), `Proposed`.

## Objectif

Dans l'éditeur, ouvrir un `.vfx` ou un `.particle` donne un aperçu cadré et un espace d'édition à deux vues, **System Overview** et **Preview**. Les éléments ou émetteurs se retrouvent dans le graphe, la hiérarchie et la timeline ; l'Inspector suit la sélection. Les clés sont éditables et annulables ; le transport pilote l'aperçu. Une liaison non résolue ne laisse plus une vue vide sans explication : la vue montre l'effet avec substitution quand cela a un sens, sinon un repère explicite, et les deux surfaces de diagnostic donnent la raison. Une cutscene sans monde lié ni choix mémorisé s'ouvre dans un monde neutre vide.

**Équivalent moderne : Unreal Niagara.** Dans le [Niagara Overview d'Epic](https://dev.epicgames.com/documentation/en-us/unreal-engine/overview-of-niagara-effects-for-unreal-engine), un système contient des émetteurs, dont les modules sont organisés en piles. La [référence UI d'Epic](https://dev.epicgames.com/documentation/en-us/unreal-engine/editor-ui-reference-for-niagara-effects-in-unreal-engine) sépare le *System Overview* (graphe panoramique/zoom et piles compactes), la *Selection* (pile complète ou groupe/module ciblé), le *Preview* en direct, la *Timeline* (émetteurs et bursts) et le panneau *Curves* (valeurs sur la vie d'une particule ou d'un émetteur). CasaEngine reprend cette séparation et cette navigation. La pile est une projection des groupes existants, pas un ordre d'exécution reconfigurable. Les liens ne représentent que la composition système → élément/émetteur ; pas de câblage de données. Le diagnostic commun à Problems et à la vue est un choix CasaEngine, pas une capacité de compilation Niagara transposée.

## État vérifié du dépôt (2026-12-16)

- `git rev-parse refs/heads/main` et `git rev-parse HEAD` : `f3f5a777ed2dc31895fe0309de0ffde254e34832` à la création du worktree ; `git status --short --branch` : arbre dédié propre, aucune modification préexistante à indexer.
- `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:716,1254-1264,1317` : l'échec réel apparaît dans la barre ; Problems examine la validation de l'asset et peut néanmoins annoncer « the effect can play ». `CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs:97-145` : sans entité choisie, la position neutre sert à l'ancre de l'action, pas à une ancre explicite telle que `$target` ; la vue ne crée pas de stand-in (`CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs:62-72,114-123`). `CasaEngine/Framework/Effects/VisualEffectRuntime.cs:509-561,625-685` : l'entité, le descendant et l'os doivent réellement se résoudre. L'échec est déduit du code ; aucun rendu n'a été observé pour ce plan.
- `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:968-994` renvoie un ID ou `0` et une seule chaîne `LastEffectFailure`, reprise par `VisualEffectPreviewPlayback.cs:130-134`. `VisualEffectRuntime.cs:165-169,245-279` abandonne l'effet entier au premier élément invalide ; `TryResolveTarget` est privé. Pour les particules, la graine dépend de l'indice de l'élément (`VisualEffectRuntime.cs:403`).
- `CasaEngine.Editor/GameEditor.cs:1647-1710,1767-1775,2828-2844` : aucun contenu Hierarchy pour VisualEffect, texte d'aide pour Particle, panneaux Timeline seulement pour Animation2D et Cutscene. Les points de reprise sont `CasaEngine.Editor/Controls/CutsceneOutlinerPanel.cs`, `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs`, `CasaEngine.EditorServices/Cutscenes/CutsceneTimelineProjection.cs` et `CasaEngine.Editor/Controls/Timeline/TimelineControl.cs`.
- `.vfx` : lecture au pas ou au temps du monde, `Start(asset, startStep)` ne rejoue le passé qu'en mode à pas ; `StepOnce()` existe (`VisualEffectPreviewPlayback.cs:97-145,218-241`). L'inspecteur utilise `DocumentInspectorHistory` (`VisualEffectAssetInspectorPanel.cs:113`) et les opérations de `VisualEffectAssetEditing`. `.particle` : `ParticlePreviewViewport` expose lecture, pause, arrêt, redémarrage, boucle et vitesse ; `ParticleAssetInspectorPanel` possède déjà l'édition des bursts et l'historique (`ParticleAssetInspectorPanel.cs:576-600,1044`). Le composant permet une avance pilotée par son propriétaire (`CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs:224-269`) et un redémarrage avec la graine de l'asset (`:317-329`).
- `CasaEngine.EditorServices/Cutscenes/CutscenePreviewWorldResolver.cs:52-95,150-172` classe choix mémorisé → démo liée → startup liée → `FirstWorldLoaded` → autres mondes. `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs:1743-1850` sélectionne et mémorise le monde. `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs:267-299,679-720` traite `Guid.Empty` comme aucune preview et reconstruit actuellement l'aperçu à partir d'une copie cataloguée sous `EditorLivePreview` ; `CasaEngine.Editor/Runtime/PreviewWorldDriver.cs:48-74` sait aussi créer et peupler une instance non cataloguée.
- Contrats à préserver : [ADR-0351](../decisions/0351-visual-effect-assets.md) (éléments, pistes et temps `.vfx`), [ADR-0228](../decisions/0228-backfill-particle-system-implementation.md) et [ADR-0356](../decisions/0356-particle-arc-axis-velocity-damping-uniform-size.md) (simulation et données particulaires), [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md) (mondes de démonstration), [ADR-0361](../decisions/0361-visual-effects-target-child-entities.md) et [ADR-0363](../decisions/0363-entity-assets-persist-child-entities.md) (`child_path`, vraie hiérarchie persistée).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'auteur demande un éditeur « comme pour Niagara », avec une partie graphe et une partie visualisation. |
| D2 | L'auteur demande « Monde neutre par défaut » pour l'aperçu d'une cutscene sans monde lié ni choix manuel valable. |
| O1 | Cadrer et mettre en pause sur la première image représentative obtenue avec un préroulage borné ; sinon afficher un repère et un état explicite. Garder Play immédiat à la demande. |
| O2 | Si le stand-in ne fournit pas l'os ou le descendant demandé, autoriser une position neutre signalée uniquement pour le placement spatial. Conserver le stand-in ; ne simuler ni liaison ni maillage lié. Montrer les éléments indépendants uniquement si leurs contraintes restent satisfaites. |
| O3a | Seek reproductible au pas d'aperçu, avec la cadence fixe affichée. En mode temps du monde, ne pas promettre l'identité avec un framerate réel variable. |
| O3b | Timeline en secondes pour les cycles et bursts ; clés de vie sur un axe normalisé dans l'Inspector, sans conversion. |
| O4 | Layout automatique stable, sans persistance ; pan, zoom et cadrage restent propres au document ouvert. |
| D3 | « Mélange alpha par défaut » (2026-12-17) : une piste `opacity` de `bound_meshes` sans piste `blend` applique le mélange alpha sous 1 ; une piste `blend` explicite reste prioritaire. Voir [ADR-0365](../decisions/0365-bound-mesh-opacity-defaults-to-alpha-blending.md). |
| D4 | « Corriger les deux » (2026-12-17) : la molette au-dessus des nombres des préférences et du détail d'un bus audio défile sans éditer la valeur. |

Contraintes du mandat : réutiliser le contrôle Timeline et l'historique de l'éditeur ; conserver le choix manuel `Preview world` ; ne changer aucun format. ADR-0364 pour le chantier d'éditeur, ADR-0365 pour D3.

## Règles d'exécution pour l'agent

- Branche `chantier/vfx-editor` depuis `main` au commit de base ci-dessus. L'accord sur le plan ne lance pas le code : attendre le lancement explicite. Exécuter S1 → S2 → S3 ; une tâche à la fois, chaque tâche dans un commit atomique avec le plan mis à jour. Basculer ⏳ → 🚧 avant de toucher la tâche, puis ✅, 🧪 ou ⚠️ avec une note ; jamais de 🚧 en fin de session. Indexer fichier par fichier, jamais de push ni de fusion sans demande.
- Le vérificateur de **chaque** tâche est Claude Opus 5.5 (Medium), indépendant et d'un autre fournisseur que Copilot. Il contrôle le diff, la preuve et les régressions ; à chaque tranche, noter le verdict et la recette de l'auteur séparément. Si la validation visuelle manque, noter 🧪 ; un défaut bloquant du vérificateur, une preuve manquante ou un choix d'architecture non tranché met la tâche en ⚠️, avec une question, puis arrêt.
- Les fichiers cités sont ceux lus ou vérifiés ; les panneaux, projections, tests et fixtures annoncés comme nouveaux sont créés seulement par la tâche indiquée. Frontière : contrôles MGUI et dialogue avec le viewport dans `CasaEngine.Editor`, opérations et logique pure dans `CasaEngine.EditorServices` si elles appartiennent à cette couche ; aucun lien runtime → éditeur. Pas d'allocation par image introduite dans les chemins chauds, pas de changement dans les sous-modules, pas de nouvel état GPU sans restauration.
- Pas de migration, de clé ni de champ sérialisé ajouté ; pas de changement de comportement runtime ni de contrat public existant, sauf D3 en T1.6 et T1.6a. Si l'une de ces limites empêche un résultat, fournir le contre-exemple et ouvrir O5, sans basculer en silence sur un autre mode. Les données de démonstration peuvent utiliser les formats existants.
- Avant tout commit, relire le diff indexé et contrôler les lignes ajoutées et le sujet du commit pour exclure toute référence externe spécifique au projet. Repli, sans réécriture d'historique : arrêter à la dernière tranche validée ; si une tranche livrée est rejetée, proposer la réversion de ses commits dans l'ordre inverse (y compris documentation et fixtures), sans annuler les tranches antérieures. Le retour ne requiert aucune migration d'assets. Un choix manuel valide mémorisé doit rester lisible avant et après.
- Plan et notes de recette en français ; code, documentation produit, ADR et commits en anglais.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` pour chaque tâche avec du code éditeur ; `dotnet build CasaEngine.MonoGame.sln` et les deux solutions à chaque fin de tranche si le sample ou les frontières partagées sont touchés. À chaque tâche, exécuter les tests ciblés indiqués avec `dotnet test CasaEngine.Tests\CasaEngine.Tests.csproj` et son filtre ; exécuter le projet de tests entier à la fin de chaque tranche. Attendu : zéro régression et conservation des tests de sérialisation `.vfx`/`.particle` et de lecture des cutscenes. `python -I Tools/check_docs.py --strict` pour les documents mis à jour.
- T1.0 crée et vérifie les fixtures sur l'éditeur de base avant les changements visibles. À partir de T1.1, ouvrir les fixtures pertinentes dans l'éditeur compilé et refaire les gestes propres à la tâche. Lancer aussi les démos existantes `EffectAssetDemo` (« Visual effect asset demo ») et `ParticleSystemDemo` selon [les notes de démo](../engine/demos-check-notes.md) : comportement runtime inchangé. La démo runtime d'effets seule ne suffit pas pour l'éditeur : certains de ses assets sont créés à l'exécution, comme documenté dans [Visual effects](../engine/visual-effects.md#demo-and-tests).
- L'auteur valide une recette à chaque tranche. Exiger une capture du viewport et de Problems pour les cas dégradé et bloqué, et une capture ou un relevé de temps pour S2 ; noter la version, l'asset, le monde, le mode de lecture et les résultats. Pas de validation manuelle déclarée faite sur la seule foi d'un test pur.

---

## Phase 1 — S1 : visualisation utilisable et monde neutre

**Livrable autonome :** les documents s'ouvrent avec un aperçu lisible sans réglage de projet, les problèmes de preview sont visibles, et les cutscenes sans liaison ne prennent plus le premier monde du projet.

### ✅ T1.0 — Fixtures et témoin avant modification

- Rôles : Executor Copilot `gpt-6.1-terra` (Medium) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : disposer des assets catalogués et constater le comportement de base avant T1.1 à T1.3.
- Fichiers : `Projects/SkinnedAnimationSample` (catalogue, README et nouvelles fixtures dans ses dossiers d'assets).
- Étapes :
  1. Ajouter un effet composé : un maillage placé par rôle/os avec une piste d'échelle partant de zéro, et un élément de particules indépendant. Réutiliser `Projects/SampleProject/Entities/Box.staticModel` en le copiant et le cataloguant ; réutiliser l'entité existante `Projects/SkinnedAnimationSample/Entities/SoldierHierarchy.entity`, et choisir l'os dans sa pose effectivement chargée. Garder `Projects/SkinnedAnimationSample/Effects/SoldierFade.vfx` comme témoin `bound_meshes` valide avec le vrai stand-in.
  2. Ajouter un `.particle` à deux émetteurs, avec burst et gradient ou courbe de vie ; copier et cataloguer `Projects/SampleProject/Textures/soft_particle.texture` (`2af8c1e7-8d4e-4a87-b146-8b84d888fff2`, référence de `SparkBurst_Additive.particle`) et l'image qu'il référence, `Projects/SampleProject/Textures/soft_particle.png` (`4668ca19-9ff1-4d91-9b4c-64522888d3f1`). Vérifier que les deux émetteurs chargent la texture via le catalogue du sample. Ajouter une cutscene sans rôle ni monde lié, sans modifier `FirstWorldLoaded` ni `Approach.cutscene` et son monde de démonstration.
- Validation : vérifier que les nouveaux fichiers et leurs références se chargent ; ouvrir l'effet avec le vrai stand-in, puis sans, ouvrir les particules et les deux cutscenes dans l'éditeur de base. Noter la visibilité, les messages et le monde choisi ; à ce stade, le diagnostic trompeur et le monde par défaut non neutre sont des comportements témoins, pas des critères de succès.
- Résultat sur la base, sans ouvrir l'éditeur : le harnais GPU invisible charge les ressources cataloguées, trouve `mixamorig:LeftHand` (joint 13), démarre `HandSparkPreview` avec `SoldierHierarchy` et rapporte la cible `$actor` manquante sans lui. `SoldierFade` modifie puis restaure l'opacité du vrai maillage. Les deux émetteurs chargent le même PNG via la texture cataloguée. Le résolveur choisit `DefaultWorld.world` pour `UnboundPreview` et `DemoWorld.world` pour `Approach`. Deux solutions Debug sans erreur ; 12 954/12 956 tests réussis, deux tests d'allocations verts lors de leur relance isolée. L'observation visuelle dans la fenêtre de l'éditeur reste à faire.
- Commit : `test(editor): add catalogued fixtures for effects previews`

### ✅ T1.0a — Oublier les échecs de texture au démarrage d'un aperçu

- Décision O5 de l'auteur (2026-12-16) : une texture réparée doit se réafficher sans relancer l'éditeur. Effacer uniquement les échecs du cache aux démarrages et redémarrages explicites d'un aperçu, sans toucher aux textures déjà chargées ni à la boucle de rendu. Cette frontière couvre aussi le remplacement d'un fichier sous le même GUID, sans événement de catalogue.
- Validation : reproduire un échec, vérifier l'absence de nouvelle tentative avant le redémarrage, réparer le même GUID, puis vérifier que le même renderer rend la vraie texture.
- Résultat : le test GPU échoue avant l'invalidation et réussit après, sur le même renderer. Deux solutions Debug sans erreur ; suite complète 12 956/12 957, le test d'allocations physique restant réussit à sa relance isolée.
- Commit : `fix(rendering): retry failed particle textures on preview restart`

### ✅ T1.1 — Diagnostic et substitution de l'aperçu `.vfx`

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : identifier et isoler les échecs par élément avant le lancement visible, sans changer l'asset ni le contrat runtime.
- Fichiers : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewViewport.cs`, `VisualEffectPreviewPlayback.cs`, `VisualEffectAssetEditing.cs` et tests existants d'aperçu et d'Inspector.
- Étapes :
  1. Valider l'asset original entier, puis précontrôler le démarrage et le chargement des ressources référencées avec le `PlayEffect` existant dans un monde de sondage jetable. Préparer le même stand-in, la même pose initiale, les mêmes liaisons, paramètres et cadence que dans la vue. Si l'effet entier ne démarre pas, sonder des copies limitées à un seul élément pour isoler les échecs. Créer les copies en mémoire par aller-retour `VisualEffectAssetJsonSerializer.Save` / `Load`. Réinitialiser ce contexte entre essais et le libérer, même si `keep_at_end` conserve une propriété ou si la sonde échoue. La sonde réutilise la résolution runtime des rôles, cibles, chemins, os et modèles ; elle ne montre ni ne sauvegarde rien. L'éditeur connaît l'identité source de l'élément testé et affiche le détail runtime tel quel, sans parser `LastEffectFailure` ni dupliquer les règles de liaison. Rattacher également à l'élément les échecs des ressources chargées après `PlayEffect` (par exemple les textures de particules), même si le démarrage réussit.
  2. Pour un `mesh` ou `particles` dont l'ancre sur entité a échoué et pour lequel O2 autorise une substitution, sonder une seconde copie où **seule la source spatiale de l'ancre** est remplacée par une position neutre fixe (conserver offsets et expressions, ressources et pistes). Si cette sonde et les contrôles de ressources réussissent, retenir la substitution sur la copie de preview, avec l'erreur de liaison initiale. Sinon, conserver les deux causes disponibles. Ne jamais substituer `bound_meshes` ni inventer d'os ou de descendant. Conserver les éléments indépendants et leurs indices si leur sémantique peut être préservée (l'indice participe à la graine des particules) ; sinon afficher le repère bloqué plutôt qu'une variante trompeuse. Un échec de composition finale, même après des sondes positives, reste un échec visible : le démarrage réel garde le dernier mot.
  3. Donner une seule liste de résultats contextualisés (élément source, rôle ou cible, os/chemin, détail, substitution éventuelle) au viewport et à Problems. Indiquer « non vérifié » avant contrôle, « dégradé » avec substitution, « bloqué » sans lecture possible ; n'annoncer « prêt » qu'après succès sans substitution. Conserver `Preview entity` et signaler son échec de chargement. Recalculer sur ouverture ou changement de contexte/données ; regrouper les frappes et glissements successifs par un court délai réarmé à chaque édition, et sonder le dernier état seulement. Pas de sondes par image, boucle ou seek inchangé. Le vérificateur contrôle ce regroupement.
- Validation : `VisualEffectPreviewPlaybackTests`, `VisualEffectAssetInspectorPanelTests`, `VisualEffectRuntimeTests` et smoke sur T1.0. Vérifier la parité sonde/démarrage strict avec une liaison valide et des échecs distincts (rôle, os, chemin absent ou ambigu, `bound_meshes`, modèle, texture ou paramètre absent), dont plusieurs erreurs dans le même effet ; une ancre neutre ne masque pas un échec de ressource. Vérifier l'absence de fuite de pose, d'entités ou de poignées et l'absence d'écriture/dirty ; la copie finale ne prime jamais sur son résultat de démarrage.
- Historique : l'arrêt O5 du 2026-12-16 est documenté au commit `ed11f3506`. La correction autorisée est isolée dans T1.0a.
- Résultat : deux solutions Debug sans erreur ; 72/72 tests ciblés et 12 960/12 960 dans la suite complète. Les tests isolent une ancre absente, des échecs indépendants et une texture manquante après le démarrage strict ; la recette de l'éditeur sur les fixtures reste à faire.
- Commit : `fix(editor): preflight visual effect preview bindings`

### ✅ T1.2 — Aperçu `.particle` visible à l'ouverture

- Rôles : Executor Copilot `gpt-6.1-terra` (Medium) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : appliquer la même promesse d'ouverture aux particules sans inventer des liaisons pour ce format.
- Fichiers : `ParticlePreviewViewport.cs`, `ParticleAssetInspectorPanel.cs`, `ParticleAssetInspectorPanelTests.cs` et tests ciblés de lecture.
- Étapes :
  1. Appliquer O1 avec la graine de l'asset et le moteur particulaire existant. Séparer temps sans émission, système sans particule et échec de chargement ; rendre l'état dans le viewport et Problems. Ne pas traiter une texture manquante comme une réussite.
  2. Cadrer sur les bornes valides de l'effet, ou le repère/volume d'émission en l'absence de paquet visible. Conserver lecture, pause, arrêt, redémarrage, boucle et vitesse ; recadrer à la demande sans sauter à chaque update.
- Validation : `ParticleAssetInspectorPanelTests`, `ParticleRuntimeBoundsTests` et smoke avec la fixture T1.0, `Projects/SampleProject/Particles/SparkBurst_Additive.particle` puis un émetteur différé ou sans émission. Vérifier ouverture, pause, redémarrage, état de ressource manquante et absence d'écriture.
- Résultat : deux solutions Debug sans erreur ; 16/16 tests ciblés, 12 962/12 962 dans la suite complète. Les deux fichiers catalogués atteignent une image visible en pause dans la simulation ; le test différé épuise le budget puis émet en poursuivant. Cadrage à vérifier dans la recette interactive.
- Commit : `fix(editor): show a framed particle preview on open`

### ✅ T1.3 — Monde neutre des cutscenes sans liaison

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : remplacer la sélection implicite de `FirstWorldLoaded` par une instance vide de preview, sans toucher à la politique du jeu.
- Fichiers : `CutscenePreviewWorldResolver.cs`, `CutscenePreviewSettings.cs`, `CutsceneAssetInspectorPanel.cs`, `CutscenePreviewSession.cs`, `CutscenePreviewWorldResolverTests.cs` et [Cutscene editor](../editor/cutscene-editor.md).
- Étapes :
  1. Distinguer la décision automatique de la liste des mondes manuels : choix mémorisé valide → démo liée → startup liée → monde neutre. Un choix mémorisé qui ne correspond plus au catalogue ne bloque pas la résolution. Un monde de destination d'une action ne constitue pas un lien initial. Garder les mondes catalogués disponibles dans `Preview world` ; revenir au choix automatique en supprimant seulement l'association manuelle, sans nouveau schéma de préférences.
  2. Créer l'instance neutre dans l'éditeur, avec le viewport et sa caméra, sans entités, liaisons, scripts de projet, ni asset catalogué. Modéliser l'état « neutre » distinctement de « aucun monde » et d'un ID catalogué pour que Play/Seek reconstruisent la bonne instance sous `EditorLivePreview`. Un monde explicitement sélectionné mais illisible reste une erreur visible, pas une réussite déguisée en neutre.
- Validation : `CutscenePreviewWorldResolverTests`, `CutscenePreviewBindingsTests`, `CutscenePreviewTransportTests`, couvrant projet vide et projet avec `FirstWorldLoaded` non lié, choix manuel persistant après réouverture, choix supprimé, deux genres de liaison et fermeture/reconstruction. Dans le monde neutre, lire puis scrubber une cutscene sans rôle et vérifier qu'une liaison manquante reste signalée pour une cutscene à rôles. Ouvrir `Approach.cutscene` : sa démo reste sélectionnée sans préférence.
- Résultat : deux solutions Debug sans erreur ; 90/90 tests ciblés, dont le sample lu et rembobiné dans un monde neuf et le choix de la démo pour `Approach`. Suite complète 12 960/12 962 ; le test d'allocations de mouvement (1/1) et le test de pipe distant (2/2) réussissent à leur relance isolée. Mémo de sélection et cadrage restent à observer dans l'éditeur.
- Commit : `fix(editor): default unbound cutscenes to a neutral preview world`

### ✅ T1.4 — Cadrage `.vfx` et recette S1

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : afficher une première image cadrée ou un repère explicite sur le résultat de T1.1 et livrer la recette du sample T1.0.
- Fichiers : `VisualEffectPreviewViewport.cs`, `VisualEffectAssetInspectorPanel.cs`, leurs tests, README de `Projects/SkinnedAnimationSample`, [Visual effects](../engine/visual-effects.md), [Particle system features](../engine/particle-system-features.md).
- Étapes :
  1. Appliquer O1 sur la géométrie disponible de l'effet ou sur ses repères, pas prioritairement sur le stand-in. Conserver le zoom/orbite manuel entre les images et proposer un recadrage explicite. Sans image significative dans le budget d'ouverture, afficher un repère cadré avec l'état (effet différé, vide, dégradé ou bloqué) et permettre de poursuivre lorsque possible.
  2. Recette auteur : ouvrir l'effet sans stand-in et voir la substitution et le diagnostic ; choisir le stand-in valide et voir disparaître l'erreur ; provoquer un os ou un descendant manquant, puis revenir à l'état valide. Ouvrir les particules et voir l'effet cadré sans clic. Ouvrir la cutscene non liée, vérifier le vide neutre, choisir un monde, fermer/rouvrir et le retrouver ; revenir en automatique et vérifier que `Approach.cutscene` garde son monde de démo.
- Validation : commandes globales et smoke sur les fichiers catalogués ; reproduire aussi le cas où le premier instant a une échelle nulle et le cas sans émission, en distinguant image représentative et repère d'attente. La recette de l'auteur est un jalon avant S2 ; noter les résultats, pas un succès anticipé.
- Résultat : deux solutions Debug sans erreur ; 54/54 tests ciblés, dont le smoke GPU sans fenêtre d'éditeur sur la fixture cataloguée (image initiale invisible, puis cadrage en pause, os absent et attente au-delà du budget). Suite complète : 12 962/12 963 ; le test d'allocations physique `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` passe à sa relance isolée (1/1). La recette visuelle de l'auteur reste à faire.
- Commit : `fix(editor): frame visual effects when opening the preview`

### ✅ T1.5a — Rendre le fondu du soldat visible

- Source : recette S1 de l'auteur du 2026-12-17, étape 5.
- Objectif : garder le diagnostic sans stand-in et montrer le fondu sur le soldat du sample avec `SoldierHierarchy`, sans changer le rendu runtime.
- Correction : `SoldierFade.vfx` n'avait qu'une opacité constante. Le moteur ne mélange pas les primitives opaques sans mode explicite ; la fixture déclare maintenant `alpha` et une rampe descendante.
- Validation : reproduire avec la fixture cataloguée dans le harnais sans fenêtre, contrôler la couverture de rendu et avancer l'aperçu ; recette visuelle à refaire par l'auteur.
- Résultat : le test échoue sur la couverture opaque avant la correction ; avec la fixture corrigée, les 16 tests d'aperçu `.vfx` ciblés passent. Le test vérifie aussi la baisse d'opacité et le retour à l'état initial à l'arrêt.
- Commit : `fix(sample): make the soldier fade visibly in effect previews`

### ✅ T1.5b — Ne pas relancer l'aperçu particulaire au défilement

- Source : recette S1 de l'auteur du 2026-12-17, étape 6.
- Objectif : préserver le transport pendant le défilement de l'Inspector, notamment après Stop.
- Correction : la molette au-dessus d'un champ de courbe ou de gradient écrivait une valeur, ce qui reconstruisait et relançait la simulation. Ces champs laissent désormais la molette au panneau ; leur saisie et leurs boutons restent actifs.
- Validation : reproduire le geste dans le harnais sans fenêtre et contrôler l'état de la simulation, puis refaire le geste dans la recette auteur.
- Résultat : le test reproduit le passage hors de `Stopped` et l'édition non voulue avant correction. Après, l'Inspector défile sans salir l'asset, reste sur `Stopped` et la commande Restart lance encore l'aperçu ; 16/16 tests ciblés.
- Commit : `fix(editor): keep particle inspector scrolling out of playback`

### ✅ T1.5c — Exposer Start Delay dans l'Inspector

- Source : recette S1 de l'auteur du 2026-12-17, étape 7.
- Objectif : permettre l'édition de `start_delay`, déjà sérialisé par émetteur, avec les mêmes commandes que les autres propriétés.
- Correction : `Start Delay`, en secondes, apparaît sous `Duration` dans chaque groupe d'émetteur. Il écrit le champ existant par le chemin standard, sans changement de schéma.
- Résultat : le test échoue avant sur l'absence de ligne, puis vérifie l'édition d'un seul émetteur, l'annulation, le rétablissement et la sauvegarde suivie d'un rechargement. Les deux solutions Debug compilent ; 23/23 tests ciblés pour les trois correctifs. La recette de l'auteur reste à faire.
- Commit : `fix(editor): expose particle emitter start delay`

### ✅ T1.6 — Mélanger par défaut les maillages liés pendant un fondu

- Source : D3, décision de l'auteur du 2026-12-17 ; équivalent moderne : la transparence par instance de Godot, comme le mélange alpha par défaut de `FadeEntity` dans CasaEngine.
- Objectif : faire fonctionner une piste `opacity` seule, garder le chemin opaque à 1 sans mélange explicite et conserver la priorité d'une piste `blend`.
- Fichiers : `VisualEffectRuntime.cs`, tests runtime et aperçu GPU, fixture `SoldierFade.vfx`, README du sample, documentation `.vfx` et ADR-0365.
- Validation : reproduire le défaut sur le runtime et le sample sans piste `blend` ; contrôler le retour à l'état initial, le chemin opaque et le mode explicite.
- Résultat : quatre cas reproduisent le défaut sans correctif (trois runtime et un aperçu GPU) et la piste explicite passe déjà ; 92/92 tests ciblés passent après correction. `SoldierFade.vfx` garde la même rampe et n'a plus besoin de piste `blend`. Recette visuelle de l'auteur en attente.
- Commit : `fix(effects): default bound mesh fades to alpha blending`

### ✅ T1.6a — Conserver la surface la plus proche pendant le fondu implicite

- Source : recette de l'auteur du 2026-12-17 sur `SoldierFade.vfx`. Équivalent moderne : conserver la surface visible d'un personnage opaque par une pré-passe de profondeur, puis mélanger sa couleur.
- Validation : comparer les pixels du sample aux rendus témoins avec et sans pré-passe ; vérifier le retour à l'état initial et la priorité des pistes explicites.
- Résultat : le test GPU du sample échoue sans le correctif, puis le rendu implicite est identique au témoin avec pré-passe. 58/58 tests ciblés ; le mélange explicite et les primitives déjà mélangées ne changent pas. Recette de l'auteur en attente.
- Commit : `fix(effects): keep the nearest surface of an implicit mesh fade`

### ✅ T1.6b — Composer la grille 3D avec les maillages transparents

- Source : recette de l'auteur du 2026-12-17 sur `SoldierFade.vfx`. Équivalent moderne : la grille 3D est une géométrie opaque testée en profondeur, pas un calque dessiné par-dessus la transparence. Voir [ADR-0366](../decisions/0366-composite-the-editor-ground-grid-before-mesh-transparency.md).
- Fichiers : `DefaultViewPipeline.cs`, `OverlayViewPipeline.cs`, `WorldViewportPanel.cs`, `GridComponent.cs`, test GPU et documentation du viewport.
- Étapes : injecter la grille 3D entre le dernier dessin opaque des maillages et la file de transparence partagée ; conserver la grille 2D à sa place.
- Validation : lire les pixels de la grille réelle derrière et devant un maillage sur GPU ; garder l'aspect de la grille non recouverte et le chemin 2D.
- Résultat : le test GPU échoue avant (ligne arrière écrasant le maillage) et réussit après, avec et sans pré-passe de couche la plus proche. Les pixels de la grille hors du maillage ne changent pas. Builds Debug des deux solutions réussis ; 82/82 tests ciblés et 12 974/12 976 en suite complète, les deux tests d'allocation en échec passent chacun en relance isolée. Recette de l'auteur en attente.
- Commit : `fix(editor): composite the ground grid before transparent meshes`

### ✅ T1.7 — Faire défiler les préférences et le détail d'un bus sans éditer

- Source : D4, décision de l'auteur du 2026-12-17.
- Objectif : reprendre le principe de T1.5b dans les préférences d'éditeur et le détail d'un bus audio. La molette fait défiler le conteneur ; la saisie et les boutons restent actifs.
- Validation : injecter la molette au-dessus d'un champ de chaque panneau, vérifier le défilement et l'absence de changement en mémoire, de sauvegarde programmée ou d'édition du mixeur ; recette de l'auteur sur les deux panneaux.
- Résultat : les deux tests reproduisent l'édition non voulue avant correction, puis vérifient le défilement sans édition. 161/161 tests ciblés et les deux solutions Debug sans erreur ; recette de l'auteur en attente.
- Commit : `fix(editor): keep numeric wheel scrolling in preferences and mixer panels`

---

## Phase 2 — S2 : Hierarchy et Timeline éditable

**Lancement et base (2026-12-18) :** « oui lance la tranche 2 ». La branche `chantier/vfx-editor` a avancé en avance rapide sur le `main` local du moteur `8e2f0124a`, qui contient S1 et les plans ADR-0367, 0368 et 0369.

**Livrable autonome :** inspecter, placer les clés et piloter l'aperçu depuis les panneaux existants de l'éditeur, sans attendre le graphe.

### ✅ T2.1 — Entrées de hiérarchie et sélection par document

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : afficher les éléments `.vfx` et les émetteurs `.particle`, et ouvrir le bon groupe de l'Inspector en sélectionnant une ligne.
- Fichiers : `GameEditor.cs`, les deux inspecteurs d'assets, nouveaux panneaux de hiérarchie et tests d'Inspector ; `CutsceneOutlinerPanel.cs` comme précédent.
- Étapes :
  1. Enregistrer les deux contenus contextuels et relier le panneau à la session active, en réutilisant les mécanismes de cycle de vie des documents. Porter des identités d'édition non sérialisées pour les entrées, groupes et clés : deux noms identiques ou un changement d'ordre ne doivent pas retargeter une sélection. Réconcilier la sélection lors des snapshots d'undo/redo ; choisir explicitement parent ou absence de sélection si l'objet disparaît. Nettoyer les abonnements à la fermeture.
  2. Faire de cette sélection l'unique point de dialogue pour les vues à venir ; ouvrir ou révéler le groupe dans l'Inspector sans boucle d'événements. Un reload remplace la projection et efface les identités qui ne sont plus valides. Une sélection ne salit pas le document et n'entre jamais dans l'historique.
- Validation : tests de projection/sélection et d'Inspector avec doublons, insertion/suppression, undo/redo et deux onglets ; smoke sur les deux assets de S1.
- Résultat : les deux solutions Debug compilent ; 55/55 tests ciblés passent. L'éditeur ouvert sur les fixtures S1 montre les secondes lignes sélectionnées (« Independent sparks » et « Cool trailing sparks ») et leurs groupes en haut de l'Inspector, sans écriture sur les assets. Les deux démos runtime se lancent et se ferment. Vérification indépendante T2.1 en attente ; recette auteur S2 distincte, prévue en T2.4.
- Commit : `feat(editor): add hierarchy selection for effects and emitters`

### ✅ T2.2 — Pistes et édition des clés `.vfx`

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : éditer durées et clés `.vfx` dans le même contrôle Timeline que les cutscenes.
- Fichiers : nouveau panneau/projection `.vfx` autour de `TimelineControl`, `GameEditor.cs`, `VisualEffectAssetEditing.cs` et tests de projection et d'édition.
- Étapes :
  1. Afficher les fenêtres de vie et les pistes de propriétés en secondes avec clés ponctuelles, en respectant les champs et limites de l'asset (début inclus, fin exclue). Sélectionner la clé ou la piste dans la timeline conduit à l'élément/groupe correspondant dans l'Inspector et la hiérarchie.
  2. Déplacer, ajouter ou supprimer une clé et éditer sa valeur typée via les opérations de document ; refuser les gestes invalides avec raison, sans retoucher implicitement les autres clés. Un drag validé produit une seule transaction ; annuler un drag n'en produit aucune. Jusqu'à T2.3, conserver la barre de transport du viewport, sans curseur de seek actif sur la timeline.
- Validation : tests d'édition des clés et des bords, undo/redo exact, annulation de drag et sélection croisée ; smoke sur l'effet de T1.0.
- Résultat : les deux solutions Debug compilent ; 301/301 tests ciblés passent. Dans `HandSparkPreview`, la clé `scale` est déplacée de 0,35 à 1 s puis restaurée par Undo ; un lâcher après 2 s est refusé avec le motif. Ajout, suppression et redimensionnement de la fenêtre de vie observés dans l'éditeur et capturés, sans écriture sur la fixture. La sélection révèle la valeur typée dans l'Inspector ; le transport reste dans le viewport. Les deux démos runtime se lancent et se ferment. Vérification indépendante T2.2 en attente ; recette auteur S2 distincte, prévue en T2.4.
- Commit : `feat(editor): edit visual effect keys in the shared timeline`

### ✅ T2.3 — Transport et seek `.vfx`

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : piloter le même aperçu depuis le transport et la tête de lecture, sans bloquer l'interface ni modifier l'asset.
- Fichiers : panneau `.vfx` de T2.2, `VisualEffectPreviewPlayback.cs`, tests de preview et de timeline.
- Étapes :
  1. Relier Play/Pause/Step et le clic/glisser du curseur au viewport ; pas de deuxième horloge. En mode à pas, remonter de l'état initial au pas demandé avec la graine d'origine et indiquer le pas réellement atteint. En mode temps du monde, appliquer le contrat de relecture d'O3a ; préserver les réglages existants et ne pas annoncer un état exact qu'on ne peut pas reproduire.
  2. Borner le nombre de pas rejoués par update, signaler la progression et, si une demande remplace la précédente, ne publier que le résultat encore courant. La position du curseur et le transport ne sont pas annulables ; une édition relance sous le même contrat de relecture à l'instant courant.
- Validation : seek avant/arrière et annulation pendant une demande longue, fin exacte, fermeture en cours de seek et nettoyage sans document dirty. À la même graine et au même pas, lecture séquentielle et seek donnent mêmes positions/propriétés et nombres de particules de la fixture ; traiter le temps du monde avec le critère O3a.
- Résultat : les deux solutions Debug compilent ; 401/401 tests ciblés passent. Le test GPU sur `HandSparkPreview` avec le vrai stand-in compare les positions, l'échelle, l'opacité et l'état des particules, puis exerce le remplacement d'une demande, l'annulation, la reprise après édition et le nettoyage à la fermeture. Dans l'éditeur, Play/Pause/Step, clic arrière et glissement avant pilotent la même vue. Sur une copie de la fixture étendue à 120 s pour la recette, le rejeu long est annulé avant la destination et l'onglet est fermé pendant un autre rejeu ; le mode temps du monde affiche explicitement l'approximation à 60 Hz. Pas d'écriture sur la fixture pendant ces gestes. Les deux démos runtime se lancent et se ferment. Vérification indépendante T2.3 en attente ; recette auteur S2 distincte, prévue en T2.4.
- Commit : `feat(editor): seek visual effects through bounded preview replay`

### ✅ T2.4 — Pistes et transport `.particle`, recette S2

- Rôles : Executor Copilot `gpt-6.1-terra` (Medium) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : éditer les temps d'émission et bursts dans Timeline, et préserver le sens des clés de vie.
- Fichiers : nouveau panneau/projection `.particle` autour de `TimelineControl`, `GameEditor.cs`, inspecteur et viewport particulaires, tests de playback, d'édition et de timeline, README du sample et documentation des deux familles.
- Étapes :
  1. Projeter la durée du cycle et les bursts sur l'axe en secondes ; représenter les cycles ouverts/boucles sans inventer une fin dans l'asset. L'édition garde les unités et règles du cycle (un burst d'un cycle n'est pas une clé de durée de vie) ; utiliser les transactions du document comme en T2.2. Les points de courbe/gradient de vie ne deviennent pas des secondes : appliquer O3b et renvoyer à l'éditeur existant de clés normalisées si le choix recommandé est retenu.
  2. Donner au transport le contrôle de l'instance isolée avec la graine de l'asset et l'avance pilotée existante ; ne jamais avancer de nouveau cette même instance par le monde. Le seek en arrière reconstruit depuis le début ; une demande de seek longue est bornée par update, annulable et signale sa progression. Le compteur, l'état de lecture et le curseur restent cohérents. La vitesse d'aperçu affecte la lecture, pas l'instant visé par un seek.
  3. Recette auteur S2 : sélectionner des entrées homonymes dans des onglets différents, déplacer une clé d'effet et un burst, changer leur valeur, annuler/rétablir, puis Play → Pause → Step → seek arrière et avant. Observer la même image de référence au même pas, sans double émission. Ouvrir la courbe de vie depuis l'émetteur et vérifier que son unité est distincte.
- Validation : `ParticleStepPlaybackTests`, `ParticleAssetInspectorPanelTests`, `ParticleEffectAssetJsonSerializerTests` et nouveaux tests couvrant bursts à zéro et au bord autorisé, cycle bouclé, pas/seek avec graine stable, durées et horloges distinctes, sélection partagée, undo/redo et isolation des onglets. Test de contrôle : passer de la timeline d'effet au panneau Cutscene/Animation2D sans altérer leur transport ou leur historique.
- Blocage levé (2026-12-18, O5b, `1b4b41568`) : sur la base `a471c20fd`, graine 42 et 121 avances à 60 Hz, le burst à 1 s d'un cycle de 1 s partait avec `Update` aux indices 60 et 120, mais jamais avec `Step`. Avec un burst à 0 et un délai de 1/60 s, `Update` émettait aux indices 0, 1 et 61, `Step` seulement à 1 et 61. Le correctif distingue le dernier pas du cycle du premier pas suivant et conserve le cas avec délai ; 34/34 tests ciblés. Voir [Particle system features](../engine/particle-system-features.md#step-playback-adr-0351).
- Résultat : dans l'éditeur, le déplacement d'un burst et son annulation/rétablissement sont visibles, les sélections des deux onglets restent distinctes et la courbe de vie garde les bornes 0 et 1. L'aperçu reproduit au pixel près l'image du pas 16 après un aller-retour ; le burst de fin émet 2 particules au pas 29 et celui du début de cycle 1 au pas 30. Le seek long est annulable. `Approach.cutscene` et l'animation 2D conservent leur transport ; aucun des deux fichiers de contrôle n'a changé. Les deux démos runtime se lancent et se ferment. Le déroulé S2 et les captures sont dans le rapport de recette hors dépôt ; vérification indépendante T2.4 et recette de l'auteur en attente.
- Builds et tests : les deux solutions Debug compilent ; 3 139/3 139 tests ciblés passent. La suite complète a passé 13 096/13 096 avant le dernier ajustement du bouton Play. Après cet ajustement, 13 095/13 096 : seul le test audio `OpenAlCallbackDeviceLossTests` échoue, puis passe seul (1/1).
- Commit : `feat(editor): edit particle emission in the shared timeline`
- Recette auteur : acceptée le 2026-12-19, avec la demande de fusion dans `main`.

### Suites des vérifications

- V21 à V23 : un test vérifie l'identité de la clé décalée lors d'une insertion dans la timeline, un autre les mises à jour du stand-in à chaque pas en lecture et pendant le rejeu. Les mutations correspondantes font échouer ces tests.
- Les comportements annexes du chargement `.particle`, du renommage, du seek et de la vue masquée sont décrits dans la documentation technique. La lecture au pas avance aussi le monde d'aperçu à chaque pas ; ce choix reste à confirmer par l'auteur à la recette S2.
- Suite mineure à examiner : après Undo/Redo, le statut `.vfx` attend le prochain rafraîchissement de l'Inspector. Aucun changement de comportement dans cette suite.

---

## Phase 3 — S3 : graphe System Overview et piles

**Livrable autonome :** le graphe sert à lire la composition d'un coup d'œil et à naviguer vers un groupe éditable dans l'Inspector ; la visualisation reste disponible séparément.

### ✅ T3.1 — Graphe `.vfx` et piles de l'effet

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : offrir une vue MGUI avec panoramique, zoom et cadrage, racine effet, nœuds par élément et piles compactes.
- Fichiers : `GameEditor.cs`, `VisualEffectAssetInspectorPanel.cs`, nouveau contrôle/panneau System Overview et ses tests ; documenter le geste dans le README du sample.
- Étapes :
  1. Projeter les éléments existants et leurs groupes (ancre, ressources, pistes, selon le type), avec un libellé de référence `.particle` sur l'élément qui la porte. L'asset référencé reste un autre document, pas une copie de ses émetteurs dans le graphe `.vfx`. Le contrôle réutilise la sélection S2 : un clic sur le nœud montre ses détails ; un clic sur une rangée cible le groupe correspondant. Le retour de l'Inspector, de la hiérarchie ou de la timeline souligne le bon nœud/rangée.
  2. Appliquer O4 pour le layout ; recalculer la projection sur changement de données, pas au dessin. Laisser Preview utilisable à côté du graphe et laisser les glissements de caméra/graphique hors de l'historique d'asset, sans interaction involontaire avec le viewport.
- Validation : projection et hit-test avec nœuds de types différents, doublons, sélection fine et changement d'onglet ; smoke à deux tailles de fenêtre, avec pan/zoom, cadrage, focus clavier et clipping. Vérifier que les vues S1 et S2 restent utilisables.
- Exécution du 2026-12-18 : les deux solutions Debug compilent et les 3 517 tests ciblés passent. Le smoke à 1 584 × 931 et 1 164 × 831 px confirme le cadrage par bouton ou par `F`, le clipping du graphe sans déplacement de la caméra Preview, la sélection partagée, le transport et la reprise du cadrage au retour dans l'onglet. Les documents `.particle` et cutscene ainsi que les deux démos runtime s'ouvrent ; les six fixtures contrôlées restent inchangées. Vérification indépendante et recette auteur S3 à faire.
- Commit : `feat(editor): add a system overview for visual effects`

### ✅ T3.2 — Graphe `.particle` et recette complète

- Rôles : Executor Copilot `gpt-6.1-terra` (Medium) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : réutiliser la vue pour les particules et clore le parcours d'édition des deux types.
- Fichiers : contrôle System Overview de T3.1, `ParticleAssetInspectorPanel.cs`, tests des piles/projections ; README du sample et documentation d'usage des deux formats.
- Étapes :
  1. Projeter les émetteurs et les groupes existants (émission, forme, initialisation, simulation, rendu ou courbes selon l'Inspector). Les piles ne changent ni l'ordre de simulation ni les données. Ne pas créer de panneau parallèle d'édition : les changements de valeur passent par l'Inspector et les mêmes transactions que S2.
  2. Recette auteur S3 : ouvrir le sample des deux formats ; comparer composition, liste et timeline ; sélectionner un émetteur/élément puis un groupe dans le graphe, modifier une valeur dans l'Inspector et voir l'aperçu ; annuler et vérifier le retour visuel, la sélection et la tête de lecture. Enchaîner la recette du monde neutre. Vérifier qu'un cycle ouvrir/pan/zoom/lire/scrubber/fermer ne modifie aucun fichier d'asset.
- Validation : tests de projection des deux familles et des quatre chemins de sélection, commandes globales, démos runtime et recette. Vérifier le diff au regard des schémas et des dépendances ; l'ADR reste `Proposed` tant que son acceptation explicite manque.
- Exécution du 2026-12-18 : le graphe partage la sélection et les transactions de l'Inspector avec la hiérarchie et la timeline. Le smoke vérifie les deux formats : l'annulation rend le même aperçu au même pas, les 21 empreintes de la copie restent identiques après fermeture et le monde neutre reste le repli de la cutscene non liée. Les deux démos runtime s'exécutent. Recette prête sur une copie du sample ; vérification indépendante T3.2 et recette auteur S3 en attente.
- Commit : `feat(editor): show particle emitter stacks in the system overview`
- Recette auteur : acceptée le 2026-12-19, avec la demande de fusion dans `main`.

---

## Points ouverts

Les points O5 ne s'ouvrent que sur preuve pendant l'exécution.

| Réf | Question | Recommandation | Tâches |
|---|---|---|---|
| O5 | **Tranché le 2026-12-16.** L'auteur autorise l'oubli des échecs de texture pour récupérer après réparation sans relancer l'éditeur. | Invalidation des seuls échecs au démarrage d'un aperçu (T1.0a) ; pas de nouvelle ADR ni d'autorisation générale de changer le runtime. | T1.0a, T1.1 |
| O5b | **Décidé : corriger le pas, 2026-12-18.** Un burst à `Duration` d'un émetteur bouclé part exactement une fois, au dernier pas de son cycle. | Correction isolée du chemin au pas, distincte du burst à zéro du cycle suivant. Ni le format ni le chemin `Update` ne changent. | Prérequis de T2.4 |

## Hors périmètre

- Graphe de scripts, HLSL, compilateur, système d'émetteurs/modules reconfigurable, ports et câblage, simulation GPU, copie ou import de Niagara.
- Migration des assets, stockage de métadonnées d'éditeur dans les assets, nouveau moteur de timeline, éditeur complet de courbes particulaires, changement de gameplay ou de démarrage du monde au runtime.
- Générer un vrai squelette/maillage de substitution pour masquer une erreur, lancer automatiquement la startup cutscene d'un monde de preview ou inférer le monde initial depuis `ChangeWorld`.
