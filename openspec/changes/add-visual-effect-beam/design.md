# Design

## Context

Voir `proposal.md` et `specs/visual-effect-beams/spec.md`. Décision enregistrée dans l'ADR-0416.

## Goals / Non-Goals

**Goals** : un faisceau qui tient à ses deux bouts, vif ou fluide, différent à chaque lancer si on le demande, et toujours rejouable à l'identique avec sa graine.

**Non-Goals** : une simulation de la foudre.

## Comparaison

Pages lues le 2026-12-25. « Rien vu » veut dire : rien dans les pages citées.

| Besoin | Unity | Unreal (Niagara) | Godot | Ici |
|---|---|---|---|---|
| Ruban entre deux points | [Line Renderer](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/LineRenderer.html) : positions données par script, face à la caméra ou à un axe | [`Beam Emitter Setup`](https://dev.epicgames.com/documentation/en-us/unreal-engine/how-to-create-a-beam-effect-in-niagara-for-unreal-engine) : `Beam Start`, `Beam End` | rien vu en 3D ; [`Line2D`](https://docs.godotengine.org/en/stable/classes/class_line2d.html) en 2D | `anchor`, `end_anchor` |
| Largeur et couleur le long | `widthCurve`, `colorGradient` | module `Beam Width`, `Float from Curve` | `width_curve`, `gradient` de `Line2D` ; courbe de [`RibbonTrailMesh`](https://docs.godotengine.org/en/stable/classes/class_ribbontrailmesh.html) | `width_over_length`, `color_over_length` |
| Forme qui saute | script | `Jitter Position` : `Jitter Amount`, `Jitter Delay` | rien vu | `jitter`, `jitter_interval_seconds` |
| Bruit continu | [module Noise](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysNoiseModule.html) : `Scroll Speed` déplace le champ ; blocs de bruit de [VFX Graph](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/Block-Turbulence.html) | rien vu dans la page du faisceau | rien vu | `jitter_smooth`, `jitter_scroll_speed` |
| Texture par segment | [`RepeatPerSegment`](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/LineTextureMode.html) ; case ou ligne au hasard, par particule ([Texture Sheet Animation](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysTexSheetAnimModule.html)) | [Ribbon Renderer](https://dev.epicgames.com/documentation/en-us/unreal-engine/render-module-reference-for-niagara-effects-in-unreal-engine) : `UV0 Tiling Distance` | `LINE_TEXTURE_TILE` | `texture_mode`, `texture_cells` |
| Dessin progressif | script qui place les points | déplacer `Beam End` | rien vu | piste `visible_length` |
| Différent à chaque lancer | [`Auto Random Seed`](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysMainModule.html), [`resetSeedOnPlay`](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/VFX.VisualEffect-resetSeedOnPlay.html) | non vérifié | [`use_fixed_seed`](https://docs.godotengine.org/en/stable/classes/class_gpuparticles3d.html), faux par défaut | `random_seed` |

La piste `visible_length` et la case tirée par segment n'ont pas d'équivalent direct dans ces pages. La première remplace un script que tout jeu devrait réécrire ; la seconde compose deux réglages courants, « une fois par segment » et « case au hasard ».

## Decisions

1. **Un type d'élément, pas un mode de `trail`.** Un `trail` relie le passé d'un point ; un `beam` relie deux points au même instant. Il n'a ni durée de segment ni échantillon.

2. **Deux ancres complètes**, `anchor` et `end_anchor`. Elles peuvent désigner deux os d'une même entité, deux entités ou un point fixe. Les règles sont celles d'ADR-0411 :
   - sans `anchor`, l'élément prend l'ancre du lancement ; `end_anchor` est obligatoire ;
   - `camera` est refusée aux deux bouts, faute de position dans le monde ; `bone_walk` est refusée au second bout ; `inherit_bone_rotation` est refusée aux deux bouts, car un faisceau n'a pas d'orientation propre ;
   - tant qu'un bout n'a jamais été lu, le faisceau attend, caché ; un bout perdu ensuite garde sa dernière place, avec un seul avertissement.
   - *Changement par rapport à la première version du plan*, qui cachait le faisceau : un éclair qui tue sa cible disparaîtrait à l'impact, et les autres éléments gardent déjà leur place.

3. **Points et repère.** `segments` (1 à 64, 16 par défaut) découpe la ligne en parts égales. `jitter` écarte chaque point intérieur, d'au plus sa valeur en mètres, dans le plan perpendiculaire à la ligne. Les deux bouts ne bougent jamais.
   - Les axes de ce plan viennent de la plus petite rotation qui amène le bas du monde sur la direction du faisceau. Ils existent pour toute direction, éclair vertical compris, et ne dépendent que des deux bouts.

4. **Forme dans le temps.** L'écart d'un point est une fonction pure de la graine, du numéro de l'élément, du point et de l'âge de l'élément. Rien n'est stocké : pause et retour arrière redonnent la même image. `RibbonGeometry.GetJitter` et `GetJitterDraw` sont réutilisées.
   - `jitter_interval_seconds` : temps entre deux formes ; 0, le défaut, garde la même forme.
   - `jitter_smooth` faux, le défaut : toute la forme saute au même instant, comme `Jitter Delay`.
   - `jitter_smooth` vrai : chaque point passe d'un tirage au suivant selon `3t² − 2t³`. Chaque point a sa phase, tirée de la graine : sans elle, tous les points s'arrêteraient ensemble à chaque intervalle, et l'œil verrait un battement. L'écart ne dépasse jamais `jitter`.
   - `jitter_scroll_speed` : longueurs de faisceau par seconde, 0 par défaut, négatif vers le premier bout. À 1, un pli va d'un bout à l'autre en une seconde. C'est le frémissement qui descend le ruban ; un bruit qui change sur place ne voyage pas.
   - Quand la forme défile, les points eux-mêmes avancent le long de la ligne et gardent leur écart : les plis restent nets, sans amplitude qui pulse. Un point entre par un bout et sort par l'autre, son écart étant réduit à 0 sur le premier et le dernier segment. Sans défilement, cette réduction vaut 1 à tous les points intérieurs.
   - Les trois réglages se combinent. Avec `jitter` ou l'intervalle à 0, `jitter_smooth` n'a pas d'effet et n'est pas une erreur.

5. **Longueur visible.** La piste `visible_length`, de 0 à 1, coupe le faisceau exactement à cette part de sa longueur, dans un segment s'il le faut. Sans piste, il est entier. Largeur, couleur et texture restent celles du faisceau entier : elles se découvrent, elles ne glissent pas.
   - **Un second point d'attache qui suit un trajet ne suffit pas.** Points, branches et texture sont placés en parts de la longueur : si le second bout avançait, la forme entière s'étirerait, avec toutes ses branches dès le départ. Le résultat n'est bon que pour un rayon droit sans texture. De plus, une ancre ne sait suivre ni un trajet ni un autre élément.
   - *Alternative écartée* : réutiliser `path_progress`. Sans cette piste, un élément en trajet avance tout seul de 0 à 1 pendant sa vie, alors qu'un faisceau doit être entier. Un même nom aurait deux défauts opposés.

6. **Branches.** `branches` : `count` (1 à 8, obligatoire), `length` (`min` et `max`, en part de la longueur du faisceau, 0,2 et 0,4 par défaut), `angle_degrees` maximal avec la direction du faisceau (30), `segments` (1 à 64, 6 par défaut), `width_scale` (0,5). `segments` du faisceau doit valoir au moins 2.
   - Chaque branche part d'un point de la ligne dessinée, tiré entre le premier et le dernier point intérieurs, et s'amincit jusqu'à une largeur nulle. Elle prend la couleur du faisceau à son départ.
   - Départ, longueur et direction suivent la même loi que les points : ils sautent avec la forme, ou passent en douceur. La branche a la même gigue et le même défilement, à l'échelle de sa longueur.
   - Une branche n'apparaît qu'une fois son départ découvert, puis pousse à mesure que la longueur visible avance. Toutes sont entières quand celle-ci vaut 1.

7. **Largeur.** Déjà couverte par `width` (mètres, obligatoire) et `width_over_length`, une courbe de 0 à 1 le long du faisceau. Aucun réglage n'est ajouté.

8. **Texture.** `texture` et `texture_mode`, `stretch` par défaut ou `repeat_per_segment`, comme un `trail`. Le tirage d'une case n'était pas couvert : `texture_cells` donne `columns`, `rows` et `interval_seconds`.
   - Chaque segment montre une case de l'atlas, tirée de la graine et du numéro du segment, puis tirée de nouveau à chaque `interval_seconds` ; 0, le défaut, la garde. Ce temps est séparé de celui de la forme : une image ne passe pas en douceur, et la forme peut le faire.
   - `texture_cells` demande une texture et `repeat_per_segment`. Avec un défilement, chaque segment emporte sa case.

9. **Mélange et pistes.** `blend` : `alpha`, `additive` ou `subtractive`. Pistes : `color`, `opacity`, `blend`, `visible` et `visible_length`. `color` peut dépasser 1, avec la loi HDR de l'ADR-0397 : un arc déclenche ainsi le bloom.

10. **Graine du lancer.** `random_seed`, à la racine du fichier, faux par défaut : vrai tire une graine neuve à chaque lancer qui n'en donne pas. Elle vaut pour tout l'effet, particules et tirages d'os compris. Dix lancers donnent donc dix éclairs, sans code de jeu.
    - Le paramètre `seed` du lancement l'emporte toujours, et `VisualEffectRuntime.Seed` donne la graine utilisée : un test ou une relecture rejoue le même éclair.
    - La source des graines est remplaçable sur le `CutsceneDirector`, comme `AudioService.VariationRandom`.
    - L'aperçu de l'éditeur garde la graine du fichier : reculer, relancer ou modifier un réglage montre le même éclair. Changer `seed` en montre un autre.
    - Dans un même effet, chaque élément mélange son numéro à la graine : dix `beam` d'un fichier sont dix éclairs différents.

11. **Horloge.** Sur une horloge de rendu, les deux bouts, l'âge et la longueur visible sont interpolés entre les deux derniers pas ; une clé `step` de `visible_length` saute. La forme est calculée à cet âge : elle reste fluide à 60 images par seconde avec une logique à 15 pas, et un saut tombe à son instant. `color`, `opacity`, `blend` et `visible` restent dessinés par pas, comme pour les autres éléments.
    - Le choix de l'horloge est celui d'ADR-0411 : l'horloge commune des deux ancres, sinon celle du directeur, avec un avertissement.
    - *Changement par rapport à la première version du plan*, qui donnait une horloge à chaque bout : les autres éléments à deux ancres n'en ont qu'une, et le cas demande deux entités posées par deux logiques différentes.

12. **Limites et culling.** La boîte du faisceau contient ses deux bouts, élargis de l'écart et de la demi-largeur maximale, puis de la longueur maximale des branches. Elle ne dépend pas de la forme du moment. Sur une horloge, l'élément tient la boîte de ses deux derniers pas, comme les autres.
    - Un décalage d'origine déplace les positions gardées par le composant (`OnEntityShifted`).

13. **Dessin et coût.** `RibbonGeometry.Orient` place les côtés face à la caméra. Un paquet pour le faisceau et ses branches, trié au milieu du faisceau. Quads réservés à la construction : `(segments + 1) + count × (segments de branche + 1)`, au plus 585. Le point de plus sert au défilement. Rien n'est alloué par pas ni par dessin. La tâche 1.3 mesure dix faisceaux de 16 segments à trois branches.

## Exemple

```json
{
    "random_seed": true,
    "elements": [
        {
            "type": "beam",
            "anchor": { "target": "$target", "offset": { "x": 0, "y": 12, "z": 0 } },
            "end_anchor": { "target": "$target" },
            "segments": 20,
            "width": 0.25,
            "jitter": 0.4,
            "jitter_interval_seconds": 0.15,
            "jitter_smooth": true,
            "jitter_scroll_speed": 1.5,
            "branches": { "count": 3 },
            "blend": "additive",
            "tracks": { "visible_length": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.3, "v": 1 } ] } }
        }
    ]
}
```

## Risks / Trade-offs

- **Longueur nulle** : les deux bouts confondus ne dessinent rien.
- **Faisceau vu de bout** : la géométrie commune évite les valeurs non finies, mais le faisceau devient très mince.
- **Faisceau exactement vers le haut** : c'est la seule direction où les axes de l'écart sont choisis arbitrairement. Un faisceau qui oscille autour d'elle peut tourner sur lui-même ; échanger ses deux bouts l'évite.
- **Pli serré** : les côtés d'un pli suivent la moyenne de ses deux segments, donc un ruban large s'y amincit. `segments` ou `jitter` plus petits le corrigent.
- **Cases d'atlas voisines** : le filtrage peut mêler le bord de deux cases, comme pour un flipbook. L'atlas prévoit une marge.
- **Bouts entre deux pas** : ils suivent une ligne droite entre deux pas, comme la racine d'un `mesh`. Une main qui tourne vite s'en écarte un peu.

## Migration Plan

Additif. `beam`, `visible_length` et `random_seed` demandent la version 13 ; dans une version plus ancienne, ils sont refusés avec leur chemin. Les fichiers existants gardent leur version et leurs octets.
