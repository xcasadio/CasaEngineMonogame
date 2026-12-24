## ADDED Requirements

### Requirement: Image d'entités désignées

Un `.vfx` SHALL accepter des images nommées dans `captures`. La source `entities` SHALL rendre une seule fois, par la caméra orthographique déclarée, les entités de `targets`, descendants compris, et rien d'autre. Une entité désignée MUST être dessinée même cachée ; un descendant MUST suivre sa propre visibilité. L'image MUST être opaque.

Source : ADR-0413 ; `CasaEngine/Framework/Rendering/RenderPipeline.cs`

#### Scenario: Vue de dessus d'un sol

- **WHEN** une caméra orthographique de 40 m vise le sol de haut, avec un personnage dessus
- **THEN** l'image montre le sol seul, son centre au point de l'ancre

#### Scenario: Sol caché au même pas

- **WHEN** la cutscene joue l'effet et cache le sol au même pas
- **THEN** l'image montre le sol, et le vrai sol n'est pas dessiné

#### Scenario: Enfant caché

- **WHEN** le sol désigné a un enfant caché
- **THEN** l'image montre le sol sans cet enfant

#### Scenario: Texture d'alpha partiel sur un matériau opaque

- **WHEN** le sol a un matériau opaque dont la texture a un alpha de 0,5, et un décalque transparent posé dessus
- **THEN** l'image a la couleur du sol et du décalque, et un alpha de 1 partout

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

#### Scenario: Vues de modes différents

- **WHEN** une image prise en lumière linéaire est montrée dans une vue `Legacy` et dans une vue `LinearHdr`
- **THEN** chaque vue montre la couleur que son pipeline donne à cette lumière, sans double décodage

#### Scenario: Le décor change ensuite

- **WHEN** le sol est déplacé après la prise
- **THEN** le maillage garde l'image prise

### Requirement: Surface opaque d'un maillage d'effet

Un `mesh` avec `surface: opaque` SHALL lire et écrire la profondeur dans la file opaque, rejeter les pixels d'alpha inférieur à 0,5 et suivre la déformation de profondeur de la vue comme le décor. `blend`, les pistes `blend` et `opacity` et `render_layer: background` MUST y être refusés. Sans la clé, l'image MUST rester identique au bit près.

Source : ADR-0413 ; `CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs`

#### Scenario: Flamme au-dessus du sol

- **WHEN** une particule est au-dessus d'un sol opaque dont le centre est plus proche de la caméra qu'elle
- **THEN** la particule reste visible

#### Scenario: Vue à profondeur déformée

- **WHEN** la vue applique une déformation de profondeur
- **THEN** le maillage opaque reste à la place du sol qu'il remplace, et sa profondeur est la même dans la passe de profondeur et dans la passe de couleur

#### Scenario: Bosse devant un creux

- **WHEN** une partie du maillage en cache une autre
- **THEN** seule la partie la plus proche est visible, quel que soit l'ordre des triangles

### Requirement: Temps, durée de vie et coût

L'image SHALL être prise à `start_seconds`, sur le temps du monde ou l'horloge avancée par le jeu, et gardée pendant une pause. Sa cible MUST retourner à la réserve après le dernier dessin de l'effet, puis être libérée si elle reste inutilisée. Une image dessinée après la prise MUST n'allouer aucune mémoire de plus qu'une image sans capture.

Source : ADR-0413 ; ADR-0378 ; `CasaEngine/Framework/Rendering/RenderTargetPool.cs`

#### Scenario: Fin interpolée

- **WHEN** l'effet finit sur une horloge dessinée avec interpolation
- **THEN** la cible n'est rendue qu'après le dernier pas dessiné

#### Scenario: Cent lectures

- **WHEN** l'effet est joué puis arrêté cent fois
- **THEN** le nombre de cibles de la réserve ne croît pas après la première lecture

#### Scenario: Cible inutilisée

- **WHEN** plus aucune capture n'utilise une taille pendant plus de quatre rendus
- **THEN** sa cible libre est libérée

#### Scenario: Contenu perdu

- **WHEN** le périphérique perd le contenu de l'image, puis le perd de nouveau
- **THEN** l'image est reprise la première fois, n'est plus montrée la seconde, et un seul avertissement est écrit

### Requirement: Format et édition des captures

Un `.vfx` qui utilise `captures`, `texture_capture` ou `surface` SHALL prendre la version 14 ; dans une version plus ancienne, ces clés SHALL être refusées avec leur chemin. Un fichier qui ne les utilise pas MUST garder ses octets. L'éditeur SHALL ajouter, régler, renommer, supprimer, annuler, enregistrer et montrer une capture.

Source : ADR-0413 ; `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs`

#### Scenario: Renommage

- **WHEN** l'utilisateur renomme une capture citée par deux éléments, puis annule
- **THEN** les deux éléments suivent le nouveau nom, puis retrouvent l'ancien en une seule annulation
