# Tasks

**Dernier** changement du chantier. Mêmes règles, builds et tests ciblés que `add-effect-mesh-background-layer`. Aucun code avant l'approbation du plan.

## 1. Runtime

- [x] ✅ 1.1 Ajouter `end_anchor` au format : données, lecteur et validation communs à tout élément à deux ancres. Validation : aller-retour, refus avec leur chemin, octets inchangés pour chaque `.vfx` de `Projects/`. Build runtime. **Fait :** Effects 727/727 on 2026-12-24
- [x] ✅ 1.2 Ajouter `path`, `path_progress` et la loi du chemin en fonctions pures (`EffectPath.cs`). Validation : scénarios d'avance, d'arc, d'onde et d'orientation, distance nulle, verticale, monde Z en haut. Build runtime. **Fait :** Effects 762 on 2026-12-24, no failure
- [x] ✅ 1.3 Jouer le trajet pour `mesh` et `particles`. Validation : ancres mobiles, figées et perdues, centre d'un groupe, deux os d'une entité, `step_start`, vitesse ; dernière image avant la fin sur une horloge de rendu, pour la fin de vie, la fin de l'effet et `at_arrival: end` ; ancre illisible au départ ; refus au lancement d'une ancre reçue de l'appelant ; horloges communes ou non, plusieurs cadences, aucune allocation ; naissances en `World` pendant le trajet relevées ici ; un effet sans trajet donne les mêmes positions au bit près. Build runtime. **Fait :** Effects 789, cutscenes 3119 on 2026-12-24, no failure. Particles of the World born in the same step share one point, that of the step: a fast element leaves a wake in packets

## 2. Éditeur

- [x] ✅ 2.1 Ajouter la seconde ancre, le groupe « Path » et la piste à l'inspecteur et à la timeline. Validation : ajout et retrait en une entrée d'annulation, sauvegarde, raisons des refus. Build éditeur. **Fait :** Inspector 73, effect services and preview 105 on 2026-12-24, no failure
- [x] ✅ 2.2 Ajouter la seconde entité d'aperçu et le tracé du chemin. Validation : rôles liés, réglages jamais enregistrés, retour arrière. Build éditeur. **Fait :** Inspector 73, effect services and preview 107, runtime 739 on 2026-12-24, no failure. The preview has a second entity for the roles that only an end anchor names, and draws the path of the selected element

## 3. Sample et documentation

- [x] ✅ 3.1 Ajouter `AnchorPath.vfx` : projectile en cloche orienté, orbe ondulante, charge entre deux mains, arrivée sur un groupe. Validation : captures ; 🧪 jusqu'à la recette. **Fait :** Fichiers écrits par `Tools/generate-effect-element-samples.py`. Données relues à l'identique (50 tests), aperçu prêt et chaque élément montré (5 tests graphiques) le 2026-12-24, captures par la démo elle-même. Recette acceptée par l'auteur le 2026-12-24. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 3.2 Mettre à jour la documentation et le suivi. Validation : contrôles de `Tools/check-docs.sh`, `openspec validate --strict`. **Fait :** Contrôles de documentation sans violation de ce chantier, `openspec validate --strict` réussi le 2026-12-24

## 4. Intégration du chantier

- [ ] ⚠️ 4.1 Lancer les deux builds complets, la suite de tests entière une seule fois (avec l'accord du coordinateur) et `openspec validate <id> --strict` pour les cinq changements, puis faire relire le chantier par un agent indépendant. Validation : sorties et verdict notés ici. **État au 2026-12-24 :** builds runtime et éditeur sans erreur, `~Tests.Effects` 700/700, `~VisualEffectPreview` 67/67, les cinq changements valides en `--strict`. `main` intégré le même jour (format 12, versions 10 et 11 lues) : trois builds sans erreur, `~Tests.Effects` 768/768, groupes Particles, Scene, Cutscenes, EditorServices, Rendering, Application, Audio et Editor réussis, chaque sample d'effet lancé et capturé, sauf trois effets d'aperçu de l'éditeur couverts par les tests. Suite entière lancée une fois sur l'arbre qui intègre aussi `origin/main` `dfe004303` (`6cc33b68e`) : 18 421 tests réussis sur 18 422, aucun ignoré ; l'échec, le garde-fou des fenêtres d'allocation sur quatre tests de ce chantier, est corrigé et relancé avec eux. Reste la relecture indépendante.
  **Lot jour 5 :** Suite complète du lot jour 5 (`integration/day-lot-5`, `c5f60d1e6`, MGUI `04be13f5`) le 2027-01-01, par groupes sous le chien de garde : MGUI 5973 tests réussis (24 groupes), moteur 25447 (43 groupes), aucun échec ni test ignoré ; les deux solutions 0 erreur, `openspec validate --all` 126/126, `check_docs.py --strict` 0. La case reste ouverte : le verdict de la relecture indépendante de tout le chantier n'est pas noté ici.

## Workflow follow-up

- Passage de l'ADR-0411 à `Accepted`.
- `openspec archive add-effect-element-path` après la fusion.
