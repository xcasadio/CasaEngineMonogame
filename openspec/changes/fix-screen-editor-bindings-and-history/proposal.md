# Proposal

## Why

Trois défauts antérieurs de l'éditeur d'écrans, trouvés par les relectures de `fix-editor-data-loss` (2026-12-23), perdent du travail ou écrivent une valeur fausse.

| Défaut | Ce qui se passe | Où |
|---|---|---|
| M1 | `UIScreenPropertyValue.SetValue` n'efface jamais `Binding`. Avec `{Binding …}` : annuler la pose la garde, l'effacer ne fait rien, rétablir un remplacement n'écrit pas la nouvelle valeur, `DeepClone` perd le binding. | `UIScreenPropertyValue.cs:56`, `UIScreenNode.cs:163` |
| Réouverture | Rouvrir un écran non modifié recrée ses nœuds sans vider l'historique : annuler ou rétablir vise les anciens nœuds. | `GameEditor.cs:5950-5960` |
| Enveloppe de racine | Envelopper la racine (duplication ou collage) puis enregistrer perd les commentaires XAML. | `UIScreenXamlSerializer.cs:41` |

Deux défauts ajoutés le 2026-12-23 (relecture finale de `fix-editor-data-loss`) :

| Défaut | Ce qui se passe | Où |
|---|---|---|
| Sprite restauré | Un sprite modifié, supprimé, dont le nom est repris puis restauré en `s_2.sprite`, garde dans son onglet l'ancien chemin : Ctrl+S écrase le nouveau `s.sprite`. Les autres inspecteurs d'assets gardent aussi le chemin lu à l'ouverture. | `SpriteAssetInspectorPanel.cs` (`TrySaveLoadedAsset`) |
| « Project saved » | Journalisé même quand un document n'a pas pu être enregistré. | `GameEditor.cs` (`SaveCurrentProjectCore`) |

## What Changes

Contenu approuvé par l'auteur le 2026-12-23 (« corrige aussi le défaut des propriétés Binding après ce plan », « d'accord pour les deux »).

- Affecter une valeur à une propriété remplace aussi son binding. Annuler rend l'état exact d'avant ; la copie d'un nœud garde le binding.
- Recharger un écran depuis ses fichiers, à la réouverture comme après un changement externe, vide son historique d'annulation.
- Envelopper la racine puis enregistrer garde les commentaires XAML.

- Un inspecteur d'asset écrit au chemin actuel de son asset dans le catalogue ; sans chemin établi, l'enregistrement est refusé avec un message.
- « Project saved » n'est journalisé que si tout est enregistré, sinon un avertissement nomme ce qui reste modifié ; le résultat de `project.save` ne change pas.

### Hors périmètre

- La syntaxe `{dataBinding:MGBinding …}` reste du texte, inchangée.
- `UIScreenBindingValue` normalise le texte d'un binding affecté (`{Binding   A}` devient `{Binding A}`, `{Binding}` seul s'écrit vide) : défaut voisin, documenté, non corrigé.
- Les commentaires d'un nœud déplacé sous un autre parent, hors enveloppe et désenveloppe de la racine.

## Capabilities

### Modified Capabilities

- `screen-editor` : bindings, historique après rechargement, commentaires à l'enveloppe de la racine, annulation sur un élément de propriété.
- `editor-documents` : chemin d'écriture d'un asset ouvert, message d'enregistrement du projet.

## Impact

`CasaEngine.EditorServices/ScreenEditor` et `/Audio`, `CasaEngine.Editor` (panneaux d'écran, inspecteurs d'assets, mixeur, enregistrement du projet). Aucun format d'asset ; un ajout d'API publique (`AudioMixerDocument.MoveTo`) ; rien dans le runtime.

## Documentation Impact

- Engine : aucun.
- Editor : `docs/editor/ui-screen-editor/xaml-support-matrix.md` (lignes Bindings et ordre des attributs) ; `docs/editor/ui-screens-editor.md` (réouverture) ; `docs/editor/content-browser.md` (chemin d'écriture) ; `docs/editor/editor-shell.md` (« Project saved »).
- Architecture : `docs/architecture/editor-shell.md` (« Project saved »).
- Tutorials : aucun.
- ADR : aucune ; les correctifs appliquent l'ADR-0038 (aller-retour sans perte), sans nouvelle décision.
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `python -I Tools/check_docs.py --strict` à la fin du changement.
