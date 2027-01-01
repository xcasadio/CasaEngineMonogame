## Purpose

Exactitude des résultats rendus par le monde, l'animation, les modèles et les outils.

## ADDED Requirements

### Requirement: Un monde vidé est vide
Vider un monde SHALL retirer toutes ses entités même si l'une lève une erreur, et cette erreur MUST rester visible (source : `World.cs`).

#### Scenario: Entité en erreur
- **WHEN** la deuxième de trois entités lève une erreur en quittant le monde
- **THEN** le monde est vide et l'erreur est remontée

### Requirement: La caméra de départ est active
La vue par défaut SHALL utiliser une caméra active, enfants compris (source : `DefaultRuntimeViewBootstrapper.cs`).

#### Scenario: Caméra portée par un personnage
- **WHEN** la seule caméra active est sur une entité enfant
- **THEN** le jeu démarre avec cette caméra

### Requirement: Un échec silencieux est écrit au journal
Un message différé sans destinataire et un chemin introuvable en cinématique SHALL être écrits au journal (sources : `WorldMessageBus.cs`, `CutsceneActionCoroutineFactory.cs`).

#### Scenario: Destinataire parti
- **WHEN** le destinataire d'un message différé quitte le monde avant la livraison
- **THEN** le journal nomme le message et le destinataire

### Requirement: Le chemin rendu est le plus court
La recherche sur grille SHALL rendre un chemin de coût minimal, même avec des coûts inférieurs à 1 (source : `GridPathfinder2D`).

#### Scenario: Route rapide
- **WHEN** un détour par des cases de coût 0,5 coûte moins que la ligne droite
- **THEN** le chemin prend le détour

### Requirement: La boîte d'un modèle animé entoure son maillage
La boîte d'un modèle animé importé MUST NOT contenir l'origine quand le maillage en est loin (source : `GltfRiggedModelReader.cs`).

#### Scenario: Maillage décalé
- **WHEN** un maillage va de 10 à 12 sur chaque axe
- **THEN** sa boîte va de 10 à 12

### Requirement: Le nom affiché est le nom écrit
Un nom de personnage SHALL être affiché tel quel, sans mise en forme (source : `DialogueScreen.cs`).

#### Scenario: Nom avec crochets
- **WHEN** le personnage s'appelle `[b]Ana`
- **THEN** l'écran montre `[b]Ana`

### Requirement: Un plantage garde son erreur d'origine
Le rapport de plantage de l'éditeur MUST contenir l'erreur d'origine, même si le dossier courant est protégé (source : `CasaEngine.Editor/Program.cs`).

#### Scenario: Dossier protégé
- **WHEN** l'éditeur plante alors que le dossier courant refuse l'écriture
- **THEN** l'erreur d'origine est écrite dans le dossier de données de l'éditeur
