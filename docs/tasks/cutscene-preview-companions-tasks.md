# Plan agent IA — Aperçu d'une cutscene avec ses cutscenes compagnes

Besoin d'un jeu remonté le 2026-12-22 : dans l'éditeur, l'aperçu d'une cutscene de caméra doit pouvoir jouer en même temps la cutscene qui anime ses acteurs, pour voir la caméra suivre le mouvement. En jeu, l'hôte lance déjà les deux cutscenes, chacune sur son directeur (ADR-0302) ; l'aperçu ne sait en jouer qu'une.

**Plan approuvé le 2026-12-22** par le coordinateur, sur délégation de l'auteur, après la vérification indépendante (APPROVE avec réserves, corrections R1 à R6 appliquées dans la révision 1). Les points O1 à O10 sont pris à leur recommandation, O6 en (a). L'auteur a ordonné le lancement. Décision à écrire : **ADR-0356** (numéro réservé).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Dans l'aperçu de l'éditeur, une cutscene ouverte peut être jouée avec d'autres cutscenes du monde de démo, ses **compagnes**, chacune sur son propre directeur et avec sa propre liaison (rôles et paramètres, ADR-0313), lancées au même instant ou à un décalage fixé, au même pas que la cutscene ouverte, et arrêtées, déplacées dans le temps, pas à pas et rembobinées avec elle. La cutscene ouverte reste la seule éditée, mesurée et montrée dans la timeline. Le runtime du jeu, le format `.cutscene` et le validateur ne changent pas.

## Équivalent moderne

