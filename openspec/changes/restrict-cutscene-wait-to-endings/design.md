# Design

## Context

- L'arbre d'actions est le modèle sauvé ; la timeline en est une projection (ADR-0135, ADR-0137). ADR-0141 a ajouté `At` et reporté la « conversion automatique des cutscenes existantes ». L'auteur ne veut pas de conversion dans l'éditeur : les cutscenes générées doivent sortir déjà bien écrites.
- `Wrap in > At` existe déjà et crée un `At` de 0 s autour d'une action (`CutsceneActionMenu.cs:170-180`).
- La ligne d'état est écrite par `UpdateStatusText` de `CutsceneAssetInspectorPanel`.

## Goals / Non-Goals

**Goals:** une règle d'écriture exacte et publiée, un signal discret, des exemples qui montrent la règle.

**Non-Goals:** convertir un `Wait`, dans l'éditeur, au chargement ou par un outil du dépôt ; changer le runtime ou le validateur.

## Decisions

### D1. La règle ne regarde que la liste qui contient le `Wait`

Un `Wait` est devant une action si un élément suivant de sa liste n'est pas un `Wait`. Un `Wait` à la fin d'un bloc reste une fin, même si le bloc est suivi d'autre chose : il fait durer ce bloc. *Écarté :* remonter dans les parents, plus difficile à expliquer.

### D2. Règle d'écriture : un `At` par instant, avec toutes ses actions

Elle vaut pour un convertisseur comme pour un fichier écrit à la main. L'`At` prend les actions jusqu'au prochain délai ; `Wait` ne reste qu'à la fin d'une liste ou dans un `Parallel`.

| Avec des `Wait` | À écrire |
|---|---|
| `Wait 1, A, B, Wait 2, C, Wait 3` | `At 1 [A, B], At 2 [C], Wait 3` |
| `Wait 1, Wait 2, A` | `At 1 [At 2 [A]]` |
| `At 1 [Wait 2, A]` | `At 1 [At 2 [A]]` |
| `A, Wait 1, At 2 [B], C` | `A, At 1 [At 2 [B], C]` |

Le guide dit aussi ce qui trompe : le délai d'un `At` part du moment où cet `At` commence, donc de la fin de l'action précédente dans une `Sequence`, et du début du bloc dans un `Parallel`. Les actions d'un `At` se jouent l'une après l'autre ; celles qui durent et doivent partir ensemble vont dans un `Parallel` placé dans l'`At`.

### D3. Des attentes de suite ne s'additionnent pas

Chaque attente finit sur une mise à jour entière. À 60 mises à jour par seconde, deux attentes de 0,025 s en prennent 4 et une de 0,05 s en prend 3. L'emboîtement garde le résultat exact. Une durée unique est permise quand elle donne la même mise à jour, ce que le convertisseur doit alors prouver par un test.

### D4. Aucun code de conversion

Pas de commande, de bouton, d'entrée de menu, d'opération d'automatisation, ni d'outil pour les exemples. La seule nouveauté des services d'édition est `CutsceneWaitPlacement`, en lecture seule : « ce `Wait` est-il devant une action », et le compte pour un arbre. Elle sert au signal, au refus d'ajout et au test des exemples.

### D5. Où le signal apparaît (Q4)

- **Ligne d'état du document** : `Validation OK. Not modified. 3 waits delay an action: use Wrap in > At on that action instead.` Le compte est calculé au chargement et à chaque changement du document, jamais à chaque image.
- **Inspector d'un `Wait` concerné** : une phrase qui donne les trois gestes : envelopper l'action suivante, donner à l'`At` la durée du `Wait`, retirer le `Wait`. C'est elle qui permet de savoir de quel `Wait` il s'agit.

Ce n'est pas un avertissement du validateur : le fichier est valide, et le validateur sert aussi au jeu.

`CutsceneDetailsPanel` ne se reconstruit que si certaines clés changent (`OnDocumentChanged`). Le fait d'être devant une action devient une de ces clés, sinon la phrase resterait affichée à tort après l'ajout ou le retrait d'une action voisine.

### D6. Ce que `Add` propose (Q3)

`Wait` reste dans la liste. `AddAction` le refuse si le point d'insertion est suivi, dans une `Sequence`, un `At` ou un `Repeat`, d'une action autre qu'un `Wait` : `A Wait only holds an end. To delay the next action, select it and use Wrap in > At.` Le menu contextuel ne le propose pas dans ce cas. `Add here` crée un `At` dans un `Parallel`, donc un `Wait` y est toujours une fin. Coller, déplacer et dupliquer ne refusent rien : le signal suffit.

### D7. Anciens fichiers

`CutsceneAssetUpgrader` ne change pas : il écrit toujours des `Wait`, et le jeu lit la même chose qu'avant. L'éditeur les signale comme les autres.

### D8. Exemples modifiés à la main

Le contrôle est inverse et reste hors du dépôt : un petit script jetable, dans `E:\temp-ai`, remplace dans l'ancien et le nouveau fichier chaque `At` d'une liste par un `Wait` suivi de ses actions, puis compare. Les deux doivent être égaux, champ par champ. Dans le dépôt, un test lit tous les `.cutscene` suivis et refuse un `Wait` devant une action. Les démos C# n'ont pas ce filet : relecture du diff et lancement de chaque démo.

**ADR-0542** enregistre D1 à D7. Elle complète ADR-0141 sans la réécrire. Vérifier à la tâche 1.2 que le numéro est encore libre.

## Risks / Trade-offs

- [L'égalité exacte est lue dans le code, pas mesurée] → tâche 1.1 en premier ; un écart met le plan en ⚠️ Blocked.
- [Corriger une cutscene existante demande trois gestes par `Wait`, donc trois annulations, et plus s'il y a plusieurs actions] → accepté par l'auteur ; une cutscene générée se régénère.
- [Pendant ces gestes le déroulement est faux, et une durée peut être mal recopiée] → l'Inspector donne les gestes dans l'ordre.
- [Rien dans le moteur ne vérifie qu'un convertisseur suit la règle] → son dépôt porte le test ; l'éditeur affiche le compte à l'ouverture.
- [Conflits avec les deux lots précédents] → départ après leur fusion.

## Migration Plan

Aucune migration. Retour arrière : annuler les commits.
