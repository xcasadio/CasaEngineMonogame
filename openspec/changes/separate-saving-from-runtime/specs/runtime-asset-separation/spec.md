# Spec Delta

## Purpose

Fixer ce que le runtime a le droit d'écrire, pour que l'enregistrement des données du projet reste la responsabilité de l'éditeur et de l'outillage.

## ADDED Requirements

### Requirement: Le runtime n'enregistre pas les données du projet

Le runtime SHALL charger les assets, les mondes, les entités et le fichier de projet sans offrir de fonction pour les enregistrer, sur disque ou dans un document en mémoire.

#### Scenario: Un jeu publié

- **WHEN** un jeu est construit avec le runtime seul
- **THEN** aucune fonction du moteur ne lui permet d'écrire un asset, un monde, une entité ou le fichier de projet

#### Scenario: Conversion d'une ancienne version

- **WHEN** le runtime charge un document d'une ancienne version prise en charge
- **THEN** il le convertit en mémoire et le fichier d'origine ne change pas

### Requirement: Les anciens documents de matériaux ne sont ni écrits ni lus

Le moteur et l'éditeur SHALL refuser un fichier de matériau de l'ancien format, avec une clé `type` et sans `definition_id`, par un message qui le nomme, et SHALL NOT en écrire.

#### Scenario: Ouverture d'un ancien fichier

- **WHEN** le jeu ou l'éditeur ouvre un ancien fichier de matériau
- **THEN** il est refusé avec un message qui le nomme et le fichier ne change pas

### Requirement: Exceptions nommées

Les seules écritures permises au runtime SHALL être la sauvegarde de partie, le journal, les réglages d'affichage du joueur, les exports de débogage, l'état d'un script donné à l'éditeur et les instantanés du contrôleur de personnage, qui restent en mémoire.

#### Scenario: Réglages d'affichage

- **WHEN** un jeu enregistre la résolution choisie par le joueur
- **THEN** le fichier de réglages est écrit et le fichier de projet ne change pas

#### Scenario: État d'un script

- **WHEN** l'auteur enregistre un monde dont un script donne son état
- **THEN** cet état est enregistré avec l'entité, comme aujourd'hui

### Requirement: Limites d'un export de débogage

Un export de débogage SHALL ne contenir que des données de diagnostic, aller dans un dossier hors du projet et être absent de la version publiée.

#### Scenario: Version publiée

- **WHEN** un jeu est construit sans les outils de débogage
- **THEN** aucun export de débogage n'est possible

### Requirement: La règle est vérifiée automatiquement

Une vérification automatique SHALL échouer quand le runtime reçoit une nouvelle fonction d'enregistrement, une nouvelle fonction qui remplit un document JSON, quel que soit son nom, ou une nouvelle écriture de fichier qui n'est pas une exception nommée. Remplir un document en mémoire pour convertir une ancienne version ou garder ce qui a été lu est un chargement ; ces fonctions sont nommées dans la vérification avec cette raison.

#### Scenario: Nouvelle fonction d'enregistrement

- **WHEN** une fonction qui remplit un document d'asset est ajoutée au runtime
- **THEN** la vérification échoue et nomme cette fonction

#### Scenario: Surcharge d'une fonction déjà nommée

- **WHEN** une surcharge est ajoutée à une fonction déjà nommée dans la vérification
- **THEN** la vérification échoue et nomme la surcharge avec ses paramètres

#### Scenario: Exception devenue inutile

- **WHEN** une exception de la liste ne correspond plus à aucun code
- **THEN** la vérification échoue et demande de la retirer

### Requirement: Déplacer une écriture ne change pas les fichiers

Le passage d'une écriture du runtime à l'éditeur SHALL produire le même contenu, avec les mêmes clés, dans le même ordre.

#### Scenario: Même asset, avant et après

- **WHEN** un asset qui utilise tous les champs de son format est enregistré avant puis après le déplacement
- **THEN** les deux documents sont identiques
