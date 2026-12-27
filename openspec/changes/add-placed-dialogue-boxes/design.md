# Design

## Règle

« **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. »

## Context

Ce qui existe et sert tel quel :

- **La boîte** (`DialogueScreen`) : frappe en caractères par seconde, `speed`, `pause` et `space` dans le texte, choix, animations d'ouverture et de fermeture, aspect remplaçable par le projet (`DialogueScreenAsset`). Elle montre la ligne et les choix d'un `IDialoguePresenter`.
- **La résolution de référence** (ADR-0079, ADR-0447) : un projet avec `ScaleUI` dessine ses écrans à un facteur entier. L'éditeur n'en a pas (`GameManager.DesignResolutionOf`).
- **La pile d'écrans** : `IUIScreen` distingue déjà `IsModal` (gèle les écrans du dessous) et `BlocksViewsBelow` (bloque le jeu). La pile ne lit que le second, pour les deux usages (`ScreenStack.cs:61`, `:83`, `:336`). Aucun écran du moteur ne leur donne deux valeurs différentes.
- **Le HUD** : un écran `.uiscreen` lié à un modèle de vue (ADR-0038) montre déjà un compteur hors d'une réplique. Rien n'est à ajouter pour lui.
- **Le texte localisé** : un `.dialogue` garde ses lignes par identifiant (`DialogueAsset.TryGetLineText`). Il n'existe pas d'autre système de localisation.
- **Les cutscenes** : contrôle au départ, arrêt par jeton, `WaitSignal`, aperçu qui rejoue depuis le début (ADR-0138).

ADR-0446 avait laissé la boîte non modale hors de son périmètre.

## Sources

