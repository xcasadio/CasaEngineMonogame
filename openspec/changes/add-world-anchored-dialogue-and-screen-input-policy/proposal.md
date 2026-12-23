# Proposal

## Why

Un projet qui se sert du moteur doit afficher ses dialogues comme le fait un moteur moderne : une bulle placée au-dessus du personnage qui parle et qui le suit, un texte tapé à une vitesse en caractères par seconde, avec des pauses, une ouverture et une fermeture animées. Il doit aussi écrire ses menus en code (logique de jeu) tout en se servant de la navigation de l'UI du moteur. La boîte de dialogue du moteur ne sait rien de cela aujourd'hui, et seul un écran piloté par les données peut suspendre la navigation.

Faits vérifiés à `main` = `77bbb39fd` :

- `DialogueScreen` pose la ligne entière d'un coup (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:357-368`, `SetText` `:367`) ; fenêtre de largeur fixe entre 320 et 720 pixels, centrée et ancrée en bas (`:145-152`, `ResizeToFitContent` `:337-352`) ; aucune frappe progressive ni ancrage sur le monde (recherche `typewriter|reveal|visibleChar|charactersPerSecond|WorldPosition` dans `CasaEngine/Framework/Dialogue` : aucun résultat) ; `Update` non surchargé (`UIScreenBase.cs:55` est vide).
- Le balisage d'une ligne est déjà analysé (syntaxe Yarn) et porté par `DialogueLine.Attributes` (`CasaEngine/Framework/Dialogue/Runtime/DialogueLine.cs:23-37`, `YarnLineTextParser.cs:5-15`), mais `DialogueScreen` ne le lit pas.
- `MGTextBlock` (MGUI) n'a pas de limite de caractères visibles (recherche `visiblechar|maxvisible|typewriter` dans `MGUI/MGUI.Core` : aucun résultat pertinent) ni de balise d'espace fixe (balises : `FormattedTextScanner.cs:913-967`).
- Aucune aide monde → écran (recherche `WorldToScreen|ProjectToScreen|ScreenAnchor` : aucun résultat) ; `Viewport.Project` est déjà utilisé (`CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:132`).
- La suspension de la navigation et les directions ne viennent que d'un `DataDrivenScreen` (`CasaEngine/Framework/UI/ScreenStack.cs:36`, `:42-43`), qui est scellé (`DataDrivenScreen.cs:40`). `IUIScreen` est public (`IUIScreen.cs:10-46`).
- Déjà présent, rien à ajouter : polices bitmap BMFont (`BitmapFont`, ADR-0036 ; `BitmapFontLoader.cs:34`) acceptées par `DialogueScreen` par un nom de famille (`DialogueScreen.cs:80-95`) ; API d'animation de MGUI en secondes, utilisée par `DataDrivenScreen` (ADR-0334).

## What Changes

- **Texte révélé** : `DialogueScreen` tape la ligne en caractères par seconde ; le balisage `[speed=c]…[/speed]` change la vitesse sur une plage et `[pause=s/]` marque une pause en secondes ; la mise en page est celle du texte complet ; le jeu termine la frappe d'un coup et est prévenu de sa fin. Vitesse par défaut 0 = texte entier d'un coup (comportement actuel).
- **Caractères visibles dans MGUI** : `MGTextBlock` gagne une limite de caractères dessinés qui ne change pas la mise en page, par un changement propre au sous-module MGUI (ses règles), puis le pointeur du sous-module est mis à jour.
- **Projection d'un point du monde sur l'UI** : une aide générique donne la position sur le bureau de l'UI d'un point du monde vu par une caméra, utilisable par tout écran.
- **Boîte ancrée** : `DialogueScreen` peut suivre un point du monde (entité plus décalage, ou point fixe), avec un pivot, une queue optionnelle (élément du balisage) du côté choisi par le jeu, une largeur qui suit le texte entre deux bornes et un maintien dans l'écran. Sans ancrage, placement actuel inchangé.
- **Ouverture et fermeture animées** de la boîte : échelle et opacité en secondes, courbe nommée ; la frappe commence à la fin de l'ouverture, la fermeture attend la fin de son animation. Par défaut, aucune animation.
- **Politique d'entrée de tout écran** : un écran écrit en code peut suspendre la navigation (clavier, manette et souris, comme ADR-0335) et choisir les directions qui naviguent (comme ADR-0337), par une interface optionnelle ; `DataDrivenScreen` garde son comportement. La boîte suspend la navigation pendant ses animations.
- **Démo, documentation et ADR** (un par décision).

