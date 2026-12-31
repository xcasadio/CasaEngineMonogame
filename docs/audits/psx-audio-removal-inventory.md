# Inventaire : qui utilise la puce sonore PSX du moteur

- Date : 2026-12-26. Moteur lu à `79c51372d`. C'est une photo : les branches bougent, refaire la recherche avant le retrait.
- Sert au plan [remove-psx-audio](../../openspec/changes/archive/2026-12-31-remove-psx-audio/tasks.md), qui ne nomme pas les projets (ADR-0448). Suite de [psx-audio-audit.md](psx-audio-audit.md).
- Méthode : `git grep` des noms de la puce dans les copies de travail, fichiers non suivis compris, en lecture seule. **Aucun build, aucun test, aucune conversion.**

## 1. Correspondance

| Nom dans le plan | Dépôt | Fichiers à changer |
|---|---|---|
| Convertisseur A | `ff7-casaengine-project` | `src/converter/Converter.csproj:23-27` et les sources qui utilisent la puce ; `tools/spu-check/` ; `src/FF7.Tests/MenuSoundRendererCommandTests.cs` |
| Convertisseur B | `dbz-legends-decomp` | dans `custom-tools/DbzLegendsConverter/DbzLegendsConverter/` : `DbzLegendsConverter.csproj`, `SequenceRenderer.cs`, `AdsrEnvelope.cs` ; `.gitmodules` ; son ADR-0010 |
| Troisième portage, plus tard | `ff9-casaengine-project` | Aucun maintenant. Il garde des fichiers hérités qui citent la puce, mais ne les compile pas (`src/converter/Converter.csproj`) |
| Quatrième portage, hors du plan | `alundra-casaengine-project-converter` | Aucun : il ne cite pas la puce |

`RacingGame` ne la cite pas non plus. **Aucune copie de travail de jeu n'appelle l'API retirée** (`TryCreatePsxSpu`, `IPsxSpuHost`, `PsxSpuPort`, `TrySetPsxSpuBus`).

## 2. Deux versions de la puce

`32cff068a` a changé le générateur de bruit de `PsxSpu.cs`. Les quatre autres fichiers de calcul sont les mêmes partout.

| Version | Moteur épinglé | Qui |
|---|---|---|
| Nouvelle | `56f758009`, `bd3869c06` | FF7 : `main` et les branches créées depuis |
| Ancienne | `2dd0bc7e5` et avant | FF7 : coordinateur et branches plus anciennes |
| Ancienne | `e823e3449`, `436f4d624`, `b3dc93ee3` | DBZ : `battle-sound-plan`, `vs-ai`, `vs-ki-hits`, `vs-super`, `vs-mode` |

Les moteurs épinglés par ces branches de DBZ ne sont pas dans `main` du moteur.

## 3. FF7

- Son `main` est à `a0c19b4`.
- Branches vivantes avec une copie de travail : `chantier/battle`, `xcasadio/coordinator-ff-psx-conversion`, `i12-sprites`, `i13-sounds`, `claude/battle-sound-test`, `claude/battle-summons-i4b`, `claude/battle-magic-replays`, `claude/limits-all`, `claude/magic-cameras`, `claude/editor-inventory`, `claude/scene-settings-save`, `claude/summon-effects`, `claude/summon-fx-b`, `claude/summon-fx-c`.
- **Session à prévenir** : le coordinateur FF PSX (`xcasadio/coordinator-ff-psx-conversion`). Il prévient ses agents.
- Risque de conflit : les sessions du son de combat touchent les mêmes sources du convertisseur.

## 4. DBZ

- Le convertisseur **n'est pas dans `main`** (`db28161`). Il vit sur une suite de branches. La plus avancée est `xcasadio/vs-mode` (`2462ff5`, 435 commits après `main`).
- `vs-mode` contient déjà : `casaengine-project-converter`, `battle-sound-plan`, `battle-flight-plan`, `vs-select`, `vs-hud-screen`, `vs-melee`, `vs-ai`, `vs-ki-hits`, `vs-teams-hud`.
- Quatre branches ont chacune un commit absent de `vs-mode` : `fighter-sprite-plan`, `vs-ki`, `vs-super`, `vs-super-ground-follow`.
- **Conseil** : faire le passage au-dessus de `vs-mode`. Rien n'est bloqué, et la fusion dans `main` l'emportera.
- **Sessions à prévenir** : celle de `vs-mode`, puis celles des branches ci-dessus qui travaillent encore.

## 5. Branches du moteur

- Aucune n'ajoute d'usage de la puce.
- Ces branches changent la ligne de déclaration de `SoftwareAudioBackend`, où `IPsxSpuHost` est cité : `animation2d-event-at-zero`, `bound-screen-scale`, `cutscene-animation-tracks`, `dbz-engine-union`, `dbz-engine-union-main`, `dbz-engine-union-wip`, `effect-uv-tracks`, `input-rebinding`, `input-sequence-plan`, `options-engine-plans`, `release-view-render-host`, `ui-animation-step`, `ui-every-gamepad`, `ui-screen-class`, `ui-screen-parameters-plan` (toutes sous `xcasadio/`), et deux branches `backup/`.
- Leur fusion avec le retrait donnera un petit conflit : garder leur ajout, retirer `IPsxSpuHost`.

## 6. Limites

- Seules les branches locales et les copies de travail de cette machine sont lues.
- Une session peut être fermée alors que sa copie de travail existe encore : la liste dit quoi vérifier, pas qui travaille en ce moment.