| Moteur | Place | Plusieurs panneaux et touches | Valeur dans un texte |
|---|---|---|---|
| Unity | [`CanvasScaler`](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-CanvasScaler.html) : l'interface est écrite pour une résolution de référence, puis mise à l'échelle | [Input System et UI](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.8/manual/UISupport.html) : rien n'empêche seul une touche lue par l'interface de l'être aussi par le jeu ; le jeu change de mode | [Variables persistantes](https://docs.unity3d.com/Packages/com.unity.localization@1.4/manual/Smart/Persistent-Variables-Source.html) : valeurs nommées ; le texte se met à jour quand elles changent |
| Unreal | [`CanvasPanelSlot`](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/CanvasPanelSlot) : position et taille | [CommonUI](https://dev.epicgames.com/documentation/en-us/unreal-engine/input-fundamentals-for-commonui-in-unreal-engine) : les touches vont au panneau actif le plus haut, puis reviennent au précédent ; chaque panneau dit si le jeu reçoit encore les entrées (*) | [Liaison de propriété](https://dev.epicgames.com/documentation/en-us/unreal-engine/property-binding-for-umg-in-unreal-engine) ; [`FText::Format`](https://docs.unrealengine.com/5.3/en-US/API/Runtime/Core/Internationalization/FText/Format/2/), arguments nommés (*) ; [`AsTimespan`](https://docs.unrealengine.com/5.2/en-US/API/Runtime/Core/Internationalization/FText/AsTimespan/), minutes et secondes (*) |
| Godot | [Taille de base](https://docs.godotengine.org/en/stable/tutorials/rendering/multiple_resolutions.html) du projet, mise à l'échelle | [`InputEvent`](https://docs.godotengine.org/en/stable/tutorials/inputs/inputevent.html) : l'interface passe d'abord ; `accept_event()` cache l'entrée au jeu | [`RichTextLabel`](https://docs.godotengine.org/en/stable/classes/class_richtextlabel.html) : le nombre de caractères visibles est séparé du texte |

(*) Lu dans un résumé de recherche, page non ouverte. Pour la frappe en deux temps, voir aussi le [Line Presenter](https://docs.yarnspinner.dev/components/dialogue-view/line-presenter) de Yarn Spinner.

Retenu : le rectangle de référence des trois moteurs, la règle de touches de CommonUI, l'entrée consommée de Godot, les valeurs nommées d'Unity.

## Décisions

**D1. Un rectangle.** `DialogueScreen.Placement` (`Rectangle?`, null par défaut) est en pixels de la résolution de référence, depuis le coin haut gauche de la vue, comme les écrans `.uiscreen`. Il est multiplié par le facteur de l'interface ; sans `ScaleUI`, ce facteur vaut 1. La boîte a exactement cette largeur et cette hauteur, et reste entière à l'écran. Un texte trop haut fait grandir la boîte en hauteur, avec un seul avertissement : rien n'est coupé. Donner un rectangle et un ancrage est refusé par une exception.

**D2. Deux indicateurs, chacun son sens.** La pile gèle les écrans placés sous un écran `IsModal`. Seul `BlocksViewsBelow` bloque le jeu. C'est ce que dit déjà la documentation de `IUIScreen`. Les écrans existants ne changent pas, car leurs deux valeurs sont égales. `DialogueScreen` reçoit :

- `Modal` (vrai par défaut : comme aujourd'hui) ;
- `BlocksPlayer` (vrai par défaut), qui ne compte que pour une boîte non modale.

Un écran modal ouvert au-dessus, comme un menu de pause, gèle toujours toutes les boîtes.

**D3. Une seule boîte reçoit les touches.** `ReceivesInput` (vrai par défaut) dit si une boîte les attend. La pile saute les écrans qui n'attendent pas de touches ; sinon, ses règles restent celles d'aujourd'hui.

- La dernière boîte **ouverte** qui attend les touches les reçoit. Une nouvelle ligne dans une boîte déjà ouverte ne change pas cet ordre. Fermer la boîte, ou cesser d'attendre, rend les touches à la précédente.
- La suspension pendant une animation, les directions, Submit et la règle « seul l'écran du sommet agit » de `DataDrivenScreen` suivent l'écran qui reçoit les touches. Une boîte qui s'anime sans les attendre ne suspend rien.
- Une boîte qui montre des choix attend toujours les touches. Elle prend le focus sur le premier choix et le rend à la fermeture.
- Une boîte sans choix qui reçoit les touches ne laisse passer aucune direction vers les choix d'une autre.
- La souris agit sur ce qu'elle désigne, dans une boîte qui attend les touches.

**D4. Le joueur.** Avec `BlocksPlayer`, une boîte non modale coupe le clavier, la souris **et la manette** du jeu, au niveau de `PlayerInput`. Sans lui, le joueur garde tout. Mais la touche ou le bouton qui a fait avancer une boîte non modale est caché au jeu jusqu'à son relâchement : sinon « continuer » ferait aussi sauter le personnage, car le jeu lit les entrées après l'interface. `ExitOnInput` ne la voit pas non plus.

**D5. Les valeurs.** La balise est `[value=nom format=number|time digits=n/]`.

```text
Il reste [value=clock format=time/] et [value=charges digits=2/] charges.
```

- `number` (par défaut) : entier arrondi, aligné à droite. `time` : secondes entières écoulées, `mm:ss` ; une valeur négative donne `00:00`.
- `digits` réserve la place : des chiffres pour `number`, des minutes pour `time` (2 par défaut). La largeur réservée est celle du chiffre le plus large de la police, donc la boîte et les retours à la ligne ne bougent pas. Le signe moins prend une place.
- Sans `digits`, `number` réserve la largeur de la valeur au début de la ligne.
- Une valeur plus large que sa place est montrée entière : la place grandit une fois, sans rétrécir ensuite. Si `digits` était donné, un avertissement est écrit.
- La frappe compte une valeur comme un seul caractère : un changement ne la relance pas et ne la décale pas.
- Un nom inconnu montre ce nom, avec un avertissement. Un format ou un `digits` invalide est refusé comme un `speed` invalide.
- Les valeurs sont relues à chaque mise à jour. Si le texte affiché ne change pas, rien n'est alloué ni remis en page.
- Une variable Yarn `{$x}` reste fixée au début de la ligne : c'est l'autre besoin.

Yarn avale l'espace qui suit une balise fermée sur elle-même, même avec un traitement enregistré pour elle (essai du 2026-12-27, version 3.2.1). Le lecteur du moteur rend cet espace pour `value` : l'auteur n'a pas à écrire `trimwhitespace=false`.

**D6. `World.DialogueBoxes`.** Les boîtes d'une scène appartiennent au monde et se ferment avec lui.

```csharp
world.DialogueBoxes.Values.Set("clock", secondsLeft);          // each update

DialogueScreen box = world.DialogueBoxes.Show("left", "Il reste [value=clock format=time/].",
    new DialogueBoxOptions { Placement = new Rectangle(8, 8, 140, 48), BlocksPlayer = false });
world.DialogueBoxes.Close("left");
```

- `Show` ouvre la boîte sur la vue de jeu active, ou montre la ligne suivante si ce nom est déjà ouvert. Des options données à une boîte ouverte s'appliquent.
- Les options sont : `Placement` ou `Anchor`, `ReceivesInput`, `BlocksPlayer`, `CharactersPerSecond`. Le reste se règle sur la boîte rendue. L'événement `Opening` passe avant l'affichage, y compris pour une cutscene : le jeu y pose sa police et ses animations.
- Une boîte ouverte ici n'est jamais modale. Chacune a son `DialogueService`, qu'un `YarnDialogueRunner` peut recevoir.
- `Values` est une classe simple : `Set(string, double)` et `Remove`. Pas d'interface de fournisseur : personne n'en a besoin.
- Un `DialogueScreen` ouvert à la main, comme aujourd'hui, reçoit ses valeurs par une propriété `Values`.

`DialogueService` reste indépendant du monde (note d'ADR-0022) : seules les boîtes y sont attachées.

**D7. Deux actions de cutscene.**

```json
{ "type": "ShowDialogue", "box": "left", "text": "Il reste [value=clock format=time/].",
  "x": 8, "y": 8, "width": 140, "height": 48, "accepts_input": false, "blocks_player": false },
{ "type": "ShowDialogue", "box": "right", "dialogue": "bridge", "line": "line:hurry" },
{ "type": "CloseDialogue", "box": "left" }
```

- Le texte est `text`, ou `dialogue` et `line`, jamais les deux. Les quatre champs de place vont ensemble ; sans eux, la place est celle d'aujourd'hui.
- `accepts_input` (vrai par défaut) : la première pression montre la ligne entière, la suivante termine l'action. À faux, l'action se termine aussitôt, et `At` règle la suite.
- `blocks_player` (vrai par défaut) vaut tant que la boîte est ouverte. `characters_per_second` vaut 0 par défaut : ligne entière d'un coup.
- La boîte reste après l'action, sans attendre de touche, jusqu'à `CloseDialogue`, une nouvelle ligne au même nom, ou la fin de la lecture. Arrêt et échec ferment aussi les boîtes ouvertes par cette lecture, et elles seules.
- Une lecture ne prend pas une boîte ouverte par un script ou par une autre lecture : elle échoue avec un message.
- Les deux actions marchent sur l'horloge du monde et sur une horloge pilotée. Comme `WaitSignal`, la fin dépend d'un événement extérieur. La frappe suit le temps de l'interface.
- Fermer une boîte absente ne fait rien, avec un avertissement.

**D8. Éditeur et aperçu.** Les deux actions entrent dans le catalogue, l'Inspector, le résumé et la validation. Sur la frise, un `ShowDialogue` qui attend est une barre : durée de la frappe plus une seconde, puis durée mesurée. Les autres sont des repères.

L'aperçu dessine la vraie boîte, à la résolution de référence du projet, qu'il donne à sa vue. En lecture, il attend un bouton `Continue`, comme pour un signal. Quand la tête de lecture se déplace, l'aperçu continue seul à la fin de la barre : sans cela, rien ne serait visible après la première réplique. La ligne est alors montrée entière. Une valeur sans fournisseur montre son nom.

**D9. Compatibilité.**

- `.cutscene` : version 2 conservée, valeurs par défaut non écrites. Un moteur plus ancien refuse les deux types d'action.
- `.dialogue`, `.uiscreen`, fichier de projet : inchangés. Une balise `value` était ignorée ; elle est maintenant montrée.
- Sauvegardes : inchangées. Les boîtes ouvertes ne sont pas sauvées, comme aujourd'hui.

## Écarté

- **Une seconde classe de boîte** : deux aspects et deux frappes à tenir.
- **Un champ « modale » dans l'action** : `blocks_player` suffit ; geler les autres écrans est justement ce qu'on veut éviter.
- **Remplacer toute la ligne quand la valeur change** : la frappe repartirait et le texte bougerait.
- **Des chiffres de largeur fixe demandés à la police** : le jeu devrait changer sa police.
- **Des ancres et des pourcentages** : le rectangle de référence suffit au besoin.

## Risques

- **Entrées** (D3, D4) : c'est la partie la plus sensible. Les tests actuels de la pile et du routeur doivent passer sans changement.
- **Retour à la ligne** : une ligne coupée entre une valeur et son espace réservé serait laide. La tâche 1.6 la teste avec une police proportionnelle.
- **Focus** : MGUI ne donne pas le focus à une nouvelle fenêtre quand une autre l'a. La tâche 1.3 le donne explicitement.
- **Une image de retard** : une valeur donnée pendant la mise à jour du monde se voit à l'image suivante, car l'interface passe avant.
- **Fusions** : `feat/visual-effect-beam` et `feat/effect-captures` modifient aussi `CutsceneDirector.cs`, la fabrique d'actions et la session d'aperçu.
- **Archivage** : la spec `ui-screen-input-policy` parle de « l'écran du sommet ». Ce changement la précise ; les deux deltas sont à réunir à l'archivage.

## Points ouverts

Choix visibles par un joueur ou un créateur, à trancher avant le code :

1. **Manette sous les écrans modaux existants.** Aujourd'hui, elle dirige encore le joueur sous un menu ou une boîte modale. Recommandé : ne rien changer ici et en décider à part, car des jeux peuvent en dépendre.
2. **Texte trop haut pour son rectangle.** Recommandé : la boîte grandit, avec un avertissement.
3. **Boîte après son action.** Recommandé : elle reste jusqu'à `CloseDialogue`.
4. **Texte de l'action.** Recommandé : texte direct ou ligne d'un `.dialogue`, au choix.
5. **Valeur plus large que sa place.** Recommandé : la montrer entière, quitte à bouger une fois.
6. **Temps.** Recommandé : secondes entières écoulées, jamais sous `00:00`. Un décompte de 9,9 s montre donc `00:09`.
7. **Tête de lecture après une réplique qui attend.** Recommandé : l'aperçu continue seul quand on la déplace, et attend `Continue` en lecture.
