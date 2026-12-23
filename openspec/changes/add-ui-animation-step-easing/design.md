# Design

## Context

Voir les faits vérifiés de `proposal.md`. Une piste de clés donne, pour chaque clé, un instant relatif, une valeur et un nom d'easing facultatif. Le lecteur est dans MGUI ; CasaEngine lui passe le document tel quel.

## Goals / Non-Goals

**Goals:**

- Un saut franc, à l'instant de la clé, sans valeur intermédiaire possible.
- Le même état à un instant donné, à toute cadence.
- Aucun changement de format.

**Non-Goals:**

- Un nouveau type de piste, un mode par piste, une courbe à plusieurs marches.

## Decisions

### 1. Un easing, pas un nouveau champ

`Step(t)` vaut 0 tant que `t < 1`, et 1 à partir de `t = 1`. Avec le calcul existant, le segment garde exactement la valeur de départ, puis prend celle d'arrivée à l'instant de la clé.

```json
"track": [
  { "offset": 0, "value": "1" },
  { "offset": 0.5, "value": "0", "easing": "Step" },
  { "offset": 1, "value": "1", "easing": "Step" }
]
```

L'opacité vaut 1 jusqu'à la moitié, 0 jusqu'à la fin, puis 1.

*Alternatives écartées :*

- Un champ `interpolation` par clé ou par piste : il ferait double emploi avec `easing`, avec des combinaisons sans sens, et changerait le format.
- Deux clés au même instant : la piste remplace la première ; accepter les deux changerait son modèle.

### 2. Dans MGUI, comme easing intégré

*Alternative écartée* : appeler `UIEasing.Register` au démarrage de CasaEngine. Le sous-module ne changerait pas, mais chaque programme qui lit ou écrit un écran (jeu, éditeur, convertisseur, tests) dépendrait de cet appel. Un oubli donnerait aujourd'hui une interpolation linéaire muette.

### 3. L'easing reste sur la clé d'arrivée

C'est la règle de toutes les clés de MGUI ; l'inverser pour `Step` seul surprendrait. La documentation donne la correspondance : « clé A Constant, puis clé B » dans Unity ou Unreal s'écrit ici avec `Step` sur B.

### 4. Cas limites

| Cas | Résultat |
|---|---|
| `Step` sur la dernière clé | La valeur saute à la fin de l'animation, et y reste selon le comportement de fin. |
| `Step` sur la dernière clé d'une piste répétée | Chaque tour repart de la première clé : la dernière valeur n'est vue qu'à la fin du dernier tour. Pour un clignotement, mettre le saut avant la fin. |
| Aller-retour | Au retour, la valeur quitte celle d'arrivée dès que le temps repasse avant la clé. |
| Palier plus court qu'une image | Il peut ne pas être affiché. L'état calculé à chaque instant reste juste. |
| Durée nulle | La valeur d'arrivée est prise, comme avec tout easing. |

### 5. Cadence

L'état dépend du seul temps écoulé. À 30, 60 et 144 images par seconde, la valeur à un instant donné est la même ; le saut est affiché à la première image qui atteint la clé, donc avec au plus une image de retard.

### 6. Easing de clé inconnu (Q2, A)

La lecture refuse le nom en citant le chemin, la clé et les noms connus, comme pour un nœud `Property`. Le contrôle vaut pour les trois lecteurs de clés de MGUI (piste, clip, arbre). `UIKeyFrame.ResolveEasing` garde sa tolérance pour une piste construite par code : c'est une API publique. Si Q2 = B, cette décision et la seconde exigence du delta de spec disparaissent.

### 7. ADR

Un ADR dans `Docs/decisions/` de MGUI enregistre les décisions 1, 2, 3 et 6. Son numéro est pris à l'écriture, après lecture de l'index.

## Risks / Trade-offs

- [Un auteur venu de Unity met `Step` sur la mauvaise clé] → correspondance et exemple dans la documentation.
- [Un fichier avec un easing de clé mal écrit ne se charge plus] → voulu par Q2 = A ; l'erreur donne les noms valides. Le scan du 2026-12-23 (samples du dépôt et `data` de dbz-legends-decomp, 20 `.uiscreen`) ne trouve aucune piste de clés, donc aucune faute ; il ne couvre pas les données produites dans les autres worktrees.
- [Une application a déjà enregistré `Step`] → le dernier enregistrement gagne : son easing garde la main. Aucun appel à `Register` dans CasaEngine.
- [Commit de sous-module non poussé] → la référence d'ici ne serait pas récupérable ailleurs. L'auteur décide du push de MGUI avant celui de CasaEngine.

## Migration Plan

Aucune migration. Les pistes à deux clés proches continuent de marcher ; les remplacer est facultatif.

## Open Questions

Q1 et Q2 de `proposal.md`.
