# Animated sprite blending

## Purpose

Décrire le mélange d'un sprite animé avec ce qui est déjà dessiné derrière lui.

## ADDED Requirements

### Requirement: Mode de mélange

`AnimatedSpriteComponent` SHALL porter un mode de mélange parmi ceux du sprite statique, `Opaque` par défaut. Le mode SHALL s'appliquer à toutes les parties de l'animation, dans tous les modes d'orientation.

#### Scenario: Flamme additive

- **WHEN** un sprite animé en mode `Additive` est dessiné devant un fond
- **THEN** sa couleur s'ajoute à celle du fond

#### Scenario: Sprite directionnel

- **WHEN** un sprite animé directionnel change de vue
- **THEN** la nouvelle vue garde le même mélange

#### Scenario: Valeur par défaut

- **WHEN** aucun réglage n'est donné
- **THEN** le sprite est dessiné comme avant ce changement

### Requirement: Sprite translucide

`AnimatedSpriteComponent` SHALL porter un réglage translucide, faux par défaut, avec les règles du sprite statique : dessin après les sprites opaques, du plus lointain au plus proche, profondeur testée et non écrite. Le réglage SHALL rester sans effet sur un sprite trié par une clé.

#### Scenario: Objet opaque devant

- **WHEN** un objet opaque est devant un sprite animé translucide
- **THEN** l'objet cache le sprite

#### Scenario: Ordre des parties

- **WHEN** un sprite de plusieurs parties devient translucide
- **THEN** la partie qui était devant reste devant

### Requirement: Format et édition

Les clés SHALL être `blend_mode` et `translucent`, écrites seulement quand la valeur diffère du défaut. Une valeur invalide SHALL être refusée avec un message qui nomme le composant et la clé. Les deux réglages SHALL être modifiables et annulables dans l'inspecteur.

#### Scenario: Fichier existant

- **WHEN** on charge puis enregistre un monde sans ces clés
- **THEN** aucune des deux clés n'est ajoutée
