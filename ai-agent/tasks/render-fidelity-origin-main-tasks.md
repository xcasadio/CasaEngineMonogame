# Plan agent IA — Fusionner `origin/main` dans la branche du rendu

Plan d'exécution de la partie du moteur du chantier « réunir le travail de rendu avec le moteur des caméras simples », demandé par l'auteur le 2026-11-22. Le plan d'ensemble est dans le dépôt du jeu : `ai-agent/tasks/rgce-render-reunion-tasks.md` (tranches R0 à R6). **Ses décisions D1 → D5 et ses points P1 → P9 valent ici** (plan approuvé par l'auteur le 2026-11-22) ; l'ordre des deux plans est une seule suite (P7 du plan du jeu) : R0 ; E0 ; R1 ; E1 ; E2 ; R3 ; R4 ; R5 ; R6 avec E3.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

La branche `chantier/render-fidelity` (15 commits sur `01cdf483f` : clé `ambient_color` de `lit-pbr`, projection en perspective de l'ombre directionnelle, réglages de couleur de l'image) reçoit la tête d'`origin/main`, `aac8911cf` (caméras simples, puis portée de profondeur des caméras), par une fusion. Ses trois ADR changent de numéro, ceux qu'elles portent étant pris sur `origin/main`. Aucun comportement du moteur n'est changé par ce plan.

## État vérifié du dépôt (2026-11-22)

Vérifié par git dans le clone du sous-module du worktree du jeu (`D:/development/repo/RacingGame/.claude/worktrees/rgce-render-fidelity-bffbce/CasaEngine`), la cible ayant été lue depuis le dépôt du moteur du checkout principal.

