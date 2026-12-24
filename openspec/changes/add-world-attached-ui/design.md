# Design

## Context

Le besoin est dans `proposal.md`, les exigences dans `specs/`. Faits relevés au commit `e9bd90a43`, qui contient `origin/main` `a7607c40b`. La base d'exécution est le `main` local du moteur après la fusion de `chantier/cutscene-seconds` ; les lignes citées sont relues à ce moment-là.

- **Ordre du dessin.** `DefaultUICompositionService.ComposeScreen` dessine les couches de la vue sous `InterfaceOrder`, puis `view.UIView?.Draw()`, puis les autres (`DefaultUICompositionService.cs:25-48`, ADR-0391). Il reçoit le `RenderFrame` de la vue, mais ne le passe pas à l'interface.
- **Mise en page.** `UIRoot.Draw()` valide la mise en page, puis dessine le desktop (`UIRoot.cs:245-254`, ADR-0312). C'est après tous les `Update` de l'image.
- **Une interface par vue.** Chaque `RenderView` a son `UIRoot`, dont les bornes partent de (0, 0) (`ViewRenderHost.cs:47-51`).
- **Pose présentée.** `CasaEngineGame.Draw` (`CasaEngineGame.cs:866`) ouvre les portées de rendu (`:875`) avant de construire les `RenderFrame` et les garde pendant toute l'interface (ADR-0350). Dans ces portées, `WorldMatrixWithScale`, `SkinnedMeshComponent.TryGetDrawnJoint` (`SkinnedMeshComponent.cs:349`) et les matrices de la caméra rendent l'état dessiné. `TryGetDrawnJoint` rend faux tant que la pose dessinée n'est pas prête : c'est passager.
- **Lecture d'une cible à la pose présentée.** Le suivi d'une piste caméra lit déjà la racine ou un os (`CutsceneActionCoroutineFactory.cs:1768-1811`, ADR-0347). Sa présence dans le monde passe par `IsEntityInWorld` (`:2752`), un parcours de `World.Entities`. Une entité enfant n'est pas dans cette liste (ADR-0076, `Entity.cs:57-60`), et `World.AddEntity` met d'abord l'entité dans une file (`World.cs:413`).
- **Phase d'une entité.** `Entity.WorldPhase` (interne, `Entity.cs:274`) vaut `OutsideWorld`, `Entering`, `Entered` ou `Leaving`. Toutes les sorties passent par `Entity.BeginLeaving` (`:477`), qui descend dans les enfants ; la phase reste `Leaving` jusqu'à l'entrée suivante. `Entity.EntryToken` (`:288`) change à chaque `InitializeWithWorld`, y compris quand un jeu l'appelle pour reconstruire une entité déjà entrée (`:416-424`).
- **Squelette.** Le mesh d'un `SkinnedMeshComponent` est acquis pendant `InitializeWithWorld` (`SkinnedMeshComponent.cs:557-568`) : une entité ajoutée dans le même pas peut ne pas encore avoir de squelette.
- **Pile d'écrans.** `ScreenStack.Pop`, `Remove` et `Clear` appellent `Hide`, puis retirent les fenêtres (`ScreenStack.cs:103-138`). `UIScreenBase.Initialize` ne construit la fenêtre qu'une fois. `DataDrivenScreen` se libère dans `Hide` ; un autre `XamlUIScreenBase` peut être gardé par le jeu et remis.
- **Échelle.** Un écran qui remplit la vue a une fenêtre en pixels de conception, et `MGWindow.Scale` porte un facteur entier (`DataDrivenScreen.ApplyFill`, ADR-0278).
- **MGUI** (`3bb259bbb`). `RenderTransform.Translation` déplace un élément au dessin, en pixels non mis à l'échelle, sans mise en page ; le test de survol l'inverse. Passer de `Hidden` à `Visible` n'invalide pas la mise en page, passer par `Collapsed` si (`MGElement.SetVisibilityCore`). Un effet de sortie (`EnterExit`) garde l'élément visible jusqu'à sa fin. Un élément est coupé aux bornes de ses parents (`ClipToBounds`, vrai par défaut).
- **Animations d'écran.** `ui_animations` n'est lu et joué que par `DataDrivenScreen`, qui est scellé (ADR-0345). Un écran XAML écrit en C# utilise l'API d'animation de MGUI.
- **Interfaces sans caméra.** `WorldUIComponent.DrawToTexture` (`WorldUIComponent.cs:112`) et l'interface de fenêtre (`CasaEngineGame.cs:941`) appellent `Draw()` sans `RenderFrame`.
- **Enveloppe.** `UIScreenAsset.LoadCommandFields` lit les champs et range les erreurs dans `CommandFormatErrors`, que seul `DataDrivenScreen` refuse, dans `OnWindowLoaded`.
- **Enregistrement par l'éditeur.** `UIScreenPreviewPanel.TrySaveDocument` (`UIScreenPreviewPanel.cs:394`) compare les deux fichiers au dernier chargement, refuse un conflit non accepté (`IsExternalConflict`), puis n'écrit que le XAML, par `UIScreenDocumentFileWriter.Write`, qui prépare et écrit d'un seul geste. C'est la question D24 de `docs/audits/retrodoc-review-ui-screens.md`.
- **Aperçu de l'éditeur.** Il renomme les éléments (`UIScreenPreviewBuilder.NodeIdNamePrefix`). La fenêtre montrée est l'enfant d'un canevas dont `RenderTransform.Scale` vaut `DrawScale`, le facteur de conception fois le zoom. `GetDrawnBounds`, qui sert au cadre, au clic et aux poignées, ignore le `RenderTransform` des éléments.

