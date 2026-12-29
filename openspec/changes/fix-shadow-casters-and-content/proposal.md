# Proposal

## Why

Trois défauts bloquants donnent une image ou un jeu faux sans que l'auteur d'un contenu ait fait d'erreur. Faits vérifiés dans le code sur `b903bb613` :

- **S10-D15, ombres manquantes.** `World.Draw` ne soumet que les entités vues par la caméra (`World.cs:1520-1560`), et `ShadowPass` dessine cette même liste. Un arbre juste derrière la caméra, soleil dans le dos, ne projette pas d'ombre devant le joueur ; elle surgit quand il tourne la tête. Le défaut s'atteint dès que les ombres sont activées (désactivées par défaut).
- **S19-D17, préréglages invisibles.** `StartColor` est lu une seule fois, à t = 0 (`ParticleRuntimeModuleInterfaces.cs:51`), puis multiplié par `ColorOverLifetime` (`:235-236`). Les dégradés Fire, Smoke et MagicBlue commencent à l'alpha 0 (`ColorGradient.cs:178-210`) : les particules qui les portent en `StartColor` restent transparentes toute leur vie. C'est le cas de l'émetteur par défaut, de Fire Loop et de Smoke Puff dans l'éditeur (`GameEditor.cs:5396, 5434, 5477`), et de `ParticleSystemDemo.cs:289, 376`.
- **S17-D1, tuiles cassables.** Les cellules voisines sont fusionnées en un rectangle de collision, dont le `TileCollisionManager` ne connaît que la cellule en haut à gauche (`TileMapComponent.cs:1287-1325`). Frapper une touffe d'herbe coupe donc une autre cellule. RPGDemo a 58 cellules cassables dans `map_1_1.tileMap`.

## What Changes

Décisions de l'auteur du 2026-12-23 :

- **S10-D15** : une deuxième requête et une liste de casters séparée par vue quand les ombres sont actives, sans allocation par image.
- **S19-D17** : `StartColor` reste lu à t = 0 ; ce sont les préréglages et la démo qui sont corrigés.
- **Dégradé de naissance** (S19-D17) : retirer les boutons Fire, Smoke et Magic de « Start Gradient » seulement ; « Color Lifetime » les garde. `particle.set_property` et `--set-particle-property` refusent aussi ces trois valeurs pour `startgradient`, avec une erreur claire.
- **S17-D1** : un corps par cellule cassable ; un coup large peut en couper plusieurs.

### Hors périmètre

- Les ombres de plusieurs lumières, les cascades, un réglage pour revenir à l'ancien comportement.
- Les fichiers de particules déjà créés avec un préréglage : ils ne sont pas réparés.
- S17-D2 et S17-D3, et les défauts non bloquants des rapports.

## Capabilities

### New Capabilities

- `shadow-casting`: objets soumis à la carte d'ombre d'une vue.
- `particle-presets`: visibilité des effets de particules créés par l'éditeur.
- `tile-map-collisions`: corps de collision des cellules d'une tile map.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `World.cs`, `Entity.cs`, `SceneComponent.cs`, `StaticModelSubMeshComponent.cs`, `SkinnedMeshComponent.cs`, `StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`, `ForwardRenderPipeline.cs`, `ShadowPass.cs`, `TileMapComponent.cs`.
- **Éditeur** : `GameEditor.cs` (préréglages, extraits dans une classe testable), `ParticleAssetInspectorPanel.cs` (boutons et valeurs texte de « Start Gradient »). Une commande ou un script qui pose `startgradient=fire` reçoit désormais une erreur.
- **Démo** : `ParticleSystemDemo.cs`.
- **API et formats** : aucune signature publique ni aucun format ne change.
- **Performance** : une requête de plus et davantage de casters dessinés par vue, seulement avec les ombres actives ; plus de corps statiques sur une carte à tuiles cassables.
- **Taille** : M. 8 tâches ; les ombres en font l'essentiel.
- **Ordre** (décision de l'auteur du 2026-12-23) : après `fix-editor-data-loss`, avant `fix-child-entity-world-pose`.

## Documentation Impact

- **Engine** : `render-pipeline.md:206`, `shadow-settings.md`, `particles.md:9, 208-209`, `tilemaps.md:38, 210`.
- **Editor** : `particles-editor.md:191`, `editor-remote-control.md:128, 202, 218`.
- **Architecture** : `render-pipeline.md:158, 225, 280`, `models.md:82-83`, `tilemaps.md:139-141`, `particles.md` si elle décrit le défaut.
- **Tutorials** : `particles.md:134-138` ; `tile-map.md` à relire.
- **ADR** : un, pour la liste de casters séparée (architecture de rendu).
- **Screenshots** : captures des préréglages de particules, si elles montrent un effet vide.
- **Examples** : `ParticleSystemDemo` corrigée ; une démo d'ombres existante reçoit le caster hors champ.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` à chaque tâche, `doc-verifier` à la fin.
