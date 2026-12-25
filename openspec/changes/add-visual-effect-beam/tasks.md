# Tasks

Branche `feat/visual-effect-beam`, depuis `origin/main` `8741947ee`. Une première version du plan a été approuvée le 2026-12-24 ; l'auteur a demandé le code le 2026-12-25. Le plan est révisé le même jour (bruit continu, longueur visible, cases de texture, graine du lancer) : le code attend la relecture et l'accord du coordinateur.

Chaque tâche est un commit, avec ses tests. Builds : `CasaEngine.MonoGame.sln` pour la partie 1, `CasaEngine.Editor.MonoGame.sln` en plus pour la partie 2. Tests ciblés : `CasaEngine.Tests.Effects.`, puis les classes d'éditeur touchées ; les tests graphiques en série. La suite complète est lancée par le relecteur (3.1).

## 1. Runtime

- [ ] ⏳ 1.1 Ajouter l'élément `beam`, tous ses réglages, la piste `visible_length` et `random_seed` au modèle, au validateur et au format, version 13. Le lancement d'un effet qui a un `beam` est refusé avec un message clair jusqu'à la tâche 1.3. Validation : aller-retour, valeurs par défaut non écrites, refus de chaque erreur avec son chemin, clé inconnue d'un autre élément refusée, version 12 refusée, octets inchangés pour chaque `.vfx` de `Projects/`.
- [ ] ⏳ 1.2 Écrire la forme du faisceau, sans état : axes, points, tirage qui saute ou qui passe en douceur, défilement, coupe à la longueur visible, branches, cases de texture. Validation : tests purs de chaque loi de la spec, dont continuité, bornes, éclair vertical, vers le haut et presque vertical, longueur nulle, instant sur un tirage, défilement négatif, âge d'une heure, même forme pour toutes les cadences.
- [ ] ⏳ 1.3 Lire les deux ancres et dessiner le faisceau, avec les pistes, les limites et la réserve de quads. Validation : deux os d'une même entité, cible détruite, bout illisible au départ, horloge du jeu et temps du monde, forme et longueur interpolées entre deux pas, pause, redémarrage, fin de l'élément, décalage d'origine, culling par un bout et par le milieu, trois mélanges et couleur HDR (tests GPU), capacité réservée et rendue, aucune allocation. Mesure notée ici : dix faisceaux de 16 segments à trois branches.
- [ ] ⏳ 1.4 Tirer une graine à chaque lancer avec `random_seed`, source remplaçable sur le `CutsceneDirector`. Validation : dix lancers différents, chacun rejoué avec sa graine, paramètre `seed` prioritaire, particules et tirages d'os compris, effets sans l'option inchangés.

## 2. Éditeur, démo et documentation

- [ ] ⏳ 2.1 Partager les éditeurs de courbe et de dégradé de l'inspecteur de particules, sans changer leur comportement. Validation : tests existants de l'inspecteur de particules verts sans modification.
- [ ] ⏳ 2.2 Ajouter le `beam` et `random_seed` à l'inspecteur d'effet, à la liste des éléments et à l'aperçu : rôles des deux bouts, cadrage, graine du fichier. Validation : tests d'ajout, de modification, d'annulation et de sauvegarde de chaque réglage, aperçu relancé identique, capture de fenêtre par handle.
- [ ] ⏳ 2.3 Ajouter dix éclairs qui se dessinent depuis le ciel et l'arc entre deux mains à `EffectAssetDemo`, avec leurs assets. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 2.4 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-visual-effect-beam --strict`.

## 3. Intégration

- [ ] ⏳ 3.1 Relecture, puis les deux builds, la suite complète par `Tools/test-resources/run-test-groups.sh` et `openspec validate --all --strict`, par le relecteur. Validation : résultats notés ici. Premier passage du chantier des particules, avant la fusion `5f30df703`, sans les éléments d'effet ni les rayons : 16 448 tests en quinze groupes, aucun test ignoré ; un seul échec, `AllocationWindowGuardTests`, corrigé dans `b71f605ac`, puis ce groupe (144 tests) et les trois classes touchées (126 tests) relancés sans échec.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0416 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive` après la fusion, après les cinq autres changements du chantier des particules, dans leur ordre.
