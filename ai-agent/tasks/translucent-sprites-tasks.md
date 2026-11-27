# Plan agent IA — Sprites translucides dessinés après les autres

Correction d'un défaut constaté en lançant un jeu dont la vue est une caméra perspective avec des sprites enfants placés à des distances devant elle : un sprite soustractif plein écran placé devant les images du décor laissait l'écran noir. Travail sous le seuil d'un commit, exécuté directement sur l'autonomie donnée par l'auteur le 2026-11-27, plan écrit pour la trace.

## Objectif

Un sprite statique marqué `translucent` se mélange à ce qui est derrière lui, quel que soit son Z. Hors périmètre : le drapeau sur `VideoSpriteComponent`, les quads PSX libres et les sprites à clé de tri.

## État vérifié du dépôt (2026-11-28)

- `SpriteRendererComponent.CompareSpriteDisplayData` : sans clé de tri, le plus grand Z est dessiné en premier (`CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs`).
- Toutes ces entrées testent et écrivent la profondeur (`_depthStencilState`, `LessEqual`).
- Sous une caméra qui regarde vers les Z décroissants, le plus grand Z est le plus proche. Un sprite mélangé placé devant est donc dessiné avant les sprites qu'il recouvre, et sa profondeur les masque.
- Mesure dans un jeu : la caméra est en Z 3126 et regarde vers (0 ; −0,47 ; −0,88) ; un sprite soustractif à la distance 444 cache des images opaques placées entre 2252 et 16764.
- Limite déjà notée O3 dans `docs/engine/video.md`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | (agent) Champ JSON booléen facultatif `translucent` sur `StaticSpriteComponent`, faux par défaut. Toute autre forme lève une `InvalidDataException`. Le constructeur de copie le reprend ; l'éditeur ne l'écrit que s'il est vrai. |
| D2 | (agent) Sans clé de tri, une entrée translucide passe après toute entrée qui ne l'est pas. Entre entrées translucides, le plus petit Z passe en premier, puis le plus petit `DrawOrder`, puis la plus petite `Submission`. Les comparaisons à clé ne changent pas. |
| D3 | (agent) Une série d'entrées translucides teste la profondeur (`LessEqual`) sans l'écrire. `IgnoresDepth` reste prioritaire. |
| D4 | (agent) Nouvelle surcharge publique `DrawSprite(Sprite, in Matrix, Color, SpriteBlendMode, int, bool translucent, Rectangle, bool)` ; l'ancienne l'appelle avec `false`. Les deux chemins de mise en file affectent `Translucent` à chaque entrée. ADR-0170. |

## Règles d'exécution pour l'agent

Celles de `ai-agent/plan-template.md`. Branche `chantier/translucent-sprites`.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Tâches

### ✅ T1 — Sprites translucides

- Code :
  - `SpriteRendererComponent` : champ d'entrée `Translucent`, comparateur, état de profondeur sans écriture, surcharge ;
  - `StaticSpriteComponent` : `Translucent`, lecture JSON, copie, soumission ;
  - `EditorEntityJsonSerializer` : écriture du champ.
- Tests : `SpriteRendererComponentDrawOrderTests` (ordre et remise à zéro dans le pool) et `SpriteComponentDrawOrderTests` (JSON, copie, valeurs mal formées).
- Doc : `docs/engine/static-sprite-component.md` (section « Translucent sprites ») et `docs/engine/video.md` (O3). ADR-0170.
- Validation :
  - builds des deux solutions et `dotnet test` ;
  - lancement du jeu à caméra perspective : le décor reste visible à travers le sprite soustractif.
- Commit : `feat(sprites): draw translucent sprites after the others, farthest first`.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe.
