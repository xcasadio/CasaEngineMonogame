# Tasks

Chaque tâche est un commit atomique et buildable, qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

**Première tâche à lancer tout de suite : A.1.** Aucun autre changement n'est nécessaire.

## Règles communes

- Une branche et un worktree par lot, créés depuis la branche du chantier. Jamais de commit sur `main`, jamais de push.
- Deux tâches lancées en même temps ne modifient jamais le même fichier : chaque tâche donne ses fichiers. Seul `tasks.md` est commun : chacun n'y change que ses lignes.
- « Build » veut dire `dotnet build CasaEngine.Editor.MonoGame.sln` sans erreur. La solution `CasaEngine.MonoGame.sln` n'est touchée qu'en I.5.
- « Tests » veut dire `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "<filtre>"`. Filtre du dossier : `FullyQualifiedName~CasaEngine.Tests.Editor.ViewportHandles.`. Pas de suite complète avant I.5. Tests graphiques en série (AGENTS.md §6).
- Un seul éditeur lancé à la fois sur la machine.
- Les tâches A à H notent leur impact documentaire ; I.2 l'écrit. Cela évite que des lots parallèles modifient les mêmes documents. Exceptions : A.2, B.1 et F.2, qui ont leurs propres documents.

## Lots et dépendances

| Lot | Contenu | Attend | Parallèle avec |
|---|---|---|---|
| A | contrat, ADR | rien | — |
| B | historique, session | A.1 (B.2 attend aussi D.1) | C, D, F.1 |
| C | choix, affichage | A.1 | B, D, F.1 |
| D | asset à sauver | A.1 | B.1, C, F.1 |
| E | branchement dans la vue et l'éditeur | B, C, D ; **E2 4.4** pour E.2 et E.3 | E.1 avec le lot 4 de E2 ; F.1, G |
| F | commandes distantes | A.1 pour F.1 ; E.3 pour F.2 | selon la tâche |
| G | outil de courbe | A.1 et **E1** | B à F |
| H | inspecteur de courbe | B.2, D.1, G.1 | E, F, G.2 à G.4 |
| I | exemple, documents, essais | voir chaque tâche | — |

```text
A.1 ─┬─ A.2
     ├─ B.1 ─┐
     ├─ D.1 ─┴─ B.2 ─┐
     ├─ C.1 ─────────┼─ E.1 ─ E.2 ─┬─ E.3 ─ F.2 ─┐
     ├─ C.2 ─────────┘             └─ E.4        │
     ├─ F.1 ─────────────────────────── (F.2)    ├─ I.2 ─ I.3 ─ I.4 ─ I.5
     └─ (E1) G.1 ─┬─ G.2                         │
                  ├─ G.3                         │
                  ├─ G.4                         │
                  ├─ I.1 ────────────────────────┤
                  └─ (B.2) H.1 ─┬─ H.2 ──────────┤
                                ├─ H.3 ──────────┤
                                └─ H.4 ──────────┘
```

**Ordre sur les fichiers communs** (E2 : `add-project-plugins` ; E4 : `add-game-lifecycle-and-full-play`) :

- `GameEditor.cs` : E2 4.1 à 4.4, puis E.2 et E.3 ici, puis E4 5.1 à 5.5.
- `WorldViewportPanel.cs` : le lot E ici, puis E4 5.1 à 5.5.
- E.1 ne touche pas `GameEditor.cs` : elle peut avancer en même temps que le lot 4 de E2.
- E2 4.4 attend D.1, qui n'attend rien de E2.
- `GameEditor.Remote.cs` : F.2 ici, puis E4 5.6.

E1 désigne le changement `add-spline-asset`. Ses tâches 1.2, 2.1 et 2.3 suffisent pour commencer G.1 sur `Spline` ; 3.2 et 4.1 sont nécessaires pour la terminer.

## A. Contrat

- [x] ✅ A.1 Ajouter le contrat et le registre de `design.md`, décision 1, et la classe vide `BuiltInViewportHandleProviders`.
  - Dépend de : rien.
  - Fichiers : `CasaEngine.EditorServices/ViewportHandles/*.cs` (nouveaux), `CasaEngine.Editor/ViewportHandles/BuiltInViewportHandleProviders.cs` (nouveau), `CasaEngine.Tests/Editor/ViewportHandles/ViewportHandleProviderRegistryTests.cs`, `CasaEngine.Tests/Editor/ViewportHandles/FakeHandleProvider.cs`.
  - Validation : build ; tests du registre : type exact, type de base le plus proche, double enregistrement refusé, retrait, événement `Changed`.
  - Commit : `feat(editor): add the viewport handle provider contract and registry`
  > Validation (2026-12-23) : build de `CasaEngine.Editor.MonoGame.sln` et de `CasaEngine.Tests` sans erreur ; 7 tests du registre réussis. `BuiltInViewportHandleProviders` a une méthode `RegisterAll` vide, que G.1 remplit et que E.3 appelle.
