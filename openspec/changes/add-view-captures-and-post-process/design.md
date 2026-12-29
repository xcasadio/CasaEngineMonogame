# Design

## Context

Les faits lus sont dans `proposal.md`. La notion d'image nommée, son alpha de 1, sa durée de vie et ses couleurs sont celles de `add-visual-effect-scene-captures` (ADR-0568, D1, D5, D6, D8). Ce changement ajoute une source et un élément.

## Goals / Non-Goals

**Goals :** l'interface nette pendant que la scène se déforme ; un résultat qui dépend du temps de l'effet, pas de la cadence d'affichage ; aucun coût sans effet actif.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. La source `view` (D11)

```json
"captures": { "screen": { "source": "view" } }
```

L'image est celle de la scène, à la taille de la vue : ni interface, ni couche d'écran, ni voile en espace écran. Elle n'a ni caméra, ni cibles, ni taille, ni fond : ces clés y sont refusées.

- **`Legacy`** : prise au début de `ComposeScreen`, avant la première couche.
- **`LinearHdr`** : prise dans la cible HDR, après l'occlusion ambiante, qui est donc dans l'image, et avant le bloom et la courbe de tons. Le maillage qui la montre les reçoit donc une seule fois.

Sous une caméra 2D, un voile `BelowUI` dessiné comme quad du monde (ADR-0391) fait partie de la scène, donc de l'image. Les reflets d'objectif y sont en `Legacy` et pas en `LinearHdr`, où ils se dessinent après la courbe de tons.

La demande est servie par la vue active si elle montre le monde de l'effet, sinon par la première vue dessinée de ce monde. L'image existe à la fin de cette vue : ses maillages paraissent à l'image affichée suivante. Un maillage n'est jamais dans sa propre capture.

**Instant de la prise.** L'image montre la scène telle qu'elle est dessinée au pas de la capture. Si la cutscene cache la scène à ce même pas, l'image montre une scène vide. La règle à documenter : la capture au pas T, le maillage et la disparition de la scène au pas suivant. L'image posée exactement sur l'écran ne montre alors aucune rupture.

**Déformation.** L'image ne contient pas l'effet d'un `post_process`, dessiné après elle.

**Vie de l'image.**
- Redimensionnement : une image déjà prise garde sa taille et s'étire avec la vue.
- Contenu perdu : la scène de cet instant n'existe plus. Le maillage n'est plus dessiné, avec un seul avertissement.

### 2. L'élément `post_process` (D12)

```json
{
  "type": "post_process",
  "effect": "…",
  "start_seconds": 0.0, "end_seconds": 0.7,
  "parameters": {
    "Amplitude": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.7, "v": 0.05 } ] }
  },
  "tracks": { "opacity": { "keys": [ { "t": 0, "v": 0.5 } ] } }
}
```

- `effect` : l'effet du projet, ou `preset` ci-dessous.
- `parameters` : une piste par paramètre du shader. Une constante est une piste d'une clé. Types : nombre, vecteur à deux nombres (`Vector2`, apporté par l'ADR-0414), vecteur à trois nombres, couleur. Un `float4` du shader n'est pas réglable, et l'erreur le dit.
- `tracks` : `opacity` mélange le résultat avec l'image d'origine, 1 par défaut ; `visible`.
- L'élément n'a pas d'ancre.

Le moteur fournit, si l'effet les déclare, les entrées de l'ADR-0288 qui ont un sens ici : `SceneTexture`, `ViewSize`, `TexelSize`, et `ElapsedSeconds`, l'âge de l'élément. Un paramètre absent du shader, ou d'un autre type, fait échouer le départ avec son nom.

**Une déformation fournie par le moteur.** À la place de `effect`, `"preset": "distortion"` choisit le shader `ScreenDistortion.fx` du moteur. Exactement une des deux clés est obligatoire.

