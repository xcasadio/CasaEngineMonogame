# Plan agent IA — Passe plein écran sur une vue dessinée dans une cible

Suite de `screen-feedback-pass-tasks.md` (ADR-0284). La passe plein écran avec historique ne s'applique aujourd'hui qu'à une vue dessinée dans le back buffer. Une vue à résolution virtuelle tamponnée (`BufferedFit`, `BufferedIntegerFit`, ADR-0087) est dessinée dans la cible de sa surface, puis montrée par son présentateur : la passe la refuse et affiche l'image vivante avec un avertissement. Le jeu qui a demandé la passe dessine justement sa vue ainsi.

L'auteur a demandé le 2026-12-05 de faire tout ce plan, de la rédaction à la fusion locale : « Fais tous le plan ». Les points P1 → P5 sont des propositions de l'agent, couvertes par cette demande.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

La passe d'ADR-0284 s'applique aussi à une vue cible dont la surface est une cible de rendu (`RenderTargetSurface`), sur la cible de cette surface, à sa taille (la taille virtuelle pour une vue tamponnée), après l'interface et avant le présentateur. Rien ne change pour une vue dessinée dans le back buffer.

## État vérifié du dépôt (2026-12-05)

- `main` = `26faf0bb` (`git log --oneline -1`), fusion locale de la passe d'ADR-0284, non poussée. Branche `feature/screen-feedback-render-target-view` à créer depuis `main`.
- Arbre de travail : deux dossiers non suivis préexistants, `Projects/PixelUiSample/.casaeditor/` et `Projects/SpriteCutsceneSample/.casaeditor/`. Ne pas les indexer.
- **Vue tamponnée** : `DefaultRuntimeViewBootstrapper.cs:62-80` crée, pour un mode tamponné, une `RenderTargetSurface` à la taille virtuelle et un `VirtualResolutionPresenter` ; la vue a cette surface. `RenderTargetSurface.IsBackBuffer` vaut faux (`RenderTargetSurface.cs:36`), sa cible est `RenderTarget` (`:42`, `IRenderSurface.cs:16-17`).
- **Éligibilité actuelle** : `FrameCapturePlanner.cs:24-31`, la passe exige `SurfaceIsBackBuffer` et `InitialTargetIsBackBuffer` ; `RenderPipeline.cs:409-420` construit les entrées (`SurfaceIsBackBuffer: view.Surface.IsBackBuffer`). Une vue tamponnée est donc inéligible : avertissement `RenderPipeline.cs:427-430`.
- **Où finit l'image d'une vue sur cible** : en `Legacy`, `pipeline.RenderView` dessine dans la surface appliquée (`RenderPipeline.cs:453-461`) ; en HDR, le tonemap écrit dans la surface de la vue (`ColorPipelineDestination.ViewSurface`, `ColorPipelinePlanner.cs:20-21` et `:78-80`). L'interface est dessinée dans la même cible.
- **Insertion de la passe** : `RenderPipeline.cs:585-599`, après `RenderHdrView`/`RenderView` ; le présentateur est appelé plus loin (`:666-669`), après le retour à la cible initiale (`:640-643`).
- **Vue cible** : `ScreenFeedbackComponent.cs:39`, la vue active ; `IsTargetView` vient de `retention.TargetView` (`RenderPipeline.cs:417`), la vue active aussi dans `CasaEngineGame` (remarque P4 n° 2 du plan précédent, reportée).
- Dernier ADR : 0284 ; le prochain numéro est 0285.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | ADR-0284 reste la règle : passe générique, effet asset du jeu, entrées standard, cadence, historique, règle unique de sortie. Ce plan n'élargit que l'éligibilité. |
| D2 | « Fais tous le plan » (auteur, 2026-12-05) : rédaction, exécution, vérification et fusion locale dans `main`, sans push. |

## Points proposés (couverts par D2)

