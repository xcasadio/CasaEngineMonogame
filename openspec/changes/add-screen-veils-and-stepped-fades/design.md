# Design

## Context

Deux manques : un fondu refusé quand le jeu avance l'horloge, et un seul voile à la fois. Les faits lus et le sort de la branche en pause sont dans `proposal.md`.

## Goals / Non-Goals

**Goals :** les mêmes fondus sur les deux horloges ; plusieurs voiles simultanés, réglés en données ; zéro allocation par pas et par dessin.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Le fondu est évalué, pas avancé (ADR-0434 D1 à D4)

Sur une horloge avancée par le jeu, `FadeScreen` ne lance pas la rampe du service : il pose la valeur du pas. F vaut 0 pour une durée nulle, sinon `StepsFor(duration_seconds)`.

- Pour F > 0, le premier pas de l'action pose l'ordre, puis la couche, puis l'avancée 1 / F. Le pas k pose k / F. Le pas F pose la cible exacte. L'action suivante part au pas F + 1.
- Pour F = 0, la cible est posée et l'action suivante part au même pas.
- La forme couleur seule part de la couleur du service lue à son premier pas, comme aujourd'hui.
- Entre deux pas, rien ne bouge, quelle que soit la cadence de dessin. En pause, la valeur est tenue.
- L'image du dégradé est tenue jusqu'à la fin de l'action. Une avancée de 1 la retire, comme la rampe du service.

`ScreenEffectService.PoseFade(from, to, avancée, mélange)` est public, additif, avec une surcharge pour le balayage et une pour le dégradé. Il partage le calcul et l'arrondi de `Update`. Il annule la rampe en cours et incrémente `RampSerial`.

### 2. L'arrêt pose la cible (ADR-0434 D5)

Un arrêt, un échec, une lecture de remplacement ou `World.Clear` pose aussitôt la cible du fondu inachevé. Le directeur du monde montre le même résultat, car sa rampe continue jusqu'au bout. C'est `RaiseEnded` qui pose, car le `finally` d'une coroutine arrêtée ne s'exécute qu'à la mise à jour suivante du gestionnaire. Le directeur tient les fondus en cours dans une liste réservée au démarrage.

Ce contrat est celui de l'horloge du monde, et il est gardé. `FadeScreen` atteint donc sa cible un pas plus tôt qu'un geste, un `TintGroup` ou une clé d'effet de même durée, et sa valeur `from` n'est jamais dessinée. La documentation le dit ; un éclair dont le pic compte s'écrit en `screen_veil`.

Sans service d'écran, l'action dure quand même ses F pas : le nombre de pas d'une lecture ne dépend pas d'un voile.

### 3. Des voiles indépendants (ADR-0434 D6)

`ScreenEffectService.AddVeil(world)` rend un `ScreenVeil` : monde, couleur, opacité, mélange, couche, ordre. `RemoveVeil` le retire. Le voile principal garde son API et reste celui de `FadeScreen` et du code existant.

Un voile se dessine dans chaque vue de son monde, jamais dans une autre. Un monde endormi (ADR-0293) n'a plus de vue : son voile n'est pas dessiné, et il reparaît à la reprise. Le voile principal garde sa règle : la vue active. `World.Clear` retire les voiles de son monde.

`ScreenEffectComponent` dessine les voiles en espace écran, sous toute caméra. Un voile `below_ui` prend l'ordre donné, ou `ScreenLayerOrder.Veil` par défaut. Un voile `above_ui` se dessine après l'interface. Les voiles d'un même ordre partagent une seule couche enregistrée, et s'y dessinent dans l'ordre de leur création, après le voile principal s'il a cet ordre. L'ordre reste ainsi défini là où la vue ne le garantit pas. Sous une caméra 2D, le voile principal passe du quad du monde à une couche d'écran dès qu'une autre couche est à son ordre ou dessous (`LowestOtherScreenLayerOrder`) : les voiles à l'ordre par défaut ne comptent pas dans ce calcul, donc il garde son comportement. Les objets de couche sont réutilisés.

L'opacité pondère toujours l'effet du voile : `lerp(fond, couleur, opacité)` en alpha, `fond + couleur × opacité` en additif, `fond − couleur × opacité` en soustractif. Ces deux derniers mélanges ignorent l'alpha : le voile y multiplie donc sa couleur par l'opacité avant le dessin. Une opacité nulle ne dessine rien.

*Rejeté :* un nom de canal sur `FadeScreen`. Il ajouterait une action par éclair, là où des clés suffisent.

### 4. L'élément `screen_veil` (ADR-0434 D7)

```json
{
  "type": "screen_veil",
  "start_seconds": 0.0,
  "end_seconds": 0.5,
  "blend": "additive",
  "layer": "below_ui",
  "tracks": {
    "color": { "keys": [ { "t": 0, "v": [1, 1, 1] } ] },
    "opacity": { "interpolation": "step", "keys": [ { "t": 0, "v": 1 }, { "t": 0.1, "v": 0 }, { "t": 0.2, "v": 1 }, { "t": 0.3, "v": 0 } ] }
  }
}
```

- `blend` : `alpha` (défaut), `additive`, `subtractive`. `layer` : `below_ui` (défaut), `above_ui`. `sort_order` : entier optionnel, avec le sens d'ADR-0391.
- `color` est obligatoire, `opacity` vaut 1 sans piste, `visible` est accepté.
- L'élément n'a pas d'ancre et ne demande pas celle de l'action.
- Le voile disparaît avec l'élément, y compris à un arrêt.

Une clé n'est écrite que si elle diffère de son défaut. La version du format est celle de `group_tint`.

### 5. Le temps de rendu (ADR-0434 D8)

Un `screen_veil` suit la règle d'ADR-0378 : sur un directeur muni d'une horloge de rendu, il est dessiné au pas dessiné. L'élément n'a pas d'ancre, donc il prend l'horloge du directeur. `FadeScreen` pose un état global du jeu, que d'autres écrivains partagent : il est dessiné tel qu'il est posé, sans interpolation. Un éclair calé sur un personnage interpolé s'écrit donc en `screen_veil`.

Règle de choix, écrite dans `screen-effects.md` : `FadeScreen` pour une transition dont l'état survit à la cutscene, `screen_veil` pour un voile qui appartient à un effet et disparaît avec lui.

### 6. Éditeur et aperçu

L'inspecteur, la timeline et les commandes annulables existants accueillent l'élément. `CutsceneScreenFadeOverlay` dessine aussi les voiles du service qu'il reçoit ; l'aperçu `.vfx` gagne son propre service et cette même couche. Le voile couvre l'image de l'aperçu, jamais les panneaux de l'éditeur.

## Risks / Trade-offs

- **Un pas fait après la mise à jour de `ScreenEffectComponent`** est dessiné une image plus tard sous l'interface. Le jeu avance ses directeurs pendant la mise à jour du monde ; la documentation le dit.
- **Un voile reste actif sur sa cible** après `FadeScreen`, comme aujourd'hui. La documentation le note, avec la recette de l'éclair en deux fondus.
- **Plusieurs directeurs sur le voile principal** : la dernière pose gagne. Les voiles indépendants n'ont pas ce problème.
- **Beaucoup de voiles plein écran** coûtent du remplissage : un voile d'opacité nulle n'est pas dessiné.

## Migration Plan

Additif. La branche en pause n'est ni fusionnée ni supprimée.

## Open Questions

Aucune question ne bloque le plan.
