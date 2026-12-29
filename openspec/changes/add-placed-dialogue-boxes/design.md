# Design

## Règle

« **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. »

## Context

Ce qui existe et sert tel quel :

- **La boîte** (`DialogueScreen`) : frappe en caractères par seconde, `speed`, `pause` et `space` dans le texte, choix, animations d'ouverture et de fermeture, aspect remplaçable par le projet (`DialogueScreenAsset`). Elle montre la ligne et les choix d'un `IDialoguePresenter`.
- **La résolution de référence** (ADR-0079, ADR-0447) : un projet avec `ScaleUI` dessine ses écrans à un facteur entier. L'éditeur n'en a pas (`GameManager.DesignResolutionOf`).
- **La pile d'écrans** : un écran dont `BlocksViewsBelow` est vrai gèle ceux du dessous (`ScreenStack.cs:336`) et coupe le clavier et la souris du jeu lancé, car la vue n'a plus de source d'entrée (`InputRouter.cs:392`, `docs/engine/input.md`, D11).
- **Les touches de l'interface** : Submit va à l'écran de la plus haute couche (`UIRoot.TopOfHighestLayer`) ; les directions et la suspension suivent l'écran du sommet (`ScreenStack.Top`).
- **Le texte de MGUI** : `[space=n]` ajoute un espace fixe, mis en page comme une image. Une ligne peut se couper après lui (`MGTextLine.cs:391`).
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

