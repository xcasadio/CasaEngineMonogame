# Spec Delta

## Purpose

Fixer le traitement d'un shader, d'une texture ou d'un parent absent, et le rechargement à chaud des shaders du moteur.

## ADDED Requirements

### Requirement: Shader absent signalé une fois

Le moteur SHALL retenir l'échec de chargement d'un shader, dessiner avec le shader de secours et n'écrire l'erreur qu'une fois, jusqu'à l'invalidation de ce shader, son remplacement (recompilation d'un effet de projet) ou son ajout au catalogue. Source : `ShaderManager`, `RenderShaderSelector`.

#### Scenario: Shader supprimé

- **WHEN** un matériau dessiné à chaque image désigne un shader absent
- **THEN** une seule erreur est écrite et l'objet s'affiche avec le shader de secours

#### Scenario: Shader réparé

- **WHEN** le shader est invalidé après sa réparation
- **THEN** il est recherché de nouveau

#### Scenario: Effet de projet réparé

- **WHEN** un effet de projet qui ne compilait pas est corrigé et recompilé
- **THEN** il est dessiné sans redémarrage, avec la technique de sa variante

### Requirement: Référence de matériau absente

Le moteur SHALL signaler une fois la texture ou le matériau parent qu'un matériau ne peut pas charger, avec le nom du matériau, l'identifiant et la cause. Source : `MaterialCompiler`.

#### Scenario: Texture supprimée

- **WHEN** un matériau désigne une texture absente
- **THEN** il se compile sans elle et un seul avertissement est écrit

### Requirement: Rechargement à chaud en OpenGL

L'éditeur SHALL compiler les shaders du moteur pour la plateforme qu'il utilise, OpenGL, et le moteur SHALL ne libérer que les effets qu'il a créés. Source : `EditorShaderSourceHotReloadService`, `ShaderWrapper`.

#### Scenario: Shader du moteur modifié

- **WHEN** un fichier source d'un shader du moteur est modifié pendant que l'éditeur tourne
- **THEN** les vues utilisent la nouvelle version

#### Scenario: Deux rechargements

- **WHEN** le même shader est rechargé deux fois
- **THEN** l'effet du gestionnaire de contenu reste utilisable et le premier effet rechargé est libéré

### Requirement: Dessin sans allocation

Le moteur SHALL choisir une variante de shader déjà connue et soumettre un maillage statique sans allouer de mémoire en régime établi. Source : `ShaderVariantLibrary`, `StaticMeshRendererComponent`.

#### Scenario: Images successives

- **WHEN** la même scène est dessinée plusieurs fois
- **THEN** ces deux chemins n'allouent rien après la première image
