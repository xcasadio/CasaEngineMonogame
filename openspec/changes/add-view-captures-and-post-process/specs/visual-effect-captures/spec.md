## ADDED Requirements

### Requirement: Image de la vue

Une capture de source `view` SHALL prendre une seule fois l'image de la scène de la vue qui montre le monde de l'effet, sans l'interface ni les couches d'écran. Un `mesh` qui la cite SHALL paraître au plus tard à l'image affichée suivante, et MUST ne pas figurer dans l'image prise. Une clé de caméra, de cible ou de taille MUST y être refusée.

Source : ADR-0413 ; `CasaEngine/Framework/Rendering/DefaultUICompositionService.cs`

#### Scenario: Interface absente

- **WHEN** une capture de vue est prise pendant qu'un menu est affiché
- **THEN** l'image montre la scène sans le menu

#### Scenario: Courbe de tons appliquée une fois

- **WHEN** un plan non éclairé montre l'image et couvre exactement la vue, en `LinearHdr` sans bloom
- **THEN** ses pixels ont la couleur de la scène à l'arrondi près

#### Scenario: Redimensionnement et perte

- **WHEN** la fenêtre change de taille après la prise, puis le périphérique perd le contenu de l'image
- **THEN** le maillage montre d'abord l'image étirée, puis n'est plus dessiné, avec un seul avertissement

#### Scenario: Vue non relisible

- **WHEN** la vue garde sa couleur d'une image à l'autre dans le tampon d'affichage
- **THEN** le maillage n'est pas dessiné et un seul avertissement nomme la vue
