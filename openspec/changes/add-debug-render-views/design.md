# Design

Voir `proposal.md` et `specs/`. Abréviations : **R** = `CasaEngine/Framework/Rendering`, **T** = `CasaEngine/Framework/DebugTools`.

## Context

- Repris du lot 1 : registre, menu, panneau, commandes, et le point de vue de remplacement (`R/ViewpointOverride.cs`), modèle d'un état interne porté par `RenderView`.
- Les renderers vident leur file dans `Flush`. Ne pas les appeler laisserait la file grossir.
- `integration/audit-majors` change `RenderPipeline.cs`, `ViewTransparentQueue.cs`, `StaticMeshRendererComponent.cs` et `World.cs` : le code cité ici se relit après sa fusion.

## Goals / Non-Goals

**Goals :** un seul état, lu à peu d'endroits ; les mêmes vues sur les trois chemins de dessin.

**Non-Goals :** un système de vues extensible par un jeu.

## Decisions

### D1. Un état par vue

```csharp
internal sealed class RenderDebugState
{
    public bool HideShadows, HideBloom, HideSsao, HideFog, HideAntiAliasing, HideTonemap;
    public float ExposureOffset;                 // stops, 0 by default
    public bool HideSky, HideOpaque, HideTransparent, HideParticles, HideInterface;
    public DebugRenderMode Mode;                 // Normal by default
    public float DepthRange;
    public Matrix? FrozenViewProjection;
    public int SkippedItems;
}
```

- `RenderView.DebugState` est interne et null tant que rien n'est changé. Dans un build sans les outils, c'est une constante null.
- Un seul état par jeu, partagé par ses vues et réglé par `T/Internal/RenderDebugTools.cs`. L'outil le pose sur `GameManager.GameViews`, et sur la vue principale de l'éditeur hors du Play. Les aperçus d'assets ne sont pas touchés.
- Un nouveau monde a de nouvelles vues : l'outil repose l'état au début de l'image, comme la caméra libre.

### D2. Effets coupés après la résolution

Les coupures s'appliquent à `ResolvedEnvironmentSettings`, une structure : une copie modifiée, sans allocation. Le cache garde la version du monde. Restent deux tests : la passe d'ombre et le choix du mode de couleur.

*Écarté* : une copie de l'environnement du monde donnée par `EnvironmentOverride`, piste de l'étude. Il faudrait la recopier quand un sous-réglage change, et le jeu ou l'éditeur peut déjà utiliser ce champ.

L'exposition est un décalage : elle s'ajoute à celle du monde, que le jeu peut continuer à animer.

### D3. Familles cachées

Le test est au moment de dessiner, pas de soumettre : la file se vide comme d'habitude. Points de passage : fond et ciel, `FlushRenderers` de `DefaultViewPipeline`, listes d'opaques et de transparents de `ForwardRenderPipeline`, `ViewTransparentQueue`, particules, composition de l'interface. La passe d'ombre lit sa propre liste : l'ombre reste.

### D4. Vues

| Valeur de `render.view` | Moyen |
|---|---|
| `Normal` | rien |
| `Wireframe` | état de rastérisation en fil de fer, mis en cache par état d'origine |
| `Unlit`, `Normals`, `Depth`, `Overdraw` | shader `DebugView` |
| `Lighting only` | matériau d'origine, texture blanche et couleur blanche |
| `No texture` | matériau d'origine, texture blanche |

Texture blanche (décidé le 2026-12-25) : les shaders des jeux ne changent pas, ils ne paient rien pour un outil.

- Un matériau dont la découpe ou le mélange ne lit pas l'alpha de sa texture reçoit la texture blanche unique d'un pixel.
- Un matériau découpé ou transparent reçoit une copie de sa texture : RVB blanc, alpha d'origine, faite sur la carte graphique par la technique `DebugWhiteCopy` de `DebugView.fx`, dans une cible de rendu de même taille, avec mipmaps si l'original en a. Aucune relecture vers le CPU.
- Une copie est faite une fois par texture, au début du rendu et avant toute vue ; les cibles et les états du GPU sont remis. Le dessin qui la demande garde son matériau pendant cette image et compte dans `render.view_skipped`.
- Une texture impossible à copier (cible de rendu, format, mémoire) laisse le matériau d'origine, compté.
- Les copies sont libérées quand la vue change ou que les outils sont éteints, au rendu qui suit la libération de l'original, et après 300 rendus sans demande (texture remplacée ou sortie de la scène).
- Les mipmaps de la copie sont calculés par le pilote, ceux du moteur sont une moyenne 2 × 2 : le test compare la découpe au pixel près, de près et de loin, sur une machine.

