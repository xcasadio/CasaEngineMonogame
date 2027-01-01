# Design

## D1. Une clé, pas un « usage »

L'audit proposait un champ « usage ». Aujourd'hui, seule la compression s'en servirait. Une clé `compression` dit directement ce qui se passe. Absente : rien ne change. Seule valeur : `bc`. Une autre valeur est signalée avec le nom de l'asset, et l'image reste non compressée.

`compression` entraîne les mipmaps, même sans `generate_mipmaps`, dans l'éditeur comme dans le jeu publié : l'auteur voit les mêmes niveaux partout.

Pas de numéro de version : la clé est facultative et son absence garde l'ancien sens.

## D2. Compresser à la publication

| Choix | Pour | Contre |
|---|---|---|
| **À la publication** | le projet ne change pas ; chemin déjà là pour les effets | le jeu lancé depuis l'éditeur ne montre pas la compression |
| Cache refaisable dans le projet | même image partout | empreintes, nettoyage, fichiers périmés |
| DDS écrit par l'auteur | aucun encodeur | deux sources à tenir d'accord |

## D3. Ce qui est écrit dans `Game/`

Pour chaque `.texture` avec `compression: bc` :

1. un DDS à côté, avec tous ses niveaux, calculés par `MipmapChain` ;
2. une entrée de catalogue pour ce DDS, dont l'identifiant est calculé à partir de celui de la `.texture`, donc toujours le même ;
3. la `.texture` publiée désigne ce DDS, sans demander de mipmaps.

Le PNG reste publié : un sprite peut s'en servir, et l'audit demande de ne rien retirer automatiquement. Le rapport de publication donne la taille ajoutée.

Largeur ou hauteur non multiple de 4 : la texture est publiée telle quelle, avec un avertissement (règle de MonoGame, audit 7.1). Deux publications doivent donner les mêmes octets ; un test le vérifie, car l'encodeur travaille sur plusieurs fils.

## D4. Lecture

`Texture2DLoader` reconnaît un `.dds` et envoie ses niveaux tels quels. La lecture de l'en-tête est sortie de `TextureCubeLoader` et partagée. Un cubemap donné comme image simple, un fichier coupé ou un format inconnu donnent une erreur qui nomme le fichier. Après une perte de la carte graphique, l'image est relue comme aujourd'hui.

## D5. Encodeur

BCnEncoder.Net : code géré, sans partie native ; l'audit a mesuré sa qualité avec la version 2.1.0. Référencé par `CasaEngine.EditorServices` seulement, avec une version fixée. Repli : `texconv` de Microsoft, lancé comme programme à part. Écrire notre encodeur ne se justifie pas.

## D6. Juger la qualité

L'Inspector affiche, à la demande, l'image compressée puis relue, avec la taille avant et après. Une image à pixels nets ou une carte de normales s'y voit abîmée avant la publication. Le panneau avertit aussi si un matériau du projet utilise la texture comme carte de normales, quand ce lien est lisible dans le fichier du matériau.

## Risks

- **Dégradés visibles** → réglage au cas par cas, aperçu, retour en arrière en retirant la clé.
- **Publication plus lente** → durée écrite dans le rapport, mesurée en 1.3 sur une image de 2048 × 2048. Au-delà de 5 s par image, passer la tâche en ⚠️ et demander.
- **Bords transparents** → `MipmapChain` ne tient pas compte de l'alpha, comme aujourd'hui avec `generate_mipmaps`. Limite écrite dans le guide.
- **Peu d'assets concernés** → vérifier Q2 avant de commencer.

## Open Questions

Le changement est **reporté** (auteur, 2027-01-01). Q2 : non, aucun jeu aujourd'hui. Q1 et Q3 : sans réponse, à reposer à la relance.

- Q1. Accepter BCnEncoder.Net dans les outils ? Conseil : oui.
- Q2. Un de vos jeux a-t-il de grandes textures 3D hors des `.glb` ? Conseil : ne commencer que si oui.
- Q3. Une clé `compression` plutôt qu'un champ « usage », sans numéro de version ? Conseil : oui.
