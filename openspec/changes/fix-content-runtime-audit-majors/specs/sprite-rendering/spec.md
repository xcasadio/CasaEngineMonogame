# Spec Delta

## ADDED Requirements

### Requirement: Champ de tri illisible signalé

Le moteur SHALL garder la valeur par défaut d'un champ de tri 2D présent mais illisible, avec un avertissement qui donne la clé et la valeur. Source : `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs`.

#### Scenario: Faute dans render_pass

- **WHEN** une entité donne à `render_pass` un nom inconnu
- **THEN** la passe par défaut est utilisée et un avertissement donne la clé et le nom

### Requirement: Champ de sprite manquant nommé

Le moteur SHALL nommer le champ manquant quand un `.sprite`, un de ses volumes ou un de ses points d'attache ne peut pas être lu. Source : `CasaEngine/Framework/Assets/Sprites/SpriteData.cs`.

#### Scenario: Position absente

- **WHEN** un `.sprite` n'a pas de `location`
- **THEN** le message d'échec contient `location`

### Requirement: États du périphérique remis

Le moteur SHALL remettre les états du périphérique graphique après le dessin des files 2D, et ne libérer que l'effet de sprite qu'il a créé. Source : `CasaEngine/Framework/Application/Components/Renderer2DComponent.cs`, `SpriteRendererComponent.cs`.

#### Scenario: Files 2D dessinées

- **WHEN** des textes et des sprites d'écran viennent d'être dessinés
- **THEN** les états de fusion, de profondeur et de rasterisation sont ceux d'avant
