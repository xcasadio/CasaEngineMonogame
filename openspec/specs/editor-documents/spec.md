# editor-documents Specification

## Purpose

Ce que l'éditeur garantit pour les documents ouverts, sa disposition, ses propres fichiers et le rechargement d'un document.

## Requirements

### Requirement: Un document ouvert n'a qu'un onglet
L'éditeur SHALL retrouver un document ouvert qu'il soit docké, flottant ou masqué, et SHALL montrer son état modifié dans son titre à ces trois endroits (source : `CasaEngine.Editor/GameEditor.cs`).

#### Scenario: Rouvrir un document détaché
- **WHEN** un document est dans une fenêtre flottante et que l'auteur ouvre encore son asset
- **THEN** la fenêtre flottante passe devant et aucun second onglet n'est créé

#### Scenario: Modifier un document détaché
- **WHEN** l'auteur modifie un document flottant
- **THEN** son titre montre « * » jusqu'à l'enregistrement

### Requirement: La disposition garde les documents ouverts
Charger ou réinitialiser la disposition MUST garder les documents ouverts, leur contenu et leurs modifications.

#### Scenario: Réinitialiser avec un document modifié
- **WHEN** un son modifié est ouvert et que l'auteur réinitialise la disposition
- **THEN** le son est toujours ouvert, avec ses modifications

#### Scenario: Document disparu
- **WHEN** la disposition enregistrée cite un document dont le fichier n'existe plus
- **THEN** son panneau est retiré et un message nomme le fichier

### Requirement: Les fichiers de l'éditeur ne sont pas perdus
L'éditeur SHALL écrire ses préférences, sa disposition et l'état de ses vues sans pouvoir laisser un fichier à moitié écrit, et SHALL garder une copie d'un fichier illisible avant de le remplacer.

#### Scenario: Préférences illisibles
- **WHEN** le fichier de préférences n'est pas lisible
- **THEN** l'éditeur prend les valeurs par défaut, copie le fichier à côté et nomme la copie

### Requirement: L'automation ne remplace pas une modification de l'auteur
À la fin d'une exécution, l'automation MUST remettre un fichier texte ou binaire seulement si son contenu est encore celui qu'elle a écrit.

#### Scenario: Image changée pendant l'exécution
- **WHEN** l'auteur change une image pendant que l'automation tourne
- **THEN** son image reste et un message nomme le fichier

### Requirement: Une erreur de sauvegarde est montrée
Quand une sauvegarde échoue, quelle que soit l'erreur non fatale, l'éditeur SHALL montrer un message et MUST garder le document modifié.

#### Scenario: Erreur inattendue
- **WHEN** l'écriture d'un monde lève une erreur d'un type non prévu
- **THEN** l'éditeur reste ouvert, montre l'erreur, et le monde reste marqué modifié

### Requirement: Reload demande avant d'effacer
Le bouton Reload d'un document modifié SHALL demander avant d'effacer les modifications (source : `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs`).

#### Scenario: Annuler
- **WHEN** un son a des réglages non enregistrés et que l'auteur choisit Reload puis Cancel
- **THEN** les réglages restent et le document reste modifié

#### Scenario: Rien à perdre
- **WHEN** le document n'est pas modifié
- **THEN** Reload recharge sans question

### Requirement: Un réglage absent prend sa valeur par défaut
Un réglage que le fichier du projet n'écrit pas SHALL prendre sa valeur par défaut, jamais celle du projet ouvert avant (source : `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs`).

#### Scenario: Deux projets de suite
- **WHEN** un projet avec `VSyncEnabled` à `false` est ouvert, puis un projet sans cette clé
- **THEN** le second a la valeur par défaut
