# cutscene-wait-editing Specification

## Purpose

Aider l'auteur d'une cutscene à garder Wait pour faire durer une fin, et à écrire les délais avec At, sans changer le déroulement ni refuser les fichiers existants.

## Requirements

### Requirement: Reconnaître un Wait placé devant une action

L'éditeur SHALL considérer un Wait comme placé devant une action quand une action autre qu'un Wait vient après lui dans la même liste d'une Sequence, d'un At ou d'un Repeat. Tout autre Wait SHALL être considéré comme une fin.

#### Scenario: Fin d'un tour de boucle

- **WHEN** un Repeat contient A puis Wait 1 s
- **THEN** le Wait est une fin et n'est pas signalé

#### Scenario: Enfant direct d'un Parallel

- **WHEN** un Parallel contient Wait 3 s et A
- **THEN** le Wait fait durer le bloc et n'est pas signalé

#### Scenario: Deux Wait à la fin

- **WHEN** une Sequence se termine par Wait 1 s, Wait 2 s
- **THEN** aucun des deux n'est signalé

### Requirement: Signal résumé

L'éditeur SHALL afficher dans la ligne d'état du document le nombre de Wait placés devant une action, avec le geste à faire (`Wrap in > At`), et ne rien ajouter quand il vaut 0. L'Inspector d'un tel Wait SHALL le dire aussi. L'éditeur MUST NOT proposer de conversion, ni ajouter de message de validation, de fenêtre, ou de marque par ligne de l'arbre ou par barre de la timeline.

#### Scenario: Beaucoup de Wait

- **WHEN** une cutscene contient 300 Wait placés devant une action
- **THEN** la ligne d'état en donne le nombre et le geste à faire en une seule phrase

#### Scenario: Remplacer un Wait à la main

- **WHEN** l'auteur enveloppe l'action suivante dans un At, lui donne la durée du Wait, puis retire le Wait
- **THEN** le compte baisse d'une unité, et la phrase disparaît quand il vaut 0

#### Scenario: Wait choisi

- **WHEN** l'auteur choisit un Wait de fin puis ajoute une action après lui et le choisit de nouveau
- **THEN** l'Inspector du Wait dit qu'il retarde une action, ce qu'il ne disait pas avant

### Requirement: Ajouter un Wait seulement pour une fin

L'ajout d'un Wait SHALL être refusé quand il arriverait devant une action, avec un message qui propose d'envelopper l'action suivante dans un At. Il SHALL rester possible à la fin d'une liste et dans un Parallel. Les autres types d'action restent ajoutables partout.

#### Scenario: Ajout au milieu d'une séquence

- **WHEN** l'action choisie est suivie d'une autre et l'auteur ajoute un Wait
- **THEN** rien n'est ajouté et le message indique l'enveloppe en At

#### Scenario: Action ajoutée après un Wait de fin

- **WHEN** l'auteur ajoute un FadeScreen après le dernier Wait
- **THEN** l'ajout est accepté et le Wait, maintenant devant une action, est compté dans le signal

### Requirement: Fichiers existants inchangés

L'éditeur MUST NOT remplacer un Wait à l'ouverture ni à la sauvegarde. Un fichier de version 1 SHALL s'ouvrir comme avant, ses attentes en images devenues des Wait, qui suivent alors le même signal.

#### Scenario: Fichier de version 1

- **WHEN** l'auteur ouvre un fichier de version 1 qui contient WaitFrames 60 puis A
- **THEN** l'éditeur montre un Wait de 1 s et le compte dans le signal
