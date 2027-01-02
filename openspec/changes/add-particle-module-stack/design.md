# Design

## Context

Un fichier existant doit se charger et se dessiner à l'identique : des convertisseurs de jeux écrivent des `.particle` et des `.vfx` dont le rendu a été accepté sur images. Tout part de cette contrainte. Décision : [ADR-0656](../../../docs/decisions/0656-a-particle-emitter-is-a-stack-of-modules.md).

## Goals / Non-Goals

**Goals** : une pile ordonnée par émetteur ; un seul calcul et un seul modèle ; fichiers actuels identiques au bit ; aucune allocation par image ; pas plus lent.

**Non-Goals** : nouveaux effets visuels, graphe, contrat de plugin.

## Decisions

### D1. Ce qui reste fixe et ce qui devient un module

Restent des propriétés de l'émetteur : nom, identifiant, actif, durée, boucle, délai, nombre maximal de particules, espace de simulation, sous-émetteurs.

| Section, groupe | Module (`type`) | Vient de | Nombre |
| --- | --- | --- | --- |
| Émission | `rate` | `emission.rate_over_time` | 0 à n |
| | `bursts` | `emission.bursts` | 0 à n |
| Naissance | `particle` (fixe) | `initial` : vie, vitesse, taille, rotation, rotation par seconde, couleur | 1 |
| | `shape` | `shape` ; absent : un point, vers le haut | 0 ou 1 |
| | `add_velocity` | `initial.velocity_add`, `velocity_add_grid` | 0 à n |
| | `flip` | `flip` | 0 ou 1 |
| | `mesh_rotation` | les réglages d'ADR-0408 et `mesh_yaw_degrees` | 0 ou 1 |
| Mise à jour, forces | `gravity` | `gravity` × `gravity_scale` | 0 à n |
| | `attraction`, `vortex`, `directional` | `simulation.forces` | 0 à n |
| | `drag` | `drag` | 0 ou 1 |
| Mise à jour, déplacement | `move` (fixe) | le calcul de la position | 1 |
| | `speed_over_life` | `velocity_over_lifetime` | 0 à n |
| | `ground` | `collision` | 0 ou 1 |
| Mise à jour, après | `orbit`, `radial` | `simulation.forces` | 0 à n |
| | `damping` | `damping` | 0 ou 1 |
| Mise à jour, aspect | `size_over_life`, `alpha_over_life`, `color_over_life` | les courbes et le dégradé | 0 à n |
| Dessin | `draw` (fixe) | `renderer` sans flipbook | 1 |
| | `flipbook` | `renderer.flipbook` | 0 ou 1 |
| | `ribbon` | `trail` | 0 ou 1 |

Un module fixe ne se retire pas, ne se coupe pas et ne se déplace pas. Un module coupé se comporte comme s'il était absent. Plusieurs courbes du même type se multiplient ; plusieurs gravités et vitesses s'ajoutent.

### D2. L'ordre garanti

Les sections et les groupes s'exécutent toujours dans l'ordre de la table ; dans un groupe, c'est l'ordre de la pile. On déplace donc un module dans son groupe seulement. Le sol a besoin de la somme des forces et du frein avant le déplacement : un ordre libre entre groupes casserait les rebonds.

L'ordre des **tirages au sort** suit des rangs fixes, un par **tirage** et non par type, ceux d'aujourd'hui (`ParticleEmitterProgram.Initialize`, puis `DrawParallelState`) :

1. `shape` ; 2. `particle` (durée, vitesse, taille, rotation, vitesse de rotation) ; 3. `flipbook`, image de départ ; 4. `flip` ; 5. `add_velocity` ; 6. `mesh_rotation`, lacet ; 7. `flipbook`, ligne ; 8. la famille des forces ; 9. `mesh_rotation`, rotation et vitesse de rotation.

`flipbook` et `mesh_rotation` tirent donc chacun à deux rangs. Deux modules d'un même rang suivent la pile.

