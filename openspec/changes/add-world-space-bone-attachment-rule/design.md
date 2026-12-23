# Design

## Context

Voir `proposal.md`, « Why », pour le besoin et les faits vérifiés. Points du code qui fixent l'approche (`main` = `e4fa920bb`) :

- **Attache.** `BoneAttachmentComponent` surcharge les trois matrices du monde (`CasaEngine/Framework/Scene/Entities/Components/BoneAttachmentComponent.cs:82-89`) et `Position` (`:92`, translation de `WorldMatrixWithScale`). Chaque matrice vaut `local × os réduit × (matrice du monde du modèle) × (espace de l'entité parente)`, par `ToWorldWithScale` ou `ToWorldNoParentScale` (`SceneComponent.cs:46-75`). La réduction de l'os (`GetBoneMatrix`, `BoneAttachmentComponent.cs:111-165`) décompose la matrice de l'os quand un canal n'est pas suivi (`:156`). `WorldMatrixNoScale` et `WorldMatrixNoParentScale` passent `withScale: false` (`:85-89`) : l'échelle de l'os n'y entre jamais.
- **Propriétés sérialisées.** `bone_name`, `follow_rotation`, `follow_scale` sont des `[SerializedProperty]` (`BoneAttachmentComponent.cs:56-74`), écrites toutes par `EditorSerializedPropertyWriter.Save` (`CasaEngine.EditorServices/EditorSerializedPropertyWriter.cs:15-25`) ; le constructeur de copie les recopie (`BoneAttachmentComponent.cs:48-53`).
- **Entité attachée.** `Entity.ParentSpaceComponent` rend l'attache résolue ou la racine du parent (`CasaEngine/Framework/Scene/Entities/Entity.cs:88`).
- **Sprite.** `StaticSpriteComponent.Submit` passe `WorldMatrixWithScale` au renderer (`StaticSpriteComponent.cs:385-398`). Le quad est dans le plan xy local, face au +z local (`docs/engine/oriented-sprites.md`) ; un sprite enfant d'une caméra, sans rotation locale, fait face à la caméra (`CasaEngine.Tests/Scene/StaticSpriteWorldTransformTests.cs:293`, `ASpriteChildOfATiltedCamera_LiesInAPlaneOfTheCamera_AndFacesIt`). Le renderer garde la matrice dans l'entrée (`SpriteDisplayData.WorldMatrix`, `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:46`) et la pose comme paramètre `World` au dessin, sur plusieurs chemins (`:539`, `:1158`, `:1203`, `:1243`) ; le vidage reçoit la vue par `RenderFrame` (`Flush`, `:271`, `DrawPass(frame.View, frame.Projection, frame.Camera, …)`, `:312`). Les particules lisent déjà les axes de la caméra dans `frame.View` (`ParticleRendererComponent.cs:134-136`).
- **Clés du sprite.** Lecture par `StaticSpriteComponent.Load` avec une erreur qui nomme la clé (`StaticSpriteComponent.cs:412-427`, par exemple `ReadBlendMode`, `:509`) ; écriture par `EditorEntityJsonSerializer` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:489`, `:509`).

## Goals / Non-Goals

**Goals:**

- Une attache dont la position suit l'os et dont la rotation et l'échelle peuvent être prises dans le repère du monde, canal par canal, sans calcul par le code de jeu.
- Un sprite qui fait face à la caméra de chaque vue, sans être enfant de la caméra.

**Non-Goals:**

- Une règle « monde » sur tout `SceneComponent` (le `bAbsoluteRotation` d'Unreal est porté par tout composant) : voir la décision 1 et Q1.
- Une position dans le repère du monde (`bAbsoluteLocation`) : sans objet pour une attache dont le but est de suivre l'os.
- Les modes « axe fixe » du billboard (`BILLBOARD_FIXED_Y` de Godot) et le billboard des modèles 3D : voir Q4.
- La correction de l'accesseur `SceneComponent.Orientation` (changement `fix-scene-component-world-orientation`) et celle de l'espace de l'entité parente appliqué deux fois à un composant imbriqué sous la racine d'une entité enfant (limite écrite dans `AudioScenePose.cs:14-15` et dans `docs/engine/skinned-mesh-animation.md`).

## Decisions

### 1. Règle portée par l'attache, deux booléens additifs

Deux propriétés sérialisées de `BoneAttachmentComponent`, fausses par défaut : `AbsoluteRotation` (`absolute_rotation`) et `AbsoluteScale` (`absolute_scale`), du nom des drapeaux d'Unreal.

- Alternative (a) : une énumération par canal (`Bone`, `Model`, `World`) qui remplace `follow_rotation` et `follow_scale`. Plus lisible, mais elle change le format d'un composant tout juste fusionné et demande une migration des clés existantes. Écartée.
- Alternative (b) : les drapeaux sur `SceneComponent` pour tout composant. Plus général, mais touche le calcul des matrices de tous les composants, chemin chaud, et l'accesseur `Orientation` (défaut traité à part). Écartée pour ce changement, reprise en Q1.

ADR-0402.

### 2. Calcul des matrices sous la règle du monde

Soit `C` la matrice qu'a aujourd'hui l'attache (`WorldMatrixWithScale` actuel : local × os réduit selon `follow_*` × modèle × espace parent), et `p` sa translation. Sous la règle :

- position du monde : `p`, la même que sans la règle (exigence « Position de l'attache sous la règle du monde ») ; le décalage local garde donc le repère que lui donnent `follow_rotation` et `follow_scale` ;
- rotation du monde : `LocalOrientation` si `AbsoluteRotation`, sinon la rotation décomposée de `C` ;
- échelle du monde : `LocalScale` si `AbsoluteScale`, sinon l'échelle décomposée de `C` ;
- `WorldMatrixWithScale` = `S × R × T(p)` ; `WorldMatrixNoParentScale` = la même (rien ne vient d'un parent quand l'échelle est du monde ; sinon, comme aujourd'hui, la matrice sans échelle de parent) ; `WorldMatrixNoScale` = `R × T(p)`.

La position `p` est prise sur la chaîne avec échelle dans les trois matrices (voir Q3). Précision de l'implémentation (tâche 2.1) : la rotation d'un canal qui n'est pas du monde est lue sur la chaîne sans échelle (`WorldMatrixNoScale` actuel), rotation pure, dont la décomposition est exacte ; elle est égale à la rotation décomposée de `C` quand les échelles de la chaîne sont uniformes. L'échelle de `WorldMatrixNoParentScale` est `LocalScale`, ce que donne déjà la décomposition de la matrice actuelle sans échelle de parent. Sans aucune des deux règles, le calcul actuel est gardé tel quel, sans décomposition ajoutée. La décomposition se fait sur des structures, sans allocation. Limite : la décomposition d'une chaîne qui mêle rotation et échelle non uniforme n'est pas exacte (cisaillement) ; elle n'intervient que pour un canal qui n'est pas du monde.

### 3. Mode face à la caméra appliqué au vidage, par vue

Une propriété `Billboard` de `StaticSpriteComponent`, énumération `SpriteBillboardMode` (`None` par défaut, `FaceCamera`), clé `billboard` (nom de la valeur, comme `blend_mode`). `Submit` passe le mode avec l'entrée ; au vidage, sur chaque chemin qui pose `World`, la rotation de la matrice est remplacée par la rotation du monde de la caméra de la vue (l'inverse de la rotation de `frame.View`), l'échelle et la translation décomposées de la matrice du monde étant gardées. Précision (tâche 1.1 b) : l'entrée garde `QuadMatrix × monde`, où `QuadMatrix` porte le décalage de l'origine du sprite ; le remplacement porte donc sur la matrice du monde du composant (échelle par la longueur de ses axes, comme le mode qui garde l'échelle de Godot, et translation), puis `QuadMatrix` est appliquée devant. Une entrée face à la caméra avec le texel d'écran calcule sa grille par sa matrice de dessin, pas par la chaîne du composant (tâche 1.1 c).

- Alternative : remplacer la rotation dans `Submit`. Écartée : la rotation dépendrait de la caméra au moment de la soumission, pas de la vue dessinée.
- Alternative : demander au code de jeu de poser la rotation de la caméra à chaque image. C'est ce que le moteur doit éviter (voir « Why »).

La clé de tri garde la translation de la matrice (`SpriteRendererComponent.cs:816-817`) : inchangée. Les collisions lisent la transformation du composant (`StaticSpriteComponent.cs:352`, `:627`) : inchangées. La boîte englobante d'un sprite face à la caméra devient un cube qui contient le quad dans toute orientation (autour de la position du monde du composant, de demi-côté la plus grande distance de cette position à un coin du quad à l'échelle du monde, l'origine du sprite pouvant être hors de son centre ; précision de la tâche 1.2), pour que l'élimination par vue ne l'écarte pas.

ADR-0417.

### 4. Ordre de mise à jour

Inchangé : les matrices sont calculées à la lecture ; une lecture faite avant la mise à jour du modèle lit la pose de l'image précédente (ADR-0399). La rotation de la caméra est lue au vidage, après les mises à jour.

## Risks / Trade-offs

- [La règle du monde est propre à l'attache ; un autre composant ne peut pas l'avoir] → c'est le besoin exprimé ; Q1 garde l'extension ouverte.
- [Un enfant d'une attache dont la rotation du monde n'est pas l'identité lit une `Position` fausse] → `SceneComponent.Position` additionne les positions sans composer les rotations (`SceneComponent.cs:97-131`) ; c'est le même défaut que `Orientation`, traité hors de ce changement. Les matrices du monde, qui servent au dessin, sont justes.
- [Le billboard change ce qu'on voit sans changer la transformation : le gizmo de l'éditeur montre l'orientation du composant, pas celle du dessin] → écrit dans la doc.
- [Le remplacement au vidage doit couvrir tous les chemins qui posent `World`] → la tâche 1.1 les recense ; un test par chemin (plain, quad, texel d'écran, profondeur).
- [Le mode texel d'écran (ADR-0301) suppose un quad projeté en rectangle aligné] → à vérifier en 1.1 : un quad parallèle au plan de l'image devrait y satisfaire, ce n'est pas encore mesuré.

## Migration Plan

Additif : aucune migration. Retrait : supprimer les propriétés ; les fichiers qui portent les nouvelles clés seraient alors ignorés : `StaticSpriteComponent.Load` ne lit que ses clés et `SerializedProperties.Load` que les propriétés marquées (vérifié en 1.1 a).

## Open Questions

| Réf | Question | Recommandation |
|---|---|---|
| Q1 | Où porter la règle : (a) sur `BoneAttachmentComponent` seulement ; (b) sur tout `SceneComponent` (`bAbsoluteRotation`, `bAbsoluteScale` d'Unreal ; `top_level` de Godot). | **(a)** : petit, additif, aucun effet sur le calcul des autres composants. (b) se proposera si un autre composant en a besoin, après la correction d'`Orientation`. |
| Q2 | Forme de l'API : (a) deux booléens `absolute_rotation`, `absolute_scale` à côté de `follow_*` ; (b) une énumération par canal qui remplace `follow_*` (avec migration). | **(a)** : aucun changement des fichiers existants ; la doc écrit la priorité (un canal du monde ignore `follow_*` pour la rotation ou l'échelle de l'attache). |
| Q3 | Position de l'attache dans `WorldMatrixNoScale` sous la règle : (a) la position réelle de l'os, prise sur la chaîne avec échelle, dans les trois matrices ; (b) la translation de la chaîne sans échelle, comme pour les autres composants. | **(a)** : sous la règle, l'attache n'hérite plus de l'échelle ; une caméra ou une source sonore attachée doit être à l'os. (b) garderait l'écart actuel entre les translations des matrices sous un modèle mis à l'échelle. |
| Q4 | Modes du sprite : (a) `None` et `FaceCamera` ; (b) aussi un mode à axe vertical fixe (`BILLBOARD_FIXED_Y` de Godot). | **(a)** : besoin exprimé ; (b) s'ajoute à l'énumération sans changer le format. |
| Q5 | Le mode face à la caméra garde-t-il une rotation propre du sprite dans le plan de l'image (roulis) ? | **Non** : comme Godot, la rotation du sprite est remplacée en entier ; un roulis se proposera s'il est demandé. |
| Q6 | Inclure le mode face à la caméra dans ce changement ou le proposer à part. | **L'inclure** : avec la règle du monde, il couvre le besoin sans que le code de jeu recopie la rotation de la caméra à chaque image ; il est indépendant et ses tâches sont séparées (section 3 de `tasks.md`). |

## Réponses de l'auteur

Le 2026-12-23, l'auteur a approuvé et lancé le changement avec les recommandations :

- Q1 : (a), la règle est portée par `BoneAttachmentComponent` seulement.
- Q2 : (a), deux booléens additifs `absolute_rotation` et `absolute_scale`, faux par défaut.
- Q3 : (a), la position réelle de l'os, prise sur la chaîne avec échelle, dans les trois matrices.
- Q4 : (a), modes `None` et `FaceCamera` seulement.
- Q5 : non, pas de roulis propre du sprite face à la caméra.
- Q6 : le mode face à la caméra est inclus dans ce changement.