Aucun changement incompatible : un projet existant se charge et se comporte comme avant.

### Points à valider par l'auteur (les specs suivent les recommandations)

| Réf | Question | Recommandation |
|---|---|---|
| Q1 | Caractères cachés : (a) limite dans `MGTextBlock` (changement MGUI) ; (b) sans MGUI, runs de texte dont la fin est en opacité 0, reconstruits à chaque caractère | **(a)** : modèle de TextMeshPro (`maxVisibleCharacters`) et de Godot (`visible_characters`), sans allocation ni remise en page par caractère. |
| Q2 | Espace de largeur fixe `[space=n]` (pixels de la police) : (a) balise de texte formaté dans le même changement MGUI ; (b) hors périmètre | **(a)** si le besoin est confirmé (TextMeshPro a `<space>`) ; sinon (b). |
| Q3 | Côté de la queue : (a) choisi par le jeu (`None`, `Left`, `Right`) ; (b) choisi par le moteur selon la place | **(a)** : aucune règle inventée. |
| Q4 | Animations de la boîte : (a) propriétés réglées par le code ; (b) clés de l'enveloppe du `.uiscreen` de remplacement | **(a)**, (b) plus tard si besoin. |
| Q5 | Politique d'entrée : (a) interface optionnelle lue par la pile d'écrans ; (b) membres ajoutés à `IUIScreen` (rupture pour les implémentations externes) | **(a)**. |
| Q6 | Bulle non modale (qui laisse passer l'entrée de jeu) : la boîte est modale (`DialogueScreen.cs:131`). Besoin ? | Hors périmètre tant qu'aucun besoin n'est exprimé. |

## Capabilities

### New Capabilities

- `dialogue-window` : présentation d'une ligne de dialogue par la boîte du moteur — frappe progressive et son balisage, ancrage sur un point du monde, queue, largeur, ouverture et fermeture animées.
- `ui-world-anchor` : projection d'un point du monde vers les coordonnées de l'UI pour placer un élément d'écran.
- `ui-screen-input-policy` : suspension de la navigation et directions acceptées, déclarées par n'importe quel écran de la pile.

### Modified Capabilities

Aucune. (`ui-screen-commands` décrit les commandes de `DataDrivenScreen` ; son comportement ne change pas.)

## Impact

- **Runtime** : `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs` (et `DialogueScreen.xaml` pour les éléments de queue optionnels), un type pur de calcul de la frappe dans `CasaEngine/Framework/Dialogue/Presentation/`, une aide de projection dans `CasaEngine/Framework/UI/`, `UIScreenBase.cs`, `DataDrivenScreen.cs`, `ScreenStack.cs`, une interface publique nouvelle.
- **MGUI** : `MGTextBlock` (et le texte formaté si Q2 (a)), par un plan du sous-module ; pointeur mis à jour ici.
- **Tests** : `CasaEngine.Tests/UI/`, tests de la boîte de dialogue.
- **Démo** : `CasaEngine.Demos/Demos/` (nouvelle, ou `UIOverlayDemo.cs`, qui ouvre déjà un `DialogueScreen`, `:42-43`, `:120-123`).
- **Docs** : `docs/engine/dialogue-choices-and-bitmap-fonts.md`, `docs/engine/data-driven-screens.md`, ADR dans `docs/decisions/` (dernier : 0344).
- Aucune nouvelle dépendance. Aucun changement de l'éditeur.
