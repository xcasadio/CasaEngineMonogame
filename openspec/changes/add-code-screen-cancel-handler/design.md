# Design

## Context

Les faits, avec fichier:ligne, sont dans `proposal.md` (« Why »). En bref, à `main` = `e48701731` et avec un mapping d'UI :

1. un appui de `Cancel` passe d'abord par le saut des vidéos de l'écran du dessus (`UIRoot.HandleSubmitOrCancel`) ;
2. puis par le bureau MGUI, qui le donne au seul élément qui a le focus (une liste déroulante ouverte le consomme, un bouton non) ;
3. puis, si rien ne l'a consommé et que la touche n'est pas gardée par une zone de texte, par `CancelNotHandled`, que `UIRoot` relie à `ReportCancelToTopScreen` : seul un `DataDrivenScreen` en `ScreenStack.Top` est prévenu.

Un écran écrit en code n'a donc aucun moyen de recevoir l'annulation, alors qu'il peut déjà accepter `Submit` (`IUIScreenSubmitHandler`, ADR-0410) et déclarer sa politique de navigation (`IUIScreenInputPolicy`, ADR-0414).

## Comment font les moteurs modernes

Pages officielles lues le 2026-12-23 :

- Unity UI, [Standalone Input Module](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-StandaloneInputModule.html) : « Send a submit or cancel event to the selected object if a submit or cancel button is pressed. » [ICancelHandler](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/api/UnityEngine.EventSystems.ICancelHandler.html) : « Interface to implement if you wish to receive OnCancel callbacks. » L'annulation est une interface optionnelle, reçue par l'objet sélectionné.
- Godot, [Using InputEvent](https://docs.godotengine.org/en/stable/tutorials/inputs/inputevent.html) : l'entrée va d'abord à l'interface (« it will try to feed the input to the GUI, and see if any control can receive it », un contrôle qui la consomme appelle `accept_event()` et « the event will not spread any more »), puis seulement à `_unhandled_input` : « If so far no one consumed the event, the Node._unhandled_input() callback will be called ». La description de l'action `ui_cancel` n'a pas pu être lue dans la page `ProjectSettings` (contenu tronqué) : elle n'est pas citée.
- Unreal Common UI, [Quickstart](https://dev.epicgames.com/documentation/en-us/unreal-engine/common-ui-quickstart-guide-for-unreal-engine) : « the designated Back button is universally used for navigating backward from your current menu to a previous one ». [UCommonActivatableWidget](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Plugins/CommonUI/UCommonActivatableWidget) : un widget « back handler » « is automatically deactivated (but not destroyed) when it receives a back action », et le gestionnaire Blueprint n'est appelé que si le code natif ne l'a pas traitée.

Commun : l'annulation est une action d'UI nommée ; un écran ou un widget qui veut agir dessus le déclare ; un contrôle qui la consomme d'abord (liste ouverte, champ) passe avant l'écran.

## Goals / Non-Goals

**Goals:**

- Un écran écrit en code reçoit `Cancel` du mapping d'UI quand rien d'autre ne l'a consommé, sans lire les périphériques.
- Même règle de destinataire que `Submit` (ADR-0410) : l'écran en haut de la couche la plus haute.
- Aucun changement pour les écrans existants, le chemin `cancel_command`, le saut des vidéos et la boîte de dialogue.
- Aucune allocation par appui dans le code ajouté.

**Non-Goals:**

- Projet sans mapping d'UI.
- Changer `DataDrivenScreen` ou `cancel_command`.
- Propagation aux parents de l'élément qui a le focus dans MGUI.
- Corriger l'allocation existante de MGUI sur le chemin clavier (`UIFocusNavigationService.cs:252`).

## Decisions

1. **Interface optionnelle `IUIScreenCancelHandler`**, publique, dans `CasaEngine/Framework/UI/`, avec `bool HandleCancel()`. Pendant exact de `IUIScreenSubmitHandler` (O2). Une interface plutôt qu'une méthode virtuelle de `UIScreenBase` : un écran qui implémente `IUIScreen` directement peut l'avoir aussi, et aucun écran existant ne change.

2. **Ordre : l'élément qui a le focus d'abord, puis l'écran** (O1 (a)). L'appel se fait dans `CancelNotHandled`, donc après le bureau. Raisons :
   - c'est l'ordre des trois moteurs cités (objet sélectionné dans Unity, interface avant `_unhandled_input` dans Godot, natif avant Blueprint dans Common UI) ;
   - c'est déjà l'ordre de `cancel_command` : « An open combo box closes first » (`docs/engine/data-driven-screens.md`) ; une liste déroulante ouverte se ferme sans fermer le menu (`MGComboBox.cs:955`) ;
   - la protection des zones de texte (`IsKeptByAFocusedTextBox`) s'applique sans rien ajouter.

   `Submit` suit l'ordre inverse (écran d'abord, ADR-0410) parce que la boîte doit passer avant le bouton qui a le focus ; rien de tel n'est demandé pour `Cancel`. Un écran qui voudrait passer avant le focus resterait sans moyen : c'est l'option (b) de O1, non recommandée.

3. **Destinataire : l'écran rendu par `UIRoot.TopOfHighestLayer`** (O3 (a)), le dernier poussé de la couche la plus haute, comme pour `Submit`. Un panneau HUD poussé après un menu ne lui vole pas l'annulation ; une boîte modale au-dessus d'un menu la garde.

4. **Chemin piloté par données inchangé et exclusif** (O4 (a)). `ReportCancelToTopScreen` devient une méthode statique interne testable (`ReportCancelToTopScreen(ScreenStack)`, comme `HandleSubmitOrCancel`) :
   - si `ScreenStack.Top` est un `DataDrivenScreen` : `ReportCancel()`, comme aujourd'hui, et rien d'autre ;
   - sinon, si `TopOfHighestLayer` implémente `IUIScreenCancelHandler` : `HandleCancel()`.

   Le retour de `HandleCancel` ne déclenche aucun autre destinataire (O6) ; il est gardé pour la symétrie avec `HandleSubmit` et pour les tests. `UINavigationInput.CancelNotHandled` reste un `Action`, sans changement d'API.

5. **Saut des vidéos inchangé** : il reste le premier pas de `HandleSubmitOrCancel`, avant le bureau. Un appui qui fait sauter une vidéo est consommé et n'atteint pas l'écran en code.

6. **Boîte de dialogue** (O5 (a)) : `DialogueScreen` n'implémente pas l'interface et ignore `Cancel`, comme aujourd'hui (aucun traitement de `Cancel` dans le fichier ; un bouton de choix ne traite que `Submit`). En haut de la couche `Modal`, elle est le destinataire : un menu d'une couche plus basse ne reçoit pas l'annulation pendant que la boîte est montrée.

7. **Maintien et répétition** : `Cancel` ne répète jamais (`UINavigationInput.cs:432`) ; un appui tenu appelle `HandleCancel` une fois. Un écran qui se ferme dans `HandleCancel` découvre un autre écran : celui-ci ne reçoit rien tant que la touche n'est pas relâchée puis rappuyée (front seulement). Navigation suspendue par l'écran du dessus : rien ne part (`UINavigationInput.cs:189-199`), et un appui tenu pendant la suspension ne compte qu'après relâchement. Un écran qui ne doit pas agir pendant ses propres animations le vérifie lui-même, comme pour `HandleSubmit` (O9).

8. **Retrait pendant l'appel** : `HandleCancel` est appelé pendant `UINavigationInput.Update`, hors de la boucle de `ScreenStack.Update` (`UIRoot.RunFrame`, `UIRoot.cs:229-239`). Un écran peut s'y retirer de la pile ou en pousser un autre ; un seul écran est appelé par appui.

9. **Aucune allocation par appui** : le délégué `CancelNotHandled` est créé une fois dans le constructeur de `UIRoot` ; `TopOfHighestLayer` n'alloue pas ; le test de type sur une classe ne boxe pas. Prouvé par un test `AllocationWindow.Start()` comme `DialogueScreenContinueTests`.

## Risks / Trade-offs

- **Deux règles de destinataire** : `ScreenStack.Top` pour un écran piloté par données, la couche la plus haute pour un écran en code. Cas mêlé (écran en code dans `Menu`, écran piloté par données dans `HUD` poussé après) : l'écran piloté par données garde l'annulation. Choisi pour ne rien changer à l'existant (O4) ; documenté.
- **Touche partagée dans les démos** : Échap et Back sont aussi `App.Back`, lu par l'hôte dans les périphériques ; la démo quitterait en même temps qu'elle ferme le menu (O8).
- **Allocation existante de MGUI** sur le chemin clavier, hors de ce changement.
- **Projet sans mapping d'UI** : l'écran ne reçoit rien ; documenté.

## Migration Plan

Additif. Aucun écran existant n'implémente l'interface ; aucun format ne change. Retour arrière : retirer l'interface et la branche ajoutée de `ReportCancelToTopScreen`.

## Open Questions

| Réf | Question | Recommandation |
|---|---|---|
| O1 | Ordre : (a) élément qui a le focus, puis écran (dans `CancelNotHandled`) ; (b) écran d'abord, comme `Submit` ; (c) les deux, l'écran choisissant par une propriété | **(a)** : ordre des moteurs cités et de `cancel_command` ; une liste ouverte ou une zone de texte passe avant le menu. |
| O2 | Forme : (a) interface optionnelle `IUIScreenCancelHandler`, `bool HandleCancel()` ; (b) méthode virtuelle de `UIScreenBase` | **(a)** : symétrique d'ADR-0410, sans effet sur les écrans existants ni sur un `IUIScreen` qui ne dérive pas de `UIScreenBase`. |
| O3 | Destinataire : (a) dernier poussé de la couche la plus haute (`TopOfHighestLayer`) ; (b) `ScreenStack.Top` | **(a)** : même règle que `Submit` ; un HUD poussé après le menu ne prend pas l'annulation. |
| O4 | Chemin piloté par données : (a) inchangé et exclusif (`Top` piloté par données : `ReportCancel` seul) ; (b) unifier sur la couche la plus haute ; (c) `DataDrivenScreen` implémente l'interface | **(a)** : aucun changement de l'existant ; (b) ou (c) changent `cancel_command` et demandent leur propre décision. |
| O5 | Boîte de dialogue : (a) ignore `Cancel` (n'implémente pas l'interface), et le menu en dessous ne le reçoit pas ; (b) l'implémente (terminer la frappe, fermer) | **(a)** : comportement actuel ; (b) seulement sur un besoin exprimé. |
| O6 | `HandleCancel` rend faux : (a) l'appui s'arrête là ; (b) il passe à l'écran suivant de la pile | **(a)** : un seul destinataire, comme `Submit` ; (b) ferait fermer deux menus d'un appui si un écran se trompe. |
| O7 | Sans mapping d'UI : (a) non disponible, documenté ; (b) crochet dans MGUI | **(a)**, comme O3 d'ADR-0410. |
| O8 | Démo : Échap et Back sont `Cancel` et `App.Back` (retour à l'écran principal, lu dans les périphériques par `DemosGame`) : (a) la démo montre `Cancel` avec le bouton B, Échap quittant toujours la démo, documenté ; (b) l'hôte ignore `App.Back` quand l'UI a consommé une annulation (nouvelle requête du moteur) ; (c) ajouter une touche clavier à `Cancel` dans `demos-ui-input` | **(a)** : aucun mapping partagé ni l'hôte ne change ; (c) si la recette doit se faire au clavier, avec une touche que l'auteur choisit (elle s'applique à toutes les démos). |
| O9 | Appui pendant une animation propre de l'écran : (a) l'écran le vérifie lui-même (ou suspend sa navigation) ; (b) le moteur filtre | **(a)**, comme `HandleSubmit`. |
