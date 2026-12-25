## ADDED Requirements

### Requirement: Faisceau entre deux ancres

Un `.vfx` SHALL accepter un élément `beam`, dessiné comme un ruban face à la caméra entre `anchor` et `end_anchor`. Les deux ancres SHALL pouvoir viser deux os d'une même entité. Les bouts du faisceau MUST être aux positions de ses ancres à chaque pas, et entre ces positions, interpolées, sur une horloge de rendu.

Source : ADR-0416 ; ADR-0411 ; ADR-0378

#### Scenario: Entre deux mains

- **WHEN** les deux ancres visent les mains d'un personnage qui bouge, avec une logique à 15 pas par seconde et un affichage à 60 images par seconde
- **THEN** à chaque pas les bouts sont sur les mains, et entre deux pas ils avancent avec elles sans à-coup

#### Scenario: Ancre de caméra

- **WHEN** un des deux bouts porte une ancre `camera`
- **THEN** la validation la refuse et dit qu'elle n'a pas de position dans le monde

#### Scenario: Cible détruite

- **WHEN** l'entité d'une ancre est détruite pendant la vie du faisceau
- **THEN** ce bout garde sa dernière place et un seul avertissement est écrit

#### Scenario: Éclair vertical

- **WHEN** le premier bout est exactement au-dessus du second
- **THEN** l'écart des points reste perpendiculaire au faisceau et toutes les valeurs dessinées sont finies

### Requirement: Écart latéral

Les points intérieurs SHALL être écartés de la ligne d'au plus `jitter` mètres, et tirés de nouveau toutes les `jitter_interval_seconds` secondes, ou jamais pour 0. Les deux bouts MUST rester sur leurs ancres. La même graine et le même instant MUST donner la même forme, quelle que soit la cadence des mises à jour.

Source : ADR-0416

#### Scenario: Rayon droit

- **WHEN** `jitter` vaut 0
- **THEN** tous les points sont sur la ligne droite entre les deux bouts

#### Scenario: Forme qui saute

- **WHEN** `jitter_smooth` est faux et `jitter_interval_seconds` vaut 0,1
- **THEN** la forme ne change pas entre deux tirages, et change entière à chaque dixième de seconde

#### Scenario: Retour arrière

- **WHEN** l'effet est rejoué jusqu'au même pas
- **THEN** la forme du faisceau et de ses branches est identique

### Requirement: Forme continue

Avec `jitter_smooth`, l'écart de chaque point SHALL passer d'un tirage au suivant sans saut, sans dépasser `jitter`. Avec `jitter_scroll_speed`, la forme SHALL avancer le long du faisceau, en longueurs de faisceau par seconde, vers le second bout pour une valeur positive. Sur une horloge de rendu, la forme MUST être calculée à l'instant dessiné, entre deux pas.

Source : ADR-0416

#### Scenario: Passage en douceur

- **WHEN** `jitter_smooth` est vrai et que l'instant avance d'une durée très courte, tirage compris
- **THEN** aucun point ne se déplace de plus d'une distance très courte

#### Scenario: Frémissement qui descend

- **WHEN** `jitter_scroll_speed` vaut 1 et que le premier bout est en haut
- **THEN** un pli situé au quart du faisceau est à sa moitié un quart de seconde plus tard, avec le même écart

#### Scenario: Logique lente

- **WHEN** la logique avance à 15 pas par seconde et l'affichage à 60 images par seconde
- **THEN** la forme continue change à chaque image, et non à chaque pas

### Requirement: Longueur visible

La piste `visible_length`, de 0 à 1, SHALL couper le faisceau à cette part de sa longueur, depuis son premier bout. Sans piste, le faisceau SHALL être entier. Largeur, couleur, texture et forme de la partie visible MUST être celles du faisceau entier.

Source : ADR-0416

#### Scenario: Éclair qui se dessine

- **WHEN** la piste va de 0 à 1 en 0,3 seconde
- **THEN** rien n'est dessiné à 0, la moitié du faisceau l'est à 0,15 seconde pour une courbe linéaire, et le faisceau est entier à 0,3 seconde

