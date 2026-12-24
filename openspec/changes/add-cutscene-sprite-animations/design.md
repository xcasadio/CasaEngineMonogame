# Design

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Context

Voir proposal.md pour les faits. `AnimatedSpriteComponent` avance dans la mise à jour des entités, après les coroutines des cinématiques : une animation lancée à l'instant T a donc avancé du temps de la mise à jour à la fin de celle-ci, comme `MoveSprite` et les caméras.

## Goals / Non-Goals

**Goals:** jouer et teinter un sprite animé depuis les données ; même résultat à toute cadence ; aucune allocation par mise à jour.

**Non-Goals:** fondu entre animations, lecture à l'envers, horloge avancée par le jeu.

## Decisions

### 1. Une action séparée de PlayClip

`PlaySpriteAnimation` a ses propres champs. Alternative écartée : étendre `PlayClip`, dont trois champs n'ont pas de sens ici. → ADR-0477.

### 2. `loop` à trois états

Absent : réglage de l'asset. Présent : il l'emporte. C'est le modèle de Unity Timeline. Le chargeur garde l'absence, et l'écriture ne crée pas le champ.

### 3. Les options vivent dans le composant, pour une seule lecture

`AnimatedSpriteComponent` reçoit une méthode additive qui prend le nom et une structure d'options (boucle, vitesse, départ). Toute lecture suivante par `SetCurrentAnimation` remet les options à leurs valeurs par défaut : un réglage de cinématique ne fuit pas dans le jeu. Un appel non forcé sur l'animation en cours ne change rien, comme aujourd'hui.

La vitesse multiplie le temps donné à l'échantillonneur. L'horloge logique existante (`SetLogicalTickRate`) reste maîtresse de ses fins : une lecture avec options sur un composant qui l'utilise échoue avec un message, au lieu de donner deux temps différents.

### 4. Jouer une fois une boucle garde sa dernière image

Une clé posée à la durée d'une boucle ne se montre jamais. Une boucle jouée une fois s'arrête donc juste avant sa durée, règle déjà suivie par `ClampToLastImage` pour les directions.

### 5. Un compteur de lectures termine l'attente

Chaque départ augmente un compteur du composant. L'attente compare ce compteur : si une autre lecture a pris le composant, l'action se termine. C'est la règle de `PlayClip`.

### 6. Une seule teinte partagée

Le calcul de `StaticSpriteComponent` (durée, arrondi, cible exacte) passe dans une petite structure interne, utilisée par les deux composants. Le comportement du sprite fixe ne change pas. Sur le sprite animé, la teinte avance même si l'animation est en pause ou absente ; la condition de mise à jour du composant en tient compte.

### 7. Éditeur

Catalogue (catégorie Sprites), champs, résumé, rôles, contrôle des pertes à l'enregistrement et timeline. La barre a la durée réelle de l'animation, divisée par la vitesse, quand l'aperçu la connaît ; sinon la durée mesurée, comme `PlayClip`. L'aperçu rejoue depuis le début à pas fixes et n'a pas besoin de code propre à l'action.

## Risks / Trade-offs

- [Une attente finit au plus une mise à jour après l'animation, et une suite d'attentes cumule cet écart] → comportement actuel de toutes les attentes ; la documentation conseille `At` dans un `Parallel` pour caler des instants.
- [Le temps de l'échantillonneur est un `float` cumulé : exactement sur une clé, deux cadences peuvent montrer l'image voisine pendant une mise à jour] → les tests comparent des instants hors des clés et l'état final ; la limite est documentée.
- [`add-sprite-scale-rotation-tween` touche les mêmes exigences] → signalé dans la proposition.
