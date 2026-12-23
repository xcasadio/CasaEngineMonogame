# Spec Delta

## ADDED Requirements

### Requirement: Document conservé quand l'aperçu échoue

L'éditeur SHALL garder le document d'un écran dont l'aperçu ne se construit pas, afficher l'erreur, et permettre d'annuler et d'enregistrer. L'échec de l'enregistrement SHALL être signalé sans fermer l'éditeur.

#### Scenario: Valeur refusée par MGUI

- **WHEN** une valeur saisie fait échouer l'aperçu
- **THEN** l'erreur est affichée, et le document s'annule et s'enregistre toujours

### Requirement: Racine de l'écran protégée

L'éditeur SHALL refuser, avec un message et sans entrée d'historique, de supprimer ou de couper la racine d'un écran, et d'ajouter un contrôle sans sélection quand la racine ne peut pas avoir d'enfant.

#### Scenario: Suppression de la racine

- **WHEN** l'utilisateur supprime ou coupe le nœud racine
- **THEN** l'éditeur refuse avec un message, et le document et le presse-papiers ne changent pas

#### Scenario: Ajout dans une racine feuille

- **WHEN** la racine est un `TextBlock`, rien n'est sélectionné, et l'utilisateur clique un contrôle de la boîte à outils
- **THEN** l'éditeur refuse avec un message et le document ne change pas

## MODIFIED Requirements

### Requirement: Commandes d'édition annulables

L'éditeur SHALL exécuter toute modification du document par une commande empilée dans une pile annuler/rétablir (ajout, suppression, duplication, collage, déplacement d'enfant, renommage, changement de propriété, contrainte, commande composite) ; un déplacement ou redimensionnement dans l'aperçu produit une seule commande à la fin du glissement, et une saisie de texte dans l'inspecteur est regroupée en une transaction. Rétablir SHALL remettre les mêmes nœuds, avec les mêmes identifiants. Annuler s'obtient par `Ctrl+Z`, rétablir par `Ctrl+Y` ou `Ctrl+Shift+Z`.

Source : `docs/editor/ui-screen-editor/architecture.md`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, `CasaEngine.EditorServices/ScreenEditor/Commands/UICommandStack.cs`

#### Scenario: Glissement dans l'aperçu

- **WHEN** l'utilisateur déplace un élément par glissement puis relâche
- **THEN** une seule commande est empilée et un seul Annuler la défait

#### Scenario: Rétablir un ajout puis une modification

- **WHEN** l'utilisateur ajoute un contrôle, change une de ses propriétés, annule les deux puis les rétablit
- **THEN** le contrôle porte le même identifiant et la propriété modifiée

#### Scenario: Annuler la première pose d'une propriété

- **WHEN** l'utilisateur pose une propriété absente du XAML, annule et enregistre
- **THEN** le XAML écrit ne contient pas cette propriété et est identique octet pour octet à l'original

### Requirement: Enregistrement et fermeture

L'éditeur SHALL enregistrer chaque écran modifié par File > Save ou `Ctrl+S` (l'indicateur de modification disparaît, sélection et historique d'annulation conservés), demander d'enregistrer (Oui/Non/Annuler) à la fermeture d'un onglet modifié ou à la sortie de l'éditeur, annuler la fermeture ou la sortie si l'enregistrement échoue, et recharger un écran non modifié dont le fichier change sur le disque. Pour un écran modifié, il SHALL garder les modifications non enregistrées et avertir, puis demander par Oui ou Non avant qu'un enregistrement écrase la version externe. Sans personne devant l'écran (automatisation, pilotage à distance), il SHALL refuser cet enregistrement avec une erreur.

Source : `docs/editor/ui-screen-editor/xaml-support-matrix.md`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`

#### Scenario: Fermeture d'un écran modifié

- **WHEN** l'utilisateur ferme l'onglet d'un écran modifié
- **THEN** l'éditeur propose d'enregistrer avec Oui, Non ou Annuler

#### Scenario: Changement externe d'un écran non modifié

- **WHEN** un autre programme modifie le XAML d'un écran ouvert et non modifié
- **THEN** l'éditeur recharge l'écran

#### Scenario: Changement externe d'un écran modifié

- **WHEN** un autre programme modifie le XAML d'un écran qui porte des modifications non enregistrées
- **THEN** les modifications restent dans l'éditeur et un avertissement est affiché

#### Scenario: Enregistrement après un changement externe

- **WHEN** l'utilisateur enregistre un écran dont le fichier a changé sur le disque depuis son chargement
- **THEN** l'éditeur demande « le fichier a changé, l'écraser ? » par Oui ou Non

#### Scenario: Refus d'écraser

- **WHEN** l'utilisateur répond Non à cette question
- **THEN** le fichier externe est intact, l'écran reste modifié et la fermeture en cours est annulée

#### Scenario: Enregistrement sans personne devant l'écran

- **WHEN** l'automatisation ou une commande à distance enregistre un écran dont le fichier a changé sur le disque
- **THEN** l'écran n'est pas écrit, reste modifié, et l'appelant reçoit une erreur
