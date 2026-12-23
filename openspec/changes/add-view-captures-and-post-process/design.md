# Design

## Context

Les faits lus sont dans `proposal.md`. La notion d'image nommée, sa durée de vie et ses couleurs sont celles de `add-visual-effect-scene-captures` (ADR-0413, D1, D6, D8). Ce changement ajoute une source et un élément.

## Goals / Non-Goals

**Goals :** l'interface nette pendant que la scène se déforme ; un résultat qui dépend du temps de l'effet, pas de la cadence d'affichage ; aucun coût sans effet actif.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. La source `view` (D11)

```json
"captures": { "screen": { "source": "view" } }
```

L'image est celle de la scène, à la taille de la vue : ni interface, ni couche d'écran, ni voile en espace écran. Elle n'a ni caméra, ni cibles, ni taille : ces clés y sont refusées.

- **`Legacy`** : prise au début de `ComposeScreen`, avant la première couche.
- **`LinearHdr`** : prise dans la cible HDR, avant le bloom et la courbe de tons. Le maillage qui la montre les reçoit donc une seule fois.

Sous une caméra 2D, un voile `BelowUI` dessiné comme quad du monde (ADR-0391) fait partie de la scène, donc de l'image. Les reflets d'objectif y sont en `Legacy` et pas en `LinearHdr`, où ils se dessinent après la courbe de tons.

La demande est servie par la vue active si elle montre le monde de l'effet, sinon par la première vue dessinée de ce monde. L'image existe à la fin de cette vue : ses maillages paraissent à l'image affichée suivante. Un maillage qui commence sur l'image exacte de l'écran ne montre donc aucune rupture. Il n'est jamais dans sa propre capture.

### 2. L'élément `post_process` (D12)

```json
{
  "type": "post_process",
  "effect": "…",
  "start_seconds": 0.0, "end_seconds": 0.7,
  "textures": { "FrozenTexture": "screen" },
  "parameters": {
    "Amplitude": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.7, "v": 0.05 } ] }
  },
  "tracks": { "opacity": { "keys": [ { "t": 0, "v": 0.5 } ] } }
}
```

- `effect` : l'effet du projet, obligatoire.
- `parameters` : une piste par paramètre du shader, nombre, vecteur ou couleur. Une constante est une piste d'une clé.
- `textures`, optionnel : un paramètre de texture du shader reçoit une image nommée.
- `tracks` : `opacity` mélange le résultat avec l'image d'origine, 1 par défaut ; `visible`.
- L'élément n'a pas d'ancre.

Le moteur fournit, si l'effet les déclare, les entrées de l'ADR-0288 qui ont un sens ici : `SceneTexture`, `ViewSize`, `TexelSize`, et `ElapsedSeconds`, l'âge de l'élément. Un paramètre absent du shader, ou d'un autre type, fait échouer le départ avec son nom.

*Rejeté :* une portée de plus sur `ScreenFeedbackService`. Cette passe est unique, garde un historique et avance à l'appel du jeu : une cutscene ne peut pas la rejouer à l'identique. Un `HistoryTexture` déclaré par le shader est donc refusé, avec un message qui renvoie à elle.

*Rejeté :* une action de cutscene. `PlayEffect` donne déjà les deux horloges, l'attente, l'arrêt et l'aperçu.

### 3. Sous l'interface, dans l'ordre des couches (D13)

Une couche d'écran, `ScreenLayerOrder.PostProcess` = 50, est enregistrée seulement pendant qu'un élément est actif. Elle passe après la scène, avant le voile (100), la couche 2D (200) et l'interface (1000). Plusieurs éléments se suivent dans l'ordre des lectures, puis des éléments, chacun lisant la sortie du précédent.

Chaque élément copie la vue dans une cible de la réserve, puis dessine l'effet dans la cible de la vue, l'opacité pesant sur le mélange. Ni profondeur ni découpe ; l'état est restauré. L'effet s'applique à chaque vue du monde où il est joué.

Une conséquence de l'ADR-0391 : sous une caméra 2D, une couche d'ordre inférieur à 100 fait passer le voile `BelowUI` en espace écran tant qu'elle existe. Le voile reste au-dessus de la déformation, comme son ordre le demande, mais couvre alors aussi les particules.

### 4. Une image relisible (D14)

`FrameCapturePlanner` reçoit une entrée : un `post_process` ou une capture de vue en attente sur cette vue. Il force la cible de scène aux conditions de l'ADR-0288 (couleur effacée, tampon d'affichage comme surface et cible initiale, rectangle non vide). Une vue déjà dessinée dans une cible n'a rien à forcer. Ailleurs, l'élément ne fait rien, la capture n'est pas prise, et un seul avertissement par lecture nomme la vue.

L'image figée (ADR-0086) et la passe de l'ADR-0288 viennent après et voient le résultat.

### 5. Le temps de rendu (D15)

Sur une horloge avancée par le jeu et dessinée avec interpolation, paramètres, opacité et présence sont ceux du pas dessiné, comme les valeurs d'un `mesh` (ADR-0378). En pause, l'image de la scène continue et les paramètres sont tenus.

### 6. Éditeur et aperçu (D16)

L'inspecteur choisit l'effet dans le catalogue, propose les paramètres que son shader déclare et ajoute leurs pistes à la timeline. Un shader recompilé est repris au prochain départ de l'aperçu. L'aperçu applique l'élément dans sa vue. La grille et les poignées y sont dessinées avant la composition : elles se déforment avec la scène, limite documentée.

## Risks / Trade-offs

- **Coût** : une copie et un dessin plein écran par élément actif, plus la cible de scène forcée.
- **Aperçu en `LinearHdr`** : l'éditeur compose dans la cible HDR ; l'effet y lit une lumière linéaire, et en jeu des couleurs d'affichage. L'aperçu peut donc différer ; documenté.
- **Deux passes voisines dans le moteur** : la page de la passe plein écran dit laquelle choisir.
- **Un même effet partagé** par deux éléments : tous les paramètres déclarés sont écrits avant chaque dessin.

## Migration Plan

Additif. Même version de format que `add-visual-effect-scene-captures`.

## Open Questions

Aucune question ne bloque le plan.
