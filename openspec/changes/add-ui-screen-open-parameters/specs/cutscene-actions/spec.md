## ADDED Requirements

### Requirement: Paramètres de l'action OpenScreen

L'action de cinématique OpenScreen SHALL accepter un objet facultatif `parameters` qui donne des valeurs aux paramètres de l'écran visé. Un nom ou une valeur que l'écran ne déclare pas MUST faire échouer l'action avec une erreur qui les nomme, sans ouvrir l'écran.

#### Scenario: Écran ouvert avec une valeur

- **WHEN** la cinématique de démarrage d'un monde ouvre `ModeSelect` avec `arrival` = `first`
- **THEN** l'écran s'ouvre avec cette valeur

#### Scenario: Valeur inconnue

- **WHEN** l'action donne `arrival` = `later`, que l'écran ne déclare pas
- **THEN** l'action échoue avec une erreur qui nomme l'écran, `arrival` et `later`, et aucun écran ne s'ouvre

#### Scenario: Cinématique existante

- **WHEN** une cinématique dont l'action OpenScreen n'a pas de `parameters` est lue puis réécrite
- **THEN** l'action écrite ne contient pas ce champ et ouvre l'écran avec ses valeurs par défaut