## Goals / Non-Goals

**Goals**

- Un élément attaché est dessiné au même instant que ce qu'il désigne, dans chaque vue.
- Aucune allocation, aucun LINQ, aucune closure par image.
- Un réglage visible et modifiable dans l'éditeur.

**Non-Goals** : voir « Hors périmètre » de la proposition.

## Decisions

1. **L'attache appartient à l'écran**, dans `XamlUIScreenBase`. Une case est créée au chargement pour chaque entrée de `world_attachments`. `ScreenStack` termine les attaches d'un `XamlUIScreenBase` quand il le retire (`Pop`, `Remove`, `Clear`), par un appel interne fait après `Hide`, et non par `Hide`, qu'une sous-classe peut redéfinir ; `Dispose` le fait aussi. Terminer cache les éléments et relâche les entités. Les cases restent : un écran remis dans la pile s'attache de nouveau. `AttachToWorld` avant le chargement de la fenêtre lève une exception.
   - *Rejeté :* un composant sur l'entité, comme le `WidgetComponent` d'Unreal. L'interface de CasaEngine vit dans la pile d'écrans d'une vue, pas dans la scène ; un composant devrait choisir une vue et un écran.
   - *Rejeté :* un registre dans `UIRoot`. Il dupliquerait ce que la pile sait déjà.
2. **La source vient du code, les règles d'affichage des données.** API publique :

   ```csharp
   UIWorldAttachment attachment = screen.AttachToWorld("enemyName", UIWorldAnchor.Follow(entity, new Vector3(0f, 2f, 0f)));
   attachment.Detach();
   ```

   `UIWorldAnchor` est une valeur : `AtPoint(position)`, `Follow(entity, offset)`, `FollowBone(entity, boneName, offset)`. Le monde est celui de l'entité (`Entity.World`) : un paramètre de plus pourrait la contredire. Le décalage est dans les axes du monde. Attacher de nouveau le même élément remplace sa source, sans allouer.
   - **Os.** Il est résolu une fois, à l'attache ; un nom absent lève une exception qui nomme l'os et l'entité. Si le squelette n'est pas encore chargé, l'os est résolu à la première image où il l'est ; un nom absent est alors signalé par un seul avertissement qui nomme l'os et l'entité, et l'attache est terminée.
   - **Poignée.** `UIWorldAttachment` est une valeur qui porte la case et un numéro de génération ; `Detach()` d'une attache remplacée ou terminée ne fait rien.
   - *Rejeté :* la source dans le `.uiscreen`, par nom d'entité. Les cibles d'un texte flottant sont choisies pendant le jeu.
3. **Placement dans `UIRoot`, entre la mise en page et le dessin.** `IUIViewRuntime` gagne `void Draw(in RenderFrame frame) => Draw();`, une méthode d'interface par défaut : les autres implémentations ne changent pas. `UIRoot` la redéfinit : mise en page, placement des attaches de tous les écrans de la pile (gelés compris), dessin. La pile est parcourue par index : `GetWindows()` est un itérateur, qui allouerait. `ComposeScreen` appelle cette surcharge. L'ordre d'ADR-0391 est inchangé : un élément attaché est dans l'interface, au rang de son écran.
   - *Rejeté :* placer dans `Update`. La pose présentée n'existe pas encore.
