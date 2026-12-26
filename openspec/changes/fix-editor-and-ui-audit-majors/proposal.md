## Why

La relecture du 2026-12-25 sur `56f758009` a confirmé 26 défauts dans les cutscenes, les dialogues, les écrans d'interface, l'IA, l'éditeur et un projet d'exemple. Les plus gênants laissent l'auteur sans explication : un écran abîmé ne s'ouvre pas et rien ne le dit, l'export PNG ne montre pas l'écran, une faute de frappe dans une option de lancement passe inaperçue, un message différé n'arrive jamais.

## What Changes

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S24-D9 | `GameEditor.cs:8058-8092` rend faux sans message ; le double-clic (`:5362-5365`) ignore ce résultat | Un avertissement nomme le fichier et la raison |
| S28-D10 | `ProjectLauncherWindow.cs:24, 260-288` : liste des projets récents relative au dossier courant | Liste rangée avec les préférences de l'utilisateur, ancien fichier repris |
| S24-D3 | `GameEditor.cs:12685-12729` : le bureau entier est dessiné depuis son coin haut gauche dans une cible de la taille du cadre ; `File.OpenWrite` ne raccourcit pas un fichier existant ; échec visible en `Debug` seulement | Le PNG montre la partie visible du cadre de l'aperçu, avec un avertissement s'il en manque, remplace le fichier, et un échec est journalisé |
| S24-D4 | `openspec/specs/screen-editor/spec.md:92` contredit ADR-0277 et le code | La spec dit que l'aperçu part de `preview_resolution` |
| S28-D15 | `EditorAutomationOptions.cs:159` et suite : pas de `default`, valeurs illisibles ignorées | Avertir ; échouer seulement en automatisation (réponse de l'auteur) |
| S28-D20 | `LogsPanel.cs:378-388`, `UIScreenPreviewPanel.cs:1281-1291`, `GameEditor.cs:2782-2789` : `catch` muets | Un avertissement |
| S26-D1 | `WorldMessageBus.cs:91` : `DispatchDueMessages` n'a aucun appelant | Le monde livre les messages différés (réponse de l'auteur) |
| S22-D1 | `CutsceneAssetJsonSerializer.cs:1998-2004` : `blend_mode` inconnu devient `Additive` | Erreur de validation qui nomme la clé |
| S22-D2 | Même fichier `:674-703, 744, 758-759, 782-784, 798-801` : une valeur du mauvais type lève une exception | Erreur de format par clé, comme les autres actions |
| S23-D1 | `YarnDialogueRunner.cs:179-181` : gestionnaire des choix vide | Une erreur est journalisée, puis le dialogue s'arrête (réponse de l'auteur) |
| S23-D3 | `YarnLineTextParser.cs:61-65`, `YarnDialogueRunner.cs:204-210` : `Debug.WriteLine` | `Logs.WriteWarning` |
| S23-D2 | `DialogueService.cs:5` n'est pas rattaché au monde, ADR-0022 dit l'inverse | Note dans l'ADR et la documentation ; rattachement plus tard (réponse de l'auteur) |
| S24-D8 | `CasaUIAssetProvider.cs:138-150` : `catch` muet | Un avertissement par nom |
| S24-D6 | `ViewRenderHost.cs:81` : fermeture allouée à chaque lecture de souris | Boucle `for` |
| S24-D7 | `CasaDrawTransaction.cs:40, 643`, `CasaLegacyShapeRenderer2D.cs` (`StrokeCircle`, `StrokeEllipse`), `CasaMaskClipExecutor.cs` (`Push`) : allocations au dessin | Réglages gardés, tampons réutilisés |
| S25-D11 | `AlignmentSteeringBehaviorRuntime.cs:27`, `CohesionSteeringBehaviorRuntime.cs:29`, `SeparationSteeringBehaviorRuntime.cs:27` : `foreach` sur une interface | Boucle `for` |
| S25-D12 | `UniformGridSteeringSpatialIndex.cs:164, 217-220` : une liste par cellule et par mise à jour | Listes vidées et réutilisées |
| S28-D19 | `TimelineRuler.cs:118` : texte recréé à chaque dessin | Textes gardés |
| S28-D24 | `TimelineViewport.cs:187-195` : un contexte créé par dessin | Contexte gardé |
| S28-D25 | `TimelineHitTestResult.cs:17` : un objet créé par déplacement de souris | Structure |
| S29-D6 | `GizmoTool/Gizmo.cs:1112-1125, 1263` : états graphiques non rendus, sans effet visible trouvé | États mémorisés et rendus |
| S33-D3 | `Projects/SandBoxGame/SandBoxGame.cs:145-167` : réglages et objet créés à chaque image pour des effets nuls | Bloc inutile retiré |

