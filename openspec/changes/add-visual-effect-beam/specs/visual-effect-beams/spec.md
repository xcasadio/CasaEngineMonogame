## ADDED Requirements

### Requirement: Faisceau entre deux ancres

Un `.vfx` SHALL accepter un élément `beam`, dessiné comme un ruban face à la caméra entre deux ancres. Les deux ancres SHALL pouvoir viser deux os d'une même entité. À chaque image, les bouts du faisceau MUST être aux positions dessinées de ses ancres.

Source : ADR-0416

#### Scenario: Entre deux mains

- **WHEN** les deux ancres visent les mains d'un personnage qui bouge, avec une logique à 15 pas par seconde et un affichage à 60 images par seconde
- **THEN** les bouts restent sur les mains à chaque image

#### Scenario: Ancre de caméra

- **WHEN** un des deux bouts porte une ancre `camera`
- **THEN** la validation la refuse et dit qu'elle n'a pas de position dans le monde

#### Scenario: Ancre illisible

- **WHEN** l'entité d'une ancre est détruite
- **THEN** le faisceau n'est plus dessiné et un seul avertissement est écrit

### Requirement: Écart latéral

Les points intérieurs SHALL être écartés de la ligne d'au plus `jitter` mètres, et tirés de nouveau toutes les `jitter_interval_seconds` secondes, ou jamais pour 0. La même graine et le même instant MUST donner la même forme.

Source : ADR-0416

#### Scenario: Rayon droit

- **WHEN** `jitter` vaut 0
- **THEN** tous les points sont sur la ligne droite entre les deux bouts

#### Scenario: Retour arrière

- **WHEN** l'effet est rejoué jusqu'au même pas
- **THEN** la forme du faisceau et de ses branches est identique

### Requirement: Couleur HDR du faisceau

La piste `color` d'un `beam` SHALL pouvoir dépasser 1 et donner plus de lumière, avec la même loi que les particules.

Source : ADR-0416 ; ADR-0397

#### Scenario: Arc lumineux

- **WHEN** la piste `color` vaut (4, 4, 4) dans le pipeline linéaire
- **THEN** l'arc additif ajoute quatre fois la lumière d'une piste à (1, 1, 1)

### Requirement: Branches

Un faisceau SHALL accepter de 1 à 8 branches, chacune partant d'un point intérieur et s'amincissant jusqu'à une largeur nulle.

Source : ADR-0416

#### Scenario: Trois branches

- **WHEN** `count` vaut 3
- **THEN** trois branches partent de points intérieurs du faisceau et changent avec lui à chaque tirage

### Requirement: Coût, format et édition du faisceau

Un pas ou un dessin MUST n'allouer aucune mémoire. Un `.vfx` avec un `beam` SHALL prendre la nouvelle version, et un `beam` dans une version plus ancienne SHALL être refusé avec son chemin. L'éditeur SHALL ajouter, régler, annuler, enregistrer et montrer un `beam`.

Source : ADR-0416 ; `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`

#### Scenario: Ajouter un faisceau

- **WHEN** l'utilisateur ajoute un `beam` puis règle ses deux ancres
- **THEN** l'aperçu le montre, et deux annulations rendent l'asset d'avant l'ajout
