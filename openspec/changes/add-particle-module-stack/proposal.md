# Proposal

## Why

Un émetteur de particules a des réglages fixes : une émission, une forme, un groupe de valeurs de départ, un groupe de simulation, un dessin. On ne peut ni ajouter un deuxième exemplaire d'un réglage, ni en retirer un, ni en couper un pour comparer, ni en changer l'ordre. Chaque nouvelle capacité ajoute des champs à toutes les classes, au format, à l'Inspector et à une même fonction de calcul.

Équivalent moderne, lu dans la documentation officielle de Niagara : un émetteur est une pile de modules, rangés par groupes (« Emitter Spawn », « Particle Spawn », « Particle Update », « Render »), exécutés de haut en bas ([Overview of Niagara Effects](https://dev.epicgames.com/documentation/en-us/unreal-engine/overview-of-niagara-effects-for-unreal-engine)).

## What Changes

- **Une pile par émetteur**, en quatre sections : Émission, Naissance, Mise à jour, Dessin. On y ajoute, duplique, retire, coupe et déplace des modules.
- **Les réglages actuels deviennent des modules** (table du design). Aucun effet nouveau n'est ajouté ici.
- **BREAKING, API C#** : `ParticleEmitterDefinition.Emission`, `Shape`, `Initial`, `Flip`, `Simulation`, `Collision`, `Renderer` et `Trail` sont remplacés par la liste `Modules`.
- **Format** : une version de plus pour `.particle`. Tout fichier d'une version plus ancienne se lit et se dessine comme avant, au bit près. Un enregistrement écrit la nouvelle version, sans changer l'image.
- **BREAKING, commande à distance** : les clés courtes de `particle.set_property` (`rate`, `shape`…) sont remplacées par l'adresse d'un module.
- **Éditeur** : pile dans l'Inspector et dans System Overview, annulation, aperçu, timeline.

### Faits vérifiés (code de `32b6742fe`)

- Un seul objet calcule tout, `FixedParticleEmitterRuntimeModules` ; les interfaces de module sont internes et n'ont que lui (`ParticleRuntimeModuleInterfaces.cs:7`, `:12`, `:18`).
- L'ordre du calcul est fixe : gravité et accélérations, frein, déplacement (avec le sol), orbites et radiales, amortissement, rotation, courbes (`ParticleRuntimeModuleInterfaces.cs:257-342`).
- L'ordre des tirages à la naissance est fixe et des tests en gardent l'empreinte (`ParticleRuntimeModuleInterfaces.cs:102-195`, `ParticlePlaybackIdentityTests.cs`).
- Les forces sont déjà une liste ordonnée, que l'on complète et réordonne dans l'éditeur (`ParticleEmitterDefinition.cs:523`, `ParticleAssetInspectorPanel.cs:983`).
- Le format est en version 10 ; l'écriture choisit la plus petite version qui suffit, de 2 à 10 (`ParticleEffectAsset.cs:13`, `ParticleEffectAssetJsonWriter.cs:24-55`). Le numéro 9 est pris par une branche publiée (ADR-0548).
- L'annulation garde deux copies de tout l'asset (`ParticleAssetEditing.cs`).
- Le frein, le rayon, l'angle et la taille de la forme, le tri, la profondeur, la file et la couche n'ont pas de ligne dans l'Inspector.
- Le type `ParticleEmitterDefinition` ou `ParticleEffectAsset` est cité par 14 fichiers de `CasaEngine`, 14 de l'éditeur, 9 de `CasaEngine.EditorServices`, 8 des démos et 74 des tests.

### Ce qui existe déjà, et les documents périmés

Ajouté depuis la « V1 » : rendu `Mesh` et sa rotation, quads étirés, rubans, collision avec un sol horizontal, sous-émetteurs, cinq forces, mélange soustractif, couleur HDR, lignes de flipbook, lecture par pas entiers. Il manque : la pile, les paramètres d'effet, et tout ce que le « Hors périmètre » nomme.

| Document | Ce qui est faux aujourd'hui |
| --- | --- |
| `docs/engine/particle-system-v1-v2-migration.md` | Version « currently 2 », trois mélanges, et « none of it exists » pour les collisions, sous-émetteurs, rubans, quads étirés, maillages et attracteurs. Une version absente serait lue comme `CurrentVersion` ; elle l'est comme 2. |
| `docs/engine/particle-system-v1-v2-migration-design-notes.md` | Propose un champ `modules` à côté des champs fixes : deux chemins, refusés ici. |
| `docs/engine/particle-system-features-design-notes.md` | Décrit comme à faire des éléments livrés (rubans, quads étirés, maillages, collision de plan, attraction). |
| `docs/engine/particles.md`, `docs/architecture/particles.md` | Version 8, écriture « from 2 to 8 » ; `particles.md` dit à deux endroits le contraire sur l'asset illisible (D15). |
| `docs/editor/particles-editor.md` | « Version: 7 » pour tout fichier ; le panneau affiche la version courante, 10. |

### Hypothèses, à prouver par les tâches

- Calculer module par module, sur toutes les particules vivantes, ne coûte pas plus cher que la boucle actuelle. Mesure : tâches 1.1 et 1.2.

### Hors périmètre (suites possibles)

- Calcul sur la carte graphique, collisions avec le décor, éclairage, fumée adoucie.
- Nouveaux modules : turbulence, vitesse limite, taille ou couleur selon la vitesse, émission selon la distance.
- Modules écrits par un plugin ; plusieurs dessins par émetteur ; glisser-déposer ; héritage entre effets.
- Un graphe de nœuds. La pile est une liste ; l'étude d'un graphe de shaders est menée à part.
- Les paramètres d'effet : changement `add-particle-effect-parameters`, qui suit celui-ci.

**Base.** Ce changement commence après la fin d'`add-particle-ribbons-and-stretch` (mode `line` des trainées, tâches 3.x) et d'`add-smoothed-trails`. Leur réglage `smoothing` fera partie du module de ruban. Aucune de leurs tâches n'est reprise ici.

## Capabilities

### New Capabilities

- `particle-module-stack` : la pile d'un émetteur, son ordre, son format et son édition.

### Modified Capabilities

Aucune : `openspec/specs/` n'a pas encore de spec de particules.

## Impact

- **Runtime** (`CasaEngine`) : `Framework/Particles/Authoring`, `Runtime`, `Rendering`, `Serialization`, `ParticleSystemComponent.cs`, `VisualEffectRuntime.cs`.
- **Éditeur** : `ParticleEffectAssetJsonWriter.cs` ; `ParticleAssetInspectorPanel.cs`, `SystemOverviewCanvas.cs`, `ParticleTimelinePanel.cs`, `ParticleEmitterPresets.cs`, `EditorRemoteParticleCommands.cs`.
- **Démos et tests** : tous ceux qui construisent un émetteur en C#.
- **Convertisseurs de jeux** : liste complète dans le design, « Ce qui change pour un convertisseur ».

## Documentation Impact

- **Engine** : `particles.md` et `particle-system-features.md` réécrits autour de la pile, avec la table de correspondance entre anciens et nouveaux membres C# ; les deux documents `particle-system-v1-v2-migration*.md` supprimés, leur reste utile étant dans l'ADR ; `particle-system-features-design-notes.md` réduit à ce qui n'existe pas.
- **Editor** : `docs/editor/particles-editor.md`, `docs/editor/editor-remote-control.md`.
- **Architecture** : `docs/architecture/particles.md` (passes, ordre, mémoire, point d'extension).
- **Tutorials** : `docs/tutorials/particles.md`.
- **ADR** : [ADR-0656](../../../docs/decisions/0656-a-particle-emitter-is-a-stack-of-modules.md), `Proposed`.
- **Screenshots** : `docs/images/editor/particles-editor-document.png` refaite ; une capture de la pile.
- **Examples** : un état de `ParticleModulesDemo` et son `.particle`.
- **Documentation validation** : ligne S19 de `docs/documentation-coverage.md`, `python -I Tools/check_docs.py --strict`, relecture indépendante.