- `chantier/render-fidelity` = `d3c479021`, arbre propre ; `origin/main` du clone = `01cdf483f`, la base de la branche. La cible `aac8911cf` est 93 commits plus loin (85 jusqu'à `164f8d680`, puis 8).
- Liens de `MGUI` (`2f9773d05`) et de `NvgSharp` (`9c0da031d`) identiques dans la branche, dans la cible et à la base `01cdf483f` (`git ls-tree`) : rien à faire dans ces dossiers, pour aucun des trois états construits en E0.
- Fusion prévisualisée (`git merge-tree --write-tree --name-only aac8911cf chantier/render-fidelity`) : conflits de texte dans `docs/decisions/README.md` et `ai-agent/README.md` seulement ; fusionnés sans conflit : `CasaEngine.Demos/Demos/PbrMaterialDemo.cs`, `CasaEngine.Demos/Demos/StaticShadowValidationDemo.cs`, `CasaEngine.Demos/DemosGame.cs`, `CasaEngine.Tests/Rendering/ColorPipelineSettingsTests.cs`. Ce sont les seuls fichiers changés des deux côtés (`comm` des deux `git diff --name-only`).
- `origin/main` n'a changé depuis `01cdf483f` ni `CasaEngine/Content/Shaders`, ni `Framework/Rendering/RenderPipeline.cs`, `Draw`, `Shaders`, `Shadows`, `Environment`, ni `SkinnedMeshRendererComponent.cs` (`git diff --stat` vide sur ces chemins, jusqu'à `aac8911cf` compris) : les shaders de la branche sont donc ceux de la fusion, et les comparaisons de pixels des tâches T1, T4 et T5 du plan `render-fidelity-tasks.md` restent valables.
- `origin/main` supprime `CameraLookAtComponent`, `ArcBallCameraComponent`, `CameraTargeted2dComponent` et `Camera3dComponent` (son ADR-0149). **Quatre lignes ajoutées par la branche** nomment un de ces types, toutes `new ArcBallCameraComponent()` (relevé des lignes ajoutées depuis `01cdf483f`, `git diff --unified=0`, hors `ai-agent` et `docs`) : `CasaEngine.Tests/Rendering/ColorAdjustmentPipelineGpuTests.cs:202` (`var camera = new ArcBallCameraComponent();`, dont seuls `OnScreenResized`, `FarPlane` et `NearPlane` sont utilisés ensuite) ; `CasaEngine.Tests/Rendering/ColorPipelineSettingsTests.cs:772`, `:781` et `:794` (argument de `new RenderView(…)` dans trois tests `ColorAdjustment_*` ajoutés par la branche). La fusion garde ces quatre lignes : sans adaptation le build échoue. Dans les quatre fichiers fusionnés sans conflit, les autres lignes qui nommaient un ancien type sont des lignes de la base, qu'`origin/main` a remplacées et que la fusion prend. Ce qu'`origin/main` écrit à la place : `new PerspectiveCameraComponent()` dans `ColorPipelineSettingsTests.cs` (mêmes appels de `RenderView`) ; pour le montage d'une vue, `CasaEngine.Tests/Rendering/FxaaGpuTests.cs:321-327` (`new PerspectiveCameraComponent()`, `SetPositionAndTarget`, `OnScreenResized`, `FarPlane`, `NearPlane`). Les documents de la branche ne nomment aucun ancien type.
- ADR : la branche porte 0146 (`ambient_color`), 0147 (ombre en perspective) et 0148 (réglages de couleur), toutes `Proposed` ; `origin/main` porte d'autres décisions sous 0146 à 0153 (`git ls-tree aac8911cf docs/decisions/`). Convention de renumérotation de l'index et précédent : `ai-agent/tasks/archive/origin-main-integration-2-tasks.md`, tâche T0.1.
- Mentions des trois numéros hors de `docs/decisions` (relevé d'un lecteur, à refaire par script en E1) : 0146 dans `PbrMaterialDemo.cs`, `LitPbrMaterialAmbientGpuTests.cs`, `PbrShaderCoverageTests.cs`, `LitPbr.fx`, `LitPbrMaterial.cs`, `docs/engine/pbr-rendering.md`, `docs/engine/materials-workflow.md` ; 0147 dans trois fichiers de test, `docs/engine/shadow-settings.md`, `docs/engine/demos-check-notes.md` ; 0148 dans `DemosGame.cs`, quatre fichiers de test, `Tonemap.fx`, `ColorPipelineSettings.cs`, `ResolvedEnvironmentSettings.cs`, `RenderPipeline.cs`, `docs/engine/color-pipeline.md`, `docs/engine/demos-check-notes.md` ; les trois dans `ai-agent/README.md` et dans le plan `render-fidelity-tasks.md`.
- Tests : 8458 à la tête de la branche (8314 à sa base, 144 ajoutés). Le compte à `aac8911cf` n'est pas connu (8533 relevé à `164f8d680` par le plan des caméras, non relancé ici) : mesuré en E0. `origin/main` a supprimé des tests de la base avec les anciennes caméras (par exemple `CasaEngine.Tests/Scene/ArcBallCameraComponentTests.cs`, présent dans l'arbre de la branche et absent de l'arbre du checkout principal à `164f8d680`) : la liste fusionnée n'est donc pas l'union des deux listes.

## Règles d'exécution pour l'agent

Celles du plan du jeu, et :

- **Build** avant ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`, 0 erreur ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`).
- **Un test du moteur n'est jamais modifié pour passer**, sauf les quatre adaptations de caméra nommées en E2, que la suppression d'`ArcBallCameraComponent` impose, et ce que la fusion elle-même apporte.
- Après chaque tâche committée : `git -C D:/development/repo/RacingGame/CasaEngine fetch <clone du worktree> chantier/render-fidelity:chantier/render-fidelity`.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

---

## Tâches

### ✅ E0 — Cible dans le clone et états de départ

