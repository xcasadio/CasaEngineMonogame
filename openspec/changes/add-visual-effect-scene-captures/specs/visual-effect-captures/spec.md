## ADDED Requirements

### Requirement: Image d'un groupe d'entités

Un `.vfx` SHALL accepter des images nommées dans `captures`. La source `entities` SHALL rendre une seule fois, par la caméra déclarée, les entités de `targets` ou du groupe `group`, enfants compris, et rien d'autre. Exactement une de ces deux clés MUST être présente.

Source : ADR-0413 ; `CasaEngine/Framework/Rendering/RenderPipeline.cs`

#### Scenario: Vue de dessus d'un sol

- **WHEN** une caméra orthographique de 40 m vise le sol de haut, avec un personnage dessus
- **THEN** l'image montre le sol seul, son centre au point de l'ancre

#### Scenario: Sol caché au même pas

- **WHEN** la cutscene joue l'effet et cache le sol au même pas
- **THEN** l'image montre le sol, et le vrai sol n'est pas dessiné

#### Scenario: Rôle absent

- **WHEN** `targets` nomme un rôle que la lecture ne lie pas
- **THEN** l'effet ne démarre pas et l'erreur nomme la capture et le rôle

#### Scenario: Soumission du jeu

- **WHEN** le jeu a soumis un maillage pendant sa mise à jour
- **THEN** ce maillage n'est pas dans l'image et reste dessiné dans la vue

### Requirement: Maillage qui montre une image

Un élément `mesh` avec `texture_capture` SHALL montrer l'image nommée à la place de la texture de son modèle, pendant toute sa vie. Il MUST être dessiné dès sa première image quand la source est `entities`. Un nom inconnu MUST être une erreur de validation avec son chemin.

Source : ADR-0413 ; `CasaEngine/Framework/Rendering/Models/StaticModelEffectDraw.cs`

#### Scenario: Couleur conservée

- **WHEN** un plan opaque avec l'image d'un sol mat, sans ombre ni brouillard, est posé à la place de ce sol
- **THEN** ses pixels ont la couleur du sol à l'arrondi près, en `Legacy` et en `LinearHdr`

#### Scenario: Le décor change ensuite

- **WHEN** le sol est déplacé après la prise
- **THEN** le maillage garde l'image prise

### Requirement: Surface opaque d'un maillage d'effet

Un `mesh` avec `surface: opaque` SHALL lire et écrire la profondeur dans la file opaque et rejeter les pixels d'alpha inférieur à 0,5. `blend` et les pistes `blend` et `opacity` MUST y être refusés. Sans la clé, l'image MUST rester identique au bit près.

Source : ADR-0413 ; `CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs`

#### Scenario: Flamme au-dessus du sol

- **WHEN** une particule est au-dessus d'un sol opaque dont le centre est plus proche de la caméra qu'elle
- **THEN** la particule reste visible

#### Scenario: Bosse devant un creux

- **WHEN** une partie du maillage en cache une autre
- **THEN** seule la partie la plus proche est visible, quel que soit l'ordre des triangles

### Requirement: Temps, durée de vie et coût

L'image SHALL être prise à `start_seconds`, sur le temps du monde ou l'horloge avancée par le jeu, et gardée pendant une pause. Sa cible MUST retourner à la réserve après le dernier dessin de l'effet. Une image dessinée après la prise MUST n'allouer aucune mémoire.

Source : ADR-0413 ; ADR-0378 ; `CasaEngine/Framework/Rendering/RenderTargetPool.cs`

#### Scenario: Fin interpolée

- **WHEN** l'effet finit sur une horloge dessinée avec interpolation
- **THEN** la cible n'est rendue qu'après le dernier pas dessiné

#### Scenario: Cent lectures

- **WHEN** l'effet est joué puis arrêté cent fois
- **THEN** le nombre de cibles de la réserve ne croît pas après la première lecture

### Requirement: Format et édition des captures

Un `.vfx` qui utilise `captures`, `texture_capture` ou `surface` SHALL prendre la nouvelle version ; dans une version plus ancienne, ces clés SHALL être refusées avec leur chemin. Un fichier qui ne les utilise pas MUST garder ses octets. L'éditeur SHALL ajouter, régler, renommer, supprimer, annuler, enregistrer et montrer une capture.

Source : ADR-0413 ; `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`

#### Scenario: Renommage

- **WHEN** l'utilisateur renomme une capture citée par deux éléments, puis annule
- **THEN** les deux éléments suivent le nouveau nom, puis retrouvent l'ancien en une seule annulation
