# Spec Delta

## Purpose

Décrire les gestes d'édition du monde dans la vue de l'éditeur et dans l'inspecteur : ici, la suppression au clavier et la lecture de la rotation d'un composant.

## ADDED Requirements

### Requirement: Suppression au clavier

L'éditeur SHALL supprimer la sélection une seule fois par appui sur Suppr, et seulement quand la vue a le focus clavier.

#### Scenario: Touche tenue

- **WHEN** l'utilisateur tient Suppr avec une entité enfant sélectionnée
- **THEN** cette entité est supprimée et son parent reste

#### Scenario: Focus ailleurs

- **WHEN** un champ de texte a le focus et le pointeur est sur la vue
- **THEN** Suppr ne supprime aucune entité

### Requirement: Rotation lue en lacet, tangage et roulis

Le moteur SHALL rendre, par `GetYawPitchRoll`, des angles qui recomposent la même rotation avec `Quaternion.CreateFromYawPitchRoll`, blocage de cardan compris. L'identité SHALL se lire (0 ; 0 ; 0).

#### Scenario: Aller-retour

- **WHEN** un quaternion unitaire est lu puis recomposé
- **THEN** la rotation obtenue est la même, à la précision des flottants

#### Scenario: Un seul angle modifié dans l'inspecteur

- **WHEN** l'utilisateur change le lacet d'un composant non tourné
- **THEN** le tangage et le roulis restent à 0