- [x] ✅ A.2 Écrire l'ADR-0398 : contrat dans les services d'édition, une entrée par geste, seul le relâchement valide, asset partagé écrit avec le projet.
  - Dépend de : A.1.
  - Fichiers : `docs/decisions/0398-viewport-component-handles.md`, `docs/decisions/README.md`.
  - Validation : `bash Tools/check-docs.sh --strict`.
  - Commit : `docs(decisions): record the viewport component handles contract`
  > Validation (2026-12-23) : `bash Tools/check-docs.sh --strict` sort en 1 avec 19 lignes `MISSING-DOC`, et rien d'autre : ce sont des documents prévus par les quatre changements (courbes, plugins, instance de jeu, poignées), cités avant d'être écrits. Aucune ne vient de l'ADR ni de l'index. Le contrôle ne sortira en 0 qu'après ces documents, dont ceux de I.2.

## B. Historique et session

- [x] ✅ B.1 Ajouter l'édition interactive à `EditorHistoryService` (décision 6) et appliquer la règle à `StepHistory`.
  - Dépend de : A.1.
  - Fichiers : `CasaEngine.Editor/History/EditorHistoryService.cs`, `CasaEngine.Editor/History/IEditorInteractiveEdit.cs`, `CasaEngine.Editor/Remote/EditorRemoteEditCommands.cs`, `CasaEngine.Tests/Editor/ViewportHandles/InteractiveEditTests.cs`, `docs/editor/editor-history.md`.
  - Validation : build ; tests : `Execute`, `Clear` et la suspension abandonnent puis continuent ; `Undo`, `Redo` et `history.undo` abandonnent sans dépiler ; sans édition ouverte, rien ne change. Tests existants : `FullyQualifiedName~EditorRemoteEditCommandsTests|FullyQualifiedName~EditorDirtyStateServiceTests|FullyQualifiedName~SliderGestureTests`.
  - Commit : `feat(editor): let the history cancel an open interactive edit`
  > Validation (2026-12-23) : builds sans erreur ; 105 tests réussis (dossier `ViewportHandles`, `EditorRemoteEditCommandsTests`, `EditorDirtyStateServiceTests`, `SliderGestureTests`). Quand `history.undo` ou `history.redo` ne fait qu'abandonner le geste, la réponse est `done: false, cancelled_edit: true`.
- [x] ✅ B.2 Ajouter la sous-sélection, la session et la commande d'historique (décisions 2 et 5), avec la modification ponctuelle.
  - Dépend de : B.1, D.1.
  - Fichiers : `CasaEngine.Editor/ViewportHandles/ViewportHandleSelection.cs`, `ViewportHandleEditSession.cs`, `ViewportHandleEditCommand.cs`, `CasaEngine.Tests/Editor/ViewportHandles/ViewportHandleEditSessionTests.cs`, `ViewportHandleSelectionTests.cs`.
  - Validation : build ; tests avec le fournisseur factice, sans carte graphique :
    - cent changements, une entrée, une seule fin d'édition ;
    - annuler, rétablir et abandonner au bit près ;
    - ordre du relâchement : entrée absente pendant la fin d'édition, présente au retour de l'appel ;
    - un consommateur factice qui remplace des entités au tick suivant : annuler et rétablir marchent encore ;
    - appui sans mouvement et retour au départ : aucune entrée ;
    - exception du fournisseur : geste abandonné, une ligne de journal ;
    - chaque règle de maintien et de chute de la sous-sélection.
  - Commit : `feat(editor): add the viewport handle edit session and sub-selection`
  > Validation (2026-12-23) : builds sans erreur ; 64 tests réussis dans le dossier `ViewportHandles`, avec le fournisseur factice.

## C. Choix et affichage

- [x] ✅ C.1 Ajouter le choix à l'écran et la règle de disponibilité (décisions 4 et 7), en calcul pur.
  - Dépend de : A.1.
  - Fichiers : `CasaEngine.Editor/ViewportHandles/ViewportHandlePicker.cs`, `ViewportHandleRules.cs`, `CasaEngine.Tests/Editor/ViewportHandles/ViewportHandlePickerTests.cs`, `ViewportHandleRulesTests.cs`.
  - Validation : build ; tests : rayon, plus proche du pointeur, égalité, derrière la caméra, hors de la vue, vue 2D, Play, aperçu, pilotage, aucune allocation.
  - Commit : `feat(editor): pick viewport handles in screen space`
  > Validation (2026-12-23) : builds sans erreur ; 100 tests réussis dans le dossier `ViewportHandles`, lancés avec C.2.
