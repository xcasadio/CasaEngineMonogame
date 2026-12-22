# Plan agent IA — Aperçu d'une cutscene avec ses cutscenes compagnes

Besoin d'un jeu remonté le 2026-12-22 : dans l'éditeur, l'aperçu d'une cutscene de caméra doit pouvoir jouer en même temps la cutscene qui anime ses acteurs, pour voir la caméra suivre le mouvement. En jeu, l'hôte lance déjà les deux cutscenes, chacune sur son directeur (ADR-0302) ; l'aperçu ne sait en jouer qu'une.

**Plan proposé, non approuvé.** Aucune ligne de code avant l'approbation de l'auteur et son ordre explicite de lancement. Décision à écrire : **ADR-0356** (numéro réservé).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Dans l'aperçu de l'éditeur, une cutscene ouverte peut être jouée avec d'autres cutscenes du monde de démo, ses **compagnes**, chacune sur son propre directeur et avec sa propre liaison (rôles et paramètres, ADR-0313), lancées au même instant ou à un décalage fixé, au même pas que la cutscene ouverte, et arrêtées, déplacées dans le temps, pas à pas et rembobinées avec elle. La cutscene ouverte reste la seule éditée, mesurée et montrée dans la timeline. Le runtime du jeu, le format `.cutscene` et le validateur ne changent pas.

## Équivalent moderne

