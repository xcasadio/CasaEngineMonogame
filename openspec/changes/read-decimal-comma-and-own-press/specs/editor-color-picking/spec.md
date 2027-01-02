## ADDED Requirements

### Requirement: Aperçu en direct
Pendant le choix d'une couleur, l'objet édité SHALL montrer la couleur choisie, et aucun fichier MUST NOT être écrit par l'aperçu.

#### Scenario: Clic dehors
- **WHEN** l'utilisateur choisit une couleur puis clique hors du sélecteur
- **THEN** la couleur est gardée et le sélecteur se ferme

#### Scenario: Échap
- **WHEN** l'utilisateur choisit une couleur puis tape Échap
- **THEN** la couleur d'avant revient

#### Scenario: Clic dehors dans une vue
- **WHEN** le sélecteur est ouvert, le monde sélectionné, et l'utilisateur clique dans la vue 3D
- **THEN** le sélecteur se ferme en gardant la couleur et la sélection ne change pas

### Requirement: Une entrée d'annulation par choix
Un choix de couleur SHALL faire une seule entrée d'historique, et aucune s'il est annulé ou finit sur la couleur de départ.

#### Scenario: Ctrl+Z
- **WHEN** l'utilisateur essaie plusieurs couleurs, ferme le sélecteur puis tape Ctrl+Z
- **THEN** la couleur d'avant l'ouverture revient

### Requirement: Sélecteur fermé par l'éditeur
Une sauvegarde, le lancement de Play, un changement de sélection, la fermeture du panneau ou de l'éditeur SHALL fermer le sélecteur en gardant la couleur.

#### Scenario: Ctrl+S
- **WHEN** le sélecteur est ouvert et l'utilisateur tape Ctrl+S
- **THEN** le fichier enregistré porte la couleur choisie

### Requirement: Fenêtre entière
La fenêtre du sélecteur SHALL montrer toutes ses lignes et rester dans l'écran.

#### Scenario: Petite fenêtre
- **WHEN** un champ est près du bas d'une fenêtre 1600x900
- **THEN** le sélecteur est entier à l'écran

### Requirement: Commande à distance pendant un choix
Une commande à distance qui modifie, hors rejeu de saisie, SHALL garder la couleur et fermer le sélecteur avant de s'exécuter ; annuler un choix MUST NOT défaire autre chose que la couleur choisie.

#### Scenario: Autre document
- **WHEN** le sélecteur est ouvert et une commande modifie un autre document
- **THEN** cette modification reste, quoi que l'utilisateur fasse ensuite dans le sélecteur
