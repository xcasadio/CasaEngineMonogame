# Proposal

## Why

Le 2026-12-23, un `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` lancé dans un autre worktree a porté son `testhost.exe` à 10 000 objets USER (quota Windows par processus), ce qui a fait tomber le shell de Windows (`Win32Exception 1158`, redémarrage forcé). Les mesures faites depuis montrent que tout processus de test de `CasaEngine.Tests` et de `MGUI.Tests` fuit des objets USER dès la découverte des tests, qu'un test graphique soit lancé ou non.

### Faits mesurés (code d'`origin/main` `eb07889f0`, un groupe à la fois, sans parallélisation, chien de garde externe à 2 000)

| Projet | Filtre | Tests | Objets USER (max) | Fin |
|---|---|---|---|---|
| CasaEngine.Tests | aucun test ne correspond | 0 | 878 en 1,5 s | normale |
| CasaEngine.Tests | `Core` | 23 | 956 | normale |
| CasaEngine.Tests | `Input` | 180 | 1 082 | normale |
| CasaEngine.Tests | `Physics` | 216 lancés | 2 213 | tué par le chien de garde |
| MGUI.Tests | aucun test ne correspond | 0 | 177 en 0,4 s | normale |
| MGUI.Tests | `Integration` | 36 | 2 052 en 2 s | tué par le chien de garde |

- La croissance est linéaire, environ 1 300 objets USER par seconde ; les objets GDI restent à 13–15.
- Le processus ne possède que cinq fenêtres, toutes sur le thread des tests GPU : `SDL_app`, `IME`, `SDLHelperWindowInputCatcher`, `SDL_HIDAPI_DEVICE_DETECTION`, `Message`.
- Le constructeur de `GpuFactAttribute` lit `GpuDeviceHost.Instance.IsAvailable` (`CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs:212-218`, `MGUI/MGUI.Tests/Integration/GpuDeviceHost.cs:159-165`) : xunit construit l'attribut à la découverte, donc chaque processus de test crée le `HeadlessGame` et sa fenêtre SDL.
- Le thread des tests GPU ne traite jamais la file de messages Windows de cette fenêtre (`RunLoop`, `GpuDeviceHost.cs:171-182` côté CasaEngine, `:146-152` côté MGUI).
- Expérience de preuve (modification locale non commitée, `CasaEngine.Tests`) : en appelant `Sdl.PumpEvents` de MonoGame sur ce thread, à chaque tour de boucle, le maximum tombe à 39 (aucun test), 113 (`Core`), 36 (`Physics`, 733 tests passés), 303 (`Rendering`, 2 163 tests, 17 s), 169 (`Video`, 372 tests), sans croissance.

### Ce qui reste une hypothèse

- La nature des messages qui s'accumulent (entrée brute `WM_INPUT`, détection HID, autre) n'est pas établie. Le fait établi est : sans pompe, les objets USER croissent ; avec pompe, ils restent bornés.
- Le lien avec les 171 échecs d'initialisation graphique de MonoGame (`NoSuitableGraphicsDeviceException`, `GL.LoadExtensions`) relevés pendant l'incident n'est pas établi. Il sort du périmètre.

## What Changes

- Le thread des tests GPU des deux projets de test traite la file d'événements de sa fenêtre SDL, entre deux travaux et au repos.
- La découverte des tests ne crée plus de périphérique graphique ni de fenêtre : le périphérique est créé au premier test graphique exécuté ; sans périphérique, le test est ignoré avec sa raison, comme aujourd'hui.
- Le jeu de test est libéré à la fin du processus, avec une attente bornée.
- Les tests graphiques portent une catégorie qui permet de les exclure ou de les isoler par filtre.
- Outillage de diagnostic, hors du code de production : chien de garde externe (objets USER et GDI par `testhost`, arrêt au-dessus d'un seuil, aucune relance), lanceur de groupes de tests un par un, journal optionnel des ressources par test.
- Tests de non-régression sur la croissance des objets USER, dans chaque projet de test.
- Règles des agents : tests ciblés d'abord, suite complète coordonnée entre worktrees, tests graphiques en série, pas de relance automatique, arrêt des processus enfants lancés, signalement immédiat d'un épuisement de ressources.
- Analyse de cause, document d'architecture des tests, ADR.

Aucun changement du code de production (`CasaEngine`, `CasaEngine.Editor`, `MGUI.Core`, `MGUI.Shared`). Pas de `GC.Collect()` de contournement, pas de changement de quota Windows, aucun test retiré.

## Capabilities

### New Capabilities

- `test-resource-safety` : ce que garantit un processus de test de `CasaEngine.Tests` ou de `MGUI.Tests` sur ses ressources natives (objets USER, fenêtre, périphérique graphique), et ce que fournit l'outillage de surveillance.

### Modified Capabilities

Aucune.

## Impact

- Tests de CasaEngine : `CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`, nouveaux fichiers de diagnostic et de non-régression sous `CasaEngine.Tests/`.
- Tests de MGUI (sous-module, commits dans MGUI puis montée du pointeur) : `MGUI/MGUI.Tests/Integration/GpuDeviceHost.cs`, un test de non-régression.
- Outils : nouveau dossier `Tools/test-resources/`.
- Règles : `AGENTS.md` §6, `.claude/agents/build-ci.md` et son jumeau `.github/agents/build-ci.agent.md`, règles de MGUI (`MGUI/.github/copilot-instructions.md`).
- Dépendances : aucune nouvelle. Le correctif lit un membre interne de `MonoGame.Framework` 3.8.5.1 par réflexion, comme le fait déjà `ResolveMonoGameQueuePump` (`GpuDeviceHost.cs:198-205`).
- Hors périmètre, signalé : les règles globales de l'auteur (`~/.claude/rules`, `~/.codex/AGENTS.md`) ne sont pas modifiées ; les 171 échecs d'initialisation graphique ; la mise à jour des autres worktrees, qui restent exposés tant qu'ils n'ont pas reçu le correctif.

## Documentation Impact

- **Engine** : aucun, rien ne change pour qui crée un jeu.
- **Editor** : aucun.
- **Architecture** : nouveau `docs/architecture/test-resource-safety.md` (hôte GPU des tests, pompe, création paresseuse, catégories, outillage), ligne dans `docs/architecture/README.md`.
- **Tutorials** : aucun.
- **ADR** : un ADR dans `docs/decisions/` (numéro suivant de l'index au moment de l'écrire) et un ADR dans `MGUI/Docs/decisions/`.
- **Screenshots** : aucune.
- **Examples** : les commandes de test citées dans le document et dans `AGENTS.md` sont lancées telles quelles avant d'être écrites.
- **Documentation validation** : `bash Tools/check-docs.sh --strict --only` sur les fichiers changés, ou le contrôle ciblé des mêmes règles si la limite de temps est atteinte ; analyse de cause dans `docs/audits/testhost-user-object-exhaustion.md` avec sa ligne dans `docs/audits/README.md`.
