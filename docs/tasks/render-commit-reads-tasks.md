# Plan agent IA — Lectures au commit de présentation et placement au dessin

L'auteur a demandé ce plan le 2026-12-17. **Rédaction autorisée, exécution non autorisée.** Les décisions D1 à D4 fixent le périmètre, pas le contrat d'API ni la base d'exécution. Décision proposée : [ADR-0343](../decisions/0343-read-autonomous-tracks-at-commits-and-place-drawn-children.md), en complément d'[ADR-0323](../decisions/0323-logic-steps-are-drawn-interpolated.md) et d'[ADR-0342](../decisions/0342-read-joints-and-camera-tracks-at-render-time.md).

Ce fichier doit être mis à jour pendant l'exécution : l'icône au début de chaque tâche indique son statut courant.

> **Avant le code** : soumettre ensemble les points ouverts, puis attendre l'approbation et l'ordre explicite de lancement.
> **Après lancement** : exécuter tâche par tâche et s'arrêter sur ⚠️ Blocked.

## Objectif

Capturer à chacun des commits d'une horloge de présentation la position de la piste caméra autonome à la date de ce commit, même si la logique de la piste a déjà avancé une seule fois pour toute la mise à jour. Le dessin continue d'évaluer la courbe entre les positions capturées ; aucun commit ne fait avancer la lecture et toutes les valeurs de logique restent celles d'aujourd'hui.

Poser un composant enfant, par exemple un disque, à partir de la translation XZ du joint composé réellement dessiné. Seule la matrice de la soumission standard du composant change ; son Y, sa rotation, son échelle et ses options de mélange restent les siens. Ni `LocalPosition` ni les lectures de transform des autres systèmes ne sont modifiées par ce placement.

