# Spec Delta

## Purpose

Décrire ce que l'éditeur garde de l'état d'un script de gameplay à l'enregistrement, et ce qu'il dit d'une clé qui disparaît d'un fichier.

## ADDED Requirements

### Requirement: L'état qu'un script n'écrit pas est gardé

L'éditeur SHALL garder, dans l'état enregistré d'un script de monde ou d'entité, chaque clé de l'état chargé que son `Save` n'écrit pas. La sortie de `Save` SHALL l'emporter sur l'état chargé. La copie d'une entité, la copie de jeu et le rechargement du code SHALL donner le même résultat que l'enregistrement.

#### Scenario: Script qui lit sans écrire

- **WHEN** un script lit `speed` sans l'écrire dans `Save`, et que l'auteur enregistre puis rouvre le monde
- **THEN** le fichier contient `speed` avec sa valeur, et le script la reçoit

#### Scenario: Valeur écrite par le script

- **WHEN** le script écrit `score` avec une valeur différente de celle du fichier
- **THEN** le fichier contient la valeur du script

#### Scenario: Rechargement du code

- **WHEN** le code du jeu est rechargé pendant qu'un tel monde est ouvert
- **THEN** le monde se rouvre et son état contient toujours `speed`

### Requirement: Le journal nomme les clés qu'un script n'écrit pas

L'éditeur SHALL écrire un avertissement qui nomme la classe du script et la clé gardée, une seule fois par session pour une même classe et une même clé.

#### Scenario: Deux enregistrements

- **WHEN** l'auteur enregistre deux fois un monde dont le script n'écrit pas `speed`
- **THEN** le journal contient un seul avertissement pour cette classe et cette clé

### Requirement: L'état appartient à la classe qui l'a enregistré

Le moteur MUST NOT donner à un script l'état enregistré par une autre classe, et l'éditeur MUST NOT écrire cet état sous le nom d'une autre classe. Une classe introuvable SHALL garder tout son état.

#### Scenario: Classe changée

- **WHEN** l'auteur choisit une autre classe de script pour une entité, puis enregistre
- **THEN** le fichier ne contient plus l'état de l'ancienne classe

#### Scenario: Changement annulé

- **WHEN** l'auteur annule ce changement, puis enregistre
- **THEN** le fichier contient l'état de la première classe

### Requirement: Une erreur du script est un refus nommé

Quand le `Save` d'un script lève une exception, l'éditeur SHALL refuser l'enregistrement avec un message qui nomme le script, rester ouvert et MUST NOT modifier le fichier.

#### Scenario: Script en erreur

- **WHEN** le `Save` d'un script de monde lève une exception quelconque
- **THEN** le message nomme le script, le fichier ne change pas et le monde reste modifié

### Requirement: Une clé inconnue qui disparaît est nommée dans le journal

Quand un enregistrement d'asset, de catalogue ou de projet retire du fichier une clé dont le nom est inconnu du code du moteur et de l'éditeur, l'éditeur SHALL écrire une ligne de journal avec le fichier et la clé. Il SHALL enregistrer comme si la clé n'existait pas, sans question ni refus. Il MUST NOT signaler un défaut explicite, un ancien nom converti ni un nom retiré exprès.

#### Scenario: Clé inconnue d'un effet

- **WHEN** un effet visuel porte la clé `my_tool_note`, et que l'auteur l'enregistre
- **THEN** le fichier est écrit sans cette clé, et le journal nomme le fichier et `my_tool_note`

#### Scenario: Défaut explicite et ancien nom

- **WHEN** l'enregistrement retire `is_visible: true` et convertit `coordinates`
- **THEN** le journal ne signale aucune clé

#### Scenario: Ancien fichier illisible

- **WHEN** le fichier remplacé n'est pas un JSON lisible
- **THEN** l'enregistrement a lieu normalement