| Réf | Proposition de l'agent |
|---|---|
| P1 | **Second cas d'éligibilité** : vue cible, `ClearColorBuffer`, surface qui n'est pas le back buffer et qui a une cible de rendu non nulle, rectangle non vide. La cible initiale ne compte pas : une vue sur cible pose sa propre cible. La cible de scène n'est **pas** forcée dans ce cas. Le premier cas (back buffer) est inchangé. |
| P2 | **Cible de la passe** : dans le second cas, la passe lit et réécrit la cible de la surface de la vue (`view.Surface.RenderTarget`), à la taille de son rectangle. L'historique est à cette taille. Le présentateur montre ensuite la sortie. |
| P3 | **Image figée** : la retenue d'ADR-0086 reste réservée au back buffer ; une vue sur cible n'est jamais retenue, la passe n'y croise donc pas la retenue. |
| P4 | **Avertissement** : le texte nomme les deux cas acceptés. Toujours un seul avertissement par `Start`. |
| P5 | **ADR-0285** (`Proposed`, puis `Accepted` à la fusion) : la passe s'applique aussi à une vue dessinée dans sa propre cible. ADR-0284 n'est pas réécrite. |

## Règles d'exécution pour l'agent

- **Branche dédiée `feature/screen-feedback-render-target-view`**, créée depuis `main`. Ne jamais committer sur `main` ; la fusion de T3.1 est une avance rapide.
- **Une seule tâche à la fois**, icône `🚧` avant, `✅`, `🧪` ou `⚠️` après, note de validation, un commit par tâche qui inclut ce fichier.
- **Ne jamais pousser.**
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` (et `CasaEngine.Editor.MonoGame.sln` si un shader ou du contenu change) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- `git add` fichier par fichier ; code, commits, docs et ADR en anglais ; ce plan en français.
- **Nommage** : aucun nom de jeu, de décompilation ou de projet parent dans un fichier, un commit, un ADR ou ce plan.
- Rappel moteur : pas d'allocation ni de LINQ dans les chemins chauds ; états GPU restaurés.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- Build des deux solutions : 0 erreur, pas de nouvel avertissement.
- Tests : tous verts, nouveaux tests compris.
- Démo « Screen feedback demo » : les cas d'ADR-0284 passent toujours en `Legacy` et en HDR, avec les mêmes empreintes de référence sans passe ; le nouveau cas « vue tamponnée » passe par prédiction exacte lue dans la cible de la surface.

---

## Phase 1 : décision et code

### ✅ T1.1 ADR-0285
- Objectif : ADR-0285 (`Proposed`) qui fixe P1 à P4 ; ligne dans `docs/decisions/README.md` ; ligne de ce plan dans `docs/tasks/README.md`.
- Validation : `bash Tools/check-docs.sh --strict`, 0 violation.
- Commit : `docs(adr): let the full-screen pass run on a view drawn into its own target`.
- Note de validation : ADR-0285 (`Proposed`) écrite, index des ADR et index des plans à jour ; `bash Tools/check-docs.sh --strict` : 0 violation.

### ✅ T1.2 Décision pure
- Objectif : `FrameCaptureInputs` reçoit l'information « la surface a une cible de rendu » ; `FrameCapturePlan` dit si la passe s'applique sur la surface (second cas), sans forcer la cible de scène ; `ScreenFeedbackEligible` vaut vrai dans l'un ou l'autre cas.
- Fichiers : `CasaEngine/Framework/Rendering/FrozenFrames/FrameCaptureInputs.cs`, `FrameCapturePlan.cs`, `FrameCapturePlanner.cs`, `RenderPipeline.cs` (construction des entrées seulement), tests `FrameCapturePlannerTests`.
- Validation : tests du second cas (éligible, et chaque condition manquante), tests existants inchangés.
- Commit : `feat(rendering): decide the screen feedback pass for a view drawn into its own target`.
- Note de validation : `FrameCapturePlannerTests` : 46 réussis (dont 5 nouveaux cas du second cas) ; build `CasaEngine.MonoGame.sln` : 0 erreur. Garde temporaire dans `RenderPipeline` (la passe ne s'exécute pas encore sur la surface), retirée en T1.3.

### ✅ T1.3 Pipeline
- Objectif : la passe s'exécute sur `view.Surface.RenderTarget` dans le second cas, en `Legacy` et en HDR, avant le présentateur ; avertissement mis à jour (P4).
- Fichiers : `RenderPipeline.cs`, tests GPU `ScreenFeedbackPipelineGpuTests`.
- Validation : tests GPU : une vue sur `RenderTargetSurface` de 320 × 240 avec la passe active a, dans sa cible, la sortie de l'effet ; un tour sans pas garde la sortie ; `Stop` rend l'image vivante ; historique à la taille de la surface ; sans passe, la cible est identique au chemin d'avant.
- Commit : `feat(rendering): run the screen feedback pass on a view drawn into its own target`.
- Note de validation : tests GPU `ScreenFeedbackPipelineGpuTests` sur une `RenderTargetSurface` 320 × 240, en `Legacy` et en HDR : sortie de l'effet dans la cible, tour sans pas, `Stop`, historique à la taille de la surface, changement de taille, sans passe identique ; cas du back buffer inchangés ; builds des deux solutions : 0 erreur ; suite complète 10909 réussis, 2 échecs intermittents (un test OpenAL de perte de périphérique, un test physique sans allocation) réussis au second passage.

## Phase 2 : preuve et documentation

### ✅ T2.1 Démo
- Objectif : la « Screen feedback demo » gagne un cas de vue tamponnée (une variable d'environnement le choisit), prédit exactement comme les autres, la lecture se faisant dans la cible de la surface de la vue.
- Fichiers : `CasaEngine.Demos/Demos/ScreenFeedbackDemo.cs` (et ce dont il a besoin dans la démo seulement).
- Validation : démo PASS en `Legacy` et en HDR, dans les deux cas de vue ; empreintes de référence sans passe inchangées.
- Commit : `test(demos): prove the screen feedback pass on a buffered view`.
- Note de validation : démo PASS (`result=PASS`) en `Legacy` et `LinearHdr`, vue `BackBuffer` (empreintes de référence sans passe inchangées : Legacy 73C9A5DB…2642D0, HDR F089B538…E4345B7) et vue `Buffered` (`CASAENGINE_DEMO_VIEW=Buffered`, lecture dans la cible de la surface à 320 × 240 ; empreintes sans passe Legacy AE782704…89E04D0, HDR DE3F8254…EA4AF) ; la rétention et la capture ne s'appliquent pas à la vue tamponnée, leurs tours et contrôles sont omis dans ce cas.

### ✅ T2.2 Documentation
- Objectif : `docs/engine/screen-feedback-pass.md` (éligibilité, cible, limites, preuve) cite ADR-0285.
- Validation : `bash Tools/check-docs.sh --strict`, 0 violation.
- Commit : `docs(engine): document the screen feedback pass on a view drawn into its own target`.
- Note de validation : `docs/engine/screen-feedback-pass.md` cite ADR-0285 (éligibilité, cible, limites, preuve) ; `bash Tools/check-docs.sh --strict` : 0 violation.

## Phase 3 : fusion

### ✅ T3.1 Fusion locale
- Objectif : après une vérification indépendante CONFIRMED, ADR-0285 passe en `Accepted` (commit sur la branche), puis `main` avance rapidement sur la branche. Pas de push.
- Commit : `docs(adr): accept the full-screen pass on a view drawn into its own target`.
- Note de validation : vérification indépendante CONFIRMED (builds 0 erreur, suite complète verte hors tests instables connus repassés, démo PASS dans les quatre cas, empreintes du back buffer inchangées) ; ADR-0285 `Accepted` ; `main` avance rapidement, pas de push.

## Points ouverts

| Réf | Question | Statut |
|---|---|---|
| O1 | Aucun pour l'instant. | — |