**Les cinq types de force forment une seule famille de tirage** (`attraction`, `vortex`, `directional`, `orbit`, `radial`), tirée dans l'ordre de la pile, tous types mêlés, comme la liste `simulation.forces` d'aujourd'hui (Q6, option A). La conversion, l'écriture et l'éditeur gardent donc l'ordre relatif des forces **d'un groupe à l'autre** : la liste `modules` n'est jamais triée par groupe.

Déplacer un module ne redistribue pas les particules, sauf une force à intensité variable déplacée par rapport à une autre force à intensité variable, même d'un autre groupe : monter `radial` au-dessus d'`orbit` peut aussi redistribuer les intensités d'une `attraction` placée entre les deux. Ajouter, retirer ou couper un module qui tire au sort redistribue les particules. Un futur module de force qui tire au sort rejoint la famille, ou prend un rang après tous les autres.

Conséquence à dire à l'auteur : avec les modules actuels, l'ordre ne change visiblement l'image que pour les orbites et les radiales. Il comptera davantage avec des modules qui limitent ou remplacent une valeur.

### D3. Le calcul : par passes, sans appel par particule

À la construction, la pile est compilée en tableaux de passes. Un pas fait :

1. Une valeur par émetteur : somme des gravités.
2. Une passe par force, qui remplit un tableau d'accélérations réservé une fois (`MaxParticles`), seulement s'il y a des forces.
3. **Une seule boucle** vieillit, déplace, traite le sol, retire les morts et note les événements.
4. Une passe par module suivant, sur les survivants. Puis les rubans.

Il y a un appel virtuel par module et par pas, aucun par particule. Un module hors de la boucle 3 ne tue pas et ne tire pas au sort.

La boucle 3 ne se coupe pas en deux. Exemple, pile vivante [B, C, D, E] où B meurt au sol et C de vieillesse : aujourd'hui il reste [E, D] ; retirer d'abord les particules trop vieilles donnerait [D, E], donc un autre ordre de dessin et d'autres tirages de rebond.

La gravité reste hors du tableau des forces : `g + (f1 + f2)` et `(g + f1) + f2` n'ont pas les mêmes bits.

**Alternative écartée** : un appel virtuel par module et par particule, plus simple, mais son coût croît avec le produit des deux.

**Arrêt** : si une mesure de référence est plus lente de plus de 5 % au-delà du bruit, la tâche 1.2 passe en ⚠️ et la question est posée.

### D4. Le format

Une liste `modules` remplace les objets fixes. La section se déduit du `type`.

```json
{
  "name": "Smoke", "enabled": true, "duration": 2, "looping": true, "start_delay": 0,
  "max_particles": 200, "simulation_space": "World",
  "modules": [
    { "type": "rate", "rate": 20 },
    { "type": "particle", "lifetime": { "min": 1, "max": 2 } },
    { "type": "gravity", "acceleration": { "x": 0, "y": 0.5, "z": 0 } },
    { "type": "orbit", "strength": { "min": 90, "max": 90 }, "enabled": false },
    { "type": "draw", "blend_mode": "Alpha" }
  ]
}
```

- Le numéro est le premier libre au début du travail, noté **N** ici. Les lissages livrés avant prennent le leur.
- Une seule lecture : un fichier plus ancien est converti en pile au chargement, puis tout est commun. Ce convertisseur reste tant que ces versions se lisent ; il n'y a pas de second modèle ni de second calcul.
- `modules` dans une version plus ancienne, ou un objet fixe en version N, est refusé avec son chemin. Un `type` inconnu aussi, comme une clé qui n'est pas un réglage de son module : l'ignorer la ferait disparaître au prochain enregistrement.
- N vaut 11. L'écriture donne tous les réglages d'un module, sauf un réglage facultatif sans valeur ; une clé absente prend la valeur d'un module neuf. `particle`, `move` et `draw` sont là même si le fichier ne les nomme pas.
- La conversion range les modules par section, les forces restant ensemble dans leur ordre.
- L'écriture produit toujours N. Un fichier que personne n'enregistre ne change pas.
- Un module dont la valeur est neutre (courbe constante à 1, frein nul…) n'est pas créé par la conversion. Si un test montre un écart d'un seul bit, signe d'un zéro compris, il est gardé.

