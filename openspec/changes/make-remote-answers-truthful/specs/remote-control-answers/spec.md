## Purpose

Ce que l'éditeur piloté à distance garantit sur la vérité de ses réponses.

## ADDED Requirements

### Requirement: Un enregistrement incomplet est un échec
`project.save` MUST échouer et nommer chaque document resté modifié (source : `CasaEngine.Editor/GameEditor.Remote.cs`).

#### Scenario: Cinématique refusée
- **WHEN** une cinématique ouverte ne peut pas être écrite et que l'agent envoie `project.save`
- **THEN** la réponse est un échec qui nomme cette cinématique

### Requirement: Un argument inconnu est refusé
Toute commande SHALL refuser un argument absent de son schéma, sans rien modifier (source : `CasaEngine.Remote/RemoteDispatcher.cs`).

#### Scenario: parent au lieu de parent_id
- **WHEN** l'agent envoie `entity.create` avec `parent`
- **THEN** la réponse est une erreur qui cite `parent`, et aucune entité n'est créée

### Requirement: Un délai dépassé est dit comme tel
Quand le client cesse d'attendre, il SHALL le dire, et l'éditeur MUST NOT exécuter ensuite une commande qui n'avait pas commencé (source : `Tools/CasaEngine.Editor.Cli/CliApp.cs`).

#### Scenario: Éditeur occupé
- **WHEN** l'éditeur est occupé plus longtemps que le délai du client
- **THEN** le client dit que l'éditeur n'a pas répondu à temps, et la commande n'est pas exécutée plus tard

#### Scenario: Ancien client
- **WHEN** une requête ne porte pas de délai
- **THEN** le délai de l'éditeur s'applique

### Requirement: Le serveur MCP garde son éditeur
Le serveur MCP SHALL envoyer ses commandes au même éditeur tant que celui-ci est ouvert, et MUST dire quand il s'est fermé (source : `Tools/CasaEngine.Editor.Mcp/EditorConnection.cs`).

#### Scenario: Second éditeur ouvert
- **WHEN** un second éditeur démarre pendant une session
- **THEN** les commandes vont toujours au premier

#### Scenario: Éditeur fermé
- **WHEN** l'éditeur gardé se ferme et qu'un autre est ouvert
- **THEN** l'appel suivant échoue en disant que l'éditeur s'est fermé

### Requirement: Une valeur ou un fichier refusé est un échec
Une modification de particules qui n'a pas pu être appliquée MUST rendre un échec avec sa cause, et un échec d'écriture MUST NOT être présenté comme un mauvais argument (source : `EditorRemoteParticleCommands.cs`).

#### Scenario: Dossier protégé
- **WHEN** `particle.create` ne peut pas écrire son fichier
- **THEN** la réponse est un refus qui donne la cause de l'écriture

### Requirement: Les réglages de l'éditeur sont accessibles à distance
L'espace de simulation d'un émetteur, la distance illimitée d'un son et la texture de reflet en cube d'un matériau SHALL pouvoir être réglés à distance.

#### Scenario: Son de nouveau sans limite
- **WHEN** l'agent règle `max_distance` à `null`
- **THEN** `sound.get` rend `max_distance_unlimited` vrai
