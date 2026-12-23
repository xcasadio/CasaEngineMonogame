# Design

## Context

Le mixeur tourne sur le thread audio. Le jeu lui parle par une file de commandes sans verrou. Le rendu ne fait aucune allocation.

## Goals / Non-Goals

**Goals:** deux canaux identiques en mono ; aucun clic au changement ; aucun coût notable en stéréo.

**Non-Goals:** enregistrer le choix ; traiter chaque bus à part.

## Decisions

1. **Un mode sur `AudioService`.** Noms proposés : `AudioOutputMode { Stereo, Mono }` et `AudioService.OutputMode`. Une énumération se lit mieux dans un fichier de réglages qu'un booléen, et peut grandir. Autre choix : un effet posé sur le bus Master ; refusé, car il se mélangerait aux effets que le projet déclare dans son `.audioMixer`.

2. **La moyenne : `(gauche + droite) / 2`.** Un son présent à l'identique des deux côtés garde son niveau. Le résultat ne dépasse jamais le plus fort des deux canaux, donc le repli n'ajoute pas d'écrêtage. Un son d'un seul côté sort des deux côtés à la moitié de son amplitude. Autre choix : diviser par √2 ; refusé, car un son centré monterait de 3 dB et pourrait saturer.

3. **Le repli se fait après le gain du Master et avant le limiteur.** Le limiteur et la mesure de niveau de sortie voient alors ce que le joueur entend. Les bus gardent leur mesure stéréo.

4. **Un fondu de 10 ms, compté en échantillons depuis le débit de sortie.** Il ne dépend pas de la taille du bloc de rendu. *Règle : tout en temps.*

5. **Une interface de capacité à part.** Nom proposé : `IAudioOutputModeBackend`. Ajouter un membre à `IAudioBusBackend` casserait ses implémentations. Sans la capacité, `AudioService` garde la valeur demandée et écrit une ligne de journal limitée, comme `MasterLimiter` (Q1).

6. **Ouvrir un projet ou arrêter le Play dans l'éditeur remet la sortie en stéréo.** `ProjectAudioSettings.Apply` le fait déjà pour le limiteur ; l'arrêt du Play, oublié par le plan et ajouté après la relecture du 2026-12-23, est dans `EditorPlaySessionController.StopSession` : le choix d'un jeu ne reste pas sur l'éditeur.

7. **ADR** : un seul, pour les décisions 1 à 3 et 5. Prendre le premier numéro libre au moment d'écrire : d'autres branches en réservent.

## Risks / Trade-offs

- **Sons en opposition de phase** : ils s'annulent en mono. C'est vrai de tout repli ; à noter dans la documentation.
- **Sons très à gauche ou à droite** : ils perdent 3 dB de puissance totale. Accepté par la décision 2.
- **Commande refusée quand la file est pleine** : même attente bornée que `TrySetMasterLimiter`.

## Migration Plan

Rien à migrer.

## Open Questions

Aucune. **Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A).
