# Design

## Context

Voir `proposal.md` et `specs/effect-mesh-morph/spec.md`. Décision enregistrée dans l'ADR-0410.

## Goals / Non-Goals

**Goals** : jouer toute déformation préparée dans un outil 3D standard ; supporter une centaine de formes ; un asset texte, lisible et modifiable.

**Non-Goals** : une simulation ; un nouveau shader.

## Decisions

### Cibles de morphing ou texture d'animation de sommets

1. **Cibles de morphing, mélangées sur le processeur.** Cas lourd de référence : 480 sommets, 100 formes, position et couleur.

   | | Cibles, processeur | Texture d'animation (VAT) |
   |---|---|---|
   | Temps processeur par image | 2,6 µs, plus un envoi de 17 Kio | presque nul |
   | Mémoire | 938 Kio (12 + 8 octets par sommet et par forme) | 563 Kio (`HalfVector4` + `Color`) |
   | DesktopGL | oui | **non** : `SupportsVertexTextures = false` |
   | Source | glTF standard, ouvert par tout outil 3D | texture illisible, faite pour un shader |
   | Poids libres, négatifs, plusieurs cibles | oui | non : une suite d'images seulement |

   Une VAT gagne quand des milliers de sommets sont joués par des dizaines d'instances. Ici, vingt maillages lourds en même temps coûtent environ 50 µs de mélange.
   - *Alternative :* cibles dans le shader de sommets. *Rejetée :* il faut choisir les cibles actives, changer le format des sommets et chaque shader, `SceneDepth.fx` compris, pour un gain de quelques microsecondes.
   - *Réouverture :* si une mesure sur une scène réelle dépasse 0,5 ms par image.
   - *Code existant.* `MorphClip`, `MorphChannelSampler` et `MorphVertexApplicator` servent les modèles à squelette (ADR-0026). Ils ne conviennent pas ici : l'échantillonneur alloue quand il boucle et ne connaît pas `STEP`, les cibles y sont des positions absolues sur `VertexPositionTextureNormalTangentWeights`. Un mélangeur distinct est écrit, avec ses propres données de clip ; le code existant ne change pas.
2. **Une suite d'images est un clip à deux poids.** La cible `i` vaut 1 à la clé `i` et 0 ailleurs ; entre deux clés, l'interpolation linéaire des poids est exactement celle des sommets. Aucun mode spécial.
3. **Une clé ne garde que ses poids non nuls**, dans le fichier comme en mémoire. Cent clés de cent poids tiennent en cent couples et non en dix mille nombres.

### Import

4. **Option du lecteur** `ReadMorphTargets`, fausse par défaut et activée par l'import, comme `ReadUnplacedMeshes`. Les autres lectures ne changent pas.
5. **Attributs lus** : `POSITION` et `COLOR_0`. `NORMAL` et `TANGENT` sont ignorés en silence, car un effet n'est pas éclairé. Une autre sémantique, `TEXCOORD_n` comprise, donne un avertissement par fichier.
6. **Animations de poids** : `LINEAR` et `STEP`. `CUBICSPLINE` est lu en linéaire avec l'avertissement existant. Le nom du clip est celui de l'animation, et `extras.duration_seconds` vaut comme pour les autres clips. Les noms de cibles viennent de `extras.targetNames`, sinon `target0`, `target1`…
7. **Classement.** Une animation qui n'a que des canaux `weights` ne fait plus un modèle à squelette. Un fichier avec un squelette ou une animation de nœuds reste importé comme aujourd'hui, et un avertissement dit que ses cibles ne sont pas lues. Un FBX est converti en glTF avant l'import : ses formes ne sont **pas garanties**, la source prise en charge est le glTF.
8. **Couleurs.** Le moteur garde des couleurs d'affichage sur 8 bits (ADR-0299). L'écart d'une cible est la différence entre deux couleurs converties. Une clé à un seul poids de 1 redonne donc exactement sa couleur ; entre deux clés, le mélange se fait en couleurs d'affichage, comme les pistes `color`.

### Format `.staticModel`

9. **Par maillage**, `morph.targets` : `name`, `vertices` (indices touchés, absent si tous), `positions` (écarts), `colors` (écarts entiers, de −255 à 255).
10. **Par modèle**, `morph_clips` : `name`, `duration_seconds`, `channels` (`nodes`, `interpolation`, `keys` de `{ "t", "w": { "indice": poids } }`). `nodes` donne les chemins des nœuds dessinés par le canal : l'import crée un nœud par primitive, et toutes suivent les mêmes poids. `morph_weights` d'un nœud garde les poids de repos du glTF.
11. **Une ligne de nombres par tableau.** Les écarts sont des chaînes de nombres séparés par des espaces.

    | Cas de référence | Fichier | Lecture |
    |---|---:|---:|
    | Tableaux JSON, écriture indentée du moteur | 5,1 Mio | 108 ms |
    | Lignes de nombres | 1,9 Mio | 22 ms |

    - *Alternative :* un bloc en base64. *Rejetée :* illisible et impossible à comparer entre deux versions.
