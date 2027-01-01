# Proposal

## Why

Un jeu veut donner son propre aspect aux réponses d'un dialogue, ouvrir la question sur une réponse précise (« Non » par défaut, par exemple) et jouer un son quand la marque change de réponse. La boîte de dialogue du moteur ne permet aucun des trois. Le jeu devrait écrire sa propre boîte, ou contourner celle du moteur. Les moteurs modernes donnent ces possibilités (`design.md`, Sources).

### Faits vérifiés dans le code, au commit `4d46c94bb`

1. **Aspect : manque, avec une exception.**
   - `DialogueScreen.RefreshChoices` crée chaque réponse par code, `new MGButton(...)`, aligne le bouton à gauche et impose une marge verticale de 3 pixels au moins (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:1628-1642`).
   - Un style du balisage n'atteint que les éléments lus dans ce balisage : il est appliqué à la lecture (`MGUI/MGUI.Core/UI/XAML/XAMLParser.cs`, `ParseDefinition`). La documentation le dit déjà (`docs/engine/dialogue-choices-and-bitmap-fonts.md`, § 1).
   - `DialogueBoxOptions` n'a aucun réglage d'aspect.
   - **Ce qui existe déjà** : le `.uiscreen` de remplacement peut nommer un thème (`UIScreenLoader.Load`), et les réponses prennent les couleurs de ce thème. Mais tous les boutons de la boîte les prennent, et un thème ne change ni l'alignement ni la composition d'une réponse.
2. **Réponse marquée au départ : manque.** `RefreshChoices` met toujours la marque sur la première réponse (`DialogueScreen.cs:1645`). `ShowChoices` ne reçoit que les textes (`Presentation/IDialoguePresenter.cs:36`).
3. **Événement de la marque : manque.** La boîte suit la réponse marquée dans un champ privé (`_lastFocusedChoice`, `DialogueScreen.cs:74` et `:572`). `ChoiceSelected` ne part qu'à la validation. MGUI a un événement de focus pour tout le bureau (`MGDesktop.FocusedKeyboardHandlerChanged`), mais un jeu ne peut pas savoir quel bouton est quelle réponse : la liste des boutons n'est lisible que par les tests.

## What Changes

- **Un bouton modèle dans le balisage.** Le balisage de remplacement peut déclarer un `Button` nommé `btnChoice` dans `pnlChoices`. Chaque réponse en est une copie : couleurs, cadre, marges, aspect de la réponse marquée, images. Il se voit et se modifie dans l'éditeur d'écrans, comme les autres éléments.
- **La réponse marquée au départ** : `ShowChoices(labels, initialIndex)`. Sans elle, la première, comme aujourd'hui.
- **`DialogueScreen.MarkedChoice` et `MarkedChoiceChanged`** : la réponse marquée, et un événement quand la marque passe d'une réponse à une autre.
- **Dans MGUI** : pouvoir retirer un élément nommé d'un balisage lu, avant de construire la fenêtre. C'est ce qui permet d'en faire un modèle. MGUI sait déjà copier un modèle (`ContentTemplate`).
- **Aucun blocage** : un modèle désactivé, caché ou mal déclaré est signalé, et les réponses prennent l'aspect d'aujourd'hui.
- Sans ces réglages, rien ne change, et les cutscenes non plus : aucune de leurs actions ne montre de réponses. Aucun format de fichier ne change de version.

## Capabilities

### New Capabilities

- `dialogue-choices` : aspect, marque de départ et changement de marque des réponses d'une boîte de dialogue.

### Modified Capabilities

Aucune : `openspec/specs/` ne contient encore aucune capacité de dialogue.

## Impact

- Runtime : `CasaEngine/Framework/Dialogue/` (`UI/`, `Presentation/`, `Runtime/`) et `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs`. API publique additive.
- MGUI : une méthode publique sur les éléments lus, un commit et un ADR dans le sous-module.
- Éditeur : aucun code prévu. Le bouton modèle est un élément ordinaire du balisage.
- Exemple : la démo des boîtes placées (`PlacedDialogueDemo`).
- ADR-0613, `Proposed`.

## Hors périmètre

- Choix des scripts Yarn : le moteur ne les montre pas encore (limite D1 de `docs/engine/dialogue-and-fonts.md`).
- Réponse désactivée, grille ou rangée de réponses, réponse choisie par défaut après un délai.
- Un aspect différent selon la boîte : voir la question 2.
- Le son lui-même : le jeu le joue dans l'événement. Un réglage de son sur tous les boutons de l'interface serait une autre feature.
- Le cas d'une fenêtre ordinaire (`.uiscreen` lié à un modèle de vue) : elle déclare déjà ses boutons et leur aspect.

## Documentation Impact

- **Engine** : `docs/engine/dialogue-choices-and-bitmap-fonts.md` (§ 1, tableau des noms, § 5), `docs/engine/dialogue-and-fonts.md`.
- **Editor** : `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, une phrase et un lien.
- **Architecture** : `docs/architecture/dialogue-and-fonts.md`.
- **Tutorials** : aucun.
- **ADR** : ADR-0613 et son index ; un ADR dans `MGUI/Docs/decisions/`, numéro à réserver au début du code.
- **Screenshots** : une capture de la démo.
- **Examples** : `PlacedDialogueDemo`, avec sa description.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` et la ligne S23 de `docs/documentation-coverage.md`.

Statut : **proposé le 2027-01-01**, corrigé le même jour après une relecture indépendante. Accepté par l'auteur le 2027-01-01, avec les quatre recommandations de `design.md`.
