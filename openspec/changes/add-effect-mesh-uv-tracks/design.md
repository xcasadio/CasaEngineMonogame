# Design

> Règle de l'auteur : « Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Context

Voir `proposal.md` pour le besoin. État relevé dans le code (`b0c683740`) :

- `EffectTrack` a trois interpolations par piste, `Step`, `Linear` et `Ease`, et cinq sortes de valeur. Aucune n'a deux nombres. Le code lit une piste au temps de l'effet, ou à un pas entier d'une horloge de jeu, sans allouer.
- `VisualEffectProperties` est la table commune du sérialiseur, du validateur et du lecteur : nom, sorte, éléments permis.
- `IsAllowed` pour `mesh` accepte toute propriété sauf une liste d'exclusions, et `bound_meshes` fait de même. Une nouvelle propriété serait donc acceptée par `bound_meshes` si on ne l'exclut pas.
- `ApplyFlipbook` écrit l'échelle `(1 / colonnes, 1 / rangées)` et le décalage de la case. Son temps est l'âge de l'élément.
- `StaticModelEffectDraw.UvTransform` fait partie des valeurs que l'horloge de rendu garde avant et après chaque pas (ADR-0378, ADR-0384).
- Le matériau d'effet garde le `SamplerState` du matériau d'origine, donc son mode de répétition.
- Le sérialiseur écrit la plus petite version qui couvre les clés utilisées. La version actuelle est 10.
- L'inspecteur MGUI sait déjà éditer un `Vector2` (`InspectorEditorRegistry`).

## Goals / Non-Goals

**Goals:**

- Défilement continu et sauts à rythme libre, avec les pistes existantes.
- Une composition simple avec `flipbook`, sans exception.
- Format additif, sans allocation par pas.

**Non-Goals:**

- Une seconde manière d'animer des images à côté de `flipbook` et de ces pistes.
- Changer le shader, le matériau ou `flipbook`.

## Decisions

### 1. Deux pistes, `uv_offset` et `uv_scale`

Formule : `uv' = uv × uv_scale + uv_offset`, celle du shader, de l'ADR-0324 et de Godot (« This is multiplied by UV », « This amount will be added to UV »). L'origine est en haut à gauche de la texture, V vers le bas, comme `flipbook`. Une piste absente vaut l'identité : (1, 1) ou (0, 0).

Toute valeur finie est permise. Une échelle négative retourne l'image. `scale_by`, `min` et `max` s'appliquent à chaque axe, comme pour `position`.

Une valeur hors de 0 à 1 répète ou étire le bord selon le matériau du modèle. Un défilement sans fin demande donc un matériau en `Wrap`.

- *Écarté : une seule piste à quatre nombres.* Un défilement devrait répéter l'échelle dans chaque clé.
- *Écarté : une vitesse de défilement.* Une piste linéaire à deux clés donne déjà une vitesse constante, exacte à chaque instant.

### 2. Le saut utilise l'interpolation `step` existante

Avec `"interpolation": "step"`, la valeur d'une clé tient jusqu'à la suivante. Les clés ont des instants libres : le rythme est variable sans rien ajouter. C'est l'équivalent de la tangente « Constant » d'[Unity](https://docs.unity3d.com/Manual/EditingCurves.html) (« retains a constant value between two keys ») et d'[Unreal](https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-curve-editor-in-unreal-engine), et d'[`INTERPOLATION_NEAREST`](https://docs.godotengine.org/en/stable/classes/class_animation.html) de Godot.

Exemple, une planche de 4 × 2 cases, avec trois images de durées différentes :

```json
"uv_scale":  { "keys": [ { "t": 0, "v": { "x": 0.25, "y": 0.5 } } ] },
"uv_offset": { "interpolation": "step", "keys": [
  { "t": 0,   "v": { "x": 0,    "y": 0 } },
  { "t": 0.1, "v": { "x": 0.25, "y": 0 } },
  { "t": 0.5, "v": { "x": 0,    "y": 0.5 } } ] }
```

L'interpolation reste celle de toute la piste. Une piste linéaire qui doit aussi sauter reçoit deux clés très proches, l'ancienne valeur puis la nouvelle. Une image qui tombe entre les deux verrait une valeur intermédiaire ; sur une horloge à pas, il suffit de placer la première clé juste avant le pas, à plus d'un millionième de seconde.

- *Écarté ici : une interpolation par clé.* Elle toucherait toutes les pistes et tous les fichiers d'effet. Elle mérite son propre changement si le besoin est mesuré.
- *Écarté : une piste de numéro de case.* Elle dépendrait de `flipbook` et ferait double emploi.

