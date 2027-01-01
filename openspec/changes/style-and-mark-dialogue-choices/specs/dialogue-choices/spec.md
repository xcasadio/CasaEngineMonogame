# Spec Delta

## ADDED Requirements

### Requirement: Aspect des réponses donné par le balisage

Quand le balisage de la boîte déclare un `Button` nommé `btnChoice` dans `pnlChoices`, chaque réponse SHALL en être une copie, avec les styles du balisage. Le modèle lui-même MUST NOT apparaître dans la boîte. Sans modèle, les réponses SHALL garder leur aspect actuel (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs`, `RefreshChoices`).

#### Scenario: Modèle avec un aspect de marque

- **WHEN** le modèle donne `Background` et `FocusedBackground`, et que la boîte montre trois réponses
- **THEN** trois boutons ont ce fond, et celui qui est marqué a le fond de marque

#### Scenario: Sans modèle

- **WHEN** le balisage ne déclare pas `btnChoice`
- **THEN** les réponses ont l'aspect et la taille d'avant, sans avertissement

### Requirement: Texte d'une réponse

Si le modèle n'a pas de contenu, ou a un `TextBlock` pour contenu direct, la boîte SHALL y écrire le texte de la réponse. Sinon, les liaisons du modèle SHALL lire le texte (`Text`) et l'index (`Index`) de la réponse.

#### Scenario: Texte d'exemple

- **WHEN** le modèle contient un `TextBlock` avec un texte d'exemple
- **THEN** chaque réponse montre son propre texte

#### Scenario: Image et texte

- **WHEN** le modèle contient une image et un `TextBlock` lié à `Text`
- **THEN** chaque réponse montre l'image et son propre texte

### Requirement: Modèle inutilisable

Un `btnChoice` placé hors de `pnlChoices`, d'un autre type que `Button`, ou qui contient un élément nommé SHALL donner un avertissement qui nomme l'écran et la cause. Les réponses SHALL alors garder l'aspect sans modèle.

#### Scenario: Mauvais type

- **WHEN** `btnChoice` est un `TextBlock`
- **THEN** un avertissement le dit, et les réponses s'affichent et se valident

### Requirement: Réponse marquée au départ

`ShowChoices` SHALL accepter l'index de la réponse marquée à l'ouverture de la liste. Sans index, la première SHALL être marquée. Un index hors de la liste MUST être refusé par une exception, sans changer l'état ni envoyer d'événement.

#### Scenario: Seconde réponse

- **WHEN** la liste « Oui », « Non » s'ouvre avec l'index 1 et que le joueur valide une fois
- **THEN** la réponse choisie est « Non »

#### Scenario: Index refusé

- **WHEN** la liste a deux réponses et l'index vaut 2
- **THEN** l'appel lève une exception et la boîte garde ce qu'elle montrait

### Requirement: Changement de la réponse marquée

La boîte SHALL donner l'index de la réponse marquée, et envoyer un événement quand la marque visible passe d'une réponse à une autre. L'événement SHALL porter l'ancien index, le nouveau et le texte. Il MUST NOT partir à l'ouverture de la liste, à une nouvelle liste, à la fermeture, au survol, au clic, ni quand la boîte retrouve le focus sur la même réponse.

#### Scenario: Touche Bas

- **WHEN** la première réponse est marquée et que le joueur appuie sur Bas
- **THEN** un seul événement part, de l'index 0 à l'index 1

#### Scenario: Ouverture

- **WHEN** la liste s'ouvre
- **THEN** aucun événement ne part, et l'index marqué est celui du départ

#### Scenario: Fermeture depuis le gestionnaire

- **WHEN** le gestionnaire ferme la boîte
- **THEN** la boîte se ferme sans erreur