- [x] ✅ C.2 Ajouter la collecte et le dessin des poignées et des lignes (décision 7).
  - Dépend de : A.1.
  - Fichiers : `CasaEngine.Editor/Runtime/Overlays/EditorHandleOverlayCollector.cs`, `EditorHandleOverlayRenderer.cs`, `CasaEngine.Tests/Editor/ViewportHandles/HandleOverlayTests.cs`.
  - Validation : build ; tests : sélection d'entité ou de composant, pas de nouvelle collecte sans changement, limite de lignes, marqueurs de taille fixe, aucune allocation sur 120 images stables ; un `[GpuFact]` vérifie que l'état graphique est rendu.
  - Commit : `feat(editor): draw the handles of the selected component`
  > Validation (2026-12-23) : builds sans erreur ; 100 tests réussis dans le dossier `ViewportHandles`, lancés avec C.1, test graphique compris.

## D. Asset partagé à sauver

- [x] ✅ D.1 Ajouter `PendingSharedAssetEdits` (décision 8), avec une instance `Current`, un constructeur interne pour les tests et la liste lisible `GetModifiedAssets()` (identifiant et nom). La tâche 4.4 de E2 lit cette liste.
  - Dépend de : A.1.
  - Fichiers : `CasaEngine.Editor/ViewportHandles/PendingSharedAssetEdits.cs`, `CasaEngine.Tests/Editor/ViewportHandles/PendingSharedAssetEditsTests.cs`.
  - Validation : build ; tests sur le modèle de `PendingGameModeEditsTests` : écriture, contenu revenu à l'original non écrit, sauver puis annuler puis sauver, fichier en lecture seule, abandon, prise sur l'instance, fournisseur retiré avec un asset à sauver ; liste : deux assets donnent deux noms, un asset sauvé, revenu à l'original ou en cours de geste n'y est pas.
  - Commit : `feat(editor): track shared assets edited from the world viewport`
  > Validation (2026-12-23) : builds sans erreur ; 13 tests de `PendingSharedAssetEditsTests` réussis. `ReleaseUnmodified()` retire les inscriptions sans différence, à appeler quand un rechargement est permis (décision 8). Le fichier est écrit avec la source `WorldInspector`, comme les modes de jeu.

## E. Branchement

- [x] ✅ E.1 Brancher la poignée sélectionnée sur le gizmo : objet déplaçable hors de la liste cliquable, mode déplacement imposé, ordre du choix, Échap par étapes, attente du relâchement après un abandon, Suppr et Inser une fois par appui (décisions 3, 4, 6 et 9).
  - Dépend de : B.2, C.1.
  - Fichiers : `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`, `CasaEngine.Editor/Runtime/EditorViewportGizmoInput.cs`, `CasaEngine.Editor/ViewportHandles/ViewportHandleTransformable.cs`, `CasaEngine.Tests/Editor/ViewportHandles/ViewportHandleInputTests.cs`.
  - Validation : build ; tests des règles de clavier et d'abandon ; tests existants `FullyQualifiedName~EditorViewportGizmoInputTests|FullyQualifiedName~HiddenEntitiesViewTests|FullyQualifiedName~GizmoRayTests`.
  - Commit : `feat(editor): move the selected handle with the viewport gizmo`
  > Validation (2026-12-23) : builds sans erreur ; 161 tests réussis (dossier `ViewportHandles` et les trois classes existantes). Le geste avec une souris simulée est testé en E.4, pas ici. Écarts : interface `IViewportHandleSource` en plus, que le contrôleur de E.2 implémente ; constantes `InsertAfterId` et `DeleteId` dans `ViewportHandle.cs` ; méthode publique `Gizmo.ResetDrag()` dans `GizmoTool`, car le gizmo garde le dernier point et le reste d'accrochage du geste précédent. Ce défaut existe aussi pour les entités ; il n'est pas corrigé ici.
- [x] ✅ E.2 Brancher la vue principale : disponibilité, cible de la sélection, affichage, sous-sélection gardée aux rafraîchissements et à l'ajout d'entités, délai d'un geste distant, lignes « Handles » et « Selected handle » dans `GetAutomationStateSnapshot`.
  - Dépend de : E.1, C.2, E2 4.4.
  - Fichiers : `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/ViewportHandles/ViewportHandleController.cs`, `CasaEngine.Tests/Editor/ViewportHandles/ViewportHandleControllerTests.cs`.
  - Validation : build ; tests : entité ajoutée pendant un geste, entité retirée, monde changé, délai de 30 secondes mesuré en temps, appui de l'utilisateur pendant un geste distant.
  - Commit : `feat(editor): show and edit component handles in the world viewport`
  > Validation (2026-12-23) : Validation (2026-12-23) : builds sans erreur ; 477 tests réussis (dossiers `ViewportHandles` et `Inspector`, gizmo, vue, `AllocationWindowGuardTests`), dont 16 nouveaux. Le délai est mesuré avec un `TimeProvider`, donc sans dépendre du nombre d'images. `ViewportHandleController` sert aussi d'hôte aux commandes distantes. La vue ne montre des poignées que si `ShowsComponentHandles` est posé, ce que E.3 fait pour la vue principale. Écart : `ViewportHandleSelection.SelectComponent` en plus.
