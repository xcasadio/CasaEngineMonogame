# Spec Delta

## Purpose

Décrire les opérations de fichiers annulables du navigateur de contenu de l'éditeur : ici, la restauration des éléments mis à la corbeille du projet.

## ADDED Requirements

### Requirement: Restauration sans écrasement

L'éditeur SHALL ne jamais écraser un fichier ou un dossier en restaurant des éléments de la corbeille. Quand le chemin d'origine est occupé, il SHALL restaurer sous un nom libre, garder l'identifiant de catalogue avec le nouveau chemin, et afficher l'ancien et le nouveau nom. Rétablir SHALL remettre à la corbeille l'élément restauré sous son nom réel.

#### Scenario: Fichier recréé entre-temps

- **WHEN** l'utilisateur supprime `a.txt`, en crée un autre au même endroit, puis annule la suppression
- **THEN** l'ancien est restauré sous `a_2.txt`, le nouveau est intact, et un message donne les deux noms

#### Scenario: Une destination occupée parmi plusieurs

- **WHEN** l'annulation vise deux éléments dont un seul a sa destination occupée
- **THEN** les deux sont restaurés, l'un sous un nom libre

#### Scenario: Annuler, rétablir, annuler

- **WHEN** l'utilisateur rétablit puis annule de nouveau une suppression restaurée sous un nom libre
- **THEN** le fichier qui occupe la place n'est jamais touché

### Requirement: Écran restauré avec son XAML

Quand une même annulation restaure un `.uiscreen` et un fichier qu'il désigne, et que ce fichier change de nom, l'éditeur SHALL réécrire ce nom dans l'écran restauré, sans changer le reste, et SHALL garder les noms d'origine dans la copie remise à la corbeille.

#### Scenario: Noms repris puis écran enregistré

- **WHEN** l'utilisateur supprime `x.uiscreen` et `x.xaml`, les recrée, annule, puis enregistre l'écran restauré
- **THEN** l'écran restauré écrit `x_2.xaml` et les octets du nouveau `x.xaml` ne changent pas

#### Scenario: Réécriture impossible

- **WHEN** l'écran restauré ne peut pas être réécrit
- **THEN** aucun élément n'est restauré

### Requirement: Chemin pris par un autre élément

Après une restauration sous un nom libre, l'éditeur SHALL refuser, avec un message et sans toucher aux fichiers ni au catalogue, une entrée d'historique plus ancienne qui déplacerait ou retirerait l'élément qui occupe le chemin d'origine ou un chemin situé dessous.

#### Scenario: Renommage annulé après la prise de la place

- **WHEN** l'utilisateur renomme un fichier en `a.txt`, le supprime, crée un autre `a.txt`, puis annule deux fois
- **THEN** la seconde annulation est refusée et le nouveau `a.txt` reste en place

#### Scenario: Opération nouvelle sur le nouveau fichier

- **WHEN** après la restauration l'utilisateur renomme le nouveau `a.txt`, puis annule
- **THEN** le renommage et son annulation s'exécutent

### Requirement: Suppression et restauration entières

L'éditeur SHALL remettre en place les éléments déjà déplacés quand une suppression ou une restauration échoue en cours de route, catalogue compris, et SHALL nommer avec leurs chemins ceux qui ne peuvent pas être remis.

#### Scenario: Élément verrouillé

- **WHEN** un élément d'une restauration de plusieurs ne peut pas être déplacé
- **THEN** aucun n'est restauré et la même annulation peut être demandée de nouveau

#### Scenario: Emplacement de corbeille occupé

- **WHEN** une opération devrait déplacer un élément vers un emplacement de corbeille déjà occupé
- **THEN** rien n'est effacé et un message donne l'emplacement

#### Scenario: Copie de la corbeille disparue

- **WHEN** la corbeille a été vidée hors de l'éditeur, un autre élément occupe le chemin, et l'utilisateur annule la suppression
- **THEN** l'annulation échoue et le nouvel élément reste en place
