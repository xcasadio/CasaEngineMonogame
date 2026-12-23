# Design

## Context

Voir `proposal.md` et les trois specs. Décision enregistrée dans l'ADR-0409, qui amende l'ADR-0380 sur trois points : ancre complète ou élément suivi, largeur propre (face à la caméra ou selon un axe), mélange soustractif.

## Goals / Non-Goals

**Goals** : une seule géométrie de ruban pour les particules et les effets ; un ruban continu, qui tient au dessin de ce qu'il suit ; un coût borné et connu à la construction.

**Non-Goals** : une nouvelle couche de rendu ; un changement du `trail` en bande.

## Decisions

### Panneau étiré

1. **Loi.** La longueur vaut `taille Y × length_scale + vitesse × speed_scale`, la largeur `taille X`. `speed_scale` est en secondes : à 10 m/s, 0,05 ajoute 0,5 m. Par défaut, `length_scale` vaut 1 et `speed_scale` 0.
2. **Axe.** L'axe long est la direction du déplacement réel de la particule, orbite et radiale comprises ; l'axe large est perpendiculaire à l'axe long et au regard. Sans déplacement, la dernière direction connue est gardée ; à la naissance, c'est celle de la vitesse, sinon celle de l'émission : un trait immobile rayonne donc depuis la forme de l'émetteur. Vu dans l'axe, le panneau redevient un panneau normal, sans valeur non finie.
3. **Repère.** En simulation `Local`, seul le déplacement dans l'émetteur compte, pas celui de l'émetteur. Le pivot du panneau (ADR-0375) reste valable : (0 ; 0,5) met l'avant du panneau sur la particule. La rotation dans le plan de l'écran est ignorée dans ce mode.
4. **Dégradé et stockage.** `stretch_front_color` et `stretch_back_color` (blanc par défaut) multiplient la couleur de la particule à l'avant et à l'arrière ; les coins l'interpolent. Un dégradé à plus de deux couleurs s'écrit dans la texture. La direction et la vitesse du dernier pas sont celles d'`add-mesh-particle-rotation` ; au pas d'un rebond, c'est la vitesse sortante. Le panneau passe par un quad explicite, ce qui laisse le paquet à sa taille.

### Ruban de particule

5. **Module `trail` de l'émetteur**, absent par défaut :

   | Clé | Sens | Défaut |
   |---|---|---|
   | `lifetime_seconds` | durée d'un point du ruban | obligatoire, > 0 |
   | `min_vertex_distance` | distance minimale entre deux points, en mètres | 0,05 |
   | `max_points` | points par ruban, 2 à 256 | 16 |
   | `width` | largeur, en mètres | obligatoire, > 0 |
   | `width_over_trail`, `color_over_trail` | courbe et dégradé, de la tête à la queue | 1, blanc |
   | `texture_asset_id`, `texture_mode` | texture ; `stretch` ou `repeat_per_segment` | blanc, `stretch` |
   | `alignment`, `width_axis` | largeur face à la `camera`, ou selon un `axis` de l'émetteur | `camera` |
   | `jitter`, `jitter_interval_seconds` | écart latéral maximal de chaque point, en mètres ; durée avant un nouveau tirage, 0 = jamais | 0, 0 |
   | `inherit_particle_color` | multiplie par la couleur et l'intensité de la particule | vrai |
   | `die_with_particle` | le ruban disparaît avec sa particule | vrai |
   | `draw_particle` | dessine aussi la particule | vrai |

6. **Tête et queue.** La tête est toujours sur la particule : un point « vivant » suit la particule, puis se fige à `min_vertex_distance`. La queue est coupée exactement à `lifetime_seconds`, par interpolation dans le dernier segment. Un ruban ne saute donc pas quand un point naît ou meurt.
   - Quand `max_points` est atteint, le plus vieux point est retiré : le ruban raccourcit. L'éditeur le signale.
7. **Position le long du ruban = âge du point / durée.** C'est la loi du `trail` existant (`age_color`).
   - *Différence assumée :* Unity mesure la largeur le long de la longueur. À vitesse constante, c'est la même chose.
