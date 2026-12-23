# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée `xcasadio/ui-screen-timeline`, créée depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

Règle de toutes les décisions (décision de l'auteur du 2026-12-22) : « Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites "moderne" dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## 1. Format de l'enveloppe

- [x] ✅ 1.1 Ajouter à `UIScreenAsset` les champs `ui_animations` (`name`, `animation` gardé en JSON brut, `completed_command`) et `input_commands` (`input`, `command`). Ajouter le type `play_animation` à `UIScreenActionType` et à `UIScreenActionTypeNames`. Écrire les deux champs dans `EditorAssetJsonSerializer`, seulement quand ils ne sont pas vides (design, décision 1).
  Validation : tests dans `CasaEngine.Tests/UI/UIScreenAssetSerializationTests.cs` :
  - aller-retour des deux champs, avec l'arbre d'animation réécrit à l'identique ;
  - une erreur de format par emplacement (champ qui n'est pas un tableau, entrée qui n'est pas un objet, `animation` qui n'est pas un objet) ;
  - un `.uiscreen` sans les nouveaux champs se relit et se réécrit à l'identique.

  Builds des deux solutions et tests verts.
  - Fait : `UIScreenAnimationData` et `UIScreenInputCommandData` (`UIScreenCommandData.cs`), lecture dans `UIScreenAsset` (`LoadAnimations`, `LoadInputCommands`), écriture dans `EditorAssetJsonSerializer` seulement quand les listes ne sont pas vides, type `PlayAnimation` / `play_animation`. Jusqu'à la 2.1, `DataDrivenScreen` refuse encore `play_animation` comme type inconnu.
  - Validation : `UIScreenAssetSerializationTests` 86/86, dont 7 nouveaux tests (17 cas avec la théorie). Contrôle négatif : la clé `ui_animations` écrite sous un autre nom fait échouer 2 tests. Builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur. Suite complète : 12094/12095, puis 12090/12095 sur un autre lancement. Les échecs changent d'un lancement à l'autre (`OpenAlCallbackDeviceLossTests`, des tests `*_DoesNotAllocate` de physique) et passent seuls (44/44) : ils sont instables en parallèle et sans rapport avec ce changement.

## 2. Animations dans l'écran piloté par les données

- [x] ✅ 2.1 Dans `DataDrivenScreen`, au chargement :
  - désérialiser chaque animation sur la fenêtre et vérifier chaque nœud sur son élément effectif (design, décision 2) ;
  - vérifier les noms, les `completed_command` et les cibles de `play_animation` ;
  - ajouter `play_animation` aux actions permises dans `on_open_command` et avant un `wait_fade`.

  Validation : tests dans `CasaEngine.Tests/UI/DataDrivenScreenTests.cs` pour chaque scénario d'erreur des specs `ui-screen-animations` et `ui-screen-commands` :
  - nom absent ou en double ;
  - élément absent, propriété inconnue, propriété refusée par l'élément ;
  - commande de fin inconnue ;
  - animation cible inconnue ;
  - `play_animation` acceptée à l'ouverture et avant un `wait_fade`.

  Build et tests verts.
  - Fait : `CasaEngine/Framework/UI/MGUI/UIScreenAnimationReader.cs` (`Read(UIScreenAnimationData, MGWindow)`, réutilisable par l'aperçu), appelé par `DataDrivenScreen` avant la vérification des commandes. Messages d'erreur mis à jour avec `play_animation`.
  - Écarts avec le design (faits, pas des questions) :
    - la vérification par élément utilise `UIAnimationTargets.IsApplicable(path, element)`, car `CanAnimate` n'existe pas dans MGUI ; design corrigé ;
    - la propriété d'un nœud se lit par réflexion, au chargement seulement, car MGUI n'a pas d'accès non générique ;
    - les erreurs `System.Text.Json` et `ArgumentException` de MGUI sont aussi converties en erreurs d'enveloppe.
  - Limite : MGUI refuse au démarrage, pas à la lecture, un enfant de storyboard en `RepeatForever` et un groupe en `AutoReverse` ou avec un `FillBehavior` autre que `HoldEnd`. Ces cas ne sont pas vérifiés au chargement : l'action échouerait à l'exécution et arrêterait la liste.
  - Validation : 17 tests dans `CasaEngine.Tests/UI/DataDrivenScreenAnimationTests.cs`. Tests UI 680/680. Builds des deux solutions : 0 erreur. Contrôle négatif : sans la vérification par élément, 3 tests échouent.
- [x] ✅ 2.2 Exécuter `play_animation` sans bloquer la liste, lancer la `completed_command` par `Remember` à `Completed`, et annuler les animations en cours à la fermeture de l'écran (design, décisions 3 à 5).
  Validation : tests en faisant avancer l'horloge du desktop :
  - la liste continue dans la même image ;
  - même valeur animée à 0,5 s avec des pas de 1/30 et de 1/60 de seconde ;
  - une relance reprend au début et ne lance la commande de fin qu'une fois ;
  - la commande de fin est lancée à la fin, et ignorée quand une autre commande tourne ;
  - fermeture pendant la lecture : aucune commande de fin ;
  - aucune allocation par image pendant une animation.

  Build et tests verts.
  - Fait : `DataDrivenScreen.ScreenAnimation` (privée) s'abonne une fois à `Completed` et passe la commande à `Remember`. `play_animation` lance `(root.Owner ?? Window).Animations.Start(root)`. `Hide` et `Dispose` annulent les animations et se désabonnent. Un `play_animation` placé après l'action qui a fermé l'écran ne lance rien.
  - Validation : 10 tests, dont `APlayingAnimation_DoesNotAllocate_PerFrame` (0 octet sur 120 images). Tests UI 690/690. Builds des deux solutions : 0 erreur.
  - Contrôles négatifs :
    - sans l'abonnement à `Completed`, 2 tests échouent ;
    - sans l'arrêt explicite, aucun test n'échoue sur le chemin `Hide`, car MGUI annule déjà les animations quand `Hide` ferme la fenêtre ; le test dédié au chemin `Dispose` échoue.

## 3. Commandes d'entrée

- [x] ✅ 3.1 Ajouter à `UINavigationInput` la lecture du front d'appui d'une entrée nommée, et à `UIScreenActionContext` les délégués « l'entrée existe » et « l'entrée vient d'être appuyée ». Relier ces délégués dans `UIRoot` au mapping UI du projet (design, décision 6).
  Validation : tests dans `CasaEngine.Tests/UI/UINavigationInputTests.cs` avec les états injectés :
  - un front par appui, aucun en maintien ;
  - une entrée enfoncée à la construction ne déclenche rien avant d'avoir été relâchée ;
  - une entrée de gameplay n'est pas prise pour de la navigation.

  Build et tests verts.
  - Fait : `UINavigationInput.IsNavigationEntryName(string)` (statique), `HasEntry(string)` et `WasEntryPressed(string)`. Les entrées nommées sont lues une fois par `Update` dans un tableau précalculé. `UIScreenActionContext.InputExists` et `WasInputPressed` sont optionnels ; null = projet sans mapping UI.
  - Écart avec le design (fait, pas une question) : c'est `GameManager.CreateScreenActionContext`, et non `UIRoot`, qui construit le contexte. Il relie les deux délégués à `UIRoot.InputExists` et `UIRoot.WasInputPressed` quand le projet a un mapping UI. `RunFrame` est inchangé.
  - Comportements à connaître :
    - pendant une suspension de la navigation, une entrée tenue ne déclenche rien avant d'avoir été relâchée, comme la navigation ;
    - une entrée de gameplay liée à la souris ou à une autre manette que celle de l'interface n'est jamais vue comme appuyée, sans erreur ;
    - noms comparés à la casse près ; en cas de doublon, la première entrée l'emporte.
  - Validation : 7 tests ajoutés à `UINavigationInputTests` (front d'appui, maintien, répétition, entrée tenue à la construction, entrée de gameplay, aucune allocation sur de nombreuses images). Tests UI 670/670. Builds des deux solutions : 0 erreur. Contrôle négatif : sans la détection de front, 2 tests sur 60 échouent.
- [x] ✅ 3.2 Dans `DataDrivenScreen`, vérifier `input_commands` au chargement : mapping UI présent, entrée existante qui n'est pas de la navigation, commande déclarée. Lancer la commande à l'appui par `Remember`. Les entrées sont lues avant les fins d'animation dans `Update`.
  Validation : tests pour chaque scénario de l'exigence « Commandes liées à une entrée » et de « Lancement d'une commande d'entrée » :
  - projet sans mapping, entrée inconnue, entrée `Submit` refusée ;
  - lancement une fois à l'appui ;
  - rien quand un autre écran est au-dessus ;
  - un appui et une fin d'animation dans la même image : la commande de l'entrée gagne.

  Build et tests verts.
  - Fait :
    - les vérifications de `input_commands` se font juste après celles des commandes de navigation ;
    - entrées et commandes sont précalculées dans deux tableaux au chargement ;
    - une fin d'animation ne fait plus que poser un drapeau ; `Update` lit les entrées, puis les fins en attente, qui passent par `Remember` et sont consommées dans les deux cas ;
    - un écran gelé sous un écran modal (`FollowFocusWhileFrozen`) ignore les fins de cette image, conformément à « rien si l'écran n'est pas en haut de sa pile ».
  - Validation : 17 tests dans `CasaEngine.Tests/UI/DataDrivenScreenInputCommandTests.cs`, dont `InputCommands_DoNotAllocate_PerFrame` (0 octet sur 120 images). Tests UI 713/713. Builds des deux solutions : 0 erreur.
  - Contrôles négatifs :
    - fins lues avant les entrées : seul le test de la même image échoue ;
    - fins non ignorées pendant le gel : seul le test de l'écran gelé échoue.
  - Point ouvert (pas bloquant) : deux entrées de `input_commands` qui nomment la même entrée ne sont pas refusées ; à l'appui, la première déclarée l'emporte. À trancher par l'auteur.

## 4. Éditeur d'écrans

- [x] ✅ 4.1 Dans `UIScreenPreviewPanel` :
  - choisir une animation du document, la lire et la remettre à zéro par reconstruction de l'aperçu (design, décision 7) ;
  - signaler une animation invalide en la nommant ;
  - ne lancer aucune commande.

  Validation :
  - un test de conservation : un écran avec `ui_animations` et `input_commands` ouvert puis enregistré par le flux de l'éditeur garde les deux champs ;
  - un test de la vérification utilisée par l'aperçu ;
  - une vérification manuelle notée sous la tâche : l'aperçu de l'écran du sample joue et remet à zéro son animation.

  Build `CasaEngine.Editor.MonoGame.sln` et tests verts.

  Fait :
  - nouveau `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewAnimations.cs` : lit chaque animation du document sur la fenêtre de l'aperçu ;
  - une ligne « Animation: » dans `UIScreenPreviewPanel` :
    - un bouton qui fait défiler les animations, une animation refusée y apparaît comme « (invalid) » en orange ;
    - Play, grisé pour une animation refusée ; Play ne s'abonne pas à `Completed`, donc aucune commande ne part ;
    - Reset, qui reconstruit l'aperçu ; toute reconstruction arrête l'animation en cours ;
  - une animation refusée est nommée dans la barre d'état et dans les logs ;
  - écart avec le design : `UIScreenAnimationReader.Read` gagne une surcharge qui prend un résolveur de noms. Les éléments de l'aperçu portent leurs propres noms (`_cse_<id>`), et les noms du document passent par la table des nœuds du constructeur de l'aperçu ;
  - conservation : l'enregistrement de l'éditeur n'écrit que le XAML, l'enveloppe reste identique octet pour octet (test) ;
  - 8 tests dans `CasaEngine.Tests/ScreenEditor/UIScreenPreviewAnimationsTests.cs`.

  Validation faite : les deux solutions buildent ; suite complète 12154/12154.

  Vérification manuelle faite le 2026-12-22, dans l'éditeur lancé par `--project Projects/PixelUiSample/PixelUiSample.json --open-asset Screens/splash.uiscreen --remote`. Captures par `casa-editor call capture.window`, clics par la souris système :
  1. la ligne « Animation: Intro | Play | Reset » s'affiche ; l'aperçu montre la pose du XAML (logo hors champ, texte à opacité 0) ;
  2. Play : le logo arrive à sa place, et le texte s'allume puis s'éteint d'une capture à l'autre (série de 10 captures toutes les 250 ms). Un second Play repart du début (logo de nouveau hors champ) ;
  3. Reset : l'aperçu revient à la pose du XAML et y reste (aucun pixel allumé, 0,6 s puis 2,6 s après) ;
  4. sur une copie du projet où `lblPress` est renommé `lblMissing` dans le JSON : « Intro (invalid) » en orange, Play grisé, et la barre d'état affiche « Animation 'Intro': root/2: cannot resolve element 'lblMissing'. ».

## 5. Sample, documentation et ADR

- [x] ✅ 5.1 Ajouter à `Projects/PixelUiSample` un écran qui :
  - entre par une animation (fondu par `Opacity`, glissement par `RenderTransform.Translation`) ;
  - fait clignoter un texte (`RepeatCount`) ;
  - se quitte sur une entrée nommée de `ui-input.buttonsMapping`, ou seul à la fin de son animation.

  Validation : le sample se lance, l'enchaînement est vu et noté sous la tâche (entrée, clignotement, sortie par l'entrée, sortie au délai).

  Fait :
  - écran `Splash` (`Screens/splash.xaml`, `Screens/splash.uiscreen`), ouvert par le bouton SPLASH de l'écran titre ;
  - entrée `start` ajoutée à `ui-input.buttonsMapping` (clavier S, manette Start) ;
  - `on_open_command` : un `fade_screen` (0,5 s), puis `play_animation Intro` ;
  - `Intro` est une Sequence de trois feuilles :
    - un Delay de 0,5 s ;
    - le glissement du logo (`RenderTransform.Translation`, de -320,0 à 0,0, en 0,4 s) ;
    - le clignotement en fondu de « PRESS S OR START » (`Opacity` de 0 à 1 en 0,4 s, `autoReverse`, `repeatCount` 5) ;
  - `completed_command` `Leave` ferme l'écran ; `input_commands` lie `start` à `Leave` ;
  - `ProjectScreenAssetTests` vérifie aussi `splash` (ce qui demande `InputExists` lu dans le mapping du projet).

  Vu dans le lanceur, sur une copie du projet ayant `FirstScreenName` à `Splash` :
  - le logo glisse, puis le texte clignote en fondu ;
  - sans entrée, l'écran se ferme seul à la fin de l'animation (vers 5,7 s) ;
  - un appui sur S le ferme à 1,9 s.

  L'ouverture par le bouton SPLASH du projet réel a été vue une fois (`splash.uiscreen` chargé dans le log). Les essais suivants au clavier simulé n'atteignaient pas la fenêtre de façon fiable : ce défaut vient de l'outil d'injection, pas du moteur.

  Limite MGUI constatée (corrigée ensuite en 6.1, et le sample clignote de nouveau par une Sequence imbriquée) :
  - un groupe (`Sequence` ou `Storyboard`) imbriqué dans une `Sequence` compte pour une durée nulle au départ du parent : `UIAnimationGroup.LengthOf` lit `child.Duration`, qu'un groupe ne calcule que dans son propre `OnStarting` ;
  - le parent se termine donc avant le groupe enfant, et sa `completed_command` part trop tôt ;
  - le sample l'évite en n'imbriquant aucun groupe ;
  - un clignotement franc (tout ou rien) demanderait un groupe imbriqué, ou une easing en marches qui n'existe pas. Question à l'auteur dans le rapport.
- [x] ✅ 5.2 Écrire l'ADR (design, décision 8, skill `adr`) et mettre à jour :
  - `docs/engine/data-driven-screens.md` : les deux champs, l'action, les règles, et l'horloge non liée au temps du monde ;
  - `docs/editor/ui-screen-editor/` : conservation et lecture dans l'aperçu ;
  - les index.

  Validation : `bash Tools/check-docs.sh --strict` passe, et `openspec validate add-ui-screen-animations` passe.

  Fait :
  - ADR-0321, renumérotée ADR-0345 en 6.4 (statut `Proposed`, à valider par l'auteur) et sa ligne dans `docs/decisions/README.md` ;
  - `docs/engine/data-driven-screens.md` : une section « Screen animations and input commands », et `play_animation` dans la table des actions, dans les règles de `on_open_command` et de `wait_fade`, et dans la liste des erreurs de chargement ;
  - `docs/engine/README.md` ;
  - `docs/editor/ui-screen-editor/screen-authoring-conventions.md` et `architecture.md`.

  Relu contre le code avant intégration :
  - l'exemple inventé, jamais chargé, est remplacé par l'écran `Splash` du sample, vu dans le lanceur (5.1) ;
  - la phrase « un bouton déjà enfoncé au chargement de l'écran ne lance rien » est retirée de la doc et de l'ADR. La détection de front se fait par vue, pas au chargement d'un écran ; la doc dit maintenant ce que teste `AHeldInput_DoesNotRunTheCommandAgain` ;
  - la limite des groupes imbriqués (voir 5.1) est ajoutée à la doc et aux conséquences de l'ADR ;
  - le redémarrage d'une animation en cours est couvert par `ARestart_StartsOverFromTheBeginning_AndRunsTheCompletedCommandOnce_TwoSecondsLater`.

## 6. Revue indépendante

- [x] ✅ 6.1 Corriger ce que la revue indépendante a trouvé (verdict REFUTED, un P2).

  Corrigé :
  - **F1 (P2)** : un appui qui ouvrait un écran lançait aussi la commande liée à la même entrée dans le nouvel écran. `ScreenStack.Update` met à jour, dans la même frame, l'écran qu'on vient d'empiler.
    - Correction : un écran ne lit aucune `input_command` à sa première `Update`.
    - Test : `DataDrivenScreenInputCommandFrameTests`, qui passe par la vraie frame (`UIRoot.RunFrame`, `UINavigationInput` réel, `ScreenStack` réel). Il échoue sans la correction (`["open:Next", "quit"]`).
    - Test unitaire : `APress_OnTheFrameTheScreenOpens_RunsNothing_UntilItIsPressedAgain`.
    - Quatre tests qui appuyaient dès la première `Update` passent maintenant d'abord par la frame d'ouverture.
    - Limite : un écran ouvert hors de la pile (par une cinématique) ignore lui aussi les entrées de sa première frame.
  - **F3** : la correction MGUI des groupes imbriqués.
    - `UIAnimationGroup.LengthOf` mesure un groupe enfant à partir de ses propres enfants. Avant, il lisait sa `Duration`, que ce groupe ne calcule qu'à son propre départ.
    - Commit MGUI `51396cde` sur la branche `xcasadio/nested-group-length`, avec 3 tests dans `CompositionTests`, qui échouaient avant la correction. Suite MGUI : 5382/5382. `Docs/animation-architecture.md` est à jour.
    - Côté moteur : `TheCompletedCommand_OfASequenceEndingWithANestedGroup_RunsAfterTheNestedGroupEnds`.
    - Le sample `Splash` clignote de nouveau en tout ou rien, par une Sequence imbriquée. Vu dans le lanceur : le texte est soit éteint, soit allumé, sans valeur intermédiaire, puis l'écran se ferme seul.
    - La doc et l'ADR ne parlent plus de limite.
  - **F2** : la doc donne les chemins animables comme exemples, sans prétendre à une liste fermée.
  - **F4** : tests ajoutés :
    - le glissement d'un élément nommé ;
    - une racine sans élément, jouée sur la fenêtre ;
    - un `play_animation` après le `close_screen` de sa propre liste ;
    - une fin d'animation pendant qu'une commande lancée par une entrée attend un fondu.

    Sans la garde `_hasLeftTheStack`, le test `close_screen` passe encore : `CloseWindow` ferme la fenêtre avant l'action suivante, et MGUI ne joue alors plus rien. La garde est redondante dans ce cas, et le test vérifie le comportement.
  - **F5** : les lignes « Source » de la spec `ui-screen-commands` pointent vers le code actuel ; l'ADR parle de durées en `TimeSpan`, pas en secondes.

  Non corrigé :
  - **F6** : l'éditeur réordonne les clés d'une entrée de `ui_animations` à l'enregistrement, et perd une entrée mal formée. C'est le comportement des autres champs de l'enveloppe.

- [x] ✅ 6.2 Traiter ce que la contre-vérification a relevé. Verdict CONFIRMED sur F1 à F5, avec une remarque P4 (N1).
  - N1 : pour mesurer un groupe imbriqué, la correction de 6.1 appelait `ComputeDuration`, qui remet aussi à zéro le calendrier du groupe. Si le parent redémarre pendant que le groupe imbriqué tourne encore, ce groupe rejoue d'un coup les enfants qu'il avait déjà lancés.
  - Corrigé dans MGUI (`14681d28`) : une `MeasureDuration` pure par groupe, qui ne touche pas au calendrier, et `LengthOf` passe par elle.
  - Test `RestartingASequence_WhileItsNestedGroupRuns_DoesNotReplayTheNestedChildrenAtOnce` : il échoue avant la correction. Suite MGUI : 5383/5383.
  - N2, pas de changement : une erreur `RepeatForever` dans un groupe imbriqué part maintenant au départ du parent. Un débordement sur des durées énormes était déjà possible avant.
- [x] ✅ 6.3 Décisions de l'auteur du 2026-12-23 : ADR-0321 (aujourd'hui ADR-0345) passe en Accepted ; deux entrées de `input_commands` sur la même entrée restent acceptées, et la première déclarée l'emporte.
  - Scénario « Deux entrées sur la même entrée » dans la spec `ui-screen-commands`, phrase dans `docs/engine/data-driven-screens.md` et dans l'ADR.
  - Test `TwoEntriesOnTheSameInput_RunTheFirstDeclaredCommandOnly`.
- [x] ✅ 6.4 Fusionner avec origin/main, qui a reçu entre-temps `animate` et `wait_animations` (ADR-0334) et les mappings à plusieurs liaisons (ADR-0336). Décision de l'auteur du 2026-12-23 : garder les deux mécanismes d'animation.
  - ADR-0321 renumérotée ADR-0345 : origin/main a publié une autre décision (le brouillard) sous ce numéro. L'ADR et `docs/engine/data-driven-screens.md` disent quand utiliser l'un ou l'autre : `wait_animations` bloque les entrées, une animation nommée non.
  - `play_animation` reste à côté d'`animate` et de `wait_animations` dans les listes autorisées (`on_open_command`, avant une attente).
  - Les entrées nommées de `UINavigationInput` lisent aussi les touches et boutons de `additional_bindings` ; un demi-axe est ignoré. Test `ANamedEntry_IsPressedByAnAdditionalKeyBinding_AndAcceptsAHalfAxis`, qui échoue quand les liaisons supplémentaires ne sont pas lues.
  - Le champ des animations nommées de `DataDrivenScreen` devient `_namedAnimations` (le nom `_animations` est pris par `animate`).

## Workflow follow-up

- Revue indépendante par l'agent verifier, puis archivage du changement.
- Côté dbz-legends-decomp : le changement `add-casaengine-project-converter` cite ce changement par son identifiant. Sa tâche de l'écran titre en interface reste ⚠️ tant que ce changement n'est pas archivé.
