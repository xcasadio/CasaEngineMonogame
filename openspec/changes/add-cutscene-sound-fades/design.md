# Design

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Context

Voir proposal.md pour les faits. Le service audio fait déjà tout le travail sur la voix ; il manque le lien entre une action et la voix qu'une autre a lancée.

## Goals / Non-Goals

**Goals:** nommer, faire varier et arrêter un son d'une cinématique ; aucun son orphelin quand la scène est passée.

**Non-Goals:** autres paramètres de voix, courbes, sons d'autres lectures.

## Decisions

### 1. Le nom vit dans la lecture

Le directeur garde, par lecture, la liste des sons nommés : le nom, la voix, le service audio qui l'a lancée et l'échelle de volume. La liste est vidée à la fin de la lecture. Le service est mémorisé, car l'aperçu de l'éditeur passe d'un service audible à un service muet. Alternative écartée : désigner le son par son asset, ce qui est ambigu quand il est lancé deux fois. → ADR-0425.

### 2. Échelle du volume

`PlaySound` joue au volume de l'asset multiplié par `volume`, puis par la variation tirée au sort. `FadeSound` garde la même échelle. Le facteur est lu au départ de la voix (volume réel divisé par `volume`) ; si `volume` vaut 0, le tirage n'est pas lisible et le volume de l'asset sert de facteur.

### 3. Attente

`FadeSound` attend sa durée sur l'horloge de lecture, comme `FadeMusic`. Le fondu, lui, avance avec le service audio. L'arrêt de la cinématique laisse un fondu en cours se terminer pour un son `World` ou `Game`.

### 4. `lifetime: Cutscene`

La voix garde le monde comme propriétaire, donc un changement de monde l'arrête toujours. Le directeur l'arrête en plus à la fin de la lecture, avec ou sans nom. C'est une valeur ajoutée à l'énumération : les fichiers existants ne changent pas.

### 5. Horloge avancée par le jeu

Les deux actions sont acceptées, comme `PlaySound` et `FadeMusic`. L'attente suit les pas du jeu ; le volume suit le temps du service audio. L'écart possible est documenté.

### 6. Éditeur

Catalogue (catégorie Audio), champs, résumé, contrôle des pertes et barre de timeline à la durée du fondu.

## Risks / Trade-offs

- [Le temps du service audio ne suit pas l'échelle de temps du monde] → un ralenti allonge l'attente, pas le fondu ; vérifié par un test et documenté.
- [Un son relancé sous le même nom rend le premier inaccessible] → documenté ; donner deux noms.
