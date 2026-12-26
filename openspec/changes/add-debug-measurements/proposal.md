# Proposal

## Why

Aujourd'hui, un jeu CasaEngine montre des images par seconde et quelques comptes, seulement dans les démos. Rien ne dit quelle étape est lente, ni si un changement a vraiment fait gagner du temps. Ce lot donne ces réponses à l'auteur comme à un agent.

Source : lot 3 de l'étude [debug-tools-study.md](../../../docs/audits/debug-tools-study.md), approuvée le 2026-12-25 (T09, T10, T11, T13, T14 ; T12 après un essai).

### Ce que l'on pourra faire

- Voir en jeu une courbe du temps de chaque image, et la liste des à-coups.
- Lire où passe le temps du processeur : scripts, physique, ombres, scène, effets, interface.
- Lire les vrais totaux de dessin, la mémoire allouée par image et les passages du ramasse-miettes.
- Mesurer quelques secondes, changer un réglage, mesurer encore, et lire si l'écart est réel.
- Garder ces mesures dans un fichier CSV ou JSON.
- Un agent fait tout cela avec `debug.get`, `debug.set` et `debug.run`, sans nouvelle commande.

### Faits vérifiés dans le code (`583a82b86`)

- **Le registre suffit** : tout outil enregistré apparaît dans le menu, le panneau et `debug.*`, sans changer le serveur MCP (ADR-0485).
- **`RenderStats` est incomplet** : ses comptes ignorent sprites, tuiles, interface, ciel et post-traitement (étude, T09).
- **`ClearCpuMilliseconds` vaut toujours 0** : il est écrit, puis effacé par `Reset()` (`CasaEngine/Framework/Rendering/RenderPipeline.cs:568`, `:583`).
- **MonoGame compte tous les dessins** dans `GraphicsDevice.Metrics`, et les remet à zéro dans `Present()` (étude, annexe B).
- **La sonde à phases existe dans l'éditeur seulement**, avec des phases sans imbrication (`CasaEngine.Editor/Diagnostics/`).
- **MonoGame n'a aucune mesure du temps de la carte graphique** (étude, Q8).

### Hypothèses, chacune vérifiée par une tâche

- La différence de `GraphicsDevice.Metrics` entre le début et la fin du dessin du jeu donne son total, dans l'éditeur aussi (tâche 3.1).
- OpenGL peut dater le début et la fin d'une passe sans bloquer le jeu, sur la carte de l'auteur (tâche 5.1).

## What Changes

- **Mesure par étapes imbriquées**, posée dans la boucle, la physique et le rendu.
- **Outils `perf.*`** : mesure, courbe, étapes, dessins, mémoire, à-coups, mesures A et B, comparaison, export.
- **Correctif** : `ClearCpuMilliseconds` garde sa valeur.
- **Essai du temps de la carte graphique**, gardé seulement s'il réussit.
- **Test rendu insensible à la charge** : `OpenAlCallbackDeviceLossTests` ne dépend plus de l'horloge (O7 de `docs/tasks/alloc-test-stability-tasks.md`). Petite tâche en tête, sans lien avec le reste du lot.

**Hors périmètre :** instantané mémoire détaillé (T15, écarté par l'étude) ; mesure des fils audio ; étapes ajoutées par le code d'un jeu ; remplacement de la sonde de l'éditeur ou de `DemoFrameStats` ; optimisation de ce que les mesures montreront.

## Capabilities

### New Capabilities

- `debug-measurements` : mesures de temps, de dessin et de mémoire d'un jeu, à-coups, comparaison et export.

### Modified Capabilities

Aucune. `debug-tools` n'est pas encore archivée ; rien n'y change.

## Impact

- **Runtime** : `Framework/DebugTools/` (nouveaux fichiers), `RenderPipeline`, `DefaultViewPipeline`, `CasaEngineGame`, `GameManager`, `PhysicsSystemComponent`, `DebugOverlay`.
- **Outils** : `Tools/publish-launcher.sh`, qui prouve l'absence des nouveaux types dans le jeu publié.
- **Tests** : `CasaEngine.Tests/Audio/OpenAlCallbackDeviceLossTests.cs`.
- Aucun changement de format, aucune dépendance, aucun membre public retiré.

## Documentation Impact

- **Engine** : `debug-tools.md` (section « Measure »), `render-stats-demo-workflow.md`, `render-pipeline.md`.
- **Editor** : `editor-remote-control.md`, un exemple de mesure par un agent.
- **Architecture** : `debug-tools.md`, `render-pipeline.md`.
- **Tutorials** : aucun ; le guide porte le parcours « mesurer, changer, comparer ».
- **ADR** : 0506 et, si l'essai réussit ou échoue, 0507.
- **Screenshots** : la courbe en jeu, dans `docs/images/engine/`.
- **Examples** : `DebugToolsDemo`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, relecture par `doc-verifier`, lignes S10 et S37 de `docs/documentation-coverage.md`.

## Questions à l'auteur

Aucune. Si l'essai de la tâche 5.1 échoue, le temps de la carte graphique est abandonné et le guide renvoie à RenderDoc, comme l'étude approuvée le prévoit (Q8).
