# Design

## Context

Le besoin : toutes les surfaces d'un groupe vont vers une couleur, d'une quantité de 0 à 1. La couleur peut changer pendant que la quantité reste à 1, une nouvelle cible peut arriver au milieu d'une rampe, et l'état d'origine revient toujours. Les faits lus sont dans `proposal.md`.

## Goals / Non-Goals

**Goals :** une teinte par groupe, statique et à squelette ; une remise en état sans code de jeu ; zéro coût quand rien n'est teinté ; zéro allocation par image et par pas.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Un marqueur nommé, pas une liste d'entités (ADR-0436 D1)

`RenderGroupComponent` porte `group` (texte). Pour un modèle, le groupe est celui du premier marqueur trouvé en remontant de son entité vers ses parents. Un marqueur de groupe vide exclut donc un enfant du groupe de son parent : c'est le seul moyen d'exclusion, et il suffit. Un second marqueur sur la même entité est ignoré avec un avertissement, comme pour `CameraOccluderComponent`.

Le système résout le groupe au dessin, par un dictionnaire entité vers marqueur, et seulement si au moins une contribution est vivante. Sans contribution, le coût est un test. `Entity.cs` ne change pas.

*Rejeté :* une liste de noms d'entités dans l'effet. Elle lierait chaque effet à une scène.

### 2. Des contributions, pas une sauvegarde (ADR-0436 D2)

