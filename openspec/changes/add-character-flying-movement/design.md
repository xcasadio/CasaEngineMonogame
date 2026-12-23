# Design

## Context

Motivation, décisions de l'auteur et comparaison avec les autres moteurs : `proposal.md`. Exigences : `specs/character-flying-movement/spec.md`. Tout a été lu dans le code au commit `658c11f71`, sans build ni test.

`C` désigne `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs`.

### Faits prouvés

- **Trois modes existent**, choisis par `FieldMoveMode` : `Footprint`, `TriangleMover` et `HeadingDeflect`. Ils disent comment marcher sur un champ de collision. `HeadingDeflect` a son propre chemin dès le début de `Update` (`C:216`).
- **La résolution est déjà en trois dimensions.** `MoveWithCollisions` (`C:1107`) balaie un volume, avance jusqu'au contact et glisse, trois fois au plus. La marche d'escalier (`C:1550`) et la vitesse d'une plateforme ne jouent qu'au sol.
- **Le volume balayé ne tourne jamais** : `Sweep` ne passe que des translations (`C:1963`).
- **Le champ de collision ne sait donner que le sol** : `ICollisionField` n'a que `TrySampleGround`. Un coin sans sol, ou un sol trop haut, bloque l'axe.
- **La cadence influe sur le calcul actuel.** La vitesse change d'abord, puis s'applique à toute la mise à jour. Après un déplacement, elle vaut le déplacement réel divisé par le temps (`C:343`). La dernière mise à jour d'une esquive réduit la vitesse au prorata (`C:834`).
- **Un déplacement de 0,001 unité ou moins est abandonné** (`MinMoveDistance`, `C:315`). Avec une accélération de 30, la première mise à jour à 144 par seconde ne fait que 0,0007 unité : elle serait perdue, mais pas à 60 (0,0042).
- **La marge de contact se retranche après un contact** (`C:1166`), sans être anticipée. Le personnage peut donc finir entre 0 et `SkinWidth` du contact, selon la cadence.
- **Un pas fixe existe** : `CharacterMotionSystem.FixedTimeStep`, avec `BeforeStep` pour donner les ordres. `RenderInterpolationClock` lisse l'affichage (ADR-0350).
- **Aucun réglage du contrôleur n'est visible dans l'Inspecteur.** `EditorPropertyRules.IsSupportedType` n'accepte que des types simples, et `Settings` est une classe. `ControlMode` n'a pas d'écriture publique.
- **Une clé peut être omise à sa valeur par défaut** : `field_ground_selection` le fait déjà (`EditorEntityJsonSerializer.cs:905`).

### Effet de la cadence, calculé

Simulation Python, sans le moteur. Accélération : vitesse 746, 0,23 s, distance après 0,5 s. Esquive de côté : règle de `add-battle-flight`, 997,1 par seconde pendant 0,752 s, départ à 120 unités, direction recalculée à chaque mise à jour.

| Cadence | Accélération, méthode actuelle | Accélération, calcul exact | Esquive droite, calcul exact | Esquive de côté |
|---|---|---|---|---|
| 30 | 299,5 | 287,2 | 749,8 | 374,0 |
| 60 | 293,4 | 287,2 | 749,8 | 360,1 |
| 144 | 289,8 | 287,2 | 749,8 | 351,5 |

La dernière colonne montre la limite du calcul exact : si le jeu change la direction à chaque image, le résultat dépend du nombre d'images. Il faut un pas fixe. Il en va de même pour une courbe faite avec l'intention.

### Probable ou inconnu

- Probable : le balayage Bepu reste fiable pour des déplacements très petits, à 144 par seconde. La tâche 2.1 le vérifie avec le vrai moteur physique.
- Inconnu : l'effet du mode sur le ressenti. L'auteur l'essaie dans la démo.

## Goals / Non-Goals

**Goals:**

- Ajouter le vol sans modifier une ligne du calcul de la marche.
- Un mouvement exact quand les ordres ne changent pas.
- Aucune allocation par mise à jour.

**Non-Goals:**

- Corriger la dépendance de la marche à la cadence : cela changerait les jeux existants.
- Une hiérarchie de classes de modes, ou des modes ajoutés par le jeu.

## Decisions

### 1. Un mode de déplacement à part, pas une quatrième valeur de `FieldMoveMode`

Nouvelle énumération `CharacterMovementMode { Walking = 0, Flying = 1 }`, propriété `MovementMode` et méthode `SetMovementMode`. Le mode est un état du composant, comme `ControlMode`.

- `FieldMoveMode` dit comment on marche sur un champ. Un personnage qui se pose doit retrouver ce réglage.
- Unreal sépare aussi ces notions, avec `SetMovementMode`.
- Entrée en vol : plus de sol, mouvement externe annulé, saut en attente effacé, vitesse gardée.
- Retour en marche : état `Falling`. Le sol, ou le triangle en `HeadingDeflect`, est recherché de nouveau.
- `BeginExternalMove` est refusé en vol, avec le message d'erreur habituel.

