## ADDED Requirements

### Requirement: Image d'entités désignées

Un `.vfx` SHALL accepter des images nommées dans `captures`. La source `entities` SHALL rendre les entités désignées, descendants compris, et rien d'autre, une seule fois par défaut, par une caméra déclarée ou par celle de la vue. Une entité désignée MUST être dessinée même cachée ; un descendant MUST suivre sa propre visibilité. L'image MUST être opaque par défaut.

Source : ADR-0568 ; `CasaEngine/Framework/Rendering/RenderPipeline.cs`

#### Scenario: Vue de dessus d'un sol

- **WHEN** une caméra orthographique de 40 m vise le sol de haut, avec un personnage dessus
- **THEN** l'image montre le sol seul, son centre au point de l'ancre

#### Scenario: Sol caché au même pas

- **WHEN** la cutscene joue l'effet et cache le sol au même pas
- **THEN** l'image montre le sol, et le vrai sol n'est pas dessiné

#### Scenario: Enfant caché

- **WHEN** le sol désigné a un enfant caché
- **THEN** l'image montre le sol sans cet enfant

#### Scenario: Ombre portée par une entité enfant

- **WHEN** l'entité désignée porte son ombre dans une entité enfant, et que la cutscene cache les deux au pas où l'effet démarre
- **THEN** l'image montre l'entité sans son ombre

#### Scenario: Entité d'un élément d'effet

- **WHEN** `targets` nomme l'entité d'un élément d'effet
- **THEN** le départ échoue avec un message, et rien n'est capturé

#### Scenario: Caméra tournée par le cap de la cible

- **WHEN** l'ancre d'une caméra déclarée hérite du cap de la racine, et que la cible est tournée d'un quart de tour
- **THEN** l'image montre la même face de la cible

#### Scenario: Texture d'alpha partiel sur un matériau opaque

- **WHEN** le sol a un matériau opaque dont la texture a un alpha de 0,5, et un décalque transparent posé dessus
- **THEN** l'image a la couleur du sol et du décalque, et un alpha de 1 partout

#### Scenario: Rôle absent

- **WHEN** `targets` nomme un rôle que la lecture ne lie pas
- **THEN** l'effet ne démarre pas et l'erreur nomme la capture et le rôle

#### Scenario: Soumission du jeu

- **WHEN** le jeu a soumis un maillage pendant sa mise à jour
- **THEN** ce maillage n'est pas dans l'image et reste dessiné dans la vue

### Requirement: Caméra de la vue et panneaux

Une capture dont `camera.type` vaut `view` SHALL être prise depuis l'œil et avec l'orientation de la vue active si elle montre le monde de l'effet, sinon de la première vue dessinée, dans un cadre de `width` × `height` mètres centré sur son ancre. Un `mesh` ancré à cette capture SHALL être posé dans ce cadre, figé dans le monde à l'instant de la dernière prise. Sans la clé, la caméra MUST être la caméra déclarée.

Source : ADR-0568 ; `CasaEngine/Framework/Rendering/Captures/SceneCaptureCamera.cs`

#### Scenario: Relais exact

- **WHEN** un effet montre l'image d'une entité sans ombre ni lueur, contenue dans le cadre, sur deux panneaux immobiles qui couvrent le cadre, et que l'entité est cachée au même pas
- **THEN** la vue ne change pas, au filtrage près, en perspective comme en orthographique, avec ou sans déformation de profondeur

#### Scenario: Panneaux qui glissent

- **WHEN** les pistes `position` écartent les deux panneaux pendant une demi-seconde
- **THEN** chacun glisse dans le plan du cadre et garde l'image prise, même si l'entité ou la caméra bouge

#### Scenario: Deux vues

- **WHEN** deux vues montrent le monde et que la seconde est active
- **THEN** l'image est prise par la caméra de la seconde, et les panneaux sont au même endroit du monde dans les deux

#### Scenario: Horloge interpolée

- **WHEN** l'effet démarre sur une horloge interpolée pendant un mouvement de caméra
- **THEN** l'image est prise au rendu où les panneaux paraissent, avec la caméra de ce rendu

#### Scenario: Ancre derrière la caméra

- **WHEN** le centre du cadre est derrière l'œil
- **THEN** aucune image n'est prise, les panneaux ne sont pas dessinés et un seul avertissement est écrit

#### Scenario: Secousse de caméra

- **WHEN** l'image est prise pendant une secousse qui déplace l'image dessinée de la vue
- **THEN** les panneaux couvrent l'entité telle que cette image la montre

#### Scenario: Vue ralentie

- **WHEN** la vue source n'est pas redessinée à ce rendu
- **THEN** l'image attend le prochain rendu de cette vue, dont la cadence ne change pas

