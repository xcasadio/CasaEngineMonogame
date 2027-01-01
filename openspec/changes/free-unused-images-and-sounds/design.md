# Design

## D1. Image en double

Si l'image n'est pas déjà dans le cache (`IsCached<Texture2D>`), la lire par `LoadCopy`, en faire la copie avec mipmaps, puis la détruire. Si elle y est, la prendre et la rendre comme aujourd'hui : un sprite peut s'en servir.

- Prix : deux `.texture` avec mipmaps sur la même image la lisent deux fois. Cas rare, environ 27 ms pour 1024 × 1024.
- La perte de la carte graphique suit la même règle (`OnDeviceReset`).
- Aucune décision à prendre : ADR-0124 dit déjà que l'image est rendue après la copie.

## D2. Sons

Règle : au début d'un changement de monde, juste avant `CollectUnreferenced`, le fournisseur rend les sons qui n'ont pas été demandés depuis le changement précédent et qu'aucune voix ne joue.

Exemple : un son du monde A est gardé pendant A puis B. S'il n'a pas servi dans B, il est libéré en allant vers C. C'est déjà le rythme des images (ADR-0036), et un son commun à deux mondes n'est jamais relu.

- **Une voix en cours protège son son.** Certains sons survivent au changement de monde (ADR-0161). `VoiceEntry` ne retient pas le son aujourd'hui : lui ajouter cette référence, effacée à la fin de la voix.
- **Monde endormi puis repris** : ses sons préparés (ADR-0444) ont pu être libérés entre-temps. Ils sont relus au premier usage. C'est correct, avec un petit retard possible.
- **Entre deux changements** : aucun travail ni allocation de plus, sauf noter la dernière demande.
- Rejeté : tout rendre à chaque changement. Les sons communs seraient relus à chaque fois.

## D3. Entités (facultatif)

`AssetContentManager` garde, par entité, le JSON analysé avec la date et la taille du fichier. Chaque apparition compare date et taille, puis appelle `Load` sur un objet neuf.

- La comparaison rend la règle vraie partout : jeu, Play dans l'éditeur, fichier modifié pendant la partie. Aucun réglage.
- Le JSON gardé ne doit jamais changer. Vu dans le code : `Entity` garde le nœud `script` mais le copie avant usage, `UnresolvedComponent` copie le sien. Un test compare le JSON avant et après l'apparition, pour tous les composants du moteur. Un composant de jeu qui modifierait son nœud pendant `Load` est un risque, à écrire dans le guide.
- Vidé à chaque `CollectUnreferenced`.

## Risks

- **Un son coupé en plein jeu** → D2 protège les voix ; tests avec les deux backends.
- **Un saut au premier usage d'un son libéré** → il n'a pas servi pendant un monde entier ; `PreloadSound` reste disponible.

## Open Questions

- Aucune. Q1 (faire la tâche 1.3 malgré son petit gain) : **non**, réponse de l'auteur du 2027-01-01. À revoir si un jeu fait apparaître des dizaines d'entités à la fois.
