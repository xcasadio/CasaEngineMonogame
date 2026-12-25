# Tasks

Branche `feat/visual-effect-beam`, depuis `origin/main` `8741947ee`. Une première version du plan a été approuvée le 2026-12-24 ; l'auteur a demandé le code le 2026-12-25. Le plan est révisé le même jour (bruit continu, longueur visible, graine du lancer), relu, puis approuvé avec réserves par le coordinateur ; les réserves sont écrites ici, et `texture_cells` est retiré au profit d'une texture répétée et défilée.

Chaque tâche est un commit, avec ses tests. Builds : `CasaEngine.MonoGame.sln` pour la partie 1, `CasaEngine.Editor.MonoGame.sln` en plus pour la partie 2. Tests ciblés : `CasaEngine.Tests.Effects.`, puis les classes d'éditeur touchées ; les tests graphiques en série. La suite complète est lancée par le relecteur (3.1).

## 1. Runtime

- [x] ✅ 1.1 Ajouter l'élément `beam`, tous ses réglages, la piste `visible_length` et l'accès à `uv_offset` au modèle, au validateur et au format, version 13. Le lancement d'un effet qui a un `beam` est refusé avec un message clair jusqu'à la tâche 1.3. Validation : aller-retour, valeurs par défaut non écrites, refus de chaque ligne de « Valeurs acceptées » avec son chemin, clé inconnue d'un autre élément refusée, version 12 refusée, octets inchangés pour chaque `.vfx` de `Projects/`. Résultat : 2026-12-25, 416 tests de format et 160 tests d'édition des effets, aucun échec.
- [x] ✅ 1.2 Écrire la forme du faisceau, sans état : axes, points, tirage qui saute ou qui passe en douceur, défilement, coupe à la longueur visible, branches, coordonnées de texture. Validation : tests purs de chaque loi de la spec, dont continuité, bornes, éclair vertical, vers le haut et presque vertical, longueur nulle, instant sur un tirage, défilement négatif, un seul segment qui défile, âge d'une heure, pousse d'une branche partie à 0,9, départ fixe quand la forme défile, tout sommet dans la boîte pour un faisceau de 0,1 m et de 10 m. Résultat : forme calculée à partir de la graine, de l'âge et des deux bouts ; 33 tests de forme passent.
- [x] ✅ 1.3 Lire les deux ancres et dessiner le faisceau, avec les pistes, les limites, la réserve de quads et la texture répétée du renderer. Validation : même forme à 15 et 60 pas par seconde et au temps du monde pour un `start_seconds` hors pas, bout attendu compris ; dernier intervalle dessiné à la fin de l'élément, de l'effet et de la cutscene ; `scale_by` sur `visible_length` ; deux os d'une même entité, cible détruite, bout illisible au départ, `follow` faux, horloge du jeu et temps du monde, forme et longueur interpolées entre deux pas, pause, redémarrage, fin de l'élément, décalage d'origine, culling par un bout et par le milieu, trois mélanges, couleur HDR et texture répétée (tests GPU), particules existantes inchangées, capacité réservée et rendue, aucune allocation. Mesure notée ici : dix faisceaux de 16 segments à trois branches. Résultat : 2026-12-25, tests d'effets, de particules, de cutscenes et d'horloge de rendu sans échec, tests graphiques compris. Mesure : dix faisceaux de 16 segments à trois branches, 350 quads sur 380 réservés, 225 µs par vue en Debug (le meilleur de 400 dessins), rien d'alloué.
- [x] ✅ 1.4 Ajouter `random_seed` au modèle et au format, et tirer une graine de 0 à 2^24 à chaque lancer, source remplaçable sur le `CutsceneDirector`. Validation : dix lancers différents, chacun rejoué avec sa graine, graines extrêmes, paramètre `seed` prioritaire, paramètre invalide, version 12 refusée, particules et tirages d'os compris, effets sans l'option inchangés. Résultat : 2026-12-25, 1193 tests de lancement, d'aperçu et de format des effets et des cutscenes, aucun échec. Les deux aperçus demandent déjà au directeur de garder la graine du fichier (`DrawsEffectSeeds`).

## 2. Éditeur, démo et documentation

- [x] ✅ 2.1 Partager les éditeurs de courbe et de dégradé de l'inspecteur de particules, sans changer leur comportement. Validation : tests existants de l'inspecteur de particules verts sans modification. Résultat : 2026-12-25, 118 tests des inspecteurs de particules et d'effet et de leur timeline, sans en modifier aucun ; classe `CurveAndGradientEditors`.
- [ ] ⏳ 2.2 Ajouter le `beam` et `random_seed` à l'inspecteur d'effet, à la liste des éléments et à l'aperçu : rôles des deux bouts, cadrage, graine du fichier dans l'aperçu d'effet et dans celui de cutscene. Validation : tests d'ajout, de modification, d'annulation et de sauvegarde de chaque réglage, aperçus relancés identiques avec une graine au-delà de 2^24, capture de fenêtre par handle.
- [ ] ⏳ 2.3 Ajouter dix éclairs qui se dessinent depuis le ciel et l'arc entre deux mains à `EffectAssetDemo`, avec leurs assets. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 2.4 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-visual-effect-beam --strict`.

## 3. Intégration

- [ ] ⏳ 3.1 Relecture, puis les deux builds, la suite complète par `Tools/test-resources/run-test-groups.sh` et `openspec validate --all --strict`, par le relecteur. Validation : résultats notés ici.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0416 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive` après la fusion, après les cinq autres changements du chantier des particules, dans leur ordre.