8. **Rubans et particules ont des places séparées.** Avec `die_with_particle` faux, un ruban survit à sa particule ; l'émetteur réserve alors deux rubans par particule possible, et le plus ancien ruban qui s'efface est abandonné si tout est pris. L'émetteur reste vivant tant qu'un ruban se voit, et ses limites englobent les rubans.
9. **Budget.** `rubans × max_points` est limité à 65 536 par émetteur, à la validation, avec le calcul dans le message. Tout est alloué à la construction.
10. **Repère.** Les points suivent l'espace de simulation : `Local`, le ruban suit l'émetteur ; `World`, il reste sur place, et un décalage d'origine le déplace avec les particules.
11. **Horloge.** L'instantané de dessin copie les points vivants : le ruban est dessiné au pas de ses particules, comme elles (ADR-0378). Pause et retour arrière suivent.

### Dessin commun

12. **Géométrie partagée.** Une fonction pure reçoit des points, des largeurs et la position de la caméra. Le côté d'un point est `normalize(tangente × regard)` face à la caméra, la tangente étant celle des deux segments voisins, ou l'axe donné ; deux segments partagent donc leurs coins. Un point sans côté prend celui du voisin.
    - **Gigue** : chaque point est déplacé le long de son côté, d'un écart calculé à partir de la graine, du numéro du point et du numéro du tirage (`floor(âge / intervalle)`). Rien n'est stocké, et un retour arrière redonne le même ruban. La tête n'est jamais déplacée. `add-visual-effect-beam` réutilise cette fonction.
13. **Un paquet par ruban**, qui désigne une suite de quads explicites, au lieu d'un paquet par segment. Le tri reste proportionnel au nombre de rubans. La distance de tri est celle du milieu du ruban.
    - Le `trail` en bande garde un paquet par segment : son tri et ses pixels ne changent pas.
14. **Intensité HDR** : un quad explicite suit le facteur de son paquet, égal à 1 pour les rubans existants.

### Élément `trail` d'un `.vfx`

15. **`mode`** : `band` (actuel, par défaut, non écrit) ou `line`. Le second prend `width`, `width_over_trail`, `min_vertex_distance`, `alignment`, `width_axis`, `jitter` et `jitter_interval_seconds`, comme le module d'un émetteur, et refuse `base` et `tip`. `width_axis` est dans les axes de ce que le ruban suit, sans l'échelle. `segment_lifetime_seconds`, `max_samples`, texture, mélange, `age_color` et pistes sont communs.
16. **Source** : une ancre complète, comme celle d'un `mesh` (`follow: false` est refusé : rien ne bougerait), ou `source_element`, le nom d'un autre élément du même effet.
    - Le nom doit désigner exactement un élément, qui n'est ni le `trail` lui-même, ni un autre `trail`, ni un `bound_meshes`.
    - Pour un élément `particles`, c'est la racine de l'élément qui est suivie ; un ruban par particule est le module `trail` de l'émetteur.
    - Dans l'éditeur, renommer l'élément suivi met à jour la référence dans la même entrée d'annulation ; le supprimer laisse une erreur de validation visible.
17. **Ordre et horloge.** Les éléments suivis sont mis à jour avant les rubans, dans le même pas. Un ruban est dessiné sur l'horloge de ce qu'il suit. Sa tête est placée à la position **dessinée**, interpolée, de l'élément suivi : sans cela, un vide d'un pas s'ouvrirait entre l'objet et son ruban.
18. **Fin.** Quand l'élément suivi se termine ou devient invisible, le ruban ne reçoit plus de point et s'efface sur sa durée, tant que l'élément `trail` est actif.
19. **Décalage d'origine.** Les points d'un `trail` sont déplacés avec le groupe de l'entité, dans les deux modes, si le test de la tâche 3.1 confirme le défaut.

## Risks / Trade-offs

- **Virage serré** : sans subdivision, un ruban large se plisse. On réduit `min_vertex_distance`.
- **Tri d'un ruban entier** : deux rubans qui se croisent ne se trient pas segment par segment. Sans effet en additif ou en soustractif sur la cible HDR ; visible en alpha.
- **Taille du changement** : trois parties livrables séparément. Les parties 1 et 2 peuvent être fusionnées sans la 3.
- **Conflits** avec l'autre chantier des effets : limités à la partie 3 (voir `proposal.md`, « Coordination »).

## Migration Plan

Additif. Les clés nouvelles dans une version plus ancienne sont refusées avec leur chemin ; les fichiers existants gardent leur version et leurs octets.
