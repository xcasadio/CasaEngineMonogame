# Design

## Context

Motivation : voir `proposal.md`. Exigences : voir les deux deltas de `specs/`.

Faits relevés dans le code. Chemins relatifs à `CasaEngine.Editor/`, sauf indication.

**Gizmo**

- Le gizmo accepte tout `ITransformableObject` (`Runtime/EditorViewportGizmoController.cs:274`) et ajoute à chaque image un petit écart à `Position` (`Runtime/DebugTools/TransformGizmoComponent.cs`, `GizmoTranslateEvent`).
- Une sélection explicite entre dans la liste des objets cliquables (`EditorViewportGizmoController.cs:808`). Une poignée passée ainsi serait donc cliquable par sa boîte, et la choisir viderait la sélection (`:533`).
- Le gizmo émet sa demande de suppression à chaque image tant que Suppr est tenue (`GizmoTool/Gizmo.cs:411`). Seuls les `EntityComponent` sont supprimés (`EditorViewportGizmoController.cs:750`) : avec une poignée sélectionnée, rien n'est supprimé.
- Un geste d'entité est une seule entrée, écrite au relâchement (`:638`). L'abandon ne restaure rien (`:665`).

**Vue**

- Le bouton gauche pressé dans la vue capture l'entrée (`Runtime/EditorViewportCameraController.cs`, `Update`, appel `activateView(true)`).
- La vue 3D choisit au relâchement d'un clic, la vue 2D à l'appui (`Runtime/EditorViewportGizmoInput.cs`, `ReadSelection`).
- `GameEditor.RefreshWorldSelectionViews` resélectionne l'entité puis le composant après chaque annulation ou commande distante (`GameEditor.cs:8076`). Chaque appel vide la sélection du gizmo.
- L'ajout d'une entité dans le monde resélectionne la racine et abandonne le geste en cours (`Controls/WorldViewportPanel.cs:2711`). Un générateur qui ajoute des entités pendant l'aperçu casserait donc le geste.
- Pendant Play, la vue ne met pas le gizmo à jour (`WorldViewportPanel.cs:889`). Au changement de monde, la sélection est vidée (`:2627`).

**Historique et sauvegarde**

- `EditorHistoryStack.Execute` exécute toujours la commande (`CasaEngine.EditorServices/History/EditorHistoryStack.cs:64`).
- `EditorHistoryService.Execute` refuse la commande pendant Play (`History/EditorHistoryService.cs:118`).
- `BeginGesture` et `EndGesture` regroupent des commandes, mais n'offrent pas d'abandon (`:159`, `:167`).
- `history.undo` distant agit sur la pile sans passer par `EditorHistoryService.Undo` (`Remote/EditorRemoteEditCommands.cs`, `StepHistory`).
- Il existe un précédent d'asset partagé modifié depuis le monde : `Controls/PendingGameModeEdits.cs` (ADR-0077). L'asset est modifié sur place, écrit par la sauvegarde du projet (`GameEditor.cs:3146`), et remis à l'original si l'on ouvre un autre monde sans sauver (`:5721`).
- La sauvegarde du projet est le seul chemin qui écrit le monde courant depuis l'éditeur (`SaveCurrentProjectCore`, `GameEditor.cs:3116`).

**Commandes distantes**

- Le registre est interne et rempli avant le démarrage du serveur (`Remote/EditorRemoteCommandRegistry.cs:59`). Les commandes tournent sur le fil du jeu, quatre au plus par image (`Remote/EditorRemoteDispatcher.cs`, `MaxCallsPerPump`).
- L'automatisation en processus n'accepte que des commandes immédiates (`Remote/EditorRemoteControl.cs`, `Invoke`).

**Non vérifié** : aucun comportement n'a été observé dans l'éditeur lancé. Tout vient de la lecture du code. Les noms de courbe cités ici viennent du « Contrat public » de `add-spline-asset`, encore non codé. En cas d'écart, c'est ce contrat qui fait foi.

## Goals / Non-Goals

