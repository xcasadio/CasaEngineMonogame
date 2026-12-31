# ui-screen-cancel-input Specification

## Purpose

Décrire comment un écran écrit en code reçoit l'action d'UI `Cancel` du mapping d'UI du projet, après l'élément qui a le focus, et comment cela cohabite avec le saut des vidéos, la commande d'annulation des écrans pilotés par données et la boîte de dialogue.

## Requirements

### Requirement: Annulation reçue par un écran écrit en code

Quand le projet nomme un mapping d'UI, un appui sur l'action d'UI `Cancel` que rien n'a consommé SHALL être donné une fois à l'écran en haut de la couche la plus haute de sa vue (le dernier poussé de la couche `UILayer` la plus haute) quand cet écran implémente l'interface optionnelle d'annulation.

Source du chemin existant : `CasaEngine/Framework/UI/UINavigationInput.cs:340-358`, `CasaEngine/Framework/UI/UIRoot.cs:110-114`, `:149-162`.

#### Scenario: Menu en code sans élément qui consomme

- **WHEN** un menu écrit en code qui implémente l'interface est le seul écran de la couche `Menu`, qu'un bouton du menu a le focus et que le joueur appuie sur `Cancel`
- **THEN** le menu reçoit l'appui une fois, dans la même image

### Requirement: Élément qui a le focus d'abord

L'élément de l'UI qui a le focus SHALL recevoir l'appui sur `Cancel` avant l'écran ; s'il le consomme, ou si la touche est gardée par une zone de texte qui a le focus, l'écran SHALL ne rien recevoir.

#### Scenario: Liste déroulante ouverte

- **WHEN** une liste déroulante ouverte du menu a le focus et que le joueur appuie sur `Cancel`
- **THEN** la liste se ferme et le menu ne reçoit rien ; un second appui atteint le menu

#### Scenario: Zone de texte qui garde la touche

- **WHEN** une zone de texte modifiable du menu a le focus et que la touche liée à `Cancel` est une touche qu'elle garde
- **THEN** le menu ne reçoit rien

### Requirement: Un seul destinataire

Un appui sur `Cancel` SHALL atteindre au plus un écran en code, celui en haut de la couche la plus haute, quel que soit ce qu'il rend.

#### Scenario: Écran d'une couche plus basse poussé après le menu

- **WHEN** un écran de la couche HUD est poussé après le menu et que le joueur appuie sur `Cancel`
- **THEN** le menu reçoit l'appui et l'écran HUD rien

#### Scenario: Écran qui n'implémente pas l'interface

- **WHEN** l'écran en haut de la couche la plus haute n'implémente pas l'interface et que le joueur appuie sur `Cancel`
- **THEN** aucun écran ne reçoit l'appui, y compris un écran d'une couche plus basse qui l'implémente

#### Scenario: Retour faux

- **WHEN** le menu rend faux pour l'appui
- **THEN** aucun autre écran ne reçoit l'appui

#### Scenario: Écran qui se retire pendant l'appel

- **WHEN** le menu se retire de la pile pendant qu'il traite l'appui, découvrant un autre menu qui implémente l'interface
- **THEN** l'autre menu ne reçoit pas ce même appui

### Requirement: Appui tenu et navigation suspendue

Un appui sur `Cancel` SHALL ne compter qu'une fois, sur son front, quelle que soit sa durée : `Cancel` ne répète pas. Tant que l'écran `ScreenStack.Top` suspend la navigation, aucun appui SHALL ne partir ; une touche tenue pendant la suspension SHALL ne compter qu'après avoir été relâchée puis rappuyée.

Source : `CasaEngine/Framework/UI/UINavigationInput.cs:189-199`, `:277-289`, `:432`.

#### Scenario: Touche tenue deux secondes

- **WHEN** le joueur tient `Cancel` deux secondes de temps écoulé sur le menu
- **THEN** le menu reçoit un seul appui

#### Scenario: Sous-menu fermé par l'appui, touche toujours tenue

- **WHEN** un sous-menu se retire sur l'appui et que la touche reste tenue
- **THEN** le menu découvert ne reçoit rien tant que la touche n'est pas relâchée puis rappuyée

#### Scenario: Navigation suspendue

- **WHEN** le menu suspend la navigation pendant son fondu et que le joueur appuie sur `Cancel`
- **THEN** le menu ne reçoit rien, et une touche tenue depuis le fondu ne compte qu'après relâchement

### Requirement: Saut des vidéos d'abord

Un appui sur `Cancel` qui fait sauter une vidéo de l'écran du dessus SHALL être consommé, comme avant ce changement, et n'atteindre aucun écran en code.

Source : `CasaEngine/Framework/UI/UIRoot.cs:140-142`, `:170-171`.

#### Scenario: Vidéo qui peut être sautée

- **WHEN** l'écran du dessus est un écran piloté par données qui joue une vidéo qui peut être sautée et que le joueur appuie sur `Cancel`
- **THEN** la vidéo est sautée et aucun écran ne reçoit l'annulation

### Requirement: Écran piloté par données au-dessus

Quand `ScreenStack.Top` est un écran piloté par données, l'annulation non consommée SHALL lui être signalée comme avant ce changement (sa `cancel_command`), et aucun écran en code SHALL ne la recevoir.

Source : `CasaEngine/Framework/UI/UIRoot.cs:123-129`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:259-265`.

#### Scenario: Commande d'annulation au-dessus d'un menu en code

- **WHEN** un écran piloté par données qui déclare une `cancel_command` est `ScreenStack.Top`, au-dessus d'un menu en code qui implémente l'interface, et que le joueur appuie sur `Cancel`
- **THEN** la `cancel_command` est retenue et le menu ne reçoit rien

### Requirement: Boîte de dialogue et annulation

La boîte de dialogue du moteur SHALL ignorer `Cancel` comme avant ce changement. Quand elle est en haut de la couche la plus haute, un écran d'une couche plus basse SHALL ne pas recevoir l'annulation.

Source : `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:36`, `:485`.

#### Scenario: Boîte modale au-dessus d'un menu

- **WHEN** la boîte de dialogue modale est montrée au-dessus d'un menu en code de la couche `Menu` et que le joueur appuie sur `Cancel`
- **THEN** la boîte ne change pas et le menu ne reçoit rien

### Requirement: Sans mapping d'UI et sans allocation

Sans mapping d'UI, aucun écran en code SHALL ne recevoir `Cancel` par ce chemin. Avec un mapping, le traitement d'un appui SHALL n'allouer aucune mémoire dans le code du moteur ajouté par ce changement.

#### Scenario: Projet sans mapping d'UI

- **WHEN** le projet ne nomme pas de mapping d'UI et que le joueur appuie sur Échap
- **THEN** le menu ne reçoit rien et MGUI garde son comportement

#### Scenario: Cent appuis

- **WHEN** l'annulation non consommée est donnée cent fois au menu, une fenêtre d'allocation entourant le seul pas du moteur qui choisit l'écran et l'appelle (le bureau MGUI, qui alloue déjà sur ce chemin, n'y est pas)
- **THEN** la fenêtre compte zéro octet alloué