Chaque source (élément d'effet, lecture de cutscene, code du jeu) possède une contribution `{groupe, couleur, quantité}` et une poignée. Retirer la poignée retire la contribution. Rien n'est sauvegardé ni réécrit, donc deux sources ne peuvent pas se voler l'état d'origine. Une poignée périmée est sans effet (numéro de génération). `World.Clear` retire tout.

Les contributions d'un groupe s'appliquent dans l'ordre de leur création. Avec `m` la couleur de modulation : `m = lerp(m, Ci, ai)`. La suite se réduit à un couple : `A = 1 − Π(1 − ai)` et `C = (Σ ai · Ci · Π(j>i)(1 − aj)) / A`. À `A = 0`, `C` vaut un et rien n'est teinté.

### 3. La loi d'ADR-0296 (ADR-0436 D3)

`texel × lerp(m, C, A)`, en couleurs d'affichage, avant `DecodeColor`. À `A = 1`, le résultat est `texel × C`, pas un aplat : une surface mate est noire si `C` est noir, et sa texture reste visible pour toute autre cible. C'est la loi d'ADR-0296, gardée telle quelle et écrite dans la documentation. L'alpha, la couverture, la profondeur et les ombres ne changent pas ; le brouillard s'applique après. `C` accepte une composante au-dessus de 1.

- **`UnlitTexture.fx`** : `m` est `TintColor.rgb`, dans `PS_Textured` et `PS_Colored`. Les techniques d'effet ne changent pas.
- **`LitForward.fx`** : `m` est la couleur de sommet, ou un sans elle. La teinte se calcule au sommet, avant `DecodeColor`, là où `Diffuse` reçoit cette couleur. Les pixel shaders ne changent pas. Une couleur au-dessus de 1 traverse l'interpolation sans être coupée (mesuré en tâche 1.4). `DiffuseColor` du matériau reste un facteur de la lumière, comme aujourd'hui : elle multiplie encore la cible. Les techniques à éclairage par sommet, qu'aucun matériau du moteur ne choisit, ne sont pas teintées.
- **`LitPbr.fx`** : `m` est `BaseColor × couleur de sommet`. La teinte est un terme correctif `A × texel × (C − m)` dans une fonction commune aux six pixel shaders, comme dans `skinEffect.fx`.
- **À squelette** : le composant compose sur le processeur sa teinte de base, d'abord, puis celle du groupe. Aucun changement de shader.

Une constante `GroupTint` (`float4` : cible, quantité), déclarée par `GroupTint.fxh`, est écrite juste avant un dessin teinté et remise à zéro juste après, comme le tramage d'ADR-0394 : un dessin sans teinte n'écrit rien, et une teinte ne passe jamais au dessin suivant du même effet, quel qu'en soit l'auteur. À `A = 0`, l'image est identique au bit près : là où la teinte ajouterait un calcul que la version d'aujourd'hui n'a pas (`pow(1, 2.2)` n'est pas toujours exact), le shader sélectionne la valeur d'origine.

Un shader de projet qui ne déclare pas `GroupTint` se dessine sans teinte, avec une note unique qui nomme le matériau. Un modèle dessiné par `StaticModelEffectDraw` n'est jamais teinté.

### 4. L'instanciation reste (ADR-0436 D4)

La teinte rejoint la clé des groupes instanciés, et `DrawInstancedGroup` écrit la constante. Un décor teinté d'une seule valeur garde donc ses lots. La valeur a une égalité typée, sans boxing.

Depuis le 2026-12-25, le rendu instancié est supprimé (ADR-0519) : il n'y a plus de groupes instanciés ni de lots, et cette section ne vaut plus.

### 5. Le temps de rendu (ADR-0436 D5)

Une contribution d'un directeur qui a une `RenderInterpolationClock` garde deux états, avant et après le dernier commit, et se dessine par pas, comme les valeurs de matériau d'ADR-0378. Son retrait à la fin normale attend que son dernier pas soit dessiné. À un arrêt, un échec, un remplacement ou `World.Clear`, il est immédiat. Sans horloge de rendu, la valeur logique est dessinée. En pause, rien n'avance.

### 6. L'élément `group_tint` (ADR-0436 D6)

```json
{
  "type": "group_tint",
  "start_seconds": 0.0,
  "end_seconds": 2.0,
  "group": "scenery",
  "tracks": {
    "tint_color": { "interpolation": "step", "keys": [ { "t": 0, "v": [0, 0, 0] }, { "t": 1.0, "v": [0.5, 0.1, 0.1] } ] },
    "tint_amount": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.3, "v": 1 }, { "t": 1.7, "v": 1 }, { "t": 2.0, "v": 0 } ] }
  }
}
```

`group` et les deux pistes sont obligatoires. L'élément n'a pas d'ancre et ne demande pas celle de l'action. Son temps de rendu est celui de l'horloge du directeur, pas celui d'une ancre (`VisualEffectRuntime.ResolveRenderClock` rend `null` sans ancre). Un fichier sans cet élément garde sa version et ses octets.

### 7. L'action `TintGroup` (ADR-0436 D7)

```json
{ "type": "TintGroup", "group": "scenery", "color": [0, 0, 0], "amount": 1.0, "seconds": 0.4 }
```

- `color` et `amount` sont optionnels, l'un des deux au moins est donné. Une valeur absente garde sa valeur courante.
- Une lecture a une seule contribution par groupe. L'action l'amène de sa valeur courante à la cible, donc une nouvelle cible au milieu d'une rampe ne saute pas.
- À la première action, la quantité part de 0 et la couleur prend sa cible aussitôt. Une première action sans `color` est refusée à l'exécution, avec une erreur qui nomme le groupe.
- `interpolation` vaut `linear` par défaut, ou `ease`. `seconds` à 0 pose la cible au même pas.
- L'action bloque pendant `seconds`, comme les gestes d'ADR-0303, avec le même contrat de pas.
- La prise de main se fait par propriété : une action plus récente sur le même groupe remplace seulement les propriétés qu'elle donne. L'ancienne finit sa durée et n'écrit plus celles-là. Changer la couleur ne fige donc pas une rampe de quantité en cours.
- La contribution reste jusqu'à la fin de la lecture, puis `RaiseEnded` la retire.

### 8. Éditeur et aperçu

Le composant passe par l'inspecteur générique. L'élément et l'action rejoignent les catalogues, les lignes de propriétés, les timelines et les commandes annulables existants. L'aperçu d'une cutscene joue dans un monde : ses marqueurs suffisent. L'aperçu d'un `.vfx` n'a que son modèle témoin : il gagne un sol témoin, membre du premier groupe que l'effet nomme, avec une case pour le cacher. Ce réglage reste à l'éditeur, hors de l'asset.

## Risks / Trade-offs

- **Budget de constantes en `ps_3_0`** : une constante de plus au sommet pour `LitForward`, au pixel pour les deux autres. La compilation des deux profils est la validation de 1.3, 1.4 et 1.5.
- **Neutre au bit près** : un test GPU compare l'image avant et après, en `Legacy` et en `LinearHdr`.
- **Un groupe que personne ne porte** : un avertissement par lecture ou par effet nomme le groupe ; la lecture continue.
- **Un effet sans horloge, face à des corps interpolés** : sa teinte paraît un pas avant eux, limite déjà décrite par ADR-0378.

## Migration Plan

Additif. Le numéro de version du `.vfx` suit l'ordre de fusion : 11 pour cette branche, les suivants pour les autres chantiers. Ordre de fusion : `chantier/world-attached-ui`, cette branche, `chantier/vfx-mesh-morph-and-paths`, `chantier/particle-forces-and-ribbons`, puis `chantier/effect-captures`, qui réutilise `RenderGroupComponent`.

## Open Questions

Aucune. Réponses du coordinateur (2026-12-24) :

- La version `.vfx` de cette branche est 11.
- La teinte n'éteint pas la lumière ajoutée (spéculaire, émission, réflexion). La règle d'ADR-0296 est gardée, et la documentation le dit.
- Les sous-modules MGUI et NvgSharp sont initialisés à l'exécution (tâche 1.1).
