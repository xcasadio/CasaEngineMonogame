# asset-catalog Specification

## Purpose

Règles de lecture et de mise à jour du catalogue d'assets, et de l'instance d'un asset partagée entre le monde et les outils de l'éditeur.

## Requirements

### Requirement: Un catalogue illisible est signalé en entier
Une entrée illisible SHALL donner une erreur qui nomme le fichier, l'entrée et la valeur, et MUST NOT laisser un catalogue à moitié rempli (source : `CasaEngine/Framework/Assets/AssetCatalog.cs`).

#### Scenario: Identifiant illisible
- **WHEN** la troisième entrée du catalogue a un identifiant qui n'est pas un GUID
- **THEN** l'erreur nomme le fichier et l'entrée, et aucune entrée du fichier n'est ajoutée

### Requirement: Deux entrées d'un même fichier restent trouvables
Quand une entrée est supprimée, une autre entrée du même fichier SHALL rester trouvable par son chemin.

#### Scenario: Supprimer une des deux
- **WHEN** deux entrées citent le même fichier et que l'une est supprimée
- **THEN** la recherche par chemin rend l'autre

### Requirement: Un monde créé à distance est au catalogue
Un monde créé par la commande à distance SHALL être dans le fichier du catalogue sans enregistrer le projet.

#### Scenario: Redémarrage
- **WHEN** un monde est créé à distance puis l'éditeur est relancé sans `project.save`
- **THEN** le monde est au catalogue

### Requirement: Une action vise le dossier cliqué
Dans l'arbre du Content Browser, le menu du clic droit SHALL agir sur le dossier cliqué, et la comparaison de deux chemins MUST ignorer la sorte de séparateur.

#### Scenario: Supprimer un dossier non ouvert
- **WHEN** le dossier A est ouvert et que l'auteur choisit Delete par un clic droit sur B
- **THEN** la question nomme B, et seul B est supprimé

#### Scenario: Séparateurs mêlés
- **WHEN** une entrée est inscrite avec « / » et que son fichier est supprimé
- **THEN** l'entrée quitte le catalogue

### Requirement: Un sprite n'est remplacé que par lui-même
Le rendu d'une vignette MUST NOT changer l'instance d'un sprite utilisée ailleurs, et enregistrer un sprite SHALL ne mettre à jour que les entités qui utilisent ce sprite, reconnu par son identifiant.

#### Scenario: Vignette refaite pendant l'édition
- **WHEN** un sprite est modifié sans être enregistré et que sa vignette est refaite
- **THEN** une entité créée ensuite montre la version en cours d'édition

#### Scenario: Deux sprites de même nom
- **WHEN** l'auteur enregistre l'un des deux
- **THEN** les entités de l'autre gardent leur image

### Requirement: Une copie est un autre asset
Dupliquer un asset SHALL donner à la copie son propre identifiant, dans le catalogue et dans son contenu (décision de l'auteur du 2026-12-31). Une copie qui n'est pas en UTF-8 MUST rester identique à l'original, avec un avertissement : la réécrire perdrait des octets.

#### Scenario: Sprite dupliqué
- **WHEN** l'auteur duplique un sprite, puis modifie et enregistre la copie
- **THEN** l'original et les entités qui l'utilisent ne changent pas

### Requirement: Une police déplacée garde ses pages
Déplacer une police SHALL emporter les images de ses pages ; si une page sert aussi à une autre police, le déplacement MUST être refusé avec un message (décision de l'auteur du 2026-12-31 pour les pages emportées).

#### Scenario: Police seule dans son usage des pages
- **WHEN** l'auteur déplace une police dans un autre dossier
- **THEN** ses pages sont dans ce dossier et la police s'affiche

#### Scenario: Page partagée
- **WHEN** une page sert aussi à une autre police
- **THEN** rien n'est déplacé et un message nomme la page et l'autre police
