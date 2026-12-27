# Spec Delta

## ADDED Requirements

### Requirement: Écran qui n'attend pas de touches

Un écran SHALL pouvoir déclarer qu'il n'attend pas de touches. La pile SHALL alors l'ignorer pour Submit, Cancel, les directions, la suspension de la navigation et le choix de l'écran qui exécute ses commandes. Un écran qui ne déclare rien SHALL attendre les touches, comme avant ce changement.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`, `CasaEngine/Framework/UI/UIRoot.cs`

#### Scenario: Menu sous un écran d'information

- **WHEN** un écran qui n'attend pas de touches s'ouvre au-dessus d'un menu
- **THEN** le menu reçoit encore les touches et les clics

### Requirement: Écran gelé

Un écran gelé par un écran modal placé au-dessus MUST NOT recevoir Submit, Cancel ni les directions, quelle que soit sa couche. Parmi les écrans non gelés, les règles d'avant ce changement SHALL rester les mêmes.

#### Scenario: Menu de couche plus basse

- **WHEN** un menu modal de couche `Menu` s'ouvre au-dessus d'une boîte de couche `Modal` et que le joueur valide
- **THEN** le menu reçoit Submit et la boîte n'avance pas

#### Scenario: HUD au-dessus d'une boîte modale

- **WHEN** un écran non modal de couche `HUD` est poussé après une boîte modale et que le joueur valide
- **THEN** la boîte reçoit Submit
