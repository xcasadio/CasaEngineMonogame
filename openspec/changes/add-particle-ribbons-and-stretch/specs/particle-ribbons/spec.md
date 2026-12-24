## ADDED Requirements

### Requirement: Ruban derrière une particule

Un émetteur SHALL accepter un module `trail` qui dessine derrière chaque particule un ruban. La tête du ruban MUST être sur la particule. Aucun point plus vieux que `lifetime_seconds` ne SHALL être dessiné, la queue étant coupée par interpolation.

Source : ADR-0409

#### Scenario: Mouvement droit

- **WHEN** une particule avance à 4 m/s et que son ruban dure 0,5 s, avec assez de points
- **THEN** le ruban mesure 2 m, de la particule vers l'arrière, avec 15, 30 ou 60 pas par seconde

#### Scenario: Nombre de points atteint

- **WHEN** le ruban a `max_points` points et qu'un nouveau point naît
- **THEN** le plus vieux point est retiré, sans allocation

### Requirement: Largeur et couleur du ruban

La largeur SHALL valoir `width` multipliée par `width_over_trail`, et la couleur `color_over_trail`, à l'âge relatif du point, 0 à la tête et 1 à la queue. Avec `inherit_particle_color`, la couleur SHALL être multipliée par la couleur et l'intensité HDR de la particule. Deux segments voisins MUST partager leurs coins.

Source : ADR-0409

#### Scenario: Ruban en pointe

- **WHEN** `width` vaut 0,4 et que `width_over_trail` descend de 1 à 0
- **THEN** le ruban mesure 0,4 m de large à la tête, 0,2 m à mi-âge et 0 à la queue

### Requirement: Côté du ruban

Avec `alignment` à `camera`, la largeur SHALL être perpendiculaire au ruban et au regard. Avec `axis`, elle SHALL suivre `width_axis`, dans les axes de ce que le ruban suit, échelle exclue. Un `width_axis` nul MUST être refusé.

Source : ADR-0409

#### Scenario: Ruban vertical

- **WHEN** un point en orbite laisse un ruban avec `width_axis` (0, 1, 0) et une largeur qui descend de 1 à 0
- **THEN** le ruban est vertical et s'amincit jusqu'à disparaître, quelle que soit la caméra

### Requirement: Gigue du ruban

Chaque point du ruban, sauf la tête, SHALL être écarté latéralement d'au plus `jitter` mètres. L'écart SHALL être tiré de nouveau toutes les `jitter_interval_seconds` secondes, ou jamais pour 0. Le même effet, avec la même graine et au même instant, MUST donner le même ruban.

Source : ADR-0409

#### Scenario: Retour arrière avec gigue

- **WHEN** l'effet est rejoué jusqu'au même pas
- **THEN** chaque point est au même endroit

#### Scenario: Nouveau point

- **WHEN** un point s'ajoute au ruban sans nouveau tirage
- **THEN** l'écart des points déjà posés ne change pas

### Requirement: Fin de la particule

Avec `die_with_particle`, le ruban SHALL disparaître avec sa particule. Sinon, il SHALL s'effacer sur sa propre durée, et l'émetteur MUST rester vivant jusque-là.

Source : ADR-0409

#### Scenario: Ruban qui survit

- **WHEN** `die_with_particle` est faux, que la durée du ruban est 0,5 s et que la particule meurt
- **THEN** le ruban raccourcit et disparaît 0,5 s plus tard, même si l'émetteur est arrêté et n'a plus de particule

#### Scenario: Particule née d'un sous-émetteur

- **WHEN** un sous-émetteur fait naître une particule à un point d'impact
- **THEN** son ruban commence à ce point, sans segment depuis l'émetteur

### Requirement: Horloge, repère et coût du ruban

Le ruban SHALL être dessiné au même pas que ses particules, y compris en pause et après un retour arrière. Ses points SHALL suivre l'espace de simulation, et un décalage d'origine SHALL les déplacer avec les particules. Aucun pas ni aucun dessin MUST n'allouer de mémoire.

Source : ADR-0409 ; ADR-0378 ; ADR-0323

#### Scenario: Retour arrière

- **WHEN** l'horloge du jeu rejoue l'effet depuis sa graine jusqu'au même pas
- **THEN** le ruban est identique

#### Scenario: Décalage d'origine

- **WHEN** l'entité de l'effet est décalée avec son groupe
- **THEN** le ruban garde sa forme et sa place par rapport à l'entité

### Requirement: Validation et édition du ruban

La validation SHALL refuser une durée ou une largeur nulle ou négative, `max_points` hors de 2 à 256, et un total de points supérieur à 65 536 par émetteur, avec le calcul dans le message. L'inspecteur SHALL éditer tout le module, avec annulation, sauvegarde et aperçu.

Source : ADR-0409 ; `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

#### Scenario: Budget dépassé

- **WHEN** un émetteur de 1000 particules demande 128 points par ruban
- **THEN** la validation refuse le module et donne le total de 128 000 points et la limite de 65 536