- [x] ✅ E.3 Brancher l'éditeur : sélection du composant, sauvegarde de l'asset avant le monde, abandon avant sauvegarde, contenu d'origine remis à l'ouverture d'un autre monde. Ordre de `StartPlayMode` : abandonner le geste, recharger les scripts, copier le monde, démarrer la session.
  - Dépend de : E.2, D.1, E2 4.4.
  - Fichiers : `CasaEngine.Editor/GameEditor.cs`, `CasaEngine.Tests/Editor/ViewportHandles/HandleEditingLifecycleTests.cs`.
  - Attention : E4 5.1 à 5.5 attendent cette tâche.
  - Validation : build ; tests des parties sorties de `GameEditor`, dont l'ordre de Play ; lancer l'éditeur sur une copie de `Projects/EmptyProject` : déplacer une entité, annuler, sauver, Play, Stop, comme avant.
  - Commit : `feat(editor): save, play and undo with component handle edits`
  > Validation (2026-12-23) : Validation (2026-12-23) : builds sans erreur ; 227 tests ciblés réussis (`ViewportHandles`, assets partagés, Play), dont 6 nouveaux. Éditeur lancé sur une copie d'`EmptyProject` avec `--remote` : entité créée, déplacée par `property.set` (pas à la souris), annuler, rétablir, sauver, Play, Stop : même résultat qu'avant, sans nouvel avertissement. L'ordre est dans `HandleEditingLifecycle.cs` (fichier en plus). Écarts : `GameEditor.Plugins.cs` remet aussi le contenu d'origine quand un projet avec plugins se ferme, car un état peut venir d'un plugin ; `RebuildScriptsNow` abandonne le geste avant de copier le monde.
- [x] ✅ E.4 Ajouter un test graphique d'un geste complet avec une souris simulée et le vrai gizmo.
  - Dépend de : E.2.
  - Fichiers : `CasaEngine.Tests/Editor/ViewportHandles/HandleDragGpuTests.cs`.
  - Validation : tests, en série : choisir, tirer sur X, relâcher, annuler ; puis Échap au milieu ; même résultat avec des images de 1/30 et de 1/60 de seconde. Contrôle négatif : sans l'attente du relâchement après Échap, le test échoue.
  - Commit : `test(editor): cover a full handle drag with a simulated mouse`
  > Validation (2026-12-23) : Validation (2026-12-23) : builds sans erreur ; 4 tests graphiques nouveaux, 232 tests ciblés réussis (`ViewportHandles`, gizmo). Souris et clavier simulés, avec la vraie navigation, le vrai gizmo et la vraie session : choisir, tirer sur X, relâcher, annuler ; Échap au milieu ; annuler au milieu ; Suppr enfoncée longtemps retire un seul point et jamais l'entité. Contrôle négatif fait : sans l'attente du relâchement, le test d'Échap échoue, car le gizmo garde l'axe. Défaut trouvé et corrigé : le gizmo perdait le premier pas du pointeur, donc la distance dépendait du nombre d'images (5 % d'écart entre 30 et 60). `Gizmo.StartDrag` remplace `ResetDrag` et mesure depuis l'appui, pour les poignées seulement ; le déplacement d'une entité garde ce défaut, hors tâche.

## F. Commandes distantes

- [x] ✅ F.1 Écrire les six commandes de la décision 11 contre une petite interface `IEditorRemoteHandleHost`, sans les brancher.
  - Dépend de : A.1.
  - Fichiers : `CasaEngine.Editor/Remote/EditorRemoteHandleCommands.cs`, `CasaEngine.Editor/Remote/IEditorRemoteHandleHost.cs`, `CasaEngine.Tests/Editor/Remote/EditorRemoteHandleCommandsTests.cs`.
  - Validation : build ; tests avec un hôte factice : réponses, arguments manquants ou en trop, `position` et `delta` ensemble refusés, nombre non fini refusé, geste absent, refus pendant Play.
  - Commit : `feat(editor): add remote commands for viewport handles`
  > Validation (2026-12-23) : builds sans erreur ; 30 tests de `EditorRemoteHandleCommandsTests` réussis avec un hôte factice. Les commandes ne sont pas encore branchées (F.2). Un argument inconnu est refusé.
