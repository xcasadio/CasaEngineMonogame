# screen-editor Specification

## Purpose

Décrire ce que l'éditeur d'écrans UI (screen editor) de CasaEngine fait aujourd'hui : modèle de document, aperçu, sérialisation XAML sans perte, commandes d'édition annulables et flux d'enregistrement. Ce document décrit le comportement existant de `CasaEngine.EditorServices/ScreenEditor` et des panneaux de `CasaEngine.Editor`.

## Requirements

### Requirement: Un écran est un couple .uiscreen et XAML

L'éditeur SHALL représenter un écran par un fichier `.uiscreen` (descripteur JSON portant `id`, `name`, `source_xaml_file`) et un fichier `.xaml` MGUI, et SHALL lire dans le descripteur les champs optionnels `theme_name`, `preview_resolution` (défaut 1920x1080), `resource_files` et `design_time_data_file`. Un fichier `.screen` sans `source_xaml_file` est refusé par l'éditeur.

Source : `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`

#### Scenario: Descripteur minimal

- **WHEN** un `.uiscreen` ne contient que `id`, `name` et `source_xaml_file`
- **THEN** il se charge avec les autres champs à leur valeur par défaut

#### Scenario: Fichier .screen sans source XAML

- **WHEN** l'utilisateur ouvre un fichier `.screen` sans `source_xaml_file`
- **THEN** l'éditeur de screens le refuse

### Requirement: Le document est la source de vérité

L'éditeur SHALL tenir l'état éditable dans un modèle de document (racine, ressources, nœuds avec identifiant stable, propriétés) distinct des contrôles runtime MGUI, et SHALL reconstruire l'aperçu à partir de ce document ; un clic dans l'aperçu sélectionne un identifiant de nœud du document et ne modifie pas un contrôle runtime.

Source : `docs/editor/ui-screen-editor/architecture.md`, `CasaEngine.EditorServices/ScreenEditor/DocumentModel/UIScreenDocument.cs`

#### Scenario: Sélection dans l'aperçu

- **WHEN** l'utilisateur clique un élément dans l'aperçu
- **THEN** l'identifiant du nœud du document correspondant devient la sélection

### Requirement: Ouverture puis enregistrement sans perte

L'éditeur SHALL conserver le `XDocument` d'origine du XAML et SHALL, à l'enregistrement d'un document non modifié sémantiquement, réécrire le fichier octet pour octet (fins de ligne, encodage, BOM) ; pour un document modifié, il SHALL conserver commentaires, déclarations de namespace et préfixes, ordre des attributs et éléments de propriété (`Canvas.Left`, `Window.Resources`) et ne changer que ce qui a été édité.

Source : `docs/editor/ui-screen-editor/xaml-support-matrix.md`, `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenDocumentFileWriter.cs`, `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenXamlSerializer.cs`

#### Scenario: Enregistrement sans modification

- **WHEN** l'utilisateur enregistre un écran qu'il n'a pas modifié
- **THEN** le fichier XAML écrit est identique octet pour octet à l'original

#### Scenario: Modification d'un attribut

- **WHEN** l'utilisateur modifie un attribut et enregistre
- **THEN** les commentaires et les préfixes du fichier d'origine sont conservés

### Requirement: Limites connues de la sérialisation

L'éditeur SHALL, pour un nœud déplacé vers un autre parent ou ajouté dans l'éditeur, le réécrire sans la mise en forme d'origine (attributs triés par nom, namespace par défaut `clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core`) ; les commentaires que contenait un nœud déplacé vers un autre parent sont perdus, et une balise fermante est toujours réécrite `</nom>`.

Source : `docs/editor/ui-screen-editor/xaml-support-matrix.md`

#### Scenario: Déplacement vers un autre parent

- **WHEN** un nœud contenant un commentaire est déplacé sous un autre parent
- **THEN** il est réécrit sans mise en forme d'origine et le commentaire est perdu

### Requirement: Sous-ensemble XAML pris en charge

L'éditeur SHALL analyser une racine unique (une erreur est levée pour un XAML vide), stocker les attributs simples comme propriétés textuelles, mapper `Name` sur le nom du nœud, transformer les éléments enfants non qualifiés en nœuds et conserver les éléments de propriété (`Owner.Prop`) en XAML brut ; il SHALL ne proposer aucune édition structurée des styles complexes ni des templates de contrôle, dont le XAML brut est conservé.

