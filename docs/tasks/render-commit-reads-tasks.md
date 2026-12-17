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
- `CasaEngine/Framework/Scene/World/World.cs:888–931,963–973` et `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:157–173` : les horloges automatiques avancent de `FrameTime.DeltaTime` au début de `World.Update` ; les entités se mettent à jour avant le script du monde avec ce même delta. Une horloge manuelle peut au contraire avancer à chaque pas, juste avant le commit.
- `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs:99–153` calcule `commitSeconds = TimeSeconds - max(lateSeconds, 0)`, gère les commits à date identique ou antérieure et le raccord `fromAlpha`. `CasaEngine/Core/Math/IRenderScope.cs:18–26` ne transmet que `keepPrevious` et `fromAlpha` aux cibles. `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:270–340` capture la position **courante** et `IsEnded`, puis lit la courbe au temps interpolé : dater deux commits ne date pas la lecture de la piste.
- `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs:114–145,232–274,291–378,477–529` : `Play` remet le temps autonome à zéro ; un `Update` autonome ajoute le delta entier à `_time`, et la position est `_time × num / den`. La branche pilotée calcule sa position par compte de pas ; la vidéo fournit la sienne. L'arrivée à la dernière image et la fin ne coïncident pas nécessairement : la piste autonome termine quand le numéro entier dépasse `LastFrame`. `CasaEngine/Framework/Scene/Cameras/CameraTrackAsset.cs:442–495` : `TrySample(double, …)` lit la courbe sans allocation, ne fournit rien avant la première clé et conserve la dernière pose après la dernière clé.
- **Contre-exemple déduit de ces chemins** : à 8 images de piste/s, après une référence à `1/8 s`, une mise à jour de `1/4 s` amène la logique à l'image 3. Des commits datés de `2/8 s` et `3/8 s` voient aujourd'hui tous deux 3. À α = 0, le corps présente le pas `2/8 s` mais la caméra lit l'image 3. Ce calcul est un cas de test à reproduire, pas une mesure d'exécution.
- `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:200–230,519–559` et `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs:75–79,270–296` : `CurrentModelPose` reste logique ; `TryGetDrawnJoint` lit le joint en espace modèle composé avec la pose locale interpolée, avant l'inverse de bind. Le même calcul prépare la palette, même si le joint est lu avant le dessin du maillage. Le composant dessiné soumet `WorldMatrixWithScale` et ses options en un seul appel à `AddMesh`.
- `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:34–100,244–251` : les matrices publiques composent le parent de composant puis la racine de l'entité parente, et servent aussi aux bornes. `TryGetPresentedLocalMatrix` est interne et affecte ces lectures ; ce n'est pas un point d'extension limité à la soumission. `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:151–191` conserve matrice, options d'ombre, matériaux, teinte, mélange, opacité et couche dans la commande standard. Il ne faut pas soumettre le disque à part.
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
- Fichiers pressentis : `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs`, `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs`, `CasaEngine.Tests/Scene/RenderInterpolationWorldTests.cs`, `CasaEngine.Tests/Video/CameraTrackComponentTests.cs`, `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs`.
- Étapes :
  1. Faire parvenir la date déjà calculée par `Commit` à la capture opt-in, sans changer l'ordre des cibles, le calcul de l'intervalle ni `fromAlpha`. Même date : maintenir le côté précédent comme avant et lire la même position pour une génération inchangée. Une date antérieure assimilée à la même date ne rembobine pas la capture.
  2. Distinguer l'alignement temporel de présentation de l'avance de `_time` : pour une génération autonome, relier une date de l'horloge à un temps connu de piste, puis convertir en position `secondes × num / den`. Ne pas déduire cet alignement de la paire `horloge.TimeSeconds` / `_time` au moment d'un commit historique : avec une horloge manuelle, l'une peut être au pas historique et l'autre à la fin de la mise à jour. Ne jamais écrire `_time`, reposer la caméra de logique, appeler `Update` ou déclencher fin, événements ou suivi logique depuis la capture.
  3. Garder les instantanés de positions et l'échantillonnage ADR-0342, dont les getters de vue et d'optique et le suivi dessiné. Initialiser les deux côtés d'une coupe à la première position datée valide, pas à une position logique plus tardive. Définir la fin du snapshot d'après **sa** date, pas d'après `IsEnded` lu après le gros `Update`. Appliquer O2 et O3 aux premières clés, fin, reprises, resets et changements de propriétaire. Les chemins piloté, vidéo et autonome sans le nouvel opt-in restent inchangés.
