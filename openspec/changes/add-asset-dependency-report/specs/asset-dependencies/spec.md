# Spec Delta

## Purpose

Dire qui utilise un asset d'un projet, pour prévenir avant une suppression et montrer les défauts du catalogue avant une publication.

## ADDED Requirements

### Requirement: Utilisateurs d'un asset

L'index SHALL donner, pour chaque asset, les fichiers du projet et les DLL de scripts qui le citent. Il SHALL distinguer une citation par identifiant, certaine, d'une citation par nom ou par nom de fichier, probable. Il SHALL lire tout fichier texte du projet, sans connaître son format.

#### Scenario: Citation par identifiant

- **WHEN** un monde contient l'identifiant d'une entité
- **THEN** ce monde est un utilisateur certain de l'entité

#### Scenario: Nom écrit dans un script

- **WHEN** un script contient le texte `weapon_sword`, qui est le nom d'un asset
- **THEN** la DLL des scripts est un utilisateur probable de cet asset

#### Scenario: Nouveau type de fichier

- **WHEN** un plugin ajoute un type d'asset enregistré en JSON
- **THEN** ses citations sont trouvées sans modifier l'index

### Requirement: Fichiers voisins

L'index SHALL suivre les fichiers cités par un chemin relatif : XAML d'un écran, pages d'une police bitmap, tampons et images d'un modèle glTF, fichiers inclus d'un effet.

#### Scenario: Image citée par un écran

- **WHEN** le XAML d'un écran nomme une texture du catalogue
- **THEN** l'écran est un utilisateur probable de la texture

### Requirement: Atteint depuis le jeu

Le rapport SHALL partir du fichier de projet, des mondes, des plugins, des scripts et de la liste `AlwaysInclude`, puis suivre les citations. Un asset non atteint SHALL être présenté comme « aucun utilisateur trouvé », jamais comme inutile. Deux assets qui se citent seulement l'un l'autre SHALL y figurer.

#### Scenario: Nom fabriqué par un script

- **WHEN** un script charge `enemy_` suivi d'un numéro et que `AlwaysInclude` contient `enemy_*`
- **THEN** ces assets ne sont pas signalés

### Requirement: Contenu du rapport

Le rapport SHALL lister les fichiers du catalogue absents, les noms en double, les assets sans utilisateur trouvé, les assets trouvés seulement par leur nom et les motifs `AlwaysInclude` sans effet. Son ordre SHALL être stable. Seuls les fichiers absents SHALL faire échouer la commande.

#### Scenario: Catalogue avec des défauts

- **WHEN** le rapport est demandé pour SampleProject
- **THEN** il nomme les 14 fichiers absents et les 6 noms en double, et la commande échoue

#### Scenario: Noms en double seulement

- **WHEN** un projet a des noms en double et aucun fichier absent
- **THEN** le rapport les nomme avec l'asset que la recherche trouve, et la commande réussit

### Requirement: Avertissement avant suppression

Avant une suppression, l'éditeur SHALL montrer les utilisateurs des assets supprimés, sauf ceux qui sont supprimés en même temps. L'auteur SHALL pouvoir continuer, et la suppression SHALL rester annulable. Sans utilisateur, la question actuelle SHALL rester la même.

Source : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs` pour la question existante.

#### Scenario: Sprite utilisé

- **WHEN** l'auteur supprime un sprite cité par deux animations
- **THEN** la question nomme les deux animations, et « Oui » supprime le sprite

#### Scenario: Dossier complet

- **WHEN** l'auteur supprime un dossier dont les assets ne sont cités que par ce dossier
- **THEN** aucun utilisateur n'est annoncé

#### Scenario: Index impossible à calculer

- **WHEN** un fichier du projet ne peut pas être lu
- **THEN** la question dit que la recherche est incomplète, nomme ce fichier et permet de continuer

### Requirement: Recherche par nom signalée

Un jeu lancé avec les outils de débogage SHALL écrire un avertissement, une seule fois par nom, quand du code de jeu cherche un asset par son nom ou son nom de fichier. Le résultat de la recherche MUST ne pas changer. Un nom lu dans un fichier du projet MUST ne pas être signalé. Un jeu publié MUST ne rien signaler.

#### Scenario: Script qui cherche une arme

- **WHEN** un script demande dix fois l'asset `weapon_sword`
- **THEN** il le reçoit dix fois et le journal contient un seul avertissement

#### Scenario: Premier monde du projet

- **WHEN** le moteur charge le premier monde nommé dans le fichier de projet
- **THEN** aucun avertissement n'est écrit