- `DebugView.fx` a une technique par vue, pour les sommets statiques ; `skinEffect.fx` gagne les mêmes pour les os, dans ses deux modes de déformation. Les deux techniques sans appelant y sont supprimées.
- La substitution se fait à un seul endroit par chemin : résolution du shader pour les statiques, choix de la technique pour les skinnés. Le matériau n'est jamais écrit.
- `DebugView` reçoit la texture de base et le seuil de découpe : les feuillages gardent leurs trous.
- Une surface transparente (mélange autre qu'opaque) garde sa forme dans les vues de remplacement (ajouté le 2026-12-26, défaut vu dans la démo) : `Unlit` la mélange comme son matériau ; `Normals` et `Depth`, des valeurs, l'écrivent sans mélange et ne retirent que les pixels d'alpha nul ; `Overdraw` compte tous les pixels calculés.
- `DebugView` applique la déformation de profondeur du monde comme les autres shaders.
- `Depth` écrit la distance à la caméra, de 0 à `render.depth_range`. Il ne dépend pas de la prépasse, absente la plupart du temps.
- `Overdraw` ajoute une valeur fixe par pixel peint, sans écrire la profondeur mais en la testant.
- Ces quatre vues passent par le mode de couleur `Legacy`, sans effet après la scène, pour que la couleur lue soit la valeur écrite.
- Ce que l'outil ne sait pas remplacer garde son dessin et compte dans `render.view_skipped`.

*Écarté* : une variante de débogage dans chaque shader de matériau. `LitForward.fx` a 28 techniques et `LitPbr.fx` 12 : il faudrait les multiplier.

### D5. Tri figé

`World.Draw` construit son volume de vue avec `FrozenViewProjection` s'il existe, et la matrice de l'image sinon. Seul ce tri est figé : les ombres et les occulteurs suivent leurs règles. Le volume figé est tracé avec `Line3dRendererComponent`. L'outil exige `camera.free`, et se lève avec lui.

### D6. Outils

`render.shadows`, `render.bloom`, `render.ssao`, `render.fog`, `render.antialiasing`, `render.tonemap` (interrupteurs, allumés = comme le monde) ; `render.exposure` (nombre, −8 à 8 diaphragmes) ; `render.sky`, `render.opaque`, `render.transparent`, `render.particles`, `render.interface` (interrupteurs) ; `render.view` (choix) ; `render.depth_range` (nombre) ; `render.view_skipped` (lecture) ; `render.freeze_visible` (interrupteur) ; `render.reset` (action).

## ADR

- **0508** : état de débogage du rendu par vue, appliqué après la résolution de l'environnement.
- **0509** : vues de contrôle par un shader de remplacement, techniques sans appelant supprimées.

Numéros à revérifier au commit.

## Ordre avec les autres lots et branches

La table commune des fichiers partagés est dans le `design.md` d'`add-debug-measurements`.

- **`integration/audit-majors`** doit être fusionnée avant toute tâche, sauf 3.1.
- **Lot 3** : sa tâche 2.2 passe d'abord, car elle pose des étapes aux mêmes endroits de `RenderPipeline.cs` et `DefaultViewPipeline.cs`. S'il n'est pas lancé, ce lot n'en dépend pas.
- **Lot 6** : 4.1 et ses dessins touchent `World.Draw` : l'un après l'autre.
- **`fix/dynamic-body-drawn-pose`** change `World.cs` : à fusionner avant 4.1.
- **Lot 5** (images intermédiaires) vient après ce lot, comme le veut l'étude.

## Risks / Trade-offs

- [Un des deux chemins oublié] → chaque test d'image couvre un maillage statique et un personnage.
- [Le fil de fer dépend du pilote] → les tests comptent des pixels vides et peints, sans empreinte exacte.
- [`DebugView` et les shaders de matériau divergent] → un test compare la silhouette des deux, au pixel près.

## Migration Plan

Rien à migrer : les deux techniques supprimées n'ont pas d'appelant dans le dépôt. La recherche est refaite en 3.1, projets d'exemple compris.
