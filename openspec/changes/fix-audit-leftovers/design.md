## Context

Dix-neuf défauts indépendants, lus sur `56f758009`. Chacun a une correction locale. Le détail des faits est dans `proposal.md`.

## Goals / Non-Goals

**Goals:** un correctif minimal, un test rouge avant et une documentation juste par défaut.

**Non-Goals:** refactor, nouvelle API publique, changement de format, optimisation.

## Decisions

### Moteur

- **S01-D1** : `SetWorldToLoad(World)` met aussi `_worldToLoad` à `null`. C'est le chemin de `--open-asset <monde>` (`GameEditor.cs:824-825, 5809-5870`).
- **S03-D1** : le nombre de vues est contrôlé avant toute modification ; au-delà de quatre, `InvalidOperationException` qui donne le nombre reçu et la limite. Autre choix : une grille plus grande, qui est une fonction nouvelle.
- **S03-D2** : la surface garde la taille demandée, non réduite. Le pipeline calcule la cible à partir d'elle et `RenderTargetHost.Width/Height` la renvoie. Autre choix écarté : diviser la taille courante par l'échelle, faux à cause des arrondis.
- **S04-D1** : quand la cible change, l'état de molette de la cible quittée est oublié, vue ou repli (`_previousFallbackMouseState`). Seule la molette est concernée ; les boutons gardent leur état.
- **S05-D1** : même signe que `CollisionTriangleMesh.cs:41, 97, 406` (`_upSign`). Le sens des hauteurs pour un axe négatif est écrit dans la documentation XML et le guide. Un axe positif donne le même résultat qu'avant.
- **S09-D2** : la clé n'est retirée que si elle désigne l'asset traité ; un homonyme restant reprend la clé, choisi dans un ordre stable. Cela vaut pour `RemoveInternal` et les deux `RenameInternal`.
- **S11-D14** : affecter `BackgroundCubemapIsLinear` et `SpecularEnvironmentCubemapIsLinear`. ADR-0106 a déjà décidé la règle. L'image d'une scène à ciel HDR change : c'est le but.
- **S14-D1** : le chemin d'un graphe avance les couches ; `Advance` les avance aussi, par une avance forcée interne à `AnimationLayer`.
- **S14-D2** : un drapeau de pause porté par le contrôleur. Il ne faut pas lire `AnimationState.IsPlaying`, faux aussi pour un clip terminé : un clip source terminé ne doit pas arrêter le fondu.
- **S15-D27** : `TryGetProfileId`, puis repli sur `Trigger` comme `GetDebugColor`. L'avertissement nomme le profil et part à la création du corps, jamais à chaque image. Pas d'état statique.
- **S17-D2** : la résolution de `TileMapComponent.cs:1257-1275` devient interne et sert aussi à `TileCollisionManager`.
- **S17-D3** : la tuile automatique n'est pas dessinée dans un calque à tri dynamique, avec un seul avertissement par composant, sans allocation dans le dessin. Dépend de la question Q3.

### Éditeur

- **S14-D3** : l'aperçu calcule lui-même les événements franchis entre deux temps du clip, boucle comprise. Le contrôleur et ADR-0444 ne changent pas. Dépend de la question Q2.
- **S14-D4** : une petite fonction pure met à l'échelle et tourne le déplacement par l'orientation lue avant la mise à jour, comme `AnimationBlendDemo.cs:575-578`.
- **S15-D1** : le centre du cercle ajoute le rayon, dans une fonction pure comparée au centre physique de `SpriteCollisionHelper.cs:33-68`.
- **S28-D3** : la branche `Animation2d` appelle `_editorHistory.Remove`, comme les autres.
- **S32-D1 et S28-D5** : une seule méthode écrit la ligne `[Automation]` et mémorise l'échec dans un champ ; le code de sortie lit ce champ, plus le tampon. Environ 35 appels à convertir. La ligne « Kept ... » de `GameEditor.Remote.cs:175` n'est pas un échec. Autre choix écarté : ajouter des préfixes, qui laisse S28-D5 et le prochain oubli.
- **S32-D2** : copie des octets du fichier avant la première modification ; la boucle de restauration existante les réécrit.

### Parallélisme

Neuf voies sans fichier de code, de test ni de document commun. Dans une voie, les tâches se suivent.

| Voie | Tâches | Fichiers principaux |
|---|---|---|
| A | 1.1 | `GameManager` |
| B | 2.1, 2.2 | `ViewManager`, `RenderPipeline`, surfaces |
| C | 3.1 | `InputRouter` |
| D | 4.1 à 4.3 | `HeightGridCollisionField`, `SpriteCollisionHelper`, `EditorSpriteOverlayRenderer` |
| E | 5.1 | `AssetCatalog` |
| F | 6.1 | `EnvironmentResolver` |
| G | 7.1 à 7.4 | `AnimationController`, `AnimationLayer`, `AnimationClipPreviewPanel` |
| H | 8.1, 8.2 | `TileCollisionManager`, `TileMapComponent` |
| I | 9.1 à 9.3 | `GameEditor`, `EditorAutomationOutcome` |

Deux fichiers sont écrits par toutes les voies, sur des lignes distinctes : `tasks.md` et `docs/documentation-coverage.md`. Avec une branche par voie, l'intégrateur fusionne les voies une par une. Les tests graphiques (2.2, 6.1) ne tournent jamais en même temps.

## Risks / Trade-offs

- Un script d'automatisation vert à tort devient rouge (S32-D1) → ADR et guide, message d'échec explicite.
- Une étape saine pourrait être comptée comme échec parmi les 35 appels → relire chaque appel, garder un test du code 0 sur un parcours normal.
- S11-D14 change l'image d'une scène à ciel HDR → contrôle visuel par l'auteur (🧪).
- S03-D2 touche le dessin de toutes les vues → test à l'échelle 1 inchangé.
- Fusion avec une branche d'union non fusionnée → petites modifications, fusion tôt.

## Migration Plan

Aucune donnée à migrer. Chaque tâche est un commit, annulable seul.

## Open Questions

Dans « Points ouverts » de `tasks.md`.
