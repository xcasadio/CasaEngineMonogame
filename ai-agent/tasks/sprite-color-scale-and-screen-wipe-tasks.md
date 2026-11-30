# Plan agent IA — Éclaircissement de la couleur d'un sprite et volet d'écran

Deux besoins génériques remontés par un projet de jeu : un sprite statique dont la couleur éclaircit au-delà du blanc (modulation supérieure à 1, comme un mélange matériel « texture × couleur / 128 » qui va jusqu'à ×2), et un volet d'écran (révélation ou occultation par balayage, compté en images) pour les cutscenes. Plan écrit, approuvé et lancé par l'agent sur l'autonomie complète donnée par l'auteur le 2026-11-27 (« sans approbation »).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

- Un `StaticSpriteComponent` peut multiplier sa couleur par un facteur borné de 0 à 2, sérialisé, sans changer les mondes existants.
- Le voile d'écran (`ScreenEffectService`) peut ne couvrir qu'une partie de la vue, ancrée à un bord, et l'action de cutscene `FadeScreenFrames` peut faire varier cette part sur ses images : un volet.

Hors périmètre : voir la dernière section.

## État vérifié du dépôt (2026-11-27)

Branche depuis `main` = `214b479f`.

- **Couleur de sprite.** `StaticSpriteComponent.Color` est un `Microsoft.Xna.Framework.Color` (octets 0..255), lu depuis l'objet JSON `color` (`StaticSpriteComponent.cs`, `ReadColor`). `SpriteRendererComponent` stocke ce `Color` dans l'entrée (`SpriteDisplayData.Color`) et pose `Color.ToVector4()` sur le paramètre `float4 Color` de `SpriteBatch.fx` ; le shader rend `tex × Color`. La couleur ne peut donc pas dépasser 1 : aucun mécanisme existant n'éclaircit.
- `translucent` (ADR-0170) ne règle que l'ordre et la profondeur ; `blend_mode` (`Opaque`, `AlphaBlend`, `Additive`, `Subtractive`) règle le mélange avec la destination, pas la modulation de la texture. `Additive` éclaircit la destination, pas le sprite lui-même : ce n'est pas une modulation ×k de la texture.
- Le paramètre `Color` du shader est déjà un `float4` : une valeur au-delà de 1 y passe sans changer le shader. La sortie est saturée par la cible de rendu (format à octets), comme un mélange matériel saturé.
- **Volet.** `ScreenEffectService` porte un voile unique plein écran (couleur, alpha, mélange, couche, rampe en secondes ou en images). `ScreenEffectComponent.SubmitOverlay` le dessine sur toute la vue ; l'aperçu de l'éditeur (`CutsceneScreenFadeOverlay`) aussi. `rg -i wipe` ne trouve aucun volet dans `CasaEngine` ni `docs`. Aucun mécanisme existant ne couvre une partie de l'écran.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | (agent) `StaticSpriteComponent.ColorScale` : `float`, défaut 1, borné à [0 ; 2] ; un setter hors bornes ou NaN lève `ArgumentOutOfRangeException`. Clé JSON facultative `color_scale` (nombre JSON) ; toute autre forme ou une valeur hors bornes lève une `InvalidDataException`. Le constructeur de copie le reprend ; l'éditeur ne l'écrit que s'il diffère de 1. |
| D2 | (agent) Le facteur multiplie les canaux rouge, vert et bleu de la couleur posée sur le shader, pas l'alpha. Le shader n'est pas modifié. Champ d'entrée `ColorScale` affecté sur chaque entrée des deux chemins de mise en file (1 pour les quads PSX et les appels sans facteur). Deux surcharges publiques `DrawSprite(Sprite, in Matrix, Color, float colorScale, …)` (sans clé et à clé) ; les anciennes appellent les nouvelles avec 1. ADR-0171. |
| D3 | (agent) Volet : `ScreenEffectService` gagne `Coverage` (part couverte, de 0 à 1, 1 par défaut) et `WipeEdge` (enum `ScreenWipeEdge` : `Left`, `Right`, `Top`, `Bottom`, le bord auquel la part couverte est ancrée). Une surcharge de `StartFadeFrames` prend en plus le bord et la part de départ et d'arrivée, interpolées par k / N comme la couleur ; `SetOverlay`, `StartFade` et l'ancienne surcharge de `StartFadeFrames` remettent la couverture à 1. Une méthode pure `GetCoveredArea` donne le rectangle couvert, arrondi au pixel, utilisé par le jeu et par l'aperçu de l'éditeur. |
| D4 | (agent) Côté données, `FadeScreenFrames` gagne trois clés facultatives : `wipe_edge` (nom exact de `ScreenWipeEdge`), `wipe_from` et `wipe_to` (nombres de 0 à 1). Sans `wipe_edge`, l'action est inchangée. Avec `wipe_edge`, `wipe_from` et `wipe_to` sont requis ; sans `wipe_edge`, leur présence est refusée. Pas de nouveau type d'action : le volet est un voile compté en images dont la part couverte varie. ADR-0172. |

## Règles d'exécution pour l'agent

Celles de `ai-agent/plan-template.md`. Branche `chantier/sprite-color-scale-and-screen-wipe`, dans un worktree hors du dépôt parent. Fusion en avance rapide dans le `main` local à la fin, sans push.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe.

---

## Tâches

### ✅ T1 — Facteur de couleur d'un sprite statique

- Fichiers : `SpriteRendererComponent.cs`, `StaticSpriteComponent.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, tests `SpriteRendererComponentDrawOrderTests` et `SpriteComponentDrawOrderTests`, `docs/engine/static-sprite-component.md`, ADR-0171.
- Validation : builds des deux solutions, `dotnet test`.
- Commit : `feat(sprites): let a static sprite scale its colour up to twice`.
- Résultat (2026-11-27) : deux builds à 0 erreur ; `dotnet test` 9060 réussis, 0 échec. Le facteur passe par `ToShaderColor` ; ADR-0171 et section « Colour scale » de `docs/engine/static-sprite-component.md`.

### ✅ T2 — Volet du voile d'écran

- Fichiers : `ScreenWipeEdge.cs` (nouveau), `ScreenEffectService.cs`, `ScreenEffectComponent.cs`, `FadeScreenFramesCutsceneActionData.cs`, `CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutsceneActionCoroutineFactory.cs`, éditeur : `CutsceneActionPropertyEditor.cs`, `CutsceneScreenFadeOverlay.cs` ; tests ; `docs/engine/screen-effects.md`, `docs/engine/data-driven-screens.md` ; ADR-0172.
- Validation : builds des deux solutions, `dotnet test`.
- Commit : `feat(screen-effects): sweep the screen veil from an edge over frames`.
- Résultat (2026-11-27) : deux builds à 0 erreur ; `dotnet test` 9098 réussis, 0 échec (un premier passage a vu échouer `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation`, test d'allocation sans lien avec ce changement, qui passe seul et au second passage complet). Le validateur signale `wipe_edge` manquant sous la clé `wipe_edge` (et non sous `wipe_from`/`wipe_to`) pour que les bornes déclarées dans l'éditeur restent vérifiables sans bord ; ADR-0172.

### ✅ T3 — Sample

- Fichiers : `Projects/TimedScreenSample` (une cutscene avec un volet), `Projects/SpriteCutsceneSample` (un sprite avec `color_scale`), leurs README.
- Validation : chargement des cutscenes et du monde par les tests existants des samples s'il y en a, sinon lancement.
- Commit : `docs(samples): show a screen wipe and a brightened sprite`.
- Résultat (2026-11-27) : `SpriteCutsceneSample` : l'orbe de gauche porte `color_scale` 1.5, vérifié par `SpriteCutsceneSampleDataTests`. `TimedScreenSample` n'est pas modifié : ses cutscenes sont épinglées par `CutsceneSaveFingerprintTests` (texte enregistré inchangé) ; le volet reste montré par les tests de T2 et par l'exemple de `docs/engine/data-driven-screens.md`. `dotnet test` 9099 réussis, 0 échec.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le facteur n'est pas animé par `TintSprite` : une animation (scintillement) se fait par le code de jeu qui pose `ColorScale` à chaque mise à jour. Une clé de rampe dans `TintSprite` est à décider si les données en ont besoin. | T1 |
| O2 | Le volet est une bande ancrée à un bord. Une bande au milieu, un volet en diagonale ou un masque (texture de seuil) ne sont pas couverts. | T2 |

## Hors périmètre

- Facteur de couleur sur `AnimatedSpriteComponent`, `VideoSpriteComponent`, les quads PSX libres.
- Volet par masque ou par texture de seuil, volet sur le voile en secondes (`FadeScreen`).
