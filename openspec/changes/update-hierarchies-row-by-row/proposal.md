# Proposal

## Why

Une seule entité qui entre, sort ou change de nom fait reconstruire toute la hiérarchie du monde : 0,2 à 0,5 s à 1 000 entités, pendant le Play aussi. La hiérarchie d'un asset d'entité fait de même à chaque enfant. C'est le plus gros coût relevé par [l'audit du 2026-12-31](../../../docs/audits/viewport-selection-audit.md) (section 7). Décision de l'auteur, le même jour : ne modifier que les lignes concernées, y compris pendant le Play, et le faire en premier.

### Ce que l'on verra

- Ajouter, supprimer ou renommer une entité ne fige plus l'éditeur, même dans un grand monde.
- Un jeu qui crée et détruit des entités ne ralentit plus l'éditeur à cause de la hiérarchie.
- Rien d'autre ne change : ordre, sélection, nœuds ouverts, filtre et défilement restent.

### Faits relus dans le code (`1a6e47c4a`)

- `EntitiesPanel` : une entrée, une sortie ou un nom changé marque l'arbre (`EntitiesPanel.cs:408`, `:414`, `:466`) et `Update` le reconstruit en entier (`:469`). `GameEditor.Update` l'appelle à chaque frame et le panneau suit `GameManager.CurrentWorld` (`GameEditor.cs:1952`, `:9175`) : il montre donc le monde du jeu pendant le Play.
- `ApplySelectionAfterMutation` marque aussi l'arbre sans qu'une ligne ait changé (`:911`). Choisir une entité sans ligne, cachée par le filtre par exemple, le reconstruit à chaque fois (`:193-208`).
- `EntityAssetHierarchyPanel` reconstruit tout à chaque enfant ajouté, retiré ou renommé (`:330`, `:337`, `:343`). `GameEditor.RefreshEntityAssetViews` le reconstruit **en plus après chaque commande d'historique**, même sans changement d'arbre (`GameEditor.cs:5573` vers `Refresh`, `EntityAssetHierarchyPanel.cs:65-71`, `:88-93`).
- Changer « Visible in game » reconstruit tout pour griser un nom (`GameEditor.cs:2945-2949`).
- **L'ordre du monde est toujours un ajout à la fin** : `World._entities.Add` et `Entity.AddChild` (`Entity.cs:1002`). Une entité supprimée puis rendue par Undo, ou changée de parent, revient à la fin.

### Ce que MGUI permet déjà

| Besoin | `MGTreeView` et `MGTreeViewItem` aujourd'hui |
|---|---|
| Ajouter une ligne à la fin | Oui (`AddItem`) |
| Retirer une ligne | Oui (`RemoveItem`), mais la liste des lignes visibles, lue par le clavier, garde la ligne retirée sous un nœud (`MGTreeViewItem.cs:509`) |
| Insérer à une place | **Non.** L'arbre ajoute à la fin quel que soit l'index (`MGTreeViewItem.cs:263`) ; `MGStackPanel.TryInsertChild` existe pourtant |
| Déplacer une ligne | Retrait puis ajout : l'élément est détaché (ADR-0011 de MGUI) |
| Ne construire que les lignes visibles | **Non.** `VirtualizingStackPanel` existe, mais pour une liste plate à hauteur fixe |
| Ne pas recalculer les lignes qui glissent | **Non.** Une ligne déjà placée qui change seulement de hauteur dans la page est recalculée en entier (`UI/Containers/MGStackPanel.cs:193-199`) |

### Mesures (essai jetable, Debug, deux passages, machine peu chargée)

Millisecondes, médianes à 1 000 entités. « Image suivante » contient la mise en page ; une image sans changement coûte environ 1.

| Geste | Panneau | Image suivante |
|---|---:|---:|
| Aujourd'hui, une entité entre (tout refait) | 280 | 60 |
| Une ligne ajoutée à la fin | 0,13 / 0,14 | 1,6 / 1,7 |
| Dernière ligne retirée | 0,02 / 0,05 | 1,8 / 1,6 |
| **Première ligne retirée** | 0,04 / 0,05 | **59 / 64** |
| Un nom changé | 0,01 / 0,01 | 1,2 / 1,2 |

**La première ligne retirée montre que l'éditeur seul ne suffit pas** : les 999 lignes suivantes sont replacées une à une par MGUI. À 3 000 entités : 174 à 438 ms. Décaler ces lignes sans les recalculer a coûté 4 à 28 ms (médiane 8,6) à 1 000 entités, un seul passage, avec le code qui sert déjà au déplacement d'une fenêtre (`MGElement.TranslateAllBounds`).

## What Changes

- **MGUI (sous-module, commit et ADR à part)** : insertion d'une ligne à sa place ; liste des lignes visibles toujours juste, calculée à la demande ; une ligne qui ne fait que glisser est décalée, pas recalculée.
- **Hiérarchie du monde** : seules les lignes des entités entrées, sorties, renommées, cachées ou montrées changent, une fois par frame.
- **Hiérarchie d'un asset d'entité** : même règle ; une commande d'historique qui ne touche pas l'arbre ne touche aucune ligne.
- La reconstruction complète reste pour un autre monde, le bouton Refresh, un monde vidé et un filtre tapé.

**Hors périmètre :** ne construire que les lignes visibles (question Q1) ; les autres arbres de l'éditeur ; le nombre d'entrées d'historique d'un renommage dans l'Inspector (D10 de la revue) ; la première construction, au chargement d'un monde et au début du Play.

## Capabilities

### New Capabilities

- `editor-hierarchy` : ce que montrent les hiérarchies d'un monde et d'un asset d'entité quand leur contenu change.

### Modified Capabilities

Aucune.

## Impact

- Éditeur : `EntitiesPanel.cs`, `EntityAssetHierarchyPanel.cs`, une ligne de `GameEditor.cs`.
- **MGUI** : `MGTreeView.cs`, `MGTreeViewItem.cs`, `MGStackPanel.cs`, `MGElement.cs`. API publique : deux méthodes ajoutées, aucune retirée. Le décalage touche tout `MGStackPanel`, donc aussi les écrans des jeux.
- Runtime `CasaEngine`, formats de fichiers et commandes distantes : aucun changement. Aucune dépendance.

## Questions pour l'auteur

- **Q1.** MGUI doit changer pour que retirer une entité du haut de la liste soit rapide. Accord pour l'insertion et le décalage, avec une cible de 10 ms à 1 000 entités au lieu de 60 ? **Conseil : oui.** Ne construire que les lignes visibles irait plus loin (coût indépendant du nombre d'entités), mais c'est réécrire l'arbre de MGUI, partagé par une dizaine de panneaux : à garder pour le jour où un projet dépasse quelques milliers d'entités.

**Réponse de l'auteur (2026-12-31)** : oui, MGUI peut changer (insertion d'une ligne et décalage, cible de 10 ms à 1 000 entités). Plan approuvé.

## Documentation Impact

- **Engine** : aucun.
- **Editor** : `world-editing.md` (Hierarchy, Refresh), `world-and-entities-editor.md` si elle décrit la reconstruction.
- **Architecture** : `world-editing.md` (lignes 100, 174, 272, 295 et 319 environ).
- **Tutorials** : aucun.
- **ADR** : ADR-0595 ici ; un ADR dans MGUI (0061, premier numéro libre sur ses branches le 2026-12-31, à revérifier).
- **Screenshots** : aucun, l'écran ne change pas.
- **Examples** : aucun.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; ligne S29 de `docs/documentation-coverage.md`.
