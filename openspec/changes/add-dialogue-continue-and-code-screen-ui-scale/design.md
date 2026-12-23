# Design

## Context

Voir `proposal.md` (Why, avec les faits vérifiés à `main` = `59e3f0065`) et les deux deltas de `specs/`.

Rappel des points d'appui :

- **Entrée de l'UI.** `UIRoot.RunFrame` met le bureau à jour, puis `UINavigationInput` (seulement avec un `UIInputMapping`), puis les bornes et les écrans (`CasaEngine/Framework/UI/UIRoot.cs:177-200`). `UINavigationInput` envoie `Submit` et `Cancel` au crochet `SubmitOrCancelPressed` avant le bureau (`UINavigationInput.cs:280-283`) ; `UIRoot` y branche le saut des vidéos de l'écran du dessus (`UIRoot.cs:107`, `:127-128`). Le report d'un `Cancel` non consommé ne vise que `DataDrivenScreen` (`UIRoot.cs:111-117`).
- **Boîte.** `DialogueScreen` (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:36`, scellée) : `CompleteReveal` (`:223`), `RevealCompleted` (`:220`), `Close` (`:388-403`), `IsOpening`/`IsClosing`, `IsNavigationSuspended` (`:381`), modale (`:405-406`). L'action de fermeture du constructeur est appelée à la fin de l'animation (`:388-403`) ou par la fenêtre (`:429`) : c'est le seul signal de fin, et il appartient au créateur de la boîte, pas à un abonné.
- **Entrée de jeu sous un écran modal.** Voir la chaîne `InputRouter` → `InputComponent` de la proposition : au runtime du jeu, une vue modale non enregistrée rend un clavier vide au jeu. Ce chemin est déduit du code, non instrumenté (tâche 1.1).
- **Échelle.** `DataDrivenScreen.PrepareDesignScale` / `ApplyDesignScale` / `ApplyFill` (`DataDrivenScreen.cs:935-1020`) ; source unique de la résolution de conception : `UIScreenActionContext.DesignResolution` (`UIScreenActionContext.cs:53`, rempli par `GameManager.cs:460`, `:482-483`). `XamlUIScreenBase.OnScreenBoundsChanged` (`XamlUIScreenBase.cs:157`) est le point de rappel existant. `UIRoot` ne connaît pas la résolution de conception (constructeur `UIRoot.cs:87-109`).

## Comment font les moteurs modernes

Connaissance générale, non relue dans une documentation citée ; à confirmer avant les ADR (tâche 1.2).

- **Continuer un dialogue.** Yarn Spinner pour Unity : la vue de ligne reçoit une demande d'avance de l'utilisateur ; un premier appui termine l'effet machine à écrire, le suivant signale la fin de la ligne au runner, qui passe à la suite ; l'entrée est une action du système d'entrée ou un bouton « continuer » de la vue. Dialogue Manager pour Godot : la bulle d'exemple a une propriété d'action d'avance (par défaut `ui_accept`), termine la frappe puis demande la ligne suivante, et le gestionnaire signale la fin du dialogue. Unity UI : `Submit` de l'`EventSystem`. Unreal CommonUI : action d'UI de confirmation, consommée par le widget actif.
- **Échelle de l'UI.** Unity : `CanvasScaler` en « Scale With Screen Size » ou « Constant Pixel Size » à facteur, appliqué à tout le canvas, recalculé au changement de taille. Unreal : règle d'échelle DPI de UMG (courbe sur la taille de l'écran), appliquée à tous les widgets. Godot : `content_scale_factor` et mode stretch de la fenêtre, appliqués à tous les `Control`. Dans les trois, l'échelle appartient au canvas ou à la fenêtre, pas à un type d'écran.

## Goals / Non-Goals

**Goals**

- Un jeu avance, termine et ferme la boîte sans lire les périphériques et sans la rendre non modale.
- Tout écran de l'UI peut suivre la même échelle de conception que les écrans pilotés par données, recalculée au changement de taille.
- Aucune allocation par image (`UIRoot.RunFrame`, `ScreenStack`, `DialogueScreen.Update`, crochet de `Submit`).
- Aucun format d'asset changé ; changements d'API additifs.

**Non-Goals**

- Échelle non entière (courbe DPI, `UIScaler`) : `UIRoot.UIScale` reste tel quel.
- Mise à l'échelle de tout le bureau MGUI (transformation globale), sauf si O4 la retient.
- Ouvrir l'entrée de jeu sous un écran modal (chemin `InputRouter`) : c'est le contrat de la modalité.
- Plusieurs boîtes ouvertes ; choix pilotés au clavier autrement que par la navigation existante.

## Options comparées pour « continuer »

| | (a) Boîte non modale en option | (b) Action d'UI « continuer » de la boîte |
|---|---|---|
| Principe | `IsModal` réglable ; le jeu garde l'entrée et appelle `CompleteReveal` / `Close` | La boîte consomme `Submit` du mapping d'UI : frappe terminée, puis demande de suite ou fermeture ; événement de fermeture |
| Qui lit l'entrée | Le jeu, par son mapping de jeu | L'UI, par le mapping d'UI (déjà lu, `UINavigationInput.cs:15-18`) |
| Code moteur | Petit : un `init` sur `IsModal` ; `BlocksViewsBelow` suit (`UIScreenBase.cs:21`) | Moyen : crochet dans `UIRoot` (comme les vidéos), méthode de la boîte, événements |
| Effets de bord | La boîte non modale laisse aussi passer la souris et la navigation aux écrans sous elle ; un menu dessous pourrait réagir ; la vue cesse d'être la cible modale | Aucun pour les vues ; les choix gardent la navigation |
| Sans mapping d'UI | Fonctionne | Ne fonctionne pas sans crochet MGUI (O3) |
| Moteurs modernes | Bulle de monde de jeu d'action, rare pour une boîte de dialogue | Modèle de Yarn Spinner, de Dialogue Manager, de `Submit` / `ui_accept` |
| Règle du projet « pas de lecture des périphériques » | Respectée, mais le jeu réécrit la règle « terminer, puis continuer » | Respectée, règle portée par le moteur |

**Évaluation honnête.** (b) est le modèle des moteurs modernes et retire au jeu une règle générique (terminer la frappe au premier appui, continuer au second). (a) est plus petit et plus général (une bulle de monde qui n'arrête pas le jeu), mais ne résout le manque mesuré que si le jeu veut piloter lui-même ; il change aussi la circulation de la souris et de la navigation. Le projet demandeur recommandait d'abord (a) (« changement additif, le jeu garde sa règle d'entrée ») ; l'orchestrateur recommande (b). Les deux ne s'excluent pas.

**Recommandation : (b), et (a) en option** seulement si un besoin non modal est confirmé (O2). Limite de (b) à dire à l'auteur : si le jeu a une règle propre (par exemple la touche de jeu « confirmer » liée différemment de `Submit` du mapping d'UI), il doit lier les mêmes touches dans le mapping d'UI.

## Decisions

1. **(b) par le crochet existant de `UIRoot` (ADR-0364).** `UIRoot.SubmitOrCancelPressed` devient : vidéos de l'écran du dessus d'abord (comportement actuel), puis, pour un `Submit`, l'écran du dessus s'il accepte « continuer » (interface optionnelle lue par `UIRoot`, comme `IUIScreenInputPolicy`, ADR-0349). Le crochet ne sait pas aujourd'hui si l'action est `Submit` ou `Cancel` (`Func<bool>`, `UINavigationInput.cs:126`) : il faut l'action en paramètre, par une surcharge additive (O6). *Alternative :* lire l'action dans `DialogueScreen.Update` depuis le mapping. *Rejetée :* doublerait la lecture des liaisons, et l'appui irait aussi au bureau.
2. **Règle de la boîte.** Frappe en cours → `CompleteReveal` ; ligne entière → `ContinueRequested` si un abonné existe, sinon `Close()` ; choix affichés, animation, consommation désactivée → non consommé. Un appui ne fait qu'une chose (pas de fermeture au même appui que la fin de frappe).
3. **Signal de fermeture.** `Closed`, levé une fois à la fin effective (après l'animation), en plus de l'action du constructeur, qui reste.
4. **Liaison Yarn (O5).** Aide qui abonne `ContinueRequested` à `YarnDialogueRunner.Continue` et ferme la boîte quand le runner s'arrête ; pas de dépendance de `DialogueScreen` vers Yarn.
5. **Échelle de conception portée par la vue (ADR-0365).** `UIRoot` reçoit la résolution de conception du jeu (même source que `GameManager.DesignResolutionOf`) et calcule `DesignScale` sur ses bornes dans `RunFrame`, avant `NotifyScreenBounds` ; `XamlUIScreenBase` expose le facteur et un rappel de changement ; un écran choisit de le suivre (O1). `DataDrivenScreen` lit le même facteur, comportement inchangé (tests existants comme garde). *Alternative :* `EffectiveDpiScale` ou transformation de tout le bureau (modèle Godot / Unity). *Non retenue d'emblée :* effet sur le dessin de MGUI non lu, et changerait tous les écrans existants (O4).
6. **Boîte en pixels de conception.** Bornes (320 / 720), marge, placement sans ancrage et pivot en pixels de conception ; échelle dessinée = facteur × échelle du balisage ; la projection d'un point (pixels du bureau) est divisée par l'échelle dessinée pour le placement, comme le fait déjà `_baseScale` (`DialogueScreen.cs:689-727`, `:783`).

## Risks / Trade-offs

- **Rupture de comportement de la boîte** : un jeu qui lit déjà `Submit` (ou les mêmes touches) en plus de la boîte ferait deux actions par appui ; d'où O1 (défaut du réglage).
- **Sans mapping d'UI**, (b) ne marche pas : MGUI garde `Submit` pour sa navigation (`MGDesktop.cs:640-651`). La démo des démos n'a pas de mapping (constat de 8.1 du changement précédent).
- **Cause exacte du clavier vide** déduite, non instrumentée : si une autre cause existe, (a) pourrait ne pas suffire non plus ; tâche 1.1 la mesure.
- **Écrans existants** : appliquer l'échelle à tous les `XamlUIScreenBase` d'un projet `ScaleUI` changerait les écrans de démo et de `RPGDemo` ; d'où le choix par écran.
- **Fenêtre placée par alignement** sous échelle : refusée par `DataDrivenScreen` (`DataDrivenScreen.cs:948-951`) ; même règle pour un écran de code qui suit l'échelle (O7).

## Migration Plan

Aucune migration de données. API additives ; le défaut de `ContinueOnSubmit` (O1) décide si un projet existant voit un changement. Retour arrière : désactiver le réglage, ne pas suivre l'échelle.

## Open Questions

| Réf | Question | Recommandation |
|---|---|---|
| O1 | Défaut de la consommation de `Submit` par la boîte : (a) activée par défaut (modèle moderne, mais un jeu qui lisait déjà ces touches change) ; (b) désactivée par défaut, le jeu l'active | **(a)** : aucun jeu ne peut lire l'entrée de jeu sous la boîte modale aujourd'hui (proposition), seul un appui sur le bouton de fermeture ou les choix passait ; à confirmer par la recherche 1.1 dans les démos et `RPGDemo`. |
| O2 | Boîte non modale en option (a) : besoin confirmé ? | **Hors périmètre tant qu'aucun besoin n'est exprimé** ; si oui, `IsModal` en `init`, vrai par défaut (spec « Boîte non modale en option », tâche 3.2). |
| O3 | Projet sans mapping d'UI : (a) « continuer » non disponible, documenté ; (b) crochet `Submit` dans MGUI (plan du sous-module) | **(a)** : le mapping d'UI est la voie du moteur (ADR-0080) ; (b) plus tard si un besoin existe. |
| O4 | Où porter l'échelle : (a) facteur donné à chaque écran, appliqué par l'écran à sa fenêtre (`MGWindow.Scale`, comme `DataDrivenScreen`) ; (b) échelle globale du bureau (`EffectiveDpiScale` ou transformation), comme le canvas d'Unity ou `content_scale_factor` de Godot | **(a)** pour ce changement : mécanisme déjà prouvé (ADR-0079) ; (b) demande de lire l'effet de `EffectiveDpiScale` sur le dessin et changerait tout écran : à étudier à part. |
| O5 | Aide de liaison avec `YarnDialogueRunner` : (a) dans ce changement ; (b) plus tard | **(a)** si petite (abonnement et arrêt) ; sinon (b). |
| O6 | Crochet `SubmitOrCancelPressed` (`Func<bool>`) : (a) ajouter une variante qui reçoit l'action (`Func<InputAction, bool>`), l'ancienne gardée ; (b) changer la signature (rupture d'API publique) | **(a)**. |
| O7 | Écran de code qui suit l'échelle : (a) choix par écran (propriété virtuelle, faux par défaut ; vrai pour `DialogueScreen`) ; (b) tout `XamlUIScreenBase` d'un projet `ScaleUI` | **(a)** : pas de changement silencieux des écrans existants ; une fenêtre placée par alignement est refusée comme pour `DataDrivenScreen`. |
| O8 | Échelle du balisage de remplacement de la boîte : (a) multipliée par le facteur (spec « Échelle du balisage de remplacement ») ; (b) remplacée par le facteur | **(a)** : le balisage garde son sens actuel. |
| O9 | Un appui pendant l'ouverture animée : (a) ignoré (navigation suspendue, comportement actuel) ; (b) retenu et appliqué à la fin de l'ouverture | **(a)** : ce que font les moteurs cités ; (b) demanderait une file d'entrée. |

## Réponses de l'auteur (2026-12-23)

Changement approuvé et lancé avec toutes les recommandations (décision consignée par le projet demandeur) :

- **O1** (a) : la boîte consomme `Submit` par défaut (`ContinueOnSubmit` vrai) : terminer la frappe, puis demander la suite ou fermer, `Closed` levé.
- **O2** : boîte non modale hors périmètre ; la tâche 3.2 est retirée.
- **O3** (a) : sans mapping d'UI, la boîte n'avance pas d'elle-même ; documenté.
- **O4** (a) : échelle portée par chaque écran, sur l'échelle de sa fenêtre.
- **O5** (a) : aide de liaison avec `YarnDialogueRunner` dans ce changement.
- **O6** (a) : variante du crochet qui reçoit l'action, l'ancienne gardée.
- **O7** (a) : choix par écran, désactivé par défaut, activé pour la boîte de dialogue.
- **O8** (a) : échelle du balisage multipliée par le facteur.
- **O9** (a) : un appui pendant l'ouverture animée est ignoré.
