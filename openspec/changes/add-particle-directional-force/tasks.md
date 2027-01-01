# Tasks

Change approuvé par le coordinateur le 2026-12-25. Tests ciblés par tâche ; chaque test nouveau échoue sans le code. La suite complète est lancée par le relecteur.

## 1. Runtime

- [x] ✅ 1.1 Force `directional`, repère, intégration exacte et format version 10. Validation : chaque scénario de la spec, en `Update` et en `Step`, en simulation `Local` et `World`, avec et sans `WorldEmissionRotation` ; moment de courbe contre une intégration fine ; identité au bit près sans la force ; octets inchangés pour chaque `.particle` de `Projects/` ; aucune allocation par pas ; coût mesuré avant et après. Build runtime. ADR-0548 `Proposed` dans le même commit. Fait le 2026-12-25 : 1182 tests de particules réussis ; neuf mutations du code (runtime, format, éditeur) font chacune échouer au moins un test. Mesure (Debug, 1000 particules, un pas) : 0,43 ms sans force, 1,09 ms avec les quatre types d'avant, 1,21 ms avec une directionnelle de plus, aucune allocation. Direction nulle refusée avec son chemin ; gravité et force ensemble, et repères mélangés, testés.

## 2. Éditeur

- [x] ✅ 2.1 Lignes du groupe **Forces** et flèche de l'aperçu. Validation : tests du choix, de la courbe, de l'enregistrement, de la relecture et de l'annulation ; test de la géométrie de la flèche, miroir et intensité négative compris. Build éditeur. Fait le 2026-12-25 : build éditeur réussi. La flèche est vérifiée par sa géométrie, pas par une capture de l'éditeur.

## 3. Démo et documentation

- [x] ✅ 3.1 Un état 7 dans `ParticleModulesDemo` (deux émetteurs qui tournent, l'un en `local`, l'autre en `world`) et un `.particle` d'exemple. Validation : démo lancée et capturée ; reste 🧪 jusqu'à la recette de l'auteur. Lancée et capturée le 2026-12-25 (deux instants) ; attend la recette de l'auteur. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 3.2 Documents de « Documentation Impact ». Validation : contrôles de `Tools/check_docs.py --strict` et `openspec validate add-particle-directional-force --strict`. Fait le 2026-12-25 : contrôles passés ; la ligne S19 de `docs/documentation-coverage.md` reste exacte.

## Workflow follow-up

- Archiver `add-particle-forces` avant ce changement, sa recette (tâche 3.1) est acceptée depuis le 2027-01-01.
- Recette de l'auteur, puis ADR-0548 en `Accepted` par l'auteur ou le coordinateur.
