# Proposal

## Why

Un écran de menu écrit en code (dérivé de `XamlUIScreenBase`) ne peut pas recevoir l'action d'UI `Cancel` du mapping d'UI du projet. Il en a besoin pour fermer le menu, quitter une sous-sélection ou lâcher un emplacement tenu, sans lire les périphériques. Aujourd'hui, seul un écran piloté par données reçoit une annulation que rien n'a consommée (`cancel_command`), et l'écran du dessus ne peut accepter que `Submit` (ADR-0446).

Faits vérifiés à `main` = `e48701731` (pointeur MGUI `2c526732`) :

**Chemin de `Cancel` aujourd'hui**

- Avec un mapping d'UI (ADR-0080), `UIRoot` crée un `UINavigationInput` avec `CancelNotHandled = ReportCancelToTopScreen` et `SubmitOrCancelActionPressed = HandleSubmitOrCancel` (`CasaEngine/Framework/UI/UIRoot.cs:110-114`). Sans mapping, rien de cela n'existe et MGUI lit ses propres tables.
- `UINavigationInput.Fire`, pour un appui (jamais une répétition) de `Submit` ou `Cancel`, appelle d'abord `SubmitOrCancelPressed` puis `SubmitOrCancelActionPressed` ; si l'un rend vrai, l'action est consommée (`CasaEngine/Framework/UI/UINavigationInput.cs:340-344`). Sinon l'action part au bureau (`_desktop.TryHandleInputAction`, `:346-353`) ; si le bureau ne l'a pas traitée, que c'est `Cancel` et que la touche n'est pas gardée par une zone de texte qui a le focus, `CancelNotHandled` est appelé (`:355-358`, `:369-377`).
- `HandleSubmitOrCancel` fait d'abord sauter les vidéos de l'écran du dessus s'il est un `DataDrivenScreen` (`UIRoot.cs:140-142`, `:170-171`, `DataDrivenScreen.SkipVideos`, `CasaEngine/Framework/UI/DataDrivenScreen.cs:271-290`), pour `Submit` comme pour `Cancel` ; puis, pour `Submit` seulement, l'écran en haut de la couche la plus haute s'il implémente `IUIScreenSubmitHandler` (`UIRoot.cs:142`).
- `ReportCancelToTopScreen` ne sert qu'un `DataDrivenScreen` qui est `ScreenStack.Top` (le dernier poussé, toutes couches confondues) : `screen.ReportCancel()` (`UIRoot.cs:123-129`), qui retient sa `cancel_command` si l'enveloppe en déclare une (`DataDrivenScreen.cs:259-265`). Un écran écrit en code n'est jamais prévenu.
- Bureau MGUI (sous-module au commit `2c526732`) : `MGDesktop.TryHandleInputAction` traduit `InputAction.Cancel` en `UINavigationAction.Cancel` (`MGUI.Core/UI/MGDesktop.cs:569-570`, `:646-657`) et le donne au seul élément qui a le focus (`MGUI.Core/UI/Navigation/UIFocusNavigationService.cs:246-258`), puis à une navigation de repli qui ne connaît que les déplacements (`:259-263`, `TryPerformFallbackNavigation`). `MGElement.TryHandleNavigationAction` rend faux par défaut (`MGUI.Core/UI/MGElement.cs:3002`) ; un bouton ne traite que `Submit` (`MGUI.Core/UI/MGButton.cs:374-375`) ; une liste déroulante ouverte consomme `Cancel` pour se fermer (`MGUI.Core/UI/MGComboBox.cs:955`).

**Interface « continuer » d'ADR-0446 et politique d'entrée d'ADR-0449**

- L'interface est `IUIScreenSubmitHandler`, méthode `bool HandleSubmit()` (`CasaEngine/Framework/UI/IUIScreenSubmitHandler.cs:8-15`). Elle est lue sur l'écran rendu par `UIRoot.TopOfHighestLayer` : le dernier poussé de la couche `UILayer` la plus haute, sans allocation (`UIRoot.cs:149-162`).
- `DialogueScreen` l'implémente (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:36`, `:255-296`) et n'a aucun traitement de `Cancel` (recherche de `Cancel` dans le fichier : aucune occurrence) ; il est modal (`:485`).
- `ScreenStack.IsNavigationSuspended` et `NavigationDirections` se lisent sur `ScreenStack.Top` par `IUIScreenInputPolicy` (`CasaEngine/Framework/UI/ScreenStack.cs:49`, `:55-56`) ; `UIScreenBase` l'implémente en propriétés virtuelles (`CasaEngine/Framework/UI/UIScreenBase.cs:12`, `:24`). Navigation suspendue : tout ce qui est tenu est ignoré, aucun front ne part (`UINavigationInput.cs:189-199`), donc aucun crochet n'est appelé.

**Maintien et répétition**

- Seules les directions répètent : le créneau d'une action reçoit `repeats = IsDirection(action)` (`UINavigationInput.cs:432`) ; `Cancel` ne part que sur son front d'appui (`FireEdges`, `:277-289`).

**Démo et mapping**

