# Design

## Context

Le besoin est dans `proposal.md`, les exigences dans `specs/`. Faits relevés au commit `071167534` :

- **Ordre du dessin.** `DefaultUICompositionService.ComposeScreen` dessine les couches de la vue sous `InterfaceOrder`, puis `view.UIView?.Draw()`, puis les autres (`DefaultUICompositionService.cs:25-48`, ADR-0391). Il reçoit le `RenderFrame` de la vue, mais ne le passe pas à l'interface.
- **Mise en page.** `UIRoot.Draw()` valide la mise en page, puis dessine le desktop (`UIRoot.cs:245-254`, ADR-0312). C'est après tous les `Update` de l'image.
- **Une interface par vue.** Chaque `RenderView` a son `UIRoot`, dont les bornes partent de (0, 0) (`ViewRenderHost.cs:47-51`).
- **Pose présentée.** `CasaEngineGame.Draw` ouvre les portées de rendu avant de construire les `RenderFrame` et les garde pendant toute l'interface (`CasaEngineGame.cs:814-866`, ADR-0350). Dans ces portées, `WorldMatrixWithScale`, `SkinnedMeshComponent.TryGetDrawnJoint` (`SkinnedMeshComponent.cs:349`) et les matrices de la caméra rendent l'état dessiné.
- **Lecture d'une cible à la pose présentée.** Le suivi d'une piste caméra le fait déjà : racine ou os, présence dans le monde, `ToBeRemoved` (`CutsceneActionCoroutineFactory.cs:1812-1851`, ADR-0347).
- **Échelle.** Un écran qui remplit la vue a une fenêtre en pixels de conception, et `MGWindow.Scale` porte un facteur entier (`DataDrivenScreen.ApplyFill`, ADR-0278).
- **MGUI.** `RenderTransform.Translation` déplace un élément au dessin, en pixels non mis à l'échelle, sans mise en page ; le test de survol l'inverse. Passer de `Hidden` à `Visible` n'invalide pas la mise en page, passer par `Collapsed` si (`MGElement.SetVisibilityCore`). Un élément est coupé aux bornes de ses parents (`ClipToBounds`, vrai par défaut).
- **Interfaces sans caméra.** `WorldUIComponent.DrawToTexture` (`WorldUIComponent.cs:112`) et l'interface de fenêtre (`CasaEngineGame.cs:930`) appellent `Draw()` sans `RenderFrame`.
- **Enveloppe.** `UIScreenAsset.LoadCommandFields` lit les champs et range les erreurs dans `CommandFormatErrors`. L'éditeur d'écrans n'enregistre que le XAML (`UIScreenPreviewPanel.TrySaveDocument`, `UIScreenEditorSession.Save`) ; c'est la question D24 de `docs/audits/retrodoc-review-ui-screens.md`.

## Goals / Non-Goals

**Goals**

- Un élément attaché est dessiné au même instant que ce qu'il désigne, dans chaque vue.
- Aucune allocation, aucun LINQ, aucune closure par image.
- Un réglage visible et modifiable dans l'éditeur.

**Non-Goals** : voir « Hors périmètre » de la proposition.

## Decisions

1. **L'attache appartient à l'écran**, dans `XamlUIScreenBase`. Une case est créée au chargement pour chaque entrée de `world_attachments`. Elle disparaît avec l'écran : rien à nettoyer.
   - *Rejeté :* un composant sur l'entité, comme le `WidgetComponent` d'Unreal. L'interface de CasaEngine vit dans la pile d'écrans d'une vue, pas dans la scène ; un composant devrait choisir une vue et un écran.
   - *Rejeté :* un registre dans `UIRoot`. Il faudrait le nettoyer à chaque fermeture d'écran.
2. **La source vient du code, les règles d'affichage des données.** API publique :

   ```csharp
   UIWorldAttachment attachment = screen.AttachToWorld("enemyName", UIWorldAnchor.Follow(world, entity, new Vector3(0f, 2f, 0f)));
   attachment.Detach();
   ```

   `UIWorldAnchor` est une valeur : `AtPoint(position)`, `Follow(world, entity, offset)`, `FollowBone(world, entity, boneName, offset)`. Le décalage est dans les axes du monde. L'os est résolu une fois, à l'attache ; un nom absent lève une exception qui nomme l'os et l'entité. Attacher de nouveau le même élément remplace sa source, sans allouer.
   - *Rejeté :* la source dans le `.uiscreen`, par nom d'entité. Les cibles d'un texte flottant sont choisies pendant le jeu.
