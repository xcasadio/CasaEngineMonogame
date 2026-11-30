# Restructuration des documents : couverture des décisions, lot 02

Rapport de T3.1 ([docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md)), référence `8db18fc9`.

| Plan | Tableau D | Décisions D dans le plan | Lignes D relevées | Décisions en route | Sans ADR |
|---|---|---|---|---|---|
| `cutscene-editor-fidelity-tasks.md` | oui | 5 | 5 | 24 | 10 (dont 6 architecture/format/API/backend) |
| `cutscene-editor-outliner-details-tasks.md` | oui | 4 | 4 | 22 | 11 (dont 8 architecture/format/API/backend) |
| `cutscene-editor-placement-tasks.md` | oui | 6 | 6 | 27 | 12 (dont 7 architecture/format/API/backend) |
| `cutscene-editor-preview-tasks.md` | oui | 7 | 7 | 16 | 12 (dont 8 architecture/format/API/backend) |
| `cutscene-editor-recette.md` | non | 0 | 0 | 11 | 4 (dont 0 architecture/format/API/backend) |

## `cutscene-editor-fidelity-tasks.md`

- Tableau de décisions `D<n>` : oui (5 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'aperçu joue dans une copie isolée d'un monde, jamais dans le monde de l'éditeur ni dans le jeu. | ADR-0135 |
| D2 | Dans l'aperçu, un changement de monde et l'enchaînement vers une autre cutscene sont signalés, pas exécutés ; le son est coupé par défaut avec un bouton ; les fondus sont dessinés sur l'aperçu. | ADR-0135 |
| D3 | Le temps s'affiche en secondes et en images. | ADR-0135 |
| D4 | Mode autonome : plan approuvé d'avance, exécution enchaînée, aucun push ni fusion. | SANS ADR (conduite de chantier) |
| D5 | L'auteur valide à distance sur captures d'écran ; sa recette réelle a lieu à la fin. | SANS ADR (conduite de chantier) |
| P1 | Le fondu est dessiné dans l'image de l'aperçu par une surcouche enregistrée sur la vue de rendu du viewport (crochet `IPostUIOverlay` du moteur) ; un rectangle sur toute la vue, couleur et mélange de l'effet d'écran de l'aperçu ; runtime non modifié. | ADR-0142 |
| P2 | Le rectangle est dessiné en coordonnées d'écran avec `SpriteBatch` ; états du périphérique graphique restaurés. | ADR-0142 |
| P3 | États de mélange du moteur recopiés dans l'éditeur (opaque `One`/`Zero` alpha `Max`, alpha non prémultiplié, additif, soustractif), comparés champ par champ par un test ; voile non dessiné si alpha 2 ou moins. | ADR-0142 |
| P4 | La ligne d'état garde la mention textuelle du fondu (« Screen fade in progress », « Screen overlay rgba(…) »). | ADR-0142 |
| P5 | Entrée simulée : un `ExitOnInput` passé est « armé » (le dernier remplace le précédent, l'arme tombe à la fin de la lecture) ; un bouton `Press "<nom>"` par entrée armée sous la barre de transport, aucun bouton sinon. | ADR-0142 |
| P6 | Appuyer arrête la lecture et l'aperçu écrit « Input "<nom>": the game would play <cutscene suivante>. The play ends here. » ; la suivante n'est pas jouée ; état « Ended », monde et tête de lecture inchangés. | ADR-0142 |
| P7 | L'entrée simulée n'agit que pendant une lecture en cours ou en pause, pas pendant une recherche ; aucun périphérique, un bouton. | ADR-0142 |
| P8 | Bouton `Sound: off` / `Sound: on` dans la barre de transport, éteint à chaque ouverture de document, non mémorisé. | ADR-0142 |
| P9 | Les actions de son ont toujours un service : l'hôte possède un service muet (`AudioService` sur le périphérique muet du moteur, recréé à chaque remise à zéro) et ne donne le service de l'éditeur que si le son est allumé et que le pas est un pas de lecture normale (mode `Running`) ; durées toujours celles du jeu (`FadeMusic` attend sa durée) ; rien n'est entendu pendant une recherche ; une musique lancée avant l'instant d'une recherche ne s'entend pas, `Restart` nécessaire. | ADR-0142 |
| P10 | L'état du mélangeur de l'éditeur est relevé une seule fois par lancement (jamais à l'allumage du bouton) et rendu propre à chaque pause, `Stop`, recherche, pas d'image, relance, fin de lecture, extinction, changement de monde d'aperçu et fermeture : voix du monde d'aperçu arrêtées, musiques arrêtées, mélangeur remis dans l'état relevé ; arrêt et non pause. | ADR-0142 |
| P11 | Si le projet coupe le bus principal, le son reste inaudible même allumé ; diagnostics et documentation le disent. | ADR-0142 |
| P12 | Restent figés : animations de sprites, physique, scripts (politique d'exécution commune à tous les mondes de l'éditeur) ; la vidéo sur sprite joue déjà. | ADR-0142 |
| P13 | Automatisation : `--cutscene-preview-sound` et `--cutscene-preview-input <nom>` (attente d'au plus 120 frames d'éditeur d'une entrée armée, sinon refusée et notée) ; diagnostics du voile, des entrées armées, de l'entrée simulée et du son (relevé des pas). | ADR-0142 |
| P14 | Aucun sample ne joue de son et le plan n'en ajoute pas ; le son est validé par des tests avec le faux périphérique et par l'oreille de l'auteur. | ADR-0142 |
| P15 | Le runtime `CasaEngine/` n'est pas modifié. | ADR-0142 |
| E1 | T1.1 : API ajoutée à `CutscenePreviewEffectHost` : constructeur optionnel `CutscenePreviewEffectHost(AudioService editorAudio = null)`, `IsSoundOn`, `IsNormalPlayStep`, `EditorAudio`, `EditorAudioLent`, `NormalPlayStepCount`, `OtherStepCount`, `LastStepWasNormalPlay`, `ArmedInput`, `ArmedInputNames`, `ArmedNextCutscene`, `ArmedVersion`, `Disarm()`, `TrySimulateInput(nom, out suivante)`, `TakeMixerSnapshot()`, `RestoreEditorAudio(propriétaire)`, `Dispose()` ; `Audio` ne rend plus jamais `null` ; `Reset()` remet la même instance de `ScreenEffects` dans son premier état (noir, alpha 255, mélange par défaut, couche sous l'interface, inactif) ; l'armement a lieu avant le contrôle qui évite d'enregistrer deux fois une demande ; relevé des pas (deux compteurs). | SANS ADR (architecture/format/API/backend) |
| E2 | T2.1 : `CutsceneScreenFadeOverlay` (`CasaEngine.Editor/Runtime/Overlays/`, surcouche `IPostUIOverlay` liée à un `ScreenEffectService`, étirement sur `graphicsDevice.Viewport` car la cible liée peut être intermédiaire quand les ombres sont actives) ; `WorldViewportPanel.SetPostUiOverlay` (interne, enregistrée à la création de la vue ou tout de suite, retirée à la libération) ; le document pose la surcouche sur le viewport de son aperçu. | SANS ADR (architecture/format/API/backend) |
| E3 | T2.2 : la session reçoit `editorRuntime.AudioSystemComponent?.Service` à sa création ; API `SetSound(bool)`, `IsSoundOn`, `SimulateInput(nom)`, `EndedByInput`, `SimulatedInput`, `SimulatedNextCutscene`, `ArmedInputNames`, `ArmedInputVersion`, `ArmedNextCutscene` ; `IsNormalPlayStep` vaut « mode du transport `Running` » juste avant `_transport.Advance` et faux juste après ; ordre de `Launch` : `Stop()`, `TakeMixerSnapshot()`, `_host.Reset()`, suite ; `Stop()` de la session fait lui-même le « rendre propre » ; `Status` compte `EndedByInput` comme la fin par changement de monde ; l'hôte est libéré après le nettoyage et avant le pilote du monde. | SANS ADR (architecture/format/API/backend) |
| E4 | T2.3 : `SimulatePreviewInput(nom)` sur le document (faux sans aperçu, sans lecture, en recherche ou pour un nom non armé) ; la rangée de boutons n'est reconstruite que depuis `Update` quand `ArmedInputVersion` change, jamais depuis le clic ; si la cutscene suivante est vide, le texte dit `no cutscene` (choix local non prévu par le plan). | SANS ADR (architecture/format/API/backend) |
| E5 | T2.4 : `SetPreviewSound(bool)` sur le document (faux sans aperçu, sans asset ou document libéré) ; `GameEditor.SilenceInactiveCutscenePreviews`, appelée sur `EditorContextService.ActiveDocumentChanged`, remet `SetPreviewSound(false)` sur tout document cutscene qui n'est pas le nouveau document actif, donc le bouton repasse à `Sound: off` (choix local non prévu par le plan). | SANS ADR (architecture/format/API/backend) |
| E6 | T2.5 : `EditorAutomationOptions.CutscenePreviewSound` et `CutscenePreviewInput` (comptées dans `HasAutomation` ; un nom qui commence par `--` n'est pas pris pour un nom, choix local) ; `--cutscene-preview-input` est la dernière étape du transport, ignorée avec `--cutscene-preview-stop` ; ajouts de diagnostics `IsPreviewPlayActive`, `PreviewArmedInputCount`, `PreviewStepCount`, `HasEditorAudio`, `IsEditorMasterMuted`, `EditorAudioLent`. | SANS ADR (architecture/format/API/backend) |
| E7 | T4.1 : `CutsceneTimelinePanel.GetDisplayedDuration(durée, hasDraggableItem)` n'ajoute la marge après la fin que si au moins un élément se glisse ; l'ajustement du zoom lit la durée affichée (marge comprise) ; tête de lecture, recherches et barres ouvertes gardent la durée réelle ; corrige un défaut de la tranche F (barres de défilement et dernière rangée coupée sur `loop.cutscene`). | ADR-0141 (P7 précisé) |
| E8 | Conduite du plan : après trois relectures refusées (4 défauts, puis 2, puis 1 sur le son), l'auteur décide le 2026-11-19 « Non, tout ensemble » : les trois sujets (fondus, entrée simulée, son) restent dans une seule tranche, le plan s'exécute sans quatrième relecture, la vérification indépendante après exécution reste due ; le dernier défaut est corrigé par le relevé des pas (T1.1 étape 4 bis). | SANS ADR (conduite de chantier) |
| E9 | Règles sur les tests : aucun test d'avant le plan modifié, sauf deux exceptions nommées (texte exact de la ligne d'état ou de la barre ; test de l'hôte affirmant `Audio` nul ou `FadeMusic` sans attente) ; `TheHostPlaysNoSound_AndOwnsItsScreenEffectService` devient `TheHostAlwaysHasAnAudioService_AndOwnsItsScreenEffectService` ; phase 4 : les tests ajoutés par le plan de la tranche F peuvent être mis à jour (`TheZoomFit_ReadsTheDurationOfTheProjection_NotTheOneOfTheModel` renommé `TheZoomFit_ReadsTheDisplayedDuration_RoomIncludedWhenTheModelHasRoom` et inversé ; `TheModel_ReflectsTheProjectionOfTheSample_AndIsReadOnly` revenu à sa forme d'origine). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- O1 : le son ne peut être validé ni par une capture ni sur un sample ; validé par des tests avec le faux périphérique, puis par l'écoute de l'auteur (T1.1, T2.2, T2.4). Le plan dit que rien n'a été écouté et qu'aucun test ne construit la session ; la recette de l'auteur est acceptée le 2026-11-19 pour les tranches A à G (« recette OK »).
- O2 : l'arrêt des musiques de l'aperçu porte sur le lecteur de musique partagé de l'éditeur ; `StopMusic` et un `PlayMusic` en fondu enchaîné agissent aussi sur lui ; les voix ne sont arrêtées que pour le monde d'aperçu ; à confirmer à la recette (T1.1, T2.2). Non résolu dans le plan.
- O3 : le voile est dessiné après l'interface de la vue ; `OpenScreen` n'affiche rien dans l'aperçu, l'ordre voile/écran ne se pose pas ici (T2.1). Non résolu dans le plan.
- O7 : reporté, avec deux documents cutscene ouverts, un aperçu resté en arrière-plan qui a prêté le service de son arrête les musiques et remet le mélangeur dans son état relevé quand sa lecture se termine ou que son onglet se ferme, ce qui coupe le son de l'aperçu au premier plan ; relancer la lecture le rétablit (T2.2, T2.4).
- O8 : reporté, mineur : le dessin du voile alloue un petit tableau par frame tant qu'un voile est visible ; après une entrée simulée la ligne d'état commence par « Preview: Stopped. » alors que la barre dit « Ended » ; le relevé des pas compte des pas « normaux » quand aucune lecture ne court (61 pas relevés sans lecture) (T2.1, T2.3, T1.1).
- O9 : à noter, `VideoSpriteComponentGpuTests.InitializeWithWorld_WhenTheFirstPictureCannotBeDecoded_ThrowsDisposesThePlayer_AndReleasesTheHold` a échoué une fois pendant l'exécution puis réussi à la relance, sans rapport avec la tranche.
- Levés ou résolus : O4 (arbitrages P1 à P15 acceptés en bloc le 2026-11-19), O5 (plan relancé, E8), O6 (vérifications indépendantes CONFIRMED, pixels du voile mesurés à sept instants).
- Notes sous tâches ✅ : T2.1, l'enregistrement et le retrait de la surcouche sur le viewport ne sont pas testés (un `WorldViewportPanel` ne se construit pas sans le runtime de l'éditeur), validés par les captures ; T2.6, un déplacement `MoveSprite` commencé avant l'arrêt va jusqu'à son terme (comportement du runtime, le même dans le jeu) ; T3.1, limites du son documentées : un fondu de musique commencé pendant une lecture audible continue d'agir sur le volume de musique de l'éditeur jusqu'au point d'arrêt suivant, rendre l'état du mélangeur annule aussi un réglage fait par ailleurs entre le lancement et ce point d'arrêt, le service muet écrit un avertissement dans le journal pour chaque son qu'il ne peut pas jouer.
- Hors périmètre écrit : animations de sprites, physique et scripts dans l'aperçu (politique d'exécution par monde) ; jouer dans l'aperçu la cutscene vers laquelle une entrée ou un changement de monde mènerait ; mettre le son en pause et le reprendre, faire jouer après une recherche la musique lancée avant l'instant atteint ; mémoriser l'état du bouton du son ; un sample sonore ; tout changement du format `.cutscene`, du runtime `CasaEngine/` ou de MGUI.
- Triage : aucun autre reste (terminé et archivé le 2026-11-19, recette « recette OK », arbitrages P « Acceptés en bloc », fusionné dans `main` et poussé).

## `cutscene-editor-outliner-details-tasks.md`

- Tableau de décisions `D<n>` : oui (4 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'arbre d'actions reste le modèle enregistré ; le format `.cutscene` ne change pas (D1 et D4 du plan de la tranche A). | ADR-0136 |
| D2 | L'arbre permet dès cette tranche d'ajouter, de supprimer et de dupliquer des actions ; le réordonnancement à la souris reste pour plus tard. | ADR-0136 |
| D3 | Mode autonome : plan approuvé d'avance, exécution enchaînée, aucun push ni fusion. | SANS ADR (conduite de chantier) |
| D4 | L'auteur valide à distance sur captures d'écran ; sa recette réelle a lieu à la fin. | SANS ADR (conduite de chantier) |
| P1 | L'arbre va dans le panneau Hierarchy et les détails dans le panneau Inspector, par le mécanisme des panneaux contextuels (`ContextualPanelDefinition`) ; le document garde transport, état et aperçu, qui occupe toute la zone. | ADR-0136 |
| P2 | Règle d'insertion : si l'action sélectionnée est `Sequence`, `Parallel` ou `Repeat`, la nouvelle action devient son dernier enfant ; sinon elle est insérée juste après la sélection dans le même parent ; sans sélection, ajoutée à la fin de la racine quand c'est un conteneur. | ADR-0136 |
| P3 | L'action racine ne se supprime pas et ne se duplique pas ; supprimer un conteneur supprime ses enfants ; dupliquer un sous-arbre qui porte une erreur de format, une perte de chargement ou un type inconnu est refusé avec un message. | ADR-0136 |
| P4 | Une action créée reçoit les valeurs par défaut de sa classe, sauf `Repeat.count` = 1 et `WaitFrames.frames` = 1 ; elle peut être invalide ; la sauvegarde reste permise (la garde ne consulte pas le validateur), y compris pour un conteneur vidé. | ADR-0136 |
| P5 | Les références se choisissent dans une liste déroulante des assets du bon type ; valeur écrite = celle que lit le runtime (GUID pour un son, nom de fichier pour un monde, nom du catalogue sinon) ; valeur absente du catalogue conservée et affichée « (missing) ». | ADR-0136 |
| P6 | L'entité se choisit dans la liste des noms d'entités du monde d'aperçu ; sans monde d'aperçu, le champ redevient une zone de texte. | ADR-0136 |
| P7 | Champ numérique = saisie avec boutons − et +, bornée par les limites du validateur ; frappe validée par Entrée ou perte du focus en une entrée d'historique, boutons validés tout de suite ; vide = « pas de valeur » pour une propriété annulable. | ADR-0136 |
| P8 | `FadeScreen.r`, `g` et `b` s'affichent comme un seul champ couleur dont la validation écrit les trois propriétés en une entrée d'historique. | ADR-0136 |
| P9 | `PlaySound.bus_name` et la liste `ExitOnInput.inputs` restent en zone de texte. | ADR-0136 |
| P10 | Les lignes « Runtime state » (monde de l'éditeur en mode Play) passent dans l'Inspector sous le titre « Editor play mode », affichées sans sélection, avec chemin du fichier, validation et pertes de chargement. | ADR-0136 |
| P11 | Les tests de `CutsceneAssetInspectorPanelTests` qui dépendent de la structure en lignes de texte sont réécrits sur la nouvelle structure, en gardant l'intention de chacun. | SANS ADR (conduite de chantier) |
| P12 | Cliquer une entité dans l'aperçu pour remplir le champ est reporté. | ADR-0136 |
| E1 | T1.1 : `CutsceneActionProperty` gagne, de façon additive, `Semantic` (valeur simple, entité, son, sprite, écran, monde, cutscene, mapping de boutons, liste d'entrées), `Minimum`, `Maximum`, `IsMinimumExclusive` ; `CutsceneReferenceOptions` (fonction pure) ; bornes cohérentes avec `CutsceneValidator`, propriétés d'octet (`FadeScreen.r/g/b`) sans borne déclarée (0 à 255 par la nature `Byte`). | ADR-0136 |
| E2 | T1.2 : `CutsceneActionCatalog` (catégories Flow, Timing, Movement, Sprites, Audio, Screen, World and input ; `Create(type)`, `CanHaveChildren`, `GetChildren`) et `CutsceneActionSummary.Describe(action)` ; 23 types de `CutsceneActionTypes` au catalogue. | ADR-0136 |
| E3 | T1.2 : le clonage d'une action et de son sous-arbre passe par un aller-retour `Save` puis `Load` de `CutsceneAssetJsonSerializer` sur un asset temporaire (`SaveAction` est privée) ; un type inconnu ou une erreur de format n'est donc pas copié. | SANS ADR (architecture/format/API/backend) |
| E4 | T1.3 : `CutsceneActionTree` (parent, indice, cible d'insertion, chemin du type `root_action.actions[1]`), `InsertCutsceneActionCommand`, `RemoveCutsceneActionCommand` (`IEditorCommand`) ; la suppression retire les pertes de chargement du sous-arbre et les remet à leur indice d'origine à l'annulation ; ajouts internes `CutsceneEditSession.IndexOfLoadLoss` et `InsertLoadLoss`, `TryCreateDuplicate`, `GetDuplicateRefusal`, `GetRefusal`. | SANS ADR (architecture/format/API/backend) |
| E5 | T2.1 : le document est le point d'entrée unique des modifications : `SelectedAction`, `SelectAction`, `SelectionChanged`, `SetProperty`, `SetProperties` (une entrée, `CutscenePropertyChange` interne, `EditorCompositeCommand`), `AddAction`, `DuplicateSelectedAction`, `RemoveSelectedAction`, `DocumentChanged` ; la sélection est vidée à chaque `DocumentChanged` si l'action n'est plus dans l'arbre ; une lecture en cours est relancée sur l'asset modifié ; la session d'aperçu expose les noms d'entités ; sans monde d'aperçu, le viewport est replié au profit d'un message. | SANS ADR (architecture/format/API/backend) |
| E6 | T2.2 : `CutsceneOutlinerPanel` (`SetEditorPanel(document)`) reconstruit l'arbre sur `DocumentChanged` seulement, conserve nœuds dépliés et sélection par référence d'action ; liste déroulante plate préfixée par catégorie (`Sprites / MoveSprite`) ; menu clic droit Duplicate et Delete ; branche cutscene ajoutée à `GameEditor.OnDockHostActivePanelChanged` (appel de `ActivateCutsceneDocument`) pour que le clic sur un onglet rende le document et son historique actifs ; l'arbre est ajouté sans `MGScrollViewer` supplémentaire (`MGTreeView` porte le sien). | SANS ADR (architecture/format/API/backend) |
| E7 | T2.3 : `CutsceneDetailsPanel`, `CutsceneNumberField`, `CutsceneTextCommitBinding` (dans `CasaEngine.Editor/Controls/Cutscenes/`) ; le texte en attente du champ focalisé est validé avant toute reconstruction ; un changement du document avec la même action sélectionnée remplit les champs en place sous drapeau ; événement interne `RuntimeDisplayChanged` ; boutons − et + de 1 en 1 (0,1 quand la borne haute est 1). | SANS ADR (architecture/format/API/backend) |
| E8 | T2.4 : `CutsceneDetailsPanel.ChoiceRow` (« (none) », choix, valeur stockée « (missing) » conservée, jamais réécrite) ; quand il n'y a rien à choisir (catalogue sans asset du type, monde sans entité nommée), la référence reste une zone de texte ; la colonne de propriétés du document et `RefreshInspector` (devenu `RefreshHeader`), `AddActionNode`, `CreateFieldRow`, `CommitField` sont supprimés. | SANS ADR (architecture/format/API/backend) |
| E9 | T2.5 : options `--cutscene-select-action <chemin>`, `--cutscene-add-action <Type>`, `--cutscene-reactivate` (comptent dans `HasAutomation`, s'enchaînent dans cet ordre, une étape par image, rien n'est enregistré) ; `CutsceneActionTree.TryResolvePath` et `CountActions` ; diagnostics étendus. | SANS ADR (architecture/format/API/backend) |
| E10 | T2.6 : défaut de MGUI (`MGTreeView.SelectItem` appelle `ScrollIntoView` avec un mauvais espace de coordonnées, l'arbre va tout en bas) contourné dans `CutsceneOutlinerPanel` (annulation du décalage puis `EnsureItemVisible`) sans modifier MGUI ; libellés jamais sur deux lignes (colonne de libellés à 132 px), bouton x avec infobulle `Clear value` et emplacement réservé, couleur opaque écrite `#RRGGBB` dans les résumés, texte en attente écrit avant `Dispose` du document à la fermeture d'un onglet. | SANS ADR (architecture/format/API/backend) |

### Restes à faire et points ouverts

- O1 : `MGComboBox<T>` ne sait pas grouper, la liste des types est plate préfixée par catégorie ; un vrai menu par catégorie est à voir avec la tranche E (T2.2). Non résolu dans le plan.
- O2 : `ExitOnInput.inputs` reste une liste en texte ; la proposer depuis les boutons du mapping demande de charger le mapping (T2.3). Non résolu dans le plan.
- O3 : les panneaux Hierarchy et Inspector font environ 350 et 320 px de large à 1600 px ; lisibilité des libellés longs à juger sur les captures (T2.6). Défaut noté sous T2.6 (✅) : les résumés longs de l'arbre (`MoveSprite` de `ring-left`, `TintSprite`) restent coupés à droite, lisibles par une barre de défilement horizontale. Non résolu dans le plan.
- O4 levé le 2026-11-19 (arbitrages P1 à P12 acceptés en bloc).
- Notes sous tâches ✅ : T2.1, le redémarrage de la lecture sur `DocumentChanged` et le message sans monde d'aperçu ne sont pas couverts par un test (le banc n'a pas de session d'aperçu) ; T2.2, les tests ne couvrent pas l'activation par clic d'onglet (vérifiée en T2.5 par diagnostics) ; T2.4, la liste d'entités alimentée par un vrai monde d'aperçu n'est pas couverte par un test ; T2.6, pas de test de la fermeture d'onglet (`GameEditor` non instanciable sans périphérique graphique) ; les champs typés ne sont pas visibles sur une capture avant T2.5.
- Hors périmètre écrit : timeline, tête de lecture, pause (tranches C et D) ; réordonner, déplacer ou envelopper des actions, glisser-déposer, copier-coller, sélection multiple (tranche E) ; cliquer une entité dans l'aperçu (P12), gizmo de destination ; vérifier qu'une entité nommée existe dans tous les mondes ; question « modifications non enregistrées » à la fermeture d'un onglet ; tout changement du runtime, du format `.cutscene` ou de MGUI.
- Triage : aucun autre reste (terminé et archivé le 2026-11-19, recette « recette OK », arbitrages P « Acceptés en bloc », fusionné dans `main` et poussé).

## `cutscene-editor-placement-tasks.md`

- Tableau de décisions `D<n>` : oui (6 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'arbre d'actions reste le modèle enregistré ; la timeline en est une projection ; pas d'asset de pistes séparé. | ADR-0141 |
| D2 | Le placement libre passe par une action du format (annoncé à l'auteur avant la tranche). | ADR-0141 |
| D3 | Le temps s'affiche en secondes et en images. | ADR-0135 |
| D4 | Mode autonome : plan approuvé d'avance, exécution enchaînée, aucun push ni fusion. | SANS ADR (conduite de chantier) |
| D5 | L'auteur valide à distance sur captures d'écran ; sa recette réelle a lieu à la fin. | SANS ADR (conduite de chantier) |
| D6 | Une seule action à la fois (pas de sélection multiple), comme à la tranche E. | ADR-0141 |
| P1 | Le format gagne un seul type d'action, `At` : `{"type": "At", "seconds": 1.5, "actions": [ … ]}` ; attend `seconds` puis joue ses enfants à la suite ; équivaut à `Sequence[Wait(seconds), …]` ; dans un `Parallel`, `seconds` est l'instant du clip. | ADR-0141 |
| P2 | Pourquoi une action plutôt que `Sequence[Wait, X]`, un instant de départ par action (changerait le sens de `Sequence`) ou un asset de pistes (D1). | ADR-0141 |
| P3 | `seconds` manquant = 0 ; négatif ou non numérique = erreur de validation ; liste d'enfants vide = avertissement des conteneurs ; version de schéma inchangée, comme pour `Repeat` ; un moteur plus ancien charge `At` en type inconnu et refuse la cutscene. | ADR-0141 |
| P4 | Projection : les enfants d'un `At` sont placés à `début de l'At + seconds` ; l'`At` retient la séquence `seconds` plus la durée de ses enfants ; pas d'élément de timeline pour l'`At`. | ADR-0141 |
| P5 | Règle unique de ce qui se glisse : seul l'élément principal d'une action (pas la plage « more » d'un `Repeat`) ; on remonte au premier parent : `At` (premier enfant) change `seconds`, `Parallel` enveloppe le nœud dans un `At` (une entrée d'historique), `Sequence` ou `Repeat` (premier enfant) on recommence avec ce parent, racine rien. | ADR-0141 |
| P6 | Conversion du glisser par différence : nouveau `seconds` = actuel (0 pour un enveloppement) + (instant de dépôt − début actuel), aligné sur 1/60 s, borné à 0 ; pas de magnétisme sur les autres éléments ; le contrôle pose le début sur le curseur (comportement gardé à ce stade, remplacé en T4.1). | ADR-0141 |
| P7 | Marge après la fin : durée affichée = durée réelle + le plus grand de (un quart de la durée réelle, 2 s) ; tête de lecture et recherches bornées à la durée réelle ; précisé le 2026-11-19 (plan de finition de la tranche G, T4.1) : marge ajoutée seulement si au moins un élément se glisse, ajustement du zoom sur la durée affichée. | ADR-0141 |
| P8 | Un élément qui se glisse a son bord gauche plus clair et une infobulle qui le dit. | ADR-0141 |
| P9 | `Add here` : clic droit dans le vide des pistes (par catégorie puis type) ; l'action est créée dans un `At` à l'instant du curseur, ajouté à la fin du `Parallel` cible (le `Parallel` sélectionné, sinon le plus proche `Parallel` parent) ; sans cible l'entrée n'est pas proposée ; instant compté depuis le début du `Parallel`, aligné sur 1/60 s, borné à 0 ; la projection enregistre le début de chaque conteneur. | ADR-0141 |
| P10 | `At` rejoint les conteneurs de l'éditeur (catalogue Flow, `Wrap in`, `Ungroup`, glisser-déposer « dans », copier-coller) ; créé à 0 s ; résumé « At  1.5 s » ; dégrouper un `At` abandonne son délai. | ADR-0141 |
| P11 | Le champ `Seconds` d'un `At` s'édite dans l'Inspector comme celui d'un `Wait`. | ADR-0141 |
| P12 | Ctrl + glisser (duplication du contrôle générique) ne fait rien dans la timeline des cutscenes ; Suppr, Retour arrière, Ctrl+D et Ctrl+C sont marqués traités sans effet quand un élément glissable est sélectionné (Ctrl+V non) ; les raccourcis globaux de la tranche E continuent d'agir. | ADR-0141 |
| P13 | Déplacer un clip change le document, donc efface les durées mesurées de l'aperçu et rejoue l'aperçu selon les règles existantes. | ADR-0141 |
| P14 | Automatisation : `--cutscene-edit-ops` gagne `place:<secondes>` et `addat:<Type>:<secondes>` ; les diagnostics donnent par élément la règle de glisser et le début de chaque `Parallel`. | ADR-0141 |
| P15 | Sample `Projects/SpriteCutsceneSample/Cutscenes/stagger.cutscene` (un `Parallel` de quatre `At`), déclaré dans `AssetInfos.json` ; seule modification de `Projects/` du plan. | ADR-0141 |
| P16 | Pas d'étirement des barres (durée = propriété de l'action) ; pas de déplacement d'un clip d'une rangée à l'autre. | ADR-0141 |
| P17 | ADR du format écrite `Proposed` ; `Accepted` à la confirmation de l'auteur (nom `At`, clé `seconds`). | ADR-0141 |
| E1 | T1.1 : avant toute modification du code, test des empreintes `CutsceneSaveFingerprintTests` : table fixe de 14 chemins, empreinte SHA-256 du texte enregistré (fins de ligne normalisées en `\n`), relevée sur le code de `4dc53f84`, pour prouver que l'enregistrement des 14 fichiers `.cutscene` existants ne change pas. | SANS ADR (conduite de chantier) |
| E2 | T1.3 : `CutscenePlacement.Resolve(racine, action)` et `Resolve(racine, élément)` (règle de P5), `ConvertDrop(secondsActuel, débutActuel, instantDeDépôt)` (P6), `LowestInstant(...)` ; `CutsceneTimelineLayout.TryGetContainerStart` ; `CutsceneTimelineItem.IsPrimary` (faux seulement pour la plage « more » d'un `Repeat`). | SANS ADR (architecture/format/API/backend) |
| E3 | T1.4 : commandes de placement en une entrée d'historique (`EditorCompositeCommand`) : `CutscenePlacement.GetPlaceRefusal`, `TryCreatePlace(session, action, seconds, out error)`, `FindTargetParallel(racine, sélection)`, `GetAddRefusal`, `TryCreateAdd(session, cible, type, seconds, out créée, out error)` ; refus d'un `seconds` égal à l'actuel, d'un temps négatif ou non fini ; un enveloppement à 0 s est permis. | SANS ADR (architecture/format/API/backend) |
| E4 | T2.1 : `CutsceneAssetInspectorPanel.PlaceActionAt(action, instant)`, `AddActionAt(type, instant)`, `GetPlaceActionRefusal`, `GetAddActionAtRefusal` (avec et sans type) ; la projection est calculée avec les durées mesurées de l'aperçu ; refus pendant une session de jeu et sans contexte d'historique. | SANS ADR (architecture/format/API/backend) |
| E5 | T2.2 : `CutsceneTimelineEditPolicy` (`SnapTime` aligne sur 1/60 s et borne au plus bas instant, `CanMoveItem` garde, pas d'étirement ni d'insertion, magnétisme du contrôle activé) ; `CutsceneTimelineItemInfo.LowestInstantSeconds` ; `CutsceneTimelinePanel.GetDisplayedDuration` ; `LastPlaceRefusal` et `LastPlaceRequestSeconds` pour les diagnostics ; seuls les éléments autorisés par P5 sont `IsEditable` et `CanMove`, les pistes restent non éditables ; aucun abonné aux événements de suppression, duplication, copie, collage, insertion du contrôle ; contrôle générique `Controls/Timeline/` non modifié à cette tâche. | SANS ADR (architecture/format/API/backend) |
| E6 | T2.3 : `CutsceneActionMenu.CreateAddHere(fenêtre, document, instant, onResult)` (rend null si `GetAddActionAtRefusal(instant)` refuse), construction par catégorie factorisée dans `CreateCatalogueMenu` ; le clic droit dans le vide ne change pas la sélection ; le menu d'un élément est inchangé. | SANS ADR (architecture/format/API/backend) |
| E7 | T2.4 : `CutsceneEditOperation.TryParseSeconds` (nombre fini, culture invariante, point décimal ; `1,6`, `1.6 s`, `NaN`, `Infinity` refusés) ; `addat` rejoint `move` et `draghover` dans la règle de coupe au dernier `:` ; une opération mal formée ou sans sélection est refusée par un message de diagnostics sans arrêter les suivantes. | SANS ADR (architecture/format/API/backend) |
| E8 | T4.1 : option de construction `keepGrabOffset` (propriété `KeepGrabOffsetEnabled`, fausse par défaut) dans le contrôle générique `TimelineControl` / `TimelineViewport` : un déplacement retient l'écart entre l'instant d'appui et le début de l'élément (borné à la durée de l'élément) ; étirements et marqueurs inchangés ; activée par `CutsceneTimelinePanel`. Remplace le comportement accepté en P6 (barre saisie par le milieu qui saute). | SANS ADR (architecture/format/API/backend) |
| E9 | Règles du plan : suite de tests verte à chaque commit (T1.1 fait connaître `At` au runtime, aux services et à la projection dans un seul commit) ; runtime `CasaEngine/` touché seulement par T1.1 et dans `Framework/Cutscenes/`, `Projects/` seulement par T1.5, `MGUI/` jamais ; tests existants modifiés selon trois exceptions nommées (tests qui énumèrent les types, `EveryActionTypeHasAnItemOrIsExplicitlyWithoutOne`, `RepositoryCutsceneCount` 14 à 15, affirmation de durée de `TheModel_ReflectsTheProjectionOfTheSample_AndIsReadOnly`) ; phase 4 : un fichier de `Controls/Timeline/` peut changer par une option désactivée par défaut, et les tests ajoutés par ce plan (T1.1 à T2.4) peuvent être réécrits (trois tests de T2.2 mis à jour, O5 levé). | SANS ADR (conduite de chantier) |
| E10 | Environnement : l'éditeur de l'auteur verrouillant `CasaEngine.Editor/bin`, l'éditeur a été compilé dans un dossier hors dépôt et les tests lancés avec un dossier de sortie à part (`-p:OutDir=…`) ; la règle « deux solutions à 0 erreur » n'est donc pas tenue à la lettre pour T2.4, T2.5, T3.1 et T4.1 (16 erreurs de copie MSB3021 / MSB3027, aucune erreur de compilation). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- O2 : le glisser réel dans la timeline ne peut pas être essayé dans l'éditeur lancé ; validé par les tests avec le harnais et par l'opération `place`, puis par la recette de l'auteur (T2.2, T2.5). Non résolu dans le plan (la recette de l'auteur est acceptée le 2026-11-19).
- O3 : les branches d'un `Parallel` démarrent une mise à jour après lui ; un clip posé à 0,5 s part une image plus tard dans l'aperçu que sa barre ne l'indique ; comportement existant du `Parallel`, non changé (T1.1, T1.3).
- O7 : reporté, un mouvement de quelques pixels après le seuil de glisser déplace encore la barre de la distance du curseur, alignée sur l'image ; à un zoom très fort cela peut dépasser une image (T4.1).
- O8 : reporté, `place:-1` et `addat:<Type>:-1` sont ramenés à 0 au lieu d'être refusés ; le menu `Add here` n'est proposé que sur une rangée de piste, pas sous la dernière (limite du contrôle générique) ; les tests de `Add here` appellent la création du menu, pas le chemin du clic droit (T2.3, T2.4).
- O9 : à noter, `GetFormatErrors_ExistsForTheTenActionClassesThatCarryOne` renommé en `…Eleven…` par T1.1.
- O10 : à refaire éditeur fermé, le build de `CasaEngine.Editor.MonoGame.sln` vers le dossier habituel à 0 erreur (erreurs de copie seulement).
- Levés ou résolus : O1 (forme de `At` confirmée le 2026-11-18, ADR-0141 `Accepted`), O4 (arbitrages P1 à P17 acceptés en bloc le 2026-11-19), O5 (trois tests de T2.2 mis à jour), O6 (vérifications indépendantes CONFIRMED, sans point bloquant).
- Constats non bloquants sous tâches ✅ : T2.5, la ligne d'état n'écrit pas les refus de `place` et `addat` (lus seulement dans les diagnostics) ; la bande claire du bord gauche est discrète sur la première barre qui touche le bord de la règle.
- Hors périmètre écrit : étirer une barre ; changer un clip de rangée ; magnétisme sur les autres éléments ; sélection multiple ; conversion automatique d'une cutscene existante en clips placés ; courbes et images clés par propriété ; aperçu du son, fondus dessinés, entrées simulées (tranche G) ; tout changement de MGUI et tout changement du format autre que le type `At`.
- Triage : aucun autre reste (terminé et archivé le 2026-11-19, recette « recette OK », arbitrages P « Acceptés en bloc », fusionné dans `main` et poussé).

## `cutscene-editor-preview-tasks.md`

- Tableau de décisions `D<n>` : oui (7 lignes)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'arbre d'actions reste le modèle enregistré ; la timeline en est une projection, puis une action « section temporelle » permettra le placement libre des clips ; pas de nouvel asset à pistes. | ADR-0135 |
| D2 | Dans l'aperçu, sprites animés, physique et scripts restent figés pour cette tranche ; rendre la politique d'exécution propre à chaque monde est reporté. | ADR-0135 |
| D3 | En aperçu : `ChangeWorld` et l'enchaînement d'`ExitOnInput` sont seulement signalés ; son coupé par défaut avec un bouton pour l'activer ; fondus dessinés sur l'aperçu. | ADR-0135 |
| D4 | Le monde affiché est trouvé automatiquement, avec une liste de choix mémorisée dans les réglages de l'éditeur ; le format `.cutscene` ne change pas. | ADR-0135 |
| D5 | Le temps s'affiche en secondes et en images. | ADR-0135 |
| D6 | Le travail continue sur la branche `chantier/cutscene-property-editing` ; ADR-0134 est conservé et complété. | SANS ADR (conduite de chantier) |
| D7 | L'auteur valide à distance sur captures d'écran de l'éditeur ; sa recette réelle a lieu à la fin. | SANS ADR (conduite de chantier) |
| P1 | Point d'injection du runtime : interface publique `ICutsceneEffectHost` et propriété `CutsceneDirector.EffectHost` (nulle par défaut), trois membres `AudioService Audio`, `ScreenEffectService ScreenEffects`, `bool AllowGameRequest(CutsceneActionData action)` ; nulle, comportement inchangé. | ADR-0135 |
| P2 | `AllowGameRequest` est interrogé avant `ChangeWorld`, `OpenScreen`, `PlayVideo` et `ExitOnInput` ; sur `false`, l'action est sautée et la lecture continue (contrôle placé avant le test « pas de `GameManager` » et avant `ExitOnInputResolver`, couvre `Repeat` et `Parallel`). | ADR-0135 |
| P3 | En aperçu, un `ChangeWorld` sauté termine la lecture au pas suivant, avec le message « changerait de monde vers X ». | ADR-0135 |
| P4 | `MoveTo` échoue proprement (`FailPlay`, `Ended` avec `Failed`) au lieu de lever une exception (délai dépassé, entité absente, entité sans `CharacterControllerComponent`). | ADR-0135 |
| P5 | Ordre de choix du monde d'aperçu : choix mémorisé pour cette cutscene, puis monde dont elle est la cutscene de démarrage (`startup_cutscene_asset_id`), puis `FirstWorldLoaded`, puis premier monde par nom de fichier. | SANS ADR (architecture/format/API/backend) |
| P6 | Le choix est mémorisé dans `<projet>/.casaeditor/cutscene-preview.editor.json`, par identifiant de cutscene ; fichier absent ou illisible = réglages vides (message de log pour le second cas). | SANS ADR (architecture/format/API/backend) |
| P7 | Lecture et redémarrage reconstruisent toujours le monde d'aperçu depuis l'asset, car `Stop` ne restaure rien. | ADR-0135 |
| P8 | La tranche A livre D3 en partie : son coupé sans bouton, fondus exécutés avec leur durée mais affichés en texte dans la ligne d'état ; bouton du son et dessin des fondus en tranche G (réalisés ensuite par ADR-0142). | SANS ADR (conduite de chantier) |
| P9 | ADR-0014 n'est pas réécrit : sa ligne `Status` reçoit la mention « decision 2 superseded by ADR-0135 ». | ADR-0135 |
| E1 | T1.2 : la surcharge privée `PlaySound(action, world)` est conservée (elle délègue sans hôte) parce que `AudioServiceVariationTests` l'appelle par réflexion. | SANS ADR (conduite de chantier) |
| E2 | T2.3 : `PreviewWorldDriver.Rebuild(Func<World>)`, surcharge additive pour un monde issu de `LoadCopy<World>` puis `LoadContent` ; les appelants actuels ne changent pas. | SANS ADR (architecture/format/API/backend) |
| E3 | T2.3 : `CutscenePreviewSession` joue une copie de l'asset obtenue par `CutsceneAssetJsonSerializer.Save` puis `Load` ; le premier pas après une reconstruction du monde est borné à 1/30 s. | SANS ADR (architecture/format/API/backend) |
| E4 | T2.4 : le constructeur `CutsceneAssetInspectorPanel(MGWindow)` est conservé (sans runtime, pas d'aperçu) ; une surcharge reçoit en plus `GraphicsDevice`, `HostedEditorGameAdapter` et `IWindowInputSource`. L'aperçu utilise la caméra 2D de face (`UseFront2dCamera`) cadrée par `FocusBounds` sur l'ensemble des entités. | SANS ADR (architecture/format/API/backend) |
| E5 | T2.5 : option `--cutscene-preview-play` (compte dans `HasAutomation`) ; `--capture-delay` se compte depuis le début de la lecture ; les diagnostics écrivent état, actions signalées, entités du monde d'aperçu et monde courant de l'éditeur. | SANS ADR (architecture/format/API/backend) |
| E6 | T2.1 : `CutscenePreviewWorldResolver` (logique pure, sans accès disque) et `CutscenePreviewSettings` dans `CasaEngine.EditorServices/Cutscenes/` ; mondes identifiés par `Guid` ; `FirstWorldLoaded` comparé au nom de fichier sans tenir compte de la casse ; lecture de la seule clé `startup_cutscene_asset_id` du `.world`. | SANS ADR (architecture/format/API/backend) |
| E7 | T2.2 : `CutscenePreviewEffectHost` (`CasaEngine.EditorServices/Cutscenes/`) : `Audio` nul, `ScreenEffects` propre avancé par `Update(float)`, `AllowGameRequest` toujours `false`, une entrée par instance d'action, indicateur « fin demandée » sur `ChangeWorld`, méthode de remise à zéro à chaque lecture. | SANS ADR (architecture/format/API/backend) |

### Restes à faire et points ouverts

- O1 : la résolution virtuelle propre au monde (`UseWorldVirtualResolution`, ADR-0087) est un réglage du jeu entier ; l'aperçu ne l'applique pas ; effet sur le cadrage à constater sur les captures (T2.4). Non résolu dans le plan.
- O2 : `WorldViewportPanel` n'utilise jamais la caméra du monde ; le cadrage du jeu est à juger sur les captures (T2.4). Non résolu dans le plan.
- O3 : en aperçu, `FadeMusic` n'attend pas sa durée faute de service de son ; minutage différent du jeu (T2.2, tranche G). Non résolu dans le plan (ADR-0142, P9, le lève ensuite : source ADR-0142).
- O4 : coût d'un monde d'aperçu par document ouvert non mesuré ; le monde d'aperçu partage la politique d'exécution du jeu de l'éditeur (scripts et physique tourneraient pendant le mode Play) (T2.3). Non résolu dans le plan.
- O5 levé le 2026-11-19 (arbitrages P1 à P9 acceptés en bloc).
- Écarts notés sous T2.5 (✅) : la ligne d'état n'affiche pas « Would change the world » (la lecture est déjà `Completed` quand l'aperçu lève l'arrêt) ; le fondu blanc n'est pas dessiné (texte seulement, P8).
- Notes sous T2.3 et T2.4 (✅) : aucun test ajouté (graphics device requis) ; cadrage sur les entités non vérifiable avant T2.5 ; entités de `SpriteWorld` `is_visible: false` jusqu'à leur `ShowSprite`.
- Hors périmètre écrit : timeline, arbre, détails typés, édition de structure (tranches B à F) ; pause, temps courant et déplacement ; dessin des fondus, son en aperçu, simulation de l'entrée (tranche G) ; animations, physique et scripts dans l'aperçu (D2) ; recherche du monde par les enchaînements d'`ExitOnInput` ; question « modifications non enregistrées » à la fermeture d'un onglet ; tout changement du format `.cutscene`.
- Triage : aucun autre reste (terminé et archivé le 2026-11-19, recette « recette OK », arbitrages P « Acceptés en bloc », fusionné dans `main` et poussé).

## `cutscene-editor-recette.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`)

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | La recette est une liste de gestes à cocher, tranche par tranche (A à G), pour ce qu'aucun agent n'a pu vérifier : clics, glisser, clavier et son réels ; le reste a été vérifié par des tests et des lancements automatisés, sans entrée envoyée à l'éditeur. | SANS ADR (conduite de chantier) |
| E2 | Préparation : branche `chantier/cutscene-property-editing`, tête `80c70fcc` ou plus récente, projet `Projects/SpriteCutsceneSample/SpriteCutsceneSample.json` (`loop.cutscene`, `exit.cutscene`, `stagger.cutscene`) ; un Ctrl+S réécrit le fichier du sample dans sa forme canonique : ne pas enregistrer, ou rétablir par `git checkout -- Projects/SpriteCutsceneSample` ; le son demande une cutscene d'un projet de l'auteur qui joue `PlaySound`, `PlayMusic` ou `FadeMusic` (aucun sample du dépôt n'en a). | SANS ADR (conduite de chantier) |
| E3 | Arbitrage à confirmer, plan B : l'arbre des actions est dans Hierarchy et les détails dans Inspector, pas dans l'onglet du document. | ADR-0136 |
| E4 | Arbitrage à confirmer, plan C : la timeline est un panneau ancrable, amené au premier plan à l'ouverture d'une cutscene. | ADR-0137 |
| E5 | Arbitrage à confirmer, plan D : `Stop` remet l'aperçu à l'état de départ ; à la fin d'une lecture la tête reste à la fin ; une modification en pause rejoue jusqu'au même instant. | ADR-0138 |
| E6 | Arbitrage à confirmer, plan E : une seule action à la fois, sans sélection multiple ; aucun glisser de structure dans la timeline. | ADR-0140 |
| E7 | Arbitrage à confirmer, plan F : seuls se glissent dans le temps le premier enfant d'un `At` et un enfant direct d'un `Parallel` ; l'instant s'aligne sur 1/60 s. | ADR-0141 |
| E8 | Arbitrage à confirmer, plan G : une entrée simulée signale et arrête sans jouer la cutscene suivante ; le son est éteint à chaque ouverture et s'arrête au lieu de se mettre en pause. | ADR-0142 |
| E9 | Résultat du 2026-11-19 : recette acceptée par l'auteur (« recette OK ») ; arbitrages P des plans acceptés en bloc le même jour (« Acceptés en bloc ») ; la liste et les plans des tranches sont archivés ; fusion de la branche dans `main` et tout push restent des décisions de l'auteur. | SANS ADR (conduite de chantier) |
| E10 | Écart signalé à la recette : un document cutscene modifié se fermait sans question ; traité par le plan `editor-unsaved-documents-tasks.md` (ADR-0143). | ADR-0143 |
| E11 | Limites connues, à ne pas signaler : animations, physique et scripts figés dans l'aperçu ; pas de sélection multiple, d'étirement de barre, de changement de rangée, de magnétisme, de déplacement au clavier ni de raccourci clavier du transport ; pas de défilement automatique ni de dépliage automatique d'un conteneur pendant un glisser dans l'arbre ; branches d'un `Parallel` démarrées une image après lui ; au premier instant (0 s), un `FadeScreen` et les actions placées dans un `Parallel` ne sont pas encore visibles ; une barre dont la durée se mesure reprend sa durée estimée après un déplacement de clip jusqu'à la lecture suivante ; avec deux documents cutscene ouverts, un aperçu en arrière-plan peut couper le son de celui du premier plan ; cosmétique (« A ExitOnInput » dans un message de refus, chemin long coupé dans l'Inspector, ligne d'état « Preview: Stopped » contre barre « Ended »). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucune case de la liste n'est cochée dans le fichier ; le résultat global est écrit à la fin (« recette OK », 2026-11-19), sans détail par ligne.
- La recette du plan `editor-unsaved-documents-tasks.md` (ADR-0143), qui traite l'écart de la fermeture d'un document modifié sans question, reste à faire (texte de la recette ; le triage la nomme aussi comme traitement de l'écart).
- Non expliqué : l'auteur a vu un onglet se fermer au clic du milieu de la souris ; aucun code lu ne ferme un onglet sur ce clic ; à réessayer sur la version courante (le triage le note comme toujours non expliqué).
- Mesure demandée : chaque retour en arrière de la tête de lecture reconstruit le monde d'aperçu, un glisser vers l'arrière peut être lent sur un grand monde ; « le mesurer sur un de vos mondes serait utile ».
- Le son n'a pas pu être écouté sur un sample du dépôt : il demande une cutscene d'un projet de l'auteur.
- Triage : aucun autre reste (recette faite par l'auteur le 2026-11-19, archivée).

## Seconde lecture des plans `sans tableau D`

Lecture indépendante de `cutscene-editor-recette.md`, original contre section ci-dessus. Numéros de ligne de l'original (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-recette.md`). Tous les restes et points ouverts sont couverts. Compléments relevés :

- L82 (format de fichier) : « La forme écrite est `{"type": "At", "seconds": …, "actions": [ … ]}` ».
- L20 : « Fermer et rouvrir le document : le dernier monde choisi est retenu ».
- L86-88 : fondu de l'aperçu jusqu'au noir, restauration au `Stop`, voile limité au viewport.
- L95 : après un `FadeMusic`, le mode Play (F5) retrouve le volume musical normal.
- L97 : `Projects/VideoSpriteSample`, `Cutscenes/loop.cutscene`, la vidéo s'affiche et avance dans l'aperçu.

## ADR de rattrapage

Décision de l'auteur du 2026-11-30 : une ADR `Proposed` par plan reprend ses lignes `SANS ADR (architecture/format/API/backend)`. Les lignes `SANS ADR (conduite de chantier)` ne deviennent pas des ADR.

| Plan | ADR | Lignes reprises |
|---|---|---|
| `cutscene-editor-fidelity-tasks.md` | [ADR-0178](../decisions/0178-backfill-cutscene-editor-fidelity.md) | 6 |
| `cutscene-editor-outliner-details-tasks.md` | [ADR-0179](../decisions/0179-backfill-cutscene-editor-outliner-details.md) | 8 |
| `cutscene-editor-placement-tasks.md` | [ADR-0180](../decisions/0180-backfill-cutscene-editor-placement.md) | 7 |
| `cutscene-editor-preview-tasks.md` | [ADR-0181](../decisions/0181-backfill-cutscene-editor-preview.md) | 8 |
