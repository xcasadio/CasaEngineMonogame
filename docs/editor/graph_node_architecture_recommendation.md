# Recommandation d'architecture pour l'integration de graphes a noeuds dans CasaEngine

> **Status:** Partial
> **Verified against:** `a3cc4a29`
> **Summary:** The generic node-graph control and document model exist in MGUI; CasaEngine has no graph editor, graph asset or graph compiler yet. This document states the existing MGUI contract and the layering rules; the plan is in the design notes.
> **Code:** `MGUI/MGUI.Core/UI/MGGraphControls.cs`, `MGUI/MGUI.Core/UI/Graph/`, `CasaEngine/Framework/Animations/IAnimationGraphNode.cs`

La suite recommandee (integration editor, domaine dialogue, versions) est dans [graph_node_architecture_recommendation-design-notes.md](graph_node_architecture_recommendation-design-notes.md).

## Constat verifie dans le depot

Le depot contient une V1 fonctionnelle du controle de graphe generique dans MGUI (sous-module `MGUI/`).

Elements verifies:

- un controle `MGGraphView` dans `MGUI/MGUI.Core/UI/MGGraphControls.cs`;
- un modele et des services dans `MGUI/MGUI.Core/UI/Graph/` (sous-dossiers `Commands`, `Interaction`, `Model`, `Presentation`, `Rendering`, `Serialization`, `Validation`);
- un guide V1 dans `MGUI/docs/graph-view-v1-guide.md`;
- un plan de taches dans `MGUI/docs/Tasks/graph-tasks.md`;
- un sample `GraphViewDialogue` dans `MGUI/MGUI.Samples/Features/GraphViewDialogue.xaml` et `GraphViewDialogue.xaml.cs`;
- une couverture de tests dediee dans `MGUI/MGUI.Tests/Graph/`.

Le depot ne contient pas, cote CasaEngine, de couche equivalente pour:

- des editeurs de graphes metiers;
- des assets de graphes metiers;
- des compilers de graphes generiques;
- un pipeline runtime generique de graphes pour dialogue, material, shader ou visual scripting.

Exception: CasaEngine possede une base runtime de graphe d'animation avec `IAnimationGraphNode` et `AnimationController.PlayGraph` dans `CasaEngine/Framework/Animations/`.

## Role des couches

MGUI fournit le controle generique de graphe et son infrastructure d'edition: controles visuels, document de graphe et ses modeles, commandes undo / redo, validation structurelle, serialisation JSON versionnee, navigation viewport, selection, connexions, commentaires.

```text
MGUI sait afficher, editer, valider structurellement et serialiser un graphe generique.
```

Le sens metier d'un graphe (noeuds, validation, format de donnees) releve de CasaEngine.Editor et du runtime, pas de MGUI:

```text
CasaEngine.Editor decide quels noeuds existent, ce qu'ils signifient et comment ils sont authorises dans un domaine donne.
Le runtime execute des donnees metier, pas des controles MGUI.
```

## Contrat reel du socle MGUI actuel

### Controles publics

- `MGGraphView`
- `MGGraphNode`
- `MGGraphPort`
- `MGGraphCommentBox`

### Modele et services

- `GraphDocument`
- `GraphNodeModel`
- `GraphPortModel`
- `GraphEdgeModel`
- `GraphCommentModel`
- `GraphViewportTransform`
- `GraphCommandStack`
- `GraphSerializer`
- `GraphDocumentValidator`
- `GraphTypeCompatibilityService`

### Forme du modele

- `GraphNodeModel` porte un `NodeType` (pas de `TypeId`);
- les ports d'un noeud sont une seule collection `Ports` (pas de listes `Inputs` et `Outputs`);
- `Properties` et `EditorMetadata` sont des `Dictionary<string, string>` (pas de `Dictionary<string, object>`);
- le serialiseur s'appelle `GraphSerializer` (pas de `GraphDocumentSerializer`).

## Contraintes de dependances

```text
CasaEngine.Editor -> MGUI
CasaEngine.Editor -> CasaEngine runtime
```

A eviter: `MGUI -> CasaEngine`, `MGUI -> CasaEngine.Editor`, `MGUI -> systems runtime CasaEngine`. Le sens metier d'un noeud ne doit pas vivre dans MGUI (noeuds de materiau CasaEngine, references d'assets CasaEngine, execution runtime de dialogue, compilation shader ou material, logique de gameplay).

> **Unverified:** that MGUI never depends on CasaEngine. `MGUI/MGUI.Core/MGUI.Core.csproj` has no project reference to CasaEngine, but the dependency graph of the whole submodule was not audited.

## Validation prise en charge par MGUI

La validation structurelle est faite par `GraphDocumentValidator` et `GraphTypeCompatibilityService`:

- compatibilite de direction (sortie vers entree);
- compatibilite de type;
- cardinalite du port cible (`Single`);
- prevention des cycles quand `GraphDocument.DisallowCycles` est actif;
- ports requis non connectes (`RequiredPortUnconnected`).

```text
MGUI valide la structure.
CasaEngine valide le sens metier.
```

## Serialization

MGUI possede une serialisation JSON versionnee avec migration (`GraphSerializer`, `GraphMigrationService`). C'est le format du document d'edition generique, pas le format des assets runtime CasaEngine.

## Rendu et performance

- les edges sont rendus centralement par la vue de graphe: une connexion n'est pas un controle UI individuel;
- la geometrie d'edge et le culling existent dans MGUI (`MGUI/MGUI.Core/UI/Graph/Rendering/`: `GraphEdgeGeometryCache`, `GraphBezierGeometry`, `GraphCullingService`, `GraphPortAnchorResolver`).
