# Design

Voir `proposal.md` pour le besoin et les faits sur le Sub Mesh, et `specs/` pour le comportement. **C** = `CasaEngine.Editor/Controls`.

## Context

### Toutes les fenêtres de l'éditeur

Relevé par recherche de `new MGWindow(`, `PushModalWindow`, `Windows.Add`, `MGMessageBox`, `MGContextMenu` et des dialogues Windows dans `CasaEngine.Editor`.

| Fenêtre | Source | Croix | Échap | Entrée | Clic dehors | Focus initial | Filtre |
|---|---|---|---|---|---|---|---|
| Choix d'un asset (modèle, material, texture…) | `C/AssetSelector.cs:142` | oui | **non** | **non** | reste | **aucun** | **non** |
| Ajout de composant | `C/EntityDetailsPanel.cs:1596` | oui | **non** | **non** | reste | **aucun** | **non** |
| Nom d'une entité | `C/EntitiesPanel.cs:893`, `:939` | **non** (ajoutée deux fois) | **non** | **non** | reste | **aucun** | sans objet |
| Ouverture de projet | `ProjectLauncher/ProjectLauncherWindow.cs:72-77` | oui | **non** | **non** | reste | **aucun** | non |
| Messages et questions | `C/EditorMessageBoxes.cs`, `MGMessageBox` (ADR-0041) | pas de croix | bouton d'annulation | bouton actif | reste | bouton par défaut | sans objet |
| Renommage dans le Content Browser | `ContentBrowser/Controls/InlineRenameOverlay.cs:56-83`, `:173` | pas de croix | annule | valide | valide | champ | sans objet |

Croix, Échap et clic dehors des quatre premières : essai sans écran d'une fenêtre construite comme elles. « Focus : aucun » vaut pour une ouverture à la souris : MGUI ne donne le focus à l'ouverture que hors du mode souris (`UIFocusNavigationService.NotifyWindowOpened`).

Ne sont pas des dialogues, et ne changent pas : listes déroulantes (dont la classe de script, `CasaEngine.Editor/Inspector/ScriptValueEditor.cs:55`), menus contextuels, choix de couleur de MGUI (Échap annule déjà, `MGColorPickerPopup.cs:152`), fenêtres flottantes d'ancrage, fenêtre principale. Les dialogues de Windows gardent leur comportement (`C/ContentBrowserPanel.cs:1248`, `:1308` ; `GameEditor.cs:13053` ; `ProjectLauncherWindow.cs:142`, `:199`).

### Ce que chaque composant accepte

| Composant | Material choisi par objet | Texture simple |
|---|---|---|
| Static Model | **oui**, par partie, sauvé (`StaticModelComponent.MaterialOverrides`) | non, seulement à travers un material |
| Modèle animé | non : `Material` et `PbrMaterial` ne sont pas sauvés (`SkinnedMeshComponent.cs:160-173`) | non |
| Sprite, sprite animé | non | non : ils prennent un `.sprite` ou un `.anim2d` |
| Tile map | non | non : elle prend son propre asset |
| Lens flare | non | oui, par élément d'une liste ; rien à viser dans la vue |
| Particules, vidéo, collision | non | non |

Le moteur n'a ni composant decal ni primitive de rendu avec material. `PrimitiveComponent` est une classe de base.

### Briques déjà là

- `EditorWorldOperations.SetMaterialOverride` : changement annulable du material d'une partie (`CasaEngine.Editor/Runtime/EditorWorldOperations.cs:296`), utilisé par la commande `component.material_override`.
- Le Content Browser transporte une `List<ContentItem>` (`C/ContentBrowserPanel.cs:1655`) et l'événement donne la position de la souris (`DragDropEventArgs.Position`).
- `StaticModelMesh.GetVertices()` et `GetIndices()` sont en mémoire ; `SubMesh` donne la plage de triangles d'une partie.
- Tant qu'une fenêtre modale est ouverte, le viewport perd le clavier et la souris (`C/WorldViewportPanel.cs:931-950`).

## Goals / Non-Goals

**Goals :** un seul code pour ouvrir et fermer un dialogue ; un seul code pour choisir dans une liste ; un seul endroit où le material d'une partie est gardé.

**Non-Goals :** un système de dialogues pour les plugins ou pour MGUI ; un registre de « déposables » (ADR-0196 en décrivait un pour l'ancien éditeur ; deux types de plus n'en demandent pas).

