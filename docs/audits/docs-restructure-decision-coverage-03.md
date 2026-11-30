# Restructuration des documents : couverture des décisions, lot 03

Rapport de T3.1 ([docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md)), référence `8db18fc9`.

| Plan | Tableau D | Décisions D dans le plan | Lignes D relevées | Décisions en route | Sans ADR |
|---|---|---|---|---|---|
| `cutscene-editor-structure-tasks.md` | oui | 5 | 5 | 25 | 10 |
| `cutscene-editor-timeline-tasks.md` | oui | 5 | 5 | 25 | 12 |
| `cutscene-editor-transport-tasks.md` | oui | 5 | 5 | 26 | 10 |
| `cutscene-property-editing-tasks.md` | oui | 7 | 7 | 19 | 8 |
| `data-driven-screen-flow-tasks.md` | oui | 3 | 3 | 19 | 9 |

## `cutscene-editor-structure-tasks.md`

- Tableau de décisions `D<n>` : oui (5 lignes). Les arbitrages de l'agent `P1` à `P16` forment un second tableau, relevé sous « en route » (ADR-0140 les porte tous).
- Plan : tranche E du programme « éditeur de cutscenes visuel » (édition de la structure à la souris), branche `chantier/cutscene-property-editing`, approuvé d'avance le 2026-11-18 (mode AUTO). Toutes les tâches T0.1 à T4.1 sont ✅ ; clôture le 2026-11-19 (recette de l'auteur acceptée).
- Contraintes écrites dans les règles d'exécution : aucun fichier de `Projects/`, de `MGUI/` ni de `CasaEngine/` (runtime) modifié ; aucun test existant modifié (exception possible : le test du menu à deux entrées) ; aucun push ni fusion ; pas d'allocation ni de LINQ pendant un glisser.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'arbre d'actions reste le modèle enregistré ; la timeline en est une projection ; le format `.cutscene` ne change pas. | ADR-0135, ADR-0140 |
| D2 | La tranche apporte l'édition de la structure à la souris (déplacer, regrouper, couper, copier, coller) ; le placement libre sur la timeline reste pour la tranche F. | ADR-0140 |
| D3 | Le temps s'affiche en secondes et en images. | ADR-0135, ADR-0137 |
| D4 | Mode autonome : plan approuvé d'avance, exécution enchaînée, aucun push ni fusion. | SANS ADR (conduite de chantier) |
| D5 | L'auteur valide à distance sur captures d'écran ; sa recette réelle a lieu à la fin. | SANS ADR (conduite de chantier) |
| P1 | Déplacer est une commande à part (même instance, destination = conteneur + indice parmi les enfants avant déplacement) ; refus : racine, soi-même ou descendant, non-conteneur, hors arbre, sans effet ; l'opération du document reçoit l'action et la sélectionne. | ADR-0140 |
| P2 | Regrouper remplace une action par un nouveau conteneur (`Sequence`, `Parallel`, `Repeat`), racine comprise ; dégrouper remplace un conteneur non racine par ses enfants ; le nombre de tours d'un `Repeat` dégroupé est perdu et revient à l'annulation. | ADR-0140 |
| P3 | Presse-papiers de l'éditeur partagé par tous les documents cutscene ; chaque collage insère une nouvelle copie ; couper = copier puis supprimer ; la racine se copie mais ne se coupe pas ; copier et couper refusés pour un sous-arbre avec type inconnu, erreur de format ou perte de chargement ; ce n'est pas le presse-papiers du système. | ADR-0140 |
| P4 | Une seule action à la fois : pas de sélection multiple. | ADR-0140 |
| P5 | Glisser-déposer dans l'arbre sans modifier MGUI : bandes de lignes, zones (quart haut avant, quart bas après, milieu dans un conteneur, moitiés pour une feuille), zone visible du défilement obligatoire, racine n'accepte que « dans », la sélection ne change pas au début du glisser. | ADR-0140 |
| P6 | Repère : trait horizontal à l'indentation de la destination (avant, après), cadre pour « dans », rien si refusée ; déplacement au relâchement seulement ; Échap, reconstruction ou changement de document annulent. | ADR-0140 |
| P7 | Pas de défilement ni de dépliage automatiques pendant un glisser : déposer « dans » un conteneur replié ajoute à sa fin (limites acceptées). | ADR-0140 |
| P8 | Un seul menu contextuel (classe commune) pour l'arbre et la timeline : `Add` (par catégorie), `Wrap in`, `Ungroup`, `Move up`, `Move down`, `Cut`, `Copy`, `Paste`, `Duplicate`, `Delete` ; une entrée refusée n'est pas affichée ; sans sélection seulement `Add` et `Paste` ; repli à plat si deux niveaux impossibles. | ADR-0140 |
| P9 | `Move up` et `Move down` échangent avec la voisine du même conteneur (indices `i - 1` et `i + 2`), refusés aux deux bouts. | ADR-0140 |
| P10 | Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+D passent par les raccourcis globaux : sur un document cutscene actif ils agissent sur lui seul ; un champ de saisie au focus les reçoit toujours. | ADR-0140 |
| P11 | Suppr supprime l'action sélectionnée seulement quand l'arbre a le focus clavier (pas un raccourci global) ; pas de déplacement au clavier. | ADR-0140 |
| P12 | Dans la timeline, le clic droit sur un élément le sélectionne puis ouvre le menu commun ; aucun déplacement à la souris dans la timeline (tranche F). | ADR-0140 |
| P13 | La sélection suit l'opération : déplacée reste sélectionnée ; regroupement sélectionne le conteneur, affiché déplié (tout conteneur qui apparaît est déplié) ; dégroupement sélectionne le premier enfant libéré ; collage sélectionne la copie. | ADR-0140 |
| P14 | Automatisation `--cutscene-edit-ops "<op>;<op>;…"` : une opération par frame après `--cutscene-select-action` et `--cutscene-add-action` ; opérations `select`, `add`, `move`, `up`, `down`, `wrap`, `ungroup`, `copy`, `cut`, `paste`, `duplicate`, `delete`, `undo`, `redo`, `shortcut`, `menu`, `draghover` ; menu sans fermeture automatique ; une opération refusée n'arrête pas la suite. | ADR-0140 |
| P15 | Les diagnostics écrivent le plan de l'arbre, le résultat de chaque opération, le contenu du presse-papiers et l'état du repère de glisser. | ADR-0140 |
| P16 | Le bouton `Add` et la liste des types du haut de l'arbre restent. | ADR-0140 |
| E1 | API publiques et internes introduites (noms exacts) : `MoveCutsceneActionCommand` (`GetRefusal` statique avec surcharge sur la racine), `WrapCutsceneActionCommand` (`GetRefusal`, `IsContainerType`), `UngroupCutsceneActionCommand` (`GetRefusal`), `CutsceneClipboard` (`HasContent`, `ContentType`, `GetCopyRefusal`, `TryCopy`, `CreatePaste`, `Clear`), `CutsceneDropTargetResolver.Resolve(root, dragged, rows, x, y, visibleArea)` avec `CutsceneDropRow`, `CutsceneDropArea`, `CutsceneDropKind` (`None`, `Before`, `After`, `Into`), `CutsceneDropTarget` ; dans l'éditeur : `MoveAction`, `MoveSelectedActionUp/Down`, `WrapSelectedAction`, `UngroupSelectedAction`, `CopySelectedAction`, `CutSelectedAction`, `PasteAction`, propriété `Clipboard` du document, requêtes `Get…Refusal`, `CutsceneActionMenu.Create(window, document, onResult)`, `CutsceneEditOperation.ParseList` (type public), `EditorAutomationOptions.CutsceneEditOperations`, `TryUndo` et `TryRedo` extraits de `ExecuteUndo` et `ExecuteRedo`. ADR-0140 cite seulement « des types additifs (commandes, presse-papiers, résolveur de destination) », sans les noms. | SANS ADR (architecture/format/API/backend) pour les noms exacts |
| E2 | Écart avec le plan, T2.3 : les limites d'un en-tête ne tiennent pas compte du défilement (mesuré) ; `ConvertCoordinateSpace` écran vers mise en page n'est pas utilisé ; le panneau calcule lignes, zone visible (`ScrollViewer.ContentViewport`) et pointeur à l'écran ; code du glisser dans le fichier partiel `CutsceneOutlinerPanel.Drag.cs` (classe `partial`), menu et `draghover` d'automatisation dans `CutsceneOutlinerPanel.Automation.cs` ; le glisser est terminé avant `MoveAction` ; `DragStart` marqué traité (`SetHandledBy`). | SANS ADR (architecture/format/API/backend) |
| E3 | Écart de lecture, T2.5 : la timeline d'Animation2D a bien un fournisseur de menu (`Animation2dTimelineControl`, `ContextMenuProvider = this`) ; le test vérifie qu'elle garde le sien. `CutsceneTimelinePanel` implémente `ITimelineContextMenuProvider` (interface explicite), rend `null` pour le vide et l'en-tête de piste. | SANS ADR (conduite de chantier) |
| E4 | Précisions de lecture de P5, T1.4 : la bande de la dernière ligne s'arrête à son bas (l'ordonnée égale au bas donne la fin de la racine) ; profondeur du repère « après » un conteneur déplié avec enfants = celle de ses enfants ; fin de la racine = profondeur de la racine plus un ; racine glissée ou ligne absente = destination refusée ; `CutsceneDropArea` : bords gauche et haut inclus, droit et bas exclus. | SANS ADR (architecture/format/API/backend) |
| E5 | Copier ne modifie pas le document : il n'est refusé ni sans contexte d'historique ni pendant une session de jeu ; couper l'est ; couper vérifie les trois refus avant de copier ; entrée d'historique `Cut {type}` ; `HasUnknownOrFormatError` passe de privé à interne ; la boucle sur les pertes de chargement de `GetDuplicateRefusal` est répétée dans `GetCopyRefusal` (la racine doit être acceptée). | SANS ADR (architecture/format/API/backend) |
| E6 | Les sous-menus à deux niveaux fonctionnent par `new MGContextMenu(menuParent)` : le repli à plat de P8 n'a pas été nécessaire ; la première construction d'un document garde sa règle de dépliage ; un conteneur vide qui apparaît est aussi ajouté à `_expandedActions`. | ADR-0140 (P8, P13) |
| E7 | T4.1 (finition après vérification indépendante) : `EnsureItemVisible` corrigé (position de la ligne = limite moins le défilement visé) ; trait « avant / après » passé à 3 px (`LineThickness`) avec un carré plein de 7 px (`LineEndSize`), cadre « dans » à 2 px (`MarkerThickness`). | SANS ADR (conduite de chantier) |
| E8 | Clôture du 2026-11-19 : recette réelle de l'auteur acceptée (« recette OK », tranches A à G ensemble) ; arbitrages P1 à P16 acceptés en bloc (O4). | SANS ADR (conduite de chantier) |
| E9 | Les opérations `shortcut:…` passent par les méthodes des raccourcis globaux et non par la lecture du clavier brut ; le menu ouvert par `menu` a le seuil de fermeture automatique désactivé (`AutoCloseThreshold = null`). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- O1 : le glisser réel à la souris ne peut pas être essayé dans l'éditeur lancé (tests avec harnais, `draghover`, recette) (T2.3, T2.7).
- O2 : coller dans une autre cutscene une action qui nomme une entité absente de son monde d'aperçu : collée telle quelle, le validateur le signale ; à confirmer à la recette (T1.3, T2.1).
- O3 : `CutsceneLoadLoss.Path` n'est pas remis à jour quand l'action change de place (déjà vrai après insertion ou suppression) ; limite connue (T1.1, T1.2, T3.1).
- O4 : levé le 2026-11-19 (arbitrages P1 à P16 acceptés en bloc).
- O5 : reporté : un refus rendu par une entrée du menu ouvert depuis la timeline n'est affiché nulle part (cas presque inatteignable) (T2.5).
- O6 : reporté, non reproduit : un clic droit appuyé sur une ligne et relâché hors de l'arbre pourrait faire ouvrir, au clic droit suivant dans le vide, le menu de l'action précédente (T2.2).
- O7 : reporté, cosmétique : messages de refus « A ExitOnInput action… » ; carré au bout du trait de dépôt qui déborde d'environ 2 px sur le texte voisin ; chemin long coupé au milieu d'un indice dans l'Inspector (T1.1, T1.2, T4.1).
- O8 : jamais essayés dans l'éditeur lancé : glisser réel, clic droit réel, touches réelles (Ctrl+C, X, V, D, Suppr, Échap) ; le repère « dans » n'a été vu qu'avec un arbre non défilé (T2.3, T2.4, T2.7). La note de clôture T3.2 précise que les autres points ouverts restent écrits tels quels.
- Observation de T2.7 (défilement de l'arbre vers la sélection, `EnsureItemVisible`) : corrigée par T4.1, aucun reste.
- Hors périmètre : sélection multiple ; déplacer ou étirer un élément dans la timeline (placement libre, tranche F) ; défilement et dépliage automatiques pendant un glisser, déplacement au clavier ; glisser un type depuis une palette, glisser d'un document à un autre ; presse-papiers du système ; tout changement du format `.cutscene`, du runtime `CasaEngine/` ou de MGUI.
- Section du rapport de tri : plan terminé et archivé le 2026-11-19, fusionné dans `main` et poussé ; aucun reste nommé en plus.

## `cutscene-editor-timeline-tasks.md`

- Tableau de décisions `D<n>` : oui (5 lignes). Les arbitrages de l'agent `P1` à `P14` forment un second tableau, relevé sous « en route » (ADR-0137 les porte tous).
- Plan : tranche C du programme « éditeur de cutscenes visuel » (timeline en lecture seule), branche `chantier/cutscene-property-editing`, approuvé d'avance (mode autonome) après la validation des captures de la tranche B le 2026-11-18. Toutes les tâches T0.1 à T3.2 sont ✅ ; clôture le 2026-11-19.
- Contraintes écrites dans les règles d'exécution : aucun fichier de `Projects/` ni de `MGUI/` modifié ; le runtime `CasaEngine/` n'est touché que par T1.1 (ajouts seulement) ; aucun test existant modifié ; `Animation2dTimelineControl` ne change en rien (options du contrôle générique désactivées par défaut) ; le modèle de la timeline ne se reconstruit que sur un changement, par frame seule la tête de lecture est poussée ; pas d'allocation dans `Update`, `Draw`, layout.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'arbre d'actions reste le modèle enregistré ; la timeline en est une projection ; le format `.cutscene` ne change pas. | ADR-0137 |
| D2 | La timeline est en lecture seule dans cette tranche ; réordonner et placer librement viendront dans les tranches E et F, déplacer la tête de lecture dans la tranche D. | ADR-0137 |
| D3 | Le temps s'affiche en secondes et en images. | ADR-0137 |
| D4 | Mode autonome : plan approuvé d'avance, exécution enchaînée, aucun push ni fusion. | SANS ADR (conduite de chantier) |
| D5 | L'auteur valide à distance sur captures d'écran ; sa recette réelle a lieu à la fin. | SANS ADR (conduite de chantier) |
| P1 | La timeline est un panneau d'outil contextuel « Cutscene Timeline » (ancrable, présent seulement avec un document cutscene actif) ; à l'ouverture d'une cutscene son onglet passe au premier plan dans le groupe du bas. | ADR-0137 |
| P2 | Runtime, ajouts seulement : `CutsceneDirector.PlayElapsedSeconds` et `PlayElapsedFrames` remis à zéro à chaque `Play`, notifications `ActionStarted` et `ActionEnded` sans allocation (action, temps, image). | ADR-0137 |
| P3 | L'horloge avance après la mise à jour des coroutines, et seulement si la lecture en cours après la mise à jour est celle d'avant : le premier pas d'une lecture voit le temps 0. | ADR-0137 |
| P4 | `ActionEnded` levé quand le code d'une action se termine sans échec (fin normale, ne rend jamais la main, refus de l'hôte, `Parallel` vide) ; pas pour une action en échec ni pour une lecture arrêtée, échouée ou remplacée ; rien depuis un `finally` ; pour `MoveSprite` et `TintSprite` la fin suit immédiatement le début. | ADR-0137 |
| P5 | Rangées dans l'ordre Loops, Flow, une par entité (ordre de première apparition, « (no entity) » si nom vide), Screen, Audio, World and input, Other (type inconnu, en marqueur), créées seulement si elles servent ; `Sequence` et `Parallel` sans élément ; chevauchements répartis sur des sous-rangées, un marqueur reste sur la rangée de sa barre. | ADR-0137 |
| P6 | Durée qui fait avancer le temps de la séquence : `Wait`, `WaitFrames`, `FadeScreen`, `FadeScreenFrames`, `FadeMusic` par leur valeur ; `MoveTo`, `NavigateTo`, `PlayVideo`, `PlayVideoSprite` par la durée mesurée, sinon 1 s estimée ; les autres zéro. | ADR-0137 |
| P7 | Longueur de barre d'une action non bloquante : `TintSprite` par sa durée ; `MoveSprite` par la durée mesurée de son effet sinon 1 s estimée ; `PlayMusic` et `StopMusic` par leur fondu ; `ExitOnInput` barre ouverte ; les autres instantanées en marqueurs. | ADR-0137 |
| P8 | `Parallel` : enfants au même instant, durée = branche la plus longue ; le décalage d'une mise à jour du runtime n'est pas dessiné. | ADR-0137 |
| P9 | `Repeat` : un seul tour dessiné sous une plage « Repeat ×N » ou « Repeat forever » (Loops) ; pour N > 1 une seconde plage « ×(N−1) more » ; pour une boucle sans fin la tête de lecture reboucle sur le tour dessiné. | ADR-0137 |
| P10 | Images converties en secondes à 60 images par seconde, élément marqué estimé. | ADR-0137 |
| P11 | Durées mesurées = première occurrence de chaque action pendant la dernière lecture ; tout changement du document les efface (une lecture en cours redémarre) ; durée d'effet d'un `MoveSprite` fausse si interrompu (limite documentée). | ADR-0137 |
| P12 | Un clic dans la règle ne déplace rien (la tête revient au temps de la lecture) ; un clic dans le vide ne change pas la sélection du document. | ADR-0137 |
| P13 | Le contrôle `TimelineControl` générique reçoit deux options désactivées par défaut : défilement vertical des pistes à règle fixe et test de clic « le plus précis gagne ». | ADR-0137 |
| P14 | Le panneau est rattaché au document cutscene actif, détaché à sa fermeture, et lit le temps de lecture de son document. | ADR-0137 |
| E1 | API du runtime ajoutées au directeur : `PlayElapsedSeconds` (double), `PlayElapsedFrames` (long), événements `ActionStarted` et `ActionEnded` (noms et rôle cités par l'ADR ; la structure `CutsceneActionNotification` n'y est pas nommée). | ADR-0137 |
| E2 | Autres API introduites (noms exacts) : `CutsceneTimelineProjection.Build(root, timings)` (dictionnaire `IReadOnlyDictionary<CutsceneActionData, double>` facultatif), `MapPlayTime`, `UsesMeasuredDuration`, `CutsceneTimelineLayout` (`LoopStartSeconds`, `LoopEndSeconds`), `CutsceneActionTree.MapByShape`, `CutscenePlayTimings` (`Begin`, `OnStarted`, `OnEnded`, `SetEffectDuration`, `Clear`, `Version`), `CutscenePreviewSession` (`ElapsedSeconds`, `ElapsedFrames`, `Timings`, `TimingsVersion`, `ClearTimings()`), `TimelineControl(window, verticalScroll, preciseHitTest)` avec `trackRowHeight` (34 par défaut), `EnsureTrackVisible`, `ScrollY`, `TrackAreaViewportHeight`, `TrackAreaContentHeight`, `IsVerticalScrollBarVisible`, `FitTimeToWidth`, `CutsceneTimelinePanel`, `CutsceneTimelineItemRenderer`, `EditorPanelIds.CutsceneTimeline`, alias `cutscenetimeline` de `--activate-panel`, paramètre facultatif `scrollWheelValue` du banc `ContentBrowserViewTestHarness.AdvanceFrame`. | SANS ADR (architecture/format/API/backend) |
| E3 | T1.1 : horloge avancée par `frameTime.DeltaTime` (même delta que les coroutines) ; notifications gardées par `IsPlayAborted` et l'état `Playing` ; exception d'un abonné journalisée sans interrompre la lecture, comme pour `Ended`. | SANS ADR (architecture/format/API/backend) |
| E4 | T1.2, choix de détail : un marqueur reste sur la sous-rangée 0 ; une plage `Repeat` sans compte est dessinée « Repeat ×? » comme un tour ; seule une boucle sans fin atteinte par une chaîne de `Sequence` depuis la racine fixe les bornes du tour ; les actions placées après elle sont dessinées à la fin du tour ; `loop.cutscene` donne 8 s → 2,4 s. | SANS ADR (architecture/format/API/backend) |
| E5 | T1.3 : `MapByShape` rend `null` quand les formes diffèrent (pas de variante `Try`) ; `OnEnded` ignore `MoveSprite` et `TintSprite`, leur durée vient de `SetEffectDuration` ; zéro octet alloué dans `OnStarted` et `OnEnded`. | SANS ADR (architecture/format/API/backend) |
| E6 | T2.1 : le test de clic précis prend le marqueur dont le centre est à moins de 14 px, même au-dessus d'une barre ; à égalité de durée une barre `Duration` passe avant une plage `Range`, puis l'élément le plus tard dans la liste ; avec le défilement, le test d'entrée de la zone des pistes lit `LayoutBounds` au lieu de `ActualLayoutBounds` ; la règle reçoit une marge droite égale à la largeur de la barre. | SANS ADR (architecture/format/API/backend) |
| E7 | T2.2 : abonnement aux notifications dans `TryLoadWorld` (chaque `Play` et `SetWorld`), désabonnement dans `DetachDirector` ; durée d'effet d'un `MoveSprite` relevée dans `Tick` quand `IsMoving` passe à faux ; le document appelle `ClearTimings()` dans `RaiseDocumentChanged` avant de relancer une lecture ; aucun test ajouté (la session exige un `HostedEditorGameAdapter`, absent du banc). | SANS ADR (architecture/format/API/backend) |
| E8 | T2.3 : une sous-rangée devient une piste du contrôle (libellé sur la première seulement) ; la tête de lecture vaut `MapPlayTime(temps)` pendant une lecture et 0 sinon ; règles de libellé du rendu (complet, type seul, type tronqué ; pas de libellé pour un marqueur sur une barre). | SANS ADR (architecture/format/API/backend) |
| E9 | Corrections du 2026-11-18 après les captures : zoom ajusté à la projection plus 4 % de marge (`FitTimeToWidth`, ré-ajusté tant que l'utilisateur n'a pas zoomé) ; piste de la sélection amenée en vue par `Update` deux images après la sélection ; temps de lecture déplacé dans la barre de transport du document (au plus dix fois par seconde) ; hauteur de piste de 23 px pour la timeline des cutscenes ; `CutscenePlayTimings.Version` ne change que pour les durées utilisées par la projection ; aucune piste en surbrillance sans sélection. | SANS ADR (architecture/format/API/backend) |
| E10 | T2.5, O1 : agrandir le groupe d'onglets du bas relève de la disposition par défaut du dock, hors périmètre (l'utilisateur peut redimensionner ou maximiser l'onglet). | SANS ADR (conduite de chantier) |
| E11 | Clôture du 2026-11-19 : recette réelle de l'auteur acceptée (« recette OK », tranches A à G ensemble) ; arbitrages P1 à P14 acceptés en bloc (O4). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- O1 : le groupe d'onglets du bas fait environ 250 px de haut à 900 px : la timeline de `loop.cutscene` y tient-elle sans défilement ? Les captures initiales montraient 4 rangées visibles sur 9 ; les corrections du 2026-11-18 (zoom ajusté, hauteur de piste de 23 px) donnent 7 rangées visibles sans barre verticale ; le point reste écrit tel quel (T2.5).
- O2 : en aperçu, `FadeMusic` n'attend pas faute de service de son : sa barre montre la durée déclarée, la lecture va plus vite (T1.2).
- O3 : boucle sans fin dont le tour contient une action de durée inconnue non encore mesurée : le rebouclage de la tête de lecture n'est exact qu'après un premier tour (T1.2, T2.3).
- O4 : levé le 2026-11-19 (arbitrages P1 à P14 acceptés en bloc).
- Limites relevées sous T2.5 : sur la capture `83-reactivate`, l'onglet du bas affiché est le Content Browser, la timeline n'y est pas visible (la mise en vue attend que l'onglet ait une hauteur, couvert par les tests headless mais pas par la capture) ; pour `exit.cutscene`, zoom au maximum du contrôle (288 px/s), la barre d'1 s n'occupe qu'un cinquième de la largeur (rien de plus à faire).
- T2.2 : aucun test unitaire de la session d'aperçu (exige un `HostedEditorGameAdapter`) ; comportement vérifié par les captures de T2.5.
- Limite documentée (P11) : la durée d'effet d'un `MoveSprite` est fausse si un autre déplacement, `ShowSprite` ou `HideSprite` l'interrompt.
- Hors périmètre : déplacer la tête de lecture, pause, pas à pas (tranche D) ; déplacer, étirer, ajouter ou supprimer sur la timeline, placement libre (tranches E et F) ; courbes et images clés par propriété ; surbrillance de l'action en cours d'exécution dans l'arbre ; zoom vertical, repli et renommage des rangées ; tout changement du format `.cutscene` ou de MGUI.
- Section du rapport de tri : plan terminé et archivé le 2026-11-19, fusionné dans `main` et poussé ; aucun reste nommé en plus.

## `cutscene-editor-transport-tasks.md`

- Tableau de décisions `D<n>` : oui (5 lignes). Les arbitrages de l'agent `P1` à `P19` forment un second tableau (P16 à P19 ajoutés en phase 4), relevé sous « en route » : ADR-0138 porte P1 à P15, ADR-0139 porte P16 à P18.
- Plan : tranche D du programme « éditeur de cutscenes visuel » (pause, pas à pas, déplacement de la tête de lecture), branche `chantier/cutscene-property-editing`, approuvé d'avance (« Approuvé continue en mode AUTo », 2026-11-18). Toutes les tâches T0.1 à T4.7 sont ✅ ; clôture le 2026-11-19.
- Contraintes écrites dans les règles d'exécution : aucun fichier de `Projects/`, de `MGUI/` ni de `CasaEngine/` (runtime) modifié (pas d'API de pause dans `CutsceneDirector`) ; aucun test existant modifié (exception : tests décrivant le comportement remplacé par P7, P8, P10 ; en phase 4, ceux écrits par T1.1 à T2.5 peuvent être réécrits) ; pas d'allocation, de LINQ, de closure ni de formatage de chaîne dans `Update` (la boucle d'avance rapide n'alloue rien par pas) ; texte de la barre de transport réécrit seulement quand ce qu'il montre change.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'arbre d'actions reste le modèle enregistré ; la timeline en est une projection ; le format `.cutscene` ne change pas. | ADR-0135, ADR-0137 |
| D2 | La tranche apporte la pause et le déplacement de la tête de lecture, par relecture depuis le début ; réordonner et placer librement restent pour les tranches E et F. | ADR-0138 |
| D3 | Le temps s'affiche en secondes et en images. | ADR-0137 |
| D4 | Mode autonome : plan approuvé d'avance, exécution enchaînée, aucun push ni fusion. | SANS ADR (conduite de chantier) |
| D5 | L'auteur valide à distance sur captures d'écran ; sa recette réelle a lieu à la fin. | SANS ADR (conduite de chantier) |
| P1 | La pause est un arrêt de l'avance du monde d'aperçu côté éditeur ; le runtime n'est pas touché, aucune API de pause ajoutée au directeur. | ADR-0138 |
| P2 | Aller à un instant = rejouer : monde reconstruit, copie lancée, avance par pas fixes de 1/60 s jusqu'à l'instant visé, puis pause ; reprise depuis l'état courant si l'instant est devant, que la lecture court et que le document n'a pas changé. | ADR-0138 |
| P3 | Avance rapide répartie sur les frames de l'éditeur : au plus 8 ms par frame, au moins un pas ; état « Seeking » pendant ce temps. | ADR-0138 |
| P4 | L'instant visé est un temps de lecture égal au temps de la timeline (premier tour pour une boucle sans fin), borné entre 0 et la durée de la projection ; si la lecture se termine avant, l'avance s'arrête là. | ADR-0138 |
| P5 | La logique du transport (modes Lecture, Pause, Recherche ; budget ; pas fixes) vit dans `CasaEngine.EditorServices`, testable sans l'éditeur ; la session exécute les pas demandés. | ADR-0138 |
| P6 | Barre de transport : `Play` / `Pause` (libellé suit l'état), `Stop`, `Restart`, image précédente, image suivante ; `Play` pendant une pause reprend ; image suivante = pause puis un pas ; image précédente = instant courant moins 1/60 s. | ADR-0138 |
| P7 | `Stop` reconstruit le monde depuis son asset et remet la tête de lecture à 0 (remplace le comportement de la tranche A et le point d'ADR-0135 sur l'état laissé par une lecture). | ADR-0138 |
| P8 | Quand une lecture se termine d'elle-même, le monde garde son état final et la tête reste au temps de fin ; la barre affiche « Ended » ; « Stopped » seulement avant toute lecture et après `Stop`. | ADR-0138 |
| P9 | Un changement du document pendant une pause ou une recherche rejoue jusqu'au même instant et reste en pause ; pendant une lecture il la relance depuis le début. | ADR-0138 |
| P10 | Un clic dans la règle ou le vide de la zone des pistes déplace la tête de lecture ; le glisser dans la règle est une option du contrôle générique désactivée par défaut (remplace le point « Scrubbing » d'ADR-0137). | ADR-0138 |
| P11 | Aller à un instant, reculer d'une image et `Stop` gardent la caméra de l'aperçu malgré la reconstruction du monde ; `Play` depuis le début et `Restart` gardent le recadrage actuel. | ADR-0138 |
| P12 | Les durées mesurées sont gardées d'une relecture à l'autre tant que le document ne change pas ; seuls `Play` depuis le début et `Restart` repartent d'un relevé vide. | ADR-0138 |
| P13 | Automatisation `--cutscene-preview-seek <secondes[,secondes…]>`, `--cutscene-preview-step <n>`, `--cutscene-preview-stop` (ordre : seek, step, stop ; délai de capture depuis la fin de la dernière étape). | ADR-0138 |
| P14 | Aucun raccourci clavier (espace, flèches) dans cette tranche. | ADR-0138 (limites acceptées) |
| P15 | Pas fixes (1/60 s) pour une recherche, pas des frames de l'éditeur pour une lecture : une action comptée en images peut tomber à un instant légèrement différent ; accepté et documenté. | ADR-0138 (limites acceptées) |
| P16 | (Phase 4) Tant qu'une lecture court, la ligne d'état de l'aperçu écrit le mot de la barre de transport (« Playing », « Paused », « Seeking ») ; sinon l'état de fin. | ADR-0139 |
| P17 | (Phase 4) Aller au temps 0 montre le premier instant par une mise à jour de durée nulle non comptée ; cet état de départ marqué ne sert qu'à l'affichage ; toute action qui en repart relance la lecture sans mise à jour de durée nulle ; limite : actions du temps 0 dans un `Parallel` non montrées. | ADR-0139 |
| P18 | (Phase 4) Pause et recherche n'existent que pendant une lecture : dès qu'aucune lecture ne court, le transport revient en `Running` et le monde d'aperçu avance avec les frames de l'éditeur. | ADR-0139 |
| P19 | (Phase 4) Automatisation : `--cutscene-edit-after-transport` (éditions appliquées après les étapes du transport), `--cutscene-preview-step` accepte un entier négatif (images en arrière), `--cutscene-preview-resume` (reprend la lecture si l'état est « Paused », ignoré si `--cutscene-preview-stop` est donné) ; diagnostics du nombre de relances. Non cités par ADR-0139 (P16 à P18). | SANS ADR (architecture/format/API/backend) |
| E1 | API introduites (noms exacts) : `CutscenePreviewTransport` (`Start`, `Pause`, `Resume`, `Seek(cible, temps courant)`, `StepFrames`, `Advance`, fonction pure `GetStatus`), `ICutscenePreviewStepper`, `CutscenePreviewTransportMode` (`Running`, `Paused`, `Seeking`), `CutscenePreviewStatus`, `CutscenePlayTimings.Continue(copyToOriginal)`, `PreviewWorldDriver.Tick(float)`, session : `Pause`, `Resume`, `StepFrames`, `Seek(asset, secondes)`, `Rewind`, `TransportMode`, `SeekTargetSeconds`, `Status`, `PendingFrameSteps`, `LaunchCount` ; document : `SeekPreview(double)`, `TogglePreviewPlayback()`, `StepPreviewFrames(int)`, `StepPreviewBack()`, `StopPreview()`, `HasPreview`, `PreviewStatus`, `PreviewPendingFrameSteps` ; `WorldViewportPanel.SetWorldOverrideKeepingCamera` (interne) ; `TimelineControl(window, verticalScroll, preciseHitTest, trackRowHeight, rulerDragScrub)`, `RulerDragScrubEnabled`, `GetTimeAtX`, accesseur interne `TimelineControl.Ruler` ; panneau : `LastSeekRequestSeconds`, `LastSeekRequestAccepted` ; `EditorAutomationOptions.CutscenePreviewSeekSeconds`, `CutscenePreviewStepFrames`, `CutscenePreviewStop`. | SANS ADR (architecture/format/API/backend) |
| E2 | Constantes du transport : pas fixe `(float)(1/FramesPerSecond)`, tolérance d'arrivée d'un demi-pas, budget par défaut 8 ms avec horloge injectable (`Stopwatch.GetTimestamp`) ; `Advance` en pause abandonne les pas d'image demandés quand aucune lecture ne court ; `Resume` seulement depuis `Paused`. | SANS ADR (architecture/format/API/backend) |
| E3 | Détails de session : `Rewind` fixe l'état à `Stopped` même sans `Ended` (lecture déjà terminée) et remet à zéro l'hôte d'effets, `EndedByWorldChange` et `FailureReason` ; `SetWorld` invalide les mesures gardées ; la session garde l'asset de la dernière relance et la marque de l'état de départ ; `ElapsedFrames` retire ce que la mise à jour de durée nulle a ajouté (0 si la lecture s'est terminée pendant elle) ; `Resume` et `StepFrames` renvoient un booléen « monde reconstruit ». | SANS ADR (architecture/format/API/backend) |
| E4 | Analyse des options : une valeur illisible ou négative dans la liste de `--cutscene-preview-seek` annule toute l'option ; un pas non positif ou non entier (hors négatif accepté en phase 4) est ignoré (aucune notion d'erreur d'option n'existe ailleurs) ; `HasAutomation` compare le nombre de pas à `!= 0`. | SANS ADR (architecture/format/API/backend) |
| E5 | Écart de mise en page, T2.2 : le texte du temps tronqué à droite de la rangée est placé sous la rangée des boutons. | SANS ADR (conduite de chantier) |
| E6 | Phase 4 : ouverte sur demande de l'auteur le 2026-11-18 (« Carriges ») pour corriger O5, O6, O7 et ajouter l'option qui prouve O8 ; les trois tests de T1.1 décrivant l'ancien comportement et le test de T2.5 refusant « -3 » sont réécrits (renommés `Parse_CutscenePreviewStep_NotANonZeroInteger_IsIgnored` pour le dernier). | SANS ADR (conduite de chantier) |
| E7 | Clôture du 2026-11-19 : recette réelle de l'auteur acceptée (« recette OK », tranches A à G ensemble) ; arbitrages P1 à P19 acceptés en bloc (O4). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- O1 : la barre de transport à six éléments tient-elle dans la largeur du document ? Les captures (1600x900) la montrent entière ; le bouton `Pause` élargit de quelques pixels la rangée (T2.2, T2.6).
- O2 : coût d'un retour en arrière : chaque retour reconstruit le monde depuis son asset ; immédiat sur le sample, mais sur un grand monde un glisser vers l'arrière reconstruira le monde à chaque déplacement de souris ; à mesurer à la recette (T2.1, T2.4).
- O3 : P11 (caméra gardée) ne peut pas être prouvé par une capture (l'automatisation ne déplace pas la caméra) ; validé par relecture du code et recette de l'auteur (T2.2).
- O4 : levé le 2026-11-19 (arbitrages P1 à P19 acceptés en bloc).
- O5 : corrigé par P18 (T4.2, vérifié par `e8` de T4.6).
- O6 : corrigé par P16 (T4.4, vérifié par `e1`, `e3`, `e6`).
- O7 : corrigé par P17 (T4.3, vérifié par `e1`) ; reste : les actions du temps 0 placées dans un `Parallel` ne sont pas montrées (limite acceptée, documentée).
- O8 : couvert par T4.5 et T4.6 ; reste hors automatisation : les clics de l'auteur, validés par sa recette (O2 à O4).
- O9 : reporté : pendant une lecture le nombre d'images affiché n'est réécrit qu'à chaque dixième de seconde ; un glisser relâché hors de la règle peut faire ignorer un relâchement suivant dans la règle, dans un cas rare (T2.2, T2.4).
- O10 : reporté (vérification indépendante de la phase 4 : CONFIRMED) : une recherche vers 0 demandée avant la première mise à jour qui suit un `Play` (lecture en cours, temps 0, état de départ non marqué) ne montre pas le premier instant ; atteint seulement par l'automatisation (`--cutscene-preview-play --cutscene-preview-seek 0`) (T4.3).
- O11 : limite à documenter avec celle du `Parallel` : une action dont l'effet démarre dans son instruction d'attente (`FadeScreen`) ne l'a pas encore démarré au premier instant, ni après une image ; une lecture réelle se comporte de même (T4.3, T4.7).
- Constats de validation : la remise à zéro d'`EndedByWorldChange` par `Rewind` ne se voit sur aucun sample (validée par relecture du code) ; aucun test ne construit `CutscenePreviewSession` (validation par captures et diagnostics) ; le viewport d'aperçu ne dessine pas le voile blanc du `FadeScreen` (comportement de la tranche A) ; le cas `Stopped` avec `EndedByWorldChange` n'est prouvable que par test.
- Hors périmètre : déplacer, étirer, ajouter ou supprimer sur la timeline, placement libre (tranches E et F) ; raccourcis clavier du transport, vitesse de lecture, lecture en boucle d'une plage ; aperçu du son, fondus dessinés, entrées simulées (tranche G) ; retour en arrière sans relecture (instantanés de l'état du monde) ; tout changement du format `.cutscene`, du runtime `CasaEngine/` ou de MGUI.
- Section du rapport de tri : plan terminé et archivé le 2026-11-19, fusionné dans `main` et poussé ; aucun reste nommé en plus.

## `cutscene-property-editing-tasks.md`

- Tableau de décisions `D<n>` : oui (7 lignes). Les arbitrages de l'agent `P1` à `P11` (« Points à valider par l'auteur ») forment un second tableau, relevé sous « en route » (ADR-0134 les porte tous).
- Plan : première tranche de l'éditeur de cutscenes (édition des propriétés des actions existantes, annuler et rétablir, état modifié, sauvegarde), écrit le 2026-11-17 à partir de `main` `c365b514`, branche `chantier/cutscene-property-editing` ; exécution autonome (D5). Toutes les tâches T0.1 à T3.2 sont ✅ ; clôture le 2026-11-19. Il n'y a pas de document d'analyse dans `docs/audits/` : les faits viennent de la lecture du code du 2026-11-17.
- Contraintes écrites dans les règles d'exécution et l'objectif : aucun fichier de `CasaEngine/` (runtime) modifié (sinon ⚠️ Blocked) ; aucun fichier `.cutscene` du dépôt réécrit par une tâche ou un test (travail en mémoire ou dossier temporaire) ; le format `.cutscene` ne change pas ; `CutsceneReadOnlyDocument` et son builder ne changent pas (P6) ; le runtime ne dépend pas de l'éditeur ; sérialisation additive ; aucun contrôle MGUI nouveau pour le champ texte (réutiliser celui d'Animation2D, sinon ⚠️ Blocked).

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | L'arbre `RootAction` reste la seule source de vérité : pas de modèle plat, pas de nouveau format. | ADR-0134 |
| D2 | Sauvegarder réécrit le fichier sous forme canonique : valeurs par défaut explicites, ordre des clés du sérialiseur, nom du catalogue, clés inconnues perdues. | ADR-0134 |
| D3 | La sauvegarde est refusée, avec un message, si l'arbre contient une action de type inconnu ou une erreur de format restante ; elle ne détruit jamais de données en silence. | ADR-0134 |
| D4 | Découpage en tranches : ce plan est la tranche 1 (propriétés, annuler/rétablir, état modifié, sauvegarde). | SANS ADR (conduite de chantier) |
| D5 | Exécution complète du plan en mode autonome demandée le 2026-11-17 ; pas de push, pas de fusion dans `main`. | SANS ADR (conduite de chantier) |
| D6 | L'aperçu se fera plus tard dans un monde isolé et les effets globaux y seront neutralisés ; hors de ce plan. | ADR-0135 |
| D7 | Une timeline viendra plus tard, en projection en lecture seule, après son propre ADR ; hors de ce plan. | ADR-0135, ADR-0137 |
| P1 | Chaque modification est une commande d'historique qui garde l'ancienne et la nouvelle valeur typées (pas une copie complète de l'asset) ; l'annulation remet la valeur typée sans analyser de texte. | ADR-0134 |
| P2 | Modifier un champ efface son entrée `FormatErrors` et sa perte de chargement ; annuler les remet. | ADR-0134 |
| P3 | Nouvelles valeurs d'énumération additives : `EditorAssetSaveSource.CutsceneEditorPanel = 9` et `EditorHistoryContextKind.Cutscene` en fin de liste. | ADR-0134 |
| P4 | Un cas `CutsceneAsset` dans `EditorAssetJsonSerializer.TrySerialize`, qui délègue à `CutsceneAssetJsonSerializer.Save` ; le contrôle de D3 se fait avant, dans un service dédié. | ADR-0134 |
| P5 | Champs édités en texte, validés à la saisie, en culture invariante (nombre, entier, booléen, GUID, couleur `r, g, b, a`, vecteur `x, y, z`, énumération, liste séparée par des virgules) ; sélecteurs d'entité et d'asset dans une tranche suivante. | ADR-0134 (remplacé depuis par les détails typés, ADR-0136) |
| P6 | `CutsceneReadOnlyDocument` et son builder ne changent pas, `CanEdit` compris ; le panneau cesse d'afficher la ligne « Editable » et tire ses champs éditables du service de T1.1 (qui couvre les cinq types ignorés du builder). | ADR-0134 |
| P7 | Règle de fidélité au chargement : comparer à l'ouverture le JSON du fichier à celui d'une sauvegarde immédiate (même clé, même genre, même valeur, mêmes nombres d'entrées de `actions`) ; chaque écart est une perte de chargement qui bloque la sauvegarde tant que le champ n'est pas modifié ; clés inconnues et valeurs par défaut ajoutées acceptées. | ADR-0134 |
| P8 | Pas de garde « modifications non enregistrées » à la fermeture d'un onglet cutscene dans cette tranche (limite écrite dans l'ADR et la documentation). | ADR-0134 (remplacé depuis par ADR-0143) |
| P9 | Une chaîne vide est acceptée par le champ de saisie pour toute propriété de type chaîne ; la garde de sauvegarde la bloque par relecture (P10) ; une propriété chaîne nullable ne repasse à `null` que par l'annulation. | ADR-0134 |
| P10 | Avant d'écrire, la garde sérialise l'asset, recharge ce JSON dans un asset neuf et refuse si le rechargement porte une erreur de format, une action inconnue ou une perte de chargement. | ADR-0134 |
| P11 | Un nombre saisi doit être fini (`NaN`, `Infinity`, `1e40` refusés) ; une valeur d'énumération doit être un nom défini, pas un nombre ; une liste ne contient pas d'entrée vide. | ADR-0134 |
| E1 | API introduites (noms exacts) : `CutsceneActionPropertyEditor`, `CutsceneActionProperty` (`ValidateValue`), `FindProperty`, `GetFormatErrors`, `CutsceneEditSession` (fabrique `Load(JObject)`, liste des pertes), `SetCutsceneActionPropertyCommand`, `CutsceneLoadLoss` (record), `CutsceneLoadFidelity.FindLosses(JObject source, CutsceneAsset asset)`, `CutsceneSaveGuard.TryGetBlockingReason(session, out raison)` ; dans le panneau `SetHistoryContextId`, `IsDirty`, `DirtyStateChanged`, `TrySaveLoadedAsset(out string)`, et `TryLoadAsset` rend une `CutsceneEditSession` ; cas `Cutscene` de `EditorHistoryContext.FromDocument`. ADR-0134 ne cite que les valeurs d'énumération, le cas de `TrySerialize` et `FromDocument`. | SANS ADR (architecture/format/API/backend) pour les autres noms |
| E2 | T1.1 : un texte de couleur à trois composantes est accepté en entrée (opaque), comme le chargeur ; le texte rendu a toujours quatre composantes ; une liste est copiée à la lecture et à l'écriture (`inputs` d'`ExitOnInput` est une liste vivante en lecture seule) ; les seules exemptions de propriété éditable sont `Sequence`, `Parallel`, `UnknownCutsceneActionData`. | SANS ADR (architecture/format/API/backend) |
| E3 | T1.2 : les mutateurs de pertes de la session sont `internal` ; une perte de chargement remise par une annulation revient en fin de liste (O4). | SANS ADR (architecture/format/API/backend) |
| E4 | T1.3 : les 14 fichiers `.cutscene` du dépôt n'ont aucune perte de chargement, aucune règle de forme canonique supplémentaire n'a été nécessaire ; une couleur à trois composantes dans un fichier n'est pas une perte ; O2 confirmé : `loop.cutscene` dit « Sprite Loop », le catalogue « SpriteLoop » (le fichier changera à la première sauvegarde, D2). | ADR-0134 (nom du catalogue, règle de comparaison) |
| E5 | T2.1, écarts et choix : Entrée reconnue même si l'événement est déjà marqué traité par `MGTextBox` ; Entrée sur un champ portant une erreur de format ou une perte valide sa valeur même si le texte est inchangé ; `IsDirty` vient du service d'état modifié du contexte (pas d'indicateur propre) ; sans contexte d'historique ou pendant une session de jeu une modification est refusée avec un message ; `RefreshRuntimeSnapshot` ne reconstruit les champs que si la partie runtime montre autre chose qu'une cutscene au repos ; les pertes de chargement sont listées dans la section Validation et comptées dans le statut ; `TryLoadAsset` journalise l'exception (`Logs.WriteException`) sans changer sa valeur de retour. | SANS ADR (architecture/format/API/backend) |
| E6 | T2.2 : câblage de `GameEditor` en cinq points calqués sur Animation2D (ouverture avec `SetHistoryContextId` et `DirtyStateChanged`, titre avec « * », sauvegarde du document actif, « tout sauvegarder », fermeture) ; le panneau marque lui-même son contexte enregistré ; une sauvegarde refusée par la garde est journalisée deux fois quand le document est actif ; aucun test (`GameEditor` ne se construit pas en test). | SANS ADR (architecture/format/API/backend) |
| E7 | Recette de l'auteur du 2026-11-18 refusée sur l'ergonomie (pas de monde affiché, champs en texte) ; suite dans `cutscene-editor-preview-tasks.md` ; clôture du 2026-11-19 : recette de l'ensemble des tranches A à G acceptée (« recette OK »), arbitrages P1 à P11 acceptés en bloc (O1) ; les étapes 1 à 5 de T3.2 n'ont pas été rejouées une à une. | SANS ADR (conduite de chantier) |
| E8 | Remplacements postérieurs notés à la clôture : P5 (champs en texte) remplacé par les détails typés de la tranche B ; P8 (pas de question à la fermeture) remplacé par la question posée pour tout document modifié. | ADR-0136, ADR-0143 |

### Restes à faire et points ouverts

- O1 : levé le 2026-11-19 (arbitrages P1 à P11 acceptés en bloc).
- O2 : la sauvegarde écrit le nom du catalogue dans `name` (D2) : le fichier de `loop.cutscene` changera à la première sauvegarde (T1.3, T3.2).
- O3 : avis du vérificateur, reporté : une chaîne de plus de 256 caractères ou contenant un saut de ligne s'affiche dans un champ vide (`MGTextBox.SetText` la refuse) ; donner puis retirer le focus remplace alors la valeur par une chaîne vide (visible, annulable) ; aucun fichier du dépôt concerné ; à corriger en tranche 2 (champ en lecture seule ou limite levée) (T2.1).
- O4 : reporté : une perte de chargement remise par une annulation revient en fin de liste (ordre d'affichage seulement) (T1.2).
- O5 : reporté : la relecture de la garde porte sur le JSON en mémoire, pas sur le texte écrit ; un fichier existant avec un nombre hors limites (`1e40`) pourrait se réécrire en `"Infinity"` (la saisie dans l'éditeur refuse ces nombres) (T1.3).
- O6 : reporté : le test `AClosedPanel_NoLongerFollowsTheHistory` passerait aussi sans le désabonnement (T2.1).
- O7 : constat de T2.1, hors périmètre : `MGTextBox` marque toute touche comme traitée, le test `if (args.IsHandled) return` du champ d'Animation2D pourrait ignorer Entrée ; non vérifié dans l'éditeur, non modifié.
- T3.2 : les étapes 1 à 5 de la recette (ouvrir, modifier un `Wait`, texte invalide, sauvegarder et rouvrir, `git checkout -- <fichier>`) n'ont pas été rejouées une à une devant l'agent ; les autres points ouverts restent écrits tels quels.
- Hors périmètre : ajouter, supprimer, dupliquer, déplacer ou envelopper une action (tranche 2) ; sélecteurs d'entité, de sprite, de son, d'écran et vérification qu'une entité existe (tranche 3) ; aperçu, lecture, scrub (D6) ; timeline et tout `CutsceneTimelineAdapter` (D7) ; toute modification du runtime, du format `.cutscene`, de `CutsceneReadOnlyDocument` et de son builder ; corriger une action de type inconnu depuis l'éditeur.
- Section du rapport de tri : plan terminé et archivé le 2026-11-19, fusionné dans `main` et poussé ; aucun reste nommé en plus.

## `data-driven-screen-flow-tasks.md`

- Tableau de décisions `D<n>` : oui (3 lignes). Les arbitrages de l'agent `P1` à `P4` figurent dans le même tableau « Décisions verrouillées » (4 lignes `P` en plus des 3 lignes `D`, non comptées par `rg -c '^\| D[0-9]+'`) ; les points ouverts `O1` à `O7` ont été tranchés par l'auteur le 2026-10-31 ; tous sont relevés sous « en route » (ADR-0078 porte P1 à P4 et O1 à O4).
- Plan : E1 « Flux d'écrans piloté par les données » (un projet sans DLL ouvre un écran XAML, lie un bouton à une action et change de monde par ses seules données), issu de l'étude du 2026-10-31 sans analyse dédiée (O6), approuvé le 2026-10-31 (« Go E1, recos O1-O7 »), branche `chantier/data-driven-screen-flow` depuis `main` `92d8e847`. Toutes les tâches T0.1 à T3.1 sont ✅ ; terminé le 2026-10-31.
- Contraintes écrites : aucun code propre à un jeu dans le moteur (D2) ; le moteur évolue d'abord ; aucune allocation par frame, runtime sans éditeur, format additif, MGUI inchangé ; jamais de push ; aucun nom de classe dans les données (ADR-0075).

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Ne rien inventer ; l'inconnu va en UNKNOWN. | SANS ADR (conduite de chantier) |
| D2 | Zéro DLL ; moteur générique, aucun code propre à un jeu ; le moteur évolue d'abord. | ADR-0078 |
| D3 | Navigation, UI pixel, soustractif, fondu sur l'UI : E2 à E4 (hors de ce plan). | ADR-0078 (limites acceptées, fondu et attente reportés) |
| P1 | `DataDrivenScreen` scellée ; champs optionnels de l'enveloppe `.uiscreen` : `ui_commands`, `is_modal`, `default_focus` ; aucun nom de classe (ADR-0075). | ADR-0078 |
| P2 | Actions `open_screen`, `close_screen`, `change_world`, `play_sound`, `quit` ; liste ordonnée, sans condition ni attente. | ADR-0078 |
| P3 | Donnée invalide : exception contextuelle au chargement ; un bouton sans commande est légal. | ADR-0078 |
| P4 | `FirstScreenName` ouvre un écran une fois après le premier `WorldLoaded` ; clic mémorisé et exécuté par `Update` ; `Hide` appelle `Dispose`. | ADR-0078 |
| O1 | Pas d'écran à l'entrée d'un autre monde : hors E1, champ `.world` additif plus tard. | ADR-0078 |
| O2 | Le fondu final exige une attente absente de P2 : E1 s'arrête à `change_world`, E4 ajoutera l'action. | ADR-0078 |
| O3 | L'éditeur (édition et Play-in-Editor) n'ouvre pas l'écran ; actions en JSON manuel. | ADR-0078 |
| O4 | Clic sur un écran gelé sous un modal : ignoré hors sommet (abandonné, pas différé). | ADR-0078 |
| O5 | Manette et visuel du focus : inconnus, 🧪 ; si le fond du sample ne doit pas être bleu, son monde vide pose `environment.background_mode` et `background_color`. | SANS ADR (conduite de chantier) |
| O6 | Pas d'analyse dédiée exigée. | SANS ADR (conduite de chantier) |
| O7 | Recouvrement avec la PR 7 de `ui-integration.md` : ne pas créer ses types (`GameScreenState`, `IGameScreen` et ses écrans) et ne pas toucher `GameScreenManager`. | SANS ADR (conduite de chantier) |
| E1 | Vérifications à `92d8e847` : clic et Submit partagent la commande en portée fenêtre ; l'ordre XAML ne suffit pas au focus (un bouton survolé bloque l'auto-focus, Submit sans repli) donc `default_focus` en donnée ; le changement de monde atteint l'écran sans propriétaire (seul `Dispose` manque) ; le son ne meurt pas avec l'écran. | ADR-0078 |
| E2 | T0.2 : ADR-0078 amende ADR-0035 (abonnements) et ADR-0038 (view model) : statut des deux fichiers en `Accepted. Amended by ADR-0078`, corps inchangé ; écart avec ADR-0042 justifié ; format d'une action = `type` et `target`. | ADR-0078 |
| E3 | API introduites (noms exacts) : `DataDrivenScreen` (scellée), `UIScreenCommandData` (enum avec `Unknown`), champs de `UIScreenAsset`, `CommandFormatErrors` (une valeur mal formée y va, `UIScreenAsset.Load` ne lève pas car `AssetLoader` avalerait l'exception), `UIScreenActionContext` (contexte à délégués, sans interface), `GameManager.OpenFirstScreen` (méthode interne, politique d'exécution passée en paramètre), accesseurs protégés additifs `Asset` et `AssetFilePath` de `XamlUIScreenBase`, descripteur `CommandName` dans `UIPropertyRegistry`. ADR-0078 nomme `DataDrivenScreen`, les champs et `Unknown`, pas les autres. | SANS ADR (architecture/format/API/backend) pour les autres noms |
| E4 | Détails d'exécution (T1.1 à T1.3) : une entrée mal formée n'est pas réécrite par une sauvegarde de l'enveloppe ; une cible sur `close_screen` ou `quit` et un `default_focus` non focalisable sont refusés au chargement ; `Hide` pendant la liste qui ferme l'écran reporte `Dispose` à la fin de la liste ; `open_screen` et `change_world` vérifient le type du catalogue (`uiscreen`, `world`) ; `FirstScreenName` sous `UseExternalViewManagement` : rien, testé avant la recherche de vue ; sans vue active : exception (Runtime uniquement). | SANS ADR (architecture/format/API/backend) |
| E5 | Défauts du smoke de T2.2 : le modal caché restait au sommet (MGUI remontait la fenêtre gelée) donc le modal au sommet se remet devant dans `Update`, avant le dessin ; `CanCloseWindow="False"` laisse le bouton de fermeture : corrigé dans le XAML du sample (`IsCloseButtonVisible="False"`) ; sample `Projects/SampleProject` sans DLL (menu, écran secondaire, monde vide, son copié de `CasaEngine.Demos/Content/Audio`, `README.md`, test `EverySampleMenuScreen_PassesTheChecksOfADataDrivenScreen`). | SANS ADR (architecture/format/API/backend) |
| E6 | Corrections de la vérification de T3.1 : le premier bouton prend le focus quand une autre fenêtre le tient et que `default_focus` est absent (boutons candidats testés dans l'ordre, sans allocation) ; `FindSoundAsset` contrôle le type du catalogue ; `Hide` ferme la fenêtre par MGUI (`TryCloseWindow`) après `Window.IsEnabled = false` ; la limite du clavier (un écran avec bouton prend le clavier au jeu) est écrite dans l'ADR et la doc, les phrases fausses retirées. | ADR-0078 |
| E7 | Clôture : recette de T2.2 déclarée faite par l'auteur (« Oui, fusionne ») sans détail du son ni de la manette (O5) ; plan archivé, branche fusionnée dans `main` le 2026-10-31 à sa demande, sans push ; le rôle `verifier` n'avait aucune définition dans `.claude/agents` (sous-agent neuf, modèle opus). | SANS ADR (conduite de chantier) |
| E8 | Méthode : faux défauts écartés dus à l'injection de gestes (SDL ignore une touche sans code de scan, les flèches exigent le drapeau de touche étendue) ; les `.sln` ne reconstruisent pas `CasaEngine.Tests` : `dotnet test --no-build` après un `dotnet build` de solution peut tester d'anciens binaires. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- O5 : manette et visuel du focus : visuel du focus visible en mode navigation (bouton plus clair), rien au démarrage tant que la souris reste le mode actif ; si Entrée ne répond pas juste après le lancement, activer d'abord la fenêtre (`MonoGameWindowInputSource` coupe le clavier d'une fenêtre inactive) ; manette non testée (T2.2).
- T0.1 : la scène de `DefaultWorld` n'a pas été comparée à une référence.
- T2.1 : la ligne `CommandName` de l'inspecteur n'a pas été regardée dans l'éditeur lancé.
- T2.3 : le maintien du son après la fermeture de l'écran vient de la lecture du code, il n'a pas été écouté.
- T1.1 : une entrée mal formée n'est pas réécrite par une sauvegarde de l'enveloppe ; aucun chemin de l'éditeur n'écrit aujourd'hui un `.uiscreen` existant (`UIScreenEditorSession.Save` n'écrit que le XAML).
- Avis du vérificateur laissés en l'état (T3.1) : P3 un focus tenu dans une fenêtre enfant ou un menu contextuel de la fenêtre fermée n'est pas libéré (`Window.ModalWindow` en XAML y mène) ; P4 avec un effet de sortie `DefaultFocusElement` passe avant l'historique du focus (sans effet aujourd'hui) ; P4 le cas `IsTopmost` n'a pas de test propre ; P3 deux écrans ouverts dans la même image, le repli ne voit pas un focus déjà en file.
- Constats laissés en l'état (T3.1) : l'appel à `OpenFirstScreen` dans `UpdateWorld` et le contexte réel ne sont prouvés que par le smoke (`UpdateWorld` exige un jeu) ; le gel sous un modal n'est pas testé (`ScreenStack` exige un `UIRoot`) ; un `DataDrivenScreen` repoussé par du code après `Hide` échoue tard (usage documenté comme interdit) ; `open_screen` refuse une enveloppe `.screen` (format hérité, ADR-0035) ; `ScreenStack` retire une fenêtre sans prévenir MGUI, donc les autres écrans y restent exposés (hors périmètre) ; l'effet de sortie qui ne s'affiche pas est documenté comme limite ; le message du commit du troisième correctif contient encore l'affirmation fausse « laisse le clavier au joueur » ; avertissement antérieur au chantier `DockClose` non résolu.
- Limites acceptées : pas d'attente dans une liste d'actions (fondu final reporté à E4, O2), pas d'écran à l'entrée d'un monde (O1), l'éditeur n'ouvre pas le premier écran et n'a pas de panneau d'actions, actions en JSON manuel (O3).
- Hors périmètre : E2 à E4, conditions, sauvegarde, intro, panneau d'actions ; tout contenu propre à un jeu dans le moteur.
- Section du rapport de tri : « fusionné dans `main` le 2026-10-31, non poussé » ; quatre passages de vérification dont le dernier CONFIRMED ; `CasaEngine.Tests` 4470/4470 ; ADR-0078 ; aucun reste nommé en plus.

## ADR de rattrapage

Décision de l'auteur du 2026-11-30 : une ADR `Proposed` par plan reprend ses lignes `SANS ADR (architecture/format/API/backend)`. Les lignes `SANS ADR (conduite de chantier)` ne deviennent pas des ADR.

| Plan | ADR | Lignes reprises |
|---|---|---|
| `cutscene-editor-structure-tasks.md` | [ADR-0182](../decisions/0182-backfill-cutscene-editor-structure.md) | 4 |
| `cutscene-editor-timeline-tasks.md` | [ADR-0183](../decisions/0183-backfill-cutscene-editor-timeline.md) | 8 |
| `cutscene-editor-transport-tasks.md` | [ADR-0184](../decisions/0184-backfill-cutscene-editor-transport.md) | 5 |
| `cutscene-property-editing-tasks.md` | [ADR-0185](../decisions/0185-backfill-cutscene-property-editing.md) | 5 |
| `data-driven-screen-flow-tasks.md` | [ADR-0186](../decisions/0186-backfill-data-driven-screen-flow.md) | 3 |
