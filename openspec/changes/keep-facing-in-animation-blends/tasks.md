Branche `fix/keep-facing-in-animation-blends`, depuis `main`, worktree séparé. Plan approuvé par l'auteur le 2027-01-01. Les tâches sont menées sur `fix/animation-and-screen-veil`.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## 1. Correction

- [x] ✅ 1.1 Mélanger le balancement comme la pose (D1 à D4).
  Dépend de : accord de l'auteur ; ne pas mener en même temps que la correction des événements à l'envers (même fichier `AnimationController.cs`).
  Fichiers : ceux de la section « Impact » ; nouveau `AnimationBlendFacingTests.cs` dans `CasaEngine.Tests/Animation/` ; documents, ADR et son index, ligne S14 de la couverture.
  Validation : tests rouges d'abord, avec les quatre rythmes de `proposal.md`, graphe et fondu, 30, 60 et 120 mises à jour par seconde ; demi-tour interrompu, pirouette, clip seul inchangé ; aucune allocation ; tests existants du root motion verts sans changer leurs attentes ; `CasaEngine.MonoGame.sln` compile.
  Commit : `fix(animation): keep the facing of the character through a blend`

## 2. Fin

- [x] ✅ 2.1 Essai joué par l'agent et validation.
  Dépend de : 1.1.
  Fichiers : ce fichier.
  Validation : `AnimationBlendDemo` en mode root motion appliqué, captures avant et après plusieurs fondus, orientation notée ; relecture indépendante ; tests ciblés `Animation.` ; `openspec validate --all` ; `check_docs.py --strict`. L'auteur reçoit les captures et décide.
  Commit : `docs(openspec): record the validation of the facing in blends`
  Fait le 2027-01-01. Le dépôt n'a aucune marche à root motion (la racine de `Soldier` ne bouge pas, et la page root motion de la démo passe par un calque) : essai avec un banc temporaire dans `AnimationBlendDemo`, non committé, où le lacet réel des hanches de la marche (5,5°) est reporté sur la racine et une avancée ajoutée. Huit allers-retours (0,35 s de marche, 0,25 s de repos, fondus de 0,2 s) : sans la correction 6,4° par aller-retour, 51,5° au bout de huit, marche déviée de 54° ; avec elle 0°, marche droite, même longueur (150).
  Relecture indépendante : CONFIRMED, avec un défaut corrigé ensuite (un changement de `Loop` en cours de lecture tournait le personnage).

## Points ouverts

- **Q1.** Corriger cette limite, acceptée dans l'ADR-0579 ? Conseil : oui, la dérive peut atteindre 49° et non 6°. **Réponse de l'auteur du 2027-01-01 : oui.**
