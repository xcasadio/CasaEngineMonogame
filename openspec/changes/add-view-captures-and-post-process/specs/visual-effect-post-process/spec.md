## ADDED Requirements

### Requirement: Effet plein écran sous l'interface

Un `.vfx` SHALL accepter un élément `post_process` qui redessine l'image de la vue par un effet du projet, après la scène et avant le voile, la couche 2D et l'interface. Sans élément actif, l'image et le chemin de rendu MUST être ceux d'avant.

Source : ADR-0413 ; ADR-0391

#### Scenario: Interface intacte

- **WHEN** un effet décale toute l'image pendant qu'une interface est affichée
- **THEN** la scène est décalée et les pixels de l'interface ne changent pas

#### Scenario: Demi-opacité

- **WHEN** l'opacité vaut 0,5 et l'effet décale l'image
- **THEN** chaque pixel est la moyenne de l'image d'origine et de l'image décalée

#### Scenario: Voile sous une caméra 2D

- **WHEN** un voile `BelowUI` est actif sous une caméra 2D quand l'effet commence
- **THEN** le voile n'est déformé à aucune image

#### Scenario: Deux éléments

- **WHEN** deux éléments sont actifs
- **THEN** le second lit la sortie du premier

### Requirement: Paramètres et temps

Les paramètres du shader SHALL suivre leurs pistes, en secondes, sur le temps du monde ou l'horloge avancée par le jeu. Le résultat à un instant donné MUST ne pas dépendre de la cadence d'affichage. Un paramètre inconnu du shader, ou un shader qui déclare `HistoryTexture`, SHALL empêcher le départ de l'effet avec un message qui le nomme.

Source : ADR-0413 ; ADR-0378

#### Scenario: Deux cadences

- **WHEN** l'effet est joué à 30 puis à 144 images par seconde
- **THEN** les paramètres au même instant sont les mêmes

#### Scenario: Pause

- **WHEN** l'horloge du jeu s'arrête
- **THEN** les paramètres gardent leur valeur

### Requirement: Déformation fournie par le moteur

`preset: distortion` SHALL déformer l'image de la vue sans shader de projet, avec trois paramètres animables : `Strength`, `Scale` et `Scroll`. Un élément SHALL avoir `effect` ou `preset`, et une seule de ces clés. Avec une force nulle, l'image MUST rester celle de la vue, à l'arrondi près.

Source : ADR-0413 ; `CasaEngine/Content/Shaders/ScreenDistortion.fx`

#### Scenario: Onde de moins d'une seconde

- **WHEN** une cutscene joue l'effet, dont la force monte puis revient à 0 en 0,8 seconde
- **THEN** la vue ondule sous une interface immobile, puis redevient exactement celle d'avant

#### Scenario: Format de la fenêtre

- **WHEN** le même effet est joué dans une fenêtre 4:3 puis 16:9 de même hauteur
- **THEN** les ondes ont la même longueur et la même force en pixels

### Requirement: Déclenchement et fin

`PlayEffect` SHALL jouer un `post_process` depuis une cutscene. À la fin, à un arrêt ou à un remplacement de la lecture, la vue MUST redevenir normale et les cibles retourner à la réserve.

Source : ADR-0413 ; ADR-0351

#### Scenario: Cutscene arrêtée

- **WHEN** la cutscene est arrêtée au milieu de l'effet
- **THEN** l'image suivante n'est plus déformée

### Requirement: Coût, format et édition

Une image dessinée MUST n'allouer aucune mémoire de plus qu'une image sans effet, et un redimensionnement MUST ne laisser aucune cible à l'ancienne taille. Un `post_process` dans une version plus ancienne SHALL être refusé avec son chemin. L'éditeur SHALL ajouter, régler, annuler, enregistrer et montrer l'élément.

Source : ADR-0413 ; `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`

#### Scenario: Paramètres proposés

- **WHEN** l'utilisateur choisit un effet dans l'inspecteur
- **THEN** les paramètres que son shader déclare sont proposés, sans les entrées fournies par le moteur
