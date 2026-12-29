# Design

Voir `proposal.md` et `specs/`. Abréviations : **A** = `CasaEngine/Framework/Application`, **T** = `CasaEngine/Framework/DebugTools`.

## Context

- Repris du lot 1 : registre, menu `F10`, panneau de l'éditeur, partage du clavier et de la souris (`DebugInputCapture`), caméra libre, horloge de simulation.
- Le panneau relit ses valeurs à chaque image : une lecture qui alloue doit être espacée.
- Un script de jeu est compilé hors du dépôt : il n'a pas le symbole `CASAENGINE_DEBUG_TOOLS`.
- `integration/audit-majors` change `AI/Navigation`, `World.cs` et `Entity.cs` ; `fix/dynamic-body-drawn-pose` change `World.cs` et `CutsceneDirector.cs`.

## Goals / Non-Goals

**Goals :** montrer ce que le moteur sait déjà ; une petite API pour les scripts ; rien ne tourne quand rien n'est affiché.

**Non-Goals :** copier l'inspecteur de l'éditeur ; donner un état à des systèmes qui n'en publient pas.

## Decisions

### D1. Dessins du moteur

| Identifiant | Type | Source |
|---|---|---|
| `physics.debug_draw` | interrupteur, existant | `DisplayPhysics` |
| `physics.debug_mode` | choix | volumes, volumes et contacts (valeur actuelle), boîtes |
| `draw.spatial_index` | interrupteur | `World.DisplaySpacePartitioning` |
| `draw.camera_occluders` | interrupteur | `World.DisplayCameraOccluders` |
| `draw.skeletons` | interrupteur | `SkeletonDebugVisualizer`, pour les modèles visibles |
| `draw.navigation` | interrupteur | `NavigationDebugDraw3D`, pour les agents du monde |
| `draw.lost_lines` | lecture | lignes perdues à la dernière image |

Les deux réglages du monde sont reposés à chaque nouveau monde par l'outil, qui rend la valeur d'origine quand il s'éteint.

### D2. Lignes

`Line3dRendererComponent` dessine par lots de 5 000 lignes dans son tampon actuel, jusqu'à 50 000 par vue. Au-delà, il compte. Il gagne une seconde liste, dessinée sans test de profondeur. L'état du `GraphicsDevice` est rendu.

### D3. `DebugDraw`

```csharp
namespace CasaEngine.Framework.DebugTools;

public sealed class DebugDraw
{
    public bool IsActive { get; }   // false: build no text, the calls do nothing
    public void Line(Vector3 start, Vector3 end, Color color, in DebugDrawOptions options = default);
    public void Box(in BoundingBox box, Color color, in DebugDrawOptions options = default);
    public void Sphere(Vector3 center, float radius, Color color, in DebugDrawOptions options = default);
    public void Axes(in Matrix pose, float size, in DebugDrawOptions options = default);
    public void Text(Vector3 position, string text, Color color, in DebugDrawOptions options = default);
}

public readonly record struct DebugDrawOptions(float Seconds = 0f, string Category = null, bool ThroughWalls = false);
```

- `CasaEngineGame.DebugDraw` la porte. Le type existe dans tous les builds : un script compilé une fois marche dans un jeu publié. Le magasin des dessins est dans `T/Internal/DebugDrawStore.cs`, retiré à la publication.
- Le magasin garde 4 096 dessins, réservés à l'allumage. Il les donne à chaque vue avant ses lignes, donc à toutes les vues. Le surplus est compté dans `draw.lost_shapes`.
- L'âge avance avec le temps simulé du jeu. Un dessin sans durée vit jusqu'à la prochaine image simulée : il reste donc visible en pause.
- Une catégorie nouvelle ajoute l'interrupteur `draw.script.<catégorie>`, portée par la session. Son nom suit les règles d'un identifiant ; sinon elle va dans `draw.script.other`, avec un avertissement.
- Le texte est projeté et dessiné après la scène, avec la police du menu, sans test de profondeur.

*Écarté* : `[Conditional]` comme pour les étapes de mesure. Les appels d'un script compilé hors du dépôt disparaîtraient toujours.