### 3. Avec `flipbook`, les pistes agissent dans la case

L'ordre est : pistes, puis case. Pour une case d'échelle `c` et de décalage `d` :

```text
échelle finale  = c × uv_scale
décalage final  = d + c × uv_offset
```

`uv_offset` vaut donc une fraction de case, quel que soit le nombre de cases. C'est l'ordre du shader standard de Godot : `UV = UV * uv1_scale.xy + uv1_offset.xy`, puis `UV /= vec2(h_frames, v_frames)` et l'ajout de la case ([`material.cpp`, 4.5](https://github.com/godotengine/godot/blob/4.5-stable/scene/resources/material.cpp)). Dans Unity, le nœud [Flipbook](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Flipbook-Node.html) agit aussi sur « the UVs supplied to input UV », donc sur des coordonnées déjà transformées si on les lui donne.

Limite : si le résultat des pistes sort de 0 à 1, on voit la case voisine, car la répétition vaut pour la texture entière. La documentation le dira ; le validateur ne le refuse pas, car des bords transparents peuvent le rendre voulu.

Les deux horloges restent différentes : `flipbook` compte depuis l'activation de l'élément, une piste compte depuis le début de l'effet, comme toutes les pistes.

- *Écarté : refuser les deux ensemble.* Ce serait une exception, et un zoom ou un petit mouvement dans une case animée est légitime.
- *Écarté : case d'abord, pistes ensuite.* Le décalage dépendrait de la taille de la planche.

### 4. Une sorte de piste `Vector2`

`EffectTrackKind.Vector2` est ajoutée en dernier dans l'énumération. Le fichier l'écrit `{ "x", "y" }`. Les bornes et le paramètre ne touchent que X et Y.

- *Écarté : réutiliser `Vector3` en ignorant Z.* Un nombre sans effet apparaîtrait dans le fichier et l'éditeur.

### 5. Lecteur et horloge de rendu

Une méthode calcule `UvTransform` à chaque avance : case ou identité, puis pistes. Sans piste, elle ne change pas le calcul de `flipbook`, qui reste identique au bit près. Sans piste ni `flipbook`, rien n'est écrit.

Sur une horloge de rendu, la valeur est dessinée par pas, comme l'opacité et la couleur. Un défilement avance donc par paliers à la cadence des pas. L'interpoler casserait les sauts. Sur le temps du monde, le défilement suit chaque image.

### 6. Format en version 11

`UvTrackVersion = 11`, écrite seulement si `uv_offset` ou `uv_scale` existe. Sous une version plus ancienne, la clé est refusée avec « requires visual effect version 11 » et son chemin. Un autre changement en cours qui prendrait 11 obligerait à renuméroter à la fusion ; aucun des arbres `ce-union`, `ce-battle-plans`, `ce-cutscene-tracks` et `main` ne dépasse 10 le 2026-12-23.

### 7. Éditeur

- Les boutons « Animate uv_offset » et « Animate uv_scale » viennent de la table des propriétés. La première clé vaut l'identité.
- Une clé montre deux champs, X et Y, avec une aide qui rappelle la formule et l'effet de `flipbook`. Les valeurs sont arrondies à **six** décimales, et non quatre : 1/3 ou 1/12 à quatre décimales décalerait une grande planche.
- La frise, l'annulation et l'aperçu passent par le chemin commun des pistes.

### 8. Un ADR

Il enregistre les pistes, la composition, le saut et la version 11, et complète les ADR-0351 et ADR-0384. Statut `Proposed`, numéro provisoire : 0414 est le plus grand numéro de toutes les branches locales le 2026-12-23.

## Risks / Trade-offs

- **`bound_meshes` accepterait les pistes en silence** → exclusion explicite, et un test sur chaque type d'élément.
- **Débordement d'une case à l'autre avec un filtrage doux** → même limite que `flipbook` ; marge ou filtrage point, déjà documentés.
- **Précision d'un très long défilement** → les valeurs sont des nombres à simple précision ; l'effet a une durée finie, donc sans correction.
- **Beaucoup de clés** → le lecteur parcourt les clés dans l'ordre jusqu'au temps courant (`EffectTrack.EvaluateCore`), coût déjà présent pour toutes les pistes. À mesurer par le projet qui en écrirait des centaines.

## Migration Plan

Rien à migrer. Pour revenir en arrière, on annule les commits ; un fichier en version 11 ne se lit plus alors.

## Open Questions

Les trois questions de `proposal.md`, chacune avec une recommandation.