12. Un nombre d'écarts faux, un indice hors limites, un nœud inconnu ou une valeur non finie font refuser le modèle avec leur chemin.

### Lecture

13. **`morph` d'un `mesh`** : `clip` (obligatoire), `speed` (> 0, 1 par défaut), `loop` (faux), `start_seconds` (0). Temps du clip = `start_seconds + âge × speed`. Sans boucle, la dernière forme est tenue ; une boucle utilise la durée du clip. Un clip absent du modèle empêche l'effet de partir, avec un message, comme un os absent.
14. **Une instance de maillage par élément.** À la construction, chaque maillage qui se déforme reçoit son tampon de sommets dynamique et partage tampon d'indices, matériaux et sous-maillages. Le moteur de rendu reçoit un `StaticModelMesh` ordinaire : il ne change pas. **La forme est déjà dans le tampon** : toute passe qui dessine `Mesh.VertexBuffer` montre la forme déformée, la couleur, la profondeur (`SceneDepthPass.cs:101`) et les ombres (`ShadowPass.cs:103`). `SceneDepth.fx` n'a donc rien à changer, et un maillage déformé et opaque du chantier des captures (`surface: opaque`) a la même géométrie dans les deux passes.
15. **Un mélange par image, pas par vue.** Le premier dessin de l'image mélange et envoie, seulement si les poids dessinés ont changé ; les autres vues relisent le tampon.
16. **Boîte.** Pour chaque clip, la boîte de l'union des formes à toutes ses clés est calculée à la première lecture, puis gardée avec le maillage. Elle contient toutes les formes intermédiaires, puisqu'elles sont des mélanges de deux clés voisines. Elle sert au tri, à l'élimination et au cadrage de l'éditeur.
17. **Horloge.** Sur une horloge de rendu, c'est le **temps du clip** qui est interpolé entre les deux derniers pas, puis le clip est évalué à ce temps. L'état d'un pas est donc un seul nombre, et les formes situées entre deux pas sont jouées, avec `speed: 2` par exemple. Pause, retour arrière et vitesse suivent l'horloge de l'effet.
    - *Boucle :* le temps gardé n'est pas replié ; il l'est à l'évaluation, après l'interpolation. Le pas qui boucle joue donc la fin du clip puis son début, sans mélanger la dernière forme et la première.
    - *`STEP` :* la clé change quand le temps dessiné l'atteint. Une clé posée sur un pas donne la même image que l'état par pas.
    - *Alternative :* garder les poids des deux pas et les mélanger. *Rejetée :* jusqu'à quatre cibles actives, des formes sautées et une boucle fausse.
18. **Chargement.** Le modèle est acquis de façon synchrone au départ de l'effet, comme aujourd'hui. Un gros modèle peut donc dépasser une image. La tâche 1.2 mesure le chargement complet ; la documentation dit comment un jeu garde le modèle chargé d'avance, en gardant une référence prise par `AssetContentManager.Acquire`.

### Éditeur

19. Le document d'un modèle liste ses clips (nom, durée, cibles, clés) en lecture seule : la source reste le glTF. L'inspecteur d'effet a un groupe « Morph » : liste des clips du modèle (« (none) » n'en joue aucun, « (missing) » marque un clip absent), puis vitesse, boucle et départ quand un clip est choisi. Changer de modèle garde la valeur et la signale.

## Risks / Trade-offs

- **Fichiers lourds** : environ 2 Mio et 22 ms pour le cas extrême ; une forme A vers B de 309 sommets tient en quelques dizaines de Kio.
- **Tampon dynamique partagé entre images** : un envoi avec `Discard` évite d'attendre la carte graphique. À mesurer dans la tâche 3.2.
- **Boucle** : la dernière forme saute à la première si elles diffèrent. Une boucle propre a des extrémités égales.
- **Modèle partagé** : deux éléments du même modèle ont deux tampons ; les données des cibles sont communes.

## Migration Plan

Additif. Un `.staticModel` sans cible garde ses octets. Un projet qui a déjà importé un glTF à poids seuls garde ses fichiers ; une nouvelle importation crée un `.staticModel` à côté.