## Decisions

### D1. Un dialogue commun, dans l'éditeur

`C/EditorDialog.cs` remplace `EditorModalDialogHelper`, qui est supprimé. Il crée la fenêtre centrée et modale, reçoit l'action principale et l'élément à activer, et pose :

- **Échap** : ferme par `TryCloseWindow()`, comme la croix et Cancel. Lu par `MGWindow.PreviewKeyboardHandler`, qui reçoit la touche même quand un champ de texte est actif (essayé). Ignoré si un message est ouvert au-dessus (`OverlayHost.ActiveOverlay`), si une autre modale est au-dessus, ou si la touche est déjà traitée.
- **Entrée** : lance l'action principale, sauf si un bouton a le focus. L'action rend `false` pour garder la fenêtre ouverte.
- **Focus** : demandé de nouveau après la première mise à jour, car MGUI oublie une demande faite trop tôt. `InlineRenameOverlay` connaît déjà ce cas (`:88-111`).

**Rien n'est appliqué avant l'action principale.** Fermer ne perd donc que le texte tapé, sans question. Un outil qui modifie un asset au fil de la saisie est un document avec son historique, pas un dialogue.

*Écarté* : le mettre dans MGUI. Les jeux ont leurs propres fenêtres modales, dont Échap a un autre sens ; et l'éditeur est le seul demandeur.

### D2. Une liste avec filtre

`C/EditorListDialog.cs`, ouvert par `EditorDialog` : filtre, `MGListBox`, bouton principal, Cancel. Il reçoit les éléments, leur nom, l'élément actuel et ce qu'il faut faire du choix. `AssetSelector` et l'ajout de composant l'utilisent ; leurs fenêtres écrites à la main disparaissent.

- Mots séparés par des espaces, tous présents, sans majuscules. L'ordre alphabétique reste.
- Haut et Bas sont passés à `MGListBox.TryHandleNavigationAction` pendant que le filtre garde le focus (essayé).
- Après un clic, le focus revient au filtre. Sinon la liste garde Entrée pour elle et la fenêtre ne la voit pas (essayé).
- La sélection se lit par `SelectedDataItems`. `SelectedValue` est vide pour un élément hors de la partie visible (essayé).
- La liste d'assets est copiée à l'ouverture, pas à chaque lettre.

### D3. Un test qui ferme la porte

`EditorDialogGuardTests` lit les sources de `CasaEngine.Editor` et refuse `new MGWindow(`, `PushModalWindow(`, `ModalWindow =` et `Windows.Add(` hors d'une liste nommée avec sa raison : `EditorDialog.cs`, `GameEditor.cs` (fenêtre principale), `InlineRenameOverlay.cs` (champ posé sur une carte). Un second test ouvre chacun des quatre dialogues et contrôle croix, Échap, Entrée et focus.

Limite : un plugin de l'éditeur peut encore créer sa fenêtre. Le guide le dit.

### D4. Le Sub Mesh écrit chez son parent

- Le Sub Mesh ne garde rien : ses lignes lisent et écrivent les parties du `StaticModelComponent` qui l'a créé, celles dont `slot.Mesh` est son mesh. Une ligne par partie.
- Même éditeur (`asset:material`), même historique et même bouton de remise que la catégorie « Materials ». Le code de la ligne est partagé entre les deux éditeurs.
- Le parent se trouve en remontant l'arbre, comme le fait `StaticModelSubMeshComponent.FindOwningModel()`. Écart à l’exécution (2.3) : la méthode reste privée, le runtime ne montrant pas ses membres `internal` à `CasaEngine.Editor` ; l’éditeur remonte lui-même `Parent` pour un Sub Mesh généré.
- Restent en lecture seule : Mesh, et le résumé du material par défaut. Un résumé « (generated LitDiffuseMaterial) » dit quand la texture de secours sert. Texture, Material Index et Sub Material Count sont retirés ; les données restent dans le `.staticModel`.
- ADR-0239 (E4) voulait un Sub Mesh en lecture seule. Le lieu de stockage qu'elle fixe ne change pas ; ADR-0538 change seulement où l'on peut agir.

### D5. Trouver la partie sous la souris

`CasaEngine.Editor/Runtime/StaticModelPartPicker.cs`, sans interface :

