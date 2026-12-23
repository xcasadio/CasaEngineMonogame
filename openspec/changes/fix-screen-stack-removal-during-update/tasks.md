# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `chantier/screen-stack-removal-during-update`, depuis `main` (`59e3f0065`).

Préalable : correction approuvée et lancée par l'auteur le 2026-12-23.

## 1. Correction

- [x] ✅ 1.1 Écrire `CasaEngine.Tests/UI/ScreenStackUpdateTests.cs` (écrans qui comptent leurs `Update` et agissent sur la pile pendant le leur), le lancer en échec sur le code actuel, puis corriger `ScreenStack.Update` (curseur corrigé par les retraits, `design.md` décision 1) et faire passer `Remove`, `Pop` et `RemoveBuilt` par la même méthode de retrait.

  Validation : tests nouveaux en échec avant la correction pour les scénarios de retrait, verts après ; un test vérifie l'absence d'allocation de `ScreenStack.Update` ; tests `UI` verts ; build `CasaEngine.MonoGame.sln`.

  Fait : `ScreenStack` garde l'indice de la boucle (`_updateIndex`) ; `Pop`, `Remove` et `RemoveBuilt` retirent par `RemoveAt`, qui le recule quand l'indice retiré est inférieur ou égal. 11 tests dans `ScreenStackUpdateTests` : 6 en échec avant la correction (retrait de soi-même, d'un écran déjà mis à jour, sous un écran modal, retrait puis ajout et ajout puis retrait, retrait hors boucle après un retrait dans la boucle), 11 verts après. Tests filtrés `CasaEngine.Tests.UI` et `Dialogue` : 918 réussis. Build `CasaEngine.MonoGame.sln` : 0 erreur.

## 2. Décision et documentation

- [x] ✅ 2.1 ADR-0359 (le retrait pendant la mise à jour de la pile ne fait sauter aucun écran ; modifie ADR-0082), statut d'ADR-0082, index `docs/decisions/README.md`.

  Validation : `bash Tools/check-docs.sh --strict`.

  Fait : ADR-0359 (`Proposed`), statut d'ADR-0082 « Amended by ADR-0359 », deux lignes de l'index. `bash Tools/check-docs.sh --strict --only` sur les trois fichiers : 0 violation.

- [ ] ⏳ 2.2 Retirer la limite de `docs/engine/data-driven-screens.md` (`open_screen` et `close_screen` dans une même liste ; `close_screen` d'un écran qui n'est pas au sommet) et mettre à jour son en-tête `Verified against`.

  Validation : `bash Tools/check-docs.sh --strict` ; builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; suite complète `CasaEngine.Tests` (tests d'allocation connus instables en parallèle relancés seuls) ; `openspec validate fix-screen-stack-removal-during-update --strict`.
