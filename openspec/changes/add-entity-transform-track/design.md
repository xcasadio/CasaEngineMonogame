# Design

## Context

Une séquence doit animer position, rotation et échelle d'une entité, avec des courbes et un retour exact. Les faits lus sont dans `proposal.md`.

## Goals / Non-Goals

**Goals :** une seule action pour les trois propriétés ; un résultat identique quelle que soit la cadence ; une fin et un retour exacts ; zéro allocation par pas.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. L'action et ses pistes (ADR-0437 D1)

```json
{
  "type": "AnimateTransform",
  "entity": "$actor",
  "tracks": {
    "position": {
      "keys": [
        { "t": 0, "v": { "x": 0, "y": 0, "z": 0 }, "interpolation": "decelerate" },
        { "t": 0.4, "v": { "x": 0, "y": 3, "z": 0 }, "interpolation": "accelerate" },
        { "t": 0.8, "v": { "x": 0, "y": 0, "z": 0 } }
      ]
    },
    "rotation": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0, "z": 0 } }, { "t": 0.8, "v": { "x": 360, "y": 0, "z": 0 } } ] },
    "scale": { "keys": [ { "t": 0, "v": 0.5 }, { "t": 0.8, "v": 1 } ] }
  }
}
```

Une piste au moins est présente. Les pistes et leurs clés ont la forme de celles du `.vfx`, avec le même lecteur et le même écrivain. `scale_by`, `min` et `max` y gardent leur sens ; `scale_by` nomme un paramètre de la lecture. L'action dure jusqu'à la dernière clé de ses pistes et bloque pendant ce temps.

L'action n'écrit que les propriétés qui ont une piste. Une piste d'échelle se joue donc en parallèle d'un `MoveBy`.

*Rejeté :* trois actions séparées. Elles dupliqueraient la cible, le retour et l'édition.

### 2. Des valeurs relatives à la pose de départ (ADR-0437 D2)

La pose de départ `(p0, q0, s0)` est la pose locale de la racine au premier pas de l'action.

- **Position** : un décalage en mètres, `p = p0 + décalage`, lu dans les axes de l'entité au départ (`axes: "entity"`, défaut, comme `MoveBy`) ou dans ceux de son parent (`axes: "parent"`).
- **Rotation** : trois angles en degrés, composés comme la piste `rotation` d'ADR-0384, puis appliqués dans les axes de l'entité : `q = q0 × rotation(angles)`. Deux tours restent deux tours.
- **Échelle** : un facteur, nombre ou trois nombres, `s = s0 × facteur`. Il est strictement positif : une échelle nulle n'a pas de matrice inverse. La validation le vérifie sur les clés ; un paramètre `scale_by` qui rend le facteur nul ou négatif fait échouer la lecture, avec une erreur qui le nomme. Pour faire disparaître une entité, `SetVisible` ou `FadeEntity`.

Un décalage nul, des angles nuls et un facteur 1 rendent la pose de départ exacte.

*Rejeté :* des valeurs absolues. Une même séquence sert à plusieurs entités par ses rôles, et ne connaît pas leur taille.

### 3. Une loi par clé (ADR-0437 D3)

Une clé peut porter `interpolation`, la loi du segment qu'elle ouvre. Sans elle, la loi de la piste s'applique. Les lois sont `step`, `linear`, `ease`, `accelerate` (`t²`) et `decelerate` (`1 − (1 − t)²`). Les deux dernières sont à accélération constante : un saut s'écrit avec trois clés. Une piste de booléens ou de choix refuse une loi par clé.

Le `.vfx` en profite, à la version que cette branche introduit. Un fichier sans loi par clé garde ses octets. `TintGroup` accepte aussi les deux nouvelles lois, par les mêmes noms.

### 4. L'horloge et le rendu (ADR-0437 D4)

L'action suit l'horloge de la lecture. Sur une horloge du jeu, elle lit `EvaluateAtStep`, donc une clé écrite à k / cadence est atteinte exactement au pas k. Comme les autres gestes, le premier pas pose la valeur de l'instant 0. La racine est attachée à l'horloge de rendu du directeur avant la première écriture, et dessinée interpolée.

Une action dont la dernière clé est à 0 est un placement : la pose est prise d'un coup, sans glissement, par `ResetIfPlacement`. Une clé en `step` au milieu d'une piste glisse sur un pas au dessin ; pour une coupe nette, on enchaîne deux actions.

### 5. La fin et l'arrêt (ADR-0437 D5)

`at_end` vaut `keep` (défaut) ou `restore`. `keep` suit ADR-0303 : l'entité garde sa dernière pose, même après un arrêt. `restore` rend la pose de départ des propriétés animées, à la fin de l'action comme à tout arrêt de la lecture. À la fin normale, la dernière clé est posée à son pas, et le retour s'écrit au pas suivant, en coupe (`ResetIfPlacement`) : la dernière clé est vue et le retour ne glisse pas. L'action se termine à ce pas, donc un pas après une action `keep`. C'est `RaiseEnded` qui rend une pose interrompue, avant une lecture de remplacement. Une entité sortie du monde n'est pas touchée.

`RestoreTransform` ne change pas : il rend la position et l'orientation du début de la lecture.

### 6. Les refus

`GetTransformDriverReason` refuse l'entité avec les mots des autres gestes. Une entité absente, sans racine, ou sortie du monde pendant l'action suit aussi leurs règles.

### 7. Éditeur

L'éditeur de clés de l'inspecteur `.vfx` est partagé, pas copié. La timeline montre la durée de l'action. L'aperçu de cutscene existant suffit.

## Risks / Trade-offs

- **Deux écrivains de la même propriété** : le dernier gagne, comme entre deux gestes. Entre actions `restore` d'une même lecture, la fin est réglée : une action qui se termine laisse la propriété à celles qui l'animent encore, et transmet à la suivante la pose à rendre. La dernière à finir rend donc la pose trouvée par la première.
- **Un tour de plus de 180° en un pas** se dessine par le chemin le plus court entre deux pas ; la logique reste exacte (limite d'ADR-0384).
- **Les collisions gardent leur taille** quand l'échelle change ; la documentation le dit.
- **L'éditeur de clés partagé** touche l'inspecteur `.vfx`, que les autres chantiers modifient aussi. S'il n'est pas séparable sans refonte, la tâche 2.1 s'arrête et pose la question.

## Migration Plan

Additif. Un lecteur plus ancien voit `AnimateTransform` comme une action inconnue.

## Open Questions

Aucune question ne bloque le plan.