4. **Projection.** Le point est transformé par `frame.ViewProjection`. Si `w ≤ 0` ou si le point est devant le plan proche ou derrière le plan lointain, l'élément n'est pas dessiné. Sinon la position normalisée (0 à 1) est appliquée aux bornes du desktop. Passer par la position normalisée rend le résultat indépendant de la taille à laquelle la scène 3D est rendue (ADR-0333).
5. **Position écrite dans `RenderTransform.Translation`.** Tant que l'élément est attaché, cette valeur et sa `Visibility` appartiennent à l'attache. Une animation ou une montée se met sur un enfant. Le `RenderTransform` est créé au chargement, parce que MGUI l'alloue au premier accès.
   - Le XAML déclare l'élément `Hidden`. Une autre valeur fait échouer le chargement : il apparaîtrait à sa place de mise en page avant l'attache, et `Collapsed` coûterait une mise en page.
   - Le coin haut gauche de l'élément, pivot déduit, est arrondi au pixel de l'écran, pas au pixel de conception : le texte reste net et le mouvement reste fin. Le pivot est donc à un demi-pixel d'écran près.
   - Sont refusés au chargement, sur l'élément attaché : une animation de l'écran, une transition ou un état visuel qui vise `RenderTransform.Translation`, et un effet d'entrée ou de sortie. L'effet de sortie garderait l'élément visible alors que l'attache le cache. Une animation lancée par le code d'un écran C# ne se voit pas au chargement : la documentation dit de la mettre sur un enfant.
   - *Rejeté :* `CanvasLeft` et `CanvasTop`. Ils refont la mise en page à chaque image.
6. **Bornes sur le point d'ancrage**, après le décalage. `none` ne fait rien, `clamp` retient le point dans la fenêtre moins ses marges, `hide` cache l'élément quand le point en sort. Les marges sont en pixels de conception. Si les marges ne laissent aucune place sur un axe, `clamp` prend le milieu de la fenêtre sur cet axe et `hide` cache l'élément.
   - *Rejeté :* borner le rectangle de l'élément. Le texte changerait de place quand sa longueur change ; les marges donnent le même service.
   - Un point derrière la caméra est caché dans les trois modes.
7. **Cible perdue.** La cible est perdue quand l'entité est marquée `ToBeRemoved`, quand elle est sortie du monde depuis l'attache, ou quand le squelette du mesh n'est plus celui de l'attache. La sortie est lue dans un compteur interne de `Entity`, augmenté par `BeginLeaving` pour l'entité et ses enfants, et noté à l'attache. Une sortie suivie d'un retour entre deux dessins est donc vue.
   - **Pas encore prête.** Une entité pas encore entrée dans le monde (`WorldPhase` autre que `Entered`), sans composant racine, ou un os dont le squelette ou la pose dessinée n'est pas encore disponible, cache l'élément pour cette image sans rompre l'attache.
   - `hide` (défaut) cache l'élément, `keep` garde le dernier point lu, reprojeté à chaque image ; sans point déjà lu, l'élément reste caché. Dans les deux cas la référence à l'entité est relâchée.
   - *Rejeté :* parcourir `World.Entities`. Une entité enfant n'y est pas, une entité ajoutée dans le même pas non plus, et le parcours est linéaire pour chaque attache et à chaque image.
   - *Rejeté :* comparer `EntryToken`. Il change aussi quand un jeu reconstruit une entité restée dans le monde ; l'attache serait perdue à tort.
   - *Rejeté :* tenir la phase `Leaving` pour une perte. Une entité sortie puis remise dans la file garde cette phase jusqu'à son entrée.
8. **Vue sans caméra** (`WorldUIComponent`, interface de fenêtre) : l'élément attaché reste caché, et un avertissement est écrit une seule fois par écran.
9. **Format.** Champ additif, lu avec les autres champs de l'enveloppe et vérifié dans `XamlUIScreenBase`, donc pour tous les écrans XAML :

   ```json
   "world_attachments": [
     {
       "element": "enemyName",
       "pivot": [0.5, 1.0],
       "offset": [0, -4],
       "bounds": { "mode": "clamp", "left": 8, "top": 8, "right": 8, "bottom": 8 },
       "when_target_lost": "hide",
       "preview_point": [0.5, 0.4]
     }
   ]
   ```

   Seul `element` est obligatoire. Défauts : pivot (0,5 ; 0,5), décalage nul, bornes `none`, `hide`, point d'essai au centre.
   - **Erreurs.** Les erreurs de `world_attachments` ont leur propre liste ; un écran XAML écrit en C# ne refuse que celles-là, pour ne pas changer son comportement sur les autres champs. Les erreurs de format sont refusées avant la construction de la fenêtre, celles qui ont besoin des éléments juste après, avant `OnWindowLoaded`. Un refus libère les lecteurs vidéo créés par le chargement : `XamlUIScreenBase` parcourt la fenêtre et les libère, parce que `DataDrivenScreen` ne les ramasse que dans `OnWindowLoaded`.
   - **`preview_point`** ne sert qu'à l'éditeur. Une valeur mal formée n'est pas une erreur pour le jeu ; l'éditeur la signale et prend le centre.
   - *Rejeté :* des attributs dans le XAML. MGUI ne connaît pas le monde, et les animations d'écran sont déjà dans l'enveloppe (ADR-0345).
