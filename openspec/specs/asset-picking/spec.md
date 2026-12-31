# asset-picking Specification

## Purpose

Décrit comment on trouve un élément dans une liste de l'éditeur, et comment on choisit le material d'une partie de modèle.

## Requirements

### Requirement: Liste avec filtre

La fenêtre de choix d'un asset et celle d'ajout d'un composant SHALL montrer un filtre qui a le focus à l'ouverture. Un élément reste visible si son nom contient tous les mots tapés, sans tenir compte des majuscules. Quand rien ne correspond, la fenêtre SHALL le dire et le bouton principal MUST être inactif.

#### Scenario: Trouver un composant

- **WHEN** l'utilisateur ouvre l'ajout de composant et tape « mesh sk »
- **THEN** seuls les composants dont le nom contient « mesh » et « sk » restent, et le premier est sélectionné

#### Scenario: Aucun résultat

- **WHEN** aucun nom ne correspond et l'utilisateur appuie sur Entrée
- **THEN** rien n'est choisi et la fenêtre reste ouverte

### Requirement: Liste au clavier et à la souris

Dans ces listes, Haut et Bas SHALL déplacer la sélection sans quitter le filtre, et la liste SHALL défiler pour la montrer. Entrée et le double-clic SHALL choisir l'élément sélectionné.

#### Scenario: Flèche puis Entrée

- **WHEN** l'utilisateur tape un filtre, appuie sur Bas puis sur Entrée
- **THEN** le deuxième élément visible est choisi

#### Scenario: Entrée après un clic

- **WHEN** l'utilisateur clique sur un élément puis appuie sur Entrée
- **THEN** cet élément est choisi

### Requirement: Choix actuel visible

La fenêtre de choix d'un asset SHALL s'ouvrir sur l'asset actuel, sélectionné et visible, même loin dans la liste.

#### Scenario: Asset en bas de liste

- **WHEN** l'asset actuel est le 250e de 300 et l'utilisateur ouvre la fenêtre
- **THEN** il est sélectionné et visible

### Requirement: Material d'une partie de modèle

L'Inspector d'un Sub Mesh SHALL permettre de choisir le material de chacune de ses parties avec la même fenêtre que pour un modèle, et de revenir au material du modèle. Chaque changement SHALL être une seule entrée d'historique. L'asset du modèle et les autres objets MUST NOT changer.

#### Scenario: Choisir puis recharger

- **WHEN** l'utilisateur choisit un material sur un Sub Mesh, sauve et recharge le monde
- **THEN** la partie garde ce material, et la catégorie Materials du parent montre le même choix

#### Scenario: Revenir au modèle

- **WHEN** l'utilisateur remet la valeur par défaut
- **THEN** la partie reprend le material du modèle, et une annulation rend le choix précédent

#### Scenario: Pendant le Play

- **WHEN** le jeu tourne dans l'éditeur et l'utilisateur choisit un material
- **THEN** le choix est refusé, comme les autres modifications de l'Inspector

### Requirement: Sub Mesh sans donnée d'import

L'Inspector d'un Sub Mesh MUST NOT montrer la texture de secours ni le numéro de material du fichier importé. Ces données SHALL rester dans le modèle, avec le même effet au rendu et au réimport.

#### Scenario: Modèle sans material

- **WHEN** un modèle importé n'a qu'une texture de secours
- **THEN** il est dessiné comme avant et le Sub Mesh indique que son material est fabriqué à partir de cette texture
