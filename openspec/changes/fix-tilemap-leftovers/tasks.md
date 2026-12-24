Branche `fix/tilemap-leftovers` depuis `6d4092c0d`. Approbation de l'auteur du 2026-12-24 : « oui aux trois, pousse puis corrige toute la liste ».

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## 1. Défauts

- [x] ✅ 1.1 Cadrage hors écran d'une carte tournée. Validation : tests de cadrage à 30 et 90 degrés dans le plan ; `TileMap.` vert.
- [x] ✅ 1.2 `zOffset` mis à l'échelle Z sur le chemin aligné. Validation : test à 0,05 rouge avant ; carte ordinaire inchangée.
- [x] ✅ 1.3 Corps d'une tuile retournée, refaits quand les drapeaux changent. Validation : tests de corps rouges avant.
- [x] ✅ 1.4 Calque trié et tri dynamique d'une carte en miroir. Validation : test de soumission rouge avant.
- [x] ✅ 1.5 Ordre des calques hors écran après un demi-tour autour de Y. Validation : test de profondeur rouge avant.
- [x] ✅ 1.6 Carte en miroir sur un seul axe visible. Validation : test graphique gardé, en série ; état GPU restauré ; carte ordinaire identique pixel pour pixel.

## 2. Mineurs de la relecture

- [x] ✅ 2.1 Surcouche Collisions de l'éditeur : suit les retournements. Validation : test du rectangle rouge avant.
- [x] ✅ 2.2 Taille de la texture d'une carte tournée à échelle inégale. Validation : test rouge avant.
- [x] ✅ 2.3 Calques décalés en Z non rognés sur une carte inclinée. Validation : test de cadrage rouge avant.
- [x] ✅ 2.4 Parent en miroir sur Z et carte en demi-tour autour de Y visible. Validation : test rouge avant.
- [x] ✅ 2.5 Calque à tri dynamique d'une carte en miroir limité à la zone visible, sans allocation. Validation : test rouge avant.
- [x] ✅ 2.6 Test graphique : image d'une carte ordinaire exacte, culling des autres sprites inchangé. Validation : vert aussi sur le code de base.
- [x] ✅ 2.7 Relevé : TileMap3dDemo (échelle 0,05).

## Validation de l'intégration

Le 2026-12-24, sur `e791015af` (`integration/editor-tiles-2` : `origin/main` `456d9d4e2`, `fix/gizmo-cancel-and-child-bodies` et `fix/tilemap-leftovers`) : les deux solutions et `CasaEngine.Tests.csproj` à 0 erreur ; suite complète par groupes sous le chien de garde, graphiques compris : 18605 tests, 18605 réussis, 0 échec, 0 ignoré ; pic de 18 objets USER et 17 GDI, aucun arrêt. Le script sort en 1 pour le seul groupe `Diagnostics`, qui ne contient aucun test. `openspec validate --all` 38/38, contrôle rapide de documentation sans violation.

Un premier passage sur `fb712de37` avait un échec, `AllocationWindowGuardTests` : une fenêtre zéro allocation de `EditorPreviewDescendantBodyTests` s'ouvrait par une lecture directe du compteur ; corrigé par `67a86f9a0`.

## Points ouverts

- Clos, réponse de l'auteur du 2026-12-24, 1.3 : la rotation propre d'un volume rectangle (`Collision2d.Rotation`) pivote au centre ; elle fera l'objet d'un chantier séparé et n'est pas faite ici. Le sens de la rotation n'est pas précisé par cette réponse.
- Clos, réponse de l'auteur du 2026-12-24, 1.1 : une carte vue par la tranche reste comme aujourd'hui (surface vide).
- Non corrigé, relecture du 2026-12-24 : une carte en miroir X ou Y avec une échelle Z de 0 reste invisible (`TileMapComponent.IsMirrored` teste un déterminant négatif, nul ici). Cas dégénéré.
- Non corrigé : la surcouche triée d'une carte en miroir sans rotation est soumise en entier, sans tri de visibilité (`DrawSortedOverlayTiles` reçoit toute la carte). Coût seulement.
- Non corrigé (mineur 4 de la relecture) : une carte tournée après le premier rendu de sa surface n'est pas repeinte sans `Invalidate()` ; avec des tuiles animées, la cible est réallouée à chaque changement de taille pendant la rotation. Non documenté.
- Non corrigé (mineur 7) : avec un auto-tile dans un calque à tri dynamique, une carte en double miroir passe d'un dessin à plat à une exception à chaque dessin, comme une carte ordinaire (D3).
- Non corrigé (mineur 8) : en miroir Y, l'origine de la cellule est son bord bas ; la coordonnée de tri est décalée d'une tuile face aux entités par rapport à une carte ordinaire.
- Non corrigé (mineur 9) : un drapeau diagonal seul, ou une tuile sans collision, reconstruit le bloc de collision pour rien (corps refaits, contacts repris).