- Objectif : la cible est disponible dans le clone ; les tests y sont comptés et nommés.
- Deux commits, dans cet ordre, pour que l'extraction parte d'un arbre propre :
  1. **Plan.** Ce plan et sa ligne de `ai-agent/README.md` sont committés d'abord (`git status --porcelain` vide ensuite). Commit : `docs(ai-agent): add the plan that merges origin/main into the render fidelity branch`
  2. **Mesure, trois listes.** `git fetch D:/development/repo/RacingGame/CasaEngine refs/remotes/origin/main:refs/remotes/origin/main` ; contrôler `git rev-parse origin/main` = `aac8911cf…` et `git merge-base origin/main chantier/render-fidelity` = `01cdf483f…`. Pour chacun des trois états, dans cet ordre : la branche (`chantier/render-fidelity`), la base (`git switch --detach 01cdf483f`), la cible (`git switch --detach origin/main`) : les deux solutions construites, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --logger trx`, total, 0 échec et **0 test ignoré** notés (un test GPU s'ignore quand aucun périphérique n'est disponible : un test ignoré dans un des trois états est un arrêt, les listes ne seraient pas comparables), liste des noms de tests extraite du `.trx` dans `artifacts/render-reunion/e0/` du worktree du jeu (hors git) : `tests-render.txt` (8458 attendus), `tests-base.txt` (8314 attendus), `tests-main.txt` (total `N0`). Chaque `git switch` part d'un arbre propre ; rien n'est écrit dans l'arbre hors des dossiers ignorés. Retour : `git switch chantier/render-fidelity`, `git status --porcelain` vide. Calculs notés : `A` = nombre de noms de `tests-render.txt` absents de `tests-base.txt` (144 attendus ; le nombre mesuré fait foi pour la suite) ; nombre de noms de `tests-base.txt` absents de `tests-render.txt` (0 attendu, sinon arrêt : la branche aurait retiré un test) ; nombre de noms de `tests-base.txt` absents de `tests-main.txt` (les tests qu'`origin/main` a supprimés ou renommés, attendu supérieur à 0, noté).
  3. **Note.** Statut ✅ et note (les trois totaux, `A`, les deux autres comptes) committés. Commit : `docs(ai-agent): record the test lists of the three states before the merge`
- Validation : `N0` et `A` notés ; les trois listes écrites ; `git status --porcelain` vide.

> Validation (2026-11-22).
> - Plan committé d'abord (`61e6e7abd`), arbre propre. `git fetch … refs/remotes/origin/main:refs/remotes/origin/main` : `origin/main` = `aac8911cf373e80f0f8b7c414919b2181b11f284`, base commune avec la branche `01cdf483f5ddbd73cd83b249bb61c2fb855f0ab8`.
> - Trois états construits et testés (`artifacts/render-reunion/e0/` du worktree du jeu : `e0_tests.sh`, `build-*.txt`, `test-*.txt`, `*.trx`), les deux solutions à 0 erreur dans chacun : **branche 8458 réussis** ; **base `01cdf483f` 8314 réussis** ; **cible `aac8911cf` : `N0` = 8562 réussis** ; 0 échec et 0 ignoré dans les trois.
> - **Écart signalé** : le premier lancement à la cible a rendu 1 échec sur 8562, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` (« A game command waited 10,16 ms »), le test audio à borne d'horloge déjà relevé comme instable (point ouvert O7 du plan `render-fidelity-tasks.md`), la machine étant chargée par les tests d'une autre session. Relancé une fois, sans rien changer : 8562 réussis, 0 échec. Les deux journaux sont gardés (`test-main-run1-flaky.txt`, `test-main.txt`).
> - **Écart signalé** : au retour de la cible, quatre fichiers de build restaient non suivis sur la branche (`CasaEngine.PerspectiveCameraSample.dll` et `.pdb` dans `Projects/OrientedSpriteSample/` et `Projects/PerspectiveCameraSample/`) : le build de la solution à la cible les écrit dans des dossiers que seul le `.gitignore` d'`origin/main` ignore. Ce sont des sorties de build ; ils ont été supprimés, l'arbre est propre. La règle « rien n'est écrit hors des dossiers ignorés » ne tient donc que dans l'état extrait lui-même.
> - Listes de noms (`e0_lists.py`, depuis les `.trx`, comparées en multi-ensembles : six noms de cas de théorie apparaissent deux fois dans chaque liste) : `tests-render.txt` 8458, `tests-base.txt` 8314, `tests-main.txt` 8562. **`A` = 144** noms de la branche absents de la base (`tests-added-by-render.txt`) ; **0** nom de la base absent de la branche ; **19** noms de la base absents de la cible (les tests qu'`origin/main` a supprimés ou renommés). Liste attendue après la fusion : `tests-expected-merged.txt`, **8706** noms (`N0` + `A`).

### ⏳ E1 — Renuméroter les ADR 0146, 0147 et 0148

- Objectif : P2 du plan du jeu, avant la fusion, quand les mentions à changer désignent encore les décisions de la branche.
- Fichiers : `docs/decisions/0146-a-lit-pbr-material-can-carry-its-own-flat-ambient-colour.md` → `0154-…`, `0147-the-directional-shadow-can-be-projected-in-perspective-from-a-virtual-light.md` → `0155-…`, `0148-the-colour-pipeline-gains-brightness-contrast-and-colour-offset-settings.md` → `0156-…` (`git mv`) ; `docs/decisions/README.md` ; les fichiers du relevé (code, shaders et tests : commentaires seulement).
- Ce qui change : `ADR-0146` → `ADR-0154`, `ADR-0147` → `ADR-0155`, `ADR-0148` → `ADR-0156`, et les trois débuts de nom de fichier dans tout lien. Ajouté : dans chaque ADR, une ligne après `- **Source**` (`- Renumbered from ADR-0146 on 2026-11-22 when origin/main was merged (its ADR-0146 is another decision)`, de même pour les deux autres) ; dans l'index, le titre de chaque ligne reçoit `(numbered ADR-0146 until 2026-11-22)`, la ligne étant placée sous son nouveau numéro.
- **Ce qui ne change pas** (liste fermée) : le plan clos `ai-agent/tasks/render-fidelity-tasks.md`, qui garde les numéros sous lesquels les tâches ont été faites et reçoit en tête une phrase donnant les trois correspondances ; ce plan-ci ; les lignes « Renumbered from » et « numbered … until » que la tâche ajoute.
- Étapes : un script refait le relevé (`git grep -n -E "ADR-014[678]|014[678]-"`, hors `MGUI` et `NvgSharp`), échoue si un fichier attendu ne contient aucune mention, remplace, ajoute les lignes ; puis `git merge-tree --write-tree --name-only origin/main HEAD` refait et sa liste de conflits notée.
- Validation : recherche large hors des deux plans nommés : il ne reste que les trois lignes « Renumbered from » et les trois titres de l'index ; tout lien Markdown de `docs/` et de `ai-agent/` vers `decisions/014[678]-` ou `decisions/015[456]-` mène à un fichier qui existe ; les deux solutions à 0 erreur et les tests à 8458 (seuls des commentaires et des documents changent : le compte ne bouge pas ; les deux shaders dont un commentaire change, `LitPbr.fx` et `Tonemap.fx`, sont recompilés par le build) ; **la liste des conflits prévus ne contient que `docs/decisions/README.md` et `ai-agent/README.md`**, sinon ⚠️ avant E2.
- Commit : `docs(decisions): renumber the render fidelity records 0146 to 0148 to 0154 to 0156 before merging origin/main`

### ⏳ E2 — Fusion d'`origin/main`

- Objectif : `chantier/render-fidelity` contient `aac8911cf`, se construit, et ne perd aucun test.
- Étapes :
  1. `git merge --no-ff --no-commit origin/main`. Conflits attendus et résolution : `docs/decisions/README.md` → toutes les lignes des deux côtés dans l'ordre des numéros, les notes de bas d'index des deux côtés, plus une note sur la renumérotation du 2026-11-22 ; `ai-agent/README.md` → les lignes des deux côtés. Tout autre conflit : `git merge --abort`, ⚠️.
  2. **Quatre adaptations attendues**, et elles seules : (i) `ColorAdjustmentPipelineGpuTests.cs:202` : `var camera = new ArcBallCameraComponent();` devient `var camera = new PerspectiveCameraComponent();`, suivi, comme dans `FxaaGpuTests.cs:321-327` d'`origin/main`, du `SetPositionAndTarget` que ce montage y fait avant `OnScreenResized` (mêmes arguments que là-bas) ; (ii), (iii), (iv) dans `ColorPipelineSettingsTests.cs`, les trois lignes des tests `ColorAdjustment_*` que la branche a ajoutées (`:772`, `:781`, `:794` avant la fusion ; elles se repèrent par leur texte dans le fichier fusionné, où ce sont les seules occurrences restantes d'`ArcBallCameraComponent`) : `new ArcBallCameraComponent()` devient `new PerspectiveCameraComponent()`, comme `origin/main` l'a fait pour les autres appels de `RenderView` du même fichier ; rien d'autre de ces lignes ni de ces fichiers ne change. **Contrôle** : les adaptations sont faites à la main après la fusion automatique et après l'indexation des deux fichiers de conflit résolus ; avant de les indexer, `git diff -- CasaEngine.Tests` (modifications non indexées) montre exactement cinq lignes changées dans ces deux fichiers : les quatre remplacements et la ligne `SetPositionAndTarget` ajoutée. **Toute autre erreur de build** (un type supprimé ailleurs, une signature changée) n'est pas adaptée : `git merge --abort`, ⚠️, le relevé était faux.
  3. Les deux solutions à 0 erreur ; `dotnet test --logger trx` : **`N0` + `A` réussis, 0 échec, 0 ignoré**, et la liste des noms est exactement `tests-main.txt` plus les noms de `tests-render.txt` absents de `tests-base.txt` (P6 du plan du jeu). Les cas GPU des réglages de couleur passent sans autre changement que le montage de caméra : leurs valeurs attendues ne dépendent pas de la caméra (fond uni).
  4. Shaders : avant le commit de fusion, `git diff <commit de E1> -- CasaEngine/Content/Shaders` est **vide** (le commit de E1 est le premier parent de la fusion ; la fusion n'apporte aucun changement de shader). Contre `d3c479021`, la tête d'avant ce plan, seules diffèrent les lignes de commentaire que E1 a renumérotées (`LitPbr.fx:61` et `:578`, `Tonemap.fx:17`), ce qui est noté. Les tests se contrôlent par le diff non indexé de l'étape 2, pas contre le premier parent, où paraîtraient aussi les changements d'`origin/main`.
  5. Commit de fusion. Puis la branche est copiée (P1 du plan du jeu). Le statut et la note de la tâche sont committés après les étapes 6 et 7, dans un second commit (`docs(ai-agent): record the validation of the merge of origin/main`) ; la « tête fusionnée » des tranches R3 et R4 du plan du jeu est la tête de la branche à ce moment-là.
  6. Démos, sous le verrou de lancement, depuis le build de la fusion : `Static shadow validation demo` en orthographique puis en perspective (variables de `artifacts/render-fidelity/t4/demo_run.sh` du worktree du jeu) et `Colour pipeline demo` dans les quatre états de `t5/demo_run.sh`. Attendu : sorties 0 ; en perspective l'image diffère de l'orthographique ; en `LinearHdr` la capture aux valeurs de l'original suit la formule appliquée à la capture neutre à 1 niveau près hors du rectangle d'interface ; en `Legacy` les deux captures sont identiques. Les captures ne sont pas comparées à l'octet à celles de T4 et T5 : les caméras des démos ont changé de type.
  7. **Vérification indépendante** (`verifier` frais) : la fusion contient les deux lignes, se construit, la liste des tests est celle que la règle de P6 donne depuis les trois listes de E0 et son total `N0` + `A`, aucun test de la branche n'a été affaibli (les quatre adaptations et elles seules), les shaders sont ceux du premier parent, l'index des ADR est cohérent, rien n'est poussé.
- Validation : `git merge-base --is-ancestor aac8911cf HEAD` et `git merge-base --is-ancestor d3c479021 HEAD` rendent vrai ; total des tests ; verdict **CONFIRMED** ou constats dispositionnés.
- Commit : `chore(engine): merge origin/main (simple cameras) into the render fidelity branch`

### ⏳ E3 — Clôture

- Objectif : plan et index à jour ; branche copiée.
- Étapes : statuts et notes ; ligne de `ai-agent/README.md` ; ce plan est archivé si le plan du jeu se clôt.
- Validation : `git status --porcelain` vide ; la branche du dépôt du checkout principal est à la tête du clone.
- Commit : `docs(ai-agent): close the merge of origin/main into the render fidelity branch`

---

## Points ouverts

| Réf | Sujet | Tâche |
|---|---|---|
| O1 | Avance de `main` sur la branche fusionnée, et push : à l'auteur. | E3 |
