Branche `fix/collision-volume-rotation` depuis la tête de `fix/tilemap-leftovers` (`ed8593c57`). Approbation de l'auteur du 2026-12-24 : « 1 centre / 2 ne change rien ».

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## 1. Rotation des volumes

- [x] ✅ 1.1 Règle partagée (`Collision2d`) et corps des tuiles. Validation : tests de corps rouges avant.
- [x] ✅ 1.2 Corps des sprites statiques. Validation : tests de corps rouges avant.
- [x] ✅ 1.3 Dessins de collision : debug des sprites, surcouche des sprites, surcouche Collisions de la carte. Validation : tests des coins rouges avant.
- [x] ✅ 1.4 Import Tiled. Validation : valeurs calculées à la main, rouges avant.
- [x] ✅ 1.5 ADR-0443 et docs.
- [x] ✅ 1.6 Relecture indépendante : contour de débogage sous miroir (test rouge avant), tests de dessin à 30 degrés aux coins ordonnés, angle changé en jeu sous une échelle non uniforme, documents.
- [x] ✅ 1.7 Contre-relecture : contacts conservés quand un angle change la taille d'un corps, taille sans dérive (tests rouges avant), portée du relevé.
- [x] ✅ 1.8 Échelle nulle pendant qu'un angle change : le corps d'un sprite statique garde sa forme tant qu'un axe de la taille est nul, puis prend la bonne taille. Validation : 4 cas rouges avant (`ArgumentException` à chaque `Update`). La création d'un corps à échelle nulle levait déjà `ArgumentException` (`BepuShapeCache.ValidateScale`) : inchangée.
  - Suite complète le 2026-12-24 sur `c723ddb4b` (`integration/collision-volume-rotation`), par groupes sous le chien de garde, graphiques compris : les deux solutions et `CasaEngine.Tests.csproj` à 0 erreur ; 18654 tests, 18654 réussis, 0 échec, 0 ignoré ; pic de 18 objets USER et 17 GDI, aucun arrêt, aucune relance. Le script sort en 1 pour le seul groupe `Diagnostics`, qui ne contient aucun test.

## Points ouverts