### D5. Ce qui change pour un convertisseur

| Point | Changement |
| --- | --- |
| `.particle` jusqu'à la version qui précède N | Aucun : mêmes champs, mêmes valeurs par défaut pour les clés absentes, même image. Ces versions restent lues. Rien à réécrire. |
| `.particle` version N | `emission`, `shape`, `initial`, `flip`, `simulation`, `collision`, `renderer`, `trail` disparaissent au profit de `modules` ; `simulation_space` monte au niveau de l'émetteur ; `gravity` et `gravity_scale` deviennent une seule accélération. |
| Valeurs par défaut en version N | Celles de chaque champ restent, sauf : sans module `rate`, aucune émission continue (avant : 10 par seconde) ; sans module `shape`, un point ; un module `gravity` ajouté vaut (0, -9,81, 0) et agit (avant, son facteur valait 0). |
| `.vfx` | Aucun changement. |
| Enregistrement dans l'éditeur | Un `.particle` converti puis enregistré passe en version N, avec la même image, quelle que soit sa version de départ. L'ouvrir sans l'enregistrer n'écrit rien. Une nouvelle conversion l'écrase, comme aujourd'hui. |
| Code C# | Les convertisseurs de jeux connus écrivent le JSON eux-mêmes, en versions 2 et 3 : rien à faire. Leurs tests qui lisent un émetteur en C# suivent la table de D8. |

### D6. Runtime et éditeur

Le modèle, la lecture et le calcul sont dans `CasaEngine` ; l'écriture et l'édition dans `CasaEngine.EditorServices` et `CasaEngine.Editor` (ADR-0527).

Chaque type décrit ses réglages une fois (clé, libellé, bornes, défaut). L'Inspector, l'écriture et la commande à distance lisent cette description, sans réflexion par image. Les réglages sans ligne aujourd'hui (frein, rayon, tri…) en gagnent une.

Dans l'Inspector et System Overview, chaque module a une case, et les boutons **Add Module**, **Duplicate**, **Move up**, **Move down**, **Remove**. Chaque action est une entrée d'annulation. L'aperçu se reconstruit au même instant, comme aujourd'hui.

Commandes : `particle.get` rend la pile ; `particle.add_module`, `particle.remove_module`, `particle.move_module` ; `particle.set_property` prend `emitter0.modules[3].rate`, `enabled` compris.

#### Écarts à la maquette, acceptés par l'auteur le 2027-01-02 (tâche 2.1)

Décidés par le coordinateur, jugés par l'auteur sur les captures `particules-pile-*.png` :

1. L'Inspector garde ses lignes standard : une plage tient en deux lignes Min et Max, un vecteur en un champ par axe, une courbe ou un dégradé dans son éditeur à même la ligne (la maquette les montre en champs compacts et en bouton **Curve…**).
2. Retirer ou couper un module dont autre chose dépend n'est pas bloqué : la ligne d'état le dit. Aujourd'hui, c'est **Ground Collision** avec une règle de sous-émetteur **Contact** ; les paramètres d'effet suivront avec leur changement.
3. Sans sélection, l'Inspector montre la racine : nom, graine, **Add Emitter** et problèmes, sous les mesures de l'aperçu.

Écarts d'implémentation, constatés dans l'éditeur : les quatre boutons d'un module tiennent sur deux lignes à la largeur par défaut de l'Inspector ; le menu **Add Module** écrit son titre comme une entrée et grise par le texte ce qui ne peut pas être choisi ; à la largeur par défaut, l’éditeur de courbe est coupé à droite et le bouton **Remove** d’une clé est hors de vue (la correction de la largeur est hors de ce changement).

### D7. Plugins

La liste des types est fermée pour l'instant. Le calcul par passe est le point où un plugin se brancherait, mais ouvrir ce contrat oblige à le figer, à garder un module dont le plugin manque et à gérer son rechargement. À décider après l'usage de la pile.

### D8. Correspondance des membres C#

