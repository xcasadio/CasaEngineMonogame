# Tasks

Mêmes règles et builds que `add-subtractive-particle-blend`. **Quatrième** changement du chantier : il utilise la direction de déplacement d'`add-mesh-particle-rotation`. Tests ciblés : `CasaEngine.Tests.Particles.` et, pour la partie 3, `CasaEngine.Tests.Effects.`. Plan approuvé par le coordinateur le 2026-12-24 pour les parties 1 et 2 ; la partie 3 attend aussi son accord. La partie 3 attend la fusion du chantier des éléments d'effet et prend la version de `.vfx` qui suit son dernier numéro.

## 1. Panneau étiré

- [x] ✅ 2.2 (faite avant 1.2) Permettre à un paquet de désigner plusieurs quads explicites et de porter une intensité HDR. Validation : les tests du `trail` existant restent verts sans modification (`VisualEffectTrailDrawTests`), test GPU d'un quad explicite HDR, capacité réservée et rendue.
- [x] ✅ 1.1 Ajouter le mode, ses réglages et leur format en version 8. Validation : aller-retour, refus sous la version 8 avec le chemin, octets inchangés pour chaque `.particle` de `Projects/`.
- [x] ✅ 1.2 Dessiner le panneau étiré (après la tâche 2.2). Validation : scénarios de la spec, caméra perspective et orthographique, pivot, `Local` et `World`, orbite et radiale, convergence et anneau dès la naissance, trait sans vitesse, dégradé, intensité 2,0, flipbook et miroir, rendu sans texture, réserve de quads, rebond, dessin à l'heure de l'horloge, limites, aucune allocation ; les autres modes restent identiques. Build runtime.
- [x] ✅ 1.3 Ajouter les lignes de l'inspecteur. Validation : tests de visibilité, de modification, d'annulation et de sauvegarde. Build éditeur.

## 2. Ruban de particule

- [x] ✅ 2.1 Écrire la géométrie commune du ruban, sans état. Elle couvre les deux côtés (`camera`, `axis`) et la gigue. Validation : tests des coins partagés, de la largeur, d'un virage, d'un ruban vertical, d'une gigue rejouée, de points confondus et d'une vue dans l'axe, sans valeur non finie.
- [x] ✅ 2.3 Ajouter le module `trail`, sa validation et son format. Validation : aller-retour, valeurs par défaut non écrites, refus de chaque erreur de la spec avec son chemin.
- [x] ✅ 2.4 Échantillonner les rubans : tête, distance minimale, queue, fin de la particule, places réservées. Validation : scénarios de la spec en `Update` et en `Step` ; mort et réemploi d'une place ; particule d'un sous-émetteur ; émetteur arrêté sans particule vivante, dans `Step`, `Update` et `UpdateBounds` ; identité sans module ; aucune allocation par pas.
- [x] ✅ 2.5 Dessiner les rubans : extraction, instantané, limites, décalage d'origine. Validation : pause, retour arrière, dessin à l'heure de l'horloge, `ShiftEntities`, tri parmi d'autres particules ; mesure de coût pour 500 rubans de 32 points, dans un seul état puis alternés avec leurs particules sous deux textures, et mémoire réservée, notées ici. Si l'envoi des sommets doit changer, il devient une tâche à part. Build runtime. Coût mesuré en Release, 500 rubans de 31 quads (15 500 quads) : dessin 0,9 ms en un seul appel, 0,2 ms pour les seules particules ; rubans et particules alternés sous deux textures, 1 000 appels, 4,4 ms (médianes, CPU). Extraction 1,1 ms par image au lieu de 0,06, sans coût visible sur le pas. Mémoire réservée : 552 Kio au lieu de 84 pour l’émetteur, 115 au lieu de 80 pour l’instantané. L’envoi des sommets ne change pas : le coût suit le nombre d’appels.
- [x] ✅ 2.6 Ajouter le module à l'inspecteur et à la vue d'ensemble, avec le total des points. Validation : tests d'ajout, de retrait, de modification, d'annulation et de sauvegarde. Build éditeur, capture de fenêtre par handle.

## 3. Élément `trail` d'un `.vfx`

- [x] ✅ 3.1 Établir par un test ce que fait un décalage d'origine sur un `trail` existant, puis déplacer ses points avec le groupe. Validation : le test échoue avant la correction ; sinon, la tâche est close avec ce constat. Tests `VisualEffectTrail*` verts. Constat : les points restaient à l’ancienne place ; ils suivent désormais quand l’entité de l’élément est dans le groupe décalé.
- [x] ✅ 3.2 Ajouter `mode`, les réglages du mode `line`, `source_element` et `subtractive` au modèle, au validateur et au format. Validation : aller-retour, refus de chaque erreur avec son chemin, octets inchangés pour chaque `.vfx` de `Projects/`. Version 17 (`LineTrailVersion`).
- [x] ✅ 3.3 Échantillonner et dessiner le mode `line` : ancre ou élément suivi, ordre de mise à jour, horloge, tête interpolée, fin. Validation : scénarios de la spec, horloge du jeu et temps du monde, pause, redémarrage, ruban soustractif et couleur HDR sur les deux pipelines (test GPU), ancre `camera` refusée, aucune allocation. Build runtime. La borne à 1 de la couleur est levée pour tous les `trail` (bande comprise, sans condition de version) ; jusqu’à 1, le paquet et les coins sont ceux d’avant. Un décalage d’origine déplace aussi la tête du mode `line`.
- [x] ✅ 3.4 Ajouter ces réglages à l'inspecteur d'effet, avec le renommage de la référence, et le choix du fond à l'aperçu d'effet. Validation : tests de modification, d'annulation, de sauvegarde, de renommage et de suppression de l'élément suivi. Build éditeur, capture de fenêtre par handle. Fait avec `capture.window` (pilotage à distance), sur une copie de `SkinnedAnimationSample` : réglages du mode `line`, aperçu joué sur fond clair.

## 4. Démos et documentation

- [x] ✅ 4.1 Ajouter pluie étirée, traits convergents à dégradé, comètes et ruban vertical en orbite à `ParticleModulesDemo`, et un projectile suivi d'un ruban à gigue à `EffectAssetDemo`, avec leurs assets. Validation : démos lancées et capturées. Reste 🧪 jusqu'à la recette de l'auteur. États 5 (pluie, traits) et 6 (comètes, ruban en orbite) lancés et capturés, avec leurs quatre assets. Le projectile suivi d’un ruban à gigue d’`EffectAssetDemo` (`projectile_ribbon.vfx`, version 17, capturé au pas 11) est fait. Reste la recette de l’auteur. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 4.2 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check_docs.py` et `openspec validate add-particle-ribbons-and-stretch --strict`. Faite pour les particules (moteur, architecture, éditeur, démos), puis pour `visual-effects.md` et sa ligne de couverture, y compris la levée de la borne à 1 de la couleur des `trail`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0409 en `Accepted` par l'auteur ou le coordinateur ; l'ADR-0380 renvoie alors à elle.
- `openspec archive add-particle-ribbons-and-stretch` après la fusion, après les trois premiers changements.