**Équivalent moderne.** Unity permet d'[évaluer un graphe à un temps choisi](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Playables.PlayableDirector.Evaluate.html) ; ici on reprend le choix explicite de l'instant, mais on évalue seulement la courbe de rendu, sans réévaluer un graphe de jeu. Unreal [distingue l'état du composant des données de rendu](https://dev.epicgames.com/documentation/en-us/unreal-engine/threaded-rendering-in-unreal-engine) et propose des [points d'attache sur le squelette](https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-sockets-in-unreal-engine). Godot propage les [transforms locaux interpolés aux enfants](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/advanced_physics_interpolation.html) et peut [attacher un nœud à un os](https://docs.godotengine.org/en/stable/classes/class_boneattachment3d.html). Ici on garde la portée de rendu existante, sans nouveau thread, et on restreint l'attache à deux axes de translation, uniquement à la soumission : une attache complète déplacerait aussi la logique ou inclinerait le disque.

## État vérifié du dépôt (2026-12-17)

- `git status --short --branch` : `chantier/render-commit-reads`, arbre propre avant rédaction. `git rev-parse HEAD main` : deux fois `0e845296b2c447f50f869f5519581f18ba7791d3`, fusion locale du chantier ADR-0342. Ce constat ne vaut pas accord sur la base d'exécution (O1).
- `CasaEngine/Framework/Scene/World/World.cs:187,888–931,963–973` et `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:157–173` : `UpdateSequence` augmente et les horloges automatiques avancent de `FrameTime.DeltaTime` au début de `World.Update`. Le mode et les systèmes du monde tournent avant les entités et peuvent déjà committer. Une entité ne reçoit ce delta que si sa politique de tick et son état le permettent. Le script du monde tourne après les entités. Une horloge manuelle peut avancer à un autre pas, juste avant le commit.
- `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs:51–69,99–153` calcule `commitSeconds = TimeSeconds - max(lateSeconds, 0)`, gère les commits à date identique ou antérieure et le raccord `fromAlpha` ; `_lastCommitSeconds` est privé. `CasaEngine/Core/Math/IRenderScope.cs:18–26` ne transmet que `keepPrevious` et `fromAlpha` aux cibles. `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:270–340` capture la position **courante** et `IsEnded`, puis lit la courbe au temps interpolé : dater deux commits ne date pas la lecture de la piste.
- `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs:114–145,232–274,291–378,477–529` : `Play` remet le temps autonome à zéro ; un `Update` autonome ajoute le delta entier à `_time`, et la position est `_time × num / den`. La branche pilotée calcule sa position par compte de pas ; la vidéo fournit la sienne. L'arrivée à la dernière image et la fin ne coïncident pas nécessairement : la piste autonome termine quand le numéro entier dépasse `LastFrame`. `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:442–495` : `TrySample(double, …)` lit la courbe sans allocation, ne fournit rien avant la première clé et conserve la dernière pose après la dernière clé.
- **Contre-exemple déduit de ces chemins** : à 8 images de piste/s, après une référence à `1/8 s`, une mise à jour de `1/4 s` amène la logique à l'image 3. Des commits datés de `2/8 s` et `3/8 s` voient aujourd'hui tous deux 3. À α = 0, le corps présente le pas `2/8 s` mais la caméra lit l'image 3. Ce calcul est un cas de test à reproduire, pas une mesure d'exécution.
- `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:200–230,519–559` et `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs:75–79,270–296` : `CurrentModelPose` reste logique ; `TryGetDrawnJoint` lit le joint en espace modèle composé avec la pose locale interpolée, avant l'inverse de bind. Le même calcul prépare la palette, même si le joint est lu avant le dessin du maillage. Le composant dessiné soumet `WorldMatrixWithScale` et ses options en un seul appel à `AddMesh`.
- `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:34–100,244–251,789–801` et `CasaEngine/Framework/Scene/Entities/Entity.cs:820–835` : un enfant de composant passe par `Parent.WorldMatrixWithScale` et une racine d'entité enfant par `Owner.Parent.RootComponent.WorldMatrixWithScale`. Ces getters servent aussi aux bornes et consultent `TryGetPresentedLocalMatrix` ; une racine de maillage à squelette suit la branche ordinaire `LocalTransform.LocalMatrixWithScale`, qui lit l'état interpolé dans sa portée (`CasaEngine/Core/Math/LocalTransform.cs:15–25`). `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:151–191` conserve matrice, options d'ombre, matériaux, teinte, mélange, opacité et couche dans la commande standard. Il ne faut pas soumettre le disque à part.
- `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:905–922` réinitialise déjà l'interpolation aux coupes de `CameraShot` sur la même horloge. `CasaEngine/Framework/Effects/VisualEffectRuntime.cs:797–818` ne relit pas une ancre résolue une fois si elle n'est pas suivie. Ces chemins ne sont pas à étendre.
- `CasaEngine.Demos/Demos/CutsceneDrivenCameraDemo.cs:181–235,367–412,450–469,531–535` : la démo fait déjà des commits datés, projette un repère de joint et propose un mode autonome ; dans ce mode le composant de piste est avancé explicitement à chaque pas de la démo. Ce mode seul ne reproduit donc pas la panne visée.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | La piste autonome peut être lue à la date de chaque commit de présentation, y compris en rattrapage. Ni son avance autonome, ni les lectures et la progression de logique ne changent. |
| D2 | Un composant enfant peut être dessiné avec le XZ du joint composé dessiné ; aucun écrit de transform dans la portée, aucun changement de position de logique ni de lecture par les autres systèmes ; soumission standard, mélange compris. |
| D3 | Deux comportements opt-in, 0 octet managé en régime établi, et contre-épreuves compilables qui échouent sur les valeurs. |
| D4 | Plan et ADR `Proposed` autorisés le 2026-12-17. Aucun code ni lancement, push ou fusion à ce stade. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/render-commit-reads`**, créée depuis `main`. Ne jamais committer sur `main`, changer de base sans accord, pousser ou fusionner.
- **Une tâche à la fois** : `⏳` → `🚧` → `✅`, `🧪` ou `⚠️`, avec note de validation et mise à jour du plan dans le même commit. Un commit atomique et compilable par tâche, message anglais ; indexer les fichiers un à un. Ne pas laisser de `🚧` en fin de session.
- **Ne rien inventer.** Si un arbitrage ou un fait nécessaire manque, passer la tâche en ⚠️, écrire la question dans « Points ouverts » et s'arrêter. Aucune option proposée n'est acquise.
- **Build et tests** avant `✅` dès que du code est touché. Noter exactement les validations indisponibles en `🧪`. Plan en français ; code, messages de commit, documentation technique et ADR en anglais.
- Ne pas allouer dans les chemins chauds, ne pas muter un transform pendant le dessin, ne pas introduire de dépendance ni changer la sérialisation. Restaurer les états GPU temporaires.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : modification locale en cours.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : validé et committé.
- ⚠️ Blocked : décision manquante ou erreur non résolue.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sans régression ; distinguer un test GPU exécuté d'un test ignoré. `bash Tools/check-docs.sh --strict` pour les documents livrés.
- Mesurer séparément le chemin de commit caméra et le chemin de dessin opt-in de chaque ajout, du premier calcul à la soumission ou à la lecture par `RenderFrameFactory`. Préchauffer JIT, buffers et files, puis utiliser `CasaEngine.Tests/AllocationWindow.cs` et `GC.GetAllocatedBytesForCurrentThread` sur au moins 1 000 passages avec vraies nouvelles valeurs, commits rattrapés, portées et alphas variables. Pas d'assertion, de journal, de chargement ni d'allocation d'un autre système dans la fenêtre. Attendu : **0 octet** ; un résultat sur une relecture du seul cache ne suffit pas.
- Pour chaque besoin, faire compiler une contre-épreuve en redirigeant le nouveau branchement vers le chemin existant et démontrer l'échec sur une valeur. Restaurer le chemin correct. Exiger l'identité des lectures et des états de logique avec/sans opt-in ou dessin ; tolérance `1e-5` pour les petites scènes de rendu hors valeurs exactes de la fixture.

## Phase 0 — Base et témoins

### ⏳ T0.1 — Figer le point de comparaison

- Objectif : consigner le SHA approuvé et l'état de référence, sans modifier le moteur.
- Sources : [Lectures au temps de rendu](render-time-reads-tasks.md), `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`, `CasaEngine.Tests/Cutscenes/ManualClockCameraTrackTests.cs`, `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs`, `CasaEngine.Tests/Rendering/SkinnedMeshBlendOverrideGpuTests.cs`.
- Étapes :
  1. Après accord sur O1 et ordre de lancement, relever SHA et état Git ; identifier les sélecteurs ciblés et l'environnement GPU disponible.
  2. Noter les résultats de base et les éventuels échecs préexistants, sans correction hors périmètre.
- Validation : build runtime et tests ciblés ; consigner le résultat des témoins, y compris GPU.
- Commit : `docs(rendering): record render commit read baseline`

## Phase 1 — Lecture de piste au commit

### ⏳ T1.1 — Capturer la position autonome à la date du pas

- Objectif : donner à deux commits successifs les deux positions de piste qui correspondent aux pas capturés, même sans dessin entre eux.
- Fichiers : `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs` (accesseur interne de date, pas de changement à `IRenderInterpolated`), `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs`, `CasaEngine.Tests/Scene/RenderInterpolationWorldTests.cs`, `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`, `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs`.
- Étapes :
  1. Ajouter sur `RenderInterpolationClock` un accesseur **interne en lecture seule**, réservé aux cibles pendant la boucle `CaptureStep`, qui lit `_lastCommitSeconds` après application de `sameInstant`. La caméra opt-in lit cet accesseur sur son horloge attachée. Les commits identiques ou antérieurs y voient la même date effective ; `keepPrevious` maintient le côté précédent, sauf coupe explicite, et `fromAlpha` reste inchangé. Ce canal réutilise la date déjà calculée ; élargir l'interface interne ferait modifier toutes ses implémentations alors que seule la caméra en a besoin.
  2. Appliquer la conversion O2 en double, sans refaire l'alignement depuis l'état courant à chaque commit. Pour O3, mémoriser le temps de piste avant la première avance positive de la mise à jour et l'`UpdateSequence` correspondant, ainsi que l'`UpdateSequence` de la fin naturelle. Toujours borner au temps atteint `_time`. La borne de retard est le temps déjà atteint **avant cette mise à jour**, moins un pas nominal de présentation, ramené à zéro ; si la piste n'a pas encore avancé ou ne s'est pas mise à jour dans cette séquence, partir du temps courant. Une demande dans le play mais antérieure à cette borne recale les deux snapshots au temps atteint plutôt que de rejouer un passé périmé. Garder la position capturée non décroissante dans le même play : un recalage ne permet pas de rejouer des poses plus anciennes quand l'horloge les atteint ensuite. À date effective égale et état de piste inchangé, la capture reste identique ; après une nouvelle avance, seul un autre commit de même date peut remplacer le côté courant.
  3. Garder l'échantillonnage ADR-0342, dont les getters de vue et d'optique et le suivi dessiné. Dans la mise à jour où la piste se termine, conserver les commits historiques dans la fenêtre valide : seule une lecture résolue qui atteint la fin est terminale, pas toute lecture qui voit `IsEnded`. Sinon, capturer la dernière clé et marquer le snapshot terminal au plus tard au premier commit d'une mise à jour ultérieure, même si sa date convertie reste en retard. Ne jamais créer un commit depuis l'avance ou le dessin, écrire `_time`, reposer la caméra de logique, ni déclencher la fin logique, les événements ou le suivi logique depuis la capture. Les chemins piloté, vidéo et autonome sans le nouvel opt-in restent inchangés.
- Validation :
  - Une mise à jour réelle du monde, sans `Draw` entre commits : à une piste linéaire de 8 images/s avec `X = 10 + 10 × image`, référence à `1/8 s`, delta de `1/4 s`, commits à `2/8 s` et `3/8 s`. À la sortie, alpha 0 donne **X = 30**, puis à ¼, ½, ¾ et 1 **32,5 / 35 / 37,5 / 40** ; la logique garde X = 40, la position de piste 3, le même temps, les mêmes états et la même optique avec/sans opt-in. Vérifier les deux positions capturées par les extrémités, ainsi que l'œil, la rotation et l'optique animée lus par les getters et la vue. L'ancien branchement compile et donne X = 40 aux deux extrémités.
  - Refaire avec `Commit(lateSeconds)` sur horloge déjà avancée et avec `Commit()` sur une horloge manuelle avancée à chaque pas. À temps de piste inchangé, injecter en plus un commit de date identique puis antérieure à la dernière : même capture courante et même historique précédent, sans lecture à la date brute. Couvrir un ratio de piste non unitaire, `step` et Hermite, un raccourcissement d'intervalle, un gel du temps, une première clé retardée et une reprise du même asset. Vérifier le retour au chemin ordinaire après arrêt, remplacement ou changement d'horloge ; garder les témoins `CameraShot`, piste pilotée et vidéo.
  - **Piste active non mise à jour** : une politique conditionnelle saute son update (ne pas désactiver l'entité, ce qui arrête la piste). Horloge à `3/8 s`, piste restée à `1/8 s` : X = 20 au nouvel instantané. Quand la piste est de nouveau mise à jour et atteint `2/8 s`, avec l'horloge encore en avance, X = 30 sans avance due à `Commit` ou à `Draw`.
  - **Horloge manuelle plus lente** : avec pas nominal `1/8 s`, piste déjà à `5/8 s` avant une mise à jour qui l'avance à `6/8 s`, la borne vaut `4/8 s`. Un commit manuel à `2/8 s` recale les deux côtés à X = 70, pas à X = 30. Un commit suivant à `5/8 s` ne redescend pas à X = 60. Vérifier aussi la borne incluse : sur un témoin sans ce recalage préalable, la date `4/8 s` reste lisible et donne X = 50. Vérifier le retard ici, pas seulement en T3.2.
  - **Commit avant l'update de la piste** : le mode du monde commite à `3/8 s` alors que la piste est à `1/8 s`. La seule capture vaut X = 20, même après l'update qui fait passer la logique à X = 40. Une variante ajoute un commit du script à la même date après cet update : seul le côté courant devient X = 40, le côté précédent est conservé. Aucun commit caché ni correction rétroactive.
  - **Fin logique pendant le rattrapage** : dernière clé à l'image 5, fin à `6/8 s`. Un update de `4/8 s` à `6/8 s` termine la logique, mais les commits à `4/8 s` et `5/8 s` capturent encore X = 50 et X = 60 sans marque terminale. Si l'horloge manuelle n'est qu'à `11/16 s` lors de son premier commit d'une mise à jour ultérieure, sa date est encore dans la fenêtre (`5/8…6/8 s`) mais antérieure à la fin : capturer X = 60 **comme position terminale**, puis vérifier la libération de la source au terme de l'intervalle final. Comparer les états, poses et temps de logique dans tous ces cas avec/sans opt-in ; à dates alignées, le commit du pas courant atteint le temps logique exact.
- Commit : `feat(rendering): sample standalone camera tracks at presentation commits`

## Phase 2 — Placement d'un composant au dessin

### ⏳ T2.1 — Soumettre un enfant au XZ du joint dessiné

- Objectif : changer le seul argument de matrice de la soumission standard de l'enfant opt-in.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs`, `CasaEngine.Tests/Rendering/SkinnedMeshBlendOverrideGpuTests.cs`.
- Étapes :
  1. Choisir la liaison runtime selon O4. Résoudre le joint hors dessin. Dans la portée de la source, lire `TryGetDrawnJoint` ; prendre sa translation déjà composée en espace modèle, pas la translation locale de l'os, sa position monde, les matrices skinning ou un lerp de deux positions de joint. Limiter la liaison à un parent spatial dont le local de l'enfant est dans ce même repère. Remplacer X et Z dans une matrice **par valeur**, garder Y, rotation et échelle de l'enfant, puis appliquer le parent dessiné une seule fois par la composition standard.
  2. Passer cette matrice à l'unique `AddMesh` du composant : aucun second chemin de dessin. Ne pas modifier `LocalTransform`, `TryGetPresentedLocalMatrix` pour cette liaison, les getters publics, les bornes, la palette ou les options du renderer. S'assurer qu'une résolution absente ne conserve pas de position ni d'index d'un squelette précédent.
- Validation :
  - Squelette minimal à deux joints : le parent du joint passe de l'identité à −90° autour de Y, le joint a une translation locale `(2, 3, 0)`, l'enfant garde `Y = 0,25`. En ordre XZ local, le dessiné doit donner `(2, 0)`, `(√2, √2)`, `(0, 2)` à α = 0, ½ et 1. Le lerp de translations donnerait `(1, 1)` au milieu. Le chemin standard sans liaison compile et garde le XZ écrit en logique `(0, 2)` ; le test échoue sur le XZ soumis.
  - Rejouer ce cas sur **les deux topologies réelles** : (a) `source.AddChildComponent(composant)` sous l'entité racine, chemin `Parent` ; (b) `source.Owner.AddChild(entité)` avec le composant comme `RootComponent` de l'entité enfant, sans `Parent` de composant, chemin `Owner.Parent.RootComponent`. Dans les deux cas, la source est le maillage **racine** attaché à l'horloge ; déplacer sa racine de X = 10 à 14, la tourner de 0 à +90° autour de Y et lui donner l'échelle non unitaire `(2, 3, 4)`. À α = ½, `WorldMatrixWithScale` de la source doit lire la racine présentée par le chemin standard, et la translation monde soumise de l'enfant doit être **`(18 ; 0,75 ; 2)`** (le décalage modèle `(√2 ; 0,25 ; √2)` est mis à l'échelle et tourné une seule fois). Vérifier que la rotation et l'échelle propres de l'enfant restent les siennes. Lire avant et après préparation de la palette et dessin du parent ; comparer la matrice soumise et les lectures `LocalPosition`, matrice monde et bornes avec/sans liaison, en portée et hors portée.
  - Dans la topologie (b), refuser le branchement si la source proposée est un autre maillage non racine de l'entité parente, même si ce maillage est valide et possède le joint : avec un transform local non identité, son repère n'est pas celui du composant enfant. Après refus, vérifier la soumission ordinaire sans position empruntée à cette source.
  - Vérifier portée fermée ou désactivée, source ou joint indisponible, squelette remplacé et détachement. Prouver l'absence de mutation avec le garde de transform actif en Debug. Vérifier par le chemin standard en GPU la présence aux pixels du placement dessiné, l'absence à l'ancienne position et l'égalité de la couleur mélangée avec un composant témoin placé au même endroit, avec une option de mélange et une opacité discriminantes (O5).
