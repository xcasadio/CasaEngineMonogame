# Tasks

Une tâche = un commit atomique et buildable, qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked.

**Builds** : `dotnet build CasaEngine.MonoGame.sln` (« jeu ») et `dotnet build CasaEngine.Editor.MonoGame.sln` (« éditeur »). **Tests** : ciblés, selon `AGENTS.md` §6 ; les tests graphiques en série.

**Avant de commencer** : la police est choisie par l'auteur (Liberation Sans, 2026-12-31) ; les numéros ADR-0600 (ici) et ADR-0064 (MGUI) étaient libres au début de l'exécution ; l'ADR-0064 de MGUI ayant été pris entre-temps par la branche `feat/treeview-extra-selection`, celui de ce changement porte le numéro 0065.

**Première tâche : 1.1.** Aucun autre changement n'est nécessaire avant celui-ci.

## 1. MGUI

- [x] ✅ 1.1 Dans MGUI, remplacer Arial par Liberation Sans, famille `Sans`, avec son texte de licence. Commencer par le test rouge : une police livrée sans licence, ou dont la table `name` cite Microsoft ou Monotype, est refusée.
  - Dépend de : choix de la police.
  - Fichiers (MGUI) : `MGUI.Core/Content/Fonts/`, `MGUI.Core.Content.mgcb`, `FontManager.cs`, `MainRenderer.cs`, `MGUI.Samples/Game1.cs`, `MGUI.Editor.Host/EditorHostGame.cs`, `MGUI.Tests`, `Docs/decisions/0065-*.md`.
  - Validation : test rouge puis vert ; tests ciblés du texte et des thèmes de `MGUI.Tests` ; `MGUI.Samples` lancé une fois ; liste des caractères perdus écrite dans l'ADR.
  - Commit (MGUI) : `feat(fonts): ship Liberation Sans as the Sans family instead of Arial`
  - Fait : MGUI `5ea8a487` (branche `feat/sans-font-family`, depuis `04ab87fa`). Test rouge (3 échecs) puis vert ; tests `Text`, `Architecture`, `Styles`, thèmes animés et `Integration` : 3253 tests, 2 échecs sur `FSSLineBoxTests` aux tailles 8 et 9 (supposition propre à Arial, assouplie de `top < 0` à `top <= 0`), puis 15/15 ; `MGUI.Samples` lancé 12 s sans erreur.

## 2. Moteur et éditeur

- [x] ✅ 2.1 Mettre à jour la référence de MGUI, remplacer Tahoma dans le moteur, supprimer `tahoma.ttf` et `tahomabd.ttf`, copier les licences avec les polices, et ne plus lire Arial dans le dossier Windows. Test rouge d'abord : la même règle de licence, appliquée au contenu du moteur et de l'éditeur.
  - Dépend de : 1.1.
  - Fichiers : `CasaEngine/Content/`, `CasaEngine.Editor/Content/Content.mgcb`, `CasaEngineGame.cs`, `CasaRuntimeBackendServices.cs`, `TransformGizmoComponent.cs`, `Licences/`, tests qui lisent `arial.ttf` ou `tahoma.ttf`, ADR-0600 et son index, `docs/architecture/application-and-game-loop.md`.
  - Validation : builds jeu et éditeur ; tests ciblés `UI`, `Assets.BitmapFontLoaderTests`, `DebugTools`, `Video` ; `rg -i "tahoma|arial.ttf"` ne trouve plus rien hors des documents d'historique ; gizmos regardés dans l'éditeur.
  - Commit : `feat(fonts): replace Tahoma and Arial with Liberation Sans`
  - Fait : référence MGUI sur `5ea8a487`. Test rouge (2 échecs) puis vert. Builds jeu et éditeur sans erreur ; tests `UI`, `Assets.BitmapFontLoaderTests`, `Assets.ShippedFontsTests`, `DebugTools`, `Video`, `Rendering.DebugOverlay` et aperçu de dialogue : 1763 tests, 1756 verts et 7 rouges, tous sur les empreintes de pixels (`ReferenceDesktopFramePixels`), relevées en 2.2. Gizmos regardés dans l'éditeur sur une copie de SampleProject. Publication sur des dossiers de compilation vides : seules Liberation Sans et JetBrains Mono.
  - Trouvé : les sorties de contenu d'une compilation antérieure restent et sont publiées (Tahoma et Arial d'un dépôt déjà compilé) ; `Tools/publish-launcher.sh` refuse désormais une telle publication.
- [x] ✅ 2.2 Contrôler les écrans cités dans `proposal.md` : capture avant et après de chacun, correction de la mise en page seulement où un texte est coupé ou déborde. Relever de nouveau les empreintes de pixels après avoir regardé les images.
  - Dépend de : 2.1. Les captures « avant » se prennent sur le commit qui précède 2.1.
  - Fichiers : les `.xaml` qui en ont besoin, `ReferenceDesktopFramePixels.cs`, guide de l'interface de jeu, `docs/documentation-coverage.md`.
  - Validation : planche de captures comparées ; tests graphiques concernés ; `python -I Tools/check_docs.py --strict`.
  - Commit : `fix(ui): adjust the screens to the new default font`
  - Fait : 38 planches avant/après (écrans de SampleProject et de RPGDemo, démos, gizmo) regardées une par une : aucun texte coupé ni débordant avec la nouvelle police, aucun `.xaml` modifié, d'où le commit `test(ui)`. Empreintes de cette machine relevées après avoir regardé l'image ; les 42 tests de `DesktopFrameGpuAllocationTests` et `DrawTransactionRearmGpuTests` sont verts. Guide `data-driven-screens.md` et `documentation-coverage.md` mis à jour ; `check_docs.py --strict` sans violation.
  - Trouvé : les quatre écrans de SampleProject ont une racine XAML qui n'est pas une `Window` et ne s'ouvrent pas en jeu (antérieur à ce changement ; capturés en les enveloppant dans une copie). L'autre machine doit relever ses propres empreintes.

## 3. Essai de l'auteur (3 minutes)

- [x] ✅ 3.1 Montrer à l'auteur la planche de captures de 2.2, puis lui faire ouvrir le menu principal des démos et l'inventaire de SampleProject.
  - Dépend de : 2.2.
  - Attendu : aucun texte coupé, aspect accepté.
  - Commit : `docs(fonts): record the author's check of the new font`
  - Essai joué par l'agent à la place de l'auteur ; captures jugées et acceptées par l'auteur le 2027-01-01. Planches avant et après (`essai-polices-*`), menu principal des démos lancé par l'agent, inventaire de SampleProject capturé sur une copie où l'écran était placé dans une `Window`. L'auteur n'a pas ouvert lui-même les démos.
