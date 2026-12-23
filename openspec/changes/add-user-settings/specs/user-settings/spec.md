## Purpose

Permettre à un projet, avec ou sans DLL, de déclarer des réglages que le joueur change et retrouve d'un lancement à l'autre, à part de ses parties.

## ADDED Requirements

### Requirement: Déclaration des réglages

Le moteur SHALL lire les réglages dans l'asset nommé par la clé de projet `UserSettings`. Chaque réglage SHALL avoir un nom unique, un type (`choice` ou `boolean`) et un défaut permis ; un `choice` SHALL avoir au moins deux valeurs distinctes. Une déclaration invalide SHALL arrêter le démarrage avec un message qui nomme l'asset et le réglage.

#### Scenario: Défaut hors liste

- **WHEN** un `choice` a les valeurs `a` et `b` et le défaut `c`
- **THEN** le démarrage échoue avec un message qui nomme le réglage

#### Scenario: Projet sans réglages

- **WHEN** le fichier de projet n'a pas la clé `UserSettings`
- **THEN** le jeu démarre comme avant, aucun fichier n'est lu, et la clé n'est pas ajoutée à l'enregistrement du projet

### Requirement: Valeur active

Le moteur SHALL donner la valeur active d'un réglage par son nom, et SHALL la changer tout de suite à la demande. Un changement réel SHALL lever un évènement qui porte le nom du réglage.

#### Scenario: Changement

- **WHEN** un réglage passe de `a` à `b`
- **THEN** sa valeur lue ensuite est `b`, et l'évènement est levé une fois

#### Scenario: Même valeur

- **WHEN** un réglage vaut `b` et reçoit `b`
- **THEN** aucun évènement n'est levé

#### Scenario: Retour au défaut

- **WHEN** un réglage changé est remis à son défaut
- **THEN** il vaut le défaut déclaré, et les autres réglages n'ont pas changé

### Requirement: Enregistrement à la demande

Le moteur SHALL écrire tous les réglages dans un fichier par utilisateur, séparé des parties, seulement quand on le demande. L'écriture SHALL remplacer le fichier d'un coup et SHALL donner un résultat : réussi ou erreur disque.

#### Scenario: Changement sans enregistrement

- **WHEN** un réglage change et que le jeu s'arrête sans enregistrer
- **THEN** le lancement suivant retrouve la dernière valeur enregistrée

#### Scenario: Disque refusé

- **WHEN** le fichier ne peut pas être écrit
- **THEN** le résultat est une erreur disque, l'ancien fichier est intact, et les valeurs actives n'ont pas changé

### Requirement: Rechargement à la demande

Le moteur SHALL remplacer les valeurs actives par celles du fichier quand on le demande, et SHALL donner un résultat : chargé, absent, invalide ou erreur disque. Sans fichier valide, aucune valeur active ne SHALL changer.

#### Scenario: Retour à l'enregistré

- **WHEN** le fichier contient `a`, que la valeur active est `b`, et que le jeu recharge
- **THEN** la valeur active est `a`, et l'évènement est levé pour ce réglage

#### Scenario: Fichier absent

- **WHEN** le jeu recharge sans fichier
- **THEN** le résultat est « absent » et les valeurs actives n'ont pas changé

### Requirement: Fichier non fiable

Un fichier illisible, trop grand ou qui contient une valeur non permise ne SHALL jamais arrêter le jeu, ni être appliqué en partie. Un réglage absent du fichier SHALL prendre son défaut, et un nom inconnu SHALL être ignoré.

#### Scenario: Une valeur non permise

- **WHEN** le fichier contient un réglage valide et un réglage à une valeur non permise
- **THEN** le résultat est « invalide » et aucun des deux n'est appliqué

#### Scenario: Réglage ajouté par une nouvelle version

- **WHEN** le fichier ne contient pas un réglage déclaré
- **THEN** le chargement réussit et ce réglage prend son défaut

### Requirement: Lecture au démarrage

Le moteur SHALL lire le fichier avant le premier monde. Si le fichier est absent, invalide ou inaccessible, les défauts SHALL servir ; une erreur SHALL être écrite dans le journal, sauf pour un fichier absent.

#### Scenario: Premier lancement

- **WHEN** le jeu démarre sans fichier
- **THEN** les défauts sont actifs et le journal ne contient pas d'erreur

#### Scenario: Fichier abîmé

- **WHEN** le jeu démarre avec un fichier illisible
- **THEN** les défauts sont actifs, le jeu démarre, et le journal nomme le fichier

### Requirement: Jeu lancé dans l'éditeur

Une session de Play de l'éditeur SHALL partir des défauts, et ne SHALL ni lire ni écrire le fichier du joueur. Ce qu'elle enregistre SHALL rester en mémoire jusqu'à son arrêt. Une déclaration invalide SHALL refuser la session, avec un message dans le journal.

#### Scenario: Enregistrement pendant le Play

- **WHEN** un jeu joué dans l'éditeur change un réglage, enregistre, puis que la session s'arrête et recommence
- **THEN** le réglage vaut son défaut, et le fichier du joueur n'a pas changé

### Requirement: Réglage lié au moteur

Un réglage SHALL pouvoir nommer une cible du moteur dans une liste fermée. La cible SHALL recevoir la valeur active au démarrage et à chaque changement. Une cible inconnue, ou une valeur que la cible n'accepte pas, SHALL être une déclaration invalide.

#### Scenario: Sortie audio

- **WHEN** un réglage lié à `audio.output_mode` passe à `mono`
- **THEN** la sortie audio du moteur passe en mono tout de suite

#### Scenario: Cible inconnue

- **WHEN** un réglage nomme une cible qui n'existe pas
- **THEN** le démarrage échoue avec un message qui nomme le réglage et la cible
