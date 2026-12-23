# Recommandation d'architecture pour les graphes a noeuds: notes de conception

> **Status:** Design only
> **Verified against:** `76fcbb6ca`
> **Verification:** code
> **Summary:** Recommended, not yet built, integration of node graphs in CasaEngine: editor document, domain node library, runtime representation, dialogue graph as first slice, versions plan.
> **Code:** none yet in CasaEngine (`CasaEngine.Editor`); the MGUI baseline is in `MGUI/MGUI.Core/UI/Graph/`

Etat reel et contrat MGUI: [graph_node_architecture_recommendation.md](graph_node_architecture_recommendation.md). Verification: aucun type de graphe metier, document de graphe d'editeur ni runtime de dialogue n'existe dans `CasaEngine`, `CasaEngine.Editor` ni `CasaEngine.EditorServices` (seuls `MGGraphView` et le modele `GraphDocument` de MGUI existent).

## Role de CasaEngine.Editor (cible)

CasaEngine.Editor doit donner un sens metier au graphe dans les outils:

- l'ouverture d'un asset dans un editeur de graphe;
- la bibliotheque de noeuds du domaine choisi;
- la validation metier;
- les interactions avec l'Asset Browser, les proprietes et les documents de l'editeur;
- la sauvegarde du format de donnees metier.

Le runtime CasaEngine ne doit pas executer l'UI MGUI. Il doit consommer soit des donnees compilees produites depuis le graphe d'edition, soit une representation runtime specifique au domaine.

## Validation metier a ajouter

La validation metier reste a faire pour chaque domaine:

- presence d'un noeud d'entree obligatoire;
- presence d'une sortie metier valide;
- references d'assets resolvables;
- contraintes semantiques propres au domaine;
- interdiction de certains noeuds editor-only dans les donnees runtime.

## Serialization recommandee

- utiliser `GraphSerializer` pour la persistance du document de travail en editeur;
- definir ensuite, cote CasaEngine, soit un asset qui encapsule ce document, soit une etape de transformation vers un format metier propre;
- ne pas faire dependre le runtime de controles UI MGUI.

Toute extension CasaEngine doit conserver le rendu central des edges et ne pas reintroduire un element par edge.

## Ce qui ne doit pas etre relance comme chantier V1

Creation de `MGGraphView`, du modele de document de base, de l'undo / redo de base, de la serialisation JSON de base, du sample Dialogue Graph de reference et des tests de base du graphe MGUI: ces briques existent dans MGUI.

## Ce qui reste a implementer dans CasaEngine

### Besoins editor

- un type de document CasaEngine pour ouvrir un graphe dans l'editeur;
- une facon de lier un asset ou un document a `MGGraphView`;
- une bibliotheque de noeuds metiers pour un premier domaine;
- une validation metier exploitable dans l'UI editor;
- une integration minimale avec les proprietes et la sauvegarde.

### Besoins runtime

- une representation runtime propre au domaine choisi;
- une transformation depuis le document edite vers cette representation;
- une execution ou evaluation runtime si le domaine le demande.

## Domaine recommande pour la premiere integration

Le premier slice recommande est un graphe de dialogue simple. Pourquoi:

- le depot contient un sample `GraphViewDialogue` dans MGUI;
- le dialogue demande moins de dependances bas niveau que material ou shader graph;
- le domaine permet de valider le cycle complet edition -> validation -> sauvegarde -> transformation runtime;
- il permet de prouver l'integration editor sans toucher au pipeline de rendu.

Ce choix doit rester borne. Le premier objectif n'est pas: un material graph complet, un shader graph, un visual scripting generaliste, un behavior tree complet, une integration animation complete.

## Cas particulier de l'animation

L'animation n'est pas un domaine vierge: CasaEngine possede une representation runtime de graphe d'animation dans `CasaEngine/Framework/Animations/` (`IAnimationGraphNode`, `AnimationController.PlayGraph`). Un editeur de graphe d'animation ajoute plus tard devra:

- soit produire des objets ou des donnees compatibles avec `IAnimationGraphNode` et le runtime existant;
- soit introduire une nouvelle representation en expliquant explicitement comment elle remplace ou migre l'existant.

Il ne faut pas concevoir un editeur d'animation deconnecte de cette base runtime.

## Plan recommande par versions

### Version 1

Prendre le socle MGUI actuel comme baseline officielle: ne rien reimplementer dans MGUI sur le perimetre deja livre; s'appuyer sur `MGUI/docs/graph-view-v1-guide.md` et `MGUI/docs/Tasks/graph-tasks.md`; verifier que l'integration future CasaEngine consomme les types reels exposes.

### Version 2

Premiere integration CasaEngine.Editor sur un graphe de dialogue simple: ouvrir un document ou asset de dialogue, l'afficher et le manipuler via `MGGraphView`, fournir une palette minimale de noeuds metiers, afficher les erreurs de validation metier. Livrable: un premier editeur de graphe metier utilisable; aucun compiler generique multi-domaines; aucun systeme plugin global de noeuds.

### Version 3

Transformation runtime du meme domaine: convertir le document edite en donnees runtime de dialogue, les charger et les executer dans le runtime du domaine, prouver le round-trip minimal editeur / runtime. Livrable: une chaine verticale complete sur un seul domaine.

### Version 4

Etendre le pattern a un deuxieme domaine seulement apres validation du premier. Ordre recommande:

1. dialogue;
2. animation si l'integration reutilise proprement le runtime existant;
3. behavior tree ou autre domaine logique;
4. material / shader graph seulement si le pipeline de compilation et preview est clairement borne.

## Architecture recommandee

- Cote MGUI: conserver le socle existant sans lui ajouter de semantique CasaEngine.
- Cote CasaEngine.Editor: une couche d'adaptation entre les assets ou documents editor, le `GraphDocument` MGUI, la bibliotheque de noeuds du domaine, la validation metier et l'etat de presentation de l'editeur.
- Cote runtime CasaEngine: executer une representation metier propre, eventuellement compilee depuis le document d'edition.
- A moyen terme: si un besoin reel apparait de reutiliser le modele de graphe hors de MGUI sans la couche UI, une extraction du modele vers un assembly neutre pourra etre etudiee. Ce n'est pas un prerequis.

## Recommandation finale

```text
1. accepter le socle V1 MGUI deja present comme base officielle ;
2. integrer un premier domaine metier dans CasaEngine.Editor ;
3. produire une representation runtime du meme domaine ;
4. n'etendre a d'autres graphes qu'apres validation d'un premier slice vertical complet.
```
