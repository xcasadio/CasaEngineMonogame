# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `chantier/screen-stack-removal-during-update`, depuis `main` (`59e3f0065`).

Préalable : correction approuvée et lancée par l'auteur le 2026-12-23.

## 1. Correction

- [ ] ⏳ 1.1 Écrire `CasaEngine.Tests/UI/ScreenStackUpdateTests.cs` (écrans qui comptent leurs `Update` et agissent sur la pile pendant le leur), le lancer en échec sur le code actuel, puis corriger `ScreenStack.Update` (curseur corrigé par les retraits, `design.md` décision 1) et faire passer `Remove`, `Pop` et `RemoveBuilt` par la même méthode de retrait.

  Validation : tests nouveaux en échec avant la correction pour les scénarios de retrait, verts après ; un test vérifie l'absence d'allocation de `ScreenStack.Update` ; tests `UI` verts ; build `CasaEngine.MonoGame.sln`.

## 2. Décision et documentation

- [ ] ⏳ 2.1 ADR-0359 (le retrait pendant la mise à jour de la pile ne fait sauter aucun écran ; modifie ADR-0082), statut d'ADR-0082, index `docs/decisions/README.md`.

  Validation : `bash Tools/check-docs.sh --strict`.

- [ ] ⏳ 2.2 Retirer la limite de `docs/engine/data-driven-screens.md` (`open_screen` et `close_screen` dans une même liste ; `close_screen` d'un écran qui n'est pas au sommet) et mettre à jour son en-tête `Verified against`.

  Validation : `bash Tools/check-docs.sh --strict` ; builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` ; suite complète `CasaEngine.Tests` (tests d'allocation connus instables en parallèle relancés seuls) ; `openspec validate fix-screen-stack-removal-during-update --strict`.