### Requirement: Fond transparent

Une capture avec `transparent: true` SHALL avoir une couverture de 1 là où une surface opaque est visible, de 0 là où aucune entité n'est vue, et la part du fond cachée là où un mélange est visible. Cette couverture MUST ne pas dépendre de l'alpha écrit par les shaders. Sans la clé, l'image MUST rester celle d'une capture opaque.

Source : ADR-0568 ; `CasaEngine/Framework/Rendering/Captures/SceneCapturePass.cs`

#### Scenario: Matériau opaque à texture d'alpha partiel

- **WHEN** l'entité a un matériau opaque dont la texture a un alpha de 0,5
- **THEN** sa couverture est de 1 et sa couleur est celle du même matériau avec un alpha de 1

#### Scenario: Partie transparente

- **WHEN** une partie de l'entité est mélangée à 50 % sur le vide
- **THEN** sa couverture est de 0,5, et le panneau posé sur un décor donne la couleur de l'entité dessinée sur ce décor

#### Scenario: Bords

- **WHEN** une entité claire est montrée sur un décor clair, par un panneau réduit de moitié
- **THEN** aucun pixel du bord n'est plus sombre que le plus sombre des deux

#### Scenario: Lueur hors de la silhouette

- **WHEN** l'entité a une partie additive hors de sa silhouette, et que l'image et la vue sont en lumière linéaire
- **THEN** le panneau ajoute la même lumière au décor

### Requirement: Maillage qui montre une image

Un élément `mesh` avec `texture_capture` SHALL montrer l'image nommée à la place de la texture de son modèle, pendant toute sa vie. Il MUST être dessiné dès sa première image quand la source est `entities`. Un nom inconnu MUST être une erreur de validation avec son chemin.

Source : ADR-0568 ; `CasaEngine/Framework/Rendering/Models/StaticModelEffectDraw.cs`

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

Un `mesh` avec `surface: opaque` SHALL lire et écrire la profondeur dans la file opaque, rejeter les pixels d'alpha inférieur à 0,5 et suivre la déformation de profondeur de la vue comme le décor. `blend`, les pistes `blend` et `opacity`, `render_layer: background`, et une image prise par la caméra de la vue ou à fond transparent, MUST y être refusés. Sans la clé, l'image MUST rester identique au bit près.

Source : ADR-0568 ; `CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs`

#### Scenario: Flamme au-dessus du sol

- **WHEN** une particule est au-dessus d'un sol opaque dont le centre est plus proche de la caméra qu'elle
- **THEN** la particule reste visible

#### Scenario: Vue à profondeur déformée

- **WHEN** la vue applique une déformation de profondeur et un brouillard
- **THEN** le maillage opaque reste à la place du sol qu'il remplace, avec le même brouillard, et sa profondeur est la même dans la passe de profondeur et dans la passe de couleur

#### Scenario: Relais avec un élément additif

- **WHEN** un maillage opaque à `morph` finit au pas où un élément additif reprend le même clip au même instant du clip, à 15 pas et 60 images par seconde
- **THEN** chaque image affichée montre un seul des deux, et la forme continue sans saut

#### Scenario: Bosse devant un creux

- **WHEN** une partie du maillage en cache une autre
- **THEN** seule la partie la plus proche est visible, quel que soit l'ordre des triangles

### Requirement: Image mise à jour

Une capture `entities` avec `update: every_frame` SHALL être redessinée avant les vues à chaque rendu qui dessine son monde, de `start_seconds` à la fin du dernier élément qui la montre, dans une seule cible. Avec `once`, ou sans la clé, l'image MUST rester celle de la première prise. `update` MUST être refusé avec la source `view`, et `camera.anchor.follow` avec `once`.

Source : ADR-0568 ; `CasaEngine/Framework/Rendering/Captures/SceneCaptureService.cs`

#### Scenario: Groupe en mouvement sur une surface animée

- **WHEN** un `mesh` à `morph` montre l'image mise à jour d'un groupe dont les membres s'animent
- **THEN** à chaque image affichée, la surface porte la pose de ses membres à cet instant

#### Scenario: Dernier maillage fini

- **WHEN** le dernier élément qui cite l'image est fini, et que l'effet continue
- **THEN** l'image n'est plus redessinée

#### Scenario: Aucune vue

- **WHEN** aucune vue du monde n'est redessinée à un rendu
- **THEN** l'image n'est pas redessinée à ce rendu

#### Scenario: Centre hors de la vue, puis revenu

- **WHEN** le cadre d'une image de la caméra de la vue passe derrière l'œil, puis revient
- **THEN** ses maillages ne sont pas dessinés entre-temps, reparaissent ensuite, et un seul avertissement est écrit

