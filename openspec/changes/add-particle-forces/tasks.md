# Tasks

Mêmes règles, builds et tests ciblés que `add-subtractive-particle-blend`. **Deuxième** changement du chantier. Aucun code avant l'approbation du plan.

## 1. Runtime

- [ ] ⏳ 1.1 Ajouter l'intégrale exacte de `FloatCurve` entre deux temps. Validation : tests avec courbe constante, linéaire, à plusieurs clés, bornes hors des clés, et égalité entre un intervalle et la somme de ses morceaux.
- [ ] ⏳ 1.2 Ajouter le modèle des forces, sa validation et son format en version 8. Validation : aller-retour de chaque type, valeurs par défaut non écrites, refus de chaque erreur de la spec avec son chemin, octets inchangés pour chaque `.particle` de `Projects/`.
- [ ] ⏳ 1.3 Intégrer les forces dans `Integrate` et tirer les intensités. Validation : chaque scénario de la spec, en `Update` et en `Step`, en `Local` et en `World` ; identité au bit près sans force (`ParticlePlaybackIdentityTests`, `ParticleLegacyBaselineTests`) ; retour arrière et pause de l'horloge ; dessin interpolé (`ParticleRenderClockTests`) ; décalage d'origine ; aucune allocation par pas ; mesure de coût notée ici. Build runtime.

## 2. Éditeur

- [ ] ⏳ 2.1 Ajouter le groupe **Forces** et son entrée dans la vue d'ensemble. Validation : tests d'ajout, de retrait, d'ordre, de modification, d'annulation et de sauvegarde. Build éditeur.
- [ ] ⏳ 2.2 Dessiner le repère de la force sélectionnée dans l'aperçu. Validation : test de la géométrie du repère, absence dans la miniature, capture de fenêtre par handle.

## 3. Démo et documentation

- [ ] ⏳ 3.1 Ajouter à `ParticleModulesDemo` une aspiration, un tourbillon, un anneau en orbite, une convergence depuis une coquille et une spirale montante à rayon variable, avec leurs `.particle` dans `Projects/SampleProject/Particles`. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 3.2 Mettre à jour les documents de « Documentation Impact », dont la limite « pas de force avec un sol ». Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-particle-forces --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0407 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive add-particle-forces` après la fusion.
