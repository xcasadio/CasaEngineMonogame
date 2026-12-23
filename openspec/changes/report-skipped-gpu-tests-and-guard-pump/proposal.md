# Proposal

## Why

L'hôte GPU des tests ne fuit plus d'objets USER (ADR-0390), mais deux manques restent dans `CasaEngine.Tests` et dans `MGUI.Tests` :

- un test graphique ignoré ne dit pas pourquoi dans la sortie par défaut de `dotnet test`, qui n'affiche que le nom du test. Une machine à court d'objets de fenêtre ignore alors tous ses tests graphiques sans que cela se remarque ;
- aucun test ne montre que le thread de l'hôte lit encore la file de messages de sa fenêtre. `GpuDeviceHostResourceTests` passe sans la pompe dès que le pilote de manettes « raw input » est désactivé, ou sur une machine sans manette (limite écrite dans `docs/architecture/test-resource-safety.md`).

Les deux points existent sur une branche locale non fusionnée, `chantier/test-host-messages`, écrite avant ADR-0390. L'auteur les a demandés le 2026-12-23, portés sur la version actuelle de l'hôte, sans fusion de la branche et sans changer la conception d'ADR-0390.

### Faits vérifiés

- `GpuTestCase.RunAsync` et `GpuTheoryTestCase.RunAsync` (`CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`) sondent le périphérique à l'exécution et donnent la raison brute au seul message d'ignorance.
- `XunitTestCaseRunner` reçoit le nom affiché en paramètre : `GpuTheoryTestCase` l'appelle déjà avec `DisplayName`. Le nom d'un test ignoré peut donc être composé à l'exécution, sans rien lire à la découverte.
- La pompe de l'hôte est `PumpSdlEvents`, appelée par `PumpMonoGameQueue` après chaque travail et toutes les 20 ms au repos.

## What Changes

- Un test graphique ignoré faute de périphérique porte la cause dans son nom affiché : `GPU TEST NOT RUN: no graphics device (no GPU or no display?)`, ou `GPU TEST NOT RUN: Windows is out of window objects` quand les compteurs de Windows le montrent. La raison complète garde l'exception de création et donne les objets USER en usage.
- Un test de garde poste ses propres messages à la fenêtre de l'hôte et échoue quand l'hôte ne lit plus sa file. Il n'a pas besoin de manette.

- Les deux points valent pour les deux projets de test. L'hôte de `MGUI.Tests` est une copie séparée dans le sous-module ; l'auteur a approuvé son ajout au périmètre le 2026-12-23, après les tâches 1.1 à 1.3.

Aucun changement du code de production. Hors périmètre : le test d'abonnement « raw input » de la branche (non demandé).

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `test-resource-safety` : la cause d'un test graphique ignoré devient visible dans son nom ; la lecture de la file de messages de la fenêtre devient une garantie vérifiée par un test.

## Impact

- `CasaEngine.Tests/UI/Backend/` : `GpuDeviceHost.cs`, nouveaux `MissingDevice.cs`, `MissingDeviceTests.cs`, `GpuDeviceHostWindowTests.cs`, commentaire de `GpuDeviceHostResourceTests.cs`.
- `MGUI/MGUI.Tests/Integration/` : les mêmes fichiers, et la règle de tests de `MGUI/.github/copilot-instructions.md` ; commits dans MGUI, puis montée du pointeur.
- Le nom affiché d'un test ignoré faute de périphérique diffère de son nom de découverte. Son nom complet et son identifiant ne changent pas : les filtres ne sont pas touchés.
- Dépendances : aucune.

## Documentation Impact

- **Engine** : aucun, rien ne change pour qui crée un jeu.
- **Editor** : aucun.
- **Architecture** : `docs/architecture/test-resource-safety.md`.
- **Tutorials** : aucun.
- **ADR** : aucun. ADR-0390 et l'ADR-0049 de MGUI fixent déjà la conception (périphérique créé à l'exécution, pompe) ; ce changement ne la modifie pas.
- **Screenshots** : aucune.
- **Examples** : la sortie citée vient d'une exécution réelle.
- **Documentation validation** : contrôles de `Tools/check-docs.sh` par un port Python.