- **Unity (Timeline).** Une Timeline maîtresse contient une autre Timeline, la Sub-Timeline, par une **Control track** : glisser dans une Timeline un GameObject lié à une autre Timeline crée une Control track et un Control clip de la taille de la Sub-Timeline ; la place du clip dit quand elle est active, et sa durée se change dans la Timeline maîtresse (Timeline 1.8, « Create a Sub-Timeline instance », https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/wf-subtimeline.html ; propriétés du Control clip, dont « Control Playable Directors », page de la version 1.2 du paquet, https://docs.unity3d.com/Packages/com.unity.timeline@1.2/manual/insp_clp_ctrl_com.html). Le lien est du contenu de la Timeline maîtresse.
- **Unreal (Sequencer).** Une Level Sequence en contient d'autres par la piste **Subsequences** (ou **Shots**) : chaque sous-séquence est une section placée dans le temps, lue avec la séquence parente (« Sequencer Track List », https://dev.epicgames.com/documentation/en-us/unreal-engine/cinematic-subscequences-track-in-unreal-engine, adresse telle que la donne la recherche sur le site d'Epic, faute de frappe « subscequences » comprise ; « Sequences, Shots and Takes », https://dev.epicgames.com/documentation/unreal-engine/sequences-shots-and-takes-in-unreal-engine). Les acteurs liés peuvent être remplacés à l'exécution (« Change Cinematic Track Bindings », https://dev.epicgames.com/documentation/unreal-engine/change-cinematic-track-bindings-in-unreal-engine). Inconnue : la propagation des liaisons de la séquence parente vers ses sous-séquences ; je n'ai pas trouvé de page qui la décrive.
- **Godot (AnimationPlayer).** Une piste **Animation Playback** (`TYPE_ANIMATION`) d'une animation lance les animations d'un autre `AnimationPlayer` ; la documentation la donne pour coordonner plusieurs personnages dans une cinématique, chacun avec son lecteur (« Animation Track types », https://docs.godotengine.org/en/stable/tutorials/animation/animation_track_types.html ; https://docs.godotengine.org/en/stable/classes/class_animation.html).
- Ces adresses viennent de résultats de recherche ; les pages n'ont pas été ouvertes en entier. T3.3 rouvre chacune avant de l'écrire dans l'ADR-0356 et retire celles qui ne disent pas ce que le plan leur prête.
- **Principe commun** : une séquence en contient d'autres, placées sur son temps ; l'éditeur les lit ensemble, au même temps, et chacune garde ses propres liaisons.
- **CasaEngine, écart assumé (option A recommandée).** Le lien n'est pas mis dans la cutscene mais dans la liaison d'aperçu du monde de démo, donnée réservée à l'éditeur (ADR-0313). Raison : en jeu, c'est l'hôte qui lance les deux cutscenes sur deux directeurs (ADR-0302) ; une sous-cutscene écrite dans la cutscene de caméra la ferait jouer deux fois. La forme des trois moteurs (une action « jouer une sous-cutscene », option B) reste possible plus tard, pour un jeu qui veut imbriquer des cutscenes en jeu.

## État vérifié du dépôt (2026-12-22)

- Base : `main` local du moteur `a065f1ec1` ; branche `chantier/cutscene-preview-companions`, worktree `D:/development/repo/CasaEngineMonogame-preview-companions`. Arbre propre au départ.
- **L'aperçu joue une seule cutscene, sur le directeur du monde.** `CutscenePreviewSession.TryLoadWorld` prend `_director = _driver.World!.CutsceneDirector` (`CasaEngine.Editor/Runtime/CutscenePreviewSession.cs:702`) ; `Launch` joue une copie de la cutscene ouverte, avec sa liaison s'il y en a une (`:576-595`, `_director!.Play(copy, binding.Roles, binding.Parameters)`). `Seek` hors place, `Rewind` et `Play` reconstruisent le monde et relancent depuis le début (`:448-511`, `:534-614`) ; le premier instant est une mise à jour de durée nulle non comptée (`ShowFirstInstant`, `:519-530`).
- **La liaison d'aperçu ne nomme qu'une cutscene.** `CutsceneBindingComponent` a `cutscene_asset_id`, `roles` et `parameters`, rien d'autre (`CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs:21-24`, `Load` `:101-140`) ; sauvegarde par `EditorEntityJsonSerializer.SaveCutsceneBindingComponent` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:665`). `CutscenePreviewBindings.Resolve` rend la première liaison de la cutscene demandée, entités puis enfants dans l'ordre du monde (`CasaEngine.EditorServices/Cutscenes/CutscenePreviewBindings.cs:96-151`).
- **Aucune action ne joue une autre cutscene.** `CutsceneActionTypes` (`CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs:5-41`) : `Wait`, `Sequence`, `Parallel`, `At`, `PlayClip`, `CameraShot`, `PlayEffect`… aucun `PlayCutscene`. Le seul lien vers une autre cutscene est `ExitOnInput.next_cutscene`, que l'aperçu simule sans la jouer (`CutscenePreviewSession.cs:366-385`).
- **Le jeu sait jouer plusieurs cutscenes à la fois** : `WorldRuntimeSystems.CreateCutsceneDirector()` (temps du monde) et `CreateCutsceneDirector(int)` (horloge du jeu, ADR-0304) créent des directeurs supplémentaires ; le monde avance l'horloge du sien puis celles des directeurs supplémentaires sans horloge propre, à chaque mise à jour (`CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:33-56`, `Update` `:175` et suivantes).
- Une troisième surcharge, `CreateCutsceneDirector(int stepsPerSecond, bool sampleClipAnchorPoses)` (`WorldRuntimeSystems.cs:54-59`, ADR-0333), crée un directeur à pas qui échantillonne la pose de début de pas des clips pour les ancres d'os.
- **Les plans de caméra sont posés après les entités.** `WorldRuntimeSystems.PoseCameraShots` pose les plans et avance les effets du directeur du monde puis des directeurs supplémentaires sans horloge propre, à la fin de la mise à jour du monde, « so that a camera that follows a bone reads the bone of this update » (`WorldRuntimeSystems.cs:212-229`, ADR-0328 P7). Un plan de la cutscene ouverte qui suit un os animé par une compagne lit donc l'os de la même mise à jour, quel que soit l'ordre des directeurs.
- **`Play` enregistre la pose des entités liées.** `PlayCore` vide puis remplit `_rolePoses`, la pose locale de la racine de chaque entité liée, que `RestoreTransform` retrouve (`CutsceneDirector.cs:312-318`, ADR-0303). La pose retenue est celle de l'instant du `Play`, pas celle du départ réel d'une action.
- **`Stop`** appelle `StopOwnedWork` puis lève `Ended` (`CutsceneDirector.cs:417-435`) ; ce qu'il laisse aux entités d'une lecture arrêtée (pose gardée ou retrouvée) n'est pas relevé ici : T0.1 le relève.
- **L'aperçu des cutscenes ne s'en sert pas** ; l'éditeur ne s'en sert que dans l'aperçu des `.vfx` (`CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs:533-534` et `:586`, directeur de clip de l'ADR-0350). Les autres appelants sont des démos et des tests.
- **Le pas de l'aperçu** : en lecture, le monde avance du temps de l'image (multiplié par la vitesse) ; en déplacement et en pas à pas, par pas fixes de `CutscenePreviewTransport.StepSeconds` = 1/60 s (`CasaEngine.EditorServices/Cutscenes/CutscenePreviewTransport.cs:15`, `Advance` `:146`). Le directeur du monde n'a pas d'horloge du jeu : un aperçu au pas d'une horloge du jeu est un autre travail (ADR-0304, conséquences).
- **L'hôte des effets** (`CutscenePreviewEffectHost`) garde une seule veille d'entrée armée (`_armedInput`, `CasaEngine.EditorServices/Cutscenes/CutscenePreviewEffectHost.cs:34`, `Arm` `:259`) et la demande de fin de l'aperçu (`EndRequested`, `:90`). `AllowGameRequest` arme la veille de **tout** `ExitOnInput` qu'on lui passe et demande la fin pour tout `ChangeWorld` (`:104-116`) : un hôte partagé tel quel laisserait l'`ExitOnInput` d'une compagne remplacer celui de la cutscene ouverte.
- Tests existants : `CasaEngine.Tests/Scene/CutsceneBindingComponentTests.cs`, `CasaEngine.Tests/EditorServices/Cutscenes/CutscenePreviewBindingsTests.cs`, `CutscenePreviewTransportTests.cs`, `CutscenePreviewEffectHostTests.cs`, `CasaEngine.Tests/Editor/Inspector/CutsceneBindingComponentEditorTests.cs`, `CasaEngine.Tests/Scene/DemoWorldSampleDataTests.cs`. Aucun test de `CutscenePreviewSession`.
- Sample : `Projects/SkinnedAnimationSample/DemoWorld.world` (`"demo_world": true`) a `Camera` (`PerspectiveCameraComponent`), `Hero`, `Enemy` et la liaison d'`Approach.cutscene` (`self -> Hero`, `target -> Enemy`, paramètre `reach`), qui déplace `Hero` vers `Enemy` (`MoveRelative`, `PlayClip`).

### Faits relevés par T0.1 (2026-12-22, à `a065f1ec1`)

- **Ordre d'avance (P6, O10).** Le `CoroutineManager` du monde est créé par `new()` (`WorldRuntimeSystems.cs:23`) : `RunsStartedCoroutinesInSameUpdate` vaut `false`, seul le gestionnaire d'un directeur à pas le met à `true` (`CutsceneDirector.cs:82`). Sur ce gestionnaire, `StartCoroutineOnNextUpdate` revient à `StartCoroutine` (`CoroutineManager.cs:42-51`), qui met la coroutine en file (`:63-75`) ; `Update` ajoute la file à la fin de `_activeSlots` dans l'ordre de départ (`AddPendingCoroutines`, `:299-317`), puis avance `_activeSlots` dans l'ordre (`:158-203`) ; le retrait garde l'ordre relatif (`:444-460`). `PlayCore` démarre la coroutine racine par `StartCoroutineOnNextUpdate` (`CutsceneDirector.cs:414`). **Donc** : deux directeurs sans horloge propre lancés hors mise à jour dans un ordre donné avancent leur coroutine racine dans cet ordre à chaque mise à jour, à partir de la suivante. Un `Sequence` avance sur la pile de la même coroutine (`CoroutineManager.cs:373-377`) ; une branche de `Parallel` est une coroutine démarrée plus tard, placée après dans la liste. L'enveloppe `Sequence [Wait, racine]` ne changerait pas l'ordre de la racine, mais la pose enregistrée (point suivant).
- **Pose enregistrée (P5).** `RecordRolePoses` est appelé une fois, dans `PlayCore`, avant le départ de la coroutine (`CutsceneDirector.cs:406`, corps `:519-529`). **Choix de P5 : `Play` de la compagne à son instant.** Coût par pas : une boucle `for` sur un tableau gardé des compagnes, une comparaison de `double` par compagne non lancée, sans allocation. L'enveloppe aurait un coût nul par pas mais enregistrerait la pose de l'instant 0 : écartée, comme le plan le prévoyait.
- **Hôte (P4, O5).** `ICutsceneEffectHost` n'a que `Audio`, `ScreenEffects` et `AllowGameRequest` (`CasaEngine/Framework/Cutscenes/ICutsceneEffectHost.cs:11-34`). Un `ExitOnInput` refusé par l'hôte est sauté et rien n'est résolu ni armé (`CutsceneActionCoroutineFactory.cs:514-530`, `IsGameRequestRefused` `:1014-1015`). **Choix de P4 : hôte enveloppe** `CutscenePreviewCompanionHost` (EditorServices), un par compagne : `Audio` et `ScreenEffects` lus sur l'hôte de l'aperçu à chaque appel (le prêt du son à un pas de lecture normal est donc le même), `AllowGameRequest` transmis à l'hôte de l'aperçu (journal des demandes, demande de fin d'un `ChangeWorld`), sauf un `ExitOnInput` : noté par l'enveloppe et refusé, sans armer de veille. Les voix des sons de cutscene appartiennent au monde ou au jeu (`GetVoiceOwner`, `CutsceneActionCoroutineFactory.cs:1754-1755`) : `RestoreEditorAudio(world)` arrête aussi celles des compagnes.
- **Pré-roulement (O2).** Le chemin de déplacement hors place est `Launch` puis des appels `ICutscenePreviewStepper.Step(StepSeconds)` (`CutscenePreviewSession.cs:468-478`, `:651-662`) ; `Step` fait `_driver.Tick`, `_host.Update` et le suivi des déplacements de sprite. **Choix** : dans `Launch`, après le chargement du monde et avant le `Play` de la cutscene ouverte, la session fait N = arrondi(\|décalage le plus négatif\| / `StepSeconds`) appels à ce même `Step(StepSeconds)`, hors son (`IsNormalPlayStep` est faux hors de `Tick`, `:646-648`). Le directeur de la cutscene ouverte ne joue pas pendant ces pas : son horloge et `ElapsedFrames` ne les comptent pas. Ces pas sont faits d'un coup dans `Launch`, sans le budget par image du déplacement : le coût croît avec le décalage (limite écrite dans la doc). Pendant le pré-roulement, l'horloge des compagnes vaut (k − N) × `StepSeconds` au pas k, et une compagne part quand cette horloge atteint son décalage arrondi au pas (même règle que P5).
- **Arrêt (O3).** `Stop` appelle `StopOwnedWork` (arrêt des coroutines du directeur, annulation de ses demandes de mouvement et de navigation, `CutsceneDirector.cs:703-708`) puis `RaiseEnded`, qui finit ses plans de caméra et ses effets visuels et oublie liaisons, paramètres et poses enregistrées (`:710-770`). Rien ne ramène une entité à une pose : les entités d'une compagne arrêtée gardent la pose de l'instant de l'arrêt, et un clip qu'elle a lancé continue sur son modèle (le directeur ne touche à aucun clip à l'arrêt).
- **Libération.** `PreviewWorldDriver.Clear` appelle `World.Clear` (`PreviewWorldDriver.cs:124-133`), qui arrête les directeurs supplémentaires sans les libérer (`WorldRuntimeSystems.cs:233-258`). La session libère donc les directeurs des compagnes par `ReleaseCutsceneDirector` avant tout rechargement (`DetachDirector`), à l'arrêt du monde et à `Dispose`.
- **Où vit la logique.** `CasaEngine.EditorServices` voit les membres internes du runtime (`CasaEngine/InternalsVisibleTo.EditorServices.cs`) et les tests voient ceux d'EditorServices (`CasaEngine.EditorServices/InternalsVisibleTo.Tests.cs`). **Choix** : un type `CutscenePreviewCompanionSet` dans `CasaEngine.EditorServices/Cutscenes/` crée, lance, arrête et libère les directeurs des compagnes, fait le pré-roulement par un `ICutscenePreviewStepper` et tient la ligne d'état ; la session ne fait que l'appeler. Les tests le pilotent sur un monde en mémoire, avec un pas d'essai qui appelle `World.Update`.
- **Fin de la cutscene ouverte.** `OnEnded` de la session est appelé pendant la mise à jour des coroutines ; `Stop` d'un autre directeur y est permis (c'est ce que fait un gestionnaire de `Ended`). Une cutscene ouverte `Invalid` ne lève pas `Ended` (`CutscenePreviewSession.cs:598-606`) : la session arrête alors les compagnes elle-même.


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
| P2 | **Quelles compagnes.** Celles de la liaison que l'aperçu utilise déjà pour la cutscene ouverte : la première dans l'ordre des entités (« entity order », ADR-0313), soit les entités puis leurs enfants, comme `CutscenePreviewBindings.Resolve` les parcourt. Pas de récursion : les compagnes de la liaison d'une compagne sont ignorées, la ligne d'état le dit (O9). |
| P3 | **Liaison d'une compagne.** Sa propre liaison dans le même monde, trouvée par `CutscenePreviewBindings.Resolve`, avec ses rôles et ses paramètres. Sans liaison, elle joue sans rôle ni paramètre ; si elle en déclare, elle est `Invalid` comme aujourd'hui (ADR-0302). |
| P4 | **Directeurs et hôte.** La cutscene ouverte reste sur le directeur du monde (rien ne change pour elle). Chaque compagne a un directeur `CreateCutsceneDirector()` (temps du monde), créé à chaque lancement après le chargement du monde, libéré par `ReleaseCutsceneDirector` avant tout rechargement, à l'arrêt et à `Dispose`. Ces directeurs n'ont pas d'horloge de rendu, comme tous ceux de l'aperçu (ADR-0351, conséquences). Les compagnes ne reçoivent pas l'hôte de l'aperçu tel quel, qui arme toute veille d'entrée : elles reçoivent un **hôte enveloppe**, créé au lancement, qui transmet tout à l'hôte de l'aperçu (sons, musique, fondus, demande de fin d'un `ChangeWorld`, journal des demandes) sauf l'armement d'un `ExitOnInput`, noté dans la ligne d'état (O5). T0.1 vérifie que l'enveloppe suffit, ou choisit un moyen équivalent (une entrée de l'hôte qui sait quel directeur appelle) et l'écrit ici. |
| P5 | **Départ.** `start_seconds` est l'instant de l'horloge de la cutscene ouverte où la compagne démarre. Valeur 0 : `Play` de la compagne au lancement, avant la cutscene ouverte (P6). Valeur > 0 : `Play` de la compagne **à son instant**, comme le fait un hôte en jeu, pour que la pose que `RestoreTransform` retrouve soit celle de cet instant (`_rolePoses`, enregistrée à `Play`, ADR-0303) : avant chaque pas, la session parcourt un tableau gardé des compagnes non lancées et lance celles dont l'instant est atteint (horloge de la cutscene ouverte ≥ `start_seconds` − 1/120 s), sans allocation ni LINQ ni closure. Précision : un pas, soit 1/60 s en déplacement et en pas à pas, la durée d'une image en lecture. Voie écartée : envelopper la compagne dans `Sequence [Wait, racine]` au lancement ; elle enregistrerait la pose de l'instant 0, et un `RestoreTransform` de la compagne (comme celui d'`Approach`) ramènerait l'entité à une autre pose qu'en jeu. T0.1 compare le coût des deux voies ; si l'enveloppe était gardée, cette limite serait écrite ici et dans la doc. Valeur < 0 : voir O2. |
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

