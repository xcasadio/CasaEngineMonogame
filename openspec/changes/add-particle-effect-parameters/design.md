# Design

## Context

Décision : [ADR-0657](../../../docs/decisions/0657-a-particle-effect-declares-typed-parameters.md). Ce changement suit la pile ([ADR-0656](../../../docs/decisions/0656-a-particle-emitter-is-a-stack-of-modules.md)) : un lien appartient à un module.

## Goals / Non-Goals

**Goals** : une valeur nommée, réglable par entité et en cours de jeu, sans copie d'asset, sans allocation et sans coût par particule.

**Non-Goals** : des formules ou un graphe.

## Decisions

### D1. Déclaration et lien

```json
"parameters": [
  { "name": "density", "type": "number", "default": 1, "min": 0, "max": 4 },
  { "name": "tint", "type": "color", "default": { "r": 255, "g": 255, "b": 255, "a": 255 } }
],
"emitters": [ { "modules": [
  { "type": "rate", "rate": 20, "bindings": { "rate": { "parameter": "density", "mode": "multiply" } } }
] } ]
```

- `min` et `max` sont facultatifs, pour un `number` : toute valeur reçue y est ramenée.
- `multiply` : la valeur du module, une plage ou une courbe est multipliée, donc le hasard et la forme restent. `replace` : un réglage simple du même type prend la valeur du paramètre ; refusé pour une plage, une courbe ou un dégradé.
- Un réglage a au plus un lien. Plusieurs réglages peuvent lire le même paramètre.
- Chaque type de module dit quels réglages acceptent un lien. En sont exclus ceux qui fixent la mémoire ou le dessin : entiers, interrupteurs, listes de choix, textures, modèle, mélange, tri, salves, lissage de ruban, nombre maximal de particules, et les grilles (`x_grid`, `yaw_degrees`, `jitter_x`…), dont le changement allouerait.
- Le décalage vers la caméra n'accepte pas de lien : `camera_offset_parameter` le règle déjà, et deux moyens se contrediraient.

### D2. Quand la valeur est lue

Une fois au début de chaque pas, par émetteur, dans les valeurs compilées du module. La boucle par particule ne connaît pas les paramètres. Un réglage de naissance agit donc sur les particules qui naissent ensuite ; un réglage de mise à jour agit sur toutes, dès le pas suivant. Une particule déjà née ne change pas de taille de départ.

Même graine, mêmes valeurs aux mêmes pas : mêmes particules. Changer une valeur ne tire rien au sort, mais changer une densité change le nombre de naissances, donc la suite des tirages. De même, une plage dont une valeur rend les deux bornes égales ne tire plus : les tirages suivants de l'émetteur se décalent. Les particules restent reproductibles, sans être les mêmes tirage pour tirage.

### D3. D'où vient la valeur

| Source | Règle |
| --- | --- |
| L'effet | `default` |
| L'entité | `parameters` du composant, clé facultative ; remplace le défaut au chargement |
| Le jeu | `SetParameter(name, value)` pour les trois types, `ResetParameter(name)`, `TryGetParameter` |
| Un `.vfx` | `parameters` de l'élément `particles`, donné à la construction de l'effet |
| Une cutscene | l'action `SetParticleParameter`, ou `PlayEffect` à travers le `.vfx` |

La dernière écriture gagne. `ResetParameter` rend la valeur de l'entité, sinon le défaut. `Restart` garde les valeurs ; un rechargement de l'asset garde celles dont le nom et le type existent encore. Elles ne sont jamais écrites dans l'asset.

`SetParameter` rend `false` pour un nom inconnu ou un autre type, sans journal à chaque image. Il n'alloue rien. Une valeur non finie lève une exception.

Une entité qui nomme un paramètre disparu garde la ligne dans son fichier et donne un avertissement au chargement.

### D4. Le lien avec `.vfx`

Un `.vfx` n'a que des nombres. Chaque paramètre de particules reçoit une constante, ou un nom de paramètre de l'effet. Pour un vecteur ou une couleur, on donne un nom par composante, comme `offset_scale` le fait déjà.

```json
{ "type": "particles", "particle": "…",
  "parameters": { "density": { "parameter": "power" }, "push": { "parameters": ["wind_x", "", "wind_z"] } } }
```

Un nom vide laisse la composante à sa valeur par défaut. Un paramètre absent du `.particle`, ou d'un autre type, empêche l'effet de démarrer avec une erreur, comme les autres erreurs d'un `.vfx`. Le lien est lu au départ de l'effet, comme tous les paramètres d'un `.vfx`.

### D5. L'action de cutscene

`SetParticleParameter` : `entity`, `parameter`, `value`, `duration` (secondes, 0 par défaut), `wait`. Elle règle un paramètre de type nombre, de la valeur présente à `value` selon le temps écoulé. Un jeu passe une cutscene en arrêtant sa lecture : toute fin de lecture (terminée, arrêtée, échouée, remplacée) donne aussitôt `value` à un changement commencé ; une action pas encore atteinte n'est pas appliquée. L'éditeur avertit, sans bloquer, d'une action non attendue dont la durée dépasse la fin de la séquence ; il se tait quand cette fin ne se connaît pas avant de jouer, ou quand une action suivante reprend le même paramètre de la même entité. L'entité doit avoir un seul composant de particules ; sinon l'action échoue avec un message. La valeur reste après la cutscene, comme pour les autres actions qui règlent une entité.

### D6. Ce qui change pour un convertisseur

| Point | Changement |
| --- | --- |
| `.particle` | Version N + 1, `parameters` et `bindings` facultatifs. Écrite seulement si un paramètre existe ; sinon N. Aucune valeur par défaut ne change. |
| `.vfx` | Version 18, écrite seulement si un élément `particles` a `parameters`. Les fichiers actuels ne changent pas. |
| `camera_offset_parameter` | Inchangé. |
| Composant d'entité | Clé `parameters` facultative, écrite seulement si elle a une valeur. |
| Cutscene | Une action de plus ; les fichiers actuels ne changent pas. |

### D7. Runtime et éditeur

Lecture et calcul dans `CasaEngine` ; écriture et édition dans `CasaEngine.EditorServices` et `CasaEngine.Editor`. Dans l'Inspector de l'effet, une catégorie **Parameters** et, sur chaque réglage qui l'accepte, le choix du paramètre, avec le libellé « Multiply by parameter » qui existe déjà. Renommer un paramètre met à jour les liens de l'effet dans la même annulation. Retirer un paramètre lié est refusé, avec la liste de ses liens.

Les valeurs d'essai de l'aperçu sont un état de la vue : ni enregistrées ni annulables.

## Risks / Trade-offs

- **Renommer un paramètre** casse les entités, `.vfx` et jeux qui le nomment → l'éditeur prévient et le chargement le signale.
- **Limites d'affichage** : elles sont mesurées à chaque pas sur les particules vivantes, donc elles suivent une valeur changée.
- **Horloge de rendu** (ADR-0378) : une valeur changée entre deux images agit au pas suivant, pas sur l'état en cours de dessin.

## Migration Plan

Clés ajoutées seulement. Une clé dans une version plus ancienne est refusée avec son chemin.

## Open Questions

Dans `tasks.md`, « Points ouverts ».
