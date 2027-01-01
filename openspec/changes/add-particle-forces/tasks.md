# Tasks

Mêmes règles, builds et tests ciblés que `add-subtractive-particle-blend`. **Deuxième** changement du chantier. Plan approuvé par le coordinateur le 2026-12-24.

## 1. Runtime

- [x] ✅ 1.1 Ajouter la moyenne exacte de `FloatCurve` entre deux temps. Validation : tests avec courbe constante (valeur exacte), linéaire, à plusieurs clés, bornes hors des clés, intervalle nul, et accord entre un intervalle et ses morceaux.
- [x] ✅ 1.2 Ajouter le modèle des forces, sa validation et son format en version 8. Validation : aller-retour de chaque type, valeurs par défaut non écrites, refus de chaque erreur de la spec avec son chemin, octets inchangés pour chaque `.particle` de `Projects/`.
- [x] ✅ 1.3 Intégrer les forces dans `Integrate` et tirer les intensités. Validation : chaque scénario de la spec, en `Update` et en `Step`, en `Local` et en `World` ; identité au bit près sans force (`ParticlePlaybackIdentityTests`, `ParticleLegacyBaselineTests`) ; retour arrière et pause de l'horloge ; dessin interpolé (`ParticleRenderClockTests`) ; décalage d'origine ; vie hors de la grille des pas ; aucune allocation par pas ; mesure de coût notée ici. Build runtime. Mesure (Debug, 1000 particules, un pas) : 0,26 ms sans force, 0,90 ms avec les quatre types et leurs courbes, aucune allocation.
- [x] ✅ 1.4 Accepter les forces avec un sol. Validation : scénarios de la spec, tirages nombreux à 15, 30 et 60 pas par seconde (aucune traversée, aucune valeur non finie), repos automatique et explicite, rebonds sous gravité verticale identiques au bit près, accélération horizontale gardée dans un petit rebond. Si le code contredit la décision 6, la tâche passe en ⚠️.

## 2. Éditeur

- [x] ✅ 2.1 Ajouter le groupe **Forces** et son entrée dans la vue d'ensemble. Validation : tests d'ajout, de retrait, d'ordre, de modification, d'annulation et de sauvegarde. Build éditeur.
- [x] ✅ 2.2 Dessiner le repère de la force sélectionnée dans l'aperçu. Validation : test de la géométrie du repère, absence dans la miniature, capture de fenêtre par handle. La miniature n'utilise pas la vue standard et n'a pas de sélection : le repère ne peut pas y paraître.

## 3. Démo et documentation

- [x] ✅ 3.1 Ajouter à `ParticleModulesDemo` une aspiration, un tourbillon, un anneau en orbite, une convergence depuis une coquille et une spirale montante à rayon variable, avec leurs `.particle` dans `Projects/SampleProject/Particles`. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur. Lancée et capturée le 2026-12-24 (états 2 et 3) ; attend la recette de l'auteur. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 3.2 Mettre à jour les documents de « Documentation Impact », dont les limites : orbite inclinée avec un sol, vitesse radiale avec orbite, échelle en `Local`. Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-particle-forces --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0439 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive add-particle-forces` après la fusion.