*Écarté :* `FieldMoveMode.Flying`. L'ADR-0283 a réuni ses modes parce que leurs règles s'excluent sur un même champ. Le vol, lui, n'utilise pas ce champ et s'active en cours de jeu.

### 2. Un chemin séparé dans `Update`

`Update` appelle `UpdateFlying` avant de choisir entre les modes de marche, comme il le fait pour `HeadingDeflect`. Le code va dans `CharacterControllerComponent.Flying.cs`. En `Walking`, une seule comparaison s'ajoute.

`SetExternalVerticalDisplacement` et `IsVerticalOwnedExternally` sont sans effet en vol. Les zones au sol (`RaisesRegionEvents`) restent évaluées, sans tenir compte de la hauteur, comme aujourd'hui.

### 3. API

| Membre | Effet |
|---|---|
| `SetMoveIntent(Vector3)`, avec ou sans source | Intention dans le monde. En marche, partie horizontale seulement. |
| `WorldMoveIntent` | Intention 3D courante. `MoveIntent` en reste la partie horizontale. |
| `RequestDash(Vector3)` | Esquive 3D. Sans direction : l'intention, puis la vitesse. En marche, partie horizontale. |
| `CancelDash()` | Termine l'esquive en vol, avec vitesse de sortie et délai de reprise ; rend `false` sinon. |
| `Stop()` | Existe. Arrêt immédiat, sans changer de mode. |

Les surcharges `Vector2` gardent leur sens. En vol, elles donnent un mouvement horizontal : la navigation et `MoveTo` marchent sans changement, à hauteur constante. Une recherche dans ce dépôt n'a trouvé aucun appel `SetMoveIntent(default)` ou `RequestDash(new(...))` que les nouvelles surcharges rendraient ambigu.

La direction d'esquive est normalisée : sa longueur ne change pas la vitesse. La marche garde sa règle actuelle.

### 4. Réglages

| Clé | Défaut | Rôle |
|---|---|---|
| `movement_mode` (à côté de `control_mode`) | `Walking` | Mode au chargement |
| `max_flying_speed` | 5 | Vitesse maximale, dans toutes les directions |
| `flying_acceleration` | 30 | Accélération vers l'intention |
| `flying_deceleration` | 35 | Freinage sans intention |
| `flying_dash_exit_speed` | 0 | Vitesse maximale gardée à la fin d'une esquive |

Les défauts reprennent ceux de la marche. `dash_speed`, `dash_duration_seconds` et `dash_cooldown_seconds` servent aux deux modes. Une clé égale à son défaut n'est pas écrite. Les nombres négatifs ou non finis et les modes inconnus sont refusés.

Une seule vitesse de sortie couvre l'arrêt net (0), la sortie limitée et l'élan conservé (valeur élevée). C'est l'équivalent de `Clamp Velocity on Finish` d'Unreal.

### 5. Un calcul exact, et le pas fixe pour les ordres changeants

**Pendant une mise à jour**, le temps est découpé aux instants qui comptent :

1. Fin de l'esquive : l'esquive avance de `direction × vitesse × min(temps, durée restante)`.
2. Le reste du temps, la vitesse va en ligne droite vers la vitesse visée : `v0·t + ½·a·t²` jusqu'à l'instant où elle l'atteint, puis vitesse constante.
3. Le délai de reprise reçoit le temps restant après l'esquive.

La position finale est donc la même, quel que soit le découpage, tant que les ordres sont constants et sans contact.

**Pour des ordres recalculés en continu**, comme une trajectoire courbe autour d'une cible, le jeu règle `FixedTimeStep` et donne ses ordres dans `BeforeStep`. C'est l'équivalent de `FixedUpdate` ou de `_physics_process`. Le guide l'explique, avec l'interpolation d'affichage. Le moteur n'impose pas ce réglage : il change tout le monde, marche comprise.

Une courbe rapide n'est pas une esquive : le jeu monte `MaxFlyingSpeed` et `FlyingAcceleration`, puis tourne l'intention à chaque pas.

*Écarté :* des sous-pas cachés dans le vol. Le jeu ne pourrait pas changer sa direction entre eux.

### 6. Une boucle de collision propre au vol

Elle réutilise `Sweep` et le volume de `GetSweepShape`, avec trois différences :

- **La marge est anticipée** : le balayage dépasse la cible de `SkinWidth`. Le personnage s'arrête donc toujours avant la marge, et le contact est vu à chaque mise à jour tant qu'il pousse.
- **Aucun déplacement n'est trop petit** : `MinMoveDistance` ne s'applique pas.
- **Un contact par arrondi ne coince pas** : un long vol rasant peut finir en touchant le volume, car les positions sont arrondies. Un balayage parti d'un contact ne donne pas de normale. Le contrôleur cherche alors une place libre à la plus petite marge, dans les six directions des axes. Ce cas a été trouvé par les tests.
- **Un contact oblique ne se perd pas** : après un choc en biais, le déplacement devient presque parallèle à la surface et son balayage ne la revoit plus pendant quelques mises à jour. Le contrôleur retient donc la normale du dernier contact, et cherche d'abord ce volume droit devant elle tant que l'ordre pousse contre lui. Cette normale fait partie de l'état sauvegardé. Ce défaut a été trouvé par la revue du code.