#### Scenario: Branche pas encore atteinte

- **WHEN** la partie visible s'arrête avant le départ d'une branche
- **THEN** cette branche n'est pas dessinée ; elle pousse une fois son départ découvert, et elle est entière quand la piste vaut 1

#### Scenario: Valeur hors bornes

- **WHEN** une clé de `visible_length` vaut 1,2
- **THEN** la validation la refuse avec son chemin

### Requirement: Couleur HDR du faisceau

La piste `color` d'un `beam` SHALL pouvoir dépasser 1 et donner plus de lumière, avec la même loi que les particules.

Source : ADR-0416 ; ADR-0397

#### Scenario: Arc lumineux

- **WHEN** la piste `color` vaut (4, 4, 4) dans le pipeline linéaire
- **THEN** l'arc additif ajoute quatre fois la lumière d'une piste à (1, 1, 1)

### Requirement: Branches

Un faisceau SHALL accepter de 1 à 8 branches, chacune partant de la ligne dessinée, entre le premier et le dernier point intérieurs, et s'amincissant jusqu'à une largeur nulle. Elles SHALL changer avec la forme, d'un coup ou en douceur comme elle.

Source : ADR-0416

#### Scenario: Trois branches

- **WHEN** `count` vaut 3
- **THEN** trois branches partent de la ligne du faisceau, longueur et angle dans leurs bornes, et changent avec lui

#### Scenario: Branches d'une forme continue

- **WHEN** `jitter_smooth` est vrai
- **THEN** le départ de chaque branche reste sur la ligne à chaque image, et aucune branche ne saute

### Requirement: Case de texture par segment

Avec `texture_cells`, chaque segment SHALL montrer une case de l'atlas, tirée de la graine et du numéro du segment, puis tirée de nouveau toutes les `interval_seconds` secondes, ou jamais pour 0. `texture_cells` SHALL être refusé sans texture ou sans `repeat_per_segment`.

Source : ADR-0416

#### Scenario: Atlas de quatre cases

- **WHEN** `columns` et `rows` valent 2 et le faisceau a 16 segments
- **THEN** chaque segment montre une seule des quatre cases, et la même graine donne les mêmes cases

### Requirement: Graine tirée à chaque lancer

Un `.vfx` SHALL accepter `random_seed`, faux par défaut. Vrai, chaque lancer sans paramètre `seed` SHALL prendre une graine neuve, pour tout l'effet. Un lancer qui donne `seed` MUST la garder. L'aperçu de l'éditeur MUST garder la graine du fichier.

Source : ADR-0416 ; `CasaEngine/Framework/Effects/VisualEffectRuntime.cs`

#### Scenario: Dix éclairs

- **WHEN** un effet avec `random_seed` est lancé dix fois de suite sans paramètre `seed`
- **THEN** les dix faisceaux ont des formes différentes, et chacun est rejoué à l'identique avec la graine que son lancer a donnée

#### Scenario: Aperçu

- **WHEN** l'utilisateur relance l'aperçu d'un effet avec `random_seed`
- **THEN** l'aperçu montre la même forme

### Requirement: Coût, format et édition du faisceau

Un pas ou un dessin MUST n'allouer aucune mémoire. Un `.vfx` avec un `beam` ou `random_seed` SHALL prendre la version 13, et chacun des deux SHALL être refusé avec son chemin dans une version plus ancienne. Un fichier qui n'utilise ni l'un ni l'autre MUST garder sa version et ses octets. L'éditeur SHALL ajouter, régler, annuler, enregistrer et montrer un `beam` avec tous ses réglages.

Source : ADR-0416 ; `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`

#### Scenario: Ajouter un faisceau

- **WHEN** l'utilisateur ajoute un `beam` puis règle son second bout
- **THEN** l'aperçu le montre, et deux annulations rendent l'asset d'avant l'ajout

#### Scenario: Faisceau dans la vue

- **WHEN** un seul bout du faisceau, ou seulement son milieu, est dans la vue
- **THEN** le faisceau est dessiné
