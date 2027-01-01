# Design

## D1. Format

Binaire, sur le modèle de `CollisionTriangleMeshFormat` : signature, version, ordre des octets fixé. Puis une table triée par identifiant (identifiant, position, taille), puis les JSON en UTF-8 sans espaces. Une version inconnue, une table invalide ou un fichier coupé arrêtent le jeu au démarrage avec le nom du fichier.

Les valeurs du JSON ne doivent pas changer. Le JSON est relu sans transformer les dates ni les nombres, comme le fait déjà la publication ; un test compare les deux documents.

## D2. Où lire

`AssetContentManager.LoadNew` connaît l'identifiant : c'est le seul point à changer. Ordre : fichier séparé s'il existe, sinon fichier réuni, sinon l'erreur d'aujourd'hui. `AssetLoader<T>` apprend à lire un texte donné ; les autres chargeurs ne changent pas.

Le test d'existence du fichier séparé coûte un accès disque par asset. La tâche 1.1 le mesure ; s'il mange le gain, la liste des fichiers séparés est faite une fois au démarrage.

Sans `assets.bundle`, rien ne change : c'est le cas de l'éditeur.

## D3. Quels types

Seulement ceux qui passent tous par `AssetLoader<T>` et un identifiant : sprites, animations 2D, tile maps, tile sets. La tâche 1.2 vérifie qu'aucun code du moteur ne lit un de ces fichiers par son chemin. Les mondes restent séparés, car `GameManager.IsDemoWorldFile` ouvre leur fichier. Un script de jeu qui ouvre lui-même un de ces fichiers ne le trouverait plus : le guide le dit, et `Include` de `publish.json` garde alors le fichier séparé.

## D4. Arrêt possible

La tâche 1.1 mesure sur un jeu publié, machine calme, avec une première lecture après redémarrage si l'auteur peut la faire. Si le gain par monde est sous 10 ms et que le nombre de fichiers ne gêne pas l'auteur, s'arrêter là.

## Risks

- **Deux chemins de lecture** → un test charge chaque asset de RPGDemo des deux façons et compare les objets champ par champ.
- **Correctif d'un jeu publié** → le fichier séparé passe avant.

## Open Questions

- Aucune. Q1 (faire ce changement maintenant) : **non**, réponse de l'auteur du 2027-01-01. Reporté à la première publication d'un gros jeu, puis décider sur son nombre de fichiers.