Après un contact, la vitesse perd sa partie dirigée vers chaque surface touchée. Dans une arête, elle suit l'arête ; dans un coin, elle est nulle. Elle n'est pas recalculée en divisant par le temps.

La sonde d'obstacles est consultée axe par axe, à l'horizontale, comme en marche. Le champ de collision n'est pas lu (décision 2 de l'auteur). `Move(Vector3)` emprunte aussi cette boucle en vol.

*Écarté :* modifier `MoveWithCollisions`. Les autres projets dépendent de son comportement exact, défauts compris.

### 7. Un corps non vertical et loin du sol

- **Volume** : l'orientation reste fixe (décision 3 de l'auteur). Le modèle s'incline sur un composant enfant, ou sur l'entité sans effet sur les collisions.
- **Capsule** : elle est toujours allongée sur l'axe Y du monde, même si Z est vers le haut. C'est une limite existante. Une boîte convient mieux à un corps long ou à un monde en Z.
- **Centre du volume** : le balayage part de la racine, sans le décalage de la fixture. Limite existante, conservée et documentée.
- **Sol** : il est une surface comme une autre. Le jeu peut lire la normale du contact et décider de se poser.

### 8. Savoir qu'un mouvement est bloqué

`CharacterControllerContactReport` gagne `ContactNormal` : la normale la plus opposée au déplacement demandé, ou zéro. Elle n'est remplie qu'en vol. `SweepHit` dit déjà s'il y a eu contact, et `Velocity` donne ce qui reste du mouvement.

Le moteur ne décide pas de ce que « bloqué » veut dire. Un recul s'arrête au premier contact ; une esquive peut accepter de glisser. Le guide donne la règle courante : contact, et vitesse restante faible dans la direction voulue. Godot procède ainsi, avec `is_on_wall` et `get_wall_normal`.

### 9. État et animations

- `CharacterMovementState.Flying`, ajouté à la fin de l'énumération.
- `CharacterControllerLocomotionAnimationData` gagne `IsFlying`, `IsDashing`, `Speed` et `VerticalSpeed`. En vol, `NormalizedSpeed` et `MoveDirection` sont en 3D. En marche, rien ne change, y compris le plan X/Z fixe (défaut D2).
- Les instantanés d'entrée et d'état reçoivent le mode, l'intention 3D et les directions d'esquive 3D, en paramètres optionnels. Un ancien instantané se relit en `Walking`.

### 10. Éditeur

Nouveau `CharacterControllerComponentEditor`, inscrit dans `ComponentEditorRegistry`, avec les catégories mouvement, vol, esquive, collision et champ (décision 4 de l'auteur).

Chaque écriture travaille sur une copie des réglages, la valide, puis l'affecte. Une valeur invalide est refusée : sinon, le monde enregistré ne se rechargerait plus. L'annulation passe par l'historique existant. L'éditeur seul contient ce code ; le runtime n'en dépend pas.

Les commandes distantes de l'éditeur ne voient pas ces réglages, comme aujourd'hui.

### 11. Démo

`FlyingCharacterDemo`, thème Gameplay de `CasaEngine.Demos` : une salle avec murs, plafond et piliers. On y passe de la marche au vol, on monte, on descend, on freine, on s'arrête net, on esquive, et on tourne vite autour d'un pilier : la courbe vient de l'intention, recalculée à chaque pas, avec une vitesse et une accélération élevées. L'écran affiche l'état, la vitesse et la normale du contact. La démo tourne au pas fixe de 1/60 s avec interpolation.

### 12. Un ADR

Il enregistre le mode séparé, l'API 3D, le format additif, le calcul exact, le champ ignoré et le volume fixe. Il complète les ADR-0025 et 0283 sans les remplacer. Son numéro est le premier libre au moment de l'écrire.

## Risks / Trade-offs

- [Deux boucles de collision à entretenir] → celle du vol est courte et partage les fonctions de base ; la marche reste intacte.
- [Le vol n'a pas la même dépendance à la cadence que la marche] → c'est voulu, et écrit dans le guide.
- [Un personnage placé dans un volume reste coincé : la normale d'un départ en contact est nulle] → limite existante, documentée. Le jeu place ses départs hors des murs.
- [Dans un angle aigu, trois itérations peuvent laisser un léger tremblement] → test dédié ; la vitesse nulle dans un coin l'évite en principe.
- [Avec un pas fixe, `MaxStepsPerFrame` (4) abandonne du temps sous 15 images par seconde à 1/60 s] → comportement existant, rappelé dans le guide. À 1/120 s, 30 images par seconde atteignent déjà ce maximum.
- [Les nouveaux paramètres des instantanés changent leur constructeur public] → ils sont optionnels et à la fin ; un code déjà compilé doit être recompilé.

## Migration Plan

Aucune migration. Pour revenir en arrière, annuler les commits et retirer les clés de vol des fichiers qui les utilisent : l'ancien moteur les ignore, et le personnage marcherait.