**Goals**

- Un contrat assez petit pour qu'un plugin écrive un fournisseur sans connaître la vue, le gizmo ni l'historique.
- Un seul chemin de geste pour la souris et pour les commandes distantes.
- Annuler ou abandonner rend l'état de départ au bit près.
- Aucun travail par image quand rien n'est sélectionné ; aucune allocation par image avec une sélection stable.

**Non-Goals**

- Un système général de modes d'édition ou d'outils.
- Une transaction commune à plusieurs assets.
- Des commandes distantes pour les canaux et les plages : ils sont couverts par les tests de l'inspecteur.

## Decisions

### 1. Le contrat vit dans `CasaEngine.EditorServices/ViewportHandles/`

Espace de noms `CasaEngine.EditorServices.ViewportHandles`. Types publics :

```csharp
/// Identity of a handle inside one component. Kind is a constant of the provider ("point", "tangent_in").
public readonly record struct ViewportHandleId(string Kind, int Index);

public enum ViewportHandleStyle { Primary, Secondary }

public readonly record struct ViewportHandle(
    ViewportHandleId Id, Vector3 WorldPosition, ViewportHandleStyle Style, bool CanMove);

public enum ViewportHandleLineStyle { Normal, Highlight, Guide }

public readonly record struct ViewportHandleLine(Vector3 Start, Vector3 End, ViewportHandleLineStyle Style);

public sealed record ViewportHandleAction(string Id, string Label);

public enum ViewportHandleEditOutcome { Committed, Cancelled }

public interface IViewportHandleProvider
{
    /// Null when this component has nothing to edit now (no asset, for instance).
    IViewportHandleTarget? CreateTarget(EntityComponent component);
}

public interface IViewportHandleTarget : IDisposable
{
    EntityComponent Component { get; }

    /// Changes whenever the handles or the lines change, whoever made the change.
    long Version { get; }

    void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles);
    void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines);
    bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle);
    string Describe(ViewportHandleId id);

    /// Complete, immutable content of what this target edits.
    IViewportHandleState CaptureState();

    /// The shared asset this target edits, or null when the data belongs to the component.
    ViewportSharedAsset? SharedAsset { get; }

    void BeginEdit();
    /// totalWorldDelta is counted from BeginEdit, never from the previous call. False when refused.
    bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta);
    void EndEdit(ViewportHandleEditOutcome outcome);

    IReadOnlyList<ViewportHandleAction> Actions { get; }
    bool CanExecute(string actionId, ViewportHandleId? selected, out string reason);
    /// Runs between BeginEdit and EndEdit. newSelection is the handle to select afterwards.
    bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection);
}

public interface IViewportHandleState
{
    bool ContentEquals(IViewportHandleState other);
    void Restore();
}

/// Acquire returns a counted hold on the asset, released by Dispose.
public sealed record ViewportSharedAsset(Guid AssetId, string Name, object Asset, Func<IDisposable> Acquire);

public sealed class ViewportHandleProviderRegistry
{
    public static ViewportHandleProviderRegistry Current { get; }
    public event Action? Changed;
    /// Disposing the result unregisters. Throws when the type already has a provider.
    public IDisposable Register(Type componentType, IViewportHandleProvider provider);
    public bool TryGetProvider(Type componentType, out IViewportHandleProvider provider);
}
```

Règles du contrat :

| Sujet | Règle |
|---|---|
| Fil | Tout est appelé sur le fil du jeu. |
| Choix du fournisseur | Le type exact, sinon le type de base le plus proche. Deux fournisseurs pour le même type : exception à l'enregistrement. |
| Identité | Un identifiant désigne une place, pas un objet. Après une insertion, `index` 5 est le nouveau point 5. L'éditeur revérifie la sous-sélection avec `TryGetHandle`. |
| Listes | L'éditeur vide et garde les listes. Le fournisseur ajoute, sans rien conserver. |
| Édition ouverte | `BeginEdit` est toujours suivi d'un seul `EndEdit`. `MoveHandle` et `Execute` ne sont appelés qu'entre les deux. |
| `Restore` pendant une édition | Remet le contenu. L'édition reste ouverte jusqu'à `EndEdit`. |
| `Restore` hors édition | Vaut une modification complète et validée : annuler, rétablir, abandonner la session. |
| État | Référence l'asset ou le composant modifié, jamais la vue ni la cible. |
| Erreur | Une exception du fournisseur abandonne le geste, retire ses poignées jusqu'au prochain changement de sélection et écrit une seule ligne de journal. |

