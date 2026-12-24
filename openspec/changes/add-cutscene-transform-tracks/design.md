# Design

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

## Context

Voir proposal.md pour les faits. Dans une mise à jour, le monde exécute les coroutines des cinématiques, avance leur horloge, puis met à jour les entités. Les caméras d'une cinématique sont déjà posées à part par le directeur.

## Goals / Non-Goals

**Goals:** suivre des milliers de clés sans allocation ; pose exacte à tout instant ; référence mobile ; mêmes règles sur les deux horloges.

**Non-Goals:** éditeur de clés, tangentes, boucle, mélange de pistes.

## Decisions

### 1. Un asset à part, en lignes compactes

```json
{
  "version": 1,
  "position": { "keys": [[0, 0, 0, 0], [0.5, 2, 0, 0, "step"], [1.25, 2, 3, 0]] },
  "rotation": { "keys": [[0, 0, 0, 0, 1]] },
  "scale": { "keys": [[0, 1, 1, 1]] }
}
```

Une ligne par clé garde un fichier court et des différences lisibles. Les canaux sont séparés, car leurs clés tombent rarement aux mêmes instants. Alternatives écartées : un objet par clé, plus long à écrire et à lire ; un format binaire, sans besoin mesuré ; étendre `.cameratrack`, dont les temps sont en images. → ADR-0478.

### 2. Mémoire et recherche

Chaque canal est un tableau de structures, immuable après le chargement. Les temps sont des `double`. La lecture garde le rang de la dernière clé et avance depuis lui ; après un saut, une recherche dichotomique le retrouve. Les rotations successives sont mises du même côté au chargement, pour prendre l'arc le plus court sans test à chaque image.

### 3. Le directeur pose les pistes, juste après l'avance de son horloge

Le directeur garde la liste de ses pistes en cours, réutilisée d'une lecture à l'autre. Il les pose après avoir avancé son horloge, à l'instant `horloge − départ` : à la fin de la mise à jour, l'entité est à la pose de cet instant, sans le retard d'une mise à jour qu'ont les gestes `MoveBy` et `FaceEntity`. L'action, elle, ne fait qu'attendre. Sur l'horloge avancée par le jeu, la pose est écrite juste avant que l'horloge compte le pas, avant les pistes de caméra : le pas k montre la pose du pas k, comme les clips et les caméras que cette horloge avance (écart relevé à l'implémentation).

Les pistes sont posées dans leur ordre de départ : une piste relative à une entité elle-même animée par une piste plus ancienne lit donc sa pose du moment.

### 4. Interpolation du rendu

L'entité est rattachée à l'interpolation du rendu comme pour les gestes. Un saut (`step`) est une coupe : l'interpolation est remise à zéro, pour ne pas montrer de pose intermédiaire. La première pose en est une aussi, seulement si elle déplace l'entité.

### 5. Référence

La pose de la référence est lue sans son échelle. Aucune conversion vers le repère d'un parent n'est nécessaire : une cinématique ne vise que les entités de la liste du monde, qui n'ont pas de parent (constaté dans `Entity` et `World` à l'implémentation). Sans `relative_to`, la piste écrit la pose locale.

Si le monde est recentré pendant une piste sans référence, le décalage s'ajoute aux positions de la piste.

### 6. Prise et rendu de l'asset

La piste est chargée par le cache d'assets et tenue par un compteur, rendue à la fin, à l'arrêt ou à l'échec, comme une piste de caméra. Tout est vérifié avant le premier changement.

### 7. Éditeur

Catalogue, champs (choix de l'asset, entité et référence avec rôles), résumé, contrôle des pertes et barre de timeline à la durée de la piste. L'aperçu rejoue depuis le début et passe par le directeur.

### 8. Mesures

Un test relève le temps de chargement et le coût par mise à jour pour 5 000 clés par canal, et vérifie l'absence d'allocation. Les temps sont notés, sans seuil dans le test : la machine est partagée.

## Risks / Trade-offs

- [Le premier chargement d'une longue piste se fait pendant la lecture] → mesuré (décision 8). S'il dépasse une image à 60 images par seconde, l'écart est signalé au coordinateur avant toute réponse technique.
- [Une référence déplacée par sa propre mise à jour, après le directeur, est lue avec une mise à jour de retard] → documenté ; une référence fixe ou animée par une piste n'est pas touchée.
- [Une piste et un geste visent la même entité] → la piste écrit en dernier ; documenté.
- [Une attente finit au plus une mise à jour après la piste] → comme les autres attentes ; `At` dans un `Parallel` cale les instants.