### ✅ T0.1 — Relever les faits qui fixent P4, P5, P6, O2, O3 et O5

- Objectif : écrire dans « État vérifié » les faits que le code doit respecter, avant toute ligne de code.
- Titre élargi par la révision 1 : la tâche fixe aussi P4 et O3.
- Sources : `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs` (ordre d'avance des coroutines selon l'ordre de départ, coroutines enfants d'un `Sequence`), `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs` (`Play`, `Stop`, `Ended`, `EffectHost`), `CutsceneActionCoroutineFactory.cs` (`Wait`, `Sequence`), `CasaEngine.EditorServices/Cutscenes/CutscenePreviewEffectHost.cs` (veille d'entrée, demandes, audio prêté, `Reset`), `CutscenePreviewSession.cs` (`Launch`, `ShowFirstInstant`, `TryLoadWorld`, `DetachDirector`, compte des pas), `PreviewWorldDriver.cs` (reconstruction du monde et directeurs supplémentaires de l'ancien monde), et l'accès des tests à `CasaEngine.Editor` (`InternalsVisibleTo`).
- Étapes :
  1. Établir si deux directeurs lancés dans un ordre donné avancent leurs actions dans cet ordre au sein d'une mise à jour (P6), et ce que l'enveloppe `Sequence [Wait, racine]` change à cet ordre.
  2. Choisir le moyen de P4 pour ne pas armer la veille d'une compagne (hôte enveloppe ou entrée qui sait quel directeur appelle), en relevant ce que l'hôte fait d'autre : journal des demandes, voix possédées par le monde, demande de fin (O5).
  3. Établir le chemin d'un pré-roulement pour un décalage négatif (O2), par le chemin du déplacement hors place : pas fixes avant `Play` de la cutscene ouverte, sans son, non comptés.
  4. Comparer, pour un décalage positif (P5), le `Play` à l'instant et l'enveloppe `Sequence [Wait, racine]` : coût par pas, précision, pose enregistrée pour `RestoreTransform`.
  5. Relever ce que `CutsceneDirector.Stop` laisse aux entités d'une lecture arrêtée (O3).
  6. Établir si la logique des compagnes peut vivre dans `CasaEngine.EditorServices` (testable sans la session) et la session ne faire que l'appeler.
- Validation : faits écrits avec `fichier:ligne` ; aucune inconnue restante sur P4, P5, P6, O2, O3, O5, sinon ⚠️ et question.
- Résultat (2026-12-22) : faits écrits dans « Faits relevés par T0.1 » ; P4 par hôte enveloppe, P5 par `Play` à l'instant, O2 par pas fixes dans `Launch`, O3 relevé. Aucune inconnue restante.
- Commit : `docs(tasks): record preview companion facts`

## Phase 1 — Donnée et résolution

### ✅ T1.1 — Liste `companions` de la liaison d'aperçu

- Objectif : P1.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine.Tests/Scene/CutsceneBindingComponentTests.cs`.
- Étapes :
  1. Type `CutscenePreviewCompanion` (id, décalage) et liste ordonnée dans le composant ; constructeur de copie ; API de P1, avec `ArgumentException` pour un id vide, l'id de la cutscene liée, un doublon ou un décalage non fini.
  2. `Load` : clé `companions` facultative ; entrées invalides signalées et laissées de côté.
  3. Sauvegarde : clé écrite seulement si la liste n'est pas vide, `start_seconds` seulement s'il n'est pas 0, dans l'ordre de la liste.
- Validation : tests : aller-retour (ordre et valeurs gardés) ; fichier sans `companions` sauvé à l'identique ; défauts non écrits ; chaque entrée invalide signalée avec son contexte et laissée de côté ; copie indépendante. Build, tests.
- Résultat (2026-12-22) : type `CutscenePreviewCompanion` dans son propre fichier (`CasaEngine/Framework/Scene/Entities/Components/CutscenePreviewCompanion.cs`) ; API de P1 plus `SetCompanionCutscene(index, id)`, qu'exige le choix de la cutscene d'une ligne en P11. Les deux solutions et `CasaEngine.Tests` buildent sans erreur, aucun avertissement dans les fichiers touchés ; 8 tests nouveaux, `CutsceneBindingComponentTests` vert. L'aller-retour d'un fichier sans compagne compare le nœud du composant sans les `id` (l'entité reçoit un nouvel id au chargement).
- Commit : `feat(cutscenes): preview bindings list companion cutscenes`

### ✅ T1.2 — Résoudre les compagnes d'une liaison

- Objectif : P2, P3 côté données.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutscenePreviewBindings.cs` (ou fichier voisin selon T0.1), `CasaEngine.Tests/EditorServices/Cutscenes/CutscenePreviewBindingsTests.cs`.
- Étapes :
  1. `CutscenePreviewBinding` gagne la liste des compagnes de la liaison utilisée (vide sans liaison : `None` inchangé).
  2. Pour chaque compagne : sa propre liaison par `Resolve`, avec son erreur éventuelle ; les compagnes de cette liaison ne sont pas suivies (P2).
- Validation : tests : sans compagne, résultat égal à aujourd'hui ; deux compagnes, ordre gardé ; compagne sans liaison ; compagne dont la liaison nomme une entité absente (message qui nomme la compagne, le rôle et l'entité) ; compagne qui a elle-même des compagnes (ignorées, noté). Build, tests.
- Résultat (2026-12-22) : `CutscenePreviewBinding.Companions` (propriété `init`, constructeur du record inchangé) et record `CutscenePreviewCompanionBinding` (id, départ, liaison propre, nombre de compagnes ignorées). Une compagne égale à la cutscene liée (liaison reliée après coup à l'une de ses compagnes) est laissée de côté. Le message d'une liaison de compagne nomme le rôle et l'entité ; le nom de la compagne est ajouté par la ligne d'état de T2.1. Les deux solutions et `CasaEngine.Tests` buildent sans erreur ; aucun avertissement nouveau (ceux de `EditorEntityJsonSerializer.cs` sont antérieurs, lignes 22 à 329) ; 5 tests nouveaux, 31 tests des liaisons verts.
- Commit : `feat(editor): resolve preview companion cutscenes`

## Phase 2 — Lecture dans l'aperçu

### ✅ T2.1 — Jouer les compagnes avec la cutscene ouverte

- Objectif : P4 à P9 (et O2, O3, O5 selon les réponses).
- Fichiers : `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` ; logique des compagnes dans `CasaEngine.EditorServices/Cutscenes/` si T0.1 le permet (nom à fixer, par exemple `CutscenePreviewCompanionSet.cs`) ; tests dans `CasaEngine.Tests/EditorServices/Cutscenes/`.
- Étapes :
  1. Au lancement, après le chargement du monde : charger chaque compagne (`AssetContentManager.LoadCopy<CutsceneAsset>`), créer son directeur et son hôte enveloppe (P4), lancer celles de décalage 0 avant la cutscene ouverte (P6), avec leur liaison (P3) ; garder les autres dans un tableau, lancées à leur instant (P5).
  2. Décalage négatif selon O2.
  3. À la fin de la cutscene ouverte : arrêter les compagnes (P8). À chaque rechargement, arrêt et `Dispose` : libérer leurs directeurs.
  4. État par compagne et ligne « Companions: » (P9), exposés par la session comme `BindingNote`.
- Validation : tests sur un monde construit en mémoire, **à pas fixes de 1/60 s des deux côtés** (aucune conclusion sur la lecture à cadence variable, où le pas est le temps de l'image) : compagne à 0 et cutscene ouverte avancent au même pas (positions d'une entité égales à celles d'un hôte qui joue les deux sur deux directeurs) ; **besoin exact** : un `CameraShot` de la cutscene ouverte suit un os (`bone`) d'une entité animée par un `PlayClip` d'une compagne, et à chaque pas la caméra est posée sur l'os de la même mise à jour, égale à celle d'un hôte qui joue les deux cutscenes sur deux directeurs ; décalage positif : départ au pas attendu, et un `RestoreTransform` de la compagne ramène l'entité à la pose de l'instant de départ, comme chez l'hôte ; décalage négatif (O2) : pré-roulement puis lecture égaux à l'hôte qui lance la compagne à 0 et la cutscene ouverte à \|décalage\| ; veille d'entrée : un `ExitOnInput` de la compagne n'arme rien et est noté, celui de la cutscene ouverte arme comme aujourd'hui ; déplacement dans le temps et pas à pas donnent la même pose au même instant ; fin de la cutscene ouverte arrête les compagnes ; directeurs libérés après rechargement (compte des directeurs du monde) ; compagne en échec : cutscene ouverte jouée, message nommé ; sans compagne, aucun directeur de plus et lecture identique à `a065f1ec1`. Build, tests.
- Résultat (2026-12-22) : `CutscenePreviewCompanionHost` (hôte enveloppe de P4) et `CutscenePreviewCompanionSet` (lancement, pré-roulement, départ à l'instant, arrêt, libération, ligne d'état) dans `CasaEngine.EditorServices/Cutscenes/` ; la session les appelle dans `Launch`, `Step`, `Stop`, `OnEnded` et `DetachDirector`, et expose `CompanionNote` et `CompanionCount`. Une compagne qui ne peut pas jouer (asset absent ou illisible, liaison en erreur) n'a pas de directeur ; une compagne arrêtée avant son départ est notée « not started ». 13 tests dans `CutscenePreviewCompanionSetTests` (pas fixes de 1/60 s, hôte à deux directeurs comme référence) : caméra sur l'os animé par une compagne, départ positif et `RestoreTransform`, départ négatif et arrondi, ordre au même instant, `ExitOnInput`, déplacement et pas à pas, fin, libération (compte des directeurs du monde), sans compagne, échecs nommés, compagnes d'une compagne, allocation nulle de `LaunchDue`. Fait relevé par le test de la caméra : sur le gestionnaire du monde, les branches d'un `Parallel` démarrent à la mise à jour suivante ; le plan de caméra se pose donc au deuxième pas, dans l'aperçu comme chez l'hôte. Les deux solutions et `CasaEngine.Tests` buildent sans erreur ni avertissement nouveau ; suite complète : 13 893 tests verts.
- Commit : `feat(editor): preview plays companion cutscenes`

### ✅ T2.2 — Ligne d'état des compagnes dans l'aperçu

- Objectif : montrer P9 dans le panneau de l'aperçu, sous la ligne de liaison.
- Fichiers : `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs` (ligne de `BindingNote`), tests d'interface s'il en existe pour cette ligne.
- Validation : build ; la ligne apparaît seulement avec des compagnes ; capture.
- Résultat (2026-12-22) : `CompanionNote` ajoutée à la ligne d'état du panneau, juste après la note de liaison, et à la clé qui décide de la reconstruire (pas de reconstruction par image). Aucun test d'interface n'existe pour cette ligne. Les deux solutions buildent sans erreur ni avertissement nouveau ; 176 tests de l'aperçu verts. Capture faite avec celles de T3.2 (`D:/development/r7-runs/preview-companions-20261222/`) : la ligne porte `Companions: 'Approach' from 0 s, Playing.`, puis `Completed` après la fin d'`Approach`, et `from -1 s` avec un départ négatif.
- Commit : `feat(editor): show companion state in the cutscene preview`

## Phase 3 — Édition, sample, docs

### ✅ T3.1 — Éditer les compagnes dans l'Inspector

- Objectif : P11.
- Fichiers : `CasaEngine.Editor/Controls/ComponentEditors/CutsceneBindingComponentEditor.cs`, `CasaEngine.Tests/Editor/Inspector/CutsceneBindingComponentEditorTests.cs`.
- Validation : tests : ajouter, changer la cutscene, changer le décalage, retirer, réordonner ; chaque geste est une entrée d'historique annulable ; refus pendant une suspension de l'historique, comme les rôles. Build, tests.
- Résultat (2026-12-22) : catégorie « Companions » listée après les rôles et les paramètres (le corps qui les liste est passé dans `AddSlotCategories`, pour que les compagnes restent visibles quand la cutscene liée ne se lit pas) ; un groupe par compagne (cutscene parmi celles du catalogue, `Start seconds`, boutons « Up », « Down », « Remove »), puis « Add companion », qui prend la première cutscene du catalogue, par nom, ni liée ni déjà compagne. Chaque geste remplace la liste entière par une seule entrée d'historique (copie comparée par valeur : un geste sans effet n'ajoute rien) et est refusé pendant une suspension. Les boutons demandent une fenêtre : sans elle (les tests), seules les propriétés sont listées. 6 tests nouveaux ; 25 tests de la liaison verts ; les deux solutions buildent sans erreur ni avertissement nouveau.
- Commit : `feat(editor): edit companion cutscenes of a binding`

### 🧪 T3.2 — Sample et données de démo

- Objectif : un exemple lisible dans l'éditeur.
- Fichiers : `Projects/SkinnedAnimationSample/Cutscenes/ApproachCamera.cutscene` (nouveau, nom à confirmer en T3.2 : rôle `subject`, `CameraShot` sur `Camera`, cible qui suit un os (`bone`) nommé du modèle de `Hero`, œil qui suit `$subject` ; le nom de l'os se relève en T3.2 sur le modèle de `Hero`, `tip_socket` d'`AttachPoints.cutscene` appartient peut-être à un autre modèle), sa fiche d'asset, `Projects/SkinnedAnimationSample/DemoWorld.world` (liaison de la nouvelle cutscene, `subject -> Hero`, compagne `Approach` à 0), `CasaEngine.Tests/Scene/DemoWorldSampleDataTests.cs`.
- Validation : test des données du sample (liaison, compagne, rôles déclarés, os présent sur le modèle) ; éditeur ouvert sur le sample : l'aperçu de la cutscene de caméra montre `Hero` qui marche vers `Enemy`, l'os suivi par la caméra ; captures au début, au milieu et à la fin ; une capture après un déplacement dans le temps au milieu ; une capture après un retour au début puis une lecture (compagnes rejouées) ; si O2 (a) est retenu, une capture avec un décalage négatif. Critères qualitatifs (O6) : la cible reste sur l'os pendant tout le mouvement, sans saut ni retard visible d'une image ; la légende des captures rappelle que l'aperçu joue au temps du monde et ne se compare pas image par image à une capture du jeu ni à une mesure. **Recette de l'auteur sur captures** : 🧪 jusqu'à sa réponse.
- Résultat (2026-12-22) : nom confirmé, `ApproachCamera`. Os relevé sur `Models/Soldier.skeleton`, squelette du modèle de `Hero` : `mixamorig:Head`. La cutscene pose un `CameraShot` (œil sur `$subject` décalé de (1,5 ; 1,8 ; 3,5), visée sur `$subject` à l'os `mixamorig:Head`) puis `Wait 4 s`. L'entité `CameraBindings` de `DemoWorld.world` lie `subject -> Hero` et déclare la compagne `Approach` à 0. Elle est placée avant `AttachPointRig`, et la fiche d'asset avant celles de `Tools/generate-attach-points-sample.py` : relancé sur une copie, le générateur rend un monde et un catalogue identiques. Tests : `DemoWorldSampleDataTests` (3 liaisons dans l'ordre, compagne `Approach` sans départ écrit, `subject -> Hero`, os présent dans le squelette), compte des cutscenes du dépôt porté à 24 dans `CutsceneSaveTests`. README du sample complété. Les deux solutions buildent sans erreur ni avertissement nouveau ; suite complète 13 903 sur 13 903 (un premier passage avait vu échouer `OpenAlCallbackDeviceLossTests`, test de temps sans lien avec la branche, vert seul puis dans le passage complet suivant). Captures et README dans `D:/development/r7-runs/preview-companions-20261222/` : début, milieu, fin, retour au milieu après la fin, retour au début, puis lecture, départ à −1 s. Éditeur piloté par `SendInput`. Sur toutes, la tête de `Hero` reste au même endroit de l'image. **Reste** : la recette de l'auteur.
- Commit : `feat(samples): camera cutscene previewed with its actors`

### ⏳ T3.3 — Documentation et ADR-0356

- Objectif : écrire la décision et le format.
- Fichiers : `docs/decisions/0356-cutscene-preview-plays-companion-cutscenes.md` (`Proposed`), `docs/decisions/README.md`, `docs/editor/cutscene-editor.md` (section de l'aperçu : compagnes, décalage, limites), ce plan, `docs/tasks/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` ; ADR qui reprend le contexte vérifié, l'option retenue, les options écartées et leurs raisons, P1 à P11 (hôte enveloppe de P4, départ à l'instant de P5), les réponses aux points ouverts et l'écart d'O6 en entier ; chaque URL de « Équivalent moderne » rouverte avant d'être écrite.
- Commit : `docs(cutscenes): record preview companion cutscenes`

---

## Écart de l'aperçu au temps du monde (O6)

Faits du code à `a065f1ec1` :

- **Dans l'aperçu**, la cutscene ouverte et ses compagnes avancent sur le même temps, celui du monde. Le clip avance dans `SkinnedMeshComponent.Update`, puis `PoseCameraShots` pose les plans après les entités : la caméra lit l'os de la même mise à jour, sans retard d'une image. La relation entre la caméra et le corps est juste et continue.
- **En jeu, sur une horloge du jeu** (ADR-0304, par exemple 15 pas par seconde), l'aperçu s'en écarte de quatre façons :
  1. **Pose du corps et pose de l'ancre.** Sur un directeur à pas, le clip montre `(k + 0.5) / rate` (ADR-0304 P3, `CutsceneActionCoroutineFactory.cs:1116`) ; avec `sampleClipAnchorPoses` (ADR-0333), l'ancre de caméra est lue à `k / rate` (`:1125-1133`) ; le rendu est interpolé (ADR-0323). L'aperçu échantillonne en continu. L'écart va jusqu'à un demi-pas de l'horloge du jeu (33 ms à 15 pas par seconde) entre ce que la caméra suit en jeu et dans l'aperçu ; au sommet d'un saut rapide, il se voit en hauteur.
  2. **Fins d'attente et de gestes.** En jeu, une durée finit au pas entier `max(1, ceil(s × rate − 0.001))` (ADR-0304 P2) ; dans l'aperçu, au reste flottant de `WaitForSeconds`. Un départ (par exemple d'un saut) peut se décaler d'un pas (67 ms à 15 pas par seconde).
  3. **`damp`.** Une demi-vie d'un pas donne exactement la moitié de l'écart par pas en jeu (ADR-0328 P3) ; dans l'aperçu, la loi s'applique au temps de l'image : courbe voisine, pas identique.
  4. **Actions refusées.** Une action qui suit le temps du monde est refusée en jeu sous un directeur à pas (ADR-0304 P4) ; l'aperçu la joue sans rien signaler.
- **Conséquence** : l'aperçu suffit pour voir la caméra suivre le mouvement ; il n'est pas un instrument de mesure. Une capture de l'aperçu ne se compare pas image par image à une capture du jeu ni à une mesure. La doc de l'éditeur et l'ADR-0356 l'écrivent ; la recette de T3.2 a des critères qualitatifs.

## Question à l'auteur

Posée par le coordinateur ; la réponse fixe O6.

**Réponse de l'auteur (2026-12-22), citée mot pour mot** : « Oui, suffit (Recommandé) — Le plan reste tel quel. Les captures servent à voir que la caméra suit bien le mouvement, pas à les comparer image par image au jeu. Si l'exactitude au pas devient nécessaire, un plan séparé l'ajoutera. J'approuve ensuite le plan selon ta délégation et je le lance. »

> L'aperçu de l'éditeur joue les cutscenes au temps de l'éditeur, en continu, alors que le jeu les joue par pas fixes (par exemple 15 par seconde). Avec ce plan, vous verrez la caméra suivre le mouvement des acteurs, de façon juste et fluide. Mais l'image ne sera pas exactement celle du jeu au même instant : la caméra peut être en avance ou en retard d'un demi-pas (environ 33 ms à 15 pas par seconde), et un départ de mouvement peut tomber un pas plus tôt ou plus tard (environ 67 ms). Cela suffit-il pour la recette sur captures ?
>
> - **(a) Oui, recommandé.** Ce plan reste tel quel. Les captures servent à voir que la caméra suit bien le mouvement, pas à les comparer image par image au jeu. Si l'exactitude au pas devient nécessaire, un plan séparé l'ajoutera plus tard.
> - **(b) Non.** Il faut d'abord un aperçu qui joue au pas du jeu, pour la cutscene ouverte comme pour les compagnes. C'est un plan séparé, plus long, à écrire avant ou à la place de celui-ci.

## Points ouverts

Chaque point a une recommandation ; l'approbation du plan vaut réponse recommandée sauf avis contraire de l'auteur.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | Où écrire le lien : liaison d'aperçu (A), action de sous-cutscene (B), préférence de l'aperçu (C), tout jouer (D) ? | **A**, pour les raisons du tableau des options. | toutes |
| O2 | Décalage négatif (la compagne a commencé avant la cutscene ouverte, par exemple une caméra lancée pendant la séquence de ses acteurs) : (a) pré-roulement : la compagne démarre d'abord et le monde avance de \|décalage\| par pas fixes de 1/60 s (arrondi au pas le plus proche, donc au plus 1/120 s d'écart, limite écrite dans la doc), sans son et sans compter ces pas, puis la cutscene ouverte démarre à l'instant 0 de la timeline ; rejoué à chaque relance. Le pré-roulement passe par le chemin du déplacement hors place, qui reconstruit déjà le monde et avance par pas fixes de `CutscenePreviewTransport.StepSeconds` sans son : pas de second chemin. Test en T2.1 : pré-roulement puis lecture donnent la même pose qu'un hôte qui lance la compagne à 0 et la cutscene ouverte à \|décalage\|, au même pas ; (b) refuser les décalages négatifs : ouvrir l'autre cutscene et y mettre celle-ci en compagne. | **(a)** : le cas d'une caméra lancée pendant une séquence d'acteurs en a besoin, et la timeline garde son 0. (b) reste le repli si T0.1 trouve un obstacle. | T0.1, T1.1, T2.1 |
| O3 | Fin : (a) les compagnes s'arrêtent avec la cutscene ouverte ; (b) elles vont jusqu'à leur fin. | **(a)** : l'aperçu a une seule fin, celle de la cutscene éditée, et la pose finale ne dépend pas d'une autre durée. T0.1 relève dans `CutsceneDirector.Stop` (`StopOwnedWork`) ce que deviennent les entités d'une compagne arrêtée (pose gardée ou retrouvée) ; la doc l'écrit. | T0.1, T2.1 |
| O4 | Compagne en échec : (a) la cutscene ouverte joue, l'échec est nommé dans la ligne d'état ; (b) tout l'aperçu devient `Invalid`. | **(a)**, comme le clip de l'aperçu `.vfx` (ADR-0350) : un manque d'une donnée d'aperçu ne bloque pas l'édition. | T2.1 |
| O5 | `ExitOnInput` d'une compagne : l'hôte n'a qu'une veille armée et arme tout `ExitOnInput` qu'on lui passe (`CutscenePreviewEffectHost.cs:104-116`). (a) une compagne n'arme pas de veille, par l'hôte enveloppe de P4 ; son `ExitOnInput` est noté dans la ligne d'état ; (b) la dernière veille armée gagne (ce que donnerait l'hôte partagé tel quel). | **(a)** : la simulation d'entrée de l'aperçu reste celle de la cutscene éditée. Le moyen (enveloppe ou entrée qui sait quel directeur appelle) est tranché par T0.1. Un `ChangeWorld` d'une compagne arrête l'aperçu comme aujourd'hui (l'enveloppe transmet la demande de fin). | T0.1, T2.1 |
| O6 | Horloge : l'aperçu joue sur le temps du monde, à 1/60 s par pas en déplacement. Une cutscene jouée en jeu sur une horloge du jeu (ADR-0304) s'en écarte de quatre façons, détaillées dans « Écart de l'aperçu au temps du monde ». (a) hors périmètre, écart écrit dans la doc et l'ADR, critères de recette qualitatifs ; (b) ajouter ici un aperçu au pas d'une horloge du jeu. | **(a)** : il suffit pour voir la caméra suivre le mouvement ; l'aperçu au pas d'une horloge du jeu est un chantier à lui seul et concerne aussi la cutscene ouverte. **Question posée à l'auteur** (voir « Question à l'auteur »). | T2.1, T3.2, T3.3 |
| O7 | Lignes des compagnes dans la timeline : (a) aucune, ligne d'état seulement ; (b) lignes en lecture seule. | **(a)** dans ce plan ; (b) dans un plan suivant si la recette le demande. | T2.2 |
| O8 | Cadrage 3D de l'aperçu (ADR-0313) : (a) inchangé, sur les entités liées à la cutscene ouverte ; (b) inclure les entités des compagnes. | **(a)** : la caméra du monde (bouton de l'aperçu) suffit à voir le plan ; aucune règle de cadrage ne change. | T2.1 |
| O9 | Compagnes d'une compagne : (a) ignorées et notées ; (b) suivies récursivement, avec garde contre les boucles. | **(a)** : un niveau couvre le besoin, sans boucle possible. | T1.2 |
| O10 | Ordre au même instant : (a) compagnes avant la cutscene ouverte, dans l'ordre de la liste ; (b) après. | **(a)**, mais l'enjeu est petit. La pose d'un plan de caméra ne dépend pas de cet ordre : `PoseCameraShots` vient après les entités pour tous les directeurs au temps du monde (`WorldRuntimeSystems.cs:212-229`). L'ordre ne vaut que pour ce que les coroutines lisent ou écrivent au même instant (gestes, ancre lue une fois par `follow: false`, départ d'un plan). T0.1 vérifie qu'elles avancent dans l'ordre de départ sur le `CoroutineManager` du monde, partagé par les directeurs sans horloge propre (ADR-0304). | T0.1, T2.1 |

## Hors périmètre

- Une action de cutscene qui joue une autre cutscene en jeu (option B).
- Un aperçu au pas d'une horloge du jeu (O6).
- Des lignes de timeline pour les compagnes (O7) et leur édition depuis la cutscene ouverte.
- Tout changement du runtime de jeu, du format `.cutscene`, du validateur et des directeurs.
- La mémorisation des compagnes dans les préférences de l'éditeur (option C).