- Validation :
  - Une mise à jour réelle du monde, sans `Draw` entre commits : à une piste linéaire de 8 images/s avec `X = 10 + 10 × image`, référence à `1/8 s`, delta de `1/4 s`, commits à `2/8 s` et `3/8 s`. À la sortie, alpha 0 donne **X = 30**, puis à ¼, ½, ¾ et 1 **32,5 / 35 / 37,5 / 40** ; la logique garde X = 40, la position de piste 3, le même temps, les mêmes états et la même optique avec/sans opt-in. Vérifier les deux positions capturées par les extrémités, ainsi que l'œil, la rotation et l'optique animée lus par les getters et la vue. L'ancien branchement compile et donne X = 40 aux deux extrémités.
  - Refaire avec deux dates obtenues par `Commit(lateSeconds)` sur horloge déjà avancée, puis avec horloge manuelle avancée jusque chaque pas et `Commit()`. Couvrir un ratio de piste non unitaire, `step` et Hermite, un raccourcissement d'intervalle, deux dates identiques, un gel du temps, une première clé retardée, une fin franchie par la même mise à jour qui contient encore un pas antérieur à la fin, et une reprise du même asset. Vérifier le retour au chemin ordinaire après arrêt, remplacement ou changement d'horloge et garder les témoins `CameraShot`, piste pilotée et vidéo.
- Commit : `feat(rendering): sample standalone camera tracks at presentation commits`

## Phase 2 — Placement d'un composant au dessin

### ⏳ T2.1 — Soumettre un enfant au XZ du joint dessiné

