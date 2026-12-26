# Tasks

Mêmes règles et builds que `add-subtractive-particle-blend`. **Cinquième** changement du chantier, après `add-particle-ribbons-and-stretch`. Tests ciblés : `CasaEngine.Tests.Particles.` et `CasaEngine.Tests.Effects.`. Plan approuvé par le coordinateur le 2026-12-24 ; le code attend son accord.

## 1. Runtime

- [ ] ⏳ 1.1 Ajouter `smoothing` aux deux formats, avec sa validation. Validation : aller-retour, refus de chaque erreur avec son chemin, budget, octets inchangés pour chaque `.particle` et `.vfx` de `Projects/`.
- [ ] ⏳ 1.2 Ajouter la courbe à la géométrie commune et l'utiliser pour les trois rubans. Validation : scénarios de la spec, points confondus, deux échantillons seulement, pas de boucle, écart du segment de bout mesuré et noté ici, sous 2,5 cm sur un arc de 1 m de rayon à 30 degrés par échantillon, pause et retour arrière, aucune allocation ; tests des rubans sans lissage verts sans modification. Build runtime.

## 2. Éditeur, démo et documentation

- [ ] ⏳ 2.1 Ajouter le réglage aux deux inspecteurs. Validation : tests de modification, d'annulation et de sauvegarde. Build éditeur.
- [ ] ⏳ 2.2 Montrer l'arc avec et sans lissage dans `EffectAssetDemo`. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 2.3 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check_docs.py` et `openspec validate add-smoothed-trails --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0418 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive add-smoothed-trails` après la fusion.
