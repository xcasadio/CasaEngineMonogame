Branche `fix/tilemap-leftovers` depuis `6d4092c0d`. Approbation de l'auteur du 2026-12-24 : « oui aux trois, pousse puis corrige toute la liste ».

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## 1. Défauts

- [x] ✅ 1.1 Cadrage hors écran d'une carte tournée. Validation : tests de cadrage à 30 et 90 degrés dans le plan ; `TileMap.` vert.
- [x] ✅ 1.2 `zOffset` mis à l'échelle Z sur le chemin aligné. Validation : test à 0,05 rouge avant ; carte ordinaire inchangée.
- [x] ✅ 1.3 Corps d'une tuile retournée, refaits quand les drapeaux changent. Validation : tests de corps rouges avant.
- [x] ✅ 1.4 Calque trié et tri dynamique d'une carte en miroir. Validation : test de soumission rouge avant.
- [ ] ⏳ 1.5 Ordre des calques hors écran après un demi-tour autour de Y. Validation : test de profondeur rouge avant.
- [ ] ⏳ 1.6 Carte en miroir sur un seul axe visible. Validation : test graphique gardé, en série ; état GPU restauré ; carte ordinaire identique pixel pour pixel.

## Points ouverts

- 1.3 : rotation propre d'un volume rectangle (`Collision2d.Rotation`) : aucun code ne l'applique ; pivot (centre ou coin haut gauche) et sens ? Non faite tant que l'auteur n'a pas répondu.
- 1.1 : une carte vue par la tranche (au sol) a une boîte plate ; que doit montrer la surface ?
