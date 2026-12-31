# Spec Delta

## Purpose

Décrire la place, la coexistence, les touches et la durée de vie des boîtes de dialogue d'une scène.

## ADDED Requirements

### Requirement: Boîte dans un rectangle

Une boîte SHALL pouvoir recevoir un rectangle en pixels de la résolution de référence de l'interface. Elle SHALL avoir cette place et cette taille multipliées par le facteur de l'interface, et rester entière à l'écran. Un rectangle et un ancrage au monde donnés ensemble MUST être refusés. Sans rectangle, la place SHALL rester celle d'aujourd'hui.

Source : `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs`

#### Scenario: Interface doublée

- **WHEN** une boîte a le rectangle (8, 8, 140, 48) et que l'interface est dessinée au facteur 2
- **THEN** elle est dessinée à (16, 16) de la vue, large de 280 et haute de 96 pixels

#### Scenario: Fenêtre redimensionnée

- **WHEN** la fenêtre change de taille pendant que la boîte est ouverte
- **THEN** la boîte est replacée au nouveau facteur, sans relancer la frappe

#### Scenario: Texte trop haut

- **WHEN** le texte ne tient pas dans la hauteur donnée
- **THEN** la boîte grandit en hauteur, reste à l'écran, et un seul avertissement est écrit

### Requirement: Boîtes simultanées

