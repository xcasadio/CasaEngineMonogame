# Design

## Context

Une secousse doit se poser sur une caméra déjà pilotée par une piste ou un plan, puis disparaître sans laisser de trace. Les faits lus sont dans `proposal.md`.

## Goals / Non-Goals

**Goals :** un décalage additif, déterministe et borné ; un retour exact ; le même résultat à un instant donné quelle que soit la cadence ; zéro allocation par image.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Un décalage de la vue, pas de la caméra (ADR-0417 D1)

La caméra porte la somme des décalages de ses secousses : une translation et trois angles, en repère caméra. `ViewMatrix` rend `V × S⁻¹`, où `S` est la matrice de ce décalage. La transformation, la dernière cible, les pistes, les plans et les comportements ne voient jamais la secousse. Le retour est donc exact par construction.

`RenderFrameFactory` prend l'œil de la vue secouée : le brouillard, les reflets et le tri suivent l'image dessinée. `Position` reste la position de la caméra. La désignation à la souris passe par `ViewMatrix` et suit l'image. Sans secousse, le chemin de calcul est celui d'aujourd'hui.

*Rejeté :* écrire la transformation puis la rendre. Un plan lirait la position secouée comme point de départ.

### 2. La loi (ADR-0417 D2)

À l'instant `t` depuis le début, pour chaque axe : `décalage = amplitude × forme(fréquence × t) × enveloppe(t)`.

- **Forme** : `noise` (défaut), un bruit continu entre −1 et 1, tiré de `seed` et de l'axe, qui part de 0 ; ou `sine`, une oscillation régulière qui part de 0.
- **Enveloppe** : une montée linéaire pendant `fade_in_seconds`, un amortissement exponentiel de demi-vie `half_life_seconds` s'il est donné, et une descente linéaire jusqu'à 0 pendant `fade_out_seconds`.
- **Fin** : à `seconds`, le décalage vaut exactement 0.

La loi est une fonction de `t` seul, sans état. Deux lectures avec le même `seed` sont identiques.

### 3. L'action `CameraShake` (ADR-0417 D3)

```json
{
  "type": "CameraShake",
  "entity": "$camera",
  "seconds": 0.8,
  "position_amplitude": { "x": 0.0, "y": 0.3, "z": 0.0 },
  "rotation_amplitude_degrees": { "x": 0.0, "y": 0.0, "z": 1.5 },
  "frequency": 12.0,
  "waveform": "noise",
  "half_life_seconds": 0.2,
  "fade_out_seconds": 0.1,
  "wait": false
}
```

- `entity` nomme une entité qui porte une caméra perspective, comme pour `CameraShot`.
- Une amplitude au moins est non nulle. Les amplitudes sont en mètres et en degrés (tangage, lacet, roulis), positives ou nulles. `seconds` et `frequency`, en cycles par seconde, sont strictement positifs. La montée et la descente tiennent ensemble dans `seconds`.
- `wait` vaut vrai par défaut, comme pour `CameraShot`. Avec `false`, l'action rend la main aussitôt et la secousse dure jusqu'à `seconds`.
- La fin de la lecture, quelle qu'en soit la cause, retire ses secousses.
- Une clé n'est écrite que si elle diffère de son défaut.

### 4. L'API de jeu (ADR-0417 D4)

`WorldRuntimeSystems.CameraShakes` lance et arrête une secousse sur une caméra, avec les mêmes réglages, au temps du monde, et rend une poignée. L'action passe par le même système. Plusieurs secousses s'additionnent.

### 5. L'horloge et le rendu (ADR-0417 D5)

Une secousse de cutscene suit l'horloge de la lecture. Sur une horloge du jeu, elle est évaluée à chaque pas ; un pas retenu tient le décalage. Quand le directeur a une horloge de rendu, le décalage dessiné est interpolé entre ses deux derniers pas, comme la caméra elle-même. Une coupe de caméra ne touche pas la secousse.

Une fréquence proche de la cadence des pas ou au-dessus est échantillonnée : l'image saute d'un pas à l'autre, ce qui est le résultat demandé. La documentation le dit.

### 6. Éditeur

L'action rejoint le catalogue, les propriétés, le résumé, la durée et la timeline. L'aperçu de cutscene montre la secousse à travers la caméra du monde prévisualisé.

## Risks / Trade-offs

- **Un lecteur de `Position`** pendant le dessin ne voit pas la secousse. La tâche 1.1 relit les lecteurs de l'œil dans le rendu et corrige ceux qui dessinent.
- **Le décor qui s'efface devant la caméra** (ADR-0394) lit aujourd'hui l'œil et la vue du `RenderFrame`, donc l'image secouée : un décor à la limite clignoterait. Le `RenderFrame` porte aussi l'œil et la vue sans secousse, à la pose présentée, et `CameraOccluderSystem` lit ceux-là.
- **Une capture de la vue** fige l'image secouée de cet instant. Une capture d'entités prise par la caméra de la vue suit l'image dessinée, secousse comprise ; une capture d'entités à caméra déclarée ne tremble pas. La documentation le dit.
- **La grille de texels d'écran** (ADR-0301) retombe sur la vue en simple précision pendant la secousse. Limite mineure, documentée.
- **Un élément d'interface attaché au monde** suit la vue secouée, comme le point qu'il désigne.

## Migration Plan

Additif. Un lecteur plus ancien voit `CameraShake` comme une action inconnue.

## Open Questions

Aucune question ne bloque le plan.
