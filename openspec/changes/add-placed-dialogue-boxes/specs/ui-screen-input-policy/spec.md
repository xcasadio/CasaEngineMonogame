# Spec Delta

## ADDED Requirements

### Requirement: Écran qui n'attend pas de touches

Un écran SHALL pouvoir déclarer qu'il n'attend pas de touches. La pile SHALL alors l'ignorer pour Submit, Cancel, les directions, la suspension de la navigation et le choix de l'écran qui exécute ses commandes. Un écran qui ne déclare rien SHALL attendre les touches, comme avant ce changement.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`, `CasaEngine/Framework/UI/UIRoot.cs`

#### Scenario: Menu sous un écran d'information

- **WHEN** un écran qui n'attend pas de touches s'ouvre au-dessus d'un menu
- **THEN** le menu reçoit encore les touches et les clics

### Requirement: Écran gelé

Un écran gelé par un écran modal placé au-dessus MUST NOT recevoir Submit, Cancel ni les directions, quelle que soit sa couche. Une boîte modale au sommet de la plus haute couche SHALL recevoir Submit, comme avant ce changement.

#### Scenario: Menu de couche plus basse

- **WHEN** un menu modal de couche `Menu` s'ouvre au-dessus d'une boîte de couche `Modal` et que le joueur valide
- **THEN** le menu reçoit Submit et la boîte n'avance pas

#### Scenario: HUD au-dessus d'une boîte modale

- **WHEN** un écran non modal de couche `HUD` est poussé après une boîte modale et que le joueur valide
- **THEN** la boîte reçoit Submit

### Requirement: Receveur de Submit sans écran modal

Sans boîte modale au sommet de la plus haute couche, Submit SHALL aller au plus haut des écrans non gelés qui attendent des touches et qui ont le focus ou agissent sur Submit sans lui. Un écran sans focus qui n'agit pas sur Submit MUST NOT le retirer à l'écran du dessous. La suspension de Submit SHALL suivre l'écran qui le reçoit quand il agit sur Submit lui-même ; pour un autre écran, celle de l'écran du sommet SHALL compter aussi.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`

#### Scenario: Menu non modal au-dessus d'une boîte

- **WHEN** un menu non modal qui a le focus est ouvert au-dessus d'une boîte non modale et que le joueur valide
- **THEN** le menu reçoit Submit et la boîte n'avance pas

#### Scenario: HUD sans focus au-dessus d'une boîte

- **WHEN** un HUD sans focus est ouvert au-dessus d'une boîte non modale et que le joueur valide
- **THEN** la boîte avance

#### Scenario: Choix montrés sous un HUD

- **WHEN** une boîte non modale montre des choix sous un HUD sans focus
- **THEN** le premier choix prend le focus et le joueur peut choisir

#### Scenario: Choix pendant une animation

- **WHEN** une boîte à choix s'ouvre ou se ferme, avec ou sans HUD au-dessus, et que le joueur valide ou clique sur un choix
- **THEN** aucun choix n'est pris

#### Scenario: HUD en animation

- **WHEN** un HUD sans focus suspend la navigation au-dessus d'une boîte non modale et que le joueur valide
- **THEN** la boîte avance
