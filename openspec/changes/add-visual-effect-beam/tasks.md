# Tasks

Mêmes règles et builds que `add-subtractive-particle-blend`. **Dernier** changement du chantier, après `add-particle-ribbons-and-stretch`. Tests ciblés : `CasaEngine.Tests.Effects.`. Plan approuvé par le coordinateur le 2026-12-24 ; le code attend son accord. La tâche 1.1 attend la fusion du chantier des éléments d'effet : elle en reprend la clé de la seconde ancre et la version de `.vfx` suivante (voir `proposal.md`, « Coordination »).

## 1. Runtime

- [ ] ⏳ 1.1 Ajouter l'élément `beam` au modèle, au validateur et au format. Validation : aller-retour, valeurs par défaut non écrites, refus de chaque erreur avec son chemin, octets inchangés pour chaque `.vfx` de `Projects/`.
- [ ] ⏳ 1.2 Calculer et dessiner le faisceau. Validation : scénarios de la spec, deux os d'une même entité, longueur nulle, horloge du jeu et temps du monde, pause, redémarrage, décalage d'origine, trois mélanges, couleur HDR, ancre `camera` refusée, aucune allocation. Build runtime.
- [ ] ⏳ 1.3 Ajouter les branches. Validation : départ sur un point intérieur, longueur et angle bornés, forme rejouée, capacité réservée et rendue.

## 2. Éditeur, démo et documentation

- [ ] ⏳ 2.1 Ajouter le `beam` à l'inspecteur et à la liste des éléments. Validation : tests d'ajout, de modification, d'annulation et de sauvegarde. Build éditeur, capture de fenêtre par handle.
- [ ] ⏳ 2.2 Ajouter l'arc entre deux mains et l'éclair vers une cible à `EffectAssetDemo`. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 2.3 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-visual-effect-beam --strict`.

## 3. Intégration du chantier

- [ ] ⏳ 3.1 Faire tourner une seule fois, pour les six changements : les deux builds, la suite complète par `Tools/test-resources/run-test-groups.sh`, `openspec validate --all --strict`. Validation : résultats notés ici, sans autre processus de test en parallèle.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0416 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive` des six changements après la fusion, dans leur ordre.
