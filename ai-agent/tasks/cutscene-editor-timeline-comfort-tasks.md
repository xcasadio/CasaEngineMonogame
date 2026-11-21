# Plan agent IA — Éditeur de cutscenes : confort de la timeline (tranche J)

Suite des tranches A à H de l'éditeur de cutscenes ([timeline](archive/cutscene-editor-timeline-tasks.md), [transport](archive/cutscene-editor-transport-tasks.md), [placement](archive/cutscene-editor-placement-tasks.md), [aperçu vivant](cutscene-editor-live-preview-tasks.md)). La tranche I, la vue du jeu, aura son propre plan : les quatre tranches du chantier des caméras sont dans `main` depuis le 2026-11-21.
Les décisions D1 → D5 ci-dessous ont été arbitrées avec l'auteur le 2026-11-21 : **ce plan les applique, il ne les rediscute pas**. Les arbitrages P1 → P21 sont ceux de l'agent : à confirmer par l'auteur avec le plan.
Relectures neuves du 2026-11-21 avant approbation : une relecture de plan (REVISE, trois points P2), une vérification des faits (neuf imprécisions) et une revue d'impact (trois points P1, quatre P2, six notes). Le plus lourd : la timeline ne prenait jamais le focus clavier, les flèches sont prises par la navigation de MGUI avant elle, et le bord droit d'une barre n'était pas saisissable devant une barre voisine. Tous les points sont repris dans cette version. Deuxième relecture neuve le même jour : REVISE (quatre points P2 : la barre étroite restait redimensionnable, des tests de touches sans rien d'observable, la vitesse sans place dans un document sans aperçu, des lignes de diagnostics nouvelles prises pour des écarts ; huit imprécisions de faits) ; tous repris ici. Relecture de clôture le même jour : REVISE sur deux points P2 (dans le test sur les raccourcis, la suppression vide la sélection et fait tomber l'assertion de copie qui la suit ; le contrôle global refusait les fichiers de tests existants qui gagnent des tests) ; les deux sont repris ici. Aucune relecture n'a été faite après cette dernière correction : **le plan n'a pas reçu de verdict READY**.

**Plan approuvé par l'auteur le 2026-11-21 (« Approuvé, mode AUTO »), exception P18 comprise.** Exécution en mode autonome : arrêt au premier ⚠️ Blocked.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Six gestes qui manquent à la timeline des cutscenes et à la lecture de l'aperçu :

- **redimensionner une barre** en tirant son bord droit, pour changer la durée de l'action ;
- **l'aimantation** aux autres éléments et à la tête de lecture pendant un glisser ou un redimensionnement ;
- **Suppr** dans la timeline ;
- **déplacer un clip placé d'une image** au clavier ;
- **les raccourcis du transport** quand la timeline a le focus ;
- **une vitesse de lecture** dans la barre de transport.

Aucun fichier du runtime (`CasaEngine/`) ni de MGUI n'est modifié : tout se passe dans `CasaEngine.Editor` et `CasaEngine.EditorServices`. Aucun format d'asset ne change.

## État vérifié du dépôt (2026-11-21)

Relevé fait sur `1c73d73d`, puis contrôlé sur `main` `51ea3857` (24 commits de plus, ceux des caméras) : aucun des fichiers cités ci-dessous n'a changé entre les deux, sauf un commentaire de `WorldViewportPanel.cs`. Worktree : `D:\development\repo\CasaEngineMonogame-cutscene`.

- **Le contrôle de timeline est générique** (`CasaEngine.Editor/Controls/Timeline/`), partagé avec l'éditeur Animation2D. `TimelineControl` est une classe interne non scellée (`TimelineControl.cs:17`). Son constructeur a cinq options (`:134`) ; le panneau des cutscenes les active toutes (`CutsceneTimelinePanel.cs:127`) ; celui d'Animation2D n'en active aucune (`Animation2dTimelineControl.cs:49-51`), et son panneau coupe l'aimantation (`Animation2dAssetInspectorPanel.cs:1571`).
- **Le redimensionnement existe déjà dans le contrôle.** Un élément de genre `Duration` ou `Range` offre une zone de ±5 px autour d'un bord si `CanResizeStart` ou `CanResizeEnd` est vrai (`TimelineControlMetrics.cs:18`, `TimelineModel.cs:62-64`). Le panneau des cutscenes passe par le test de clic précis, `HitTestTrackPrecise` (`TimelineHitTest.cs:126-232`) : il choisit d'abord l'élément (un marqueur à moins de 14 px gagne sur toute barre, `:194-203` ; entre barres, la plus courte gagne ; à durée égale une barre `Duration` gagne sur une plage `Range`, puis la plus tardive dans la liste du modèle, `:235-245` ; chaque barre est touchée de 5 px avant son début à 5 px après sa fin, `:166`), puis ne regarde la zone de redimensionnement que de la barre choisie (`:205-215`, la fin à `:212`). Le bord droit d'une barre n'est donc pas saisissable quand la barre suivante de la même rangée la touche et n'est pas plus longue, ni quand un marqueur est à sa fin. Sur une barre de 5 px ou moins, toute la barre est la zone de redimensionnement ; de 5 à 10 px, ses 5 derniers pixels le sont. Deux éléments qui se touchent restent sur la même sous-rangée (`CutsceneTimelineProjection.cs:417-431`).
- **Suite du redimensionnement.** Pendant le glisser du bord droit, la fin vaut le temps du curseur passé par l'aimantation, au moins le début plus 0,01 s (`TimelineViewport.cs:449-455`). Au relâcher, `CommitDraggedItemResize` exige `IsEditable`, consulte la règle d'édition puis lève `ItemResizeCommitted(élément, début, durée)` (`TimelineControl.cs:705-734`, `:107`). Un glisser ne démarre que sur un élément `IsEditable` ; le mode redimensionnement est pris avant le mode déplacement (`TimelineViewport.cs:381-392`). Le panneau des cutscenes ne pose jamais ces drapeaux, ne s'abonne pas à l'événement, et sa règle refuse tout redimensionnement (`CutsceneTimelinePanel.cs:654-655`, `:139-141`, `CutsceneTimelineEditPolicy.cs:37-40`).
- **L'aimantation passe par la règle d'édition.** Le contrôle appelle `EditPolicy.SnapTime(temps, contexte)` avec un contexte qui porte le modèle, la piste, l'élément et les réglages (`TimelineControl.cs:659-672`, `Editing/TimelineSnapContext.cs:5-13`) ; il ne dit ni quel bord bouge, ni où est la tête de lecture, ni le zoom. Le même appel sert au déplacement et au redimensionnement (`TimelineViewport.cs:436`). La règle des cutscenes arrondit le temps absolu à l'image, sans descendre sous l'instant le plus bas, et rend tel quel le temps d'un élément qui ne se glisse pas (`CutsceneTimelineEditPolicy.cs:20-30`).
- **Durées déclarées** (`CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs:90`, `:123`, `:128`, `:133`, `:140`, `:145`, `:151`, `:199`) : `Wait` (`seconds`), `FadeScreen` et `FadeMusic` (`duration_seconds`), `TintSprite` (`duration`, annulable), `PlayMusic` (`fade_in_seconds`), `StopMusic` (`fade_out_seconds`), en secondes ; `WaitFrames` et `FadeScreenFrames` (`frames`, entier annulable), en images ; toutes bornées à 0 au minimum. La barre a cette durée, les images à 60 par seconde (`CutsceneTimelineProjection.cs:101-134`, `:152-162`, `:451`). Parmi ces huit types, seuls `Wait`, `WaitFrames`, `FadeScreen`, `FadeScreenFrames` et `FadeMusic` font avancer la séquence ; `TintSprite`, `PlayMusic` et `StopMusic` ne décalent pas ce qui les suit (`:152-162`).
- **Barres sans durée déclarée.** `MoveSprite`, `MoveTo`, `NavigateTo`, `PlayVideo`, `PlayVideoSprite` ont une barre de durée mesurée, sinon 1 s (`CutsceneTimelineProjection.cs:14-24`, `:280`) ; `ExitOnInput` une barre ouverte jusqu'à la fin (`:209-211`) ; `Repeat` des plages qui commencent avec son premier enfant (`:242-250`). Une durée nulle donne un marqueur, pas une barre (`:288-291`). `WaitFrames` et `FadeScreenFrames` sont marqués « estimés » alors que leur durée est exacte (`:111`, `:125`).
- **Ce qui se glisse aujourd'hui.** L'élément principal d'une action dont la chaîne de premiers enfants (`Sequence` ou `Repeat`) mène à un `At`, dont elle est le premier enfant, ou à un `Parallel` ; dans ce second cas c'est l'ancêtre de la chaîne qui est enveloppé dans un `At` (`CutscenePlacement.cs:83-115`). Le dépôt appelle `PlaceActionAt(action, secondes)`, qui convertit le temps en délai, l'aligne sur l'image et fait une seule entrée d'historique (`CutsceneTimelinePanel.cs:418-429`, `CutsceneAssetInspectorPanel.cs:614-668`, `CutscenePlacement.cs:126-134`, `:313-318`). Un délai qui tombe à 0 sur un enfant de `Parallel` crée quand même l'enveloppe `At` (`CutscenePlacement.cs:175-176`, `:209-212`) ; à la souris cela n'arrive pas, le contrôle ne valide pas un temps inchangé (`TimelineControl.cs:685`). Le refus d'un dépôt est gardé dans `LastPlaceRefusal` et écrit dans les diagnostics ; rien ne l'affiche à l'écran (`CutsceneTimelinePanel.cs:63`, `:92`, `:319`, `:428`).
- **Un changement pendant une lecture.** Toute commande du document efface les durées mesurées et relance l'aperçu : une lecture en cours repart, une pause ou une recherche revient au même instant (`CutsceneAssetInspectorPanel.cs:813` et la suite).
- **Sélection.** Une seule action sélectionnée dans le document, une seule dans la timeline (`CutsceneAssetInspectorPanel.cs:146`, `TimelineViewState.cs:11`).
- **Le focus clavier.** Un élément MGUI ne prend le focus clavier et ne reçoit de touches que s'il est `IsFocusable` (`MGUI/MGUI.Core/UI/MGElement.cs:2817-2827`, `MGUI/MGUI.Shared/Input/Keyboard/KeyboardHandler.cs:157`). Rien sous `Controls/Timeline` ne le pose : l'appel `Focus(KeyboardFocusSource.Pointer)` du viewport de la timeline (`TimelineViewport.cs:314`) ne fait donc rien, et **aucune touche n'atteint la timeline aujourd'hui**, Suppr comprise. Les tests existants appellent directement `TryDeleteSelectedItem` et ses voisins (`CutsceneTimelinePanelTests.cs:918-922`).
- **La navigation de MGUI passe avant.** Le bureau MGUI traduit d'abord les touches en actions de navigation, avant les éléments (`MGUI/MGUI.Core/UI/MGDesktop.cs:212-257`, `:1511-1516`, `:1649-1659`) : flèches gauche et droite en `MoveLeft` et `MoveRight`, Alt ignoré, Espace en `Submit`, Début et Fin en `Home` et `End`. Pour `MoveLeft` et `MoveRight`, si l'élément qui a le focus ne traite pas l'action par `TryHandleNavigationAction`, le focus part vers un voisin s'il en existe un dans cette direction, et la touche est alors marquée traitée ; sans voisin, la touche arrive à l'élément (`MGUI/MGUI.Core/UI/Navigation/UIFocusNavigationService.cs:185-223`, `:351-359`) ; un événement de touche déjà traité n'est pas livré (`KeyboardHandler.cs:182`). `Submit`, `Home` et `End` n'ont pas ce repli : ces touches arrivent à l'élément. Le viewport de monde traite lui-même les actions de déplacement pour garder le focus (`WorldViewportPanel.cs:81-101`). L'événement de touche n'est levé qu'une fois par appui ; la répétition est un autre événement (`KeyboardHandler.cs:212-224`).
- **Touches du contrôle.** `TimelineControl` s'abonne à son gestionnaire de clavier dans son constructeur et traite Ctrl+D, Ctrl+C, Ctrl+V, Inser, Suppr, Retour arrière et Échap (`TimelineControl.cs:231`, `:1139-1191`). Suppr lève `DeleteRequested` si l'élément sélectionné est `IsEditable` ; personne ne s'y abonne dans le panneau des cutscenes. L'arbre des cutscenes s'abonne de l'extérieur au gestionnaire de clavier de son contrôle (`CutsceneOutlinerPanel.Drag.cs:65`, `:146-160`). Le focus est exclusif : l'arbre et la timeline ne reçoivent pas la même touche.
- **Raccourcis globaux.** F5, Maj+F5, Ctrl+Z, Ctrl+Maj+Z, Ctrl+Y, Ctrl+D, Ctrl+C, Ctrl+X, Ctrl+V et Ctrl+S sont lus à chaque image sur l'état brut du clavier par `GameEditor.Update` (`GameEditor.cs:7487-7540`) et, pour les quatre d'édition, envoyés au document de cutscene actif (`GameEditor.cs:2205-2285`), quel que soit le focus, sauf pendant une saisie de texte, un menu contextuel ou une boîte modale (`MGUI/MGUI.Core/UI/MGDesktop.cs:635-638`). Ils agissent donc déjà quand on travaille dans la timeline. Suppr, Espace, les flèches, Début et Fin n'y figurent pas.
- **Transport.** Le document offre `TogglePreviewPlayback`, `StepPreviewFrames`, `StepPreviewBack`, `SeekPreview`, `StopPreview` (`CutsceneAssetInspectorPanel.cs:1573-1661`). `StepPreviewFrames` ne fait rien tant qu'aucune lecture n'existe (`:1628`), comme le bouton « +1 frame ». En lecture, `CutscenePreviewTransport.Advance` fait un pas de la durée de l'image de l'éditeur, que la lecture tourne ou que le monde vive sans lecture ; en recherche et en pas à pas, des pas fixes de 1/60 s (`CutscenePreviewTransport.cs:108-130`, `:15`). Aucun facteur de vitesse n'existe. La tête de lecture vient de l'horloge du directeur. Le son n'est prêté qu'à un pas de lecture normale, décidé en un seul endroit (`CutscenePreviewSession.cs:539-543`, `CutscenePreviewEffectHost.cs:52`) ; la pause, le pas à pas et la recherche, entre autres, rendent le son à l'éditeur (`CutscenePreviewSession.cs:264-267`, `:349`, `:389`). Le premier pas après une reconstruction est borné à 1/30 s (`:29`, `:534-537`). Le réglage du son de la barre de transport est refusé quand le document n'a pas d'aperçu (`CutsceneAssetInspectorPanel.cs:1279-1286`). La barre de transport a déjà une liste déroulante, celle du monde d'aperçu (`CutsceneAssetInspectorPanel.cs:1175`).
- **Automatisation.** Les opérations de `--cutscene-edit-ops` (`select`, `place:<secondes>`, `addat:<Type>:<secondes>`, `delete`, `undo`…) sont exécutées par une méthode privée de `GameEditor` (`GameEditor.cs:9203-9317`), qu'aucun test ne peut appeler : aucun test ne construit `GameEditor`. L'analyse des opérations accepte tout nom (`CutsceneEditOperation.cs:15-70`). Les diagnostics de la timeline écrivent chaque élément avec sa piste, son début et sa durée (`CutsceneTimelinePanel.cs:279-339`).
- **Tests qui figent les limites d'aujourd'hui** (`CasaEngine.Tests/Editor/CutsceneTimelinePanelTests.cs`) : `TheModel_ReflectsTheProjectionOfTheSample_AndIsReadOnly` (`:133`, aucun élément éditable, déplaçable ni redimensionnable) ; `OnlyTheItemsThePlacementRuleAllows_AreEditableAndMovable_WithNoResize_AndTheTracksStayReadOnly` (`:649`, seuls les éléments glissables sont éditables, aucun redimensionnement) ; le test voisin qui interroge la règle d'édition (`:705`, dont `Assert.False(policy.CanResizeItem(a, 1f, 2f))` à `:724`) ; `TheGenericShortcutsOnADraggableItem_AreTakenWithoutDoingAnything` (`:910`, la demande de suppression ne change rien). Le harnais simule la souris et accepte des touches, qui passent par le bureau MGUI (`ContentBrowser/ContentBrowserViewTestHarness.cs:45`, `CutsceneTimelinePanelTests.cs:611-636`). Les documents de ces tests sont construits sans aperçu (`CutsceneTimelinePanelTests.cs:91`, `:587`) : `SeekPreview`, `TogglePreviewPlayback` et `StepPreviewFrames` y rendent faux (`CutsceneAssetInspectorPanel.cs:1575`, `:1593`, `:1628`) ; le panneau garde la dernière demande de recherche et si elle a été acceptée (`LastSeekRequestSeconds`, `LastSeekRequestAccepted`).
- **ADR.** Le dernier numéro de `main` est 0150. L'ADR-0141 écrit : « No resize of bars: a duration stays a property of the action, set in the Inspector. » L'aimantation aux autres éléments (ADR-0141), la suppression dans la timeline et la vitesse (ADR-0138) sont notées reportées, sans raison écrite ; pour les raccourcis, l'ADR-0138 écrit qu'ils demandent de changer le routage global des touches.
- **Non lu, donc non affirmé.** Si la fenêtre du système prend Alt seul (menu système) ; le coût de deux pas par image à ×2 sur un grand monde.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | La tranche livre : redimensionner une barre, l'aimantation aux voisins, les touches d'édition, le déplacement au clavier, les raccourcis du transport, la vitesse de lecture. |
| D2 | Les raccourcis du transport agissent **quand la timeline a le focus**. Le routage global des touches ne change pas. |
| D3 | La sélection multiple et la conversion d'une cutscene existante en clips placés auront chacune leur plan, plus tard. |
| D4 | Le son de l'aperçu n'est donné qu'à la vitesse ×1. |
| D5 | Les règles habituelles du chantier : rien n'est poussé ni fusionné dans `main` sans demande ; aucune entrée clavier ou souris n'est envoyée à l'éditeur ; un lancement automatisé n'enregistre aucun asset. |

## Arbitrages de l'agent, à confirmer

| Réf | Arbitrage |
|---|---|
| P1 | **Ce qui se redimensionne** : la barre de l'élément principal d'une action à durée déclarée (`Wait`, `WaitFrames`, `FadeScreen`, `FadeScreenFrames`, `FadeMusic`, `TintSprite`, `PlayMusic`, `StopMusic`), par son **bord droit** seulement. Le bord gauche ne se tire pas : il changerait à la fois l'instant et la durée. Les barres mesurées, la barre ouverte d'`ExitOnInput` et les plages de `Repeat` ne se redimensionnent pas. Un marqueur (durée nulle) non plus : sa durée se donne d'abord dans l'Inspector. Redimensionner un `TintSprite`, un `PlayMusic` ou un `StopMusic` ne décale pas ce qui suit ; les cinq autres types le décalent. |
| P2 | La durée relâchée est alignée sur 1/60 s, au moins une image. Pour `WaitFrames` et `FadeScreenFrames`, elle s'écrit en nombre d'images. Une durée inchangée après alignement ne crée aucune entrée d'historique. Un geste, une entrée : « Resize <type> to <s> s ». |
| P3 | La logique vit dans `CasaEngine.EditorServices`, dans une classe testable sans l'éditeur : quelle propriété porte la durée de quelle action, et la commande de redimensionnement. Le document gagne `ResizeActionTo(action, secondes)`, qui rend un refus ou `null`, comme `PlaceActionAt`. |
| P4 | Tous les éléments principaux de la timeline deviennent `IsEditable`, pour que le redimensionnement et Suppr les atteignent ; `CanMove` et `CanResizeEnd` continuent de dire seuls ce qui se glisse et ce qui se redimensionne. Les pistes restent en lecture seule. Le menu contextuel reste celui du panneau. |
| P5 | **Saisir le bord droit.** Le test de clic précis du contrôle gagne une règle : dans la zone de ±5 px autour de la fin d'une barre qui a `CanResizeEnd`, c'est le redimensionnement de cette barre qui gagne, avant le corps d'une barre voisine et avant un marqueur ; mais seulement si la barre fait au moins 10 px de large. Une barre plus étroite n'a aucune zone de redimensionnement, ni par cette règle ni par celle qui existait : elle se déplace si elle est glissable, et sa durée se règle dans l'Inspector, ou après un zoom. Ce chemin n'est pris que par le panneau des cutscenes, seul à activer le clic précis, et ne s'applique qu'aux éléments qui ont `CanResizeEnd` : la timeline d'Animation2D ne change pas. |
| P6 | **Aimantation.** Pendant un glisser ou un redimensionnement, le bord déplacé s'accroche au plus proche parmi les candidats, s'il est à moins de 8 px, le zoom étant relu à chaque appel. Pour un déplacement, le début et la fin de l'élément sont tous deux comparés. Candidats : le début et la fin des autres éléments, et la tête de lecture quand l'aperçu ne joue pas. **Exclus** : l'élément lui-même ; pour un déplacement, tout élément dont l'action est dans le sous-arbre qui bouge avec lui (l'`At` déplacé, ou l'ancêtre enveloppé) ; pour un redimensionnement, les éléments placés après l'action dans ses séquences, les plages des `Repeat` qui la contiennent et la barre ouverte, qui bougent tous avec son bord ; et la fin d'une barre mesurée qui n'a pas encore de mesure. Aucun trait de repère n'est dessiné. Aucune touche ne coupe l'aimantation. |
| P7 | L'aimantation choisit, l'alignement a le dernier mot : la valeur écrite reste un délai ou une durée alignés sur 1/60 s, et ne descend pas sous l'instant le plus bas. Quand le conteneur ne commence pas sur une image, le bord peut donc rester à une demi-image au plus du voisin visé : limite écrite. |
| P8 | Le calcul de l'aimantation vit dans `CasaEngine.EditorServices` (classe pure : temps, candidats, seuil en secondes), sans allocation par appel. La règle d'édition du panneau lui donne les candidats, la tête de lecture et le zoom. Appelée avec le bord `Start` sur un élément qui ne se glisse pas, ou sans zoom connu, la règle rend ce qu'elle rend aujourd'hui : les assertions existantes qui l'appellent directement ne changent pas. |
| P9 | Le contexte d'aimantation du contrôle générique gagne un champ facultatif qui dit quel bord bouge, `Start` par défaut ; le viewport le met à `End` pendant un redimensionnement du bord droit. Ajout seul. |
| P10 | **Focus.** Le panneau des cutscenes rend sa timeline `IsFocusable` : un clic dans la timeline lui donne le clavier. Elle devient aussi une étape de la navigation au clavier de MGUI (Tab). La timeline d'Animation2D ne change pas : ce drapeau n'est pas posé dans le contrôle générique. |
| P11 | **Suppr et Retour arrière dans la timeline** suppriment l'action sélectionnée, par l'opération du document que l'arbre utilise déjà ; un refus est gardé et écrit dans les diagnostics, comme pour un dépôt. Ctrl+D, Ctrl+C, Ctrl+X et Ctrl+V n'ont rien à gagner : ils agissent déjà par les raccourcis globaux ; le plan le constate par un test et ne les rebranche pas, pour ne pas les exécuter deux fois. |
| P12 | **Touches de la timeline** : Espace, lecture ou pause ; Début, aller à 0 ; Fin, aller à la fin de la timeline ; flèche droite et flèche gauche, image suivante et image précédente, avec le comportement des boutons « +1 frame » et « -1 frame » (la flèche droite ne fait rien tant qu'aucune lecture n'existe) ; Alt+flèche droite et Alt+flèche gauche, déplacer le clip placé sélectionné d'une image. Un appui, une action : pas de répétition en gardant la touche enfoncée. **Une touche de cette liste est toujours « traitée »**, que le document accepte la demande ou la refuse : la timeline garde le focus. Le panneau garde la dernière demande faite au clavier (sa nature, sa cible et si elle a été acceptée), sur le modèle de `LastSeekRequestSeconds`, et l'écrit dans les diagnostics. |
| P13 | **Comment les touches arrivent.** Le panneau utilise une sous-classe de `TimelineControl` propre aux cutscenes. Elle traite elle-même les actions de navigation `MoveLeft` et `MoveRight` (comme le viewport de monde le fait), ce qui garde le focus sur la timeline, et lit Alt sur le suivi du clavier ; Espace, Début et Fin arrivent par l'événement de touche, après le traitement du contrôle. Dans les deux cas elle appelle une même méthode du panneau, qui dit si la touche est traitée. |
| P14 | Alt+flèche appelle `PlaceActionAt` avec le début de l'élément plus ou moins une image, sauf si le nouveau début passerait sous l'instant le plus bas : alors rien n'est appelé, rien n'entre dans l'historique, et le refus est gardé. Une entrée d'historique par appui. |
| P15 | **Vitesse.** Quatre valeurs : ×0,25, ×0,5, ×1, ×2, dans une liste de la barre de transport ; ×1 à l'ouverture d'un document, non mémorisée. Le document garde lui-même la vitesse choisie et la donne à la session d'aperçu quand elle existe : elle se règle donc aussi sur un document sans aperçu. Elle s'applique à tout pas du mode lecture, que la lecture tourne ou que le monde vive sans lecture. À ×0,25 et ×0,5, le pas est multiplié par la vitesse. À ×2, l'aperçu fait deux pas de la durée de l'image au lieu d'un seul pas double, pour que la physique du monde d'aperçu ne perde pas de temps ; si la lecture se termine au premier pas, le second se fait quand même, puisque le monde continue de vivre. La recherche et le pas à pas ne lisent pas la vitesse. |
| P16 | La vitesse vit dans `CutscenePreviewTransport`, donc testable, avec une propriété qui dit si un pas est un pas de lecture normale (mode lecture et vitesse ×1). La session donne cette valeur à l'hôte d'effets à la place du calcul d'aujourd'hui, et rend le son à l'éditeur quand la vitesse quitte ×1 pendant une lecture, comme le fait la pause : une musique lancée à ×1 ne continue pas hors du temps de l'aperçu. La barre de transport dit que le son n'est donné qu'à ×1. |
| P17 | **Automatisation**, sans entrée clavier ni souris : `--cutscene-edit-ops` gagne `resize:<secondes>` (sur l'action sélectionnée) et `speed:<facteur>`. Leur exécution vit dans une classe statique interne de l'éditeur, qui reçoit le document et l'opération et rend « fait » ou un refus : `GameEditor` l'appelle, les tests aussi. Les diagnostics écrivent la vitesse. L'aimantation, le focus et les touches sont prouvés par les tests du harnais, pas par un lancement. |
| P18 | **Exceptions nommées à « aucun test existant n'est modifié »** : les quatre tests de `CutsceneTimelinePanelTests.cs` cités dans l'état vérifié, parce qu'ils affirment les limites que la tranche lève. N'y changent que les assertions sur `IsEditable`, `CanResizeEnd`, `CanResizeItem` et l'effet de la demande de suppression ; une assertion qui reste vraie n'est pas touchée, et chaque assertion changée est listée dans la note de la tâche. Dans le test sur les raccourcis (`:910`), la suppression retire vraiment l'action et vide la sélection : l'appel de suppression est donc déplacé après les appels de duplication, de copie, de collage et d'insertion, dont les assertions ne changent pas, et son assertion devient « l'action est supprimée, en une entrée d'historique ». Aucun autre test existant ne change ; un test existant qui échoue hors de cette liste : ⚠️ Blocked. |
| P19 | **Le contrôle générique change en deux endroits**, tous deux sans effet sur Animation2D : le champ du contexte d'aimantation (P9) et la règle du clic précis (P5). Le focus et les touches sont dans le panneau et sa sous-classe (P10, P13). |
| P20 | L'ADR de la tranche prend le numéro **0151**, le suivant de l'index. Elle remplace, pour la durée, la phrase de l'ADR-0141 : l'Inspector reste possible, la timeline s'y ajoute. |
| P21 | Hors de cette tranche : changer de rangée, défilement automatique pendant un glisser, trait de repère de l'aimantation, raccourcis actifs hors de la timeline, répétition des touches, vitesse mémorisée, redimensionnement par le bord gauche, redimensionnement à la souris d'une barre de moins de 10 px. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-timeline-comfort`**, créée depuis `main` `51ea3857`. Ne jamais committer sur `main`.
- **Travailler dans le worktree `D:\development\repo\CasaEngineMonogame-cutscene`**, jamais dans l'arbre principal du moteur, qu'une autre session occupe. Ne jamais arrêter un éditeur que l'auteur a lancé.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API utilisée existe dans le dépôt et a été lue. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Aucun fichier de `CasaEngine/` (runtime) ni de `MGUI/` n'est modifié.** Si une tâche semble l'exiger : ⚠️ Blocked.
- **Aucun test existant n'est modifié**, aux seules exceptions nommées par P18. Les tests ajoutés par une tâche peuvent être complétés par une tâche suivante.
- **Build obligatoire** avant ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`, sans `--no-build`. Le test `OpenAlCallbackDeviceLossTests` échoue parfois dans un lancement complet : s'il échoue seul, le relancer seul trois fois et noter ce qui a été vu ; tout autre échec compte.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** ce qui n'est pas de la tâche : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Lancements automatisés de l'éditeur** : uniquement par ses options d'automatisation, sorties (`--diagnostics-out`, `--screenshot-out`) hors du dépôt, jamais `--keep-open`, aucune entrée clavier ou souris, aucun asset enregistré. Chaque lancement crée `Projects/SpriteCutsceneSample/.casaeditor/viewport.editor.json` dans le worktree : après le lancement, supprimer ce fichier et lui seul, jamais un fichier suivi. `git status --short` doit ensuite ne rien afficher d'autre que le travail de la tâche.
- **Noms.** Aucun fichier, aucune note, aucun message de commit ne nomme un jeu ni un projet extérieur au moteur, et aucun n'écrit un motif de recherche qui en contient : un contrôle de ce genre se décrit en mots.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (ici : le test de clic, l'aimantation, appelée à chaque mouvement de souris pendant un glisser, et le pas du transport).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert ; le nombre de tests est celui relevé en T0.1 plus les tests ajoutés ; aucun corps de méthode de test existante ne change, hors les quatre tests de P18. `git diff <base>..HEAD -- CasaEngine.Tests` ne montre donc que des fichiers ajoutés, des méthodes de test ajoutées à des fichiers existants (au moins `CutscenePreviewTransportTests.cs` et `CutsceneTimelinePanelTests.cs`), et les changements de P18 ; chaque fichier de tests existant touché est nommé dans la note de sa tâche, avec « ajouts seulement » ou la liste des assertions changées.
- `git diff --stat <base>..HEAD -- CasaEngine MGUI` ne montre rien.
- Lancements automatisés de T2.7 conformes ; `git status` propre.
- Recette de l'auteur dans l'éditeur lancé (T3.2).

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0151 et relevé de départ

- Objectif : écrire la décision avant le code, et relever l'état de départ.
- Fichiers : `docs/decisions/0151-the-cutscene-timeline-resizes-snaps-and-takes-keys.md`, `docs/decisions/README.md`, ce plan.
- Étapes :
  1. Sur la base de la branche : `dotnet build CasaEngine.Editor.MonoGame.sln` puis `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` ; noter le nombre de tests. Si le build ou un test échoue avant tout changement (hors le test intermittent nommé dans les règles) : ⚠️ Blocked.
  2. Relever la référence des diagnostics, avant tout changement de code : depuis le worktree, `./CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --project Projects/SpriteCutsceneSample/SpriteCutsceneSample.json --open-asset Cutscenes/loop.cutscene --cutscene-preview-seek 2 --capture-delay 2 --diagnostics-out <fichier hors dépôt> --screenshot-out <fichier hors dépôt>`, deux fois. Garder les fichiers hors du dépôt et noter leur chemin sous la tâche. Les lignes de la timeline et de l'aperçu doivent être identiques d'un lancement à l'autre ; celles qui ne le sont pas sont listées et sorties de la comparaison de T2.7.
  3. Écrire l'ADR avec le skill `adr`, statut `Proposed`, en anglais : contexte (les limites écrites, ADR-0137, ADR-0138, ADR-0141 ; le focus et la navigation de MGUI), décision (P1 à P16, P19), conséquences (les limites de P7 et P21 ; les quatre tests de P18).
  4. Ajouter la ligne à l'index des ADR, après 0150, sans toucher à la note de renumérotation.
- Validation : lancements de référence au code de sortie 0, fichier créé par chaque lancement supprimé, `git status --short` propre ; l'ADR ne contient que des faits de l'état vérifié et les arbitrages du plan ; le numéro 0151 est libre dans `main`.
- Commit : `docs(adr): let the cutscene timeline resize, snap and take keys (ADR-0151)`
- Note de validation (2026-11-21) :
  - **Base** : `51ea3857` + le commit du plan `2ef1ea75`, branche `chantier/cutscene-timeline-comfort`. `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur (375 avertissements, déjà présents). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (sans `--no-build`) : **8473 tests, 8473 réussis, 0 échec, 0 ignoré**, 1 min 5 s. C'est le nombre de départ pour la validation globale.
  - **Numéro 0151** : libre dans `main` (aucun fichier ni aucune branche à ce numéro) ; le dernier de l'index est 0150.
  - **Référence des diagnostics** (deux lancements, code de sortie 0, aucun fichier créé dans le dépôt une fois `viewport.editor.json` et son dossier supprimés après chaque lancement ; `git status --short` ne montre que le travail de la tâche). Les deux lancements sont identiques, ligne à ligne, hors l'horodatage de la ligne `Captured at` et les cinq lignes du journal (horodatées, et dont une cite le chemin de la capture) ; les deux captures PNG sont identiques octet pour octet (222185 octets). Il n'y a donc aucune ligne de la timeline ni de l'aperçu à sortir de la comparaison de T2.7 ; les seules lignes à ignorer sont celles-là (horodatages et chemin de capture). Dans un premier essai, le second lancement avait compté un élément de plus dans « Current folder items » parce que le dossier `.casaeditor` du premier n'avait pas été supprimé avant lui : les deux lancements ont été refaits en supprimant le fichier et son dossier après chacun, et ce sont ces fichiers qui font référence. Supprimer le fichier entre deux lancements est donc nécessaire pour comparer.
  - **Fichiers de référence** (hors dépôt) : `C:/Users/casad/AppData/Local/Temp/claude/81be52a0b6a78573/e54c1193-6020-4aaf-9839-a7f6d363fb83/scratchpad/timeline-comfort-runs/reference/ref1.diagnostics.txt` et `ref2.diagnostics.txt` ; captures `ref1-final.png` et `ref2-final.png` dans le même dossier (l'éditeur ajoute `-final` au nom donné à `--screenshot-out`).
  - **Ligne de commande exacte** (depuis `D:/development/repo/CasaEngineMonogame-cutscene`, un lancement après l'autre, `R` étant le dossier `reference` ci-dessus) : `./CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --project Projects/SpriteCutsceneSample/SpriteCutsceneSample.json --open-asset Cutscenes/loop.cutscene --cutscene-preview-seek 2 --capture-delay 2 --diagnostics-out "$R/ref1.diagnostics.txt" --screenshot-out "$R/ref1.png"`, puis supprimer `Projects/SpriteCutsceneSample/.casaeditor/viewport.editor.json` et le dossier `.casaeditor` vide. Le binaire est celui de la configuration Debug construite avant les lancements.
  - **Contenu de la référence** : 7 pistes, 26 éléments (la ligne « Tracks: 7, items: 26 ») ; chaque ligne d'élément a la forme `Item track <n> '<piste>' | <résumé> | start <s> | duration <s> | <genre> | <exact ou measured> | drag: none` ; aperçu en pause à 2,000 s (120 images), aucun lancement de lecture, « Preview steps since the launch: normal play=0, other=120 » ; sélection : aucune ; arbre : 27 actions. Aucun élément n'est glissable dans `loop.cutscene` (`drag: none` partout).
  - **ADR** : `docs/decisions/0151-the-cutscene-timeline-resizes-snaps-and-takes-keys.md`, statut `Proposed`, en anglais ; ligne ajoutée à l'index après 0150, note de renumérotation intacte. Il ne contient que des faits de l'état vérifié et les arbitrages P1 à P21. Il écrit qu'il remplace pour la durée la phrase de l'ADR-0141, sans toucher à l'ADR-0141 (hors des fichiers de la tâche).
  - **Non vérifié / écarts** : l'ADR-0141 garde son statut `Accepted` sans renvoi vers l'ADR-0151 (le plan ne liste pas ce fichier pour T0.1) ; à décider à l'acceptation. Le titre de l'ADR mentionne la vitesse en plus de ce que dit le nom du fichier, qui suit le plan.

---

## Phase 1 — Services d'édition (`CasaEngine.EditorServices`)

### ✅ T1.1 — Durée d'une action et commande de redimensionnement

- Objectif : savoir quelle propriété porte la durée d'une action, et la changer en une entrée d'historique.
- Fichiers : un fichier nouveau dans `CasaEngine.EditorServices/Cutscenes/`, tests dans `CasaEngine.Tests/EditorServices/Cutscenes/`, ce plan.
- Étapes :
  1. Une classe statique qui, pour une action, rend la propriété de durée (son nom dans `CutsceneActionPropertyEditor`) et son unité, secondes ou images, pour les huit types de P1 ; rien pour les autres.
  2. Une fonction de refus et une fonction de création de commande, sur le modèle de `CutscenePlacement.GetPlaceRefusal` et `TryCreatePlace` : la durée demandée est alignée selon P2 ; refus si l'action n'est pas dans la cutscene, si elle n'a pas de durée déclarée, si la durée n'est pas un nombre, si elle est inchangée après alignement. La commande est un `SetCutsceneActionPropertyCommand` dans un `EditorCompositeCommand` décrit « Resize <type> to <s> s ».
- Validation : build ; `dotnet test` vert. Tests ajoutés : chacun des huit types rend sa propriété et son unité ; un type sans durée déclarée est refusé ; 0,5 s sur un `Wait` écrit 0,5 ; 0,26 s écrit 16 images sur un `WaitFrames` ; une demande sous une image écrit une image ; une durée inchangée est refusée sans commande ; annuler remet l'ancienne valeur.
- Commit : `feat(editor-services): resize the declared duration of a cutscene action`
- Note de validation (2026-11-21) :
  - **Code** : `CasaEngine.EditorServices/Cutscenes/CutsceneActionDuration.cs` (classe statique, plus l'énumération `CutsceneDurationUnit` : secondes ou images). `TryGetProperty(action, out propriété, out unité)` rend la propriété de durée des huit types de P1 (`seconds` pour `Wait` ; `duration_seconds` pour `FadeScreen` et `FadeMusic` ; `duration` pour `TintSprite` ; `fade_in_seconds` pour `PlayMusic` ; `fade_out_seconds` pour `StopMusic` ; `frames`, en images, pour `WaitFrames` et `FadeScreenFrames`) en passant par `CutsceneActionPropertyEditor.FindProperty` ; rien pour les autres types ni pour une action inconnue. `GetResizeRefusal` et `TryCreateResize` suivent `GetPlaceRefusal` et `TryCreatePlace` : refus si l'action n'est pas dans la cutscene, si elle n'a pas de durée déclarée, si la durée n'est pas un nombre fini, si la durée est inchangée après alignement ; la commande est un `SetCutsceneActionPropertyCommand` dans un `EditorCompositeCommand` « Resize <type> to <s> s ». Alignement (P2) : nombre d'images arrondi à l'image la plus proche (au demi vers le haut), au moins 1, plafonné à `int.MaxValue` ; une demande nulle ou négative écrit donc une image, elle n'est pas refusée.
  - **Tests** : `CasaEngine.Tests/EditorServices/Cutscenes/CutsceneActionDurationTests.cs`, fichier nouveau, 34 cas (une théorie sur les huit types ; douze types sans durée déclarée refusés ; action inconnue ; 0,5 s sur un `Wait` écrit 0,5 en une entrée d'historique, annulation et rétablissement ; 0,26 s écrit 16 images sur un `WaitFrames` ; `FadeScreenFrames` et `TintSprite` sans valeur, annulation qui remet `null` ; une demande sous une image écrit une image ; durée inchangée refusée sans commande ni historique ; non-nombres refusés ; action hors cutscene refusée ; plafond des images). Aucun fichier de tests existant modifié.
  - **Build** : `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (164 avertissements, déjà présents) ; `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur (4 avertissements, build incrémental). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (sans `--no-build`) : **8507 tests, 8507 réussis, 0 échec**, 1 min 2 s (8473 de départ + 34).
  - **Non vérifié** : rien n'appelle encore cette classe depuis le document ni le panneau (T2.2).

### ⏳ T1.2 — Calcul de l'aimantation

- Objectif : choisir le temps aimanté, sans dépendre de l'éditeur.
- Fichiers : un fichier nouveau dans `CasaEngine.EditorServices/Cutscenes/`, tests, ce plan.
- Étapes :
  1. Une fonction pure : temps brut du bord, durée de l'élément, bord déplacé (début ou fin), liste des temps candidats, seuil en secondes, nombre d'images par seconde, instant le plus bas. Elle rend le temps du bord déplacé selon P6 et P7 : candidat le plus proche sous le seuil (pour un déplacement, en comparant aussi la fin de l'élément), puis alignement sur l'image, puis plancher à l'instant le plus bas.
  2. Une fonction qui remplit la liste des candidats à partir de la projection, de l'action déplacée ou redimensionnée, du bord et de la tête de lecture, avec les exclusions de P6. La liste est fournie par l'appelant et réutilisée : aucune allocation par appel.
- Validation : build ; `dotnet test` vert. Tests ajoutés pour le calcul : sans candidat, le résultat est l'arrondi à l'image ; un bord à 3 px d'un candidat s'y accroche, à 12 px non (seuil de 8 px converti en secondes) ; pour un déplacement, la fin de l'élément s'accroche quand elle est plus proche que le début ; un candidat hors image donne un résultat aligné sur l'image voisine ; le résultat ne descend jamais sous l'instant le plus bas ; entre deux candidats à égale distance, le plus tôt gagne. Tests ajoutés pour les candidats, un par exclusion : l'élément lui-même ; les éléments du sous-arbre d'un `At` déplacé, plage de `Repeat` comprise ; pour un redimensionnement, l'élément suivant de la séquence, la plage du `Repeat` qui contient l'action et la barre ouverte ; la fin d'une barre mesurée sans mesure ; la fin d'un `WaitFrames`, elle, est bien candidate ; la tête de lecture n'est candidate que si on la donne.
- Commit : `feat(editor-services): snap a cutscene timeline edge to its neighbours`

### ⏳ T1.3 — Vitesse du transport

- Objectif : une vitesse de lecture dans le transport de l'aperçu.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutscenePreviewTransport.cs`, tests ajoutés dans `CutscenePreviewTransportTests.cs`, ce plan.
- Étapes :
  1. Une propriété de vitesse qui n'accepte que les quatre valeurs de P15, ×1 par défaut, et une propriété qui dit si un pas est un pas de lecture normale (P16).
  2. `Advance` en mode lecture applique P15 ; la recherche et le pas à pas ne lisent pas la vitesse.
- Validation : build ; `dotnet test` vert, les 25 méthodes de test existantes du transport inchangées. Tests ajoutés : à ×1, un pas de la durée donnée ; à ×0,5 et ×0,25, un pas de la durée multipliée ; à ×2, deux pas de la durée donnée, y compris quand la lecture se termine au premier ; une valeur hors liste est refusée ; une recherche fait les mêmes pas fixes quelle que soit la vitesse ; le pas « normal » n'est vrai qu'à ×1 en mode lecture.
- Commit : `feat(editor-services): add a playback speed to the cutscene preview transport`

---

## Phase 2 — Éditeur (`CasaEngine.Editor`)

### ⏳ T2.1 — Contrôle générique : le bord qui bouge, et le bord droit saisissable

- Objectif : les deux seuls changements du contrôle générique (P19).
- Fichiers : `CasaEngine.Editor/Controls/Timeline/Editing/TimelineSnapContext.cs`, `TimelineControl.cs`, `TimelineViewport.cs`, `TimelineHitTest.cs`, `docs/editor/timeline-generic.md`, tests ajoutés dans `CasaEngine.Tests/Editor/`, ce plan.
- Étapes :
  1. Le champ facultatif du contexte d'aimantation (P9) ; le viewport le renseigne à `End` pendant un redimensionnement du bord droit, à `Start` sinon.
  2. Dans `HitTestTrackPrecise`, la règle de P5 : avant de choisir un corps ou un marqueur, chercher une barre qui a `CanResizeEnd`, large d'au moins 10 px, dont la fin est à 5 px ou moins du point ; si elle existe, rendre son redimensionnement par la fin. La zone de redimensionnement par la fin qui existe déjà après le choix de la barre (`TimelineHitTest.cs:212`) reçoit la même condition de largeur, pour qu'une barre de moins de 10 px rende toujours son corps. Les deux changements ne touchent que le chemin précis et que les éléments qui ont `CanResizeEnd`. Sans allocation.
  3. Documenter les deux points.
- Validation : build ; `dotnet test` vert, les tests existants du contrôle et de la timeline d'Animation2D inchangés. Tests ajoutés : avec une règle d'édition de test, un déplacement donne `Start` et un redimensionnement du bord droit donne `End` ; test de clic précis sur deux barres qui se touchent, la première redimensionnable : à la jonction, c'est le redimensionnement de la première, que la seconde soit plus courte, égale ou plus longue ; même résultat avec un marqueur à la fin de la barre ; une barre redimensionnable de moins de 10 px rend son corps sur toute sa largeur ; sans `CanResizeEnd`, les résultats sont ceux d'aujourd'hui (les tests existants du clic précis, `TimelinePreciseHitTestTests` et le test du sample dans `CutsceneTimelinePanelTests`, le prouvent en restant verts sans modification).
- Commit : `feat(editor): let a timeline bar be grabbed by its end and tell the snap policy which edge moves`

### ⏳ T2.2 — Redimensionner une barre

- Objectif : tirer le bord droit d'une barre change la durée de l'action.
- Fichiers : `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs`, `Controls/Cutscenes/CutsceneTimelineEditPolicy.cs`, `Controls/Cutscenes/CutsceneTimelineItemRenderer.cs`, `Controls/CutsceneAssetInspectorPanel.cs`, `CasaEngine.Tests/Editor/CutsceneTimelinePanelTests.cs` (les exceptions de P18 et des tests ajoutés), ce plan.
- Étapes :
  1. Le document gagne `ResizeActionTo` (P3), avec les refus du document déjà appliqués à `PlaceActionAt` (pas d'asset, mode Play de l'éditeur, action absente).
  2. Le panneau pose `IsEditable` sur tout élément principal (P4) et `CanResizeEnd` sur ceux de P1 dont la barre a une durée ; l'information d'élément dit si l'élément se redimensionne ; la règle d'édition accepte le redimensionnement de ces éléments seulement, et pour le bord `End` d'un tel élément elle aligne sur l'image, sans descendre sous le début plus une image.
  3. Le panneau s'abonne à `ItemResizeCommitted` et appelle `ResizeActionTo` avec la durée ; il garde le dernier refus et l'écrit dans les diagnostics, comme pour un dépôt. La forme exacte de la ligne ajoutée est notée sous la tâche, pour T2.7.
  4. Le dessin de l'élément montre une poignée au bord droit d'une barre qui se redimensionne et fait au moins 10 px.
  5. Mettre à jour les assertions concernées des tests de P18 et les lister dans la note.
- Validation : build ; `dotnet test` vert. Tests ajoutés avec le harnais de souris : tirer le bord droit d'un `Wait` de 0,5 s jusqu'à 1 s écrit `seconds` = 1, en une entrée d'historique, que l'annulation défait ; les éléments qui suivent dans la séquence commencent 0,5 s plus tard dans le modèle rebâti ; **deux `Wait` de même durée qui se touchent sur la même rangée** : tirer le bord droit du premier change le premier ; tirer le bord droit d'un `WaitFrames` écrit un nombre d'images ; tirer celui d'un `TintSprite` ne décale pas l'élément suivant ; une barre mesurée (`MoveSprite`) et la barre d'`ExitOnInput` n'ont pas de poignée et un glisser sur leur bord droit ne les change pas ; un clip placé redimensionnable se déplace par son corps et se redimensionne par son bord droit ; un glisser de déplacement existant donne le même résultat qu'avant.
- Commit : `feat(editor): resize a bar of the cutscene timeline to change the duration of its action`

### ⏳ T2.3 — Aimantation aux voisins et à la tête de lecture

- Objectif : brancher le calcul de T1.2 sur la règle d'édition du panneau.
- Fichiers : `Controls/Cutscenes/CutsceneTimelineEditPolicy.cs`, `Controls/CutsceneTimelinePanel.cs`, tests, ce plan.
- Étapes :
  1. À chaque appel, la règle d'édition lit le zoom courant du contrôle, demande au panneau la liste des candidats de T1.2 pour l'élément et le bord (tête de lecture donnée seulement quand l'aperçu ne joue pas), convertit 8 px en secondes et appelle le calcul. La liste est un champ réutilisé.
  2. Hors de ces cas (bord `Start` sur un élément non glissable, zoom inconnu), elle rend ce qu'elle rend aujourd'hui.
- Validation : build ; `dotnet test` vert, sans autre test existant modifié que ceux de P18. Tests ajoutés avec le harnais de souris : un clip placé relâché à 4 px du début d'un voisin prend ce temps, à une demi-image près (P7) ; relâché à 20 px, il prend le temps du curseur aligné sur l'image ; un bord droit tiré à 4 px de la tête de lecture s'y accroche quand l'aperçu ne joue pas ; un clip dont l'`At` contient deux actions ne s'accroche pas à la seconde ; le bord droit d'un `Wait` ne s'accroche pas au début de l'élément qui le suit. Si un test existant de glisser change de résultat à cause de l'aimantation : ⚠️ Blocked, avec le nom du test, la distance en pixels en cause et la question à l'auteur.
- Commit : `feat(editor): snap cutscene timeline drags to the other items and to the playhead`

### ⏳ T2.4 — Focus et touches de la timeline

- Objectif : la timeline prend le clavier, et ses touches agissent (P10 à P14).
- Fichiers : `Controls/CutsceneTimelinePanel.cs`, un fichier nouveau pour la sous-classe du contrôle dans `Controls/Cutscenes/`, `CasaEngine.Tests/Editor/CutsceneTimelinePanelTests.cs` (l'exception de P18 sur la suppression et des tests ajoutés), ce plan.
- Étapes :
  1. La sous-classe de `TimelineControl` (P13) : `TryHandleNavigationAction` pour `MoveLeft` et `MoveRight`, sur le modèle de `WorldViewportPanel.cs:81-101`, et un abonnement à l'événement de touche pour Espace, Début et Fin, ignoré quand la touche est déjà traitée. Le panneau crée cette sous-classe à la place du contrôle générique, avec les mêmes options, et la rend `IsFocusable` (P10).
  2. Une méthode interne du panneau reçoit la touche et l'état d'Alt, applique P12 et P14, enregistre la dernière demande au clavier (nature, cible, acceptée ou refusée avec sa raison) et rend vrai pour toute touche de la liste de P12, faux pour les autres. La sous-classe rend ce résultat à MGUI : une flèche reconnue garde donc le focus même quand le document refuse.
  3. Le panneau s'abonne à `DeleteRequested` et appelle l'opération de suppression du document (P11). Les diagnostics écrivent la dernière demande au clavier et le dernier refus de suppression ; la forme exacte des lignes ajoutées est notée sous la tâche, pour T2.7.
  4. Mettre à jour le test `:910` selon P18 : les appels de duplication, de copie, de collage et d'insertion gardent leurs assertions (ils ne changent toujours rien par eux-mêmes dans le panneau) ; l'appel de suppression passe en dernier et son assertion affirme la suppression.
- Validation : build ; `dotnet test` vert. Les documents de test n'ont pas d'aperçu : les assertions sur le transport portent sur la dernière demande au clavier gardée par le panneau, pas sur un pas ou une lecture effectifs, qui sont vus à la recette (T3.2). Tests ajoutés **par le harnais, donc par le bureau MGUI** : un appui dans la zone des pistes fait de la timeline l'élément qui a le focus clavier ; ensuite Suppr supprime l'action sélectionnée, en une entrée d'historique ; flèche droite : la demande « image suivante » est enregistrée, refusée faute d'aperçu, **et la timeline a toujours le focus** ; Alt+flèche droite sur un clip placé : son `seconds` avance d'une image, en une entrée d'historique, et la timeline a toujours le focus ; Espace, Début et Fin : les demandes « lecture ou pause », « aller à 0 » et « aller à la fin » sont enregistrées avec leur cible. Tests ajoutés sur la méthode : Alt+flèche gauche recule un clip placé d'une image ; au plus bas, elle ne change rien, n'ajoute aucune entrée d'historique et garde un refus, y compris pour un enfant de `Parallel` pas encore enveloppé ; Alt+flèche sur une action non plaçable ne change rien ; une touche inconnue n'est pas traitée. Si le harnais ne peut pas livrer une de ces touches au bureau : ⚠️ Blocked, avec la touche et ce qui a été observé ; pas de repli sur l'appel direct pour les flèches.
- Commit : `feat(editor): give the cutscene timeline the keyboard: delete, transport and frame nudge`

### ⏳ T2.5 — Vitesse dans la barre de transport

- Objectif : choisir la vitesse dans le document.
- Fichiers : `Controls/CutsceneAssetInspectorPanel.cs`, `Runtime/CutscenePreviewSession.cs`, tests ajoutés si un harnais le permet, ce plan.
- Étapes :
  1. La session expose la vitesse du transport, donne à l'hôte d'effets le pas « normal » de T1.3 à la place du calcul d'aujourd'hui, et rend le son à l'éditeur quand la vitesse quitte ×1 pendant une lecture (P16).
  2. Le document garde la vitesse (×1 à l'ouverture ; lecture et écriture ; refus d'une valeur hors liste) et la donne à la session quand elle existe, y compris quand la session est créée après le réglage (P15) ; la barre de transport gagne une liste des quatre vitesses, sur le modèle de la liste du monde d'aperçu ; la ligne d'état dit que le son n'est donné qu'à ×1 quand le son est allumé et la vitesse différente.
  3. Les diagnostics de l'aperçu écrivent la vitesse.
- Validation : build ; `dotnet test` vert. Test ajouté sur un document sans aperçu : la vitesse vaut ×1 à l'ouverture, se règle à ×2, et une valeur hors liste est refusée sans la changer. La session n'a pas de test (aucun test ne la construit) : le prêt du son à ×1 seulement est couvert par les tests du transport (T1.3) et par la lecture du code ; la liste et la ligne d'état sont vues en T2.7. La tâche reste 🧪 jusqu'à T2.7 si rien d'autre ne les prouve.
- Commit : `feat(editor): choose the playback speed of the cutscene preview`

### ⏳ T2.6 — Opérations d'automatisation `resize` et `speed`

- Objectif : pouvoir valider sans entrée (P17).
- Fichiers : un fichier nouveau dans `CasaEngine.Editor/` pour la classe statique des deux opérations, `GameEditor.cs` (deux cas qui l'appellent), tests ajoutés, la page de `docs/editor/` qui liste les opérations si elle existe, ce plan.
- Étapes :
  1. La classe statique : `resize:<secondes>` appelle `ResizeActionTo` sur l'action sélectionnée du document ; `speed:<facteur>` règle la vitesse ; chacune rend « fait » ou un refus (pas de sélection, action sans durée déclarée, valeur illisible ou hors liste).
  2. `GameEditor` appelle la classe depuis son aiguillage des opérations et rapporte le résultat comme pour `place`.
- Validation : build ; `dotnet test` vert. Tests ajoutés, sans construire `GameEditor`, sur un document de test comme en ont les tests du panneau : `resize:1` sur un `Wait` sélectionné écrit 1 s ; sans sélection, refus ; sur un `MoveSprite`, refus ; `speed:2` règle ×2 sur le document, qui n'a pas d'aperçu ; `speed:3` est refusé.
- Commit : `feat(editor): resize and set the preview speed by automation`

### ⏳ T2.7 — Lancements de validation

- Objectif : voir, sans entrée envoyée à l'éditeur, que le redimensionnement et la vitesse fonctionnent dans l'éditeur réel, et que rien n'a régressé.
- Sources : `Projects/SpriteCutsceneSample` ; sorties hors du dépôt.
- Étapes, chaque lancement avec la ligne de commande de T0.1 adaptée (`--open-asset`, `--capture-delay 2`, `--diagnostics-out`, `--screenshot-out`) ; lire dans `GameEditor.cs` la forme exacte de `--cutscene-edit-ops` et de son opération `select` avant d'écrire les lignes de commande, et les noter sous la tâche :
  1. `Cutscenes/loop.cutscene`, `--cutscene-preview-seek 2` : chaque ligne de la référence de T0.1 se retrouve à l'identique (pistes, éléments avec début et durée, sélection, aperçu). Les seules différences attendues sont les lignes que ce plan ajoute aux diagnostics, dont la forme exacte est notée sous leur tâche : le dernier refus de redimensionnement (T2.2), la dernière demande au clavier et le refus de suppression (T2.4), la vitesse (T2.5). Toute autre différence est un écart.
  2. `Cutscenes/live.cutscene`, opérations qui sélectionnent le dernier `Wait` puis `resize:1` : la ligne de cet élément dans les diagnostics donne une durée de 1 s au lieu de 2,5 s, et rien n'est enregistré sur le disque (`git status`).
  3. Le même lancement avec `resize:1` puis `undo` : la ligne de cet élément redonne 2,5 s.
  4. `Cutscenes/live.cutscene`, `speed:2` puis `--cutscene-preview-seek 1` : les valeurs de l'aperçu sont celles d'un saut à 1 s sans changement de vitesse ; les diagnostics écrivent la vitesse ×2 ; la capture montre la liste de vitesse sur ×2.
  5. Regarder chaque capture : poignée visible au bord droit des barres redimensionnables, barre de transport qui ne déborde pas avec la liste de vitesse.
- Validation : codes de sortie 0 ; chaque valeur comparée à l'attente ; chaque capture regardée et décrite honnêtement ; `git status --short` propre après suppression du fichier que chaque lancement crée. Un écart est un défaut à corriger avant ✅, ou à noter en 🧪. Si T2.5 était en 🧪 et que ces lancements prouvent son câblage, la passer en ✅ dans le même commit.
- Limite d'essais : deux séries de corrections au plus dans cette tâche ; au-delà, 🧪 avec la liste exacte de ce qui reste.
- Commit : `docs(plan): record the validation runs of the cutscene timeline comfort`

---

## Phase 3 — Documentation et recette

### ⏳ T3.1 — Documentation

- Objectif : dire ce que la timeline fait maintenant.
- Fichiers : `docs/editor/cutscene-editor.md`, `ai-agent/README.md`, ce plan.
- Étapes :
  1. `cutscene-editor.md` : retirer les limites levées ; décrire le redimensionnement (ce qui se redimensionne, ce qui décale la suite, la barre étroite), l'aimantation et sa demi-image, le focus et les touches, la vitesse et le son ; garder les limites de P21.
  2. Mettre à jour la ligne du plan dans `ai-agent/README.md`.
- Validation : chaque phrase correspond à du code livré.
- Commit : `docs(editor): describe the resize, the snapping, the keys and the speed of the cutscene timeline`

### ⏳ T3.2 — Recette de l'auteur

- Objectif : les gestes réels, que l'agent ne peut pas faire.
- Étapes (auteur), sur `Projects/SpriteCutsceneSample`, `Cutscenes/live.cutscene` puis `Cutscenes/stagger.cutscene` : tirer le bord droit d'un `Wait`, y compris quand une autre barre le touche ; glisser un clip placé près d'un autre et près de la tête de lecture ; cliquer dans la timeline puis Espace, flèches, Début, Fin, Alt+flèches, Suppr ; Ctrl+C, Ctrl+V, Ctrl+D ; changer la vitesse pendant une lecture, son allumé. Dire si Alt seul gêne (menu de la fenêtre). Confirmer ou corriger P1 à P21, puis l'ADR-0151 passe à `Accepted`.
- Validation : réponse de l'auteur. La tâche reste 🧪 jusque-là.
- Commit : `docs(plan): record the acceptance of the cutscene timeline comfort`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Confirmation de P1 → P21 par l'auteur ; P18 avant le lancement, puisqu'elle touche quatre tests existants. | Toutes |
| O2 | Alt seul et le menu système de la fenêtre : non lu. À constater à la recette. | T2.4, T3.2 |
| O3 | Sans trait de repère, l'aimantation se sent mais ne se voit pas : à juger à la recette. | T2.3, T3.2 |
| O4 | À ×2, le monde d'aperçu fait deux pas par image de l'éditeur : le coût n'est pas mesuré. | T1.3 |
| O5 | La timeline devient une étape de la navigation au clavier de MGUI (Tab) : effet sur le reste de l'éditeur à constater à la recette. | T2.4, T3.2 |

## Hors périmètre

- La sélection multiple et la conversion d'une cutscene existante en clips placés (D3).
- Tout ce que P21 liste.
- Le runtime `CasaEngine/`, MGUI et tout format d'asset.
- La timeline d'Animation2D, au-delà des deux ajouts de T2.1, qu'elle n'utilise pas.
- La vue du jeu (tranche I).