- [x] ✅ F.2 Brancher les commandes dans l'éditeur et mettre à jour leur document (55 commandes deviennent 61, si E2 et E4 n'en ont pas ajouté avant).
  - Dépend de : F.1, E.3. E4 5.6 attend cette tâche.
  - Fichiers : `CasaEngine.Editor/Remote/EditorRemoteControl.cs`, `CasaEngine.Editor/GameEditor.Remote.cs`, `docs/editor/editor-remote-control.md`, `docs/architecture/remote-control-and-automation.md`.
  - Validation : build ; `FullyQualifiedName~CasaEngine.Tests.Editor.Remote.` ; `casa-editor commands` liste les six commandes dans l'éditeur lancé ; `bash Tools/check-docs.sh --strict`.
  - Commit : `feat(editor): serve the viewport handle commands`
  > Validation (2026-12-23) : builds sans erreur ; 576 tests réussis (`CasaEngine.Tests.Editor.Remote.`). Dans l'éditeur lancé sur une copie de l'exemple, `casa-editor commands` liste 61 commandes, dont les six `viewport.*`. Le contrôle `check-docs.sh --strict` de ces deux documents est lancé avec I.2, et son résultat est noté là.

## G. Outil de courbe (attend E1)

- [x] ✅ G.1 Écrire le fournisseur de courbe : points, ligne, plages colorées, déplacement, états, asset partagé. Créer les fichiers partiels de G.2, G.3 et G.4 avec des réponses vides, et diriger chaque action vers l'un d'eux selon la poignée choisie. L'enregistrer dans `BuiltInViewportHandleProviders`.
  - Dépend de : A.1, E1 (types, composant, notifications, écrivain).
  - Fichiers : `CasaEngine.Editor/ViewportHandles/Splines/SplineHandleProvider.cs`, `SplineHandleTarget.cs`, `SplineHandleState.cs`, `SplineHandleTarget.Actions.cs`, `SplineHandleTarget.Tangents.cs`, `SplineHandleTarget.Markers.cs`, `CasaEngine.Editor/ViewportHandles/BuiltInViewportHandleProviders.cs`, `CasaEngine.Tests/Editor/ViewportHandles/SplineHandleTargetTests.cs`.
  - Validation : build ; tests : composant déplacé, tourné et mis à l'échelle ; bits gardés sur les axes non touchés ; échelle nulle ; composant sans courbe ; une seule fin d'édition vue par un consommateur ; `RuntimeSpline` posée, rien n'est modifiable ; deux composants sur la même courbe.
  - Commit : `feat(editor): edit spline points through viewport handles`
  > Validation (2026-12-23) : builds sans erreur ; 123 tests réussis dans le dossier `ViewportHandles`, dont 11 nouveaux sans carte graphique. `chantier/add-spline-asset` est fusionnée jusqu'à la longueur d'arc. Fichier de test en plus : `SplineHandleScene.cs`, partagé par G.2 à G.4. Une plage plus courte qu'une ligne colore la ligne qui contient son début.
- [x] ✅ G.2 Ajouter insérer, supprimer, ouvrir et fermer.
  - Dépend de : G.1.
  - Fichiers : `SplineHandleTarget.Actions.cs`, `CasaEngine.Tests/Editor/ViewportHandles/SplineHandleActionsTests.cs`.
  - Validation : build ; tests : chaque scénario de la spec, courbe ouverte et fermée, dernier point, canaux et plages rendus au bit près par l'annulation.
  - Commit : `feat(editor): insert, delete and close spline points`
  > Validation (2026-12-23) : builds sans erreur ; 156 tests réussis dans le dossier `ViewportHandles`. Après un point supprimé, le point d'avant est choisi : Inser puis Suppr revient au départ. Au bout d'une courbe ouverte en Bézier, le nouveau point reçoit des tangentes d'un tiers du pas.
- [x] ✅ G.3 Ajouter les tangentes et l'action `align_tangents` (décision 9).
  - Dépend de : G.1.
  - Fichiers : `SplineHandleTarget.Tangents.cs`, `CasaEngine.Tests/Editor/ViewportHandles/SplineTangentHandlesTests.cs`.
  - Validation : build ; tests : aucune hors Bézier, déplacement d'une tangente sans bouger le point, tangentes opposées ou brisées, `align_tangents`, annulation.
  - Commit : `feat(editor): edit spline tangents through viewport handles`
  > Validation (2026-12-23) : builds sans erreur ; 141 tests réussis dans le dossier `ViewportHandles`, lancés avec G.4. `align_tangents` : la tangente choisie garde sa place, la sortante si le point est choisi ; une tangente nulle prend l'opposé de l'autre ; deux tangentes nulles sont refusées avec la raison. Les tangentes sans effet, aux bouts d'une courbe ouverte, sont affichées aussi.
