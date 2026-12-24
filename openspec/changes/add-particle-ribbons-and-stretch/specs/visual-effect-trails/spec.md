## ADDED Requirements

### Requirement: Mode ligne d'un ruban d'effet

Un élément `trail` SHALL accepter le mode `line`, qui dessine derrière un seul point un ruban de largeur `width × width_over_trail`, avec le même côté et la même gigue que le ruban d'une particule. Le mode `band` SHALL rester la valeur par défaut, et un `trail` existant MUST garder ses pixels et ses octets.

Source : ADR-0409 ; ADR-0380 ; `CasaEngine/Framework/Effects/EffectTrailComponent.cs`

#### Scenario: Effet existant

- **WHEN** un `.vfx` avec un `trail` existant est lu, joué et écrit
- **THEN** ses segments, sa version et ses octets sont ceux d'avant ce changement

### Requirement: Source du ruban

Un `trail` en mode `line` SHALL suivre son ancre, ou l'élément nommé par `source_element`. Ce nom MUST désigner exactement un autre élément du même effet, de type `mesh` ou `particles`. Une ancre `camera`, directe ou par l'élément suivi, MUST être refusée : elle n'a pas de position dans le monde.

Source : ADR-0409

#### Scenario: Projectile

- **WHEN** un `trail` suit un `mesh` déplacé par ses pistes
- **THEN** le ruban passe par les positions successives du `mesh`, sans retard d'un pas

#### Scenario: Nom ambigu

- **WHEN** deux éléments portent le nom donné à `source_element`
- **THEN** la validation refuse la référence et nomme les deux éléments

#### Scenario: Ancre de caméra

- **WHEN** un `trail` suit un `mesh` ancré à la caméra
- **THEN** la validation refuse la référence et dit pourquoi

#### Scenario: Renommer dans l'éditeur

- **WHEN** l'utilisateur renomme l'élément suivi
- **THEN** la référence change dans la même entrée d'annulation

### Requirement: Tête du ruban au rendu

La tête d'un ruban `line` SHALL être à la position dessinée, interpolée, de ce qu'il suit, sur la même horloge de rendu.

Source : ADR-0409 ; ADR-0378

#### Scenario: Affichage plus rapide que la logique

- **WHEN** la logique avance à 15 pas par seconde et que l'écran affiche 60 images par seconde
- **THEN** aucun vide n'apparaît entre le `mesh` et la tête de son ruban

### Requirement: Mélange soustractif du ruban d'effet

Un élément `trail` SHALL accepter `subtractive`, dans sa clé `blend` et dans sa piste, avec la même loi que les particules.

Source : ADR-0409 ; ADR-0406

#### Scenario: Ruban sombre

- **WHEN** un `trail` est dessiné en `subtractive`
- **THEN** chaque pixel couvert vaut `fond − couleur × alpha`

### Requirement: Couleur HDR du ruban d'effet

La piste `color` d'un `trail` SHALL pouvoir dépasser 1 et donner plus de lumière, avec la même loi que les particules. Une couleur de 1 ou moins MUST garder les pixels d'avant.

Source : ADR-0409 ; ADR-0397

#### Scenario: Deux fois la lumière

- **WHEN** la piste `color` vaut (2, 2, 2) dans le pipeline linéaire
- **THEN** le ruban additif ajoute deux fois la lumière d'une piste à (1, 1, 1)

### Requirement: Décalage d'origine d'un ruban d'effet

Les points d'un `trail` SHALL être déplacés avec le groupe d'entités qui porte l'effet.

Source : ADR-0409 ; ADR-0323

#### Scenario: Changement d'origine

- **WHEN** le groupe est décalé pendant qu'un ruban est visible
- **THEN** aucun segment ne relie l'ancienne place à la nouvelle

### Requirement: Format et édition du ruban d'effet

Un `.vfx` SHALL prendre la nouvelle version seulement s'il utilise le mode `line`, `source_element` ou un `trail` `subtractive` ; ces valeurs dans une version inférieure MUST être refusées avec leur chemin. L'inspecteur SHALL éditer ces réglages, avec annulation, sauvegarde et aperçu.

Source : ADR-0409 ; `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`

#### Scenario: Changer de mode puis annuler

- **WHEN** l'utilisateur passe un `trail` de `band` à `line` puis annule
- **THEN** `base` et `tip` retrouvent leurs valeurs
