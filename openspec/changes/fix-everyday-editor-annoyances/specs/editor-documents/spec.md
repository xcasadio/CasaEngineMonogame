## ADDED Requirements

### Requirement: Un fichier changé ailleurs n'est pas écrasé sans question
Quand le fichier d'un asset d'entité ou d'un aperçu ouvert change hors de l'éditeur, l'éditeur SHALL le relire si le document n'est pas modifié, et MUST demander avant de l'écraser sinon (sources : `EntityAssetEditorPanel.cs`, `GameEditor.cs`).

#### Scenario: Document non modifié
- **WHEN** un autre programme change le fichier d'une entité ouverte et non modifiée
- **THEN** l'éditeur montre le nouveau contenu

#### Scenario: Document modifié
- **WHEN** l'auteur enregistre une entité modifiée dont le fichier a changé ailleurs
- **THEN** l'éditeur demande avant d'écraser, et un refus laisse le fichier intact

### Requirement: Couper et copier visent le document actif
Les raccourcis d'édition MUST NOT agir sur un document qui n'est pas actif (source : `GameEditor.cs`).

#### Scenario: Ctrl+X dans le monde
- **WHEN** le monde est actif, qu'un écran est ouvert dans un autre onglet et que l'auteur presse Ctrl+X
- **THEN** l'écran et son historique ne changent pas
