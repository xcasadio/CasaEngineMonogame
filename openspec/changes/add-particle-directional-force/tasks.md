# Tasks

Aucun code avant l'accord du coordinateur sur ce changement. Tests ciblés par tâche ; chaque test nouveau échoue sans le code. La suite complète est lancée par le relecteur.

## 1. Runtime

- [ ] ⏳ 1.1 Force `directional`, repère, intégration exacte et format version 9. Validation : chaque scénario de la spec, en `Update` et en `Step`, en simulation `Local` et `World`, avec et sans `WorldEmissionRotation` ; moment de courbe contre une intégration fine ; identité au bit près sans la force ; octets inchangés pour chaque `.particle` de `Projects/` ; aucune allocation par pas ; coût mesuré avant et après. Build runtime. ADR-0464 `Proposed` dans le même commit.

## 2. Éditeur

- [ ] ⏳ 2.1 Lignes du groupe **Forces** et flèche de l'aperçu. Validation : tests du choix, de la courbe, de l'enregistrement, de la relecture et de l'annulation ; test de la géométrie de la flèche, miroir et intensité négative compris. Build éditeur.

## 3. Démo et documentation

- [ ] ⏳ 3.1 Un état 7 dans `ParticleModulesDemo` (deux émetteurs qui tournent, l'un en `local`, l'autre en `world`) et un `.particle` d'exemple. Validation : démo lancée et capturée ; reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 3.2 Documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-particle-directional-force --strict`.

## Workflow follow-up

- Archiver `add-particle-forces` avant ce changement.
- Recette de l'auteur, puis ADR-0464 en `Accepted` par l'auteur ou le coordinateur.
