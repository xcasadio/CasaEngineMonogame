## Why

Lot G du bilan de la rétrodocumentation. Un agent ou un script qui pilote l'éditeur à distance reçoit parfois une réponse fausse : « enregistré » alors qu'un document a été refusé, ou « pas d'éditeur » alors que la commande s'exécute. L'agent continue alors sur du faux, et du travail peut être perdu.

## What Changes

Faits relus au `d7474c7ac` :

- `project.save` répond un succès quand une cinématique, un matériau ou un son n'a pas pu être enregistré (S22-D15, `CasaEngine.Editor/GameEditor.Remote.cs`, `SaveProject`) : seuls les écrans, les modes de jeu, les assets partagés et le monde sont testés. L'éditeur connaît pourtant la liste complète (`GetModifiedDocumentTitles`).
- Un argument inconnu est ignoré par les commandes de l'éditeur (S32-D11, `CasaEngine.Remote/RemoteDispatcher.cs:169`, `EditorRemoteReadCommands.cs:29`). `entity.create` avec `parent` au lieu de `parent_id` crée l'entité à la racine et répond un succès.
- Après 120 s, le client abandonne avec le code 3, « pas d'éditeur » (S32-D7, `Tools/CasaEngine.Editor.Cli/CliApp.cs:107`), alors que l'éditeur peut encore exécuter la commande pendant cinq minutes (`RemoteAccess.AnswerTimeout`).
- Avec plusieurs éditeurs ouverts, le serveur MCP prend à chaque appel le dernier lancé (S32-D10, `Tools/CasaEngine.Editor.Mcp/EditorConnection.cs:155`) : ouvrir un second éditeur détourne les commandes en cours de travail.
- Le panneau de particules dit oui à une valeur dont l'application a levé une exception (S19-D6, `ParticleAssetInspectorPanel.cs`, `TryApply…`) ; `particle.create` signale un échec d'écriture comme un mauvais argument (S32-D14, `EditorRemoteParticleCommands.cs:107`).
- Trois réglages visibles dans l'éditeur sont hors d'atteinte à distance : l'espace de simulation des particules (S19-D16), le retour d'un son à une distance illimitée (S20-D10), la texture de reflet en cube d'un matériau (S12-D22, `EditorRemoteMaterialCommands.cs:219`).

Hors périmètre, abandon proposé : **S32-D8** (quatre clients bloqués occupent le serveur). Jamais observé, le serveur n'écoute que sur la machine, et fermer le client libère la place.

## Capabilities

### New Capabilities

- `remote-control-answers` : ce que vaut une réponse de l'éditeur piloté à distance.

### Modified Capabilities

Aucune.

## Impact

Client `casa-editor`, serveur MCP, protocole (un champ facultatif en plus), commandes distantes de l'éditeur. Aucun format d'asset. **Changement de comportement :** un script qui envoyait un argument mal nommé reçoit désormais une erreur.

Aucun fichier commun avec `GameEditor.cs` : le changement touche seulement `GameEditor.Remote.cs`. `ParticleAssetInspectorPanel.cs` est aussi touché par `sort-particle-effects-with-translucent-objects`, encore ouvert : relire ce changement avant la tâche 2.1.

## Documentation Impact

- Engine : aucun.
- Editor : `docs/editor/editor-remote-control.md`.
- Architecture : `docs/architecture/remote-control-and-automation.md`.
- Tutorials : aucun.
- ADR : une, numéro à attribuer (délai du client transmis à l'éditeur, et éditeur gardé par le serveur MCP).
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