### Requirement: Groupe d'entités

Une capture `entities` SHALL désigner ses entités par `targets` ou par `group`, le nom d'un groupe de rendu, et par une seule de ces clés. Les membres SHALL être lus à chaque prise, avec la règle d'appartenance du groupe. Un groupe sans membre MUST donner le fond seul et un avertissement par lecture.

Source : ADR-0568 ; ADR-0436 ; `CasaEngine/Framework/Scene/RenderGroups/RenderGroupSystem.cs`

#### Scenario: Taille variable

- **WHEN** le même effet est joué avec un groupe de deux membres, puis de trois
- **THEN** chaque image montre tous les membres, sans changer l'effet

#### Scenario: Groupe caché au même pas

- **WHEN** la cutscene cache le groupe avec `SetVisible` au pas où elle joue l'effet, à 15 pas et 60 images par seconde
- **THEN** l'image montre les membres, et chaque image affichée montre les membres ou la surface, jamais les deux ni aucun

#### Scenario: Enfant d'un autre groupe

- **WHEN** un membre a une entité enfant dont le marqueur nomme un autre groupe
- **THEN** l'image montre le membre sans cet enfant

### Requirement: Demande par une cutscene

`PlayEffect` SHALL suffire pour qu'une cutscene demande une image et la montre. À la fin ou à l'arrêt de la lecture, la cible MUST retourner à la réserve sans code de jeu.

Source : ADR-0568 ; ADR-0351

#### Scenario: Cutscene arrêtée avant la fin

- **WHEN** la cutscene est arrêtée pendant qu'un maillage montre une image mise à jour
- **THEN** l'image n'est plus redessinée et sa cible retourne à la réserve

### Requirement: Temps, durée de vie et coût

L'image SHALL être prise à `start_seconds`, sur le temps du monde ou l'horloge avancée par le jeu, et gardée pendant une pause. Sa cible MUST retourner à la réserve après le dernier dessin de l'effet, puis être libérée si elle reste inutilisée. Une image dessinée après la prise MUST n'allouer aucune mémoire de plus qu'une image sans capture.

Source : ADR-0568 ; ADR-0378 ; `CasaEngine/Framework/Rendering/RenderTargetPool.cs`

#### Scenario: Fin interpolée

- **WHEN** l'effet finit sur une horloge dessinée avec interpolation
- **THEN** la cible n'est rendue qu'après le dernier pas dessiné

#### Scenario: Monde détruit

- **WHEN** le monde est vidé pendant qu'un effet montre une image mise à jour
- **THEN** la cible retourne à la réserve et rien n'est redessiné

#### Scenario: Image vue de loin

- **WHEN** un maillage montre une image à une taille plus petite que la sienne, avec un filtre linéaire
- **THEN** chaque pixel de la vue montre la moyenne des pixels de l'image, aussi après une mise à jour

#### Scenario: Cent lectures

- **WHEN** l'effet est joué puis arrêté cent fois
- **THEN** le nombre de cibles de la réserve ne croît pas après la première lecture

#### Scenario: Cible inutilisée

- **WHEN** plus aucune capture n'utilise une taille pendant plus de quatre rendus
- **THEN** sa cible libre est libérée

#### Scenario: Contenu perdu

- **WHEN** le périphérique perd le contenu de l'image, puis le perd de nouveau
- **THEN** l'image est reprise la première fois, n'est plus montrée la seconde, et un seul avertissement est écrit

#### Scenario: Prise en échec

- **WHEN** le dessin d'une entité désignée lève une exception pendant la prise
- **THEN** une seule erreur nomme l'image, le maillage n'est pas dessiné, et les autres images et toutes les vues le sont

### Requirement: Format et édition des captures

Un `.vfx` qui utilise `captures`, `texture_capture` ou `surface` SHALL prendre la version 14, ou la 15 avec un `beam` ou `random_seed` ; plus tôt, ces clés SHALL être refusées avec leur chemin. Un fichier qui ne les utilise pas MUST garder ses octets. L'éditeur SHALL ajouter, régler, renommer, supprimer, annuler, enregistrer et montrer une capture.

Source : ADR-0568 ; `VisualEffectAssetJsonSerializer.cs` ; `VisualEffectAssetJsonWriter.cs`

#### Scenario: Capture et faisceau

- **WHEN** un effet qui a une capture et un `beam` est écrit, relu, puis écrit de nouveau
- **THEN** les deux textes sont les mêmes, en version 15

#### Scenario: Renommage

- **WHEN** l'utilisateur renomme une capture citée par deux éléments, puis annule
- **THEN** les deux éléments suivent le nouveau nom, puis retrouvent l'ancien en une seule annulation
