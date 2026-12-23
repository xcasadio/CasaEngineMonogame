# Tasks

Mêmes règles et builds que `add-subtractive-particle-blend`. **Quatrième** changement du chantier : il utilise la direction de déplacement d'`add-mesh-particle-rotation`. Tests ciblés : `CasaEngine.Tests.Particles.` et, pour la partie 3, `CasaEngine.Tests.Effects.`. Aucun code avant l'approbation du plan. La partie 3 attend la fusion de l'autre chantier des éléments d'effet et le numéro de version `.vfx` réservé par le coordinateur.

## 1. Panneau étiré

- [ ] ⏳ 1.1 Ajouter le mode, ses réglages et leur format en version 8. Validation : aller-retour, refus sous la version 8 avec le chemin, octets inchangés pour chaque `.particle` de `Projects/`.
- [ ] ⏳ 1.2 Dessiner le panneau étiré. Validation : scénarios de la spec, caméra perspective et orthographique, pivot, `Local` et `World`, orbite et radiale, trait sans vitesse, dégradé, rebond, dessin à l'heure de l'horloge, limites, aucune allocation ; les autres modes restent identiques. Build runtime.
- [ ] ⏳ 1.3 Ajouter les lignes de l'inspecteur. Validation : tests de visibilité, de modification, d'annulation et de sauvegarde. Build éditeur.

## 2. Ruban de particule

- [ ] ⏳ 2.1 Écrire la géométrie commune du ruban, sans état. Elle couvre les deux côtés (`camera`, `axis`) et la gigue. Validation : tests des coins partagés, de la largeur, d'un virage, d'un ruban vertical, d'une gigue rejouée, de points confondus et d'une vue dans l'axe, sans valeur non finie.
- [ ] ⏳ 2.2 Permettre à un paquet de désigner plusieurs quads explicites et de porter une intensité HDR. Validation : les tests du `trail` existant restent verts sans modification (`VisualEffectTrailDrawTests`), test GPU d'un ruban HDR, capacité réservée et rendue.
- [ ] ⏳ 2.3 Ajouter le module `trail`, sa validation et son format. Validation : aller-retour, valeurs par défaut non écrites, refus de chaque erreur de la spec avec son chemin.
- [ ] ⏳ 2.4 Échantillonner les rubans : tête, distance minimale, queue, fin de la particule, places réservées. Validation : scénarios de la spec en `Update` et en `Step` ; mort et réemploi d'une place ; identité sans module ; aucune allocation par pas.
- [ ] ⏳ 2.5 Dessiner les rubans : extraction, instantané, limites, décalage d'origine. Validation : pause, retour arrière, dessin à l'heure de l'horloge, `ShiftEntities`, tri parmi d'autres particules ; mesure de coût pour 500 rubans de 32 points, notée ici. Build runtime.
- [ ] ⏳ 2.6 Ajouter le module à l'inspecteur et à la vue d'ensemble. Validation : tests d'ajout, de retrait, de modification, d'annulation et de sauvegarde. Build éditeur, capture de fenêtre par handle.

## 3. Élément `trail` d'un `.vfx`

- [ ] ⏳ 3.1 Établir par un test ce que fait un décalage d'origine sur un `trail` existant, puis déplacer ses points avec le groupe. Validation : le test échoue avant la correction ; sinon, la tâche est close avec ce constat. Tests `VisualEffectTrail*` verts.
- [ ] ⏳ 3.2 Ajouter `mode`, les réglages du mode `line`, `source_element` et `subtractive` au modèle, au validateur et au format. Validation : aller-retour, refus de chaque erreur avec son chemin, octets inchangés pour chaque `.vfx` de `Projects/`.
- [ ] ⏳ 3.3 Échantillonner et dessiner le mode `line` : ancre ou élément suivi, ordre de mise à jour, horloge, tête interpolée, fin. Validation : scénarios de la spec, horloge du jeu et temps du monde, pause, redémarrage, ruban soustractif sur les deux pipelines (test GPU), aucune allocation. Build runtime.
- [ ] ⏳ 3.4 Ajouter ces réglages à l'inspecteur d'effet, avec le renommage de la référence. Validation : tests de modification, d'annulation, de sauvegarde, de renommage et de suppression de l'élément suivi. Build éditeur, capture de fenêtre par handle.

## 4. Démos et documentation

- [ ] ⏳ 4.1 Ajouter pluie étirée, traits convergents à dégradé, comètes et ruban vertical en orbite à `ParticleModulesDemo`, et un projectile suivi d'un ruban à gigue à `EffectAssetDemo`, avec leurs assets. Validation : démos lancées et capturées. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 4.2 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-particle-ribbons-and-stretch --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0409 en `Accepted` par l'auteur ou le coordinateur ; l'ADR-0380 renvoie alors à elle.
- `openspec archive add-particle-ribbons-and-stretch` après la fusion, après les trois premiers changements.
