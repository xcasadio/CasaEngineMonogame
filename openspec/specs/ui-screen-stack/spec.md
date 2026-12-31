# ui-screen-stack Specification

## Purpose

Fixer l'ordre de mise à jour de la pile d'écrans d'une vue quand des écrans y entrent ou en sortent pendant la mise à jour.

## Requirements

### Requirement: Retrait pendant la mise à jour de la pile

Pendant la mise à jour de la pile, le moteur SHALL mettre à jour à cette image chaque écran resté sur la pile et situé au-dessus du point de départ de la boucle, même quand un écran est retiré de la pile pendant la boucle. Un écran retiré avant que la boucle l'atteigne SHALL NOT être mis à jour à cette image. Le retrait SHALL rester immédiat.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`

#### Scenario: Un écran se retire pendant sa propre mise à jour

- **WHEN** la pile contient A, B, C de bas en haut, sans écran bloquant, et A se retire de la pile pendant sa mise à jour
- **THEN** B et C sont mis à jour à cette image, et A est absent de la pile dès son retrait

#### Scenario: Un écran retire un écran déjà mis à jour

- **WHEN** la pile contient A, B, C et B retire A pendant sa mise à jour
- **THEN** C est mis à jour à cette image

#### Scenario: Un écran retire un écran pas encore mis à jour

- **WHEN** la pile contient A, B, C et A retire B pendant sa mise à jour
- **THEN** C est mis à jour à cette image, et B ne l'est pas

### Requirement: Ajout pendant la mise à jour de la pile

Un écran poussé sur la pile pendant la mise à jour de la pile SHALL être mis à jour à la même image, y compris quand l'écran qui l'a poussé se retire de la pile dans la même mise à jour, avant ou après l'avoir poussé.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`, `CasaEngine/Framework/UI/DataDrivenScreen.cs`

#### Scenario: Un écran en pousse un autre

- **WHEN** la pile contient A et A pousse B pendant sa mise à jour
- **THEN** B est mis à jour à cette image

#### Scenario: Un écran pousse un autre puis se retire

- **WHEN** la pile contient A, A pousse B puis se retire pendant sa mise à jour
- **THEN** B est mis à jour à cette image