- *Alternative : placer le contrat dans `CasaEngine.Editor`.* Rejetée : un plugin devrait alors référencer un exécutable.
- *Alternative : des méthodes virtuelles sur `EntityComponent`.* Rejetée : le runtime dépendrait d'une notion d'éditeur (AGENTS.md §9.9).
- *Alternative : des entités enfants comme points.* Rejetée : la courbe est un asset, pas une suite d'entités.

### 2. La sous-sélection est un état à part

`ViewportHandleSelection` (éditeur, instance `Current` comme `EditorSelection`) garde le composant et l'identifiant de la poignée. `EditorSelection` n'est pas modifié.

- Sélectionner une poignée sélectionne aussi son composant : l'entité reste la même et l'inspecteur montre la courbe.
- La sous-sélection tombe seulement si l'entité sélectionnée change, si un autre composant est sélectionné, si le composant quitte le monde, si la poignée n'existe plus ou si le fournisseur est retiré.
- Une resynchronisation sur la même entité la garde. C'est nécessaire à cause de `RefreshWorldSelectionViews` et de l'ajout d'entités (voir Context).

*Alternative : passer la poignée par `SetSelectedTransformable`.* Rejetée : elle entrerait dans la liste cliquable, et la choisir désélectionnerait l'entité.

### 3. Le gizmo existant déplace la poignée

Un objet interne `ViewportHandleTransformable : ITransformableObject` représente la poignée sélectionnée. Le contrôleur le donne au gizmo sans le mettre dans la liste cliquable. On garde ainsi les axes, les plans, l'espace local ou monde, le pas magnétique, la précision et la contrainte de la vue 2D.

- Une poignée ne fait que se déplacer. Tant qu'une poignée est sélectionnée, le gizmo est en mode déplacement. Le mode choisi par l'utilisateur revient ensuite ; les touches E, R et 4 sont ignorées entre-temps.
- L'orientation de l'objet est celle du composant, pour l'espace local.
- L'objet garde la position monde du geste. L'écart total est `position courante − position de départ`. Le fournisseur part toujours du point de départ : pas d'erreur qui s'accumule, et un axe non touché garde ses bits quand le composant n'est ni tourné ni mis à l'échelle.

### 4. Choix à l'écran, dans cet ordre

1. un axe du gizmo sous le pointeur ;
2. une poignée ;
3. une icône de caméra ou de lumière ;
4. la boîte d'une entité.

Une poignée est touchée à moins de 10 pixels de son centre projeté, si ce centre est dans la vue et devant la caméra. La plus proche du pointeur gagne ; à égalité, la plus proche de la caméra. Mêmes règles de visibilité que `EditorOverlayIconPicker`. Le moment du choix ne change pas : relâchement en 3D, appui en 2D. Avec Ctrl, Maj ou Alt, le clic garde son sens actuel et ignore les poignées.

### 5. Un geste est une session, avec une seule entrée d'annulation

`ViewportHandleEditSession` est le seul chemin d'édition, pour la souris, les actions, l'inspecteur et les commandes distantes.

| Moment | Ce qui se passe |
|---|---|
| Appui sur un axe | La session s'arme et prend l'état de départ. |
| Premier déplacement non nul | L'asset partagé est inscrit comme « à sauver » avec l'état de départ. `BeginEdit`. |
| Chaque image avec mouvement | Un seul `MoveHandle` avec l'écart total. |
| Relâchement | `EndEdit(Committed)`, prise de l'état final, une entrée si le contenu diffère. Tout dans le même appel. |
| Abandon | `Restore` de l'état de départ, puis `EndEdit(Cancelled)`. Aucune entrée. |