**Écartés, confirmés par l'auteur le 2026-12-25 avec l'approbation du plan**

| Défaut | Raison |
|---|---|
| S26-D2 | Déjà planifié : la tâche 2.2 de `remove-unused-ai-code` supprime `MessageManagerHandler` |
| S23-D4 | Réponse de l'auteur : l'écriture des fichiers reste dans le moteur pour l'instant |
| S24-D5 | Il reste un `SpriteBatch`, un `PrimitiveBatch` et un `ContentManager` non libérés par changement de vue, quantité non mesurée. Libérer trop tôt une texture partagée se verrait à l'écran. Mesurer d'abord |
| S29-D7 | Petits objets créés seulement pendant un glisser du gizmo. Le correctif change les arguments d'événements publics de `GizmoTool` pour un gain non mesuré |

**Hors périmètre** : S25-D15 et S31-*, planifiés ailleurs ; brancher les choix Yarn ; rattacher `DialogueService` au monde.

## Capabilities

### New Capabilities

- `dialogue-runtime` : erreurs signalées par le lecteur de dialogues Yarn.
- `world-messages` : livraison des messages différés par le monde.
- `editor-startup` : options de lancement et projets récents.
- `ui-image-assets` : image d'interface introuvable.

### Modified Capabilities

- `cutscene-actions` : la lecture tolérante couvre toutes les actions.
- `screen-editor` : résolution de l'aperçu, export PNG, fichier illisible.

## Impact

- Runtime (`CasaEngine`) : `CutsceneAssetJsonSerializer`, données d'actions et `CutsceneValidator`, `YarnDialogueRunner`, `YarnLineTextParser`, `World`, `CasaUIAssetProvider`, `ViewRenderHost`, dessin de l'interface, voisinage des agents.
- Éditeur : `GameEditor`, `EditorAutomationOptions`, `ProjectLauncherWindow`, `LogsPanel`, `UIScreenPreviewPanel`, timeline ; `GizmoTool`.
- Aucun format d'asset modifié. Aucun membre public du moteur retiré ni renommé.
- Pour les jeux : une cutscene avec une valeur mal écrite était refusée au chargement, ou jouée avec un mauvais mélange ; elle se charge désormais et c'est la validation qui la refuse. Un message envoyé avec un délai arrive enfin.
- `TimelineHitTestResult`, type public de l'éditeur, devient une structure.

## Documentation Impact

- Engine : `cutscenes.md`, `dialogue-and-fonts.md`, `yarn_spinner_integration.md`, `ai-decision.md`, `world-message-bus-migration-notes.md`, `ai-navigation.md`, `casaengine-mgui-backend.md`, `demos-and-samples.md` (dans `docs/engine/`).
- Editor : `cutscene-editor.md`, `ui-screens-editor.md`, `editor-shell.md`, `editor-remote-control.md` (dans `docs/editor/`).
- Architecture : `dialogue-and-fonts.md`, `ai-navigation.md`, `editor-shell.md`, `world-editing.md` (dans `docs/architecture/`).
- Tutorials : aucun prévu ; à revérifier sur le diff réel de chaque tâche.
- ADR : un nouveau, pour la livraison des messages différés (règle E3 et E9 d'ADR-0245) ; une note datée dans ADR-0022.
- Screenshots : aucune à refaire prévue.
- Examples : `Projects/SandBoxGame`, code seulement.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`, lignes S22 à S26, S28, S29 et S33 de `docs/documentation-coverage.md`.
