# Design

## Context

Une séquence doit pouvoir tenir un effet sonore : une attaque, une boucle, un arrêt à l'instant voulu. Les faits lus sont dans `proposal.md`.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Goals / Non-Goals

**Goals :** une boucle précise à l'échantillon ; un arrêt par nom, avec fondu ; aucun son tenu orphelin ; aucun octet changé dans les fichiers existants ; aucune allocation par mise à jour.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. La région de boucle d'un effet sonore (ADR-0419 D1)

`AudioService` pose la région quand il lance un `SoundAsset`, une fois le fichier choisi et les réglages d'appel appliqués : si la voix boucle et si `LoopStartSample` est non nul, la région est `[LoopStartSample, nombre d'images du fichier[`. Tous les lanceurs en profitent : cutscene, `SoundEmitterComponent`, écran, code du jeu et écoute de l'éditeur.

- Le début compte des images du fichier décodé, à sa propre cadence. La hauteur et la vitesse de lecture ne le changent pas.
- Un début au-delà des données donne un avertissement qui nomme le son, et la boucle porte sur tout le fichier, comme pour une musique.
- Les fichiers de variation partagent le début de boucle, contrôlé contre le fichier tiré.
- Le backend de repli ignore la région. La limite existe déjà, elle est documentée.

*Rejeté :* une clé de fin de boucle. Le lecteur de musique n'en a pas, et couper le fichier à la fin de la boucle donne le même son.

### 2. Désigner la voix : le nom d'un son tenu (ADR-0419 D2)

Ce qui existe ne suffit pas :

| Candidat | Pourquoi non |
|---|---|
| Identifiant de voix (`AudioVoiceHandle`) | Il n'existe qu'à l'exécution, un fichier ne peut pas le citer. Il sert dessous. |
| Rôle (`$role`) | Il nomme une entité. Une entité peut tenir deux sons, et un son peut n'avoir aucune entité. |
| Groupe d'exclusion | Il vaut pour tout le service : l'arrêt couperait les sons du jeu et ceux d'une autre lecture en cours. |
| Identifiant de l'asset | Deux sons du même asset, sur deux entités, ne se distinguent pas. |

`PlaySound` reçoit donc `name`, la clé que portent déjà `Event` et `WaitSignal`. C'est l'équivalent de la référence gardée sur un `AudioComponent` d'Unreal, face au son lancé et oublié.

```json
{ "type": "PlaySound", "sound_asset_id": "…", "volume": 1.0, "bus_name": "", "entity": "$caster", "name": "charge" }
{ "type": "StopSound", "name": "charge", "fade_out_seconds": 0.3 }
```

- Le nom vaut dans la lecture en cours seulement, comparé à la casse près, comme un signal. Deux directeurs qui jouent le même fichier ne se touchent pas.
- Plusieurs voix peuvent porter le même nom, par exemple dans un `Repeat` : `StopSound` les arrête toutes.
- `name` avec `"lifetime": "Game"` est refusé par le validateur : un son tenu ne survit pas à sa lecture.
- Sans `name`, `PlaySound` se comporte et s'écrit comme avant.

*Rejeté :* une durée sur `PlaySound`. L'arrêt peut dépendre d'un `WaitSignal`, dont l'instant n'est pas connu.

### 3. L'action `StopSound` (ADR-0419 D3)

Elle ne bloque pas, comme `StopMusic`. `fade_out_seconds` vaut 0 par défaut, l'arrêt est alors immédiat.

- Sans voix vivante de ce nom, elle ne fait rien : le son a pu finir, ou avoir été refusé faute de voix.
- Un nom qu'aucun `PlaySound` du fichier ne porte est une erreur du validateur : une faute de frappe laisserait le son tourner.
- Le fondu suit le temps réel du service audio, comme celui de `StopMusic`, sur les deux horloges. Il peut donc finir pendant une pause.
- Un second `StopSound` remplace le fondu en cours, à partir du volume atteint.
- Elle est permise sur une horloge pilotée par le jeu.

### 4. La vie d'un son tenu (ADR-0419 D4)

Le directeur garde, pour chaque son tenu, la voix, le service audio qui l'a lancée, l'entité et le nom, dans une liste réutilisée. Le propriétaire de la voix reste le monde.

| Cause | Effet |
|---|---|
| `StopSound` | fondu demandé, ou arrêt immédiat |
| Fin normale de la lecture | arrêt immédiat ; un fondu de `StopSound` déjà lancé va à son terme |
| Arrêt, échec ou remplacement de la lecture | arrêt immédiat, fondu en cours compris |
| Entité du son sortie du monde | arrêt immédiat, à la mise à jour ou au pas suivant du directeur |
| `World.Clear` | arrêt immédiat, par la voie qui existe |

- Un son non bouclé peut aussi être nommé ; il est alors coupé à la fin de la lecture. Un son bref qui doit finir seul ne se nomme pas.
- Un son sans `entity` n'est lié à aucune entité. Une entité désactivée reste dans le monde : son son continue.
- Le service est gardé avec la voix, car l'aperçu de l'éditeur change de service entre deux pas.

### 5. La pause (ADR-0419 D5)

- **Lecture sur l'horloge du monde** : ses sons tenus se mettent en pause quand l'échelle de temps vaut 0, et reprennent où ils étaient ensuite. Le directeur lit l'échelle dans la phase de fin de mise à jour du monde, où il avance déjà ses plans et ses effets.
- **Lecture sur l'horloge du jeu** : le moteur ne distingue pas une horloge tenue d'une horloge lente, et une telle lecture ignore l'échelle de temps. Le jeu qui se met en pause appelle `AudioService.PauseAllExceptBus`, puis `ResumeAllExceptBus`, qui existent et prennent aussi les sons tenus.
- **Monde endormi** : `World.Sleep` met en pause les sons tenus de tous ses directeurs, `World.Wake` les reprend. Les autres voix gardent la règle de l'ADR-0293.

Les deux raisons de pause, celle du directeur et celle du service, se cumulent : une voix ne reprend que quand aucune ne la retient, quel que soit l'ordre.

*Rejeté :* mettre en pause tout l'audio à l'échelle 0. Un jeu qui joue une musique dans son menu de pause changerait de comportement.

### 6. Les sons en flux (ADR-0419 D6)

Rien ne change : `PlaySound` refuse un asset en flux, `PlayMusic` le joue et applique son début de boucle, `StopMusic` l'arrête. Un effet tenu est court et se garde en mémoire : la boucle évite justement un long fichier. La documentation le dit.

*Rejeté :* faire passer `PlaySound` par le lecteur de musique. `StopMusic` et le fondu enchaîné de `PlayMusic` arrêtent toutes les pistes, donc aussi l'effet.

### 7. L'éditeur

- **Son** : une ligne « Loop start », en échantillons, sous « Looped », active seulement si le son boucle. Une aide donne l'instant en secondes quand la cadence du fichier est connue, et signale un début au-delà des données. L'éditeur de nombres entiers longs existe déjà. Annulation et enregistrement passent par l'historique du document.
- **Écoute** : le bouton Play lance l'asset par `AudioService.PlaySound`, donc avec sa région. Le chemin en flux copie déjà le début de boucle.
- **Commandes distantes** : `sound.get` rend `loop_start_sample`, `sound.set_property` l'accepte, entier et positif ou nul.
- **Cutscene** : `name` et `StopSound` rejoignent le catalogue, les propriétés, le résumé et le document. Sur la timeline, `StopSound` est une barre de la ligne audio dont la longueur est son fondu, comme `StopMusic`.
- **Aperçu** : une pause, un arrêt ou un déplacement coupe les sons, comme aujourd'hui (ADR-0142) ; un son tenu commencé avant la reprise n'est pas relancé.

### 8. La compatibilité

`name` n'est écrit que s'il est donné ; `loop_start_sample` ne l'est que s'il est non nul, comme aujourd'hui. Un `.sound` ou un `.cutscene` existant se réenregistre à l'octet. Le format `.cutscene` reste en version 2 : un ajout d'action ne le change pas.

## Risks / Trade-offs

- **Un `.sound` d'un projet** qui portait la clé sans effet change de son. C'est l'effet que la clé annonce ; la documentation le signale.
- **Un arrêt immédiat peut claquer**, comme pour un groupe d'exclusion (ADR-0083). `StopSound` a un fondu pour l'éviter ; une interruption coupe net.
- **Un raccord de boucle** n'est propre que si le fichier l'est : le moteur ne fait pas de fondu au raccord.
- **Une entité retirée pendant que le jeu ne fait plus de pas** : son son s'arrête au pas suivant, ou avec le monde.
- **Le nombre d'actions reconnues** dépend de l'ordre des fusions. La spec compte 39 types, après les trois de `chantier/scene-tint-and-cutscene-tracks`. Le changement ouvert `add-sprite-scale-rotation-tween` en ajoute deux, qui ne sont pas comptés ici.

## Migration Plan

Additif. Un lecteur plus ancien voit `StopSound` comme une action inconnue, donc un fichier invalide, et ignore `name`.

## Open Questions

Quatre choix sont soumis à l'auteur avant tout code ; le plan est écrit avec la recommandation.

- **Q1.** Un son nommé appartient à sa lecture (décisions 2 et 4). Recommandé : oui, sans autre clé.
- **Q2.** La boucle finit avec les données, sans clé de fin (décision 1). Recommandé : oui.
- **Q3.** Pause automatique pour l'horloge du monde et le monde endormi, appel existant pour l'horloge du jeu (décision 5). Recommandé : oui.
- **Q4.** Un son en flux reste refusé par `PlaySound` (décision 6). Recommandé : oui.
