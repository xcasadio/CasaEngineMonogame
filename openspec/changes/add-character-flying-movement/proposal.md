# Proposal

## Why

`CharacterControllerComponent` ne sait accélérer et esquiver qu'à l'horizontale : son intention et son esquive sont des `Vector2` (`CharacterControllerComponent.cs:394`, `:433`), et la verticale appartient à la gravité, au saut ou à un script. Un jeu avec vol, nage ou apesanteur devrait donc calculer lui-même sa vitesse et contourner le contrôleur.

Le besoin vient de `add-battle-flight` (dépôt dbz-legends-decomp, décisions 3, 4 et 7). L'auteur a accepté le principe le 2026-12-23. Le mode est générique : rien de propre à DBZ n'entre dans le moteur.

Règle de l'auteur : « il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas "moderne", et on ne contourne pas les features du moteur dans la DLL gameplay. »

## Questions pour l'auteur

Le plan est écrit avec l'option A de chaque question.

1. **L'esquive orientable entre-t-elle dans le moteur ?** Changer sa direction pendant le mouvement n'a été trouvé tel quel dans aucune des trois documentations. Le plus proche est, dans Unreal, un déplacement forcé qui suit un acteur mobile.
   - A (recommandée) : oui. L'esquive existe déjà dans CasaEngine : on lui donne une troisième dimension et une méthode pour changer sa direction.
   - B : non. Le moteur a une esquive 3D à direction fixe, et le jeu réalise l'esquive de côté avec une vitesse maximale et une accélération élevées pendant 0,752 s.
2. **Que fait le vol dans un monde qui a un champ de collision (`World.CollisionField`) ?** Ce champ ne donne que la hauteur du sol. Ses règles actuelles bloqueraient un personnage au-dessus du vide.
   - A (recommandée) : le vol l'ignore et ne rencontre que les volumes physiques et la sonde d'obstacles du jeu. Un message unique le dit dans le journal. DBZ n'a besoin que de volumes.
   - B : le champ sert aussi de sol au vol. C'est une règle de plus à concevoir et à tester.
3. **Le volume de collision s'incline-t-il avec le corps ?**
   - A (recommandée) : non. Il garde son orientation, comme aujourd'hui ; seul le modèle visuel s'incline. Unity étire sa capsule sur l'axe Y, et Unreal décrit son personnage comme vertical.
   - B : oui, le volume suit la rotation de l'entité. C'est plus juste pour un corps long, mais tourner contre un mur peut le faire entrer dedans, et le contrôleur ne sait pas en ressortir.
4. **Que montre l'Inspecteur ?** Aujourd'hui, il n'affiche aucun réglage du contrôleur : on les écrit à la main dans le fichier.
   - A (recommandée) : une section avec tous les réglages, vol compris. L'effort est presque le même que pour le vol seul.
   - B : seulement le mode et les réglages de vol.

## What Changes

- **Un mode de déplacement**, `Walking` (défaut) ou `Flying`, choisi dans le fichier ou changé en jeu.
- **Une intention en trois dimensions**, avec vitesse maximale, accélération et freinage propres au vol. Ni gravité, ni accroche au sol, ni marche d'escalier.
- **Une esquive en trois dimensions**, avec les réglages d'esquive existants, une direction modifiable en cours de route, une annulation et une vitesse de sortie réglable.
- **Deux arrêts** : freiné en relâchant l'intention, immédiat avec `Stop()`, qui existe.
- **Les mêmes volumes, canaux et glissement** que la marche.
- **Le contact lisible** : la normale de la surface touchée s'ajoute au rapport de contact.
- **Un état `Flying`** et des données de vitesse 3D pour les animations.
- **Le même résultat à 30, 60 et 144 images par seconde** : le calcul du mouvement est exact, et le pas fixe existant couvre les ordres qui changent sans cesse (design, décision 5).
- **Éditeur** : section d'Inspecteur, avec annulation, et sauvegarde.
- **Démo** : `FlyingCharacterDemo`, dans `CasaEngine.Demos`.

Rien ne casse : l'API est additive, `Walking` reste le défaut et un fichier existant se relit à l'identique, sans clé nouvelle à l'enregistrement.

### Hors périmètre

