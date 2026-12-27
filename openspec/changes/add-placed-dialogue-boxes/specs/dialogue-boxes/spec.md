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

Une boîte non modale SHALL laisser les autres écrans écrire et s'animer. Une boîte SHALL être modale par défaut quand le jeu crée lui-même son écran.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`

#### Scenario: Deux répliques

- **WHEN** une seconde boîte non modale s'ouvre pendant la frappe de la première
- **THEN** les deux frappes avancent ensemble

#### Scenario: Menu de pause

- **WHEN** un écran modal s'ouvre au-dessus de deux boîtes
- **THEN** les deux boîtes s'arrêtent, puis reprennent à sa fermeture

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

Une boîte non modale SHALL dire si elle bloque le joueur. Si elle le bloque, le clavier, la souris et la manette MUST NOT agir sur le jeu. Sinon ils SHALL agir, sauf la touche ou le bouton que la boîte vient d'utiliser, caché au jeu jusqu'à son relâchement.

Source : `CasaEngine/Framework/Input/PlayerInput.cs`

#### Scenario: Joueur libre

- **WHEN** une boîte qui ne bloque pas le joueur est ouverte
- **THEN** le personnage se dirige au clavier et à la manette

#### Scenario: Joueur bloqué à la manette

- **WHEN** une boîte non modale qui bloque le joueur est ouverte et que le stick est poussé
- **THEN** le personnage ne bouge pas

#### Scenario: Même bouton

- **WHEN** le bouton qui fait avancer la boîte sert aussi à une action du jeu
- **THEN** la pression fait avancer la boîte et l'action n'a pas lieu

### Requirement: Boîtes nommées du monde

Un monde SHALL permettre d'ouvrir, de retrouver et de fermer une boîte non modale par son nom. Montrer une ligne sous un nom déjà ouvert SHALL utiliser la même boîte. Toutes les boîtes du monde SHALL se fermer quand il est vidé.

#### Scenario: Ligne suivante

- **WHEN** un script montre une ligne dans la boîte « left », déjà ouverte
- **THEN** la boîte reste ouverte et montre la nouvelle ligne

#### Scenario: Changement de monde

- **WHEN** le monde change pendant que deux boîtes sont ouvertes
- **THEN** les deux sont fermées et le joueur n'est plus bloqué par elles
