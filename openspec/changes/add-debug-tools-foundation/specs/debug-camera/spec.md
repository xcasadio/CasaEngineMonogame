# Spec Delta

## Purpose

Permet de regarder une scène depuis n'importe où, en marche comme en pause, sans que le jeu s'en aperçoive.

## ADDED Requirements

### Requirement: Remplacement au rendu seulement

La caméra libre SHALL remplacer le point de vue du rendu de la vue du jeu. La caméra que le jeu lit et règle MUST rester inchangée. Au premier allumage, la caméra libre SHALL partir du point de vue du jeu.

#### Scenario: Le jeu lit sa caméra

- **WHEN** la caméra libre est active et éloignée du joueur
- **THEN** la caméra de la vue, lue par le jeu, garde sa position, et les conversions entre écran et monde du jeu donnent les mêmes valeurs

#### Scenario: Extinction

- **WHEN** la caméra libre est éteinte
- **THEN** l'image suivante est vue par la caméra du jeu, à sa position du moment

### Requirement: Changement de monde

La caméra libre SHALL rester active et garder sa position quand le jeu change de monde.

#### Scenario: Monde suivant

- **WHEN** le jeu passe du monde A au monde B pendant que la caméra libre est active
- **THEN** B est vu par la caméra libre

### Requirement: Clavier et souris

Tant que la caméra libre est active, le clavier et la souris SHALL lui revenir ; le jeu et son interface SHALL les voir au repos. La manette SHALL rester au jeu. Le menu SHALL passer avant la caméra libre.

#### Scenario: Jouer à la manette en vol

- **WHEN** la caméra libre est active et le jeu en marche
- **THEN** la manette dirige le joueur, et le clavier et la souris dirigent la caméra

#### Scenario: Touche tenue à l'allumage

- **WHEN** une touche est tenue par le joueur au moment où la caméra libre s'allume
- **THEN** le jeu la voit relâchée une fois

### Requirement: Position réglable à distance

La position, l'orientation et la vitesse de la caméra libre SHALL se lire et se régler par le registre.

#### Scenario: Cadrage par un agent

- **WHEN** un client règle la position et l'orientation, puis demande une capture de la vue
- **THEN** la capture montre la scène depuis ce point
