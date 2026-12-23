# Proposal

## Why

Quand un écran se retire de la pile pendant son propre `Update`, la boucle de `ScreenStack.Update` saute l'écran qui le suivait pendant une image : `for (int i = startIndex; i < _screens.Count; i++) _screens[i].Update(gameTime);` (`CasaEngine/Framework/UI/ScreenStack.cs:181-182`) relit la liste après le retrait, les indices se décalent et `i++` passe par-dessus l'écran suivant. Le cas est courant : `close_screen` appelle `_context.CloseScreen(this)` depuis l'`Update` de l'écran (`DataDrivenScreen.cs:1226-1227`), branché sur `view.RemoveScreen` (`GameManager.cs:454`), et la fenêtre de dialogue animée demande sa fermeture depuis son `Update` (`add-world-anchored-dialogue-and-screen-input-policy`, `design.md`, risques). Le défaut est documenté comme limite dans ADR-0082 (`Consequences`) et `docs/engine/data-driven-screens.md` (`open_screen` et `close_screen` dans une même liste ; `close_screen` d'un écran qui n'est pas au sommet). L'auteur a approuvé et lancé la correction le 2026-12-23.

## What Changes

- `ScreenStack.Update` ne saute plus aucun écran resté sur la pile quand un écran en est retiré pendant la boucle (`Remove`, `Pop`, `Clear`), qu'il s'agisse de l'écran en cours, d'un écran au-dessous ou au-dessus de lui.
- Le reste est inchangé : un retrait reste immédiat (`Hide`, fenêtres retirées du bureau, `Top` et `Screens` à jour aussitôt) ; un écran poussé pendant la boucle est toujours mis à jour à la même image (`DataDrivenScreen.cs:441-445`) ; un écran retiré au-dessus de l'écran en cours n'est pas mis à jour.
- Conséquence visible : un écran ouvert par `open_screen` dans la même liste qu'un `close_screen` reçoit son premier `Update` à l'image de l'action, et non à la suivante.
- Aucune allocation par image ; aucune API publique ne change.

## Capabilities

### New Capabilities

- `ui-screen-stack` : ordre de mise à jour de la pile d'écrans quand des écrans y entrent ou en sortent pendant la mise à jour.

### Modified Capabilities

Aucune.

## Hors périmètre

- La boucle de `ScreenStack.NotifyScreenBounds` (`ScreenStack.cs:146-155`) a le même motif : un écran qui se retirerait dans `OnScreenBoundsChanged` ferait sauter le suivant. Aucun écran du moteur ne le fait ; noté, non corrigé.
- L'ordre décrit par le commentaire de la classe (« the topmost (drawn last, updated first) », `ScreenStack.cs:9`) ne correspond pas à la boucle, qui met à jour de bas en haut. Noté, non modifié.
- Un écran retiré puis poussé de nouveau pendant la même boucle est mis à jour une seconde fois à cette image, comme aujourd'hui.

## Impact

- Runtime : `CasaEngine/Framework/UI/ScreenStack.cs`.
- Tests : `CasaEngine.Tests/UI/ScreenStackUpdateTests.cs` (nouveau).
- Documentation : `docs/engine/data-driven-screens.md` (limite retirée), ADR-0405 (modifie la limite d'ADR-0082), index `docs/decisions/README.md`.