```json
{
  "type": "post_process", "preset": "distortion",
  "start_seconds": 0.0, "end_seconds": 0.8,
  "parameters": {
    "Strength": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0 } }, { "t": 0.2, "v": { "x": 0.02, "y": 0 } }, { "t": 0.8, "v": { "x": 0, "y": 0 } } ] },
    "Scale": { "keys": [ { "t": 0, "v": 6 } ] },
    "Scroll": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0 } }, { "t": 0.8, "v": { "x": 0, "y": 2 } } ] }
  }
}
```

| Paramètre | Type | Sens | Défaut |
|---|---|---|---|
| `Strength` | deux nombres | décalage le plus grand, horizontal et vertical, en part de la hauteur de la vue | 0 : la vue inchangée |
| `Scale` | nombre | ondes dans la hauteur de la vue | 4 |
| `Scroll` | deux nombres | décalage des ondes, en périodes : une piste linéaire donne une vitesse constante | 0 |

Le point lu est décalé en largeur de `Strength.x × sin(2π (Scale × y + Scroll.y))` et en hauteur de `Strength.y × sin(2π (Scale × x + Scroll.x))`, `x` et `y` en hauteurs de vue depuis le coin **haut gauche** de la vue, `y` vers le bas : l'onde est la même quel que soit le format de la fenêtre. Un `Scroll` positif déplace les ondes vers le haut (`Scroll.y`) ou vers la gauche (`Scroll.x`). La lecture est filtrée linéairement ; hors de la vue, elle prend le pixel du bord. Avec une grande force, ce bord étiré se voit : la page conseille 0,05 au plus. La durée est celle de l'élément, en secondes.

Raison : la demande nomme ces réglages, et sans ce choix chaque jeu porterait son propre shader compilé. L'ADR-0456 a déjà refusé ce coût pour les transitions. Un besoin plus riche (carte de normales, choc circulaire) garde `effect`, comme le Post Process Material d'Unreal, le Full Screen Pass d'Unity ou un shader lisant `screen_texture` dans Godot.

*Rejeté :* un type d'élément `distortion` à part. Il aurait le même dessin, la même couche et les mêmes pistes que `post_process`.

*Rejetée :* une clé `textures`, qui donnerait une image nommée au shader. En `LinearHdr` l'image d'une vue est en lumière linéaire et `SceneTexture` en couleurs d'affichage : un mélange serait faux. Aucun besoin ne la demande.

*Rejetée :* une portée de plus sur `ScreenFeedbackService`. Cette passe est unique, garde un historique et avance à l'appel du jeu : une cutscene ne peut pas la rejouer à l'identique. Un `HistoryTexture` déclaré par le shader est donc refusé, avec un message qui renvoie à elle.

*Rejetée :* une action de cutscene. `PlayEffect` donne déjà les deux horloges, l'attente, l'arrêt et l'aperçu.

### 3. Sous l'interface, dans l'ordre des couches (D13)

**Une seule couche par vue**, `ScreenLayerOrder.PostProcess` = 50, dessine tous les éléments actifs du monde de la vue : l'ADR-0391 avertit quand deux couches ont le même ordre. Elle passe après la scène, avant le voile (100), la couche 2D (200) et l'interface (1000). Les éléments se suivent dans l'ordre des lectures, puis des éléments, chacun lisant la sortie du précédent.

**Enregistrement.** Sous une caméra 2D, une couche d'ordre inférieur ou égal à 100 fait passer le voile `BelowUI` en espace écran (ADR-0391). `ScreenEffectComponent.Update` choisit ce chemin à la mise à jour (`ScreenEffectComponent.cs:151-161`). La couche est donc enregistrée et retirée avant cette mise à jour, pas au rendu : sinon le voile resterait dans la scène, déformé, pendant une image. Le voile en espace écran couvre aussi les particules, comme son ordre le demande.

**Cible.** `IScreenLayer.Draw` ne reçoit pas la cible de la vue, qui varie : tampon intermédiaire, image retenue, surface, ou cible HDR de l'éditeur. La couche lit la cible liée par `GraphicsDevice.GetRenderTargets(RenderTargetBinding[])`, dans un tableau gardé, sans allouer, comme `BackgroundMeshPass`.

