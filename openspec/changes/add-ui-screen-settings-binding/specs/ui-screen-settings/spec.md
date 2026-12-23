## Purpose

Permettre à un écran décrit en données de montrer, changer, enregistrer et recharger les réglages du joueur, sans code de jeu.

## ADDED Requirements

### Requirement: Sélecteur

Un écran SHALL pouvoir déclarer des sélecteurs. Un sélecteur SHALL lier un élément focalisable à un réglage du joueur ou à un état propre à l'écran, avec au moins deux options. Pour un réglage, les options SHALL couvrir exactement ses valeurs permises. La première option SHALL être l'état de départ d'un sélecteur sans réglage.

#### Scenario: Valeur montrée à l'ouverture

- **WHEN** un écran s'ouvre et que le réglage lié vaut `mono`
- **THEN** le marqueur de l'option `mono` est visible et celui de `stereo` est caché, sans que leur place change

#### Scenario: Option manquante

- **WHEN** un sélecteur ne liste pas une des valeurs permises du réglage
- **THEN** le chargement échoue avec un message qui nomme l'enveloppe, le sélecteur et la valeur

### Requirement: Changement par gauche et droite

Gauche et Droite SHALL choisir l'option précédente ou suivante du sélecteur qui a le focus, sans déplacer le focus, même quand l'écran limite la navigation aux directions verticales. Le choix SHALL boucler, sauf si le sélecteur le refuse. Une direction tenue SHALL se répéter selon la mise en correspondance de l'interface.

#### Scenario: Boucle

- **WHEN** la dernière option est choisie et le joueur appuie sur Droite
- **THEN** la première option est choisie

#### Scenario: Effet immédiat

- **WHEN** le joueur change un sélecteur lié à un réglage
- **THEN** la valeur active du réglage change tout de suite, et rien n'est écrit sur le disque

#### Scenario: Pendant une attente

- **WHEN** une commande de l'écran attend la fin d'un fondu ou d'une animation
- **THEN** Gauche et Droite ne changent aucun sélecteur

### Requirement: Valeur changée ailleurs

Un sélecteur SHALL montrer la valeur active du réglage dès qu'elle change, quelle que soit l'origine du changement.

#### Scenario: Rechargement

- **WHEN** l'écran est ouvert et que les réglages sont rechargés
- **THEN** ses sélecteurs montrent les valeurs chargées

### Requirement: Option sous condition

Une option SHALL pouvoir demander qu'une manette donnée, de 1 à 4, soit branchée. Une option non disponible SHALL être sautée par Gauche et Droite. Si elle est déjà choisie, elle SHALL rester montrée, et valider ne SHALL pas lancer sa commande.

#### Scenario: Manette absente

- **WHEN** la seconde option demande la manette 2, qui n'est pas branchée, et le joueur appuie sur Droite
- **THEN** la première option reste choisie

#### Scenario: Manette branchée pendant l'écran

- **WHEN** la manette 2 est branchée puis le joueur appuie sur Droite
- **THEN** la seconde option est choisie

### Requirement: Commande de l'option choisie

Valider un sélecteur SHALL lancer la commande de l'option choisie, si elle en a une, selon les mêmes règles qu'un clic sur un bouton.

#### Scenario: Deux options, deux commandes

- **WHEN** les options portent les commandes `ConfigureOne` et `ConfigureTwo`, et que la seconde est choisie
- **THEN** valider lance `ConfigureTwo`

### Requirement: Actions de réglages

Les actions `save_settings`, `reload_settings` et `reset_setting` SHALL enregistrer tous les réglages, les recharger, et remettre au défaut le réglage nommé par `target`. `save_settings` et `reload_settings` SHALL être les dernières de leur liste et SHALL lancer ensuite la commande déclarée pour leur résultat, s'il y en a une.

#### Scenario: Enregistrement réussi

- **WHEN** `save_settings` réussit et porte `succeeded_command`
- **THEN** cette commande est lancée, et aucune autre

#### Scenario: Fichier absent

- **WHEN** `reload_settings` ne trouve pas de fichier et porte `not_found_command` et `failed_command`
- **THEN** seule `not_found_command` est lancée

#### Scenario: Action après l'enregistrement

- **WHEN** une liste contient une action après `save_settings`
- **THEN** le chargement échoue avec un message qui nomme la commande

#### Scenario: Projet sans réglages

- **WHEN** un écran utilise une action de réglages dans un projet sans réglages déclarés
- **THEN** le chargement échoue avec un message qui nomme l'action

### Requirement: Mémoire d'un écran

Un écran qui le demande SHALL retrouver, pendant la même session, l'élément qui avait le focus et les états de ses sélecteurs sans réglage. Cette mémoire ne SHALL pas être écrite sur le disque.

#### Scenario: Retour sur un écran

- **WHEN** le joueur quitte l'écran depuis la troisième ligne puis l'ouvre de nouveau
- **THEN** la troisième ligne a le focus

#### Scenario: Nouvelle session

- **WHEN** le jeu est relancé
- **THEN** l'élément de `default_focus` a le focus

#### Scenario: Écran sans mémoire

- **WHEN** un écran ne demande pas de mémoire
- **THEN** il s'ouvre comme avant ce changement