**Ordre exact au relâchement**, dans un seul appel synchrone sur le fil du jeu :

1. `EndEdit(Committed)` ferme la `SplineEditSession`. E1 signale `Committed` pendant cet appel. **L'entrée d'annulation n'existe pas encore.**
2. L'éditeur prend l'état final et le compare à l'état de départ.
3. S'il diffère, l'entrée est ajoutée à l'historique et le monde est marqué modifié.
4. L'appel se termine. Aucun tick du monde n'a pu s'exécuter entre 1 et 3.

Un consommateur ne doit donc rien construire dans `Changed`. Au premier tick qui suit, `IsEditing` est faux, `Revision` a changé et l'entrée est enregistrée : il peut régénérer ses entités. Annuler et rétablir suivent la même règle : `Restore` signale `Committed`, la pile est mise à jour dans le même appel, et le tick suivant régénère. L'entrée ne contient que l'état de la courbe, aucune entité : remplacer les entités générées ne la casse pas.

- La commande d'historique contient les deux états et la poignée sélectionnée avant et après. Sa première exécution ne fait rien, car l'état est déjà posé : sinon les consommateurs recevraient deux fins d'édition, donc deux reconstructions complètes.
- Annuler et rétablir appellent `Restore`, puis remettent la sous-sélection si l'entité est toujours sélectionnée.
- Un appui sans mouvement n'appelle pas `BeginEdit` et ne notifie personne.
- Une modification ponctuelle (action, champ de l'inspecteur) suit la même suite en un appel.
- L'entrée va dans l'historique du monde : le geste a lieu dans la vue du monde, et Ctrl+Z y agit.

*Alternative : une transaction d'historique ouverte pendant le geste.* Rejetée : elle garderait une commande par image et rejouerait tout le geste.
*Alternative : une pile par asset, comme Godot (`audit-engines.md`, G18).* Rejetée : Ctrl+Z dans la vue n'annulerait pas ce que l'on vient d'y tirer.

### 6. Seul le relâchement valide ; tout le reste abandonne

Abandonnent le geste : Échap, la perte de l'entrée par la vue, une fenêtre modale, le changement ou la fermeture du monde, le retrait de l'entité, le retrait du fournisseur, la sauvegarde, le démarrage de Play, une annulation, une autre commande d'historique.

- Après un abandon, le gizmo ne lit plus la souris jusqu'au relâchement du bouton gauche. Sinon le point repartirait.
- Échap agit par étapes : abandonner le geste, puis désélectionner la poignée, puis vider la sélection comme aujourd'hui.
- `EditorHistoryService` reçoit la notion d'édition interactive : `BeginInteractiveEdit`, `EndInteractiveEdit`, `CancelInteractiveEdit`. `Execute`, `Undo`, `Redo`, `Clear` et la mise en suspension abandonnent d'abord l'édition ouverte. `Undo` et `Redo` ne font alors rien d'autre. `StepHistory` applique la même règle.
- `SaveCurrentProjectCore` et `StartPlayMode` abandonnent aussi. Ordre de `StartPlayMode` : abandonner le geste, recharger les scripts, copier le monde, démarrer la session. `SessionStarted` arrive trop tard (`PlayMode/EditorPlaySessionController.cs`, `StartSession`).

Cette règle unique évite d'enregistrer une position que l'utilisateur n'a pas choisie.

### 7. Affichage

- `EditorHandleOverlayRenderer` dessine les lignes et des marqueurs de taille fixe à l'écran, sans test de profondeur, avec `GraphicsStateGuard`, comme `EditorJointWireOverlayRenderer`. Il est appelé dans `RenderEditorVectorOverlay`.
- Avec une entité sélectionnée et aucun composant : les poignées de tous ses composants. Avec un composant sélectionné : les siennes seulement.
- Les listes ne sont refaites que si la version de la cible, la matrice monde, la sélection ou l'enregistrement d'un fournisseur change. Seuls les marqueurs sont projetés à chaque image, dans un tableau gardé.
- Une règle pure, `ViewportHandleRules.AreHandlesAvailable`, rend faux pendant Play, dans un aperçu (`HasWorldOverride`), pendant le pilotage d'une caméra et dans une vue qui n'a pas demandé les poignées. Seule la vue principale les demande. Le choix et l'affichage lisent la même règle.
- Au retour de Play, la sélection est déjà vidée par le code existant : les poignées reviennent quand on resélectionne l'entité.

### 8. L'asset partagé est écrit avec le projet

`PendingSharedAssetEdits` suit le modèle de `PendingGameModeEdits` : une entrée par asset, avec une prise comptée sur l'instance et l'état d'origine.

| Événement | Asset partagé | Monde |
|---|---|---|
| Geste validé | modifié en mémoire, inscrit | marqué modifié |
| Sauvegarde du projet | écrit si son contenu diffère de l'original, puis désinscrit | écrit ensuite |
| Écriture de l'asset en échec | reste inscrit | reste marqué modifié |
| Annuler après une sauvegarde | réinscrit avec le contenu sauvé comme original, puis restauré | de nouveau modifié |
| Annuler jusqu'à l'état sauvé | contenu identique : rien à écrire | non modifié |
| Ouvrir un autre monde sans sauver | contenu d'origine remis sur l'instance | fermé |
| Rechargement des scripts ou des plugins | refusé par E2 (tâche 4.4) si le contenu diffère de l'original ; sinon permis | recréé, historique vidé (existant) |

- Il n'y a pas de sauvegarde de la courbe seule. Ctrl+S et `project.save` écrivent les deux. C'est le comportement de l'ADR-0077, et il évite un monde affiché comme sauvé avec une courbe qui ne l'est pas.
- Le monde est marqué modifié même si seul l'asset change. Son fichier est alors réécrit sans différence de contenu utile. C'est déjà le cas pour les modes de jeu.
- L'inspecteur indique combien de composants du monde utilisent la courbe : la modifier les change tous, dans ce monde et dans les autres.
- Une donnée propre au composant (`SharedAsset` nul) suit le chemin normal du monde.
- `GetModifiedAssets()` rend une liste en lecture seule de `ModifiedSharedAsset(Guid AssetId, string Name)`, dans l'ordre d'inscription. Elle contient les assets dont le dernier état validé diffère de l'original. Cet état est noté à chaque geste validé, annulation et rétablissement. Un asset sauvé ou revenu à l'original n'y est pas ; un geste ouvert ne compte pas encore.
- Un état venu d'un fournisseur de plugin empêcherait de décharger son assembly. E2 lit cette liste, refuse le rechargement et nomme les assets. E3 ne pose pas ce refus. Quand le rechargement est permis, les inscriptions sans différence sont retirées, avec leur prise et leurs états.

*Alternative : généraliser `PendingGameModeEdits`.* Rejetée ici : ce serait modifier un système qui fonctionne.

### 9. Outil de courbe

`SplineHandleProvider`, enregistré par `BuiltInViewportHandleProviders` dans `CasaEngine.Editor`.

- **Points** : poignées `point`. La position locale est convertie avec `SplineComponent.WorldMatrixWithScale`, l'écart avec son inverse. Une matrice non inversible (échelle nulle) rend les poignées non déplaçables.
- **Ligne** : 16 segments par tronçon, moins si le total dépasse 8 192 lignes. Une plage nommée est tracée en `Highlight`.
- **Tangentes** : poignées `tangent_in` et `tangent_out`, seulement pour le point sélectionné et seulement en mode `Bezier`. E1 laisse à l'outil le lien entre les deux côtés. Si les deux tangentes sont opposées au début du geste (à 0,1 degré près), tirer l'une tourne l'autre, qui garde sa longueur. Sinon, elles sont indépendantes. Un champ de l'inspecteur ne change qu'un côté : c'est ainsi qu'on brise le lien. L'action `align_tangents` le rétablit.
- **Passage en Bézier** : en venant de Catmull-Rom, si toutes les tangentes sont nulles, l'outil appelle `ComputeSmoothTangents` dans la même entrée. En venant du mode linéaire, il laisse les tangentes nulles : les tronçons restent droits. La forme ne saute pas.
- **Marqueurs** : poignées `marker`, de style secondaire. E1 y range les repères à position libre, par exemple les largeurs et les tunnels des pistes d'origine. Sans elles, ces pistes ne seraient pas entièrement modifiables. Leur ordre a un sens : `insert_after` place le nouveau marqueur juste après le marqueur choisi, avec `AddMarker` puis des `SetMarker`.
- **Édition** : `BeginEdit` ouvre une `SplineEditSession`, `EndEdit` appelle `Commit` ou `Cancel`. Un état est un `Clone()`, comparé par `ContentEquals` et remis par `CopyFrom`. `Version` vient de `SplineComponent.Revision`.
- **`RuntimeSpline`** : elle passe avant l'asset et n'est pas enregistrée. Si elle est posée, la courbe est affichée, mais rien n'est modifiable.
- **Actions** : `insert_after`, `delete`, `toggle_closed`, `align_tangents`. Les deux premières visent le point ou le marqueur choisi. Boutons dans l'inspecteur, touches Inser et Suppr dans la vue. Les touches demandent le clavier dans la vue et n'agissent qu'une fois par appui.
- **Insertion d'un point** : `SplitSegment(segment, 0.5f)`, donc sur la courbe. Après le dernier point d'une courbe ouverte : `AddPoint`, dans le prolongement du dernier tronçon. En Catmull-Rom, la forme bouge un peu autour du nouveau point. C'est propre à ce type de courbe.
- **Nombre minimal de points** : E1 n'en impose pas. L'outil refuse de descendre sous deux points (trois si la courbe est fermée) et de fermer une courbe de moins de trois points. Il affiche la raison. Le décalage des canaux et des plages est celui de E1.

### 10. Inspecteur de courbe

`SplineComponentEditor` a quatre sections : la courbe et le point sélectionné, les canaux, les plages, les marqueurs. Chaque champ validé passe par la session en une modification ponctuelle, donc une entrée.

- Les groupes de canaux, de plages et de marqueurs sont repliés au départ : un canal a une valeur par point, et une piste en a des dizaines.
- On ajoute ou supprime un canal entier. Ses valeurs suivent les points.
- Une erreur de E1 (`ArgumentException`) laisse la courbe inchangée et s'affiche sur le champ.
- `ComponentEditorBase` reçoit une propriété virtuelle `NeedsRebuild`, fausse par défaut, lue par `EntityDetailsPanel.Update`. Elle reconstruit les lignes quand le nombre de points ou la sous-sélection change. Pas d'abonnement à l'asset, car un éditeur de composant n'a pas de fin de vie explicite.
- Hors du contexte d'historique du monde (éditeur d'entité), la courbe est en lecture seule avec un message. La sauvegarde de ce document n'écrit pas les assets inscrits.