- La nage (flottaison, courant), l'aérodynamique et l'inclinaison automatique du modèle.
- `MoveTo`, la navigation et le steering en 3D : en vol, ils restent horizontaux.
- L'atterrissage automatique : le jeu décide de repasser en `Walking`.
- La sortie d'un volume déjà pénétré, et les défauts D1 à D10 de la revue du contrôleur.

## Comparaison avec les moteurs modernes

Pages lues le 2026-12-23. « Non trouvé » veut dire : absent des pages consultées.

| Fonction | Unreal | Godot | Unity |
|---|---|---|---|
| Mode de vol | [`MOVE_Flying`](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/EMovementMode) : « ignoring the effects of gravity » | [`MOTION_MODE_FLOATING`](https://docs.godotengine.org/en/stable/classes/class_characterbody3d.html) : sans sol ni plafond | Pas de mode trouvé ; [`Move`](https://docs.unity3d.com/ScriptReference/CharacterController.Move.html) n'applique pas la gravité |
| Vitesse, accélération, freinage | [`MaxFlySpeed`, `MaxAcceleration`, `BrakingDecelerationFlying`](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/UCharacterMovementComponent) | `velocity`, calculée par le jeu | Calculées par le jeu |
| Arrêt immédiat | [`StopMovementImmediately`](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/UMovementComponent) | `velocity` à zéro | Ne plus appeler `Move` |
| Glissement | `SlideAlongSurface` | `move_and_slide` | [« slide along walls »](https://docs.unity3d.com/Manual/class-CharacterController.html) |
| Contact avec un mur | `HandleImpact` | `is_on_wall`, `get_wall_normal` | [`CollisionFlags`](https://docs.unity3d.com/ScriptReference/CollisionFlags.html), [`OnControllerColliderHit`](https://docs.unity3d.com/ScriptReference/MonoBehaviour.OnControllerColliderHit.html) |
| Esquive avec durée et vitesse de sortie | [`Apply Root Motion Constant Force`](https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Ability/Tasks/ApplyRootMotionConstantForce) : direction, force, durée, `Clamp Velocity on Finish` | **Non trouvé** | **Non trouvé** |
| Esquive orientable en cours de route | **Non trouvé** ; le plus proche est [`Move to Actor Force`](https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Ability/Tasks/ApplyRootMotionMovetoActorForce), qui suit un acteur | **Non trouvé** | **Non trouvé** |

## Capabilities

### New Capabilities

- `character-flying-movement` : déplacement d'un personnage en trois dimensions, sans gravité ni sol, avec esquive, collisions, état et réglages.

### Modified Capabilities

Aucune. Aucune spec de `openspec/specs/` ne couvre le contrôleur de personnage.

## Impact

- **Runtime** (`CasaEngine/Framework/Scene/Entities/Components/`) : `CharacterControllerComponent` et un nouveau fichier partiel `.Flying.cs`, `CharacterControllerSettings`, `CharacterMovementState`, `CharacterControllerContactReport`, les instantanés d'entrée, d'état et de débogage, et `CharacterControllerLocomotionAnimationData`.
- **Éditeur** : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, et un éditeur de composant dans `CasaEngine.Editor/Controls/ComponentEditors/`.
- **Projets qui utilisent le contrôleur** : `WalkMeshSample` et les démos restent en `Walking`, dont le calcul n'est pas modifié. Les jeux d'autres dépôts, comme le portage d'Alundra, n'ont pas été lus : ils gardent aussi ce défaut.
- **Dépendances** : aucune nouvelle. `add-battle-flight` attend ce changement.

## Documentation Impact

- **Engine** : `character-motion.md` (mode, usage, limites), `character-controller-features.md` (réglages, commandes, rapport de contact), `character-controller-features-design-notes.md` (le vol n'est plus « non construit »), `demos-and-samples.md`.
- **Editor** : la section d'Inspecteur, dans `docs/editor/world-and-entities-editor.md`.
- **Architecture** : `docs/architecture/character-motion.md` (aiguillage et résolution du vol).
- **Tutorials** : aucun. La démo et l'extrait du guide suffisent.
- **ADR** : un ADR, au premier numéro libre au moment de l'écrire.
- **Screenshots** : la section d'Inspecteur, dans `docs/images/editor/`.
- **Examples** : les extraits de code viennent de la démo compilée.
- **Documentation validation** : `bash Tools/check-docs.sh --strict`, ligne S06 de `docs/documentation-coverage.md`, index des dossiers touchés, relecture par `doc-verifier`.
