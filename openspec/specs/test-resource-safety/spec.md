# test-resource-safety Specification

## Purpose

Décrire ce qu'un processus de test de `CasaEngine.Tests` ou de `MGUI.Tests` garantit sur ses ressources natives (objets USER, fenêtre, périphérique graphique), la sélection des tests graphiques, et ce que fournit l'outillage de surveillance de `Tools/test-resources/`. Né de l'incident du 2026-12-23 (ADR-0390, `docs/audits/testhost-user-object-exhaustion.md`).

## Requirements

### Requirement: Un processus de test ne laisse pas croître ses objets USER

Un processus de test de `CasaEngine.Tests` ou de `MGUI.Tests` qui a créé son périphérique graphique SHALL garder un nombre d'objets USER borné, au repos comme pendant l'exécution des tests. Code : `CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`, `MGUI/MGUI.Tests/Integration/GpuDeviceHost.cs`.

#### Scenario: Repos après création du périphérique

- **WHEN** le périphérique graphique des tests existe et qu'aucun test ne tourne pendant une seconde
- **THEN** le nombre d'objets USER du processus augmente de moins de 200

#### Scenario: Groupe de tests long

- **WHEN** un groupe de tests graphiques tourne plus de dix secondes sous le chien de garde externe réglé à 2 000
- **THEN** le processus se termine de lui-même et le chien de garde ne l'a pas arrêté

### Requirement: La découverte des tests ne crée aucune fenêtre

La découverte des tests, et l'exécution d'un filtre qui ne retient aucun test graphique, MUST NOT créer de fenêtre native ni de périphérique graphique.

#### Scenario: Filtre sans test graphique

- **WHEN** `dotnet test` est lancé avec un filtre qui ne retient aucun test graphique
- **THEN** le processus de test ne possède aucune fenêtre SDL pendant toute son exécution

#### Scenario: Premier test graphique

- **WHEN** le premier test graphique d'un processus s'exécute
- **THEN** le périphérique graphique est créé une seule fois et sert à tous les tests graphiques suivants du processus

### Requirement: Un test graphique sans périphérique est ignoré

Quand aucun périphérique graphique ne peut être créé, un test graphique SHALL être rapporté ignoré avec la raison de l'échec de création, et non en échec. Code : `GpuFactAttribute`, `GpuTheoryAttribute` et leurs cas de test.

#### Scenario: Machine sans GPU ni affichage

- **WHEN** la création du périphérique échoue et qu'un test graphique s'exécute
- **THEN** le test est rapporté ignoré et sa raison contient l'exception de création

### Requirement: Les tests graphiques se sélectionnent par catégorie

Tout test graphique SHALL porter une catégorie lisible par le filtre de `dotnet test`, sans annotation à écrire test par test.

#### Scenario: Exclusion des tests graphiques

- **WHEN** `dotnet test` est lancé avec un filtre qui exclut la catégorie graphique
- **THEN** aucun test graphique ne s'exécute et aucun périphérique graphique n'est créé

### Requirement: Un chien de garde externe borne un processus de test

L'outillage du dépôt SHALL fournir un chien de garde externe au processus de test, qui relève à intervalle régulier les objets USER et GDI de chaque `testhost` du projet de test visé, les écrit dans un fichier, et arrête le processus au-dessus d'un seuil. Il MUST NOT relancer un processus arrêté, ni toucher au `testhost` d'un autre répertoire de travail. Le lanceur de groupes MUST NOT lancer de groupe quand le chien de garde ne tourne pas.

#### Scenario: Seuil dépassé

- **WHEN** un `testhost` surveillé dépasse le seuil d'objets USER
- **THEN** le chien de garde l'arrête, écrit la ligne de l'arrêt dans son fichier, et le lanceur de groupes n'enchaîne aucun autre groupe

#### Scenario: Chien de garde absent

- **WHEN** le chien de garde n'a pas démarré ou s'est arrêté
- **THEN** le lanceur ne lance aucun groupe de plus et sort avec un code d'erreur propre à ce cas

### Requirement: Un journal de ressources par test est disponible sur demande

Sur demande explicite, et seulement alors, une exécution de `CasaEngine.Tests` SHALL écrire pour chaque test son nom, le processus, l'horodatage, et les objets USER et GDI avant et après le test avec leur écart. Sans demande, aucun fichier n'est écrit et aucun relevé n'est fait.

#### Scenario: Journal demandé

- **WHEN** l'exécution est lancée avec la demande de journal et un chemin de fichier
- **THEN** le fichier contient une ligne par test exécuté

#### Scenario: Journal non demandé

- **WHEN** l'exécution est lancée sans la demande
- **THEN** aucun fichier de journal n'est créé