### 11. Commandes distantes

Six commandes immédiates dans `EditorRemoteHandleCommands`. Elles passent par la même session que la souris.

| Commande | Arguments | Réponse |
|---|---|---|
| `viewport.handles` | `entity_id`, `component_id` | poignées (`kind`, `index`, `label`, `world_position`, `screen_position` ou null, `can_move`), actions avec `enabled` et `reason`, poignée sélectionnée |
| `viewport.handle_select` | `entity_id`, `component_id`, [`kind`, `index`] | la sélection |
| `viewport.handle_drag_begin` | `entity_id`, `component_id`, `kind`, `index` | position de départ |
| `viewport.handle_drag_move` | `position` ou `delta` (total depuis le début) | position atteinte |
| `viewport.handle_drag_end` | `commit` | `changed`, `description` |
| `viewport.handle_action` | `entity_id`, `component_id`, `action`, [`kind`, `index`] | `changed`, nouvelle sélection |

- Trois commandes pour un geste, et non une seule : l'agent peut capturer la vue au milieu et vérifier l'aperçu léger.
- `viewport.handles` est en lecture seule. Les cinq autres sont refusées pendant Play avec `play_mode_active`.
- Un geste distant est abandonné après 30 secondes sans commande de geste, et dès que l'utilisateur presse le bouton gauche dans la vue.
- Ces commandes ne testent ni le rayon de la souris ni le gizmo. Un test graphique avec une souris simulée couvre cette partie (tâche E.4).

