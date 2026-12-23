# Design

## Context

Voir `proposal.md` (Why, avec les faits vérifiés) et les trois deltas de `specs/`.

État du code utile à l'approche (`main` = `77bbb39fd`) :

- **Boîte.** `DialogueScreen` (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:35`) est un `XamlUIScreenBase` au calque `Modal` (`:130-131`). Son balisage intégré peut être remplacé par un `.uiscreen` du projet (`ProjectSettings.DialogueScreenAsset`, `ProjectSettings.cs:45` ; constructeur `DialogueScreen.cs:104-126`) ; ses éléments `pnlContent`, `lblLine`, `pnlChoices`, `btnClose` sont cherchés avec tolérance, un élément absent n'étant pas montré (`:157-197`). Une seule ligne courante (`DialogueService.CurrentLine`, `DialogueService.cs:10`). La ligne avance par le jeu (`YarnDialogueRunner.Continue`, `YarnDialogueRunner.cs:119`).
- **Balisage.** `DialogueMarkupAttribute` : nom, position et longueur dans le texte nettoyé, propriétés `string`, `int`, `float` ou `bool` (`DialogueMarkupAttribute.cs:3-37`). L'orateur est ajouté par l'écran en `[b]…[/b]\n` avant le texte (`DialogueScreen.cs:366`) : les positions des attributs sont donc décalées de la longueur de ce préfixe dans le texte affiché.
- **Animation.** API fluide de MGUI en secondes (`UIAnimateExtensions`), courbes `UIEasing`, cible `Image.TextureColor` enregistrée par `UIEngineAnimationTargets.EnsureRegistered` (`CasaEngine/Framework/UI/UIEngineAnimationTargets.cs:19`) ; `DataDrivenScreen` prépare ses animations au chargement (ADR-0334).
- **Pile d'écrans.** `ScreenStack.IsNavigationSuspended` et `NavigationDirections` testent le type `DataDrivenScreen` (`ScreenStack.cs:36`, `:42-43`) ; `UIRoot.RunFrame` les recopie dans `UINavigationInput` et dans `MGDesktop.IsNavigationInputSuspended` (`UIRoot.cs:180-181`, `:192`), qui bloque aussi la souris (ADR-0335).
- **Projection.** `CameraComponent.Viewport` (`CameraComponent.cs:57`), `PerspectiveCameraComponent.PictureOffset` (`:49`), `VirtualResolutionPresenter.WindowToVirtual` (`:140-149`). Le rapport entre viewport de caméra et coordonnées du bureau MGUI n'est pas mesuré (question ouverte 1).

## Comment font les moteurs modernes

Affirmations sûres seulement ; le reste est marqué « (à vérifier) ».

- **Texte révélé** : Godot `RichTextLabel.visible_characters` (ou `visible_ratio`) sur un texte déjà mis en page ; Unity TextMeshPro `TMP_Text.maxVisibleCharacters`, sans changer la mise en page ; Yarn Spinner pour Unity a un effet machine à écrire et un marqueur `[pause=…/]` (unité à vérifier) ; Unreal `URichTextBlock` n'a pas de révélation intégrée (à vérifier).
- **Ancrage** : Unity `Camera.WorldToScreenPoint` puis un `RectTransform` avec `pivot` ; Godot `Camera3D.unproject_position` et un `Control` placé dans `_process` ; Unreal `UGameplayStatics::ProjectWorldToScreen`, ou `UWidgetComponent` en espace `Screen`.
- **Animations de fenêtre** : animations de widget UMG et `PlayAnimation` (Unreal) ; `Tween` sur `scale` et `modulate:a`, signal `finished` (Godot) ; tween sur `localScale` et `CanvasGroup.alpha` (Unity).
- **Suspension par tout écran** : `CanvasGroup.interactable` et `blocksRaycasts` (Unity) ; `Viewport.gui_disable_input`, `mouse_filter`, `focus_mode` (Godot) ; `SetIsEnabled(false)` (Unreal), CommonUI `SuspendInputForPlayer` (à vérifier).

## Goals / Non-Goals

**Goals**

- Frappe, ancrage et animations sans allocation par image (`DialogueScreen.Update`, projection, `ScreenStack`, `UIRoot.RunFrame`).
- Tout est optionnel : un projet existant ne voit aucune différence.

**Non-Goals**

- Plusieurs boîtes ouvertes en même temps ; bulle en espace 3D ; côté automatique de la queue ; bulle non modale (Q6).
- Animations de la boîte décrites dans l'enveloppe du `.uiscreen` (Q4 (b)).
- Liaison de la frappe à une action d'entrée par le moteur : la boîte n'a pas d'entrée propre, le jeu décide.

## Decisions

1. **Caractères cachés par une limite de `MGTextBlock` (Q1 (a)).** Le texte complet est mis en page une fois ; le dessin s'arrête au n-ième caractère. Le changement se fait dans le sous-module MGUI, par un plan propre à ce sous-module et selon ses règles, puis le pointeur est mis à jour. *Alternative :* runs de texte en opacité 0. *Rejetée :* une reconstruction de runs par caractère révélé alloue et repasse par l'invalidation du texte.
2. **Programme de frappe pur.** Un type sans dépendance d'UI, construit une fois par ligne à partir du texte affiché et des attributs `speed` et `pause` (positions décalées du préfixe de l'orateur), donne le nombre de caractères visibles pour un temps écoulé : `visible(t)` se calcule sur les bornes, sans cumul d'erreur, d'où l'indépendance de la cadence. Un attribut `speed` invalide refuse la ligne avec une erreur qui nomme l'attribut et sa valeur (§9.10 d'`AGENTS.md` : échouer tôt sur une donnée invalide), quelle que soit la vitesse : `DialogueService` valide la ligne avant tout changement d'état (correction 10.2), comme `ShowChoices` refuse déjà une liste vide ; la boîte, servie par un autre présentateur, avertit et montre la ligne entière plutôt que de lever depuis un abonné. Un attribut inconnu est ignoré par la frappe, comme aujourd'hui par l'écran.
3. **API de la boîte.** Propriétés additives : `CharactersPerSecond` (0 par défaut), `IsRevealing`, `CompleteReveal()`, événement `RevealCompleted`, `Anchor` (null par défaut), `TailSide` (`None` par défaut), `MinWidth`/`MaxWidth`, réglages d'ouverture et de fermeture, `SuspendNavigationWhileAnimating` (vrai par défaut). Noms définitifs fixés par l'ADR.
4. **Aide de projection générique (`ui-world-anchor`).** Un type de `CasaEngine/Framework/UI/` prend une caméra et un point, rend une position du bureau ou « aucune ». La caméra par défaut est celle de la vue qui montre l'écran ; un jeu peut en passer une. La conversion exacte est établie par une mesure avant le code (question ouverte 1). *Alternative :* projection codée dans `DialogueScreen` seul. *Rejetée :* la même projection sert à toute étiquette au-dessus d'un objet, comme `UWidgetComponent`.
5. **Queue.** Deux éléments optionnels du balisage, `imgTailLeft` et `imgTailRight`, cherchés avec tolérance comme les autres ; le côté est choisi par le jeu (Q3 (a)). Ancrée, la queue montrée glisse le long de sa rangée (marge gauche) pour que sa pointe (point le plus bas d'un `Polygon`, milieu d'un autre élément) tombe sous le point projeté, dans la largeur de la boîte (correction 10.7). Le balisage intégré les déclare cachés (ou les omet : à trancher à l'implémentation selon l'aspect, sans effet sur le comportement spécifié).
6. **Animations par MGUI.** Échelle et opacité préparées une fois par la boîte, jouées par le gestionnaire d'animations du bureau ; pivot = point ancré, ou centre bas sans ancrage.
7. **Politique d'entrée par interface optionnelle (Q5 (a)).** Une interface publique (par exemple `IUIScreenInputPolicy` : `IsNavigationSuspended`, `NavigationDirections`) ; `UIScreenBase` l'implémente avec des propriétés virtuelles par défaut (faux, `All`) ; `DataDrivenScreen` la fournit depuis `IsCommandSuspended` et ses `navigation_directions` ; `ScreenStack` lit l'interface du sommet au lieu du type. *Alternative :* membres ajoutés à `IUIScreen`. *Rejetée :* rupture pour toute implémentation hors du moteur.
8. **Un ADR par décision** (frappe et balisage, projection, ancrage et queue, animations, politique d'entrée), skill `adr`, statut `Proposed` jusqu'à la recette de l'auteur.

## Risks / Trade-offs

- [Le plan MGUI n'est pas approuvé ou tarde] → les groupes qui ne dépendent pas de MGUI (politique d'entrée, projection, ancrage) avancent ; la frappe reste ⚠️.
- [La conversion viewport → bureau diffère selon le mode de présentation] → mesurée avant le code (tâche 1.1) ; un mode non couvert est refusé avec un message clair plutôt que mal placé.
- [Un attribut `speed` invalide refuse toute la ligne] → c'est voulu (donnée invalide) ; l'erreur nomme l'attribut.
- [Le préfixe de l'orateur décale les positions des attributs] → couvert par un test dédié.
- [Un écran retiré de la pile pendant `ScreenStack.Update` fait sauter l'écran suivant pour une image] → antérieur à ce changement (la boucle `for (int i = startIndex; i < _screens.Count; i++) _screens[i].Update(gameTime);` est inchangée depuis la base de la branche) : si un écran se retire de `_screens` pendant son `Update`, les indices se décalent et l'écran qui le suivait n'est pas mis à jour à cette image. Ce changement rend le cas plus fréquent : à la fin d'une animation de fermeture, `DialogueScreen` demande sa fermeture depuis son `Update` (`EndPhase` appelle le `requestClose` donné au constructeur), et un appelant qui retire l'écran tout de suite déclenche le saut. Non corrigé ici (hors du périmètre de la revue) ; suite possible : itérer sur un instantané de la pile, ou différer les retraits demandés pendant `Update` à la fin de la boucle, comme le font les moteurs modernes pour les destructions demandées pendant une mise à jour.

## Migration Plan

Aucune migration : propriétés et éléments optionnels, valeurs par défaut identiques au comportement actuel. Retour arrière : annuler les commits du changement et le pointeur MGUI.

## Open Questions

1. Rapport entre `Viewport.Project` d'une caméra et les coordonnées du bureau MGUI, en fenêtre native, en résolution virtuelle et avec `PictureOffset` : à mesurer en tâche 1.1 (ne change ni les specs ni le découpage).
2. Le chemin de dessin de `MGTextBlock` (texte simple et formaté) permet-il d'arrêter le dessin au n-ième caractère sans toucher à la mise en page ? À lire en tâche 1.1, entrée du plan MGUI.
