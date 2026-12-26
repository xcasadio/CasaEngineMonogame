# Design

## Context

- L'arbre d'actions est le modèle sauvé ; la timeline en est une projection (ADR-0135, ADR-0137). ADR-0141 a reporté la « conversion automatique des cutscenes existantes » : ce changement la fournit, à la demande de l'auteur.
- Une modification passe par une `IEditorCommand` et `ExecuteCommand` de `CutsceneAssetInspectorPanel`. Le changement de document reconstruit une fois l'arbre, la timeline et l'aperçu.
- La sélection est vidée si l'action choisie n'est plus dans l'arbre (`RaiseDocumentChanged`). `WrapSelectedAction` choisit donc le nouveau bloc après la commande.

## Goals / Non-Goals

**Goals:** conversion exacte, une entrée d'annulation, signal discret, règle écrite à un seul endroit.

**Non-Goals:** changer le runtime ou le validateur ; simplifier l'arbre (une `Sequence` qui ne contient plus qu'un `At` reste) ; fusionner des délais.

## Decisions

### D1. La règle ne regarde que la liste qui contient le `Wait`

Un `Wait` est devant une action si un élément suivant de sa liste n'est pas un `Wait`. Un `Wait` à la fin d'un bloc reste une fin, même si le bloc est suivi d'autre chose : il fait durer ce bloc. *Écarté :* remonter dans les parents, plus difficile à expliquer et sans `At` évident à écrire.

### D2. L'`At` prend les actions jusqu'au prochain `Wait` (Q1)

À partir du `Wait` converti, l'`At` prend les `Wait` immédiats, puis les autres actions, et s'arrête au `Wait` suivant :

| Avant | Conversion complète |
|---|---|
| `Wait 1, A, B, Wait 2, C, Wait 3` | `At 1 [A, B], At 2 [C], Wait 3` |
| `Wait 1, Wait 2, A` | `At 1 [At 2 [A]]` |
| `At 1 [Wait 2, A]` | `At 1 [At 2 [A]]` |
| `A, Wait 1, At 2 [B], C` | `A, At 1 [At 2 [B], C]` |

Convertir les `Wait` un par un, dans n'importe quel ordre, donne le même arbre que la conversion complète ; un test le vérifie.

### D3. Les `Wait` de suite ne sont pas additionnés (Q2)

Chaque attente finit sur une mise à jour entière. À 60 mises à jour par seconde, deux attentes de 0,025 s en prennent 4 et une de 0,05 s en prend 3. L'emboîtement garde le résultat exact ; l'auteur peut fusionner à la main s'il accepte l'écart.

### D4. Une commande qui remplace des listes

`CutsceneWaitConversion` (services d'édition) porte l'analyse : `IsBeforeAction`, compte des `Wait`, liste de ceux qui sont refusés. `ConvertCutsceneWaitsCommand` calcule à sa création, pour chaque bloc touché, la liste d'enfants avant et après. `Execute` et `Undo` remettent ces listes ; les actions gardent leur identité, donc leurs marques de chargement et l'état déplié de l'arbre. *Écarté :* une suite de commandes d'enveloppe et de suppression, dont les index bougent à chaque étape.

Un `Wait` avec une erreur de format, une perte de chargement ou une durée négative ou non finie est laissé : le convertir effacerait l'erreur que l'auteur doit voir.

### D5. Où le signal apparaît

- **Ligne d'état du document** : `Validation OK. Not modified. 300 waits delay an action.` Le compte est calculé au chargement et à chaque changement du document, jamais à chaque image.
- **Inspector sans sélection** : une catégorie `Waits` avec le compte et le bouton `Convert 300 waits to At`. Elle n'existe pas quand le compte vaut 0.
- **Inspector d'un `Wait` signalé** : une phrase et le bouton `Convert to At`.
- **Menu contextuel** de l'arbre et de la timeline : les deux commandes, seulement quand elles sont possibles.

Ce n'est pas un avertissement du validateur : le fichier est valide, et le validateur sert aussi au jeu. Pas de demande de confirmation, car une annulation suffit.

`CutsceneDetailsPanel` ne se reconstruit que si certaines clés changent (`OnDocumentChanged`). Le fait d'être devant une action devient une de ces clés, sinon le bouton resterait affiché à tort après l'ajout ou le retrait d'une action voisine.

### D6. Ce que `Add` propose (Q3)

`Wait` reste dans la liste. `AddAction` le refuse si le point d'insertion est suivi, dans une `Sequence`, un `At` ou un `Repeat`, d'une action autre qu'un `Wait` : `A Wait only holds an end. To delay the next action, select it and use Wrap in > At.` Le menu contextuel ne le propose pas dans ce cas. `Add here` crée un `At` dans un `Parallel`, donc un `Wait` y est toujours une fin. Coller, déplacer et dupliquer ne refusent rien : le signal suffit.

### D7. Sélection, annulation, glisser

- **Un `Wait`** : l'`At` créé est choisi, et l'Inspector montre son champ `Seconds`.
- **Toute la cutscene** : si le `Wait` choisi est converti, son `At` est choisi ; sinon la sélection reste.
- **Annuler** : si l'`At` était choisi, la sélection est vidée, règle actuelle de l'éditeur.
- **Glisser** : la première action de l'`At` devient déplaçable sans code nouveau (`CutscenePlacement.Resolve`). Les suivantes ne le sont pas, comme avant. La barre du `Wait` disparaît : le délai se règle en glissant l'action ou par `Seconds`.

### D8. Anciens fichiers

`CutsceneAssetUpgrader` ne change pas : il écrit toujours des `Wait`, et le jeu lit la même chose qu'avant. L'éditeur les signale comme les autres. La sauvegarde écrit la version 2, avec ou sans conversion.

### D9. Exemples : le convertisseur sert de référence

Chaque fichier d'exemple converti doit avoir le même arbre que le résultat de la conversion complète de l'ancien fichier. Un test lit ensuite tous les `.cutscene` suivis du dépôt et refuse un `Wait` devant une action. Les démos C# sont modifiées à la main selon D2, puis lancées.

**ADR-0542** enregistre D1 à D3, D5, D6 et D8. Elle complète ADR-0141 sans la réécrire. Vérifier à la tâche 2.1 que le numéro est encore libre.

## Risks / Trade-offs

- [L'égalité exacte est lue dans le code, pas mesurée] → tâche 1.1 en premier ; un écart met le plan en ⚠️ Blocked.
- [Un jeu qui observe `ActionStarted` ou cherche un `Wait` dans l'arbre voit un `At`] → rien ne change sans une conversion demandée ; limite écrite dans le guide.
- [Beaucoup de `Wait` de suite donnent des `At` très emboîtés] → exact mais peu lisible ; cas rare, dit dans le guide.
- [Régler un délai demande un nouveau geste, la barre du `Wait` n'étant plus là] → l'essai de l'auteur porte dessus.
- [Conflits avec les deux lots précédents] → départ après leur fusion.

## Migration Plan

Aucune migration obligatoire. Retour arrière : annuler les commits. Les fichiers convertis restent lisibles par un moteur qui connaît `At`.