Pour des chiffres qui ne bougent pas, TextMeshPro a [`<mspace>` et `<nobr>`](https://docs.unity3d.com/Packages/com.unity.textmeshpro@4.0/manual/RichTextSupportedTags.html) : chasse fixe et segment insécable. Le CSS a [`tabular-nums`](https://developer.mozilla.org/en-US/docs/Web/CSS/font-variant-numeric) : des chiffres de même largeur.

(*) Lu dans un résumé de recherche, page non ouverte. Pour la frappe en deux temps, voir aussi le [Line Presenter](https://docs.yarnspinner.dev/components/dialogue-view/line-presenter) de Yarn Spinner.

Retenu : le rectangle de référence des trois moteurs, la règle de touches de CommonUI, l'entrée consommée de Godot, les valeurs nommées et le segment insécable d'Unity.

## Décisions

**D1. Un rectangle.** `DialogueScreen.Placement` (`Rectangle?`, null par défaut) est en pixels de la résolution de référence, depuis le coin haut gauche de la vue, comme les écrans `.uiscreen`. Il est multiplié par le facteur de l'interface ; sans `ScaleUI`, ce facteur vaut 1. La boîte a exactement cette largeur et cette hauteur, et reste entière à l'écran. Un texte trop haut fait grandir la boîte en hauteur, avec un seul avertissement : rien n'est coupé. Donner un rectangle et un ancrage est refusé par une exception.

**D2. Une boîte non modale.** `DialogueScreen.Modal` est vrai par défaut : la boîte se comporte comme aujourd'hui. À faux, `IsModal` et `BlocksViewsBelow` sont faux tous les deux : la boîte ne gèle aucun écran et ne coupe aucune source d'entrée. Le sens des deux indicateurs ne change pas. Un écran modal ouvert au-dessus, comme un menu de pause, gèle toujours toutes les boîtes.

**D3. Un seul écran reçoit les touches.** `AcceptsInput` (vrai par défaut) dit si une boîte les attend. La pile cherche le receveur parmi les écrans **non gelés** qui attendent des touches. Submit suit le même écran que les autres touches : celui qui a le focus.

- **Boîte modale** : la règle d'ADR-0446 ne change pas. La boîte au sommet de la plus haute couche reçoit Submit, même avec un HUD poussé après elle.
- **Boîte non modale** : la pile part du sommet et s'arrête au premier écran qui a le focus ou qui agit sur Submit sans lui (`IUIScreenSubmitHandler`). Un menu non modal ouvert au-dessus d'une boîte reçoit donc Submit et les directions quand il a le focus. Il n'a pas besoin d'être modal.
- **Aucune pression perdue** : un écran sans focus qui n'agit pas sur Submit, comme un HUD, laisse la pression à la boîte du dessous. Des choix montrés plus tard sous un tel HUD prennent le focus.
- Un menu de pause reçoit Submit, même si sa couche est plus basse que celle de la boîte qu'il gèle.
- Entre deux boîtes, la dernière **ouverte** qui attend les touches les reçoit. Une nouvelle ligne dans une boîte ouverte ne change pas cet ordre. Fermer la boîte, ou cesser d'attendre, rend les touches à la précédente.
- La suspension pendant une animation, les directions et la règle « seul l'écran du sommet agit » de `DataDrivenScreen` suivent le sommet de ces mêmes écrans.
- La suspension de Submit suit l'écran qui reçoit Submit. Une boîte qui s'ouvre ou se ferme ne laisse valider aucun choix, avec ou sans HUD au-dessus. Un HUD sans focus qui suspend la navigation ne bloque pas Submit pour la boîte du dessous. Un menu ordinaire attend toujours l'écran du dessus (ADR-0081).
- Limite de MGUI : un élément retiré de sa fenêtre sans être caché garde le focus, donc son écran garde Submit. Le guide dit de le cacher d'abord.
- Limite : un HUD dont un bouton a le focus garde Submit. MGUI donne le focus à un bouton seul dès la première touche. Le guide dit de mettre `AcceptsInput` à faux sur un tel HUD.
- Une boîte qui montre des choix attend toujours les touches. Elle prend le focus sur le premier choix et le rend à la fermeture.
- Une boîte non modale sans choix ne laisse passer aucune direction vers les choix d'une autre.
- La souris agit sur ce qu'elle désigne, dans une boîte qui attend les touches.

`AcceptsInput` dit **quel** écran reçoit les touches. `ContinueOnSubmit`, qui existe déjà, dit ce que la boîte fait de Submit une fois reçu. Le nouveau membre d'`IUIScreenInputPolicy`, interface publique, a une valeur par défaut : vrai.

**D4. Le joueur.** `BlocksPlayer` (vrai par défaut) ne compte que pour une boîte non modale. C'est un état séparé : `IUIViewRuntime.BlocksPlayer`, faux par défaut, vrai tant qu'une telle boîte est ouverte dans la vue. `PlayerInput` le lit pour le clavier, la souris et la manette du joueur de cette vue.

- `ExitOnInput` lit les appareils, pas `PlayerInput` : le joueur peut donc toujours passer la cutscene, au clavier comme à la manette, dans le jeu comme dans l'éditeur.
- **Des choix bloquent toujours le joueur**, quel que soit `BlocksPlayer`. Sinon le stick déplacerait à la fois le focus et le personnage.
- **La pression utilisée par une boîte non modale est cachée au jeu**, qu'elle avance une ligne ou valide un choix. Le filtre est dans `InputComponent.UpdateManagers`, avant les gestionnaires, comme `WithoutHeldDebugKeys` : `PlayerInput`, les mappings et `ExitOnInput` ne la voient pas.
- **Une pression que rien n'utilise reste au jeu** : boîte qui s'ouvre ou se ferme, boîte à `ContinueOnSubmit` faux, élément qui ne réagit pas. La pression est cachée après son usage, pas avant.
- **Une boîte qui se ferme garde les touches jusqu'à la fin de son animation**, comme une boîte modale (ADR-0449). Une pression faite à ce moment n'avance pas la boîte du dessous : le joueur qui presse deux fois ne saute pas une réplique qu'il n'a pas lue.
- Le filtre suit le relâchement sur l'appareil réel. Il ne dépend ni de la boîte, ni de la vue, ni du monde : fermer l'un d'eux ne fait pas réapparaître une touche tenue. Une fenêtre sans focus lit le clavier comme relâché, comme aujourd'hui.
- La souris n'est pas filtrée : elle n'avance pas une ligne, et un bouton agit au relâchement.

Si `ExitOnInput` et Submit ont la même touche, la pression fait avancer la boîte et ne passe pas la cutscene.

**D5. Les valeurs.** La balise est `[value=nom format=number|time digits=n/]`.

```text
Il reste [value=clock format=time/] et [value=charges digits=2/] charges.
```

- `number` (par défaut) : entier arrondi, aligné à droite. `time` : secondes entières écoulées, `mm:ss` ; une valeur négative donne `00:00`. Un décompte montre donc `00:00` pendant sa dernière seconde : le guide le dit.
- `digits` réserve la place : des chiffres pour `number`, des minutes pour `time` (2 par défaut). La largeur est celle du chiffre le plus large de la police. Le signe moins prend une place.
- Sans `digits`, `number` réserve la largeur de la valeur au début de la ligne.
- La valeur est écrite dans un bloc insécable de cette largeur (D10) : la boîte, les retours à la ligne et le texte qui suit ne bougent pas.
- Une valeur plus large que sa place est montrée entière : la place grandit une fois, sans rétrécir ensuite. Si `digits` était donné, un avertissement est écrit.
- La frappe compte une valeur comme un seul caractère : un changement ne la relance pas et ne la décale pas.
- Un nom inconnu montre ce nom, avec un avertissement. Un format ou un `digits` invalide est refusé comme un `speed` invalide.
- Les valeurs sont relues à chaque mise à jour. Si le texte affiché ne change pas, rien n'est alloué ni remis en page.
- Une variable Yarn `{$x}` reste fixée au début de la ligne : c'est l'autre besoin.

**L'espace de Yarn.** Yarn avale l'espace qui suit une balise fermée sur elle-même (essai du 2026-12-27, version 3.2.1). Avant l'analyse, le lecteur du moteur ajoute `trimwhitespace=false` aux balises `value`, sauf si l'auteur l'a écrit. Remettre l'espace après l'analyse décalerait la position des autres balises. `\[value` et le contenu de `nomarkup` ne sont pas touchés.

**D6. `World.DialogueBoxes`.** Les boîtes d'une scène appartiennent au monde et se ferment avec lui.

```csharp
world.DialogueBoxes.Values.Set("clock", secondsLeft);          // each update

DialogueScreen box = world.DialogueBoxes.Show("left", "Il reste [value=clock format=time/].",
    new DialogueBoxOptions { Placement = new Rectangle(8, 8, 140, 48), BlocksPlayer = false });
world.DialogueBoxes.Close("left");
```

- `Show` ouvre la boîte sur la vue de jeu active, ou montre la ligne suivante si ce nom est déjà ouvert. Des options données à une boîte ouverte s'appliquent, sauf la police et l'animation d'ouverture.
- Les options sont : `Placement` ou `Anchor`, `AcceptsInput`, `BlocksPlayer`, `CharactersPerSecond`, `FontFamily`, `OpenAnimation` et `CloseAnimation`.
- `DialogueBoxes.DefaultOptions` donne la police, la vitesse et les animations des boîtes ouvertes sans les préciser. Les boîtes des cutscenes les prennent aussi : sans cela, un jeu ne pourrait pas leur donner son style. Il n'y a pas d'événement d'ouverture.
- Une boîte ouverte ici n'est jamais modale et n'a **pas de bouton de fermeture**. MGUI donne le focus au premier bouton dès qu'une touche est pressée, et ce focus retire le clavier au joueur.
- Chaque boîte a son `DialogueService`, qu'un `YarnDialogueRunner` peut recevoir. Un lecteur lié à la boîte par `ContinueWith` s'arrête quand elle disparaît pour de bon : fermeture, autre monde, monde vidé. Sa fin est annoncée une fois et aucune commande Yarn ne suit. La ligne suivante sous le même nom, ou une boîte retirée puis remise, ne l'arrête pas. De plusieurs boîtes liées au même lecteur, la dernière encore ouverte compte. Un dialogue relancé par un abonné à la fin du précédent continue, et chaque fin est annoncée une fois.
- `Values` est une classe simple : `Set(string, double)` et `Remove`. Pas d'interface de fournisseur : personne n'en a besoin. Un compteur qui dure plus qu'un monde reste une valeur du jeu, qui appelle `Values.Set` dans le monde courant.
- **Vue perdue.** Installer un autre monde supprime les vues (ADR-0293). La boîte est alors fermée et oubliée, même si son monde dort ; `Values` est gardé. Le jeu rouvre ses boîtes sur `WorldResumed`, comme ses autres écrans.
- Un `DialogueScreen` ouvert à la main reçoit ses valeurs par une propriété `Values`.
- Sans `UIInputMapping` dans le projet, aucune boîte ne reçoit Submit. `Show` avec `AcceptsInput` écrit alors un avertissement.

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
- **Sans `UIInputMapping`**, une action qui attend le joueur échoue avec un message qui nomme ce réglage. Sinon elle attendrait pour toujours.
- `blocks_player` (vrai par défaut) vaut tant que la boîte est ouverte. `characters_per_second` absent prend la valeur de `DefaultOptions`, 0 au départ : ligne entière d'un coup.
- La boîte reste après l'action, sans attendre de touche, jusqu'à `CloseDialogue`, une nouvelle ligne au même nom, ou la fin de la lecture. Arrêt et échec ferment aussi les boîtes ouvertes par cette lecture, et elles seules.
- Si la boîte qu'une action attend est fermée par le jeu ou perd sa vue, l'action se termine.
- Une lecture ne prend pas une boîte ouverte par un script ou par une autre lecture : elle échoue avec un message.
- Les deux actions marchent sur l'horloge du monde et sur une horloge pilotée. Comme `WaitSignal`, la fin dépend d'un événement extérieur. La frappe suit le temps de l'interface.
- Fermer une boîte absente ne fait rien, avec un avertissement.

**D8. Éditeur et aperçu.** Les deux actions entrent dans le catalogue, l'Inspector, le résumé et la validation. Sur la frise, un `ShowDialogue` qui attend est une barre : durée de la frappe (`DialogueRevealSchedule.DurationSeconds`) plus une seconde. Les autres sont des repères.

L'aperçu **continue seul à la fin de la barre**, en lecture comme quand la tête de lecture se déplace. Il n'y a pas de bouton. L'hôte d'effets de l'aperçu répond à la place du joueur, par un membre d'`ICutsceneEffectHost` qui a une valeur par défaut. L'attente se compte sur l'horloge de la lecture : la barre est donc exacte. Une boîte de l'aperçu ne prend jamais les touches de l'éditeur, et `UIInputMapping` n'y est pas exigé.

L'aperçu dessine la vraie boîte. Trois points l'empêchent aujourd'hui ; voici comment ils sont résolus :

| Obstacle, lu dans le code | Solution |
|---|---|
| `UIRoot.Update` réécrit la résolution de référence à chaque image, et l'éditeur n'en a pas (`UIRoot.cs:214`) | L'aperçu donne à l'`UIRoot` de sa vue une résolution propre, celle du projet, que `Update` lit avant celle du jeu |
| Les vues de l'éditeur avancent avec le temps réel (`CasaEngineGame.cs:1040`) | L'aperçu donne aussi à cet `UIRoot` son temps écoulé : nul en pause, multiplié par la vitesse en lecture |
| Une boîte s'ouvre sur la vue de jeu active | `World.DialogueBoxes` du monde d'aperçu reçoit la vue du panneau. Sans vue, rien n'est dessiné et les durées ne changent pas |

Ces trois réglages sont internes au moteur. Après un déplacement de la tête de lecture, les lignes déjà ouvertes sont montrées entières. Une valeur sans fournisseur montre son nom. La graine d'ADR-0544 rend les mêmes branches, donc les mêmes boîtes.

**D9. Compatibilité.**

- `.cutscene` : version 2 conservée, valeurs par défaut non écrites. Un moteur plus ancien refuse les deux types d'action.
- `.dialogue`, `.uiscreen`, fichier de projet : inchangés. Une balise `value` était ignorée ; elle est maintenant montrée.
- Sauvegardes : inchangées. Les boîtes ouvertes ne sont pas sauvées, comme aujourd'hui.

**D10. Un bloc insécable dans MGUI.** Vérifié dans la source de MGUI, au commit `4e33c324` : rien n'y fait déjà ce travail. Les balises sont le gras, l'italique, l'opacité, le soulignement, les deux couleurs, l'ombre, l'image, l'infobulle, l'action et `[space=n]`. Une image ou un espace fixe n'est jamais lié au mot voisin (`FormattedTextLayout.FindWrappableRuns` ne lie que deux textes). Une espace insécable de la police ne coupe pas la ligne, mais sa largeur dépend de la police.

La feature est générique : `[block=n]texte[/block]`.

- **Largeur** : `n` pixels de mise en page, entier de 1 à 9999 comme pour `[space=n]`. Un texte plus large élargit le bloc ; rien n'est coupé. Le texte qui suit commence donc toujours au même endroit, même si la largeur du contenu est décimale.
- **Alignement** : le contenu est aligné à droite. Un autre alignement s'ajoutera si quelqu'un en a besoin.
- **Retour à la ligne** : le bloc n'est jamais coupé, même s'il contient un espace. Il se lie au mot voisin comme deux textes sans espace entre eux : « `[block]`, » garde sa virgule. Un bloc plus large que la ligne ouvre la sienne et dépasse.
- **Caractères visibles** : le bloc compte pour un caractère de `MaxVisibleCharacters` et de `TextProgress`. Il est dessiné entier ou pas du tout.
- **Style** : le gras, les couleurs, l'infobulle et l'action en cours s'appliquent. Le contenu est du texte, avec les échappements habituels ; aucune balise n'y est lue.
- **Balise mal formée** : lue comme du texte, comme les autres (ADR-0030 de MGUI).
- **Deux lecteurs, deux mises en page** : le lecteur sans allocation et l'ancien donnent les mêmes blocs ; `MGTextLine.ParseLines` et `FormattedTextLayout` donnent les mêmes lignes. `PlainTextLayout` ne lit pas de balise.
- **Allocation** : aucune une fois les tampons agrandis.

Le travail est un commit du sous-module, sur une branche depuis `develop`, avec ses tests et son ADR dans `MGUI/Docs/decisions/`. Le numéro 0061 est libre sur `origin/develop` le 2026-12-27 ; il est à réserver au démarrage de la tâche.

## Écarté

- **Une seconde classe de boîte** : deux aspects et deux frappes à tenir.
- **Bloquer le joueur par `BlocksViewsBelow`** : `ExitOnInput` perdrait le clavier, et l'éditeur ne se comporterait pas comme le jeu.
- **Un champ « modale » dans l'action** : `blocks_player` suffit ; geler les autres écrans est justement ce qu'on veut éviter.
- **Un bouton `Continue` dans l'aperçu** : deux comportements à tenir pour la même barre.
- **Remplacer toute la ligne quand la valeur change** : la frappe repartirait et le texte bougerait.
- **`[space=n]` devant la valeur** : la ligne peut se couper entre les deux.
- **Des chiffres à chasse fixe**, comme `<mspace>` : ils ne réservent pas la place d'un chiffre absent, et changent l'aspect de la police.
- **Des ancres et des pourcentages** : le rectangle de référence suffit au besoin.

## Risques

- **Entrées** (D3, D4) : c'est la partie la plus sensible. Les tests actuels de la pile et du routeur doivent passer sans changement.
- **MGUI** (D10) : la mise en page du texte sert à toute l'interface et à l'éditeur. Les tests différentiels actuels de MGUI doivent passer sans changement.
- **Publication** : le commit de MGUI doit être publié avant celui du moteur qui pointe dessus.
- **Focus** : MGUI ne donne pas le focus à une nouvelle fenêtre quand une autre l'a. La tâche 1.1 le donne explicitement.
- **Une image de retard** : une valeur donnée pendant la mise à jour du monde se voit à l'image suivante, car l'interface passe avant.
- **Fusions** : `feat/visual-effect-beam` et `feat/effect-captures` modifient aussi le directeur, la fabrique d'actions et la session d'aperçu. La partie 2 attend leur fusion ; la partie 1 n'en dépend pas.
- **Archivage** : la spec `ui-screen-input-policy` parle de « l'écran du sommet ». Ce changement la précise ; les deux deltas sont à réunir à l'archivage.

## Relecture

Relecture du 2026-12-27 : approuvé avec réserves. Les dix sont acceptées, aucune n'est contestée.

| Réserve | Où |
|---|---|
| R1 `ExitOnInput` pendant une boîte qui bloque | D2, D4 |
| R2 Submit et écran gelé | D3 |
| R3 focus et joueur libre | D4, D6 |
| R4 projet sans `UIInputMapping` | D6, D7 |
| R5 largeur réservée | D5, D10 |
| R6 monde qui dort | D6, D7 |
| R7 pression cachée | D4 |
| R8 police | D6 |
| R9 aperçu | D8 |
| R10 espace de Yarn | D5 |

## Points ouverts

Choix visibles par un joueur ou un créateur. **Acceptés tels quels par l'auteur le 2026-12-27** :

1. **Manette sous les écrans modaux existants.** Elle dirige encore le joueur sous un menu ou une boîte modale. Retenu : ne rien changer ici et en décider à part, car des jeux peuvent en dépendre.
2. **Texte trop haut pour son rectangle.** Retenu : la boîte grandit, avec un avertissement.
3. **Boîte après son action.** Retenu : elle reste jusqu'à `CloseDialogue`.
4. **Texte de l'action.** Retenu : texte direct ou ligne d'un `.dialogue`, au choix.
5. **Valeur plus large que sa place.** Retenu : la montrer entière, quitte à bouger une fois.
6. **Temps.** Retenu : secondes entières écoulées, jamais sous `00:00`. Un décompte de 9,9 s montre donc `00:09`.
7. **Aperçu d'une réplique qui attend.** Retenu : l'aperçu continue seul à la fin de la barre, en lecture comme en déplacement.