Source : `docs/editor/ui-screen-editor/xaml-support-matrix.md`, `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenXamlParser.cs`

#### Scenario: XAML vide

- **WHEN** le XAML à analyser est vide ou sans élément racine
- **THEN** l'analyse lève une erreur

#### Scenario: Style dans Window.Resources

- **WHEN** un écran contient un style complexe dans `Window.Resources`
- **THEN** il est ouvrable et enregistrable sans perte mais n'est pas éditable structurellement

### Requirement: Validation du document

L'éditeur SHALL valider les propriétés du registre d'inspecteur (entiers, nombres, booléens valides) et SHALL ignorer les propriétés de type XAML brut ; il ne fait pas de validation sémantique complète MGUI, l'aperçu chargeant le XAML sérialisé avec le parseur MGUI.

Source : `docs/editor/ui-screen-editor/xaml-support-matrix.md`, `CasaEngine.EditorServices/ScreenEditor/Xaml/UIScreenValidator.cs`

#### Scenario: Valeur numérique invalide

- **WHEN** une propriété du registre attend un nombre et contient du texte
- **THEN** la validation renvoie une erreur pour cette propriété

### Requirement: Aperçu runtime

L'éditeur SHALL construire l'aperçu en sérialisant le document et en le chargeant par `XAMLParser.LoadRootWindow`, en enveloppant la racine dans un `Window` de 1280x720 par défaut si elle n'en est pas un, et SHALL proposer les présélections de résolution 1280x720, 1920x1080, 375x667 et 768x1024 ; l'aperçu n'utilise pas le champ `preview_resolution` du descripteur.

Source : `docs/editor/ui-screen-editor/architecture.md`, `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewBuilder.cs`, `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:132`

#### Scenario: Racine qui n'est pas un Window

- **WHEN** la racine du document n'est pas un `Window`
- **THEN** l'aperçu l'enveloppe dans un `Window` de 1280x720

### Requirement: Données de conception

L'éditeur SHALL, lorsque `design_time_data_file` est présent, instancier le type nommé par `view_model_type` (nom complet) depuis l'assembly de jeu enregistré, le remplir avec `values` et l'utiliser comme contexte de données de l'aperçu ; une erreur est rapportée dans l'aperçu sans lever, et l'aperçu s'affiche alors sans contexte de données. En mode conception, les `TextBlock`, `TextBox` et `Button` sans texte reçoivent un texte d'exemple.

Source : `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenDesignTimeDataLoader.cs`, `CasaEngine.EditorServices/ScreenEditor/UIScreenMockDataContext.cs`

#### Scenario: Type de vue modèle introuvable

- **WHEN** `view_model_type` ne se résout dans aucun assembly enregistré
- **THEN** l'aperçu signale l'erreur et se rend sans contexte de données

### Requirement: Commandes d'édition annulables

L'éditeur SHALL exécuter toute modification du document par une commande empilée dans une pile annuler/rétablir (ajout, suppression, duplication, collage, déplacement d'enfant, renommage, changement de propriété, contrainte, commande composite) ; un déplacement ou redimensionnement dans l'aperçu produit une seule commande à la fin du glissement, et une saisie de texte dans l'inspecteur est regroupée en une transaction. Annuler s'obtient par `Ctrl+Z`, rétablir par `Ctrl+Y` ou `Ctrl+Shift+Z`.

Source : `docs/editor/ui-screen-editor/architecture.md`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, `CasaEngine.EditorServices/ScreenEditor/Commands/UICommandStack.cs`

#### Scenario: Glissement dans l'aperçu

- **WHEN** l'utilisateur déplace un élément par glissement puis relâche
- **THEN** une seule commande est empilée et un seul Annuler la défait

### Requirement: Panneaux de l'éditeur et sélection

L'éditeur SHALL fournir les panneaux hiérarchie, inspecteur, aperçu et boîte à outils, reliés par une sélection partagée (simple et multiple) ; ajouter un contrôle se fait par clic sur la boîte à outils, qui insère après le nœud sélectionné ou dedans, sans glisser-déposer depuis la boîte à outils.

Source : `docs/editor/ui-screen-editor/architecture.md`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, `CasaEngine.EditorServices/ScreenEditor/Selection/UIScreenSelectionService.cs`

