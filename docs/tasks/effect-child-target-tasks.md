# Plan agent IA — Cible enfant d'un effet visuel

Plan d'exécution complémentaire au [plan des assets d'effet visuel](effect-assets-tasks.md).
Décision proposée : [ADR-0361](../decisions/0361-visual-effects-target-child-entities.md). Plan et contrat approuvés et code lancé par l'auteur le 2026-12-16.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Une `.vfx` peut désigner, sous l'entité qu'elle cible déjà par nom ou rôle, un enfant ou un descendant nommé. Un élément `bound_meshes` agit sur ce descendant ; un maillage ou des particules peuvent y prendre leur ancre et suivre sa position dans le monde. Une cible absente fait échouer le démarrage avec un diagnostic. Sans chemin, le comportement ne change pas.

## État vérifié du dépôt (2026-12-16)

- Base demandée : `main` à `2f62c0b18` (`git rev-parse main`) ; arbre propre à la création (`git status --short --branch`).
- [ADR-0351](../decisions/0351-visual-effect-assets.md) définit les cibles de `bound_meshes`, les ancres et le contrat d'échec. `VisualEffectRuntime.cs:439-503` ne collecte que les composants portés par la cible ; `ResolveEntity` limite le nom et le rôle aux racines via `CutsceneActionCoroutineFactory.cs:2563-2588`.
- `Entity.AddChild` attache un enfant sans l'ajouter à `World.Entities` (`Entity.cs:820-836`, `World.cs:392-410`, `WorldChildEntityInWorldListTests.cs:101-116`). Le contrôle de présence est réutilisé après le démarrage pour `bound_meshes` et pour relire une ancre (`VisualEffectRuntime.cs:660-698,763-775,831-841,935-953`). Modifier seulement `ResolveEntity` ne suffit donc pas.
- Le transform mondial d'un composant racine compose celui de son entité parente (`SceneComponent.cs:34-49`). L'ancre réutilise la lecture de la position mondiale du composant racine ou de l'os (`CutsceneActionCoroutineFactory.cs:1631-1656`).
- [ADR-0350](../decisions/0350-logic-steps-are-drawn-interpolated.md) distingue la transformation logique de la transformation interpolée lue dans la portée de rendu. Pour `PlayClip` au pas, `DriveAnimation` pose l'état logique à `start + (k + 0,5) / cadence × vitesse`, tandis que `SetRenderAnimationTime` fournit l'instant de la clé entière au rendu (`CutsceneActionCoroutineFactory.cs:1106-1127`). Le lecteur de l'ancre os utilise `CurrentModelPose`. [ADR-0352](../decisions/0352-a-game-driven-director-poses-camera-tracks-at-its-steps.md) fixe la clé entière de la **piste caméra**, pas l'instant logique de l'os suivi.
- L'inspecteur a déjà des champs de cible pour les deux usages (`VisualEffectAssetInspectorPanel.cs:949-1020`). L'aperçu charge un asset d'entité comme doublure et le lie aux rôles de l'effet (`VisualEffectPreviewViewport.cs:75-100`, `VisualEffectPreviewPlayback.cs:111-138`, `VisualEffectAssetEditing.cs:380-404,480-487`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Cibler et suivre un descendant par chemin à la lecture d'un effet, avec erreur au démarrage si la cible manque et sans changement pour les effets existants. |
| D2 | Base `2f62c0b18`, branche `chantier/effect-child-target`, ADR-0361 réservée. Cette livraison contient seulement le plan, son ADR `Proposed` et leurs index. |

### Contrat proposé (P1)

- Ajouter `child_path` (chaîne facultative, `ChildPath` en C#) à `bound_meshes` et à l'ancre `.vfx` à `target` unique, par exemple `"target": "$actor", "child_path": "Rig/Lamp"`. Une ancre passée à la méthode `PlayEffect` peut aussi utiliser la propriété du même type `EffectAnchorData`. Ne pas ajouter de champ à l'action de cutscene : elle peut lire une `.vfx` qui déclare déjà ce chemin.
- `target` reste interprété comme aujourd'hui. Partir de cette racine et, à chaque segment, sélectionner un enfant direct par `Entity.Name` (comparaison ordinale, sensible à la casse). Pas de recherche récursive par nom, de chemin absolu, de `.` ou `..`, de segment vide ou tout espace, ni d'échappement de `/`. Plusieurs enfants du même nom au même niveau rendent le segment ambigu. Le champ absent garde le comportement existant ; un champ explicite `null`, vide ou d'un autre type est invalide. Une ancre `position` ou `targets` ne peut pas porter de chemin.
- Résoudre la référence une fois au démarrage de l'effet, même pour un élément différé. Pour `bound_meshes`, `component_filter`, les pistes et la restauration gardent leur portée sur l'entité choisie ; ils ne collectent pas les maillages de ses descendants. Pour une ancre, `bone` désigne un os de l'enfant choisi ; `follow: true` relit sa position mondiale à chaque avance, `follow: false` la lit une fois au début de l'élément.
- **Pose et affichage :** au pas `k`, lire hors de la portée de rendu la transformation mondiale logique de l'enfant, et, pour un os, la `CurrentModelPose` déjà posée pour ce pas. Pour un `PlayClip` piloté au pas, c'est la pose à `k + 0,5` dans le cas nominal (départ 0, vitesse 1, hors bouclage ou fin), ni la clé entière `k` réservée au rendu ni une pose interpolée. Ne pas changer l'ordre des mises à jour : la source doit être posée avant que l'effet la lise. Comme pour une cible racine, le maillage ou l'émetteur de l'effet reste à sa dernière position logique entre deux pas, sans être attaché à l'horloge de rendu. Un décalage visible avec l'enfant interpolé est une limite assumée de cette proposition.
- Uniquement pour une cible avec chemin, vérifier que l'entité résolue appartient encore à une hiérarchie inscrite dans le même monde, sans branche en retrait. Ne pas relire le chemin ni basculer vers un autre objet. Si la référence n'est plus lisible, appliquer les règles d'ADR-0351 : dernière position valide et avertissement émis une fois pour l'ancre ; arrêt des écritures de `bound_meshes` sur la cible perdue.
- À la lecture de l'asset, valider la forme ; au démarrage, valider la présence et l'unicité. Un échec de résolution nomme l'effet, l'élément, la cible de base et le chemin, et précise le motif ou le premier segment en cause. Réutiliser `LastEffectFailure` et l'échec `PlayEffect:` de la cutscene, sans repli sur le parent ni élément résiduel.
- **Équivalent moderne :** Unity sépare la liaison d'une piste à un objet de scène ([`PlayableDirector.SetGenericBinding`](https://docs.unity3d.com/ScriptReference/Playables.PlayableDirector.SetGenericBinding.html)) de la recherche d'un descendant ([`Transform.Find`](https://docs.unity3d.com/ScriptReference/Transform.Find.html)). Unreal attache à un composant explicite et, au besoin, à un socket nommé ([`Attach Actor To Component`](https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Transformation/AttachActorToComponent)). Godot expose un chemin relatif dans l'arbre de scène ([`NodePath`](https://docs.godotengine.org/en/stable/classes/class_nodepath.html)). Ici, le rôle nomme l'ancrage et le chemin ne descend que dans son arbre, sans syntaxe de remontée, sans système de sockets et sans attachement physique d'une entité d'effet.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/effect-child-target`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Passer de `⏳` à `🚧` avant de commencer ; après validation, passer à `✅`, `🧪` ou `⚠️`, noter le résultat, puis créer le commit dédié avec la mise à jour de ce plan. Ne jamais laisser une tâche en `🚧` à la fin d'une session.
- **Un commit par tâche**, atomique et compilable, message en anglais `type(area): summary`. Indexer fichier par fichier sans indexer les modifications de l'auteur. Ne jamais pousser ni fusionner sans demande explicite.
- **Ne rien inventer.** Si une information ou une décision manque pendant l'exécution, inscrire la question dans « Points ouverts », passer la tâche en `⚠️` et s'arrêter.
- **Build et tests obligatoires** pour le code touché ; utiliser `🧪` si un build n'est pas possible ou si une vérification manuelle reste due, et le noter.
- **Langue :** plan en français ; code, messages de commit, documentation technique et ADR en anglais.
- Ne pas allouer ni chercher par nom en cours de lecture ; garder le runtime indépendant de l'éditeur et la sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : validé et committé.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : aucune erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : nouveaux cas verts et tests d'effets existants inchangés et verts, dont sérialisation, ancres, cutscenes, aperçu et invariant des enfants hors de `World.Entities`.
- `python -I Tools/check_docs.py --strict` ; rejouer « Visual effect asset demo » : le maillage de l'enfant est le seul à changer d'opacité, et le repère suit sa pose mondiale quand le parent ou l'enfant bouge. Dans l'aperçu de la `.vfx`, une doublure avec la bonne hiérarchie démarre ; une doublure sans le descendant affiche le diagnostic.

---

## Phase 1 — Format et lecture

### ✅ T1.1 — Résoudre la cible enfant et lire sa pose

- Objectif : faire fonctionner une cible enfant explicite dans une `.vfx`, sur les deux horloges, sans changer les autres systèmes.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectElements.cs`, `VisualEffectValidator.cs` et `VisualEffectRuntime.cs` dans le même dossier, `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`, `CasaEngine.Tests/Effects/VisualEffectAssetSerializationTests.cs`, `CasaEngine.Tests/Effects/VisualEffectRuntimeTests.cs`, `CasaEngine.Tests/Cutscenes/CutsceneEffectHostTests.cs`.
- Étapes :
  1. Lire et écrire le champ facultatif sur les deux usages. Valider sa forme avec le chemin du champ dans le diagnostic ; valider aussi au démarrage le chemin d'une ancre fournie par code, si elle est utilisée. Ne pas écrire le défaut ni changer la version du format.
  2. Garder la résolution actuelle de la racine, puis parcourir `Entity.ChildList` segment par segment. Réutiliser la vérification d'appartenance réservée aux descendants explicites à la résolution, à l'activation, à l'avance, à la restauration et à la lecture d'ancre. S'appuyer sur la chaîne des parents, le cycle de vie dans le monde et la racine inscrite ; ne pas assimiler « désactivé » ou « caché » à « retiré ». Ne pas changer le contrôle partagé des cutscenes ni les règles de `World`.
  3. Conserver la cible résolue et réutiliser les chemins existants de pose, d'échec et de nettoyage. Livrer le format et sa résolution ensemble : aucun état intermédiaire ne doit accepter silencieusement le chemin en jouant l'effet sur la racine.
- Validation :
  - Aller-retour des deux champs JSON et rejet d'un chemin mal formé ou incompatible ; sortie identique pour une `.vfx` sans champ.
  - `bound_meshes` vise un enfant direct via `$role` et un descendant imbriqué via un nom de racine. Sur un enfant ajouté après l'entrée de la racine dans le monde, vérifier que seules ses propriétés changent et sont restaurées, sans effet sur la racine ou les frères ; tester aussi `keep_at_end`.
  - Vérifier avec des coordonnées mondiales attendues et distinctes que l'ancre suivie réagit au mouvement de la racine et de l'enfant, sur horloge au pas et au temps écoulé ; qu'une ancre différée avec `follow: false` échantillonne une fois à son activation ; et qu'un os est lu sur l'enfant, pas sur la racine.
  - Sur un directeur à 4 pas/s, attacher un `RenderInterpolationClock` commun à la racine parente et à la racine de l'enfant à squelette. Amener le parent de X = 0 au pas 0 à X = 8 au pas 1 ; garder l'enfant à X local = 2. Poser avant chaque pas un clip linéaire dont l'os, de pose de liaison neutre, se déplace à 4 unités/s, aux instants logiques d'un `PlayClip` au pas ; fournir séparément les instants de rendu entiers (sans ajouter la prise en charge des enfants à `PlayClip`). Faire les commits d'interpolation après les poses, avec une lecture de la palette de rendu au pas 0 avant d'écrire le pas 1. Au pas 1, hors portée de rendu, avec un décalage d'ancre nul, vérifier l'ancre racine de l'enfant à X = 10 et l'ancre os à X = 11,5 (pose logique à 0,375 s, et non X = 11 pour la clé à 0,25 s). Avancer l'horloge à `Alpha = 0,5` sans nouveau pas et ouvrir la portée de rendu : la racine de l'enfant est alors à X = 6 et son os dessiné à X = 6,5, mais les deux éléments d'effet restent à X = 10 et X = 11,5. Comparer à `1e-4` près. S'inspirer de `RenderInterpolationTransformTests.cs` et de `ManualClockRenderInterpolationTests.cs` pour les mesures.
  - Même en présence d'un homonyme ailleurs, un segment absent échoue au démarrage (`0` et `LastEffectFailure`, ou échec `PlayEffect:`), y compris sur un élément différé et après construction d'un autre élément ; aucun effet, élément ou changement de propriété ne subsiste. Un segment ambigu échoue aussi. Après retrait de l'enfant ou de sa branche, vérifier le maintien de la dernière position valide et l'absence de report sur un remplaçant homonyme.
  - En relecture, vérifier que l'avance ne parcourt pas le chemin textuel, ne crée aucun objet temporaire et ne prépare aucun message hors diagnostic de perte unique.
- Commit : `feat(vfx): resolve and follow child entity targets`
- Validation du 2026-12-16 : les deux solutions compilent sans erreur ; 104 tests ciblés et 12 897 tests au total réussissent. La démo existante démarre et atteint la fin de sa première lecture. Au pas 1, X logique = 10 / 11,5 (racine / os) ; à `Alpha = 0,5`, X dessiné = 6 / 6,5 et les effets restent à 10 / 11,5 (tolérance `1e-4`). L'avance avec une cible enfant n'alloue pas.

## Phase 2 — Édition et recette

### 🧪 T2.1 — Exposer le chemin et compléter la démo

- Objectif : éditer et sauvegarder le chemin, constater son effet dans la démo existante et documenter le contrat.
- Fichiers : `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs`, `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`, `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs`, `CasaEngine.Demos/Demos/EffectAssetDemo.cs`, `docs/engine/visual-effects.md`, `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Ajouter un champ facultatif à côté de la cible dans l'inspecteur ; ne le montrer que sur une ancre à cible unique ou sur `bound_meshes`. L'effacement enlève la clé, et passer à une ancre fixe ou multiple retire le chemin devenu inapplicable dans la même édition.
  2. Garder l'aperçu sur le runtime existant : vérifier dans `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs` que `CollectRoles` continue de ne lier que le `$role` de base. L'asset d'entité choisi comme doublure doit contenir la hiérarchie attendue ; ne pas fabriquer les enfants manquants.
  3. Compléter `EffectAssetDemo` avec une cible enfant visible et un élément ancré dessus. Documenter en anglais le format, la vérification manuelle et les limites de l'aperçu.
- Validation : sauvegarde/relecture du champ pour les deux usages, sans perte lors d'une édition voisine ; aperçu vérifié avec une doublure correcte et une autre sans descendant ; build de l'éditeur, tests ciblés d'inspecteur et d'aperçu, puis validation globale et recette visuelle.
- Commit : `feat(editor): expose visual effect child targets`
- Validation du 2026-12-16 : les deux solutions compilent sans erreur ; 37 tests ciblés et 12 901 tests au total réussissent ; zéro violation documentaire. Dans la démo, les opacités parent/enfant sont 1/1, 1/0,5 et 1/0 aux pas 0, 7 et 14. Aux pas 7 et 14, les captures montrent le parent visible, le repère à X de l'enfant et Y + 1,65, et l'enfant fondu puis absent. Une seconde lecture reproduit les étincelles. Reste la recette de l'auteur (O3).

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Contrat P1 approuvé par l'auteur le 2026-12-16, pose logique et affichage non interpolé compris. | T1.1, T2.1 |
| O2 | Clos : les trois échecs initiaux venaient d'une fixture qui inscrivait la racine directement dans `World.Entities`, sans faire entrer sa hiérarchie. Les tests de cible enfant passent par l'entrée normale du moteur ; le contrôle de présence reste inchangé pour les cibles sans chemin. | T1.1 |
| O3 | Recette visuelle de l'auteur : démo et aperçu avec une doublure valide puis sans le descendant. ADR-0361 reste `Proposed` jusque-là. | T2.1 |

## Hors périmètre

- Chemins pour `targets` multiples, nouveau champ d'action de cutscene, changement des références de caméra ou de son, recherche dans le monde entier et changement de `World.Entities`.
- Liaison directe d'un `$role` à un enfant, même s'il est déjà dans la hiérarchie du monde ; le rôle continue de lier la racine et seul `child_path` permet de descendre.
- Sélecteur hiérarchique, réécriture automatique des chemins après renommage et création de descendants par l'aperçu.
- Interpolation de l'affichage des éléments d'effet, changement des durées, de la propriété des effets ou de la simulation des particules.