### 12. Travail en parallèle

Les morceaux sans E1 sont testés avec un fournisseur factice de `CasaEngine.Tests`. Rien de factice n'entre dans l'éditeur. Les classes de courbe sont découpées en fichiers partiels pour que deux tâches ne touchent jamais le même fichier.

## Besoins adressés aux autres changements

**E1 `add-spline-asset`**

Son « Contrat public » couvre les besoins de cet outil. Deux points à garder :

1. `CopyFrom` doit être permis dans une session ouverte : l'abandon remet l'état de départ avant `Cancel`.
2. Une session annulée doit toujours donner `Cancelled`, même si le contenu est déjà revenu au départ, pour que l'aperçu soit effacé.

**E2 `add-project-plugins`**

E2 utilise le contrat et le registre de la décision 1, à travers une façade par plugin (sa tâche 2.5, qui attend A.1). Sa tâche 4.4 lit `PendingSharedAssetEdits.GetModifiedAssets()` (D.1) pour refuser un rechargement et nommer les assets.

**G2 `convert-tracks-to-splines`**

1. Lire `Revision` et `IsEditing` dans le tick de l'entité, jamais dans `Changed`. Reconstruire si `Revision` a changé, ou si la dernière construction était un aperçu et que l'édition est fermée : sans ce second cas, un aperçu pourrait rester (décision 7 de `add-spline-asset`). Édition ouverte : aperçu léger. Édition fermée : reconstruction complète (décision 5, « Ordre exact »).
2. Créer et retirer les entités générées sans passer par `EditorHistoryService` : une commande ajouterait une entrée et viderait la liste « rétablir ».
3. Ne pas remplacer le composant de courbe ni son entité : cela abandonnerait un geste et ferait tomber la sous-sélection.