- Commit : `feat(rendering): place a drawn child from its skinned joint`

## Phase 3 — Démo, documentation et vérification

### ⏳ T3.1 — Montrer le rattrapage et le placement de l'enfant

- Objectif : rendre les deux différences observables sans nouvelle démo.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneDrivenCameraDemo.cs`, `docs/engine/render-interpolation.md`, `docs/engine/camera-behaviour-components.md`, `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Enrichir le mode autonome de la démo : provoquer une mise à jour qui avance la piste une seule fois et valide au moins deux pas distincts, sans réécrire le mode piloté témoin. Afficher les dates des pas et la différence entre le rendu et la logique, avec et sans opt-in. Ajouter un disque enfant utilisant la soumission standard et rendre son XZ dessiné visible à côté du témoin de logique.
  2. Documenter l'ordre des opérations, l'alignement, la borne de retard, la fin de présentation et la durée de vie de l'opt-in, le repère du joint et les limites des bornes logiques.
- Validation : lancer `CutsceneDrivenCameraDemo`, consigner le rattrapage dans une seule mise à jour, les deux dates, l'alignement du disque et le témoin sans opt-in ; lancer `CutsceneCameraShotDemo` comme témoin de reprise de propriété. Les captures fixes ne prouvent pas la fluidité : distinguer la recette manuelle de la preuve numérique.
- Commit : `docs(rendering): demonstrate dated camera reads and drawn child placement`