Une boîte non modale SHALL laisser les autres écrans écrire et s'animer, et MUST NOT couper la source d'entrée de sa vue. Une boîte SHALL être modale par défaut quand le jeu crée lui-même son écran.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`

#### Scenario: Deux répliques

- **WHEN** une seconde boîte non modale s'ouvre pendant la frappe de la première
- **THEN** les deux frappes avancent ensemble

#### Scenario: Menu de pause

- **WHEN** un écran modal s'ouvre au-dessus de deux boîtes
- **THEN** les deux boîtes s'arrêtent, puis reprennent à sa fermeture
- **AND** Submit agit sur le menu, même si sa couche est plus basse que celle des boîtes

### Requirement: Une boîte reçoit les touches

Parmi les boîtes qui attendent des touches, seule la dernière ouverte SHALL les recevoir. Quand elle se ferme ou cesse d'attendre, les touches SHALL revenir à la précédente. Une boîte qui montre des choix SHALL attendre les touches.

#### Scenario: Une pression

- **WHEN** deux boîtes attendent des touches et que le joueur valide une fois
- **THEN** seule la dernière ouverte avance

#### Scenario: Touches rendues

- **WHEN** cette boîte se ferme et que le joueur valide de nouveau
- **THEN** l'autre boîte avance

#### Scenario: Boîte sans attente

- **WHEN** une boîte qui n'attend pas de touches s'ouvre au-dessus d'une boîte à choix
- **THEN** le joueur continue de choisir dans la boîte à choix, même pendant l'animation de l'autre

### Requirement: Blocage du joueur

Une boîte non modale SHALL dire si elle bloque le joueur de sa vue. Si elle le bloque, le clavier, la souris et la manette MUST NOT agir pour ce joueur ; sinon ils SHALL agir. Une boîte qui montre des choix SHALL toujours le bloquer. Ce blocage MUST NOT empêcher `ExitOnInput` de passer la cutscene.

Source : `CasaEngine/Framework/Input/PlayerInput.cs`

#### Scenario: Joueur libre

- **WHEN** une boîte qui ne bloque pas le joueur est ouverte
- **THEN** le personnage se dirige au clavier et à la manette

#### Scenario: Joueur bloqué à la manette

- **WHEN** une boîte non modale qui bloque le joueur est ouverte et que le stick est poussé
- **THEN** le personnage ne bouge pas

#### Scenario: Choix au stick

- **WHEN** une boîte montre des choix, sans demander de bloquer le joueur, et que le stick est poussé
- **THEN** le choix change et le personnage ne bouge pas

#### Scenario: Passer la cutscene

- **WHEN** une boîte bloque le joueur et qu'il presse l'entrée d'un `ExitOnInput`, au clavier ou à la manette
- **THEN** la cutscene est passée

### Requirement: Pression utilisée par une boîte

La touche ou le bouton qui fait avancer une boîte non modale, ou qui y valide un choix, SHALL être caché au jeu et à `ExitOnInput` jusqu'à son relâchement réel, même si la boîte, sa vue ou son monde disparaît entre-temps. Une pression qu'aucun écran n'utilise MUST NOT être cachée au jeu.

Source : `CasaEngine/Framework/Input/InputComponent.cs`

#### Scenario: Même bouton

- **WHEN** le bouton qui fait avancer la boîte sert aussi à une action du jeu
- **THEN** la pression fait avancer la boîte et l'action n'a pas lieu

#### Scenario: Touche tenue après la fermeture

- **WHEN** la pression ferme la boîte et que la touche reste tenue
- **THEN** le jeu ne la voit qu'à la pression suivante

#### Scenario: Pression sans effet

- **WHEN** le joueur valide pendant qu'une boîte non modale s'ouvre, se ferme ou ne continue pas sur Submit
- **THEN** le jeu lit cette pression

### Requirement: Boîte qui se ferme

Une boîte non modale qui attend des touches SHALL les garder jusqu'à la fin de son animation de fermeture.

#### Scenario: Deux pressions de suite

- **WHEN** le joueur valide de nouveau pendant qu'une boîte se ferme au-dessus d'une autre
- **THEN** l'autre boîte n'avance pas, et la pression faite après la fermeture la fait avancer

### Requirement: Dialogue d'une boîte disparue

Un dialogue Yarn qui continue avec une boîte SHALL s'arrêter quand elle se ferme ou que sa vue disparaît. Sa fin SHALL être annoncée une seule fois et aucune de ses commandes MUST NOT être exécutée ensuite. Il MUST NOT s'arrêter quand la boîte montre une autre ligne, est retirée pour être remise, ou se ferme après qu'un autre dialogue a commencé.

Source : `CasaEngine/Framework/Dialogue/Yarn/DialogueScreenYarnBinding.cs`

#### Scenario: Autre monde

- **WHEN** un autre monde s'installe pendant un dialogue Yarn
- **THEN** le dialogue ne tourne plus et ses commandes suivantes ne sont pas exécutées

#### Scenario: Dialogue relancé à la fin

- **WHEN** un abonné à la fin d'un dialogue en lance un autre sur le même lecteur
- **THEN** le nouveau dialogue continue, et chacun des deux n'annonce sa fin qu'une fois

### Requirement: Boîtes nommées du monde

Un monde SHALL permettre d'ouvrir, de retrouver et de fermer une boîte non modale par son nom. Montrer une ligne sous un nom déjà ouvert SHALL utiliser la même boîte. Ces boîtes MUST NOT avoir de bouton de fermeture. Elles SHALL se fermer et être oubliées quand le monde est vidé ou quand leur vue disparaît ; les valeurs du monde SHALL alors être gardées tant qu'il n'est pas vidé.

#### Scenario: Ligne suivante

- **WHEN** un script montre une ligne dans la boîte « left », déjà ouverte
- **THEN** la boîte reste ouverte et montre la nouvelle ligne

#### Scenario: Changement de monde

- **WHEN** le monde change pendant que deux boîtes sont ouvertes
- **THEN** les deux sont fermées et le joueur n'est plus bloqué par elles

#### Scenario: Marcher au clavier

- **WHEN** une boîte qui ne bloque pas le joueur est ouverte et qu'il marche avec les flèches
- **THEN** la boîte ne prend pas le focus et le personnage continue de marcher

#### Scenario: Monde qui dort

- **WHEN** un monde dort pendant qu'un autre joue, puis reprend, et qu'un script montre une ligne sous un nom ouvert avant le sommeil
- **THEN** une nouvelle boîte visible s'ouvre, avec les valeurs d'avant

### Requirement: Style des boîtes du monde

Un monde SHALL avoir des options par défaut (police, vitesse, animations d'ouverture et de fermeture), appliquées aux boîtes d'un script ou d'une cutscene qui ne les précisent pas.

#### Scenario: Boîte d'une cutscene

- **WHEN** le jeu donne une police par défaut et qu'une cutscene ouvre une boîte
- **THEN** la boîte utilise cette police