## Risks / Trade-offs

- [E1 change de forme] → Seuls les lots G, H et I en dépendent. Le contrat ne cite aucun type de E1.
- [Fichiers de l'éditeur communs avec E2 et E4] → Ordre fixé. `GameEditor.cs` : E2 4.1 à 4.4, puis E.2 et E.3, puis E4 5.1 à 5.5. `WorldViewportPanel.cs` : le lot E, puis E4 5.1 à 5.5. `GameEditor.Remote.cs` : F.2, puis E4 5.6. `ComponentEditorRegistry.cs` et `docs/decisions/README.md` : une petite modification ici, jamais en même temps qu'une autre.
- [Un aperçu lent pendant le geste] → Un seul changement par image. La durée de l'aperçu appartient à G2.
- [Une grande courbe copiée à chaque geste] → Deux copies par geste, aucune par image. L'historique garde 100 entrées au plus par pile.
- [Le point sort de la vue pendant le geste] → La capture existe déjà dans le code ; à confirmer dans l'éditeur (scénario I.4, étape 5).
- [Modifier une courbe utilisée ailleurs] → Le nombre d'utilisations est affiché. Rendre une copie unique est une suite possible, hors périmètre.

## Migration Plan

Aucune migration : aucun format ne change. Retirer le changement revient à annuler ses commits. Les courbes sauvées restent lisibles par E1.

## Points ouverts

Aucun. Les choix se déduisent des décisions de l'auteur et de l'ADR-0077.
