# Proposal

## Why

Une scène peut demander deux répliques à l'écran en même temps, à des places choisies, pendant qu'un décompte tourne et que le joueur marche. Le moteur ne le permet pas : la boîte de dialogue se place seule, elle est modale, et le texte d'une ligne est fixe. Aujourd'hui, un jeu devrait écrire sa propre boîte. Les moteurs modernes donnent ces trois possibilités (`design.md`, Sources).

### Faits vérifiés dans le code, au commit `57211a653`

- La boîte est modale : `IsModal => true` (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:485`).
- Sa place est soit automatique, centrée en bas (`DialogueScreen.cs:794`), soit celle d'un point du monde (`Anchor`, `:314`). Aucun rectangle ne peut être donné.
- La pile ne met pas à jour les écrans placés sous un écran modal (`CasaEngine/Framework/UI/ScreenStack.cs:336`) : une première boîte cesse d'écrire dès qu'une seconde s'ouvre.
- Le texte est fixé quand la ligne est donnée. Une variable Yarn est remplacée une seule fois, à ce moment.
- Aucune action de cutscene ne montre une réplique (`CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`).
- Sous un écran modal, le clavier et la souris du jeu sont coupés (`CasaEngine/Framework/Input/InputRouter.cs:392`), **mais pas la manette** (`CasaEngine/Framework/Input/PlayerInput.cs:148`).

### Hypothèses, à vérifier par la tâche citée

- Restaurer dans le lecteur de balises l'espace que Yarn avale après une balise `[value …/]` suffit (tâche 1.5). Le défaut est constaté avec Yarn Spinner 3.2.1.
- Une boîte de l'aperçu se dessine par le chemin existant de l'UI des vues de l'éditeur (tâche 3.2). Ce chemin est lu dans le code, pas exécuté.

## What Changes

- **Une boîte dans un rectangle** : `DialogueScreen.Placement`, en pixels de la résolution de référence de l'interface. Exclusif avec l'ancrage au monde.
- **Plusieurs boîtes vivantes** : une boîte peut ne plus être modale. Les autres continuent d'écrire et de s'animer. Une seule reçoit les touches. Le jeu choisit si le joueur peut bouger.
- **Des valeurs vivantes** : `[value=clock format=time/]` dans une ligne montre une valeur nommée, relue à chaque mise à jour, sans relancer la frappe ni changer la taille de la boîte.
- **`World.DialogueBoxes`** : ouvrir, retrouver et fermer une boîte par son nom, et donner les valeurs.
- **Deux actions de cutscene** : `ShowDialogue` et `CloseDialogue`, avec leur édition, leur barre sur la frise et leur aperçu.
- Sans ces réglages, tout reste comme aujourd'hui. Aucun format existant ne change de version.

## Capabilities

### New Capabilities

- `dialogue-boxes` : place, coexistence, touches, blocage du joueur et durée de vie des boîtes.
- `dialogue-live-values` : balise, formats et largeur réservée des valeurs.
- `dialogue-box-editing` : édition et aperçu des boîtes d'une cutscene.

### Modified Capabilities

- `cutscene-actions` : `ShowDialogue` et `CloseDialogue`.
- `ui-screen-input-policy` : un écran peut ne pas attendre de touches ; un écran non modal ne gèle pas ceux du dessous.

## Impact

- Runtime : `CasaEngine/Framework/Dialogue/`, `UI/` (pile et navigation), `Input/`, `Scene/World/`, `Cutscenes/`. API publique additive.
- Édition : `CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/`.
- Exemple : une démo dans `CasaEngine.Demos`.
- ADR-0547, `Proposed`.

## Hors périmètre

- Choix Yarn, système de localisation, voix, aspect de la boîte.
- Valeurs textuelles, formats écrits par l'auteur, séparateur de milliers.
- Ancrage au monde dans une action de cutscene : il reste disponible par script.
- Placement d'une boîte à la souris dans l'éditeur.
- Manette non coupée sous les écrans modaux existants : constaté, à décider à part (`design.md`, Points ouverts).

## Documentation Impact

- **Engine** : `docs/engine/dialogue-choices-and-bitmap-fonts.md`, `dialogue-and-fonts.md`, `ui-screens.md`, `input.md`, `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md`.
- **Editor** : `docs/editor/cutscene-editor.md`.
- **Architecture** : `docs/architecture/dialogue-and-fonts.md`, `ui-screens.md`, `input.md`, `cutscenes.md`.
- **Tutorials** : aucun nouveau ; `docs/tutorials/cutscene.md` reste juste.
- **ADR** : ADR-0547 et son index.
- **Screenshots** : une capture de la démo, une de la frise.
- **Examples** : la démo, avec `docs/engine/demos-and-samples.md` et `demos-main-menu.md`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` et lignes S22, S23 et S24 de `docs/documentation-coverage.md`.

Statut : **en attente d'approbation**. Aucun code n'est écrit.