- [x] ✅ G.4 Ajouter les poignées de marqueurs : déplacer, insérer après, supprimer.
  - Dépend de : G.1.
  - Fichiers : `SplineHandleTarget.Markers.cs`, `CasaEngine.Tests/Editor/ViewportHandles/SplineMarkerHandlesTests.cs`.
  - Validation : build ; tests : points inchangés au bit près, ordre conservé après insertion et suppression, annulation.
  - Commit : `feat(editor): edit spline markers through viewport handles`
  > Validation (2026-12-23) : builds sans erreur ; 141 tests réussis dans le dossier `ViewportHandles`, lancés avec G.3. Le nouveau marqueur est une copie du marqueur choisi, à mi-chemin du suivant ; après le dernier, il continue du même pas. Une suppression choisit le marqueur d'avant.

## H. Inspecteur de courbe (attend E1)

- [x] ✅ H.1 Ajouter `SplineComponentEditor` : courbe, nombre d'utilisations, point sélectionné, boutons d'action, lecture seule hors du monde, `NeedsRebuild`. Le changement de mode vers Bézier suit la décision 9. Créer les fichiers partiels de H.2, H.3 et H.4 avec des sections vides.
  - Dépend de : B.2, D.1, G.1.
  - Fichiers : `CasaEngine.Editor/Controls/ComponentEditors/SplineComponentEditor.cs`, `SplineComponentEditor.Channels.cs`, `SplineComponentEditor.Ranges.cs`, `SplineComponentEditor.Markers.cs`, `ComponentEditorBase.cs`, `ComponentEditorRegistry.cs`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Tests/Editor/Inspector/SplineComponentEditorTests.cs`.
  - Attention : E2 modifie aussi `ComponentEditorRegistry.cs`. Ici, une seule ligne.
  - Validation : build ; tests : une entrée par champ validé, lignes refaites après une insertion ou un changement de poignée, lecture seule dans l'éditeur d'entité, compte des utilisations, passage en Bézier sans changer la forme ; `FullyQualifiedName~CasaEngine.Tests.Editor.Inspector.`.
  - Commit : `feat(editor): add the spline section to the inspector`
  > Validation (2026-12-23) : builds sans erreur ; 407 tests réussis (dossiers `ViewportHandles` et `Inspector`, 11 tests de `SplineComponentEditorTests`), lancés avec H.2 à H.4. Écarts : `EditorHandleOverlayCollector.AddComponents` devient interne, pour compter aussi les composants racines ; `SplineHandleScene` sait utiliser l'état global de l'éditeur. Précision de la décision 9 : `ComputeSmoothTangents` n'est appelée qu'en venant de Catmull-Rom ; une courbe linéaire garde sa forme avec des tangentes nulles. Une action refusée affiche sa raison sous la ligne « Points ». Panneau non essayé dans l'éditeur lancé (I.4).
- [x] ✅ H.2 Éditer les canaux : valeur à chaque point, nom, ajout et suppression d'un canal.
  - Dépend de : H.1.
  - Fichiers : `SplineComponentEditor.Channels.cs`, `CasaEngine.Tests/Editor/Inspector/SplineChannelRowsTests.cs`.
  - Validation : build ; tests : modifier, ajouter, supprimer, valeur refusée, annuler au bit près.
  - Commit : `feat(editor): edit spline channels in the inspector`
  > Validation (2026-12-23) : 407 tests réussis dans les dossiers `ViewportHandles` et `Inspector`, dont 6 pour les canaux. Fichier de test en plus : `SplineEditorScene.cs`, partagé par H.2 à H.4.
- [x] ✅ H.3 Éditer les plages : début, fin, nom, ajout, suppression.
  - Dépend de : H.1.
  - Fichiers : `SplineComponentEditor.Ranges.cs`, `CasaEngine.Tests/Editor/Inspector/SplineRangeRowsTests.cs`.
  - Validation : build ; tests : modifier, ajouter, supprimer, plage refusée, plage qui passe par la jonction d'une courbe fermée.
  - Commit : `feat(editor): edit spline ranges in the inspector`
  > Validation (2026-12-23) : 407 tests réussis dans les dossiers `ViewportHandles` et `Inspector`, dont 6 pour les plages.
- [x] ✅ H.4 Éditer les marqueurs : nom, position, valeur, ajout, suppression.
  - Dépend de : H.1.
  - Fichiers : `SplineComponentEditor.Markers.cs`, `CasaEngine.Tests/Editor/Inspector/SplineMarkerRowsTests.cs`.
  - Validation : build ; tests : modifier, ajouter le premier marqueur, supprimer, valeur refusée, annuler au bit près.
  - Commit : `feat(editor): edit spline markers in the inspector`
  > Validation (2026-12-23) : 407 tests réussis dans les dossiers `ViewportHandles` et `Inspector`, dont 4 pour les marqueurs.

## I. Exemple, documents et essais

- [x] ✅ I.1 Créer `Projects/SplineEditingSample` : un monde avec une courbe fermée de huit points, un canal `width`, une plage `tunnel`, deux marqueurs, et deux entités qui partagent cette courbe. La seconde est tournée et mise à l'échelle. Aucun code de jeu.
  - Dépend de : E1, G.1.
  - Fichiers : `Projects/SplineEditingSample/`, `docs/engine/demos-and-samples.md`.
  - Validation : le projet s'ouvre dans l'éditeur sans avertissement ; les deux courbes sont visibles une fois sélectionnées, donc après E.3.
  - Commit : `feat(samples): add a spline editing sample project`
  > Validation (2026-12-23) : le projet s'ouvre dans l'éditeur sur une copie, sans avertissement ni erreur dans `logs.read` ; les deux entités ont leur composant de courbe ; Play puis Stop passent. Il reste à voir les deux courbes sélectionnées dans la vue, possible après E.3. Une troisième entité porte une caméra, pour Play. Le lien vers `docs/engine/splines.md` sera mis quand E1 aura écrit ce document.
  > Validation (2026-12-24) : dans l'éditeur lancé sur une copie, chaque entité sélectionnée montre sa courbe, le tunnel orange, les huit points et les deux marqueurs (captures regardées par un agent). Les entités étaient réduites ou déplacées sur la copie, pour tenir dans la vue de départ.
- [x] ✅ I.2 Écrire le guide de l'éditeur et le document d'architecture, avec un exemple complet de fournisseur, le scénario I.4 et les limites. Prendre les deux captures.
  - Dépend de : E.4, F.2, G.2, G.3, G.4, H.2, H.3, H.4, I.1.
  - Fichiers : `docs/editor/viewport-component-handles.md`, `docs/architecture/viewport-component-handles.md`, `docs/editor/world-editing.md`, `docs/editor/README.md`, `docs/architecture/README.md`, `docs/images/README.md`, `docs/images/editor/`, `docs/documentation-coverage.md` (ligne S29), `Projects/SplineEditingSample/README.md`.
  - Validation : l'exemple de fournisseur compile dans un test ; `bash Tools/check-docs.sh --strict` ; verdict de `doc-verifier`.
  - Commit : `docs(editor): document component handles and spline editing`
  > Validation (2026-12-24) : l'exemple de fournisseur du document est comparé au fichier compilé par un test, 109 tests réussis avec le registre. `check-docs.sh --strict` sort en 1 avec six lignes `MISSING-DOC`, et rien d'autre : trois documents de `add-project-plugins` pas encore écrits ici. Aucune ligne ne vient de ces documents ni de ceux de F.2. Verdict de `doc-verifier` non demandé : il revient à l'orchestrateur.
- [x] ✅ I.3 Essai par un agent, sans souris, sur une copie de l'exemple et avec `--remote`. Enregistrer les étapes dans un script pour `casa-editor run`.
  - Dépend de : I.2.
  - Fichiers : `Projects/SplineEditingSample/remote-drag-check.json`.
  - Validation : lister ; tirer le point 2 en trois pas ; capturer au milieu ; valider ; annuler ; tirer puis abandonner ; insérer ; supprimer ; sauver ; annuler ; sauver ; comparer les fichiers ; vérifier le refus pendant Play. Joindre le compte rendu sous cette tâche.
  - Commit : `test(samples): add a remote check of spline handle drags`
  > Validation (2026-12-24) : essai fait dans l'éditeur lancé, sur une copie. `casa-editor run` sort en 0 pour les 19 commandes : liste, point 2 tiré en trois pas avec une capture au milieu, validation, annulation, geste abandonné, insertion, suppression, sauvegarde, deux annulations, sauvegarde, liste. Après la première sauvegarde, le fichier de la courbe diffère ; après la seconde, il a les mêmes valeurs qu'au départ (seule la mise en forme du texte change). Pendant Play, `handle_select`, `handle_drag_begin` et `handle_action` sont refusées avec `play_mode_active`. Aucun avertissement ni erreur au journal. Écart : deux annulations au lieu d'une avant la seconde sauvegarde, une par action, pour pouvoir comparer les fichiers. La capture du milieu ne montre qu'un bout de la courbe dans la vue de départ.
- [ ] 🧪 I.4 Scénario à essayer par l'auteur. La tâche reste 🧪 jusqu'à sa réponse.
  - Dépend de : I.3.
  - Fichiers : ce fichier seulement.
  - Étapes :
    1. Ouvrir `Projects/SplineEditingSample` et cliquer sur la première entité. La courbe et huit points apparaissent, avec le tunnel d'une autre couleur.
    2. Cliquer sur un point. L'entité reste sélectionnée dans la hiérarchie et l'inspecteur montre le point.
    3. Tirer l'axe X, relâcher. Les deux courbes changent. Ctrl+Z : le point revient en une fois.
    4. Tirer encore, presser Échap avant de relâcher. Le point revient et ne bouge plus.
    5. Tirer jusqu'à sortir de la vue, revenir, relâcher. Le geste continue sans saut.
    6. Inser, puis Suppr. Un point s'ajoute, puis disparaît. L'entité reste.
    7. Ouvrir la courbe, puis la fermer, avec le bouton de l'inspecteur.
    8. Changer une largeur et la fin du tunnel dans l'inspecteur. Annuler deux fois.
    9. Tirer un point, sauver. L'étoile du titre disparaît. Ctrl+Z : l'étoile revient.
    10. Lancer Play : aucune poignée. Stop, resélectionner l'entité : les poignées reviennent.
    11. Refaire les étapes 2 à 4 sur la seconde entité, puis en vue 2D.
    12. Passer la courbe en Bézier : sa forme ne change pas. Tirer une tangente, puis un marqueur. Annuler deux fois.
  - Validation : réponse de l'auteur, étape par étape.
  - Commit : `docs(openspec): record the manual check of spline editing`
  > Validation (2026-12-24) : scénario joué par un agent, par commandes à distance, dans l'éditeur lancé sur des copies, captures regardées. Ce n'est pas la réponse de l'auteur, toujours attendue. Les deux entités étaient réduites (et la seconde déplacée) pour tenir dans la vue.
    - Vu et conforme : 1 (courbe, huit points, tunnel orange) ; 3 (le point bouge sur les deux courbes, une annulation le remet) ; 4 (geste abandonné : le point revient, un mouvement de plus est refusé) ; 6 (neuf points puis les huit d'avant, l'entité reste) ; 7 (ouverte, puis fermée) ; 9 (l'étoile, sur l'onglet du monde, part à la sauvegarde et revient à l'annulation) ; 10 (rien pendant Play ni après Stop, tout revient à la sélection) ; 11 pour la seconde entité en vue 3D.
    - En partie : 2 (entité et composant sélectionnés, mais les lignes du point sont plus bas dans l'inspecteur, hors de la capture) ; 12 (tangente tirée, l'autre suit, marqueur tiré, deux annulations : conforme, sur une copie déjà écrite en Bézier).
    - Non joué dans l'éditeur lancé : 5, 8, l'étape 11 en vue 2D, le passage en Bézier de l'étape 12 ; et partout la vraie souris, les touches (Échap, Inser, Suppr, Ctrl+Z, Ctrl+S) et les boutons et champs de l'inspecteur. Seuls des tests couvrent ces gestes. En vue 2D, sortir de la vue abandonne le geste (limite D8 du guide).
    - Aucun avertissement ni erreur au journal ; réglages du joueur inchangés (mêmes SHA-1).
- [ ] 🧪 I.5 Validation finale : build des deux solutions, tests par groupes sous le chien de garde (AGENTS.md §6), revue indépendante du code, `openspec validate --all`.
  - Dépend de : toutes les autres tâches.
  - Fichiers : ce fichier seulement.
  - Validation : résultats exacts écrits sous cette tâche. Une correction trouvée ici est un commit à part.
  - Commit : `docs(openspec): record the final validation of viewport handles`
  > Validation (2026-12-24) : les deux solutions se construisent, sortie 0 et aucune erreur ; `openspec validate --all` : 17 réussis, 0 échec.
    - Revue indépendante : six constats, corrigés avec un test en échec d'abord (d9a6f027c, 34b5ad5f2, ac30c7b8f, d2a8d14d6, b7a0111cb), puis 1489 tests ciblés réussis. Une seconde lecture les a jugés bons à fusionner.
    - Tests ajoutés ensuite (d8b51d46b, c21508090). Le pas d'accrochage est vérifié à chaque image : les 16 cas accrochés échouent sans accrochage et avec un pas multiplié par 2, 0,5 ou 0,7. Avant ce renfort, un pas divisé par deux passait. Code rétabli : 284 tests réussis (`ViewportHandles` et gizmo).
    - Reste à faire par l'orchestrateur : la suite complète par groupes, une seule fois sur l'état fusionné. Elle n'a pas été lancée ici.