- `WorldDialogueMenuScreen` est un écran de démo écrit en code (couche `Menu`, non modal, navigation verticale, suspendue pendant son fondu ; bouton `btnClose` qui appelle l'action de fermeture donnée par la démo) (`CasaEngine.Demos/Demos/WorldDialogueMenuScreen.cs:14-61`), poussé par `WorldDialogueDemo` (`CasaEngine.Demos/Demos/WorldDialogueDemo.cs:180`, `:196-206`, `:316-323`).
- Le mapping d'UI des démos lie `Cancel` à Échap, au bouton B et au bouton Back de la manette (`CasaEngine.Demos/Content/demos-ui-input.buttonsMapping:34-57`). L'action d'application `App.Back` lie Échap et Back (`CasaEngine.Demos/Content/demos-input.buttonsMapping:7-24`) ; l'hôte des démos la lit dans les périphériques et revient à l'écran principal (`CasaEngine.Demos/DemosGame.cs:541-545`). Échap et Back feraient donc les deux à la fois (question O8 du design).

## What Changes

- **Interface optionnelle `IUIScreenCancelHandler`** (`bool HandleCancel()`), pendant de `IUIScreenSubmitHandler` pour `Cancel`.
- **Ordre** : l'élément qui a le focus d'abord (bureau MGUI, inchangé), puis, si rien n'a consommé l'annulation, l'écran en haut de la couche la plus haute s'il implémente l'interface. Le saut des vidéos reste le premier pas, inchangé.
- **Chemin piloté par données inchangé** : si `ScreenStack.Top` est un `DataDrivenScreen`, il reçoit l'annulation par `ReportCancel` comme aujourd'hui et le nouvel appel n'a pas lieu (O4).
- **Boîte de dialogue** : elle n'implémente pas l'interface ; elle ignore `Cancel` comme aujourd'hui, et, étant en haut de la couche `Modal`, empêche un menu d'une couche plus basse de recevoir l'annulation (O5).
- **Démo** : `WorldDialogueMenuScreen` se ferme sur `Cancel`.
- **Documentation et ADR** : ADR-0420 (réservé), guides `docs/engine/data-driven-screens.md` (écrans écrits en code), `docs/engine/ui-screens.md`, `docs/architecture/ui-screens.md`, `docs/documentation-coverage.md` (S24).

Aucun format d'asset ne change. L'API change de façon additive (une interface publique). Aucun écran existant ne change de comportement : aucun n'implémente l'interface.

### Points à valider par l'auteur (les specs suivent les recommandations)

Voir `design.md`, « Open Questions » (O1 à O9), avec les recommandations.

## Capabilities

### New Capabilities

- `ui-screen-cancel-input` : action d'UI `Cancel` reçue par un écran écrit en code, après l'élément qui a le focus, et sa cohabitation avec le chemin des écrans pilotés par données, le saut des vidéos et la boîte de dialogue.

### Modified Capabilities

Aucune. La règle `cancel_command` de `ui-screen-commands` (`openspec/specs/ui-screen-commands/spec.md`, « Commandes d'annulation, de déplacement et d'ouverture ») reste vraie telle quelle ; la capacité `dialogue-continue-input` du changement `add-dialogue-continue-and-code-screen-ui-scale` n'est pas archivée et n'est pas contredite.

## Hors périmètre

- Projet sans mapping d'UI (MGUI lit ses tables, aucun crochet pour le moteur), comme O3 d'ADR-0446.
- Changement du chemin `cancel_command` des écrans pilotés par données, ou implémentation de l'interface par `DataDrivenScreen`.
- `Cancel` dans la boîte de dialogue (par exemple choisir un choix « annuler »).
- Propagation de `Cancel` le long des parents de l'élément qui a le focus dans MGUI (plan du sous-module s'il le faut).
- Allocation existante de MGUI sur le chemin d'une action clavier : `UIFocusNavigationService.cs:252` crée une fermeture à chaque appui quand un élément a le focus. Constatée, non corrigée ici (règles du sous-module).
- Changement de l'hôte des démos (`App.Back`) ou des mappings partagés des démos, sauf réponse contraire à O8.

## Documentation Impact

- **Engine** : `docs/engine/data-driven-screens.md`, section « Screens written in code » (l'interface, l'ordre, la couche, les limites) ; `docs/engine/ui-screens.md`, règle de l'annulation pour les deux sortes d'écrans.
- **Editor** : aucun, l'éditeur ne touche ni à l'interface ni au chemin d'entrée.
- **Architecture** : `docs/architecture/ui-screens.md`, tableau des crochets (`UINavigationInput.CancelNotHandled` sert aussi l'écran en code).
- **Tutorials** : aucun ; aucun parcours ne montre un menu écrit en code.
- **ADR** : ADR-0420 dans `docs/decisions/`, index `docs/decisions/README.md`.
- **Screenshots** : aucune capture dans le dépôt ; la démo est validée par l'auteur sur des captures hors dépôt.
- **Examples** : `WorldDialogueMenuScreen` de `CasaEngine.Demos`, et l'exemple de code de la section « Screens written in code ».
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; ligne S24 de `docs/documentation-coverage.md` mise à jour.

## Impact

- **Runtime** : `CasaEngine/Framework/UI/IUIScreenCancelHandler.cs` (nouveau), `CasaEngine/Framework/UI/UIRoot.cs` (`ReportCancelToTopScreen` rendu statique et testable). `UINavigationInput.cs` et `DialogueScreen.cs` : lecture seule.
- **MGUI** : rien.
- **Tests** : `CasaEngine.Tests/UI/` (nouvelle classe de tests du chemin `Cancel` des écrans en code).
- **Démo** : `CasaEngine.Demos/Demos/WorldDialogueMenuScreen.cs`, `WorldDialogueDemo.cs` (texte d'aide si besoin).
- **Docs** : voir « Documentation Impact ». Numéro d'ADR réservé : **ADR-0420** (`main` = `e48701731` s’arrête à 0417, sans 0406, 0407 ni 0413 ; 0406, 0407, 0413, 0418 et 0419 sont pris ou réservés par d’autres chantiers ; aucune branche locale ni aucun worktree n’utilise 0420).
- Aucune nouvelle dépendance. Aucun changement de l'éditeur.
