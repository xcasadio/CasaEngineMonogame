# Design

## Context

Voir `proposal.md` et `specs/effect-element-path/spec.md`. Décision enregistrée dans l'ADR-0411.

## Goals / Non-Goals

**Goals** : un trajet écrit dans l'effet, juste quand les deux bouts bougent, rejouable à l'identique.

**Non-Goals** : une simulation de vol ; un pilotage par la physique.

## Decisions

1. **La seconde ancre est au niveau de l'élément**, sous le nom `end_anchor`, et non dans `path`. Un trajet et un faisceau ont tous deux un début et une fin ; un seul nom, un seul lecteur. `anchor` absente prend celle de l'action, comme aujourd'hui.
2. **Position.** `P = A + (B − A) × p + décalages`, A et B étant les deux ancres à l'instant courant, offsets et `ground_height` compris. Chaque ancre suit son `follow` : `true` suit une cible mobile, `false` fige le point au départ de l'élément. La piste `position` s'ajoute ensuite, dans les axes de la première ancre.
3. **Avance p**, une seule source :
   - `path_progress`, une piste de nombre : clés, lois, `scale_by`, timeline. Une clé unique à 0,5 tient l'élément **au milieu** de deux mains. Une valeur au-delà de 1 dépasse l'arrivée ;
   - `path.speed`, en m/s : la durée est la distance au départ divisée par la vitesse, puis p avance linéairement ;
   - sinon, de 0 à 1 du début à la fin de l'élément.
   - *Vitesse et cible mobile :* la durée est fixée au départ, donc l'arrivée est toujours atteinte à l'heure dite. *Alternative :* intégrer la vitesse à chaque pas. *Rejetée :* une cible qui fuit ne serait jamais atteinte et l'heure d'arrivée ne serait pas connue. L'arc et l'onde n'entrent pas dans la distance.
4. **`at_arrival`** : `hold` (défaut) tient l'élément à l'arrivée jusqu'à sa fin ; `end` le termine au premier pas où p atteint 1. `end_seconds` reste la limite.
5. **Repère du chemin** : avant = de A vers B ; côté = avant × haut du monde, à droite en regardant l'arrivée ; haut = côté × avant. « Haut du monde » est celui que l'effet lit déjà (`CutsceneActionCoroutineFactory.ResolveUp`) : un monde Z en haut a ses arcs selon Z. À la verticale, ou si A et B sont confondus, le dernier repère valide est gardé ; sans repère, c'est celui du monde, l'avant étant −Z (`Vector3.Forward`).
6. **`arc`** : `side` et `up`, en mètres, au milieu du chemin, multipliés par `4p(1 − p)`. Nul aux deux bouts.
7. **`wave`** : `side` et `up` en mètres, `frequency_hz`, `phase_degrees`, multipliés par `sin(2π(âge × fréquence) + phase)`. `taper` (faux par défaut) multiplie par `4p(1 − p)`, pour partir et arriver exactement sur les ancres. `side` et `up` partagent la fréquence et la phase : l'onde est toujours un segment, droit ou oblique. Une hélice ou un huit s'écrit avec la piste `position`, par clés.
8. **`scale_by`** sur `arc` et sur `wave` : un paramètre de lecture, pour donner une courbe différente à chaque projectile sans dupliquer l'effet.
9. **`orient`** : `none` (défaut) ou `along`. En `along`, l'avant du modèle (`Vector3.Forward`, −Z) suit la tangente du chemin, arc compris et onde exclue, le haut restant proche de celui du monde. C'est la convention de `mesh_alignment: velocity` des particules en maillage. La rotation propre s'applique d'abord. Refusé avec `inherit_bone_rotation` et avec `facing`.
10. **Refusé sur `end_anchor`** : `inherit_bone_rotation` (une seule orientation) et `bone_walk` (un tirage par élément). Une ancre `camera` est refusée aux deux bouts d'un trajet : elle n'a pas de position dans le monde. L'ancre `anchor` peut venir de l'action `PlayEffect`, que la validation de l'asset ne voit pas : les mêmes refus sont donc faits aussi au lancement, avec un message qui nomme l'élément.
11. **Horloge.** L'élément prend l'horloge de rendu commune à ses deux ancres ; si elles diffèrent, celle du directeur, avec l'avertissement qui existe pour plusieurs cibles. Entre deux pas, la racine est interpolée en ligne droite.
12. **Ancre perdue** : le dernier point lu est gardé, avec un avertissement, comme aujourd'hui. Une cible détruite n'arrête pas le projectile. Une ancre illisible **dès le départ** n'a pas de dernier point : l'élément n'est ni montré ni avancé tant que les deux ancres n'ont pas été lues une fois, comme avec `velocity_frame`. La durée d'une vitesse est fixée à ce premier pas lisible.
13. **Particules.** La racine de l'émetteur suit le chemin. En simulation `World`, les particules restent en arrière et forment un sillage ; en `Local`, elles voyagent avec lui.
14. **Aperçu.** `Preview end entity` et `Preview end distance` (3 m par défaut, devant la première entité) placent une seconde entité non enregistrée. Les rôles cités **seulement** par un `end_anchor` lui sont liés. Le chemin de l'élément choisi est dessiné dans la fenêtre. Le `beam` en profite.
15. **Dernière image d'un trajet.** La fin d'un élément est exclusive : le pas de fin ne calcule normalement plus rien, et un trajet s'arrêterait un pas avant sa cible. Au pas de fin d'un élément qui a un trajet, la racine est donc d'abord écrite à p évalué à cet instant (1 par défaut), **puis** la fin est marquée. Sur une horloge de rendu, l'élément glisse jusqu'à la cible pendant le dernier intervalle. Cela vaut pour la fin de vie de l'élément, pour la fin de l'effet et pour `at_arrival: end`. Rien d'autre n'est évalué au pas de fin.
    - *Limite :* sans horloge de rendu, l'élément disparaît au pas de fin et sa dernière image reste avant la cible. Pour voir l'arrivée, on garde `at_arrival: hold` avec une fin plus tardive, ou une dernière clé de `path_progress` avant la fin.

## Risks / Trade-offs

- **Distance nulle** : avec `speed`, l'arrivée est immédiate ; aucune division par zéro.
- **Chemin vertical** : le côté change de sens si l'axe passe de l'autre côté de la verticale. Le repère gardé évite les valeurs non finies, pas ce retournement ; limite écrite.
- **Pas grossiers** : à 15 pas par seconde, un arc rapide se dessine en segments droits.
- **Émission en `World`** : à vérifier par la tâche 1.3, les naissances d'un même pas peuvent partir du même point ; un projectile rapide aurait alors un sillage en paquets. Si c'est le cas, la documentation le dit et rien d'autre ne change.

## Migration Plan

Additif : clés nouvelles, refusées dans une version inférieure à 12.
