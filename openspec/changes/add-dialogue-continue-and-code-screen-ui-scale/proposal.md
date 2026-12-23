# Proposal

## Why

Deux manques mesurés par un projet qui se sert du moteur, avec la boîte de dialogue livrée par le changement `add-world-anchored-dialogue-and-screen-input-policy` (ADR-0391 à ADR-0394 et ADR-0414, fusionné dans `main`, pas encore archivé) :

1. **La boîte de dialogue ne peut pas être avancée par le joueur sans lire les périphériques.** Elle est modale et coupe l'entrée de jeu, mais n'a pas d'entrée propre pour « continuer ». Mesuré par le projet : boîte ouverte, trois appuis sur la touche de l'action de jeu « confirmer », aucune lecture de l'action côté jeu, la boîte reste ouverte et la séquence attend. La démo du moteur contourne en lisant le clavier et la manette directement, ce qu'un jeu ne doit pas faire.
2. **Un écran écrit en code ne suit pas l'échelle de conception.** Dans une vue `LayeredIntegerFit` (ADR-0333) d'un projet `ScaleUI`, seuls les écrans pilotés par données prennent le facteur entier ; la boîte de dialogue (et tout écran dérivé de `XamlUIScreenBase`) est dessinée à l'échelle 1. Mesuré par le projet à 960 × 672 : décor à l'échelle 3, boîte à l'échelle 1.

Faits vérifiés à `main` = `59e3f0065` (MGUI `1119c961`) :

**Entrée de la boîte**

