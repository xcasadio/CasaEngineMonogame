## ADDED Requirements

### Requirement: Point d'entrée d'un module éditeur

Un module éditeur SHALL fournir exactement une implémentation concrète d'`IEditorPlugin`, du contrat `CasaEngine.Editor.Extensibility`. L'éditeur SHALL l'activer après les modules runtime et avant le chargement du monde initial, dans l'ordre des dépendances.

#### Scenario: Activation à l'ouverture

- **WHEN** l'éditeur ouvre un projet dont un plugin a deux parties
- **THEN** la partie runtime est initialisée, puis la partie éditeur est activée, puis le monde est chargé

#### Scenario: Échec de l'activation

- **WHEN** l'activation d'un module éditeur lève une exception
- **THEN** ses enregistrements sont retirés, sa partie runtime reste active et les autres plugins sont activés

### Requirement: Éditeurs de composants

Un plugin SHALL pouvoir enregistrer un éditeur pour un type de composant. L'éditeur du type le plus proche du composant SHALL être choisi ; à distance égale, celui du plugin SHALL passer avant celui de l'éditeur. Les valeurs écrites par les propriétés du contrat SHALL être annulables. Sans enregistrement, le choix actuel MUST ne pas changer.

Source : `CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorRegistry.cs`

#### Scenario: Composant de plugin

- **WHEN** l'auteur sélectionne un composant dont le plugin a enregistré un éditeur, change une valeur, puis annule
- **THEN** l'inspecteur montre les sections du plugin et l'ancienne valeur revient

#### Scenario: Éditeur en erreur

- **WHEN** l'éditeur de composant d'un plugin lève une exception
- **THEN** l'erreur est journalisée avec l'identifiant du plugin et l'inspecteur générique s'affiche

#### Scenario: Valeur illisible

- **WHEN** l'accesseur de lecture donné par un plugin lève une exception
- **THEN** la dernière valeur reste affichée, l'erreur est journalisée une seule fois, et une modification de cette valeur est refusée

#### Scenario: Deux plugins pour un type

- **WHEN** un second plugin enregistre un éditeur pour un type déjà enregistré par un plugin
- **THEN** l'enregistrement est refusé et l'erreur nomme les deux plugins

### Requirement: Panneaux

Un plugin SHALL pouvoir enregistrer des panneaux d'outil. Chacun SHALL être ouvrable depuis le menu `Windows` et SHALL garder sa place dans la disposition enregistrée.

#### Scenario: Disposition enregistrée

- **WHEN** l'auteur ouvre un panneau de plugin, enregistre la disposition, rouvre le projet et charge la disposition
- **THEN** le panneau est présent avec son contenu

#### Scenario: Plugin absent

- **WHEN** la disposition cite un panneau dont le plugin est désactivé
- **THEN** l'éditeur affiche le contenu « panneau indisponible » et le reste de la disposition est chargé

#### Scenario: Panneau qui échoue sans arrêt

- **WHEN** le contenu d'un panneau lève une exception à deux mises à jour de suite, ou pendant son dessin
- **THEN** il est remplacé par « panneau indisponible » et l'éditeur continue

### Requirement: Commandes de menu

Un plugin SHALL pouvoir ajouter des commandes au menu `Tools`, sous son nom d'affichage, avec un état actif ou inactif lu à l'ouverture du menu. Une exception de commande SHALL être journalisée et MUST ne pas arrêter l'éditeur.

#### Scenario: Commande en erreur

- **WHEN** l'auteur lance une commande de plugin qui lève une exception
- **THEN** le journal cite le plugin et la commande, et l'éditeur continue

### Requirement: Types d'assets et leurs éditeurs

Un plugin SHALL pouvoir déclarer un type d'asset par extension, avec un nom d'affichage, un éditeur de document facultatif et une création facultative depuis un dossier du content browser. Une extension déjà connue MUST être refusée. Un document modifié SHALL suivre les questions d'enregistrement des autres documents.

#### Scenario: Ouverture d'un asset

- **WHEN** l'auteur ouvre un fichier dont l'extension est déclarée avec un éditeur
- **THEN** le document du plugin s'ouvre dans un onglet

#### Scenario: Fermeture d'un document modifié

- **WHEN** l'auteur ferme l'onglet d'un document de plugin modifié
- **THEN** l'éditeur demande s'il faut enregistrer, comme pour un document intégré

#### Scenario: Extension réservée

- **WHEN** un plugin déclare l'extension `.material`
- **THEN** l'enregistrement est refusé avec l'extension dans l'erreur

### Requirement: Fournisseurs de poignées de viewport

Un plugin SHALL pouvoir enregistrer un fournisseur de poignées pour un type de composant, dans le registre défini par le changement `add-viewport-component-handles`. Les règles de choix et le comportement des poignées sont celles de ce changement.

#### Scenario: Enregistrement par un plugin

- **WHEN** un plugin enregistre un fournisseur pour un de ses composants
- **THEN** le registre des poignées le rend pour ce type de composant, et ne le rend plus après la désactivation du plugin

### Requirement: Retrait par l'hôte

À la désactivation d'un module éditeur, l'éditeur SHALL retirer tous ses enregistrements, fermer ses panneaux et ses documents et retirer ses abonnements, même si le plugin ne les retire pas. Après un rechargement, les panneaux qui étaient ouverts SHALL être rouverts s'ils existent encore.

#### Scenario: Plugin qui oublie

- **WHEN** un plugin enregistre un éditeur de composant, un panneau, une commande, un type d'asset et un fournisseur, et que son `Deactivate` ne fait rien
- **THEN** après la désactivation, aucun registre ne contient d'élément de ce plugin et son contexte peut être déchargé

#### Scenario: Fermeture du projet

- **WHEN** l'auteur ouvre un autre projet
- **THEN** aucun panneau, menu ni type d'asset du projet précédent ne reste

### Requirement: Contrat indépendant de l'exécutable de l'éditeur

`CasaEngine.Editor.Extensibility` MUST ne pas référencer `CasaEngine.Editor`. Un plugin écrit avec ce seul contrat SHALL pouvoir utiliser tous les registres. Un module éditeur qui référence `CasaEngine.Editor` SHALL être chargé avec un avertissement.

#### Scenario: Test sans éditeur

- **WHEN** un test active un module éditeur avec un hôte factice qui implémente le contrat
- **THEN** ses enregistrements sont observables sans fenêtre ni périphérique graphique
