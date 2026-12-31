# viewport-material-drop Specification

## Purpose

Décrit ce qui se passe quand on dépose un material ou une texture du Content Browser dans le viewport.

## Requirements

### Requirement: Déposer un material sur une partie

Déposer un seul material sur un Static Model SHALL le donner à la partie visible sous la souris, et à elle seule. L'objet SHALL être sélectionné. Le dépôt SHALL être une seule entrée d'historique. Le choix SHALL être le même que celui de l'Inspector.

#### Scenario: Deux parties

- **WHEN** l'utilisateur dépose un material sur une des deux parties d'un modèle
- **THEN** seule cette partie change, et une annulation rend le material et la sélection d'avant

#### Scenario: Même material

- **WHEN** la partie a déjà ce material choisi
- **THEN** rien ne change et aucune entrée n'est ajoutée

### Requirement: Voir la cible pendant le survol

Pendant le survol, le viewport SHALL entourer la partie visée et nommer l'objet et la partie. Cet affichage MUST disparaître au dépôt, à l'annulation et à la sortie de la vue.

#### Scenario: Passer d'une partie à l'autre

- **WHEN** la souris passe d'une partie à une autre avec un material
- **THEN** le contour et le nom suivent

### Requirement: Refus expliqué

Quand le dépôt est impossible, le viewport SHALL en dire la raison pendant le survol, et le dépôt MUST NOT changer quoi que ce soit. Les raisons sont : jeu en cours, aucun objet sous la souris, objet qui n'accepte pas de material, plusieurs materials à la fois.

#### Scenario: Pendant le Play

- **WHEN** l'utilisateur survole le viewport avec un material pendant le Play
- **THEN** la raison est affichée et le dépôt ne fait rien

#### Scenario: Modèle animé

- **WHEN** l'utilisateur survole un modèle animé avec un material
- **THEN** le viewport dit que cet objet n'accepte pas de material

### Requirement: Vue d'une entité

Le viewport de l'éditeur d'entité SHALL accepter un material de la même façon, dans l'historique de cette entité. Les autres aperçus d'assets MUST refuser le dépôt.

#### Scenario: Asset d'entité

- **WHEN** l'utilisateur dépose un material dans la vue d'une entité
- **THEN** l'entité ouverte est modifiée et à sauver, et le monde ne change pas

### Requirement: Déposer une texture

Déposer une texture sur une partie d'un Static Model SHALL créer un material à côté d'elle, avec cette texture comme couleur, puis l'appliquer. Un material du même nom qui montre déjà cette texture SHALL être réutilisé. Un fichier existant MUST NOT être écrasé. Une annulation SHALL rendre le material d'avant et garder le fichier créé.

#### Scenario: Première texture

- **WHEN** l'utilisateur dépose une texture sur une partie et aucun material ne porte son nom
- **THEN** un material est créé, visible dans le Content Browser, et la partie le montre

#### Scenario: Deuxième dépôt

- **WHEN** l'utilisateur dépose la même texture sur une autre partie
- **THEN** le même material est réutilisé et aucun fichier n'est créé

### Requirement: Dépôts existants gardés

Le dépôt d'un modèle, d'une entité ou d'une particule SHALL garder son effet actuel (`CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `DropAssets`).

#### Scenario: Déposer un modèle

- **WHEN** l'utilisateur dépose un modèle dans la vue du monde
- **THEN** une entité est créée au centre de la vue, comme avant
