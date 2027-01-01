## Purpose

Ce que le moteur et l'éditeur garantissent devant un fichier invalide ou incomplet.

## ADDED Requirements

### Requirement: Rien n'est perdu en silence
Un contenu que le lecteur ne comprend pas SHALL produire une erreur ou un avertissement, et MUST NOT disparaître à l'enregistrement suivant sans message (sources : `ParticleEffectAssetJsonSerializer.cs`, `SerializedProperties.cs`).

#### Scenario: Émetteur abîmé
- **WHEN** un effet contient un émetteur qui n'est pas un objet
- **THEN** le chargement échoue en nommant le fichier et le rang de l'émetteur

#### Scenario: Propriété non publique
- **WHEN** un script marque une propriété privée pour l'enregistrement
- **THEN** une erreur nomme le type et la propriété

### Requirement: Une valeur de liste inconnue est refusée
Un champ à choix SHALL accepter seulement les valeurs connues, combinaisons comprises pour un type à options multiples (source : `JsonHelper.cs`).

#### Scenario: Numéro inconnu
- **WHEN** un fichier contient `"99"` pour un choix qui a trois valeurs
- **THEN** l'erreur nomme le champ et la valeur

### Requirement: Les calques groupés de Tiled sont importés
L'import Tiled SHALL reprendre les calques de tuiles d'un groupe dans leur ordre, et MUST signaler ce qu'il ne reprend pas (source : `TiledMapImporter.cs`).

#### Scenario: Groupe de deux calques
- **WHEN** une carte contient un groupe `Décor` avec deux calques de tuiles
- **THEN** la carte importée a ces deux calques, nommés `Décor/…`

#### Scenario: Calque d'objets
- **WHEN** une carte contient un calque d'objets, dans un groupe ou non
- **THEN** il est importé, car un jeu peut le lire, et un seul avertissement dit que le moteur ne l'utilise pas

### Requirement: Une erreur locale reste locale
Une animation absente ou un réglage de son invalide MUST NOT empêcher le reste de l'entité ou du son de fonctionner, et une même erreur SHALL être écrite une seule fois (sources : `AnimatedSpriteComponent.cs`, `SoundAsset.cs`, `ShaderVariantLibrary.cs`).

#### Scenario: Animation absente
- **WHEN** le `.anim2d` d'une entité manque
- **THEN** l'entité démarre et le journal nomme le fichier absent

#### Scenario: Shader en erreur
- **WHEN** un shader en erreur est dessiné pendant cent images
- **THEN** le journal contient une seule ligne pour cette erreur

### Requirement: Une erreur de lecture nomme le fichier et le champ
Une erreur de lecture d'un asset ou d'un projet SHALL donner le fichier, et le champ quand il est connu.

#### Scenario: Projet sans FirstWorldLoaded
- **WHEN** un fichier de projet n'a pas `FirstWorldLoaded`
- **THEN** l'erreur cite le fichier et `FirstWorldLoaded`

#### Scenario: Nœud de dialogue inconnu
- **WHEN** un jeu lance un nœud de dialogue qui n'existe pas
- **THEN** le journal nomme le dialogue et le nœud
