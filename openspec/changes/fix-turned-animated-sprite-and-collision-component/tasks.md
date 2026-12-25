Branche `fix/turned-animated-sprite-and-collision-component` depuis `335a17128`. Accord de l'auteur du 2026-12-25.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## 1. Corrections

- [ ] ⚠️ 1.1 Image d'un sprite animé tournée avec son composant. Dépend de la fusion de `xcasadio/dbz-engine-union-main` (ADR-0467) : `World` y devient le défaut du sprite animé (O1). Aucun code ici. À tester à l'intégration : entité et composant tournés ; miroir, parent en miroir compris ; pièces d'une animation composée ; volumes de collision sur l'image ; fichiers enregistrés sans `orientation_mode`.
- [x] ✅ 1.2 Corps d'un composant de collision sous un parent en miroir, ADR-0461, documents. Validation : 17 tests rouges avant.
- [x] ✅ 1.3 Constats de la relecture de 2dc25153e : corps dynamique à échelle inégale, attaches d'os, mur de pilotage, empreinte du contrôleur, miroir posé en jeu, assertion rétablie. Tests rouges avant.
- [x] ✅ 1.4 Contre-relecture de 11626880b : rotation normalisée à la réécriture, composant détaché ou physique coupée par le rappel de fin de contact, contacts gardés quand le miroir ne bouge aucune fixture, limites d'ADR-0461. Tests rouges avant.

## Validation finale

2026-12-25, sur `2e6d58e79` (origin/main `bd3869c06` fusionné ; l'ADR de ce changement devient 0461). Les deux solutions compilent. Suite complète par `Tools/test-resources/run-test-groups.sh`, 39 groupes : 19537 réussis, 0 échec, 0 ignoré ; le groupe `Diagnostics` n'a aucun test. Aucun arrêt par le chien de garde. La tâche 1.1 reste bloquée, en attente de l'auteur.

## Points ouverts

- O1 (bloque 1.1). La branche non fusionnée `xcasadio/dbz-engine-union-main` (moteur utilisé par DBZ Legends) porte ADR-0467 (statut Proposed, 2026-12-23) : `SpriteOrientationMode` sur les deux composants de sprite, avec `Planar` par défaut pour le sprite animé (orientation du composant ignorée, rendu inchangé pour les projets existants) et `World` pour suivre la transformation. La correction demandée ferait tourner l'image par défaut, ce qui contredit ce défaut. Faut-il (a) intégrer ADR-0467 et ne rien corriger ici, `World` répondant au besoin ; (b) faire de `World` le défaut du sprite animé à l'intégration ; (c) faire tourner l'image dans main maintenant, et adapter ADR-0467 à la fusion ? **Réponse de l'auteur, 2026-12-25 : (b)**, `World` devient le défaut du sprite animé à l'intégration de la branche (ADR-0467).
