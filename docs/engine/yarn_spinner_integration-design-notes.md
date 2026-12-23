# Intégration de Yarn Spinner — design notes

> **Status:** Design only
> **Verified against:** `724ba94b7`
> **Verification:** code
> **Summary:** Yarn Spinner roadmap items that are not built: consuming the Action input while the box is open (step 6, not checked; the dialogue screen itself is modal) and a Continue/Close flow in the engine (the demo has one: `UIOverlayDemo.cs` opens, continues and closes the dialogue with one action), Yarn options, variable save, a command dispatcher interface, a StartDialogue cutscene action, localisation, editor tools.
> **Code:** none (see [yarn_spinner_integration.md](yarn_spinner_integration.md) for what exists)

Text moved unchanged in substance from `yarn_spinner_integration.md`. The names used below (`YarnVariableStore`, `YarnCommandDispatcher`, `DialogueStartRequest`, `StartDialogueCutsceneActionData`, `YarnDialoguePresenter`, ...) do not exist in the code. What exists instead: `YarnDialogueRunner.VariableStorage` (injectable `Yarn.IVariableStorage`), `AddCommandHandler`, `RegisterFunction`, and `DialogueService` as presenter; see the main document. The Yarn options step is not built: the runner's options handler is empty.


## Étape 6 — Input : Continue, Close et état modal

### But

Remplacer la fermeture directe de la boîte par une vraie progression de dialogue.

### Comportement

```text
Action pendant une ligne :
 ├─ si le texte est en cours d'animation :
 │   └─ afficher toute la ligne immédiatement
 │
 ├─ sinon si Yarn attend une continuation :
 │   └─ appeler YarnDialogueRunner.Continue()
 │
 └─ sinon si le dialogue est terminé :
     └─ fermer la DialogueScreen
```

Pour la V1, sans typewriter :

```text
Action
 ├─ Continue si le dialogue continue
 └─ Close si le dialogue est fini
```

### Point important

Le bouton Action ne doit pas être traité deux fois :

```text
❌ interaction PNJ + fermeture dialogue dans la même frame
✅ consommer l'input quand DialogueScreen est ouvert
```

### Critère de validation

Le même bouton Action peut :

```text
- ouvrir le dialogue ;
- passer à la ligne suivante ;
- fermer la boîte à la fin.
```

---


## Étape 9 — Choix simples

### But

Permettre au joueur de choisir une réponse.

### Exemple Yarn

```yarn
title: Start
---
Guide: Veux-tu continuer ?

-> Oui
    Guide: Très bien.
-> Non
    Guide: D'accord.
===
```

### UI minimale

```text
Veux-tu continuer ?

> Oui
  Non
```

### Input nécessaire

```text
Up / Down : changer le choix sélectionné
Action : valider le choix
Cancel : optionnel
```

### Côté code

Ajouter :

```csharp
public void ShowChoices(IReadOnlyList<DialogueChoicePresentation> choices);
public void SelectChoice(int selectedIndex);
```

### Critère de validation

Le joueur peut sélectionner un choix et Yarn continue dans la bonne branche.

---


## Étape 10 — Variables Yarn

### But

Connecter les variables Yarn à un stockage CasaEngine.

### Exemple Yarn

```yarn
title: Start
---
<<set $hasMetGuide = true>>
Guide: Je me souviendrai de toi.
===
```

### Store proposé

```csharp
public sealed class YarnVariableStore
{
    private readonly Dictionary<string, object> _values = new();

    public bool TryGetValue(string name, out object? value)
    {
        return _values.TryGetValue(name, out value);
    }

    public void SetValue(string name, object value)
    {
        _values[name] = value;
    }
}
```

### À terme

Ce store devra être branché au système de sauvegarde CasaEngine.

### Critère de validation

Une variable définie dans un dialogue peut influencer un dialogue suivant.

---


## Étape 12 — Commandes Yarn vers CasaEngine

### But

Permettre à Yarn de déclencher des actions de jeu.

### Exemples de commandes

```yarn
<<play_sound "dialogue_open">>
<<give_item "key">>
<<start_cutscene "intro_camera_pan">>
<<set_flag "met_guide" true>>
```

### Architecture

```text
Yarn command
   ↓
YarnCommandDispatcher
   ↓
IYarnCommandHandler
   ↓
CasaEngine service
```

### Interfaces proposées

```csharp
public interface IYarnCommandHandler
{
    bool CanHandle(string commandName);
    void Handle(YarnCommandContext context);
}
```

```csharp
public sealed class YarnCommandDispatcher
{
    private readonly List<IYarnCommandHandler> _handlers = new();

    public void Register(IYarnCommandHandler handler)
    {
        _handlers.Add(handler);
    }

    public void Dispatch(YarnCommandContext context)
    {
        foreach (var handler in _handlers)
        {
            if (handler.CanHandle(context.CommandName))
            {
                handler.Handle(context);
                return;
            }
        }

        // Log warning: commande inconnue.
    }
}
```

### Handlers V1/V2 recommandés

```text
SetFlagYarnCommandHandler
PlaySoundYarnCommandHandler
StartCutsceneYarnCommandHandler
GiveItemYarnCommandHandler
MoveEntityYarnCommandHandler
SetCameraTargetYarnCommandHandler
```

