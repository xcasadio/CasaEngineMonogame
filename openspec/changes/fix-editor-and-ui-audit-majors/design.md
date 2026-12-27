## Context

Les faits viennent de la relecture du 2026-12-25 et ont été revus dans le code de `56f758009`. Rien n'a été lancé : le contenu du PNG exporté est déduit du code.

Plan approuvé par l'auteur le 2026-12-25. Réponses appliquées ici :

- option de lancement inconnue : avertir, échouer seulement en automatisation ;
- donnée fausse : avertir une fois, refuser seulement ce qui ne peut pas marcher ;
- messages différés : livrés par le monde ;
- choix Yarn : signaler l'erreur, puis arrêter le dialogue ;
- export PNG : la partie visible, avec un avertissement si le cadre est en partie caché ;
- S24-D5 et S29-D7 : laissés de côté ;
- écriture des fichiers : reste dans le moteur pour l'instant.

## Goals / Non-Goals

**Goals :** dire à l'auteur ce qui a échoué ; livrer les messages différés ; retirer les allocations évitables à bas risque.

**Non-Goals :** aucun refactor, aucune fonction nouvelle, aucun format changé.

## Decisions

- **Cutscenes.** Réutiliser `ReadNumber`, `ReadBoolean`, `ReadVector3` et `ReadEnum`, avec une lecture d'octet et une d'identifiant sur le même modèle. Les données de Wait, MoveTo, NavigateTo, StopMusic et FadeMusic n'ont pas encore `FormatErrors` : l'ajouter, et rapporter chaque clé dans `CutsceneValidator`. Un `blend_mode` absent reste `Additive`.
- **Choix Yarn.** `OnOptions` écrit une erreur qui nomme le dialogue, puis appelle `Stop()`, comme le font déjà `OnLine` et `OnCommand` quand ils échouent : la boîte se ferme. Rien n'est levé. Sans cet arrêt, le dialogue attendrait une réponse que personne ne peut donner.
- **Messages différés.** `World.UpdateBody` appelle `MessageBus.DispatchDueMessages(ScaledTime)` après `InternalAddEntities()` et avant `RuntimeSystems.Update` : une entité entrée dans cette mise à jour reçoit déjà ses messages, et la réaction se voit dans la même image. Les délais suivent donc le temps du monde, pause et échelle comprises.
  `World.Clear` remet le bus à l'heure 0 (`World.cs:784`) alors que `ScaledTime` continue : passer `ScaledTime` à `Reset`, sinon un délai demandé juste après serait déjà échu.
  Un message envoyé par un récepteur avec un délai attend une mise à jour suivante : pas de boucle sans fin.
- **Export PNG.** Dessiner le bureau dans une cible de la taille de la fenêtre, comme `SaveDesktopAsPng` (`GameEditor.Remote.cs:40-60`, qui rend les cibles dans un `finally`), puis garder le rectangle du cadre. Le fichier est ouvert avec `FileMode.Create`. Alternative écartée : décaler le dessin de MGUI, qui demanderait de toucher le sous-module. Un cadre en partie caché par le zoom ou le défilement : la partie visible est exportée, et un avertissement le dit. Un cadre entièrement caché : aucun fichier écrit, le même avertissement.
- **Options de lancement.** `Parse` garde une liste d'erreurs : option inconnue, valeur absente ou illisible. L'éditeur les écrit dans le journal au démarrage. Si `HasAutomation` est vrai, elles passent par l'échec mémorisé de la tâche 9.2 de `fix-audit-leftovers`, qui donne le code 1.
- **Projets récents.** Fichier placé à côté de `EditorPreferencesStore.DefaultFilePath`. S'il manque et que l'ancien existe dans le dossier courant, l'ancien est lu, puis écrit au nouvel endroit ; il n'est jamais supprimé.
- **Allocations.** Mesurer avec `AllocationWindow` dans les tests. Les valeurs dessinées ne changent pas.

### Ordre avec les autres changements

| Ici | Après | Fichiers communs |
|---|---|---|
| Voie D | voie I de `fix-audit-leftovers` | `GameEditor.cs`, `EditorAutomationOutcome.cs`, `editor-shell.md`, `editor-remote-control.md` |
| Voies C et F | `remove-unused-ai-code` | `ai-decision.md`, `world-message-bus-migration-notes.md`, `ai-navigation.md` |

D'autres plans de la même relecture sont écrits en parallèle. Si l'un touche `World.cs` ou `GameEditor.cs`, l'exécuter avant ou après la voie concernée, jamais en même temps.

### Parallélisme

| Voie | Fichiers |
|---|---|
| A | sérialisation, données et validation des cutscenes |
| B | `Framework/Dialogue/Yarn`, ADR-0022 |
| C | `World.cs`, ADR des messages |
| D | `CasaEngine.Editor` |
| E | `Framework/UI` |
| F | `Framework/AI/Navigation` |
| G | `GizmoTool` |
| H | `Projects/SandBoxGame` |

## Risks / Trade-offs

- [Un jeu envoie déjà des messages avec délai et compense leur absence] → ils arriveront ; à écrire dans la note de l'ADR.
- [Une cutscene mal écrite passait avec `Additive`] → elle est refusée par la validation, avec le nom de la clé.
- [Un script d'automatisation contient une option fautive] → il sort avec le code 1 ; c'est le but.
- [Un jeu n'embarque pas les icônes de docking] → une ligne d'avertissement par icône manquante.
- [Réglages de dessin gardés trop longtemps] → comparer aux réglages courants avant réemploi ; tests graphiques en série.

## Migration Plan

Aucune migration d'asset. La liste des projets récents est reprise au premier lancement depuis l'ancien dossier. Retour arrière : annuler le commit de la tâche.

## Open Questions

Voir « Points ouverts » de `tasks.md`. L'ordre commun aux quatre changements de la relecture est dans `openspec/changes/fix-editor-file-safety/ordre-execution.md`.