### ⏳ T3.2 — Vérifier l'isolation, les contre-épreuves et le coût

- Objectif : rejouer indépendamment la validation sans corriger le code examiné.
- Sources : commits T1.1 à T3.1, mesures, contre-épreuves et démos.
- Étapes :
  1. Rejouer les tests ciblés et les contre-épreuves ; vérifier qu'elles compilent puis échouent sur les valeurs voulues, et que les fenêtres d'allocation traitent de nouvelles données.
  2. Contrôler que la piste ne prend pas de retard à date alignée et que les écarts et la fin restent bornés dans T1.1 ; vérifier que l'enfant ne devient pas un suiveur de logique et que le renderer garde ses paramètres et ses états GPU.
- Validation : verdict motivé avec chiffres, résultats GPU exécutés et reste éventuel à l'œil. L'ADR reste `Proposed` tant que l'auteur n'a pas décidé.
- Commit : `docs(rendering): record independent render commit read verification`

## Points ouverts

À trancher ensemble à l'approbation. Une réponse manquante qui change l'implémentation bloque la tâche concernée.

| Réf | Question et recommandation | Tâche concernée |
|---|---|---|
| O1 | Quelle base approuver ? Recommandation : `0e845296b`, `main` local observé et base qui contient ADR-0342. Ne pas déplacer la branche ni lancer sans accord. | T0.1 |
| O2 | Comment relier temps de présentation et temps autonome ? Recommandation : opt-in runtime distinct de `SampleCameraTrackAtRenderTime`, toujours requis au dessin. Pour le play autonome courant dans le monde, le propriétaire donne une date `c0` et son temps de piste `t0` (typiquement le zéro du `Play`). **Une seconde de l'horloge vaut une seconde de piste** : temps demandé = `t0 + (date effective − c0)` ; position = `temps résolu × num / den`. Même convention pour l'horloge manuelle et automatique du monde, sans déduire une vitesse de l'écart ni modifier l'avance autonome. Valider les références et la finitude des valeurs au branchement. Lire la date effective dans l'accesseur interne de T1.1 ; ne changer aucune signature existante. | T1.1 |
| O3 | Que faire lorsque les temps divergent ou aux frontières ? Recommandation : limiter la demande au temps atteint. Autoriser le rattrapage dans la fenêtre de T1.1 (avance de cette mise à jour et un pas nominal de marge), puis recaler au temps atteint sans rembobiner si la demande est plus ancienne. Hors de la génération liée, à une date convertie antérieure au départ du play, ou sans échantillon avant la première clé, garder le chemin ordinaire ; une première position valide est une coupe. La fin est à `(LastFrame + 1) × den / num` secondes : tenir la dernière clé, marquer la fin à la lecture résolue qui atteint cette date, ou au plus tard au premier commit d'une mise à jour ultérieure si la logique est déjà en fin naturelle. Un reset de transform coupe sans redater le play ; arrêt explicite, nouveau play, prise de contrôle, détachement ou changement d'horloge invalident la liaison. | T1.1 |
| O4 | Où placer et limiter l'opt-in du joint ? Recommandation : liaison de dessin typée, non sérialisée, sur le composant rendu, avec source `SkinnedMeshComponent` et index résolu. Premier consommateur : un maillage à squelette soumis comme enfant spatial direct. Pour un enfant de composant, la source doit être son `Parent` ; pour la racine d'une entité enfant sans `Parent` de composant, elle doit être `Owner.Parent.RootComponent`, pas un autre composant de l'entité parente. Refuser les chemins ambigus au branchement ; sans portée active ou si la source, la pose, le parent ou la définition ont changé, utiliser la soumission ordinaire jusqu'à une liaison valide, sans diagnostic par dessin. Ne pas étendre le mécanisme à tous les getters ou à tous les renderers. | T2.1 |
| O5 | Quelle preuve visuelle est nécessaire ? Recommandation : un cas GPU ciblé sur `SkinnedMeshComponent.Draw` et le renderer standard, en reprenant le harnais des tests de mélange (pas un appel direct à `AddMesh` dans le candidat), et la démo existante pour le déplacement et le rattrapage. Si l'environnement ignore le test GPU, garder la validation en 🧪. | T2.1, T3.1 |

## Hors périmètre

- Réécriture du déroulement autonome, du skinning, de `CameraShot`, du suivi audio, des ancres figées d'effets, des politiques de culling ou de la logique de placement.
- Attache complète de squelette, graphe d'attache, conversion arbitraire d'espaces, nouveau format d'asset, nouvelle horloge vidéo ou nouveau renderer.
- Intégration dans une application, changement de pointeur, publication ou fusion.
