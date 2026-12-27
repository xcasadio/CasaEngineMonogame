## ADDED Requirements

### Requirement: Faisceau entre deux ancres

Un `.vfx` SHALL accepter un élément `beam`, dessiné comme un ruban face à la caméra entre `anchor` et `end_anchor`. Les deux ancres SHALL pouvoir viser deux os d'une même entité. Les bouts du faisceau MUST être aux positions de ses ancres à chaque pas, chacune selon son `follow`, et entre ces positions, interpolées, sur une horloge de rendu.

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

Les points intérieurs SHALL être écartés de la ligne d'au plus `jitter` mètres, et tirés de nouveau toutes les `jitter_interval_seconds` secondes, ou jamais pour 0. Les deux bouts MUST rester sur leurs ancres. La même graine et le même instant de l'effet MUST donner la même forme, quelle que soit la cadence des mises à jour.

Source : ADR-0416

#### Scenario: Rayon droit

- **WHEN** `jitter` vaut 0
- **THEN** tous les points sont sur la ligne droite entre les deux bouts

#### Scenario: Forme qui saute

- **WHEN** `jitter_smooth` est faux et `jitter_interval_seconds` vaut 0,1
- **THEN** la forme ne change pas entre deux tirages, et change entière à chaque dixième de seconde

#### Scenario: Départ entre deux pas

- **WHEN** un faisceau dont `start_seconds` vaut 0,1 est joué à 15 pas par seconde, à 60 pas par seconde et au temps du monde
- **THEN** à l'instant 0,2 s de l'effet, les trois formes sont identiques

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

- **WHEN** `jitter_scroll_speed` vaut 1, `jitter_interval_seconds` vaut 0 et le premier bout est en haut
- **THEN** un pli situé au quart du faisceau est à sa moitié un quart de seconde plus tard, avec le même écart

#### Scenario: Logique lente

- **WHEN** la logique avance à 15 pas par seconde et l'affichage à 60 images par seconde
- **THEN** la forme continue change à chaque image, et non à chaque pas, dernier intervalle de l'élément compris

### Requirement: Longueur visible

La piste `visible_length`, de 0 à 1, SHALL couper le faisceau à cette part de sa longueur, depuis son premier bout. Sans piste, le faisceau SHALL être entier. Largeur, couleur, texture et forme de la partie visible MUST être celles du faisceau entier.

Source : ADR-0416

#### Scenario: Éclair qui se dessine

- **WHEN** la piste va de 0 à 1 en 0,3 seconde
- **THEN** rien n'est dessiné à 0, la moitié du faisceau l'est à 0,15 seconde pour une courbe linéaire, et le faisceau est entier à 0,3 seconde

#### Scenario: Branche pas encore atteinte

- **WHEN** la partie visible s'arrête avant le départ d'une branche
- **THEN** cette branche n'est pas dessinée ; elle pousse une fois son départ découvert, et elle est entière quand la piste vaut 1

#### Scenario: Valeur multipliée

- **WHEN** la piste vaut 1 et son `scale_by` vaut 3
- **THEN** le faisceau est entier, sans rien au-delà de son second bout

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

Un faisceau SHALL accepter de 1 à 8 branches, chacune partant de la ligne dessinée, entre le premier et le dernier point intérieurs, et s'amincissant jusqu'à une largeur nulle. Elles SHALL changer avec la forme, d'un coup ou en douceur comme elle. Le départ d'une branche MUST rester à sa part de longueur quand la forme défile.

Source : ADR-0416

#### Scenario: Trois branches

- **WHEN** `count` vaut 3
- **THEN** trois branches partent de la ligne du faisceau, longueur et angle dans leurs bornes, et changent avec lui

#### Scenario: Branches d'une forme continue

- **WHEN** `jitter_smooth` est vrai et que la forme défile
- **THEN** le départ de chaque branche reste sur la ligne à chaque image, et aucune branche ne saute

### Requirement: Texture le long du faisceau

La texture SHALL être étirée une fois sur le faisceau (`stretch`), posée sur chaque segment (`repeat_per_segment`) ou répétée tous les `texture_tile_length` mètres (`tile`). La piste `uv_offset` SHALL la décaler le long du faisceau, sans borne, et la répéter.

Source : ADR-0416 ; ADR-0414

#### Scenario: Bande répétée

