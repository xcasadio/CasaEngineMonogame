# Proposal

## Why

Un effet de surface nouveau (bouclier, dissolution, eau) demande aujourd'hui un shader `.fx`, une classe C# et son enregistrement. Un projet ne peut pas donner ses propres réglages à un matériau sans code. L'auteur veut dessiner ces surfaces par nœuds, puis en faire des variantes sans recompiler.

Décisions de l'auteur (2027-01-01), sur l'étude du même jour : étapes 0 à 3, puis il juge ; un gabarit ; sans éclairage d'abord ; le `.fx` généré est dans git ; la limite de textures bloque, les autres avertissent ; le nœud de code vient après l'étape 3 ; le chantier commence après celui des cutscenes. Le plan est approuvé le même jour, avec quatre réponses inscrites dans `tasks.md`, « Décisions de l'auteur ».

## What Changes

- **Étape 0, preuve.** Un gabarit de shader rempli à la main, mesuré contre des seuils chiffrés. Un seuil manqué arrête tout le changement.
- **Étape 1, réglages sans C#.** Un nouveau fichier `.matdef` déclare les réglages d'un matériau et son shader. Utile seule, avec un `.fx` écrit à la main.
- **Étape 2, traducteur.** Un nouveau fichier `.materialgraph` de 20 types de nœuds devient un `.fx` complet et lisible et son `.matdef`. Sans écran.
- **Étape 3, éditeur.** Le graphe s'édite avec le contrôle `MGGraphView` de MGUI : aperçu, erreurs sur le nœud, coût, annulation, commande à distance.

Un seul changement plutôt qu'un par étape : les étapes 2 et 3 n'ont pas de sens sans les précédentes, et le critère d'arrêt de l'étape 0 les gouverne toutes. Chaque étape finit sur un état livrable. L'étape 1 a sa propre capacité et son propre ADR.

Aucune rupture : aucun fichier `.material`, aucune API publique de CasaEngine ne change de sens. Dans MGUI, les ajouts gardent le comportement par défaut.

### Faits vérifiés (code de `48f0779c1`)

- Un type de matériau est du C# : trois sont intégrés, et `MaterialDefinitionRegistry.Register` en ajoute (`MaterialDefinitionRegistry.cs:28`). Le registre refuse deux types pour une même classe (`AddDefinition`, même fichier).
- Une clé inconnue rend un `.material` illisible (`MaterialAssetJsonSerializer.cs`, `KeyNotFoundException`).
- `definition_id` est un texte cherché dans le registre (`MaterialAsset.cs:37-42`). Le catalogue d'assets est statique et donne le fichier d'un identifiant (`AssetCatalog.cs:43`), ce dont `MaterialDependencyIndex` se sert déjà.
- L'éditeur compile les `.fx` du projet hors du fil du jeu et garde la dernière version valide (`EditorProjectEffectService.cs`, `ProjectEffectSet.Apply`). Sa liste d'effets est faite à l'ouverture du projet : un effet ajouté ensuite est ignoré (constructeur de `ProjectEffectSet`).
- La publication compile chaque `.fx` du catalogue et ne livre pas les sources (`PublishGameFolder.cs:44-99`).
- Un fichier compilé pour OpenGL contient le texte GLSL de chaque programme. Lu dans un `UnlitTexture.xnb` déjà construit, antérieur de quelques commits : ses programmes de pixel ont de 74 à 135 lignes de calcul. On peut donc compter sans outil nouveau.
- Les ombres et la profondeur ont leurs propres shaders, qui ne lisent que l'alpha d'une texture (`ShadowPass.cs`, `SceneDepthPass.cs`, `MaterialBase.ShadowMaskTexture`).
- Les modèles animés n'acceptent que `LitDiffuseMaterial` et `LitPbrMaterial` (`SkinnedMeshRendererComponent.cs:90-102`).
- `RenderStateCache` ne règle que le filtrage de la première texture et croit ensuite le connaître (`RenderStateCache.cs`, `SamplerStates[0]`).
- `World.ScaledTime` arrive déjà au dessin des modèles statiques, pour le défilement des UV (`StaticMeshRendererComponent.cs:829-838`). Il n'avance pas dans l'éditeur hors Play.
- `MGGraphView` n'est utilisé par aucun projet de CasaEngine. Sa règle de compatibilité des types est créée en dur à quatre endroits, sa pile d'annulation est à lui seul, et il n'a pas de commande pour changer une valeur de nœud (`MGUI/MGUI.Core/UI/Graph/`, lu à la version épinglée `6148ade`).

