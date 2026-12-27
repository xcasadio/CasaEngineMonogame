# Design

## Context

Voir `proposal.md` et `specs/particle-simulation/spec.md`. Prolonge l'ADR-0439 ; la décision sera l'ADR-0548. `Update(elapsed)` et `Step(stepsPerSecond)` passent tous deux par `Integrate` : la force y entre une seule fois.

## Goals / Non-Goals

**Goals** : une direction, une intensité, une courbe, un repère ; le même résultat à toute cadence ; aucun changement, au bit près, pour un émetteur sans cette force.

**Non-Goals** : corriger l'intégration de la gravité ; un vecteur avec une courbe par axe (deux forces `directional` le donnent).

## Decisions

1. **Un type, `directional`, et une seule clé nouvelle, `space`.**
   ```json
   { "type": "directional", "axis": [0, 0, -1], "space": "world", "strength": { "min": 4, "max": 6 },
     "over_lifetime": … }
   ```
   `axis` est la direction ; sa longueur ne compte pas et elle ne peut pas être nulle, comme pour les autres types. `space` vaut `local` par défaut et n'est pas écrit dans ce cas ; il reprend l'enum `ParticleSimulationSpace`. `center` et `from` n'ont pas de sens ici et sont refusés avec leur chemin ; `space` est refusé sur les autres types. Le nom n'est pas « constant », puisque l'intensité a une courbe.

2. **« Axes de l'émetteur » : ceux du pas en cours, pas ceux de la naissance.** C'est la règle de l'ADR-0439 pour les autres forces. Quand l'émetteur tourne, la force change de direction pour toutes ses particules, y compris celles qui vivent déjà.

   | Simulation | `space: local` | `space: world` |
   |---|---|---|
   | `World` | La direction tourne avec l'émetteur. La vitesse déjà acquise reste dans le monde : un jet se courbe. | Direction fixe dans le monde. |
   | `Local` | Direction fixe dans les axes des particules. Force, positions et vitesses tournent ensemble : le nuage est rigide avec l'émetteur. | La direction est ramenée à chaque pas dans les axes de l'émetteur : la poussée reste fixe dans le monde. La vitesse déjà acquise tourne avec l'émetteur, comme tout ce qui est `Local`. |

   En `World`, « tourner avec l'émetteur » reprend la rotation de l'émission : `WorldEmissionRotation` quand un `.vfx` la donne (os d'une ancre ou direction d'un chemin ; la rotation propre de l'élément n'y entre pas), sinon la matrice sans son échelle (`RotateWithoutScale`).

3. **Échelle et miroir d'un parent.**

   | Simulation | `space` | Échelle | Miroir |
   |---|---|---|---|
   | `World` | `local` | Ignorée : l'intensité reste en m/s² du monde. | La direction est reflétée. Exception : avec `WorldEmissionRotation`, qui est une rotation pure, elle ne l'est pas, comme la direction de naissance. |
   | `World` | `world` | Ignorée. | Ignoré. |
   | `Local` | `local` | S'applique au dessin, comme à toute la simulation : une échelle de 2 double l'accélération vue ; une échelle non uniforme incline la direction. | Reflétée au dessin. |
   | `Local` | `world` | Compensée. | Compensé. |

   Pour `Local` et `world`, la direction du monde est multipliée par l'inverse de la partie 3×3 de la matrice, **sans** être normalisée : au dessin, l'accélération vue est exactement celle écrite, en m/s², quels que soient l'échelle, le miroir et le cisaillement. Quand un axe a une échelle nulle, cet inverse n'existe pas et la force n'agit pas à ce pas.

   *Limite :* avec un parent d'échelle non uniforme et un enfant tourné, la matrice est cisaillée ; en `World` et `local`, la direction est alors légèrement inclinée, comme l'axe des autres forces.

4. **Indépendance de la cadence.** Sur un pas de durée `h`, avec `c` la courbe et `x` la position relative dans le pas (0 à 1) :
   - la vitesse gagne `intensité × h × moyenne(c)`, exacte : c'est ce que `GetAcceleration` donne déjà avec `FloatCurve.Average` ;
   - le déplacement semi-implicite dépasse le déplacement exact de `intensité × h² × moyenne(x · c)` ; ce terme est retiré de la position, multiplié par `velocity_over_lifetime` comme le reste du déplacement. Il se calcule exactement, puisque la courbe est linéaire par morceaux : une méthode de plus à côté de `Average`.

   Le résultat est exact pour un émetteur dont la rotation ne change pas, sans frein, sans amortissement et avec une courbe de vitesse constante. Sinon il converge avec la cadence, comme aujourd'hui : le frein, l'amortissement et la courbe de vitesse agissent une fois par pas, et la direction est lue une fois par pas. Avec un frein de 1, sous une force constante et sans vitesse de départ, la distance après 1 s est trop courte de 7,4 % à 15 pas par seconde et de 1,9 % à 60. La gravité du même émetteur garde son intégration ; une force `directional` en `world` la remplace quand il faut un résultat exact.

5. **Avec un sol, l'intégration de la gravité.** L'accélération entre dans le calcul du rebond comme `attraction` et `vortex`, sans la correction de position du point 4 : certaines branches du rebond ont déjà le déplacement exact, et un contact coupe le pas en deux. Le résultat converge donc avec la cadence, sans être exact, comme les rebonds sous gravité. Un sol demande la simulation `World` (`ParticleEmitterDefinition.cs:141`) : les cas `Local` ne se posent pas.

6. **Aléa.** Aucun mécanisme nouveau : la plage `strength` est tirée une fois par particule, après tous les tirages existants, et `min = max` ne tire rien. La direction n'est pas tirée.

7. **Version 10.** Un moteur à la version 8 refuserait ce type ; la version le dit dès l'en-tête. Elle est écrite seulement si un émetteur a une force `directional` : tout autre fichier garde sa version et ses octets. `directional` dans un fichier de version 8 ou moins est refusé avec son chemin. Prévue en version 9, elle passe à 10 le 2026-12-27 : une branche publiée, pas encore fusionnée, emploie la 9 pour une autre clé.

8. **Coût.** Le repère est calculé une fois par pas et par force ; par particule, une multiplication, une moyenne et un moment de courbe. Aucune allocation : les tableaux de `ParticleForceField` existent déjà. En `Local`, le placement n'a lieu que s'il y a une force `directional` en `world`.

9. **Éditeur.** Pour ce type, le groupe montre **Space**, **Direction**, l'intensité et la courbe, et cache **Center** et **From**. La flèche de l'aperçu part de l'origine de l'émetteur, dans la direction que la simulation utilise, et se retourne quand l'intensité moyenne est négative.

## Alternatives écartées

- **Une courbe et un repère sur `gravity`** : une seule poussée par émetteur, et le sens de `gravity` en `Local` devrait changer ou rester ambigu.
- **Garder l'erreur de position de la gravité** : plus simple, mais 33 cm d'écart à 15 pas/s sur l'exemple de `proposal.md`, alors que le résultat ne doit pas dépendre de la cadence.
- **Direction figée à la naissance** : contraire aux autres forces de la liste ; elle demanderait un vecteur par particule.

## Risks / Trade-offs

- Une même force donne une position légèrement différente avec et sans sol (décision 5) ; la documentation le dit.
- `add-particle-forces` n'est pas archivé : il doit l'être avant ce changement.

## Migration Plan

Additif. Les fichiers 1 à 8 se lisent et se réécrivent à l'identique.