### D4. Inspecteur d'entités

- `T/Internal/EntityInspectorPanel.cs` : arbre, recherche, `MGInspector` des composants. Le menu `F10` et le panneau de l'éditeur gagnent un onglet « Entities » à côté de « Tools ».
- L'arbre est refait au plus deux fois par seconde, panneau visible seulement. Il garde des identifiants, pas des entités.
- `EditorPropertyRules` passe dans `T/Internal/InspectableProperties.cs`, sans changer de règle : elle ne cite que des types du moteur. L'éditeur la lit par `CasaEngine.EditorServices`. Une seule règle pour l'éditeur, le jeu et l'accès distant.
- Clic : `ViewManager.ViewToWorldRay`, puis les boîtes des entités, la plus proche gagne. Avec la caméra libre, le rayon part du point de vue affiché, pas de `RenderView.Camera`. Le clic est pris par `DebugInputCapture.Mouse`.
- Lecture à distance : la description d'une entité quitte `EditorRemoteWorldModel` pour `CasaEngine.Remote` (lot 2), et le jeu seul enregistre `world.entities` et `entity.get`.

### D5. Changer une valeur (approuvé par l'auteur le 2026-12-25)

L'écriture passe par la même règle de propriétés, sur le monde en marche. Dans l'éditeur, elle n'est possible que pendant le Play, et ne passe pas par l'historique : le monde du Play est jeté à Stop. À distance, une commande à part, `entity.set_live`, marquée comme une modification ; les commandes d'édition de l'éditeur restent refusées pendant le Play.

### D6. État, scripts et interface

| Identifiant | Type | Source |
|---|---|---|
| `inspect.overlay` | interrupteur | texte au-dessus de l'entité choisie : `CharacterControllerComponent.DebugSnapshot`, animation en cours |
| `inspect.coroutines` | lecture | `CoroutineManager.GetActiveCoroutines` |
| `inspect.cutscene` | lecture | `CutsceneDirector.GetDebugSnapshot` |
| `ui.inspect` | interrupteur | encadre l'élément sous la souris |
| `ui.element` | lecture | `UIToolingService.CaptureElementDebugView`, en texte |
| `ui.focus` | lecture | élément qui a le focus |

- Ces lectures sont refaites au plus quatre fois par seconde, et seulement si on les lit. Un agent qui les demande en pause a donc une valeur à jour.
- `ui.inspect` cherche dans les bureaux du jeu, vues et fenêtre. Le menu a son propre bureau (`T/Internal/UIRootMenuHost.cs`), jamais parcouru.
- Un autre état propre à un jeu passe par `DebugDraw.Text` : pas d'interface nouvelle à implémenter.

## ADR

- **0510** : `DebugDraw`, API publique sans effet quand les outils manquent.
- **0511** : une seule règle des propriétés inspectables ; valeur changée en jeu jamais enregistrée.

Numéros à revérifier au commit.

## Ordre avec les autres lots et branches

La table commune des fichiers partagés est dans le `design.md` d'`add-debug-measurements`.

- **`integration/audit-majors`** : avant 1.1 (navigation, `World.cs`) et 3.1.
- **`fix/dynamic-body-drawn-pose`** : avant 1.1 (physique, `World.cs`) et 4.2 (`CutsceneDirector.cs`).
- **Lot 2** : seulement pour 3.3, et 3.4 à distance.
- **Lot 4** : sa tâche 4.1 et 1.1 touchent `World.Draw` : l'une après l'autre.
- **Lot 3** : aucun fichier commun, sauf des ajouts d'une ligne.

## Risks / Trade-offs

- [Lire une propriété peut avoir un effet] → seules les propriétés déjà montrées par l'éditeur sont lues ; une exception s'affiche à la place de la valeur.
- [Un script construit un texte à chaque image, outils éteints] → `IsActive`, et le guide montre l'usage.
- [La sélection par boîte se trompe sur un grand objet] → l'arbre reste là pour choisir ; le guide le dit.

## Migration Plan

Rien à migrer. Un jeu qui dépassait 5 000 lignes les voit maintenant toutes.