- `DialogueScreen` est au calque `Modal` et `IsModal => true` (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:405-406`) ; `BlocksViewsBelow` suit `IsModal` (`CasaEngine/Framework/UI/UIScreenBase.cs:21`) ; `ScreenStack.HasModalInput` (`ScreenStack.cs:29`).
- Chemin de l'entrée de jeu, déduit du code (non instrumenté) : une vue dont l'UI a une entrée modale devient la cible (`CasaEngine/Framework/Input/InputRouter.cs:394`, `:484-493`) ; une cible sans entrée enregistrée rend `false` (`InputRouter.cs:179-185`) ; au runtime du jeu, seule une entrée de repli est posée (`CasaEngine/Framework/Application/CasaEngineGame.cs:536`), `RegisterViewInput` n'étant appelé que par l'éditeur (`CasaEngine.Editor/Controls/WorldViewportPanel.cs:2109`) ; `InputComponent` passe alors un clavier et une souris vides (`CasaEngine/Framework/Input/InputComponent.cs:79-83`). Sans écran modal, la cible est vide et l'entrée de repli est lue (`InputRouter.cs:544-551`, `:160-171`).
- La boîte n'a aucune entrée : elle expose `CompleteReveal()` (`DialogueScreen.cs:223`), `IsRevealing`, `RevealCompleted` (`:220`), `Close()` (`:388`) et un bouton « Close » optionnel (`ShowCloseButton`, `:130`) ; la fermeture de la fenêtre appelle l'action donnée au constructeur (`:429`).
- `DialogueService` n'a pas de notion de « continuer » : `ShowLine` (`CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs:45`), `Close` (`:108`). `YarnDialogueRunner.Continue()` avance le programme Yarn (`CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:119-128`) ; `OnLine` montre la ligne et rend la main (`:163-177`) : rien, dans le moteur, n'appelle `Continue` à la place du jeu (seule la démo `UIOverlayDemo.cs:226`).
- La démo lit les périphériques (`CasaEngine.Demos/Demos/WorldDialogueDemo.cs:143-152`, commentaire `:142-144`) et fait elle-même « terminer la frappe, sinon ligne suivante, sinon fermer » (`:203-237`). La doc le dit (`docs/engine/dialogue-choices-and-bitmap-fonts.md:362-363`).
- **Déjà présent** : l'UI lit une action `Submit` (et `Cancel`) depuis le mapping d'UI du projet, nommée comme l'`InputAction` de MGUI (`CasaEngine/Framework/UI/UINavigationInput.cs:15-18`, `:37-45`) ; un crochet `SubmitOrCancelPressed`, appelé à l'appui avant le bureau, consomme l'action quand il rend vrai (`:121-126`, `:280-283`) ; `UIRoot` s'en sert déjà pour faire sauter les vidéos de l'écran du dessus (`CasaEngine/Framework/UI/UIRoot.cs:104-108`, `:119-128`). Il n'existe que si le projet nomme un `UIInputMapping` (`UIRoot.cs:32-33`, `CasaEngineGame.cs:576`). Sans mapping, MGUI lit ses propres tables (Entrée, Espace, bouton A → `Submit`, `MGUI/MGUI.Shared/Input/Semantic/InputActionMapper.cs:15-17`, `:59-60`) et les envoie à sa navigation seule (`MGUI/MGUI.Core/UI/MGDesktop.cs:640-651`), sans crochet pour le moteur.
- La navigation suspendue n'envoie rien (`UINavigationInput.cs:128-134`) ; la boîte la suspend pendant ses animations (`DialogueScreen.cs:381`).

**Échelle des écrans en code**

- `ScaleUI` (`CasaEngine/Framework/Configuration/Project/VirtualResolutionSettings.cs:65-69`) donne une résolution de conception (`GameManager.DesignResolutionOf`, `CasaEngine/Framework/Application/GameManager.cs:478-483`) passée seulement au contexte d'un `DataDrivenScreen` (`GameManager.cs:434-435`, `:460` ; `CasaEngine/Framework/UI/UIScreenActionContext.cs:53`).
- `DataDrivenScreen` applique `k` de `VirtualResolutionLayout.Compute` sur les bornes de son bureau, au chargement et à chaque changement de bornes (`CasaEngine/Framework/UI/DataDrivenScreen.cs:190`, `:196`, `:935-955`, `:982-994`, `:1002-1020`) ; il refuse une fenêtre placée par alignement (`:948-951`).
- `XamlUIScreenBase` reçoit déjà les bornes à chaque image (`CasaEngine/Framework/UI/XamlUIScreenBase.cs:141-159`, via `ScreenStack.NotifyScreenBounds`, `ScreenStack.cs:146-155`), mais ne connaît pas la résolution de conception. ADR-0079 l'avait voulu : « `XamlUIScreenBase` and its subclasses do not change ».
- En `LayeredIntegerFit`, la cible de la vue, donc le bureau de l'UI, a la taille présentée (`CasaEngine/Framework/Rendering/VirtualResolutionPresenter.cs:93-101`), `k` = `LayeredScale` (`:107`) ; l'UI y est composée en pixels natifs (ADR-0333 D8).
- `DialogueScreen` lit son échelle de base une fois dans le balisage (`DialogueScreen.cs:430`) et s'en sert pour sa mise en page ancrée et son animation (`:689-727`, `:934`) ; ses bornes (320 à 720 px, marge 8 px, placement sans ancrage `:421-428`) sont en pixels du bureau.
- `UIRoot.UIScale` est écrit (`UIRoot.cs:55`, `:74`) mais lu nulle part dans `CasaEngine` (recherche `\bUIScale\b`) ; `UIScaler` n'est pas un facteur entier (ADR-0079, contexte).
- `MGDesktop.EffectiveDpiScale` existe (`MGUI/MGUI.Core/UI/MGDesktop.cs:1338-1351`) ; son effet sur le dessin n'est pas lu (question O4 du design).
- Écrans dérivés de `XamlUIScreenBase` dans le dépôt : 18 hors tests (démos, `Projects/CasaEngine.RPGDemo`), et 10 projets d'exemple ont `ScaleUI: true` ; lesquels montrent un écran écrit en code n'est pas vérifié (tâche 1.1).

## What Changes

- **Action « continuer » de la boîte (option (b), recommandée)** : la boîte consomme elle-même l'action d'UI `Submit` du mapping d'UI quand elle est l'écran du dessus et n'a pas de choix affichés. Un appui pendant la frappe la termine ; un appui sur une ligne entière lève un événement `ContinueRequested` vers le jeu ; si le jeu ne s'y abonne pas, la boîte se ferme (`Close()`, avec son animation) et signale `Closed` à la fin. Une aide relie la boîte à `YarnDialogueRunner.Continue`. Désactivable (`ContinueOnSubmit`, vrai par défaut seulement si le changement est jugé sans rupture, voir O1).
- **Boîte non modale en option (option (a), gardée en option)** : `IsModal` réglable à la construction, vrai par défaut ; non modale, la boîte laisse l'entrée au jeu, qui appelle `CompleteReveal` et `Close`. Proposée seulement si l'auteur confirme le besoin (O2) ; retirée par sa réponse, hors périmètre.
- **Échelle de conception pour tout écran** : `UIRoot` connaît la résolution de conception du projet (`ScaleUI`) et en calcule le facteur entier sur ses bornes ; tout `XamlUIScreenBase` peut le lire et le recevoir à chaque changement de bornes ; un écran qui le demande voit sa fenêtre mise à l'échelle comme un `DataDrivenScreen`. `DataDrivenScreen` lit la même source, sans changement de comportement. `DialogueScreen` le suit : ses bornes, marges et placements passent en pixels de conception.
- **Démo, documentation et ADR** : ADR-0410 (action « continuer » de la boîte) et ADR-0411 (échelle de conception de tout écran).

Aucun format d'asset ne change. Les changements d'API sont additifs ; le comportement par défaut de la boîte change seulement si O1 est tranchée ainsi.

### Points à valider par l'auteur (les specs suivent les recommandations)

Voir `design.md`, « Open Questions » (O1 à O9), avec les recommandations.

## Capabilities

### New Capabilities

- `dialogue-continue-input` : avancer la boîte de dialogue par l'action d'UI « continuer » (terminer la frappe, demander la suite, fermer), signal de fermeture.
- `ui-screen-design-scale` : facteur entier de la résolution de conception donné à tout écran de l'UI et recalculé quand la vue change de taille.

### Modified Capabilities

Aucune dans `openspec/specs/` : la capacité `dialogue-window` du changement `add-world-anchored-dialogue-and-screen-input-policy` n'est pas encore archivée. Ce changement ne contredit aucune de ses exigences ; l'exigence « la boîte n'a pas d'entrée propre » de son design (Non-Goals) est levée ici.

## Impact

- **Runtime** : `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs`, `CasaEngine/Framework/UI/UIRoot.cs`, `UINavigationInput.cs` (lecture seulement si le crochet suffit), `XamlUIScreenBase.cs`, `DataDrivenScreen.cs`, `ScreenStack.cs`, `CasaEngine/Framework/Application/GameManager.cs` et `CasaEngineGame.cs` (passage de la résolution de conception), `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs` (aide de liaison, si O5 (a)).
- **MGUI** : rien, sauf si O3 demande un crochet `Submit` sans mapping (plan propre au sous-module).
- **Tests** : `CasaEngine.Tests/Dialogue/`, `CasaEngine.Tests/UI/`.
- **Démo** : `CasaEngine.Demos/Demos/WorldDialogueDemo.cs` cesse de lire les périphériques ; une vue `LayeredIntegerFit` avec `ScaleUI` montre la boîte à l'échelle du décor.
- **Docs** : `docs/engine/dialogue-choices-and-bitmap-fonts.md`, `docs/engine/data-driven-screens.md`, ADR-0410 et ADR-0411 dans `docs/decisions/` (dernier dans `main` : 0355 ; numéros 0364 et 0365 fixés par la demande, d'autres chantiers non fusionnés en prennent entre les deux).
- Aucune nouvelle dépendance. Aucun changement de l'éditeur.
