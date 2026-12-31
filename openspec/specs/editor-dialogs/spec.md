# editor-dialogs Specification

## Purpose

Décrit comment s'ouvre, se valide et se ferme toute fenêtre de dialogue de l'éditeur.

## Requirements

### Requirement: Fermer sans rien changer

Toute fenêtre de dialogue de l'éditeur SHALL se fermer par sa croix, par Échap et par son bouton d'annulation. Ces trois gestes MUST avoir le même effet : aucun changement et aucune entrée d'historique. Un clic hors de la fenêtre MUST NOT la fermer.

#### Scenario: Échap pendant la frappe

- **WHEN** l'utilisateur tape dans un champ de la fenêtre puis appuie sur Échap
- **THEN** la fenêtre se ferme et rien n'a changé

#### Scenario: Croix

- **WHEN** l'utilisateur clique une fois sur la croix
- **THEN** la fenêtre se ferme et rien n'a changé

#### Scenario: Clic dehors

- **WHEN** l'utilisateur clique hors de la fenêtre
- **THEN** la fenêtre reste ouverte et l'éditeur derrière ne reçoit pas le clic

### Requirement: Échap ferme seulement le dessus

Échap SHALL fermer seulement ce qui est au-dessus : un message, puis la fenêtre qui l'a ouvert. Le même appui MUST NOT agir sur la sélection, le gizmo ou la caméra derrière.

#### Scenario: Message au-dessus d'une fenêtre

- **WHEN** un message est affiché au-dessus d'une fenêtre et l'utilisateur appuie sur Échap
- **THEN** le message se ferme et la fenêtre reste ouverte

#### Scenario: Sélection derrière

- **WHEN** une entité est sélectionnée et Échap ferme une fenêtre
- **THEN** l'entité reste sélectionnée

### Requirement: Valider et commencer au clavier

À l'ouverture, le premier champ utile SHALL avoir le focus, sans clic. Entrée SHALL faire la même chose que le bouton principal, sauf si un autre bouton a le focus. Une saisie refusée MUST laisser la fenêtre ouverte.

#### Scenario: Renommer sans souris

- **WHEN** la fenêtre de nom s'ouvre, puis l'utilisateur tape un nom et appuie sur Entrée
- **THEN** l'entité prend ce nom et la fenêtre se ferme

#### Scenario: Nom vide

- **WHEN** l'utilisateur valide un nom vide
- **THEN** la fenêtre reste ouverte et l'entité ne change pas

### Requirement: Aucune fenêtre à part

Une fenêtre de dialogue ajoutée au code de l'éditeur SHALL suivre ce comportement. Un test MUST échouer si le code crée une fenêtre par un autre chemin, hors d'une liste nommée et justifiée.

#### Scenario: Fenêtre créée à la main

- **WHEN** un fichier de l'éditeur hors de la liste crée une fenêtre MGUI lui-même
- **THEN** le test échoue et nomme le fichier
