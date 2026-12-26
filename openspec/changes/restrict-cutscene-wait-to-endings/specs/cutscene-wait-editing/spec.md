# Spec Delta

## Purpose

Aider l'auteur d'une cutscene à garder Wait pour faire durer une fin, et à écrire les délais avec At, sans changer le déroulement ni refuser les fichiers existants.

## ADDED Requirements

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

L'éditeur SHALL afficher le nombre de Wait placés devant une action dans la ligne d'état du document, et ne rien ajouter quand il vaut 0. Il MUST NOT ajouter de message de validation, de fenêtre, ni de marque par ligne de l'arbre ou par barre de la timeline.

#### Scenario: Beaucoup de Wait

- **WHEN** une cutscene contient 300 Wait placés devant une action
- **THEN** la ligne d'état en donne le nombre en une seule phrase

#### Scenario: Plus aucun Wait devant une action

- **WHEN** le dernier Wait signalé est converti
- **THEN** la phrase disparaît de la ligne d'état

### Requirement: Convertir un Wait en un clic

L'éditeur SHALL proposer « Convert to At » dans l'Inspector et le menu d'un Wait placé devant une action. La conversion SHALL remplacer le Wait par un At de même durée, qui contient les actions suivantes jusqu'au prochain Wait venant après une action autre qu'un Wait. L'At SHALL devenir l'action choisie.

#### Scenario: Plusieurs actions derrière

- **WHEN** l'auteur convertit le premier Wait de Wait 1, A, B, Wait 2, C
- **THEN** la liste devient At 1 [A, B], Wait 2, C

#### Scenario: At déjà présent

- **WHEN** l'auteur convertit le Wait de At 1 [A], Wait 2, B
- **THEN** la liste devient At 1 [A], At 2 [B], sans modifier le premier At

#### Scenario: Glisser après la conversion

- **WHEN** l'auteur glisse dans la timeline la première action de l'At créé
- **THEN** le délai de cet At change, en une seule entrée d'annulation

### Requirement: Convertir toute la cutscene

L'éditeur SHALL proposer de convertir en une fois tous les Wait placés devant une action, à toute profondeur, dans l'Inspector de la cutscene et le menu contextuel. Les Wait qui font durer une fin SHALL rester inchangés, et le déroulement SHALL rester identique, à la mise à jour près.

#### Scenario: Wait de suite

- **WHEN** la cutscene contient Wait 1, Wait 2, A, Wait 3
- **THEN** elle devient At 1 [At 2 [A]], Wait 3

#### Scenario: Blocs imbriqués

- **WHEN** des Wait signalés se trouvent dans des Repeat et des Parallel imbriqués
- **THEN** ils sont tous convertis et le compte vaut 0

### Requirement: Une seule entrée d'annulation

Chaque conversion, d'un Wait ou de toute la cutscene, SHALL créer une seule entrée dans l'historique du document. L'annulation SHALL remettre les mêmes actions, dans le même ordre, et l'état modifié du document d'avant.

#### Scenario: Annuler une conversion complète

- **WHEN** l'auteur convertit 300 Wait puis annule une fois
- **THEN** l'arbre est celui d'avant la conversion

#### Scenario: Conversion impossible

- **WHEN** une session de jeu de l'éditeur est en cours
- **THEN** la conversion est refusée avec la même raison que les autres modifications

### Requirement: Ne pas perdre une valeur refusée

L'éditeur MUST NOT convertir un Wait dont la durée est malformée, négative ou perdue au chargement. Il SHALL dire combien de Wait sont restés pour cette raison et convertir les autres.

#### Scenario: Durée malformée

- **WHEN** une cutscene contient un Wait signalé valide et un autre dont `seconds` est un texte
- **THEN** la conversion complète convertit le premier et annonce que l'autre doit être corrigé

### Requirement: Ajouter un Wait seulement pour une fin

L'ajout d'un Wait SHALL être refusé quand il arriverait devant une action, avec un message qui propose d'envelopper l'action suivante dans un At. Il SHALL rester possible à la fin d'une liste et dans un Parallel. Les autres types d'action restent ajoutables partout.

#### Scenario: Ajout au milieu d'une séquence

- **WHEN** l'action choisie est suivie d'une autre et l'auteur ajoute un Wait
- **THEN** rien n'est ajouté et le message indique l'enveloppe en At

#### Scenario: Action ajoutée après un Wait de fin

- **WHEN** l'auteur ajoute un FadeScreen après le dernier Wait
- **THEN** l'ajout est accepté et le Wait, maintenant devant une action, est compté dans le signal

### Requirement: Fichiers existants inchangés

L'éditeur MUST NOT convertir un Wait à l'ouverture ni à la sauvegarde. Un fichier de version 1 SHALL s'ouvrir comme avant, ses attentes en images devenues des Wait, qui suivent alors le même signal et la même conversion.

#### Scenario: Fichier de version 1

- **WHEN** l'auteur ouvre un fichier de version 1 qui contient WaitFrames 60 puis A
- **THEN** l'éditeur montre un Wait de 1 s, le compte dans le signal, et ne le convertit qu'à la demande