Cette table est livrée avec la documentation (tâche 3.2), avec les noms réellement retenus : ceux de droite sont ceux prévus. `M<T>()` désigne le module de type `T` de la pile de l'émetteur.

| Ancien membre de `ParticleEmitterDefinition` | Nouveau |
| --- | --- |
| `Name`, `EmitterId`, `SubEmitters`, `Enabled`, `Duration`, `Looping`, `StartDelay`, `MaxParticles` | inchangés |
| `Emission.RateOverTime` | `M<RateModule>().Rate` |
| `Emission.Bursts` | `M<BurstsModule>().Bursts` |
| `Shape.*` | `M<ShapeModule>()`, mêmes noms |
| `Initial.Lifetime`, `Speed`, `Rotation`, `AngularVelocity`, `Size`, `UniformSize`, `StartColor` | `M<ParticleModule>()`, mêmes noms |
| `Initial.VelocityAdd` | `M<AddVelocityModule>().Velocity` |
| `Initial.VelocityAddXGrid`, `VelocityAddYGrid`, `VelocityAddZGrid` | `M<AddVelocityModule>().XGrid`, `YGrid`, `ZGrid` |
| `Initial.MeshYawDegrees`, `MeshRotationDegrees`, `MeshAngularVelocity` | `M<MeshRotationModule>().YawDegrees`, `RotationDegrees`, `AngularVelocity` |
| `Flip.XProbability`, `YProbability` | `M<FlipModule>()`, mêmes noms |
| `Simulation.SimulationSpace` | `SimulationSpace` de l'émetteur |
| `Simulation.Gravity`, `GravityScale` | `M<GravityModule>().Acceleration`, leur produit |
| `Simulation.Drag` | `M<DragModule>().Drag` |
| `Simulation.Damping` | `M<DampingModule>().Damping` |
| `Simulation.Forces` | un module `AttractionModule`, `VortexModule`, `DirectionalModule`, `OrbitModule` ou `RadialModule` par force, mêmes noms de réglages sauf `Type` |
| `Simulation.SizeOverLifetime`, `AlphaOverLifetime`, `VelocityOverLifetime` | `Curve` de `SizeOverLifeModule`, `AlphaOverLifeModule`, `SpeedOverLifeModule` |
| `Simulation.ColorOverLifetime` | `M<ColorOverLifeModule>().Gradient` |
| `Simulation.MeshAngularDamping`, `MeshAngularVelocityOverLifetime` | `M<MeshRotationModule>().AngularDamping`, `AngularVelocityOverLife` |
| `Collision.*` | `M<GroundModule>()`, mêmes noms |
| `Renderer.*`, sauf `Flipbook` | `M<DrawModule>()`, mêmes noms |
| `Renderer.Flipbook.*` | `M<FlipbookModule>()`, mêmes noms |
| `Trail.*` | `M<RibbonModule>()`, mêmes noms |
| Un groupe mis à `null` (`Collision`, `Trail`) | le module est absent de la pile |

## Risks / Trade-offs

- **Identité au bit** → empreintes de tous les `.particle` du dépôt et de cas qui couvrent chaque réglage, capturées avant tout changement, en `Update` et en `Step`, avec l'ordre des vivantes et l'état du hasard.
- **Rubans** : leur suivi sort de la boucle 3, alors que la mort y libère un anneau → cas de référence avec rubans qui survivent à leur particule.
- **Rupture d'API large** (environ 120 fichiers du dépôt) → une famille de modules par commit, chacune retirant ses propriétés fixes et corrigeant ses appels.
- **Retour en arrière** : un fichier enregistré en version N ne s'ouvre plus dans un moteur plus ancien, qui le refuse avec un message.

## Migration Plan

Tant que l'éditeur ne sait pas ajouter de module, toute pile s'écrit encore dans l'ancien format. Les tâches 1.3 à 1.5 gardent donc l'écriture actuelle, et les tests d'octets prouvent que rien ne bouge. La tâche 1.6 change le format d'un coup et supprime l'ancienne écriture.

## Open Questions

Dans `tasks.md`, « Points ouverts ».
