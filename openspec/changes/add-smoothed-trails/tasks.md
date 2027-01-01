# Tasks

Mêmes règles et builds que `add-subtractive-particle-blend`. **Cinquième** changement du chantier, après `add-particle-ribbons-and-stretch`. Tests ciblés : `CasaEngine.Tests.Particles.` et `CasaEngine.Tests.Effects.`. Plan approuvé par le coordinateur le 2026-12-24 ; le code du ruban de particule (partie 1) est accordé le 2026-12-24, sur `chantier/smoothed-trails` ; la partie 2 touche `.vfx` et attend la fusion de la teinte de scène et des éléments d'effet.

## 1. Ruban de particule

- [x] ✅ 1.1 Ajouter `smoothing` au module `trail`, avec sa validation et son format. Validation : aller-retour, refus de chaque erreur avec son chemin, budget, octets inchangés pour chaque `.particle` de `Projects/`.
- [x] ✅ 1.2 Ajouter la courbe à la géométrie commune et l'utiliser pour le ruban de particule. Validation : scénarios de la spec, points confondus, deux échantillons seulement, pas de boucle, écart du segment de bout mesuré et noté ici, sous 2,5 cm sur un arc de 1 m de rayon à 30 degrés par échantillon, limites, instantané, aucune allocation ; tests des rubans sans lissage verts sans modification de ce qu'ils vérifient. Build runtime. Mesuré sur cet arc : environ 21 mm au plus dans les deux segments de bout, environ 2 mm dans les autres, contre 34 mm pour des segments droits.
- [x] ✅ 1.3 Ajouter le réglage à l'inspecteur de particules. Validation : tests de modification, d'annulation et de sauvegarde. Build éditeur.
- [x] ✅ 1.4 Montrer un arc rapide avec et sans lissage dans `ParticleModulesDemo`, avec son `.particle`. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur. Dernier état lancé et capturé : polygone à gauche, courbe à droite, même fin des deux côtés ; le segment de tête reste un peu plus droit que les autres. Reste la recette de l'auteur. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 1.5 Mettre à jour les documents des particules. Validation : contrôles de `Tools/check_docs.py` et `openspec validate add-smoothed-trails --strict`.

## 2. Élément `trail` d'un `.vfx`

- [x] ✅ 2.1 Ajouter `smoothing` à l'élément `trail`, avec sa validation et son format. Validation : aller-retour, refus de chaque erreur avec son chemin, octets inchangés pour chaque `.vfx` de `Projects/`. Version 17, la même que le mode `line` (proposal : « les mêmes versions » qu'`add-particle-ribbons-and-stretch`).
- [x] ✅ 2.2 Lisser les modes `band` et `line`. Validation : scénarios de la spec, pause et retour arrière, un paquet pour un ruban lissé, aucune allocation ; tests des rubans sans lissage verts sans modification. Build runtime. En `band`, les segments vivants restent dessinés entiers comme sans lissage (l'échantillon suivant ne donne que la direction) ; en `line`, la queue est coupée sur la courbe.
- [x] ✅ 2.3 Ajouter le réglage à l'inspecteur d'effet. Validation : tests de modification, d'annulation et de sauvegarde. Build éditeur.
- [x] ✅ 2.4 Montrer l'arc avec et sans lissage dans `EffectAssetDemo`. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur. Démo `EffectAssetDemo` (asset `arc_smoothing.vfx`) : capture prise au pas 8, arc lissé à gauche, arc en segments droits à droite. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 2.5 Mettre à jour `visual-effects.md` et sa ligne de couverture. Validation : contrôles de `Tools/check_docs.py` et `openspec validate add-smoothed-trails --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0418 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive add-smoothed-trails` après la fusion.