- Objectif : changer le seul argument de matrice de la soumission standard de l'enfant opt-in.
- Fichiers pressentis : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine.Tests/Rendering/RenderInterpolationDrawPathTests.cs`, `CasaEngine.Tests/Rendering/SkinnedMeshBlendOverrideGpuTests.cs`.
- Étapes :
  1. Choisir la liaison runtime selon O4. Résoudre le joint hors dessin. Dans la portée de la source, lire `TryGetDrawnJoint` ; prendre sa translation déjà composée en espace modèle, pas la translation locale de l'os, sa position monde, les matrices skinning ou un lerp de deux positions de joint. Limiter la liaison à un parent spatial dont le local de l'enfant est dans ce même repère. Remplacer X et Z dans une matrice **par valeur**, garder Y, rotation et échelle de l'enfant, puis appliquer le parent dessiné une seule fois par la composition standard.
  2. Passer cette matrice à l'unique `AddMesh` du composant : aucun second chemin de dessin. Ne pas modifier `LocalTransform`, `TryGetPresentedLocalMatrix` pour cette liaison, les getters publics, les bornes, la palette ou les options du renderer. S'assurer qu'une résolution absente ne conserve pas de position ni d'index d'un squelette précédent.
- Validation :
  - Squelette minimal à deux joints : le parent du joint passe de l'identité à −90° autour de Y, le joint a une translation locale `(2, 3, 0)`, l'enfant garde `Y = 0,25`. En ordre XZ local, le dessiné doit donner `(2, 0)`, `(√2, √2)`, `(0, 2)` à α = 0, ½ et 1. Le lerp de translations donnerait `(1, 1)` au milieu. Le chemin standard sans liaison compile et garde le XZ écrit en logique `(0, 2)` ; le test échoue sur le XZ soumis. Vérifier aussi un parent de scène translaté, tourné et mis à l'échelle, ainsi que la rotation et l'échelle propres de l'enfant. Lire avant et après préparation de la palette et dessin du parent ; comparer ce qui est soumis réellement et les lectures `LocalPosition`, matrice monde et bornes avec/sans liaison, en portée et hors portée.
  - Vérifier portée fermée ou désactivée, source ou joint indisponible, squelette remplacé et détachement. Prouver l'absence de mutation avec le garde de transform actif en Debug. Vérifier par le chemin standard en GPU la présence aux pixels du placement dessiné, l'absence à l'ancienne position et l'égalité de la couleur mélangée avec un composant témoin placé au même endroit, avec une option de mélange et une opacité discriminantes (O5).
- Commit : `feat(rendering): place a drawn child from its skinned joint`

## Phase 3 — Démo, documentation et vérification

### ⏳ T3.1 — Montrer le rattrapage et le placement de l'enfant

- Objectif : rendre les deux différences observables sans nouvelle démo.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneDrivenCameraDemo.cs`, `docs/engine/render-interpolation.md`, `docs/engine/camera-behaviour-components.md`, `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Enrichir le mode autonome de la démo : provoquer une mise à jour qui avance la piste une seule fois et valide au moins deux pas distincts, sans réécrire le mode piloté témoin. Afficher les dates des pas et la différence entre le rendu et la logique, avec et sans opt-in. Ajouter un disque enfant utilisant la soumission standard et rendre son XZ dessiné visible à côté du témoin de logique.
  2. Documenter l'ordre des opérations, l'alignement et la durée de vie de l'opt-in, le repère du joint et les limites des bornes logiques.
- Validation : lancer `CutsceneDrivenCameraDemo`, consigner le rattrapage dans une seule mise à jour, les deux dates, l'alignement du disque et le témoin sans opt-in ; lancer `CutsceneCameraShotDemo` comme témoin de reprise de propriété. Les captures fixes ne prouvent pas la fluidité : distinguer la recette manuelle de la preuve numérique.
- Commit : `docs(rendering): demonstrate dated camera reads and drawn child placement`

### ⏳ T3.2 — Vérifier l'isolation, les contre-épreuves et le coût

- Objectif : rejouer indépendamment la validation sans corriger le code examiné.
- Sources : commits T1.1 à T3.1, mesures, contre-épreuves et démos.
- Étapes :
  1. Rejouer les tests ciblés et les contre-épreuves ; vérifier qu'elles compilent puis échouent sur les valeurs voulues, et que les fenêtres d'allocation traitent de nouvelles données.
  2. Contrôler que la piste ne prend pas de retard sur son pas logique, que l'enfant ne devient pas un suiveur de logique et que le renderer garde ses paramètres et ses états GPU.
- Validation : verdict motivé avec chiffres, résultats GPU exécutés et reste éventuel à l'œil. L'ADR reste `Proposed` tant que l'auteur n'a pas décidé.
- Commit : `docs(rendering): record independent render commit read verification`

## Points ouverts

À trancher ensemble à l'approbation. Une réponse manquante qui change l'implémentation bloque la tâche concernée.

| Réf | Question et recommandation | Tâche concernée |
|---|---|---|
| O1 | Quelle base approuver ? Recommandation : `0e845296b`, `main` local observé et base qui contient ADR-0342. Ne pas déplacer la branche ni lancer sans accord. | T0.1 |
| O2 | Comment relier temps de présentation et temps autonome ? Recommandation : opt-in runtime distinct de `SampleCameraTrackAtRenderTime`, qui reste requis pour la lecture au dessin ; le propriétaire fournit pour le play en cours une date de cette horloge et le temps de piste correspondant (typiquement le zéro du `Play`). Le même contrat vaut pour une horloge automatique et une manuelle ; aucune synchronisation implicite de deux horloges ni ajustement de l'avance autonome. Valider à la configuration les références et les dates finies ; ne pas changer les signatures existantes. | T1.1 |
| O3 | Que faire aux frontières de la lecture datée ? Recommandation : sans échantillon avant la première clé ou hors de la génération liée, garder le chemin ordinaire, sans inventer d'historique ; ne pas extrapoler au-delà du temps réellement atteint. Une première position valide est une coupe. Après la dernière clé, tenir sa valeur et marquer la fin de présentation seulement au passage daté de la fin de cette génération. Un reset de transform coupe le segment interpolé sans redater le play ; arrêt explicite, nouveau play, prise de contrôle, détachement ou changement d'horloge invalident la liaison. | T1.1 |
| O4 | Où placer et limiter l'opt-in du joint ? Recommandation : liaison de dessin typée, non sérialisée, sur le composant rendu, avec source `SkinnedMeshComponent` et index résolu. Premier consommateur : la soumission du maillage à squelette, enfant spatial direct dans le repère du maillage source (parent de composant ou racine de l'entité parente), sans conversion arbitraire entre repères. Valider une configuration invalide au branchement ; sans portée active ou si la source, la pose, le parent ou la définition ont changé, utiliser la soumission ordinaire jusqu'à une liaison valide, sans diagnostic par dessin. Ne pas étendre le mécanisme à tous les getters ou à tous les renderers. | T2.1 |
| O5 | Quelle preuve visuelle est nécessaire ? Recommandation : un cas GPU ciblé sur `SkinnedMeshComponent.Draw` et le renderer standard, en reprenant le harnais des tests de mélange (pas un appel direct à `AddMesh` dans le candidat), et la démo existante pour le déplacement et le rattrapage. Si l'environnement ignore le test GPU, garder la validation en 🧪. | T2.1, T3.1 |

## Hors périmètre

- Réécriture du déroulement autonome, du skinning, de `CameraShot`, du suivi audio, des ancres figées d'effets, des politiques de culling ou de la logique de placement.
- Attache complète de squelette, graphe d'attache, conversion arbitraire d'espaces, nouveau format d'asset, nouvelle horloge vidéo ou nouveau renderer.
- Intégration dans une application, changement de pointeur, publication ou fusion.
