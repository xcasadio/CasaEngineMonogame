# Proposal

## Why

Personne ne peut dire aujourd'hui qui utilise un asset. On peut donc supprimer un sprite utilisé sans avertissement, et on ne voit ni les fichiers absents, ni les noms en double, ni les assets oubliés. L'auteur veut une liste des dépendances, un avertissement avant suppression et un avertissement pour les recherches par nom, sans rien interdire. Source : `docs/audits/assets-and-packaging-audit.md`, points P6, P7, P14 et P15.

## Faits vérifiés

- `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1160` et `:2148` demandent seulement « Delete … ? ». `FileOperationService.TryDeleteOperation` met à la corbeille et s'annule.
- Toutes les recherches par nom passent par `AssetCatalog.Get(string)` et `AssetCatalog.GetByFileName`. Une recherche par nom ne trouve que le premier asset de ce nom.
- `MaterialDependencyIndex` et `ProjectEffectCache.ReadSources` ne couvrent que les matériaux et les effets.
- Les assets sont cités de quatre façons : par identifiant, par nom, par nom de fichier, ou par un fichier voisin (XAML d'un écran, page d'une police, tampon d'un modèle glTF, fichier inclus d'un effet).
- Un essai hors du dépôt, le 2026-12-31, cherche les identifiants et les noms du catalogue dans tous les textes de chaque projet de `Projects/`. Il prend de 0,01 à 2,7 s par projet, en Python.

| Projet | Assets | Atteints depuis les mondes et le projet | Remarque |
|---|---|---|---|
| PixelUiSample | 16 | 15 | 5 par identifiant seulement |
| BufferedResolutionSample | 28 | 27 | 12 par identifiant seulement |
| RPGDemo | 290 | 147 | scripts non lus par l'essai |
| SampleProject | 958 | 13 | 14 fichiers absents, 6 noms en double |
| SkinnedAnimationSample | 138 | 35 | 12 noms en double |

Conclusion : l'index trouve des liens réels, mais « aucun utilisateur trouvé » ne veut pas dire « inutile ». Il informe ; il ne retire rien.

## What Changes

- Un index des dépendances du projet, dans les services d'édition, sans connaissance propre à chaque format.
- L'éditeur montre les utilisateurs d'un asset avant de le supprimer. L'auteur peut toujours continuer.
- Un rapport : fichiers absents, noms en double, assets sans utilisateur trouvé, assets trouvés seulement par leur nom. Il est donné par `casa-publish report`, par la publication et par l'éditeur.
- Une liste `AlwaysInclude` dans `publish.json` : les assets que le code cherche par un nom fabriqué.
- Un jeu de développement avertit, une fois par nom, quand un script cherche un asset par son nom.

## Hors périmètre

- Retirer un asset de la publication, corriger les références après un renommage, interdire les noms en double.
- Corriger les catalogues des samples : le rapport les montre, chaque correction est une tâche à part.
- Suivre un nom fabriqué par du code : impossible sans l'exécuter, d'où `AlwaysInclude`.
- L'avertissement des recherches par nom pendant le Play de l'éditeur.

## Capabilities

### New Capabilities

- `asset-dependencies` : qui utilise un asset, ce que le rapport contient, et les avertissements.

### Modified Capabilities

Aucune. `asset-catalog` garde ses règles : les recherches rendent le même résultat.

## Impact

- **Outillage** : `CasaEngine.EditorServices/Dependencies/` (nouveau), `CasaEngine.EditorServices/Publishing/`, `Tools/CasaEngine.Publish/`.
- **Éditeur** : `ContentBrowserPanel.cs`, menu contextuel d'un asset.
- **Runtime** : `AssetCatalog.cs` (avertissement seulement), appels internes du moteur, launcher.
- **Jeux existants** : aucun fichier à refaire. Leur journal de développement montre de nouveaux avertissements quand leurs scripts cherchent par nom. Un jeu publié n'en montre pas.
- **Convertisseurs des jeux** : rien à changer. Un convertisseur qui produit des noms en double les verra dans le rapport ; un convertisseur qui écrit des identifiants plutôt que des noms donne un rapport plus sûr.
- **Dépend de** `add-game-publishing` (commande et `publish.json`).

## Documentation Impact

- **Engine** : nouveau `asset-dependencies.md` dans `docs/engine/` ; `publishing-a-game.md` dans `docs/engine/` (`AlwaysInclude`).
- **Editor** : `docs/editor/content-browser.md` (suppression, utilisateurs d'un asset).
- **Architecture** : le document des assets décrit l'index et ses limites.
- **Tutorials** : aucun.
- **ADR** : ADR-0603 (index par recherche de textes, avertissements sans interdiction).
- **Screenshots** : la question de suppression avec ses utilisateurs.
- **Examples** : `AlwaysInclude` dans `Projects/RPGDemo/publish.json`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, ligne S09 de `docs/documentation-coverage.md`.