#### Scenario: Ajout par clic

- **WHEN** l'utilisateur clique un contrôle de la boîte à outils avec un nœud sélectionné
- **THEN** un nœud de ce type est inséré après ou dans le nœud sélectionné

### Requirement: Magnétisme et déplacement dans l'aperçu

L'éditeur SHALL permettre, dans l'aperçu, de déplacer un élément (par `Margin` ou par sa position dans un `StackPanel`) et de le redimensionner par une poignée d'angle, avec un magnétisme optionnel sur une grille de 32 pixels.

Source : `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:145`

#### Scenario: Magnétisme actif

- **WHEN** le magnétisme est activé et l'utilisateur déplace un élément
- **THEN** la position se cale sur la grille de 32 pixels

### Requirement: Enregistrement et fermeture

L'éditeur SHALL enregistrer chaque écran modifié par File > Save ou `Ctrl+S` (l'indicateur de modification disparaît, sélection et historique d'annulation conservés), demander d'enregistrer (Oui/Non/Annuler) à la fermeture d'un onglet modifié ou à la sortie de l'éditeur, annuler la fermeture ou la sortie si l'enregistrement échoue, et recharger l'aperçu lorsqu'un fichier XAML est modifié sur le disque par un autre programme.

Source : `docs/editor/ui-screen-editor/xaml-support-matrix.md`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`

#### Scenario: Fermeture d'un écran modifié

- **WHEN** l'utilisateur ferme l'onglet d'un écran modifié
- **THEN** l'éditeur propose d'enregistrer avec Oui, Non ou Annuler

### Requirement: Création de l'écran hors éditeur

L'éditeur SHALL ne proposer aucune commande du navigateur de contenu qui crée un écran UI : le `.uiscreen` et le `.xaml` se créent à la main, puis le `.uiscreen` s'ouvre dans l'éditeur depuis le navigateur de contenu par son extension.

Source : `docs/editor/ui-screen-editor/screen-authoring-conventions.md`

#### Scenario: Nouvel écran

- **WHEN** l'utilisateur ouvre le menu contextuel du navigateur de contenu
- **THEN** aucune commande de création d'écran UI n'y figure

### Requirement: Champs d'écran piloté par les données conservés

L'éditeur SHALL écrire dans le `.uiscreen` les champs d'un écran piloté par les données (`ui_commands`, avec les actions de type inconnu réécrites telles quelles, `ui_animations` et `input_commands`) lorsqu'ils sont présents, et SHALL toujours écrire `theme_name`, `preview_resolution` et `resource_files`.

Source : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:627`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`

#### Scenario: Écran avec commandes

- **WHEN** un écran portant `ui_commands` est enregistré
- **THEN** le `.uiscreen` écrit contient encore le tableau `ui_commands`

#### Scenario: Écran avec animations et commandes d'entrée

- **WHEN** un écran portant `ui_animations` et `input_commands` est ouvert puis enregistré dans l'éditeur
- **THEN** le `.uiscreen` écrit contient les deux tableaux, avec les mêmes animations, les mêmes noms, les mêmes commandes de fin et les mêmes liaisons d'entrée

#### Scenario: Écran sans animations

- **WHEN** un écran qui ne porte ni `ui_animations` ni `input_commands` est enregistré
- **THEN** le `.uiscreen` écrit ne contient aucun des deux champs

### Requirement: Lecture des animations dans l'aperçu

L'éditeur SHALL proposer, dans l'aperçu d'un écran qui déclare `ui_animations`, le choix d'une animation, sa lecture et sa remise à zéro. La lecture fait avancer l'animation avec le temps écoulé, sans lancer sa commande de fin. La remise à zéro arrête l'animation et rend aux éléments leurs valeurs du document.

#### Scenario: Lecture

- **WHEN** l'auteur choisit l'animation `intro` dans l'aperçu et la lance
- **THEN** l'aperçu joue `intro` à sa durée réelle, et aucune commande de l'écran n'est exécutée

#### Scenario: Remise à zéro

- **WHEN** l'auteur remet à zéro une animation pendant ou après sa lecture
- **THEN** les éléments animés reprennent les valeurs que déclare le document

#### Scenario: Animation invalide

- **WHEN** une animation du document vise un élément absent du XAML
- **THEN** l'aperçu signale l'erreur en nommant l'animation, et ne propose pas de la lire
