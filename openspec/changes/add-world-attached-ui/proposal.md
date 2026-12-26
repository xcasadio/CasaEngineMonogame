# Proposal

## Why

Un jeu affiche souvent un élément d'interface au-dessus d'un point du monde : un texte flottant, le nom d'un personnage, une jauge, un marqueur. L'élément garde une taille constante à l'écran et suit ce point quand la caméra bouge. Unity le fait avec un `Canvas` et `Camera.WorldToScreenPoint`, Unreal avec un `WidgetComponent` en espace écran, Godot avec un `Control` et `Camera3D.unproject_position`.

CasaEngine ne l'offre pas. Un écran place ses éléments en pixels de conception, et rien ne les relie à une position du monde. `WorldUIComponent` dessine un écran sur une surface dans la scène : la taille y change avec la distance, ce n'est pas le même besoin.

Un jeu qui projette lui-même un point pendant son `Update` obtient un placement faux d'une image : depuis ADR-0350, les entités et la caméra sont dessinées à une pose interpolée, qui n'existe que pendant le dessin (`CasaEngineGame.OpenRenderScopes`, `CasaEngine/Framework/Application/CasaEngineGame.cs:814`, appelé par `Draw`). Le placement doit donc être fait par le moteur, au moment du dessin.

**Règle de toutes les décisions (décision de l'auteur du 2026-12-22) :** on implémente les features comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On n'ajoute pas au moteur d'exception de feature qui ne soit pas moderne, et le code d'un jeu ne contourne pas les features du moteur.

**Règle du temps :** aucune durée n'est comptée en images. L'attache n'a pas de durée propre : l'apparition, la montée et la fin d'un texte flottant sont des animations d'interface existantes, en secondes, ou le code du jeu. Un écran piloté par les données les déclare dans `ui_animations` et les joue par `play_animation` (ADR-0345) ; un écran écrit en C# utilise l'API d'animation de MGUI.

## What Changes

- **Attache au monde d'un élément d'un écran XAML.** Un élément nommé suit un point fixe du monde, une entité, ou un os d'une entité. Le code du jeu donne la source, comme il donne déjà les valeurs.
- **Placement au dessin.** Chaque vue place ses éléments avec sa propre caméra, à la pose présentée, juste avant de dessiner son interface. Aucune image de retard, aucune allocation, aucune mise en page.
- **Règles d'affichage en données.** Un nouveau champ `world_attachments` du `.uiscreen` porte, par élément : le pivot, le décalage en pixels de conception, les bornes (aucune, retenir, cacher) avec leurs marges, et ce que devient l'élément si sa cible disparaît.
- **Point derrière la caméra :** l'élément n'est pas dessiné.
- **Éditeur d'écrans :** l'aperçu place l'élément à un point d'essai, et l'inspecteur règle ces champs avec annulation et enregistrement.
- **Démo :** une scène à deux vues, avec un point fixe, une entité qui bouge, un os et plusieurs textes réutilisés.
- **Documentation et ADR-0435** (`Proposed`).

Aucun changement incompatible : le champ est optionnel, et un écran sans attache se lit, s'écrit et se dessine comme avant.

### Hors périmètre

- Le contenu : le texte, son montant et sa montée restent au jeu.
- Une taille qui change avec la distance, l'occlusion par la scène, le tri des éléments par profondeur, une flèche de direction pour une cible hors de l'écran.
- L'évitement entre deux éléments attachés au même point.
- Une attache sur une fenêtre entière, ou sur un écran construit en C# sans XAML.
- Un point d'attache déclaré qui n'est pas un os (ADR-0395) : à ajouter plus tard si un jeu le demande.

## Capabilities

### New Capabilities

- `world-attached-ui` : source de l'attache, placement par vue, bornes, cible perdue, champ `world_attachments`.

### Modified Capabilities

- `screen-editor` : aperçu et réglage des attaches, enregistrement du `.uiscreen` quand elles ont changé.

## Impact

- **Runtime** : `CasaEngine/Framework/UI/` (`IUIViewRuntime`, `UIRoot`, `ScreenStack`, `XamlUIScreenBase`, nouveaux types d'attache), `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine/Framework/Rendering/DefaultUICompositionService.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs` (un compteur interne de sorties du monde).
- **Éditeur** : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, `CasaEngine.EditorServices/ScreenEditor/` (commandes, aperçu, `UIScreenDocumentFileWriter`), `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs` (aperçu, sélection, enregistrement), `CasaEngine.Editor/Controls/UIScreenInspectorPanel.cs`, `CasaEngine.Editor/GameEditor.cs`.
- **MGUI** : aucun changement. `RenderTransform.Translation` et `Visibility` suffisent.
- **Tests** : `CasaEngine.Tests/UI/`, `CasaEngine.Tests/Rendering/DefaultUICompositionServiceTests.cs`, tests de l'éditeur d'écrans.
- **Démo** : `CasaEngine.Demos/Demos/`.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/ui-screens.md` (section « World attachments », usage, recette de plusieurs textes, limites, qui écrit le `.uiscreen`) ; `docs/engine/data-driven-screens.md` (le champ de l'enveloppe).
- **Editor** : `docs/editor/ui-screens-editor.md` (aperçu, réglage, enregistrement), `docs/editor/ui-screen-editor/screen-authoring-conventions.md` et `architecture.md`.
- **Architecture** : `docs/architecture/ui-screens.md` (qui écrit le `.uiscreen`) ; l'ordre du dessin de l'interface est complété dans `docs/engine/ui-screens.md`.
- **Tutorials** : `docs/tutorials/ui-screen.md`, une courte étape « nom au-dessus d'une entité ».
- **ADR** : ADR-0435, `Proposed`, et l'index `docs/decisions/README.md`.
- **Screenshots** : une capture de la démo à deux vues, une de l'aperçu de l'éditeur.
- **Examples** : la démo « World-attached UI ».
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, ligne S24 de `docs/documentation-coverage.md`.