### Hypothèses, à prouver par l'étape 0

- La compilation est assez rapide pour un bouton Apply.
- Le filtrage écrit dans un `sampler_state` du `.fx` est bien appliqué sous OpenGL.
- `MGGraphView` tient 60 nœuds sans ralentir l'éditeur.

### Périmètre

Modèles statiques, surface sans éclairage, quatre modes (Opaque, Masked, Transparent, Additive).

### Hors périmètre

- Étape 4 : ombres et profondeur qui suivent le masque. Étape 5 : éclairage PBR et normal maps. Étape 6 : nœud de code. Étape 7 : modèles animés. Chacune aura son changement, après le jugement de l'auteur.
- Particules, effets, sprites, plein écran : le gabarit est prévu pour (design, D4), rien n'est branché.
- Groupes de nœuds, vignettes dans les nœuds, interrupteurs statiques, déplacement de sommets, image et profondeur de la scène.
- Conversion des matériaux existants en graphes ; écran pour éditer un `.matdef` à la main.

**Base.** Le travail commence après la fusion de `cutscene-movement-editing`. Il ne dépend pas d'`add-particle-module-stack`.

## Capabilities

### New Capabilities

- `material-definitions` : réglages de matériau déclarés par un fichier du projet.
- `material-graph` : le graphe, sa traduction, ses limites et son édition.

### Modified Capabilities

Aucune : `openspec/specs/` n'a pas de spec de matériaux.

## Impact

- **Runtime** (`CasaEngine`) : `Framework/Materials/`, `Framework/Rendering/Draw/`, `StaticMeshRendererComponent.cs`, `CasaEngineGame.cs` (rechargement), `Constants.cs`.
- **Services d'édition** : nouveau dossier `CasaEngine.EditorServices/MaterialGraphs/`, `Dependencies/AssetFileFormats.cs`, `Publishing/PublishExclusions.cs`, `Materials/MaterialDefinitionEditorRegistry.cs`.
- **Compilateur** : `CasaEngine.Shaders`, lecture du coût.
- **Éditeur** : nouveau document, `EditorProjectEffectService.cs`, `MaterialPreviewViewport.cs`, `MaterialAssetInspectorPanel.cs`, commandes à distance.
- **MGUI** (sous-module) : quatre ajouts au graphe, commités dans le sous-module.
- **Exemple** : nouveau projet `Projects/MaterialGraphSample`.

## Documentation Impact

- **Engine** : `materials-and-shaders.md`, `materials-workflow.md`, `materials-sources-of-truth.md`, `material-hot-reload-flow.md`, `project-effect-cache.md`, `publishing-a-game.md` ; nouveaux `material-definitions.md` et `material-graphs.md`.
- **Editor** : `materials-and-shaders-editor.md`, `editor-remote-control.md`, `content-browser.md` ; nouveau `material-graph-editor.md` ; `graph_node_architecture_recommendation.md` et ses notes, qui disent que CasaEngine n'a aucun éditeur de graphe.
- **Architecture** : `materials-and-shaders.md`.
- **Tutorials** : nouveau `material-graph.md` (le bouclier, puis trois variantes).
- **ADR** : [ADR-0658](../../../docs/decisions/0658-a-project-file-can-define-a-material-type.md) et [ADR-0659](../../../docs/decisions/0659-a-material-graph-fills-an-engine-template.md), `Accepted`.
- **Screenshots** : le graphe, l'erreur sur un nœud, trois variantes ; table de `docs/images/README.md`.
- **Examples** : `Projects/MaterialGraphSample` et son README.
- **Documentation validation** : ligne S12 de `docs/documentation-coverage.md`, index de chaque dossier, `python -I Tools/check_docs.py --strict`, relecture indépendante.
