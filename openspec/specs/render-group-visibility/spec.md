# render-group-visibility Specification

## Purpose

Définir le masquage d'un groupe de rendu par une cutscene et ce que ce masquage touche.

## Requirements

### Requirement: Masquage d'un groupe

Le moteur SHALL laisser une source cacher un groupe de rendu par une poignée. Une entité SHALL être dessinée si elle est visible dans sa hiérarchie et si aucune source ne cache son groupe. Le moteur ne SHALL pas écrire `IsVisible`. Le groupe d'une entité SHALL être celui de la teinte de groupe, lu au dessin.

#### Scenario: Membre caché avant ou pendant

- **WHEN** le jeu cache un membre avant ou pendant le masquage, puis que le groupe est montré
- **THEN** ce membre reste caché et les autres sont dessinés

#### Scenario: Membre arrivé pendant

- **WHEN** une entité entre dans le groupe pendant qu'il est caché
- **THEN** elle n'est pas dessinée, puis elle l'est quand le groupe est montré

#### Scenario: Membre détruit pendant

- **WHEN** un membre est détruit pendant le masquage
- **THEN** montrer le groupe dessine les autres sans erreur

#### Scenario: Enfant hors du groupe

- **WHEN** un enfant d'un membre porte un marqueur vide
- **THEN** il reste dessiné pendant que le groupe est caché

#### Scenario: Deux sources

- **WHEN** deux sources cachent le groupe et que l'une le montre
- **THEN** il reste caché jusqu'à ce que l'autre le montre

#### Scenario: Groupe caché et teinté

- **WHEN** un groupe est teinté pendant qu'il est caché, puis montré
- **THEN** il est dessiné avec sa teinte du moment

### Requirement: Portée du masquage

Le masquage SHALL porter sur tout ce que l'entité dessine, sur ses ombres et sur ses lumières. La logique, l'animation, la physique et le son SHALL continuer. Une vue d'édition qui dessine les entités cachées SHALL dessiner aussi les groupes cachés. Sans masquage, le dessin ne SHALL rien allouer et ne payer qu'un test par entité.

#### Scenario: Ombre et lumière

- **WHEN** un groupe caché contient un modèle qui projette une ombre et une lampe
- **THEN** ni l'ombre ni la lampe ne sont dans l'image
