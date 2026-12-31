## Purpose

Qui décide de la boucle, de l'émission et de la visibilité d'un effet de particules placé dans un monde.

## ADDED Requirements

### Requirement: L'effet décide de sa boucle
Chaque émetteur SHALL suivre la boucle réglée dans l'effet, sauf si le composant porte un réglage explicite, qui vaut alors pour tous les émetteurs (source : `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs` ; décision de l'auteur du 2026-12-31).

#### Scenario: Explosion sans boucle
- **WHEN** un effet sans boucle est placé sans réglage sur le composant
- **THEN** il joue une fois

#### Scenario: Réglage explicite
- **WHEN** le composant est réglé sur « Loop » puis enregistré et relu
- **THEN** l'effet se répète

#### Scenario: Anciens fichiers
- **WHEN** un ancien fichier porte `looping: false`
- **THEN** l'effet joue une fois, comme avant
- **WHEN** un ancien fichier porte `looping: true`
- **THEN** l'effet décide

### Requirement: Un émetteur désactivé n'émet pas
Un émetteur désactivé dans l'effet MUST NOT émettre, même déclenché par un autre émetteur.

#### Scenario: Deux émetteurs dont un désactivé
- **WHEN** l'effet joue
- **THEN** seul l'émetteur activé crée des particules, et l'aperçu de l'éditeur montre la même chose

### Requirement: Un effet toujours visible est toujours dessiné
Un effet dont un émetteur est « Always Visible » SHALL être soumis au dessin de chaque vue, même hors du champ, une seule fois par vue. Son entité SHALL rester rendue par les requêtes du monde.

#### Scenario: Effet derrière la caméra
- **WHEN** l'effet est hors du champ d'une vue
- **THEN** il est quand même soumis à cette vue, sans avertissement

#### Scenario: Requête sur un effet toujours visible
- **WHEN** une requête du monde couvre la place de l'entité
- **THEN** elle la rend

#### Scenario: Réglage changé en jeu
- **WHEN** « Always Visible » est coché ou décoché pendant le jeu, sur une entité ou une entité enfant
- **THEN** le dessin suit à la mise à jour suivante
