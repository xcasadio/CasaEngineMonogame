# test-resource-safety

## MODIFIED Requirements

### Requirement: Un test graphique sans périphérique est ignoré

Quand aucun périphérique graphique ne peut être créé, un test graphique SHALL être rapporté ignoré avec la raison de l'échec de création, et non en échec. Le nom affiché du test ignoré SHALL porter la cause, et la cause SHALL distinguer le manque d'objets de fenêtre de Windows des autres échecs. La cause MUST NOT être cherchée pendant la découverte des tests. Code : `GpuFactAttribute`, `GpuTheoryAttribute` et leurs cas de test, `CasaEngine.Tests/UI/Backend/MissingDevice.cs`, `MGUI/MGUI.Tests/Integration/MissingDevice.cs`.

#### Scenario: Machine sans GPU ni affichage

- **WHEN** la création du périphérique échoue et qu'un test graphique s'exécute
- **THEN** le test est rapporté ignoré et sa raison contient l'exception de création

#### Scenario: Cause visible dans la sortie par défaut

- **WHEN** un test graphique est ignoré faute de périphérique et que `dotnet test` tourne sans option d'affichage
- **THEN** la ligne du test contient `GPU TEST NOT RUN: no graphics device`

#### Scenario: Windows à court d'objets de fenêtre

- **WHEN** la création du périphérique échoue alors que le processus ou la session a atteint 90 % de sa limite d'objets USER
- **THEN** la cause est `GPU TEST NOT RUN: Windows is out of window objects`

## ADDED Requirements

### Requirement: L'hôte des tests graphiques lit la file de messages de sa fenêtre

Le thread de `CasaEngine.Tests` ou de `MGUI.Tests` qui possède la fenêtre des tests graphiques SHALL lire la file de messages de cette fenêtre quand il est au repos. Un test SHALL le vérifier sans périphérique d'entrée branché. Code : `CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`, `CasaEngine.Tests/UI/Backend/GpuDeviceHostWindowTests.cs`, `MGUI/MGUI.Tests/Integration/GpuDeviceHost.cs`, `MGUI/MGUI.Tests/Integration/GpuDeviceHostWindowTests.cs`.

#### Scenario: Hôte au repos

- **WHEN** des messages sont postés à la fenêtre de l'hôte au repos
- **THEN** l'hôte les retire de sa file sans qu'aucun travail lui soit confié

#### Scenario: Pompe absente

- **WHEN** le thread de l'hôte ne lit plus sa file
- **THEN** le test de garde échoue
