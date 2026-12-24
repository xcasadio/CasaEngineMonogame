Branche `fix/static-sprite-mirror-and-zero-size` depuis `9c891b8ae`. Accord de l'auteur du 2026-12-24.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## 1. Corrections

- [x] ✅ 1.1 Sprites statiques et animés en miroir dessinés. Validation : 4 tests graphiques rouges avant, verts après.
- [x] ✅ 1.2 Taille nulle : pas d'exception, corps différés. Validation : tests rouges avant.
- [x] ✅ 1.3 ADR-0447 et documentation. Validation : `openspec validate --all` ; contrôle des documents par un script hors dépôt.
- [x] ✅ 1.4 Compilations, tests ciblés, essai dans l'éditeur.
  - 2026-12-24 : les deux solutions et le projet de test à 0 erreur ; tests ciblés Rendering, Physics, Scene, TileMap, Animation et Sprite : 5273 réussis sur 5273 ; `openspec validate --all` 40/40 ; contrôle des documents sans violation ; essai capturé. Pas de suite complète.

## Points ouverts
