# Proposal

## Why

**Décisions de l'auteur (2026-12-31)** : la police est **Liberation Sans** (SIL OFL 1.1), livrée avec sa licence ; l'historique git n'est pas réécrit.

Chaque jeu publié avec le moteur contient aujourd'hui des polices de Microsoft, et le dépôt ne contient aucune autorisation de les distribuer. L'auteur a décidé, le 2026-12-31, de les remplacer par une police libre proche, à largeur variable. Source : `docs/audits/assets-and-packaging-audit.md`, section 5.3, point P1.

## Faits vérifiés

- `CasaEngine/Framework/Application/CasaEngineGame.cs:782` lit `Content/Fonts/tahoma.ttf` : c'est la police du texte des jeux et du calque de débogage. `CasaEngine/Content/Content.mgcb:43` la copie. `tahomabd.ttf` est suivie par git, mais aucun code ne la lit.
- `CasaEngine/Framework/UI/UIRoot.cs` enregistre cette police sous le nom de famille « Arial », en style normal seulement. Ce nom vient de `CasaEngine/Framework/UI/Backend/MonoGame/CasaRuntimeBackendServices.cs:32`.
- MGUI suit quatre fichiers Arial (`MGUI/MGUI.Core/Content/Fonts/ttf/`) et construit 42 `.spritefont` à partir de l'Arial installée sur la machine qui compile. `FontManager.cs:40` ne connaît que la famille « Arial ».
- L'interface de l'éditeur utilise déjà JetBrains Mono (`CasaEngine.Editor/GameEditor.cs:455-483`). Elle ne change pas, sauf là où elle montre l'interface d'un jeu.
- `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs:49-53` lit Arial dans le dossier Windows, sans la distribuer.
- `CasaEngine/Content/Fonts/JetBrainsMono/OFL.txt` existe, mais n'est pas copié avec la police.
- Aucun écran XAML de ce dépôt ne nomme « Arial » ni « Tahoma ». Une famille inconnue retombe sur la famille par défaut (`FontManager.GetFontFamilyOrDefault`).
- Un `.spritefont` peut désigner un fichier de police placé à côté de lui : vérifié le 2026-12-31 avec le `mgcb` du dépôt et `LiberationSans-Regular.ttf`.

## Polices comparées

Mesure : 161 textes réels de 37 écrans XAML du dépôt. La largeur est rapportée à celle de Tahoma, entre parenthèses le plus petit et le plus grand rapport d'un texte.

| Police | Licence lue | Largeur | Taille d'un fichier | Aspect |
|---|---|---|---|---|
| **Liberation Sans 2.1.5** (conseillée) | SIL OFL 1.1 | ×1,022 (0,967 à 1,158) | 401 Ko | celui d'Arial, mêmes largeurs qu'Arial sur ces textes |
| DejaVu Sans Condensed 2.37 | Bitstream Vera, avec ajouts Arev et domaine public | ×1,016 (0,940 à 1,061) | 664 Ko | le plus proche de Tahoma |
| Noto Sans | SIL OFL 1.1 | ×1,054 (0,955 à 1,107) | 607 Ko | neutre, plus large |

Les trois licences permettent de livrer la police dans un jeu, même vendu, si leur texte l'accompagne. Sources : <https://github.com/liberationfonts/liberation-fonts>, <https://github.com/dejavu-fonts/dejavu-fonts>, <https://github.com/notofonts/latin-greek-cyrillic>.

Le conseil est Liberation Sans : une seule famille, avec ses quatre styles, remplace les deux polices, et les écrans MGUI conçus pour Arial gardent leurs largeurs. Le reste du plan ne dépend pas de ce choix, sauf les noms de fichiers.

## What Changes

- MGUI livre Liberation Sans à la place d'Arial. Sa famille intégrée s'appelle désormais `Sans`, un nom qui ne dépend plus de la police choisie. **BREAKING** pour un code qui demande la famille « Arial » par son nom.
- Le moteur lit Liberation Sans à la place de Tahoma.
- Les gizmos de l'éditeur ne lisent plus la police du dossier Windows.
- Le texte de licence de chaque police livrée est dans `Licences/` et à côté de la police dans le jeu.
- Un test refuse toute police livrée sans texte de licence.

## Hors périmètre

- L'historique de git. Supprimer les fichiers ne les retire pas des anciens commits d'un dépôt public. Les en retirer obligerait à réécrire l'historique, ce qui est irréversible et casse toutes les copies du dépôt : l'auteur a décidé, le 2026-12-31, de ne pas le faire.
- Réduire les 32 Mo de polices converties de MGUI.
- Donner aux jeux de vrais styles gras et italique : seul le style normal est enregistré aujourd'hui, et cela ne change pas.

## Capabilities

### New Capabilities

- `shipped-fonts` : quelles polices le moteur livre, sous quel nom, et avec quelle licence.

### Modified Capabilities

Aucune.

## Impact

- **MGUI** (sous-module, commit et ADR chez lui) : `MGUI.Core/Content/`, `MGUI.Shared` (`FontManager`), `MGUI.Samples`, `MGUI.Editor.Host`, `MGUI.Tests`.
- **Moteur** : `CasaEngine/Content/`, `CasaEngineGame.cs`, `CasaRuntimeBackendServices.cs`. **Éditeur** : `TransformGizmoComponent.cs`. **Tests** : ceux qui lisent `arial.ttf` ou `tahoma.ttf`, et les empreintes de pixels par machine.
- **Jeux existants** : aucun fichier à refaire, aucun convertisseur à changer. Les textes qui utilisent la police par défaut changent un peu de largeur ; les textes en police bitmap ne bougent pas. Un jeu qui nomme « Arial » dans un écran reçoit la police par défaut. Un script qui la nomme doit écrire `Sans`.

Écrans du dépôt à revoir, car ils ont des largeurs fixes et la police par défaut :

- **SampleProject** : `sample-inventory` (17 textes, 11 largeurs fixes, le plus exposé), `sample-options`, `main-menu`, `menu-popup`, `sample-popup`.
- **RPGDemo** : `TitleScreen`, `MainHUD`, `GameOverScreen`.
- **Démos** : `pause-menu`, `world-dialogue-menu`, `color-pipeline-panel`, `debug-tools-hud`, `blending-controls`, `demo-help`, `demo-hint`, `frozen-frame-gauge`, `screen-effect-coverage-hud`, `screen-effect-smoke-hud`, `screen-feedback-marker`, `screen-veils-hud`, `split-screen-offset-view`, `ui-overlay-hud`.
- **Autres samples** : `beeps` (VideoAudioSample), `clip` (VideoSample).

## Documentation Impact

- **Engine** : le guide de l'interface de jeu cite la police par défaut et le nom `Sans`.
- **Editor** : aucun changement de comportement.
- **Architecture** : `docs/architecture/application-and-game-loop.md` cite `tahoma.ttf`.
- **Tutorials** : aucun.
- **ADR** : ADR-0600 (polices livrées et leurs licences) ; dans MGUI, ADR-0065 (famille intégrée `Sans`).
- **Screenshots** : celles qui montrent du texte de jeu, si la tâche 2.2 constate un écart visible.
- **Examples** : aucun nouveau sample ; les samples existants servent de contrôle.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, ligne de l'interface de jeu dans `docs/documentation-coverage.md`.