1. rayon de `GizmoRay.FromScreen`, celui de la sélection, juste aussi en vue 2D ;
2. objets que la vue laisse sélectionner, entités cachées comprises seulement si la vue les montre ;
3. boîte de chaque Sub Mesh, puis triangles du mesh dans son repère ; la touche la plus proche gagne ;
4. une face que le rendu élimine n'est pas touchée : le réglage du material dont la partie est dessinée décide, et une échelle qui met en miroir renverse les faces ;
5. le triangle donne le `SubMesh`, donc la partie.

Ce qui dessine sans être un Static Model (modèle animé, sprite, tile map, particules…) prend la souris quand sa boîte est rencontrée avant le triangle : refus qui nomme l'objet. Un modèle animé est testé par les boîtes de ses os. Ne prennent pas la souris : ce qui ne dessine rien en jeu (lumière, caméra, volume, son, sprite, tile map ou particules sans asset, film en fond de vue), un lens flare, dont le halo ne cache rien, et une boîte qui contient le point de départ du rayon. La boîte reste plus large que ce qui est dessiné ; écrit dans le guide.

Le calcul est refait seulement quand la souris a bougé, sans allocation. *Écarté* : un rendu d'identifiants par la carte graphique, plus lourd et inutile pour un geste.

### D6. Un material déposé

- Accepté : un seul `.material`, sur un Static Model, dans la vue du monde ou d'une entité. Chaque vue dit si elle accepte ; les autres aperçus gardent « non » par défaut.
- Application par `EditorWorldOperations.SetMaterialOverride`, avec le contexte d'historique de la vue. La sélection fait partie de la même entrée : l'annulation rend l'entité, le composant et toute la sélection du gizmo.
- Survol : boîte dessinée par `EditorHiddenEntityWireOverlayRenderer`, auquel on passe une couleur, et une ligne de texte en haut de la vue (« Crate, Lid », ou la raison du refus). Textes de l'interface en anglais, comme le reste de l'éditeur.
- En Play, le refus arrive dès le survol, pour tous les types d'assets.
- Material avec d'autres fichiers : les autres types gardent leur règle, le material est ignoré. Plusieurs materials seuls : refus.

### D7. Une texture déposée (Q1)

- `CasaEngine.EditorServices/Materials/TextureMaterialService.cs` : cherche `<nom>.material` à côté de la texture. S'il montre cette texture et n'est pas ouvert avec des changements non enregistrés, il est réutilisé ; sinon un nom libre est pris. Material `lit-diffuse` avec `base_color_texture`, comme celui que fabrique le moteur en secours.
- Écriture par `EditorAssetWriterService`, puis ajout au catalogue. Un échec d'écriture est montré et rien n'est appliqué.
- L'annulation ne supprime pas le fichier : un autre objet peut déjà l'utiliser.

*Écarté* : changer la texture du material en place. Tous les objets qui le partagent changeraient.

## MGUI ou éditeur

Tout est dans l'éditeur. MGUI fournit déjà la modale, la croix, la lecture des touches, la liste et la position du dépôt. Constat laissé à MGUI, sans tâche ici : `MGListBox.SelectedValue` est vide pour un élément sélectionné hors de la partie visible.

## ADR

- **0537** : tout dialogue de l'éditeur passe par `EditorDialog` ; un test le garde.
- **0538** : le Sub Mesh règle le material gardé par son modèle (précise ADR-0239).
- **0539** : material et texture déposés dans une vue ; partie visée, material créé pour une texture.

0537 est le premier numéro libre donné le 2026-12-26 ; à revérifier au commit.

## Risks / Trade-offs

- [Gros modèle, survol lent] → boîtes d'abord, un calcul par mouvement ; mesuré en 3.1 sur le plus gros modèle des démos, au plus 4 ms, sinon la tâche s'arrête.
- [La croix a un défaut propre à l'éditeur réel] → 1.1 commence par le reproduire dans l'éditeur ouvert.
- [Échap ferme et agit derrière] → le viewport n'a plus le clavier tant que la modale est là ; un test tient la touche enfoncée pendant la fermeture.
- [Modèle avec animation de forme] → la partie est cherchée sur la forme de repos ; écrit dans le guide.

## Migration Plan

Aucun fichier de projet ne change de forme. Retour arrière : retirer les commits.
