# Proposal

## Why

Un écran piloté par les données (`.uiscreen` sans code, `DataDrivenScreen`) ne peut aujourd'hui ni jouer une animation, ni réagir à une entrée autre que Submit et Cancel, ni enchaîner une action à la fin d'un temps donné. Pourtant MGUI a déjà un moteur d'animation piloté par le temps et un format JSON pour un arbre d'animation entier (`MGUI/MGUI.Core/UI/Animation/KeyFrames/UIAnimationSerializer.cs`). Mais ces animations ne se lancent que par code : l'ADR-0011 de MGUI classe « XAML triggers and declarative storyboards » hors périmètre, et aucun code de CasaEngine ni de l'éditeur ne les utilise.

Le besoin vient du dépôt dbz-legends-decomp, changement `add-casaengine-project-converter` (étude du 2026-12-22). Un écran titre de menu enchaîne un fondu d'entrée, des glissements et un texte qui clignote. Il se quitte sur un bouton précis, ou tout seul au bout d'un délai. Les menus suivants du même jeu ont les mêmes besoins. Le besoin est formulé ici de façon générique : rien de propre à DBZ n'entre dans le moteur ni dans l'éditeur.

**Règle de toutes les décisions (décision de l'auteur du 2026-12-22) :** « Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites "moderne" dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. » Ici, cela veut dire des animations d'interface déclarées en données et pilotées par le temps, comme un Animator sur un Canvas dans Unity ou un AnimationPlayer sur un Control dans Godot.

## What Changes

- **Animations déclarées dans l'enveloppe** (décision de l'auteur : dans le `.uiscreen`). Un nouveau champ `ui_animations` liste des animations nommées. Chacune porte un arbre d'animation au format JSON de `UIAnimationSerializer`, déjà existant (storyboard, séquence, délai, propriété, keyframes, répétition). Les éléments visés sont désignés par leur nom XAML. L'arbre est vérifié au chargement de l'écran : une erreur fait échouer le chargement en nommant l'enveloppe.
- **Nouvelle action `play_animation`**, avec `target` = nom d'une animation déclarée. Elle démarre l'animation et la liste d'actions continue tout de suite, comme `fade_screen`. Elle est permise dans `on_open_command` et avant un `wait_fade`.
- **Commande de fin d'animation** (décision de l'auteur : le délai d'inactivité passe par la fin d'une animation). Une animation peut nommer une `completed_command`, lancée quand elle se termine. Rien n'est lancé si l'animation est annulée (écran fermé, animation relancée). Le délai d'inactivité d'un écran titre est ainsi la durée de son animation : il n'y a pas de notion de minuteur.
- **Commandes liées à une entrée** (décision de l'auteur). Un nouveau champ `input_commands` relie une entrée nommée du `ButtonsMapping` UI du projet (ADR-0080) à une commande. La commande se lance à l'appui, jamais en répétition, et seulement quand l'écran est en haut de la pile. Elle suit les mêmes règles qu'un clic sur un bouton.
- **Temps, pas frames.** Les animations avancent avec l'horloge du desktop MGUI (`UIAnimationClock`), alimentée par le temps écoulé de chaque image. Toutes les durées sont en secondes. Aucun champ ne compte des images.
- **Éditeur d'écrans** (décision de l'auteur : conservation et aperçu) :
  - les champs `ui_animations` et `input_commands` sont conservés à l'enregistrement ;
  - l'aperçu runtime peut jouer une animation déclarée, puis la remettre à zéro.

  L'édition des animations (timeline) est un changement suivant.
- **Sample** : un écran de `Projects/PixelUiSample` qui montre une entrée animée, un clignotement, une sortie sur une entrée nommée et une sortie automatique en fin d'animation.
- **Documentation et ADR** : `docs/engine/data-driven-screens.md`, la doc de l'éditeur d'écrans, et un ADR pour le format des deux champs et de l'action.

Aucun changement incompatible : les deux champs sont optionnels et vides par défaut, et un `.uiscreen` existant se lit et se réécrit à l'identique.

## Capabilities

### New Capabilities

- `ui-screen-animations` : animations nommées déclarées dans l'enveloppe d'un écran piloté par les données. Couvre leur vérification au chargement, leur lecture par `play_animation`, leur commande de fin, et ce qui se passe à la fermeture de l'écran.

### Modified Capabilities

- `ui-screen-commands` :
  - les types d'action reconnus passent de sept à huit (`play_animation`) ;
  - `play_animation` est permise dans `on_open_command` et avant un `wait_fade` ;
  - nouveau champ d'enveloppe `input_commands`, vérifié au chargement, qui demande un projet avec un UIInputMapping.
- `screen-editor` :
  - les champs d'un écran piloté par les données conservés à l'enregistrement incluent `ui_animations` et `input_commands` ;
  - l'aperçu runtime peut jouer une animation déclarée.

## Impact

- **Runtime** :
  - `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs` : lecture des deux champs, erreurs de format ;
  - `UIScreenCommandData.cs` : type `play_animation` et son nom ;
  - `CasaEngine/Framework/UI/DataDrivenScreen.cs` : vérifications au chargement, exécution de `play_animation`, commande de fin, commandes d'entrée ;
  - `UIScreenActionContext.cs` et `UIRoot.cs` / `UINavigationInput.cs` : lecture d'une entrée nommée du mapping UI.
- **MGUI** : `UIAnimationSerializer` et `UIAnimation.Completed` sont utilisés tels quels. Une correction s'est ajoutée pendant l'implémentation (tâche 6.1). Un groupe imbriqué dans un autre comptait pour une durée nulle, donc le parent finissait avant lui. Le correctif est sur la branche MGUI `xcasadio/nested-group-length` (`51396cde`), et le pointeur du sous-module avance.
- **Éditeur** :
  - `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` : écriture des deux champs ;
  - `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs` : jouer et remettre à zéro une animation.
- **Tests** : `CasaEngine.Tests/UI/` (sérialisation de l'enveloppe, vérifications et exécution de `DataDrivenScreen`) et les tests de l'éditeur d'écrans.
- **Sample** : `Projects/PixelUiSample`.
- **Docs** : `docs/engine/data-driven-screens.md`, `docs/editor/ui-screen-editor/`, un ADR dans `docs/decisions/`.
- Aucune nouvelle dépendance.
