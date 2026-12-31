# script-saved-state Specification

## Purpose

Décrire ce que l'éditeur enregistre de l'état d'un script de gameplay, et à quelle classe cet état appartient.

## Requirements

### Requirement: L'état qu'un script n'écrit pas est gardé

L'éditeur SHALL garder, dans l'état enregistré d'un script de monde ou d'entité, chaque clé de l'état chargé que son `Save` n'écrit pas, objets imbriqués compris. La sortie de `Save` SHALL l'emporter sur l'état chargé. La copie d'une entité, la copie de jeu et le rechargement du code SHALL donner le même résultat que l'enregistrement.

#### Scenario: Script qui lit sans écrire

- **WHEN** un script lit `speed` sans l'écrire dans `Save`, et que l'auteur enregistre puis rouvre le monde
- **THEN** le fichier contient `speed` avec sa valeur, et le script la reçoit

#### Scenario: Valeur écrite par le script

- **WHEN** le script écrit `score` avec une valeur différente de celle du fichier
- **THEN** le fichier contient la valeur du script

#### Scenario: Entrée de dictionnaire retirée

- **WHEN** le script retire une entrée d'un dictionnaire qu'il écrit comme un objet, puis que l'auteur enregistre
- **THEN** l'entrée est encore dans le fichier avec la valeur chargée

#### Scenario: Rechargement du code

- **WHEN** le code du jeu est rechargé pendant qu'un tel monde est ouvert
- **THEN** le monde se rouvre et son état contient toujours `speed`

### Requirement: Le journal nomme les clés qu'un script n'écrit pas

L'éditeur SHALL écrire un avertissement qui nomme la classe du script et la clé gardée, une seule fois par session pour une même classe et une même clé. Une liste que le script écrit MUST NOT être complétée ; une clé de ses éléments que le script n'écrit plus dans aucun SHALL être nommée comme non gardée.

#### Scenario: Deux enregistrements

- **WHEN** l'auteur enregistre deux fois un monde dont le script n'écrit pas `speed`
- **THEN** le journal contient un seul avertissement pour cette classe et cette clé

#### Scenario: Clé dans un élément de liste

- **WHEN** le script écrit les éléments de `slots` sans leur clé `note`
- **THEN** le fichier contient la liste du script, et le journal dit que `slots[].note` n'est pas gardée

### Requirement: L'état appartient à la classe qui l'a enregistré

Le moteur MUST NOT donner à un script l'état enregistré par une autre classe, et l'éditeur MUST NOT écrire cet état sous le nom d'une autre classe. Une classe introuvable SHALL garder tout son état.

#### Scenario: Classe changée

- **WHEN** l'auteur choisit une autre classe de script pour une entité, puis enregistre
- **THEN** le fichier ne contient plus l'état de l'ancienne classe

#### Scenario: Changement annulé

- **WHEN** l'auteur annule ce changement, puis enregistre
- **THEN** le fichier contient l'état de la première classe

### Requirement: Un script ne modifie pas l'état chargé

Le moteur SHALL donner au script sa propre copie de l'état chargé.

#### Scenario: Nœud modifié dans Load

- **WHEN** un script modifie le nœud reçu dans `Load`, et que l'auteur enregistre l'entité et une copie de cette entité
- **THEN** les deux contiennent la valeur du fichier d'origine

### Requirement: Une erreur du script est un refus nommé

Quand le `Save` d'un script lève une exception, l'éditeur SHALL refuser l'enregistrement avec un message qui nomme le script, rester ouvert et MUST NOT modifier le fichier.

#### Scenario: Script en erreur

- **WHEN** le `Save` d'un script de monde lève une exception quelconque
- **THEN** le message nomme le script, le fichier ne change pas et le monde reste modifié
