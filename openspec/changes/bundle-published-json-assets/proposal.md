# Proposal

## Why

L'[audit des assets](../../../docs/audits/assets-and-packaging-audit.md) propose trois grandes étapes : fichiers convertis (6), chargement en arrière-plan (8), archive (9). Une mesure sur des mondes réels montre qu'**aucune n'est urgente**. Ce changement garde la partie la plus utile de la 6 et de la 9, pour un petit coût : réunir les petits fichiers JSON d'un jeu publié dans un seul fichier.

## Mesure du 2027-01-01

Programme jetable, hors du dépôt. Moteur en Release du 2026-12-31, fichiers déjà dans le cache de Windows, tests d'autres lots en cours : les temps peuvent être trop hauts. Assets suivis par identifiant depuis chaque monde, lus par leur vrai chargeur. Non comptés : sons, scripts, physique, entrée des entités dans le monde, assets cherchés par nom.

| Lire les assets d'un monde | Médiane | Pire cas |
|---|---|---|
| RPGDemo, 2 mondes | 26 ms | 26 ms |
| SkinnedAnimationSample, 2 mondes | 43 ms | 43 ms |
| Projet A, 30 puis 40 mondes sur 483, trois passages | 60 à 67 ms | 271 à 619 ms selon le passage |

Dans le Projet A, les animations 2D prennent 39 à 45 % du temps, les PNG 26 à 38 %, les tile maps 7 à 8 %.

| Les mêmes JSON du Projet A, 306 par monde, deux passages | Médiane |
|---|---|
| Fichiers séparés | 23 et 38 ms |
| **Un seul fichier, même JSON sans espaces, même lecteur** | **13 et 20 ms** |
| Ouvrir les fichiers, sans les lire | 5 et 6 ms |

Les 6 732 fichiers essayés passent de 54 à 29 Mo.

## Ce que cela dit des trois étapes

| Étape | Vaut-elle la peine aujourd'hui ? |
|---|---|
| 6. Tout convertir en binaire | **Non.** Le JSON réuni gagne déjà près de la moitié, sans second lecteur à tenir d'accord. |
| 8. Chargement en arrière-plan | **Non.** Lire un monde prend en général 4 images à 60 par seconde, cachées par un fondu. Il faudrait séparer lecture et carte graphique dans chaque chargeur. À revoir si un jeu montre une attente de plus d'une demi-seconde : mesurer d'abord ce changement complet, scripts compris. |
| 9. Archive avec priorités | **Non.** Elle sert aux mods et aux correctifs, écartés pour l'instant, et demande une couche d'accès pour les vidéos, sons, effets et écrans. Son autre gain, moins de fichiers, est obtenu ici. |

## What Changes

- La publication réunit les `.sprite`, `.anim2d`, `.tileMap` et `.tileset` du catalogue dans un seul fichier, `assets.bundle`.
- Le jeu y lit un asset par son identifiant. Un fichier séparé présent à sa place normale passe avant : remplacer un fichier reste possible.
- Le projet, l'éditeur et le jeu lancé depuis l'éditeur ne changent pas.

Gain attendu pour le Projet A : environ 17 800 fichiers de moins à copier, et 10 à 17 ms par monde. Pour un petit jeu : presque rien.

## Hors périmètre

- Format binaire par type, compression du fichier, images, sons, modèles, mondes, entités ; correctifs, mods et chiffrement.

## Capabilities

### New Capabilities

- `published-asset-bundle` : réunir les petits assets d'un jeu publié.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `AssetContentManager.cs`, `AssetLoader.cs`, un lecteur de fichier réuni.
- **Outils** : `CasaEngine.EditorServices/Publishing/`.
- **Éditeur, formats d'édition, convertisseurs des jeux** : aucun changement.
- **Lié à** `add-asset-dependency-report`, qui modifie aussi la publication : à faire après lui.

## Documentation Impact

- **Engine** : `publishing-a-game.md`.
- **Editor** : aucun.
- **Architecture** : `game-publishing.md`, `assets.md`.
- **Tutorials** : aucun.
- **ADR** : un, numéro à attribuer (fichier réuni, format et priorité du fichier séparé).
- **Screenshots** : aucune.
- **Examples** : aucun.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, ligne S09 de `docs/documentation-coverage.md`.