- **Unity (Timeline).** Une Timeline maîtresse contient une autre Timeline par une **Control track** : glisser un GameObject qui porte un `PlayableDirector` dans la Timeline crée une Control track et un Control clip ; la taille et la place du clip disent quand la Timeline imbriquée est active, et la fenêtre Timeline les lit ensemble (« Nesting Timeline instances », https://docs.unity3d.com/Packages/com.unity.timeline@1.2/manual/wf_nested.html ; propriétés du Control clip, dont « Control Playable Directors », https://docs.unity3d.com/Packages/com.unity.timeline@1.2/manual/insp_clp_ctrl_com.html). Le lien est du contenu de la Timeline maîtresse.
- **Unreal (Sequencer).** Une Level Sequence en contient d'autres par la piste **Subsequences** (ou **Shots**) : chaque sous-séquence est une section placée dans le temps, lue avec la séquence parente (« Sequencer Track List », https://dev.epicgames.com/documentation/en-us/unreal-engine/cinematic-subscequences-track-in-unreal-engine ; « Sequences, Shots and Takes », https://dev.epicgames.com/documentation/unreal-engine/sequences-shots-and-takes-in-unreal-engine). Les acteurs liés peuvent être remplacés à l'exécution (« Change Cinematic Track Bindings », https://dev.epicgames.com/documentation/unreal-engine/change-cinematic-track-bindings-in-unreal-engine). Inconnue : la propagation des liaisons de la séquence parente vers ses sous-séquences ; je n'ai pas trouvé de page qui la décrive.
- **Godot (AnimationPlayer).** Une piste **Animation Playback** (`TYPE_ANIMATION`) d'une animation lance les animations d'un autre `AnimationPlayer` ; la documentation la donne pour coordonner plusieurs personnages dans une cinématique, chacun avec son lecteur (« Animation Track types », https://docs.godotengine.org/en/stable/tutorials/animation/animation_track_types.html ; https://docs.godotengine.org/en/stable/classes/class_animation.html).
- **Principe commun** : une séquence en contient d'autres, placées sur son temps ; l'éditeur les lit ensemble, au même temps, et chacune garde ses propres liaisons.
- **CasaEngine, écart assumé (option A recommandée).** Le lien n'est pas mis dans la cutscene mais dans la liaison d'aperçu du monde de démo, donnée réservée à l'éditeur (ADR-0313). Raison : en jeu, c'est l'hôte qui lance les deux cutscenes sur deux directeurs (ADR-0302) ; une sous-cutscene écrite dans la cutscene de caméra la ferait jouer deux fois. La forme des trois moteurs (une action « jouer une sous-cutscene », option B) reste possible plus tard, pour un jeu qui veut imbriquer des cutscenes en jeu.

## État vérifié du dépôt (2026-12-22)

- Base : `main` local du moteur `a065f1ec1` ; branche `chantier/cutscene-preview-companions`, worktree `D:/development/repo/CasaEngineMonogame-preview-companions`. Arbre propre au départ.
- **L'aperçu joue une seule cutscene, sur le directeur du monde.** `CutscenePreviewSession.TryLoadWorld` prend `_director = _driver.World!.CutsceneDirector` (`CasaEngine.Editor/Runtime/CutscenePreviewSession.cs:702`) ; `Launch` joue une copie de la cutscene ouverte, avec sa liaison s'il y en a une (`:576-595`, `_director!.Play(copy, binding.Roles, binding.Parameters)`). `Seek` hors place, `Rewind` et `Play` reconstruisent le monde et relancent depuis le début (`:448-511`, `:534-614`) ; le premier instant est une mise à jour de durée nulle non comptée (`ShowFirstInstant`, `:519-530`).
- **La liaison d'aperçu ne nomme qu'une cutscene.** `CutsceneBindingComponent` a `cutscene_asset_id`, `roles` et `parameters`, rien d'autre (`CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs:21-24`, `Load` `:101-140`) ; sauvegarde par `EditorEntityJsonSerializer.SaveCutsceneBindingComponent` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:665`). `CutscenePreviewBindings.Resolve` rend la première liaison de la cutscene demandée, entités puis enfants dans l'ordre du monde (`CasaEngine.EditorServices/Cutscenes/CutscenePreviewBindings.cs:96-151`).
- **Aucune action ne joue une autre cutscene.** `CutsceneActionTypes` (`CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs:5-41`) : `Wait`, `Sequence`, `Parallel`, `At`, `PlayClip`, `CameraShot`, `PlayEffect`… aucun `PlayCutscene`. Le seul lien vers une autre cutscene est `ExitOnInput.next_cutscene`, que l'aperçu simule sans la jouer (`CutscenePreviewSession.cs:366-385`).
- **Le jeu sait jouer plusieurs cutscenes à la fois** : `WorldRuntimeSystems.CreateCutsceneDirector()` (temps du monde) et `CreateCutsceneDirector(int)` (horloge du jeu, ADR-0304) créent des directeurs supplémentaires ; le monde avance l'horloge du sien puis celles des directeurs supplémentaires sans horloge propre, à chaque mise à jour (`CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:33-56`, `Update` `:175` et suivantes).
- **L'aperçu des cutscenes ne s'en sert pas** ; l'éditeur ne s'en sert que dans l'aperçu des `.vfx` (`CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs:533-534` et `:586`, directeur de clip de l'ADR-0350). Les autres appelants sont des démos et des tests.
- **Le pas de l'aperçu** : en lecture, le monde avance du temps de l'image (multiplié par la vitesse) ; en déplacement et en pas à pas, par pas fixes de `CutscenePreviewTransport.StepSeconds` = 1/60 s (`CasaEngine.EditorServices/Cutscenes/CutscenePreviewTransport.cs:15`, `Advance` `:146`). Le directeur du monde n'a pas d'horloge du jeu : un aperçu au pas d'une horloge du jeu est un autre travail (ADR-0304, conséquences).
- **L'hôte des effets** (`CutscenePreviewEffectHost`) garde une seule veille d'entrée armée (`_armedInput`, `CasaEngine.EditorServices/Cutscenes/CutscenePreviewEffectHost.cs:34`, `Arm` `:259`) et la demande de fin de l'aperçu (`EndRequested`, `:90`).
- Tests existants : `CasaEngine.Tests/Scene/CutsceneBindingComponentTests.cs`, `CasaEngine.Tests/EditorServices/Cutscenes/CutscenePreviewBindingsTests.cs`, `CutscenePreviewTransportTests.cs`, `CutscenePreviewEffectHostTests.cs`, `CasaEngine.Tests/Editor/Inspector/CutsceneBindingComponentEditorTests.cs`, `CasaEngine.Tests/Scene/DemoWorldSampleDataTests.cs`. Aucun test de `CutscenePreviewSession`.
- Sample : `Projects/SkinnedAnimationSample/DemoWorld.world` (`"demo_world": true`) a `Camera` (`PerspectiveCameraComponent`), `Hero`, `Enemy` et la liaison d'`Approach.cutscene` (`self -> Hero`, `target -> Enemy`, paramètre `reach`), qui déplace `Hero` vers `Enemy` (`MoveRelative`, `PlayClip`).

## Options

| Option | Ce qu'elle fait | Pour | Contre |
|---|---|---|---|
| **A. Compagnes dans la liaison d'aperçu** (recommandée) | `CutsceneBindingComponent` gagne une liste ordonnée `companions` : id d'une cutscene et décalage de départ. L'aperçu de la cutscene liée joue chaque compagne sur un directeur supplémentaire, avec la liaison de la compagne dans le même monde. | Donnée d'éditeur déjà prévue pour l'aperçu (ADR-0313) ; écrite dans le monde de démo, donc par un outil de conversion aussi bien qu'à la main ; aucun changement du runtime de jeu ni du `.cutscene` ; mécanisme déjà utilisé par l'aperçu `.vfx` (ADR-0350). | Le lien n'est vu que de l'aperçu ; les compagnes n'ont pas de ligne dans la timeline (O7). |
| B. Action « jouer une sous-cutscene » | Nouvelle action `PlayCutscene` (cutscene, rôles transmis, attente), qui lance une autre cutscene sur un directeur créé pour elle. | Forme des trois moteurs cités ; utile en jeu. | Change le format, le validateur, le runtime et les règles de l'horloge du jeu (ADR-0304) ; pour ce besoin, la cutscene de caméra jouerait en jeu une seconde fois la cutscene que l'hôte lance déjà ; il faudrait une cutscene enveloppe pour l'aperçu, et ouvrir l'enveloppe plutôt que la caméra. |
| C. Directeurs supplémentaires choisis dans l'aperçu | Un choix « Play with… » dans la barre de transport, mémorisé par cutscene dans `.casaeditor/cutscene-preview.editor.json`. | Aucun format de projet ne change. | Préférence locale de l'éditeur : ni partagée avec le projet, ni écrite par un outil ; double la liaison du monde de démo. |
| D. Tout jouer | L'aperçu joue toutes les cutscenes liées par le monde de démo. | Rien à écrire. | Implicite, sans décalage ni choix ; joue des cutscenes sans rapport. |

**Recommandation : A.** Elle couvre le besoin sans toucher au jeu, et la donnée va où l'ADR-0313 met déjà ce qui ne sert qu'à l'aperçu. B reste une suite possible, par son propre plan.

## Décisions proposées, à approuver avec le plan (option A)

| Réf | Proposition |
|---|---|
| P1 | **Format.** `CutsceneBindingComponent.Companions`, liste ordonnée de `{ "cutscene_asset_id": "<guid>", "start_seconds": <nombre> }`, sauvée sous `"companions"` seulement si elle n'est pas vide ; `start_seconds` écrit seulement s'il n'est pas 0. Au chargement, une entrée à id vide, égale à la cutscene liée elle-même, en double, ou au décalage non fini est signalée avec son contexte (nom du composant, index) et laissée de côté, comme un rôle invalide aujourd'hui. API additive : `Companions` (lecture), `AddCompanion`, `SetCompanionStart`, `RemoveCompanionAt`, `MoveCompanion`. Donnée d'éditeur : le jeu ne la lit jamais (ADR-0313). |
| P2 | **Quelles compagnes.** Celles de la liaison que l'aperçu utilise déjà pour la cutscene ouverte (la première dans l'ordre du monde, ADR-0313). Pas de récursion : les compagnes de la liaison d'une compagne sont ignorées, la ligne d'état le dit (O9). |
| P3 | **Liaison d'une compagne.** Sa propre liaison dans le même monde, trouvée par `CutscenePreviewBindings.Resolve`, avec ses rôles et ses paramètres. Sans liaison, elle joue sans rôle ni paramètre ; si elle en déclare, elle est `Invalid` comme aujourd'hui (ADR-0302). |
| P4 | **Directeurs.** La cutscene ouverte reste sur le directeur du monde (rien ne change pour elle). Chaque compagne a un directeur `CreateCutsceneDirector()` (temps du monde), créé à chaque lancement après le chargement du monde, libéré par `ReleaseCutsceneDirector` avant tout rechargement, à l'arrêt et à `Dispose`. Toutes partagent l'hôte des effets de l'aperçu (`EffectHost`). |
| P5 | **Départ.** `start_seconds` est l'instant de l'horloge de la cutscene ouverte où la compagne démarre. Valeur ≥ 0 : la copie de la compagne est enveloppée en mémoire dans `Sequence [Wait start_seconds, racine]` (sans `Wait` pour 0) et jouée au même lancement que la cutscene ouverte ; le départ a donc la précision d'un `Wait` de la cutscene ouverte, en lecture comme en déplacement. Valeur < 0 : voir O2. |
| P6 | **Ordre au même instant.** Les compagnes sont lancées avant la cutscene ouverte, dans l'ordre de la liste (O10). T0.1 vérifie que cet ordre de lancement est celui dans lequel leurs coroutines avancent dans une même mise à jour ; sinon la règle s'écrit telle que le code la donne. Deux cutscenes qui pilotent la même entité ne sont pas arbitrées (ADR-0302). |
| P7 | **Transport.** Lecture, pause, pas à pas, vitesse, déplacement et retour au début agissent sur l'ensemble, puisque toutes avancent avec le monde ; le transport ne change pas. Un déplacement ou un retour qui relance rejoue les compagnes depuis leur départ. |
| P8 | **Fin.** L'état, le temps et la fin de l'aperçu sont ceux de la cutscene ouverte. Quand sa lecture se termine (quel qu'en soit l'état), les compagnes encore en cours sont arrêtées (O3). |
| P9 | **Échec d'une compagne.** Asset introuvable, liaison en erreur, lecture `Invalid` ou `Failed` : la cutscene ouverte joue quand même ; une ligne d'état « Companions: » nomme chaque compagne, son état et son message (O4). |
| P10 | **Timeline et mesures.** Seule la cutscene ouverte a des lignes et des durées mesurées ; les compagnes ne s'y ajoutent pas (O7). |
| P11 | **Inspector.** Une catégorie « Companions » dans `CutsceneBindingComponentEditor` : une ligne par compagne (choix de la cutscene par le sélecteur existant, champ `Start seconds`, retirer, monter, descendre) et « Add companion ». Chaque changement est une entrée de l'historique de l'éditeur, comme les rôles. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-preview-companions`**, créée depuis `main` (`a065f1ec1`). Ne jamais committer sur `main`. Si `main` a bougé au lancement, demander la base à l'auteur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite. Les builds passent par le verrou machine des agents.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (le pas de l'aperçu compris : compagnes résolues et enveloppées au lancement, jamais par pas) ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- **Dépôt public** : aucun fichier ni commit ne nomme un jeu, un projet client ou une décompilation ; vérifier chaque commit avant de le rendre.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : sans erreur ni nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe, nouveaux tests compris.
- `bash Tools/check-docs.sh --strict` : sans nouvelle erreur.
- Sample : `Projects/SkinnedAnimationSample`, monde `DemoWorld` ; l'aperçu de la nouvelle cutscene de caméra joue `Approach` en compagne : la caméra suit `Hero` pendant qu'il marche vers `Enemy`. Recette de l'auteur sur captures.

---

## Phase 0 — Lecture

### ⏳ T0.1 — Relever les faits qui fixent P5, P6, O2 et O5

- Objectif : écrire dans « État vérifié » les faits que le code doit respecter, avant toute ligne de code.
- Sources : `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs` (ordre d'avance des coroutines selon l'ordre de départ, coroutines enfants d'un `Sequence`), `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs` (`Play`, `Stop`, `Ended`, `EffectHost`), `CutsceneActionCoroutineFactory.cs` (`Wait`, `Sequence`), `CasaEngine.EditorServices/Cutscenes/CutscenePreviewEffectHost.cs` (veille d'entrée, demandes, audio prêté, `Reset`), `CutscenePreviewSession.cs` (`Launch`, `ShowFirstInstant`, `TryLoadWorld`, `DetachDirector`, compte des pas), `PreviewWorldDriver.cs` (reconstruction du monde et directeurs supplémentaires de l'ancien monde), et l'accès des tests à `CasaEngine.Editor` (`InternalsVisibleTo`).
- Étapes :
  1. Établir si deux directeurs lancés dans un ordre donné avancent leurs actions dans cet ordre au sein d'une mise à jour (P6), et ce que l'enveloppe `Sequence [Wait, racine]` change à cet ordre.
  2. Établir si l'hôte peut être partagé : une seule veille armée, journal des demandes, voix possédées par le monde (O5).
  3. Établir le chemin d'un pré-roulement pour un décalage négatif (O2) : pas fixes avant `Play` de la cutscene ouverte, sans son, non comptés.
  4. Établir si la logique des compagnes peut vivre dans `CasaEngine.EditorServices` (testable sans la session) et la session ne faire que l'appeler.
- Validation : faits écrits avec `fichier:ligne` ; aucune inconnue restante sur P5, P6, O2, O5, sinon ⚠️ et question.
- Commit : `docs(tasks): record preview companion facts`

## Phase 1 — Donnée et résolution

### ⏳ T1.1 — Liste `companions` de la liaison d'aperçu

- Objectif : P1.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine.Tests/Scene/CutsceneBindingComponentTests.cs`.
- Étapes :
  1. Type `CutscenePreviewCompanion` (id, décalage) et liste ordonnée dans le composant ; constructeur de copie ; API de P1, avec `ArgumentException` pour un id vide, l'id de la cutscene liée, un doublon ou un décalage non fini.
  2. `Load` : clé `companions` facultative ; entrées invalides signalées et laissées de côté.
  3. Sauvegarde : clé écrite seulement si la liste n'est pas vide, `start_seconds` seulement s'il n'est pas 0, dans l'ordre de la liste.
- Validation : tests : aller-retour (ordre et valeurs gardés) ; fichier sans `companions` sauvé à l'identique ; défauts non écrits ; chaque entrée invalide signalée avec son contexte et laissée de côté ; copie indépendante. Build, tests.
- Commit : `feat(cutscenes): preview bindings list companion cutscenes`

### ⏳ T1.2 — Résoudre les compagnes d'une liaison

- Objectif : P2, P3 côté données.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutscenePreviewBindings.cs` (ou fichier voisin selon T0.1), `CasaEngine.Tests/EditorServices/Cutscenes/CutscenePreviewBindingsTests.cs`.
- Étapes :
  1. `CutscenePreviewBinding` gagne la liste des compagnes de la liaison utilisée (vide sans liaison : `None` inchangé).
  2. Pour chaque compagne : sa propre liaison par `Resolve`, avec son erreur éventuelle ; les compagnes de cette liaison ne sont pas suivies (P2).
- Validation : tests : sans compagne, résultat égal à aujourd'hui ; deux compagnes, ordre gardé ; compagne sans liaison ; compagne dont la liaison nomme une entité absente (message qui nomme la compagne, le rôle et l'entité) ; compagne qui a elle-même des compagnes (ignorées, noté). Build, tests.
- Commit : `feat(editor): resolve preview companion cutscenes`

## Phase 2 — Lecture dans l'aperçu

### ⏳ T2.1 — Jouer les compagnes avec la cutscene ouverte

- Objectif : P4 à P9 (et O2, O3, O5 selon les réponses).
- Fichiers : `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` ; logique des compagnes dans `CasaEngine.EditorServices/Cutscenes/` si T0.1 le permet (nom à fixer, par exemple `CutscenePreviewCompanionSet.cs`) ; tests dans `CasaEngine.Tests/EditorServices/Cutscenes/`.
- Étapes :
  1. Au lancement, après le chargement du monde : charger chaque compagne (`AssetContentManager.LoadCopy<CutsceneAsset>`), l'envelopper (P5), créer son directeur (P4), la lancer avant la cutscene ouverte (P6), avec sa liaison (P3).
  2. Décalage négatif selon O2.
  3. À la fin de la cutscene ouverte : arrêter les compagnes (P8). À chaque rechargement, arrêt et `Dispose` : libérer leurs directeurs.
  4. État par compagne et ligne « Companions: » (P9), exposés par la session comme `BindingNote`.
- Validation : tests sur un monde construit en mémoire, à pas fixes de 1/60 s : compagne à 0 et cutscene ouverte avancent au même pas (positions d'une entité égales à celles d'un hôte qui joue les deux sur deux directeurs) ; décalage positif : départ au pas du `Wait` équivalent ; déplacement dans le temps et lecture continue donnent la même pose au même instant ; fin de la cutscene ouverte arrête les compagnes ; directeurs libérés après rechargement (compte des directeurs du monde) ; compagne en échec : cutscene ouverte jouée, message nommé ; sans compagne, aucun directeur de plus et lecture identique à `a065f1ec1`. Build, tests.
- Commit : `feat(editor): preview plays companion cutscenes`

### ⏳ T2.2 — Ligne d'état des compagnes dans l'aperçu

- Objectif : montrer P9 dans le panneau de l'aperçu, sous la ligne de liaison.
- Fichiers : `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs` (ligne de `BindingNote`), tests d'interface s'il en existe pour cette ligne.
- Validation : build ; la ligne apparaît seulement avec des compagnes ; capture.
- Commit : `feat(editor): show companion state in the cutscene preview`

## Phase 3 — Édition, sample, docs

### ⏳ T3.1 — Éditer les compagnes dans l'Inspector

- Objectif : P11.
- Fichiers : `CasaEngine.Editor/Controls/ComponentEditors/CutsceneBindingComponentEditor.cs`, `CasaEngine.Tests/Editor/Inspector/CutsceneBindingComponentEditorTests.cs`.
- Validation : tests : ajouter, changer la cutscene, changer le décalage, retirer, réordonner ; chaque geste est une entrée d'historique annulable ; refus pendant une suspension de l'historique, comme les rôles. Build, tests.
- Commit : `feat(editor): edit companion cutscenes of a binding`

### ⏳ T3.2 — Sample et données de démo

- Objectif : un exemple lisible dans l'éditeur.
- Fichiers : `Projects/SkinnedAnimationSample/Cutscenes/ApproachCamera.cutscene` (nouveau : rôle `subject`, `CameraShot` sur `Camera`, œil et cible qui suivent `$subject`, nom à confirmer en T3.2), sa fiche d'asset, `Projects/SkinnedAnimationSample/DemoWorld.world` (liaison de la nouvelle cutscene, `subject -> Hero`, compagne `Approach` à 0), `CasaEngine.Tests/Scene/DemoWorldSampleDataTests.cs`.
- Validation : test des données du sample (liaison, compagne, rôles déclarés) ; éditeur ouvert sur le sample : l'aperçu de la cutscene de caméra montre `Hero` qui marche vers `Enemy`, suivi par la caméra ; captures au début, au milieu et à la fin, plus une capture après un déplacement dans le temps au milieu. **Recette de l'auteur sur captures** : 🧪 jusqu'à sa réponse.
- Commit : `feat(samples): camera cutscene previewed with its actors`

### ⏳ T3.3 — Documentation et ADR-0356

- Objectif : écrire la décision et le format.
- Fichiers : `docs/decisions/0356-cutscene-preview-plays-companion-cutscenes.md` (`Proposed`), `docs/decisions/README.md`, `docs/editor/cutscene-editor.md` (section de l'aperçu : compagnes, décalage, limites), ce plan, `docs/tasks/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` ; ADR qui reprend le contexte vérifié, l'option retenue, les options écartées et leurs raisons, P1 à P11 et les réponses aux points ouverts.
- Commit : `docs(cutscenes): record preview companion cutscenes`

---

## Points ouverts

Chaque point a une recommandation ; l'approbation du plan vaut réponse recommandée sauf avis contraire de l'auteur.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | Où écrire le lien : liaison d'aperçu (A), action de sous-cutscene (B), préférence de l'aperçu (C), tout jouer (D) ? | **A**, pour les raisons du tableau des options. | toutes |
| O2 | Décalage négatif (la compagne a commencé avant la cutscene ouverte, par exemple une caméra lancée pendant la séquence de ses acteurs) : (a) pré-roulement : la compagne démarre d'abord et le monde avance de \|décalage\| par pas fixes de 1/60 s (arrondi au pas le plus proche), sans son et sans compter ces pas, puis la cutscene ouverte démarre à l'instant 0 de la timeline ; rejoué à chaque relance ; (b) refuser les décalages négatifs : ouvrir l'autre cutscene et y mettre celle-ci en compagne. | **(a)** : le cas d'une caméra lancée pendant une séquence d'acteurs en a besoin, et la timeline garde son 0. | T0.1, T1.1, T2.1 |
| O3 | Fin : (a) les compagnes s'arrêtent avec la cutscene ouverte ; (b) elles vont jusqu'à leur fin. | **(a)** : l'aperçu a une seule fin, celle de la cutscene éditée, et la pose finale ne dépend pas d'une autre durée. | T2.1 |
| O4 | Compagne en échec : (a) la cutscene ouverte joue, l'échec est nommé dans la ligne d'état ; (b) tout l'aperçu devient `Invalid`. | **(a)**, comme le clip de l'aperçu `.vfx` (ADR-0350) : un manque d'une donnée d'aperçu ne bloque pas l'édition. | T2.1 |
| O5 | `ExitOnInput` d'une compagne : l'hôte n'a qu'une veille armée. (a) une compagne n'arme pas de veille ; son `ExitOnInput` est noté dans la ligne d'état ; (b) la dernière veille armée gagne. | **(a)** : la simulation d'entrée de l'aperçu reste celle de la cutscene éditée. À confirmer par T0.1. Un `ChangeWorld` d'une compagne arrête l'aperçu comme aujourd'hui (demande de fin de l'hôte). | T0.1, T2.1 |
| O6 | Horloge : l'aperçu joue sur le temps du monde, à 1/60 s par pas en déplacement. Une compagne jouée en jeu sur une horloge du jeu (ADR-0304, par exemple 15 pas par seconde) peut s'écarter d'un pas de cette horloge dans l'aperçu (fin des attentes, temps des clips). (a) hors périmètre, écart écrit dans la doc ; (b) ajouter ici un aperçu au pas d'une horloge du jeu. | **(a)** : l'aperçu au pas d'une horloge du jeu est un chantier à lui seul (ADR-0304) et concerne aussi la cutscene ouverte ; plan séparé si l'auteur le veut. | T2.1, T3.3 |
| O7 | Lignes des compagnes dans la timeline : (a) aucune, ligne d'état seulement ; (b) lignes en lecture seule. | **(a)** dans ce plan ; (b) dans un plan suivant si la recette le demande. | T2.2 |
| O8 | Cadrage 3D de l'aperçu (ADR-0313) : (a) inchangé, sur les entités liées à la cutscene ouverte ; (b) inclure les entités des compagnes. | **(a)** : la caméra du monde (bouton de l'aperçu) suffit à voir le plan ; aucune règle de cadrage ne change. | T2.1 |
| O9 | Compagnes d'une compagne : (a) ignorées et notées ; (b) suivies récursivement, avec garde contre les boucles. | **(a)** : un niveau couvre le besoin, sans boucle possible. | T1.2 |
| O10 | Ordre au même instant : (a) compagnes avant la cutscene ouverte, dans l'ordre de la liste ; (b) après. | **(a)** : les acteurs bougent avant que la caméra ne les lise dans la même mise à jour ; un plan de caméra est posé après la mise à jour du monde dans tous les cas (ADR-0328 P7). | T0.1, T2.1 |

## Hors périmètre

- Une action de cutscene qui joue une autre cutscene en jeu (option B).
- Un aperçu au pas d'une horloge du jeu (O6).
- Des lignes de timeline pour les compagnes (O7) et leur édition depuis la cutscene ouverte.
- Tout changement du runtime de jeu, du format `.cutscene`, du validateur et des directeurs.
- La mémorisation des compagnes dans les préférences de l'éditeur (option C).