- **WHEN** un faisceau de 6 mètres porte une texture en `tile` avec `texture_tile_length` à 2
- **THEN** la texture entière est dessinée trois fois, bout à bout

#### Scenario: Bande qui défile

- **WHEN** la piste `uv_offset` va de (0, 0) à (-2, 0) en une seconde
- **THEN** le dessin avance de deux textures vers le second bout, sans trou ni saut

### Requirement: Graine tirée à chaque lancer

Un `.vfx` SHALL accepter `random_seed`, faux par défaut. Vrai, chaque lancer sans paramètre `seed` SHALL prendre une graine neuve, pour tout l'effet. Un lancer qui donne un `seed` valide MUST la garder, et l'emporter sur `random_seed`. Toute graine tirée MUST pouvoir être redonnée par le paramètre `seed` sans changer de valeur.

Source : ADR-0416 ; `CasaEngine/Framework/Effects/VisualEffectRuntime.cs`

#### Scenario: Dix éclairs

- **WHEN** un effet avec `random_seed` est lancé dix fois de suite sans paramètre `seed`
- **THEN** les dix faisceaux ont des formes différentes, et chacun est rejoué à l'identique avec la graine que son lancer a donnée

#### Scenario: Graines extrêmes

- **WHEN** la plus grande graine qui peut être tirée est donnée par le paramètre `seed`
- **THEN** l'effet la prend sans changer sa valeur

#### Scenario: Paramètre invalide

- **WHEN** un effet avec `random_seed` est lancé avec un `seed` négatif
- **THEN** une graine neuve est tirée

#### Scenario: Suite reproductible

- **WHEN** le code du jeu écrit `CutsceneDirector.RandomSeed`, puis lance dix effets avec `random_seed` hors cutscene
- **THEN** les dix graines diffèrent, et écrire de nouveau la même valeur redonne les mêmes, dans le même ordre, sans changer les tirages d'une cutscene

### Requirement: Graine des effets d'une cutscene

La graine neuve d'un effet lancé par une cutscene MUST dépendre de la seule graine de la lecture (ADR-0544), du rang de l'action parmi les `PlayEffect` et de son numéro de passage. Un tel effet MUST NOT changer les autres tirages de la cutscene. L'aperçu d'effet MUST tirer de la graine du fichier.

Source : ADR-0416, ADR-0544 ; `CasaEngine/Framework/Cutscenes/CutsceneRandomDraws.cs`

#### Scenario: Aperçu

- **WHEN** l'utilisateur relance l'aperçu d'un effet avec `random_seed`, ou cherche un instant dans une cutscene qui le joue
- **THEN** l'aperçu montre la même forme ; `Restart` dans la cutscene, ou une autre graine dans le fichier de l'effet, en montre une autre

#### Scenario: Cutscene rejouée

- **WHEN** une cutscene qui lance des effets avec `random_seed` est rejouée avec la graine de sa lecture, à une autre cadence
- **THEN** chaque effet a la même graine qu'à la première lecture, et les branches et les délais sont ceux de la même cutscene sans effets

### Requirement: Coût, format et édition du faisceau

Un pas ou un dessin MUST n'allouer aucune mémoire. Un `.vfx` avec un `beam` ou `random_seed` SHALL prendre la version 15, et chacun des deux SHALL être refusé avec son chemin dans une version plus ancienne. Un fichier qui n'utilise ni l'un ni l'autre MUST garder sa version et ses octets. L'éditeur SHALL ajouter, régler, annuler, enregistrer et montrer un `beam` avec tous ses réglages.

Source : ADR-0416 ; `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`

#### Scenario: Version d'une autre fonction

- **WHEN** un `.vfx` de version 13 ou 14 est ouvert
- **THEN** il est refusé avec un message qui dit que la version appartient à une fonction que ce moteur n'a pas

#### Scenario: Ajouter un faisceau

- **WHEN** l'utilisateur ajoute un `beam` puis règle son second bout
- **THEN** l'aperçu le montre, et deux annulations rendent l'asset d'avant l'ajout

#### Scenario: Boîte du faisceau

- **WHEN** un faisceau de 0,1 mètre, puis un de 10 mètres, est dessiné avec un écart de 0,4 mètre, huit branches et un défilement
- **THEN** tout sommet dessiné est dans la boîte de l'élément

#### Scenario: Faisceau dans la vue

- **WHEN** un seul bout du faisceau, ou seulement son milieu, est dans la vue
- **THEN** le faisceau est dessiné