10. **Éditeur.**
    - **Calcul partagé.** Le calcul est une fonction pure : elle reçoit la position normalisée, l'origine et la taille de la surface, l'échelle, l'origine et la taille de la fenêtre, le rectangle de mise en page de l'élément et ses réglages ; elle rend la visibilité et la translation. Le jeu lui donne le desktop et `MGWindow.Scale`. L'aperçu lui donne la surface du jeu prévisualisée (la résolution choisie), la place que la fenêtre y a dans le jeu et l'échelle `DesignScale`, sans le zoom. La fenêtre montrée ne sert pas de surface : un écran sans `fill_view` est plus petit que la vue, et son point d'essai y serait faux.
    - **Aperçu.** Il résout les noms par le document et la table des nœuds, comme `UIScreenPreviewAnimations`. Il replace les éléments après chaque mise en page (reconstruction, modification sur place, résolution). `GetDrawnBounds` tient compte de la translation posée par l'attache, sur l'élément et sur ses descendants. Un glissement dans l'aperçu ne déplace pas un élément attaché ; les poignées de taille restent.
    - **Inspecteur.** Une section « World attachment » sur l'élément choisi. Chaque changement est une commande `IUIScreenCommand` passée par `UICommandStack`, sur une copie des attaches propre au document ouvert. Renommer un nœud attaché renomme `element` dans la même commande, le supprimer retire l'entrée, et annuler rétablit les deux.
    - **Enregistrement.** Il passe par `UIScreenPreviewPanel.TrySaveDocument`, après son contrôle de conflit (`IsExternalConflict`) et la question avant écrasement. Si les attaches ont changé depuis le dernier enregistrement, il relit le JSON du `.uiscreen` sur le disque, y remplace la seule clé `world_attachments` (retirée si la liste est vide) et garde toutes les autres clés, connues ou non. Si l'autre programme a changé les attaches et que l'auteur accepte d'écraser, celles de l'éditeur gagnent quand l'éditeur en a changé lui aussi. Sinon l'enregistrement donne au document celles du disque, sans les réécrire. Annuler une commande ne rétablit que les entrées qu'elle a touchées, pour garder celles qu'un autre programme a écrites depuis. Une enveloppe illisible ou en erreur de format fait échouer l'enregistrement avant toute écriture.
    - **Deux fichiers.** Le contenu des deux fichiers est préparé avant la première écriture, donc `UIScreenDocumentFileWriter.Write` est séparé en préparation et écriture. Le `.uiscreen` est écrit d'abord, puis le XAML. Si le second échoue, l'écran reste modifié, le message nomme le fichier, et la tentative suivante n'écrit que le XAML. Les octets écrits deviennent `_loadedAssetBytes` et `_loadedXamlBytes`, chacun dès que son fichier est écrit, pour que la surveillance ne voie pas de changement externe.
    - **État.** « Attaches changées » se calcule par comparaison avec la dernière version chargée ou enregistrée, donc annuler le remet à faux.
    - *Rejeté :* réécrire l'enveloppe par `EditorAssetJsonSerializer.SaveUIScreenAsset`. Elle perdrait les clés inconnues et les champs changés par un autre programme.
11. **ADR-0399** (`Proposed`) enregistre les décisions 1 à 9.

## Risks / Trade-offs

- **Élément coupé par son parent.** Un élément attaché ne se voit que dans les bornes de ses parents → documenter qu'il se place dans un écran `fill_view`, directement dans un canevas qui remplit la fenêtre.
- **Plusieurs textes à la fois.** Le décalage est dans les données, donc fixe par élément → documenter la recette : N éléments déclarés, N entrées, le jeu prend le premier libre ; pour étager deux textes sur un même point, la translation se met sur l'enfant. Créer des éléments à la volée n'est pas nécessaire ici.
- **Entité qui n'entre jamais dans le monde.** Son élément reste caché et l'attache garde l'entité jusqu'à `Detach()` ou au retrait de l'écran → documenter.
- **Entité changée de parent.** Elle sort du monde puis y rentre : son attache est perdue → documenter ; le jeu attache de nouveau.
- **Nouvelle surcharge de `Draw`.** Un hôte qui compose lui-même son interface et appelle `Draw()` ne place pas les attaches → elles restent cachées avec l'avertissement de la décision 8.
- **Enregistrement du `.uiscreen` par l'éditeur.** C'est nouveau et répond en partie à la question D24 → accepté par l'auteur (« Open Questions ») ; seule la clé `world_attachments` est écrite, et seulement si elle a changé.

## Migration Plan

Aucune migration. Le retour en arrière consiste à retirer le champ, ignoré par les versions précédentes.

## Open Questions

Aucune. La question 1 est fermée : l'auteur a répondu « oui à tout » le 2026-12-23, dans une réponse transmise par le coordinateur. L'éditeur d'écrans écrit donc `world_attachments` dans le `.uiscreen`, dans le seul cas de la décision 10, et les tâches 3.2 et 3.3 sont gardées.