3. **Placement dans `UIRoot`, entre la mise en page et le dessin.** `IUIViewRuntime` gagne `void Draw(in RenderFrame frame) => Draw();`, une méthode d'interface par défaut : les autres implémentations ne changent pas. `UIRoot` la redéfinit : mise en page, placement des attaches de tous les écrans de la pile (gelés compris), dessin. `ComposeScreen` appelle cette surcharge. L'ordre d'ADR-0391 est inchangé : un élément attaché est dans l'interface, au rang de son écran.
   - *Rejeté :* placer dans `Update`. La pose présentée n'existe pas encore.
4. **Projection.** Le point est transformé par `frame.ViewProjection`. Si `w ≤ 0` ou si le point est devant le plan proche ou derrière le plan lointain, l'élément n'est pas dessiné. Sinon la position normalisée (0 à 1) est appliquée aux bornes du desktop. Passer par la position normalisée rend le résultat indépendant de la taille à laquelle la scène 3D est rendue (ADR-0333). La position est ramenée aux pixels de conception par `ConvertCoordinateSpace`.
5. **Position écrite dans `RenderTransform.Translation`.** Tant que l'élément est attaché, cette valeur et sa `Visibility` appartiennent à l'attache. Une animation ou une montée se met sur un enfant.
   - Le XAML déclare l'élément `Hidden`. Une autre valeur fait échouer le chargement : il apparaîtrait à sa place de mise en page avant l'attache, et `Collapsed` coûterait une mise en page.
   - La position est arrondie au pixel de l'écran, pas au pixel de conception : le texte reste net et le mouvement reste fin.
   - *Rejeté :* `CanvasLeft` et `CanvasTop`. Ils refont la mise en page à chaque image.
6. **Bornes sur le point d'ancrage**, après le décalage. `none` ne fait rien, `clamp` retient le point dans la fenêtre moins ses marges, `hide` cache l'élément quand le point en sort. Les marges sont en pixels de conception.
   - *Rejeté :* borner le rectangle de l'élément. Le texte changerait de place quand sa longueur change ; les marges donnent le même service.
   - Un point derrière la caméra est caché dans les trois modes.
7. **Cible perdue.** Entité retirée du monde ou marquée `ToBeRemoved`, squelette changé : `hide` (défaut) cache l'élément, `keep` garde le dernier point lu, reprojeté à chaque image. Dans les deux cas la référence à l'entité est relâchée.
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

   Seul `element` est obligatoire. Défauts : pivot (0,5 ; 0,5), décalage nul, bornes `none`, `hide`, point d'essai au centre. `preview_point` ne sert qu'à l'éditeur.
   - *Rejeté :* des attributs dans le XAML. MGUI ne connaît pas le monde, et les animations d'écran sont déjà dans l'enveloppe (ADR-0345).
10. **Éditeur.** L'aperçu appelle le même calcul de placement que le jeu, avec le point d'essai à la place de la projection, et montre l'élément. L'inspecteur a une section « World attachment » sur l'élément choisi ; chaque changement passe par `UICommandStack`. L'enregistrement écrit le `.uiscreen` seulement si ses attaches ont changé, et refuse de l'écrire si l'enveloppe a une erreur de format, pour ne perdre aucun champ.
11. **ADR-0399** (`Proposed`) enregistre les décisions 1 à 9.

## Risks / Trade-offs

- **Élément coupé par son parent.** Un élément attaché ne se voit que dans les bornes de ses parents → documenter qu'il se place dans un écran `fill_view`, directement dans un canevas qui remplit la fenêtre.
- **Effet d'entrée ou de sortie sur l'élément attaché.** Changer sa `Visibility` jouerait l'effet à chaque passage hors de l'écran → documenter que l'effet se met sur un enfant.
- **Nouvelle surcharge de `Draw`.** Un hôte qui compose lui-même son interface et appelle `Draw()` ne place pas les attaches → elles restent cachées avec l'avertissement de la décision 8.
- **Enregistrement du `.uiscreen` par l'éditeur.** C'est nouveau et touche la question D24 → voir « Open Questions ».

## Migration Plan

Aucune migration. Le retour en arrière consiste à retirer le champ, ignoré par les versions précédentes.

## Open Questions

1. Accord de l'auteur pour que l'éditeur d'écrans écrive le `.uiscreen` dans le seul cas de la décision 10. Sans cet accord, la tâche 3.2 est retirée et le champ s'écrit à la main ; l'aperçu (3.1) ne change pas.