### Critère de validation

Une commande Yarn déclenche une action CasaEngine visible ou vérifiable.

---

## Étape 13 — Intégration avec les cutscenes

### But

Permettre aux cutscenes CasaEngine de lancer un dialogue et d'attendre sa fin.

CasaEngine possède déjà un système de cutscenes avec actions de type `Wait`, `MoveTo`, `Sequence`, `Parallel`, etc. Le dialogue ne doit pas remplacer les cutscenes. Il doit pouvoir être appelé par elles.

### Nouvelle action proposée

```text
StartDialogueCutsceneActionData
```

### Exemple conceptuel

```text
Sequence
 ├─ MoveTo NPC
 ├─ StartDialogue "intro_dialogue" node "Start"
 └─ MoveTo Player
```

### Données

```csharp
public sealed class StartDialogueCutsceneActionData : CutsceneActionData
{
    public string DialogueAssetName { get; set; } = string.Empty;
    public string StartNode { get; set; } = "Start";
    public bool WaitForCompletion { get; set; } = true;
}
```

### Critère de validation

Une cutscene peut lancer un dialogue et reprendre seulement quand il est terminé.

---

## Étape 14 — Localisation

### But

Préparer le système pour plusieurs langues.

Yarn Spinner est conçu pour extraire les textes visibles dans des fichiers de chaînes localisables. Même si la V1 peut rester en texte simple, il faut éviter de construire une architecture qui empêchera la localisation plus tard.

### Décision recommandée

Pour la V1 :

```text
- utiliser le texte directement depuis Yarn ;
- ne pas bloquer l'intégration sur la localisation.
```

Pour la V2 :

```text
- extraire les line IDs ;
- stocker les tables de localisation dans CasaEngine ;
- permettre à YarnLineProvider de récupérer le texte dans la langue active ;
- prévoir les assets localisables associés aux lignes : voix, portrait alternatif, timing.
```

### Critère de validation

Changer la langue active permet d'afficher un autre texte pour les mêmes lignes de dialogue.

---

## Étape 15 — Sauvegarde

### But

Conserver l'état narratif entre deux sessions.

### À sauvegarder

```text
- variables Yarn ;
- flags narratifs ;
- nœuds déjà visités si nécessaire ;
- dialogue en cours si le jeu autorise la sauvegarde pendant un dialogue ;
- état de quête si les quêtes utilisent Yarn.
```

### Recommandation

Ne pas sauvegarder directement des objets Yarn complexes. Sauvegarder un format CasaEngine stable :

```json
{
  "dialogueVariables": {
    "$hasMetGuide": true,
    "$questAccepted": false,
    "$reputation": 10
  }
}
```

### Critère de validation

Une variable définie par Yarn reste active après sauvegarde puis rechargement.

---

## Étape 16 — Outils éditeur

### But

Permettre de gérer les dialogues depuis l'éditeur CasaEngine.

### V1 éditeur

```text
- importer un fichier .yarn ;
- afficher la liste des nœuds ;
- afficher les erreurs de compilation ;
- afficher les warnings ;
- bouton "Recompile";
- bouton "Run preview";
```

### V2 éditeur

```text
- preview de dialogue dans l'éditeur ;
- liste des speakers ;
- recherche dans les lignes ;
- liste des variables utilisées ;
- liste des commandes utilisées ;
- validation des commandes inconnues ;
- validation des nœuds manquants ;
- liens vers les assets audio/portrait ;
```

### V3 éditeur

```text
- graphe de dialogue ;
- édition visuelle ;
- intégration avec FlowGraph si pertinent ;
- historique des branches ;
- test de conditions ;
- simulation de variables ;
- export localisation ;
- rapport de couverture narrative.
```

### Critère de validation

Un dialogue `.yarn` invalide produit une erreur claire dans l'éditeur avant le lancement du jeu.

---

# Décisions restées sans implémentation

## Décision 2 — Le dialogue met-il le gameplay en pause ?

Options :

```text
A. Le monde continue de s'updater
B. Le gameplay est suspendu
C. Seuls certains systèmes continuent
```

Recommandation V1 :

```text
Bloquer l'input gameplay, mais ne pas encore figer tout le World.
```

Puis ajouter une option :

```csharp
public bool PauseGameplay { get; init; }
```


## Décision 5 — Cutscene ou Dialogue d'abord ?

Recommandation :

```text
DialogueRunner indépendant d'abord.
CutsceneAction StartDialogue ensuite.
```

Le dialogue ne doit pas être simplement une action de cutscene, car il a ses propres choix, variables, conditions et commandes.

---

# Ce que CasaEngine doit ajouter

## Court terme

```text
DialogueService
DialogueScreen
DialoguePresenter
YarnDialogueAsset
YarnDialogueRunner
YarnDialogueAssetLoader
YarnDialogueCompiler
```

## Moyen terme

```text
YarnVariableStore
YarnCommandDispatcher
StartDialogueCutsceneActionData
Dialogue validation editor
Dialogue preview editor
```

## Long terme

```text
Dialogue graph editor
Localization pipeline
Voice-over support
Quest integration
Narrative debug tools
```

---

