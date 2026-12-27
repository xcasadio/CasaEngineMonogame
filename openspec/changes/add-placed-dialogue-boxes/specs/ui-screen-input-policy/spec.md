# Spec Delta

## ADDED Requirements

### Requirement: Écran qui n'attend pas de touches

Un écran SHALL pouvoir déclarer qu'il n'attend pas de touches. La pile SHALL alors l'ignorer pour Submit, Cancel, les directions, la suspension de la navigation et le choix de l'écran qui exécute ses commandes. Un écran qui ne déclare rien SHALL attendre les touches, comme avant ce changement.

Source : `CasaEngine/Framework/UI/ScreenStack.cs`, `CasaEngine/Framework/UI/UIRoot.cs`

#### Scenario: Menu sous un écran d'information

- **WHEN** un écran qui n'attend pas de touches s'ouvre au-dessus d'un menu
- **THEN** le menu reçoit encore les touches et les clics

### Requirement: Gel et blocage séparés

La pile SHALL cesser de mettre à jour les écrans placés sous un écran modal, et eux seuls. Un écran non modal qui bloque le jeu MUST NOT geler les écrans du dessous. Un écran dont les deux déclarations sont égales SHALL se comporter comme avant ce changement.

#### Scenario: Blocage sans gel

- **WHEN** un écran non modal bloque le jeu au-dessus d'un écran animé
- **THEN** l'écran animé continue et le jeu ne reçoit pas les entrées