**Dessin.** Chaque élément copie la vue dans une cible de la réserve, puis dessine l'effet dans la cible de la vue. L'opacité passe par `GraphicsDevice.BlendFactor` et un état de mélange fixe : elle ne dépend pas de l'alpha du shader, et aucun état n'est créé par image. Ni profondeur ni découpe ; l'état est restauré. La copie suit l'éviction des captures : un redimensionnement ne laisse aucune cible.

### 4. Une image relisible (D14)

`FrameCapturePlanner` reçoit une entrée : un `post_process` ou une capture de vue en attente sur cette vue. Il force la cible de scène aux conditions de l'ADR-0288 (couleur effacée, tampon d'affichage comme surface et cible initiale, rectangle non vide). Une vue déjà dessinée dans une cible n'a rien à forcer. Ailleurs, l'élément ne fait rien, la capture n'est pas prise, et un seul avertissement par lecture nomme la vue.

L'image figée (ADR-0086) et la passe de l'ADR-0288 viennent après et voient le résultat.

### 5. Le temps de rendu (D15)

Sur une horloge avancée par le jeu et dessinée avec interpolation, paramètres, opacité et présence sont ceux du pas dessiné, comme les valeurs d'un `mesh` (ADR-0378). En pause, l'image de la scène continue et les paramètres sont tenus.

### 6. Éditeur et aperçu (D16)

L'inspecteur choisit l'effet dans le catalogue, propose les paramètres que son shader déclare et ajoute leurs pistes à la timeline. Un shader recompilé est repris au prochain départ de l'aperçu. L'aperçu applique l'élément dans sa vue. La grille et les poignées y sont dessinées avant la composition : elles se déforment avec la scène, limite documentée.

### 7. Ce qui existe et ne suffit pas (D17)

- **Passe plein écran avec historique (ADR-0288, 0289, 0294)** : elle lit la vue après l'interface, qui ondulerait aussi ; elle est unique et avance à l'appel du jeu (`ScreenFeedbackService.Step`), donc ni un `.vfx` ni une cutscene ne la pilote. Elle reste la bonne réponse à une traînée ou à un écho. Son choix du tampon relisible (`FrameCapturePlanner`) est réutilisé tel quel (D14).
- **Transitions d'écran (ADR-0456)** : elles dessinent l'image gardée, interface comprise, au temps du jeu, pas la vue vivante.
- **Couches d'écran (ADR-0391)** : elles suffisent pour l'ordre. Une seule couche de plus, aucun mécanisme neuf.
- **Texture d'exécution (ADR-0414)** : elle suffit pour montrer l'image d'une vue sur un `mesh` ; `texture_capture` la pose.
- **`PlayEffect`** : il suffit pour la cutscene ; aucune action neuve.

## Risks / Trade-offs

- **Éléments d'interface attachés au monde (ADR-0435)** : ils sont dans l'interface, donc ne suivent pas l'ondulation du décor qu'ils désignent. Documenté.
- **Bandes noires** : une vue à résolution virtuelle a sa propre cible, et ses bandes sont hors de celle-ci. Ni l'image ni l'ondulation ne les touchent ; vérifié par test.

- **Coût** : deux passes plein écran par élément actif et par vue, plus la cible de scène forcée.
- **Mémoire** : une vue de 1920 × 1080 coûte 8 Mo, ou 17 Mo en virgule flottante.
- **Aperçu en `LinearHdr`** : l'éditeur compose dans la cible HDR ; l'effet y lit une lumière linéaire, et en jeu des couleurs d'affichage. L'aperçu peut donc différer ; documenté.
- **Deux passes voisines dans le moteur** : la page de la passe plein écran dit laquelle choisir. Un effet qui relit sa propre sortie relève de l'ADR-0288.
- **Un même effet partagé** par deux éléments : tous les paramètres déclarés sont écrits avant chaque dessin.

## Migration Plan

Additif. Même version de format que `add-visual-effect-scene-captures`, 14.

## Open Questions

Aucune. Réponse du coordinateur (2026-12-24) : `post_process` sans historique.
