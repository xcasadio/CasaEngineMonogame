# Design

Voir `proposal.md` pour le besoin et `specs/` pour le comportement. Abréviations : **A** = `CasaEngine/Framework/Application`, **R** = `CasaEngine/Framework/Rendering`, **T** = `CasaEngine/Framework/DebugTools`.

## Context

- Repris tel quel du lot 1 : le registre et ses six types, le menu `F10`, le panneau de l'éditeur, les commandes `debug.*`, `CasaEngineDebugTools` et la preuve de `Tools/publish-launcher.sh`.
- Une action n'a qu'un paramètre, un entier (`T/DebugAction.cs`) : une durée et un chemin passent donc par des outils séparés.
- `RenderPipeline` et `World` sont compilés aussi sans les outils : leurs appels de mesure doivent disparaître à la compilation.

## Goals / Non-Goals

**Goals :** coût nul éteint ; aucune allocation pendant la mesure ; résultat lisible par un humain et par un agent.

**Non-Goals :** remplacer un profileur .NET ; mesurer d'autres fils que celui du jeu.

## Decisions

### D1. Des étapes retirées à la compilation

```csharp
namespace CasaEngine.Framework.DebugTools;

internal static class FrameProfiler
{
    [Conditional("CASAENGINE_DEBUG_TOOLS")] public static void Begin(string step);  // a constant
    [Conditional("CASAENGINE_DEBUG_TOOLS")] public static void End();
}
```

- `[Conditional]` retire l'appel et ses arguments quand le symbole manque. `Directory.Build.props:15` le définit pour tout le dépôt.
- L'enregistreur (`T/Internal/FrameRecorder.cs`) appartient au jeu. `FrameProfiler` le trouve par un champ `[ThreadStatic]`, posé au début de l'image et retiré à la fin. Un autre fil, ou un autre jeu dans un test, ne se mélange donc pas. Sans mesure, le coût est un test de null par étape.
- Mémoire réservée à l'allumage : 128 étapes, 16 niveaux, 600 images. Au-delà, un compteur le dit.
- Une image qui finit avec une étape ouverte est écartée. Pas de `try/finally` ajouté dans le rendu.

*Écarté* : passer l'enregistreur en paramètre à toute la chaîne de rendu, qui changerait des signatures publiques. *Écarté* : un objet `using`, que la compilation ne sait pas retirer.

Étapes posées : `update`, `scripts`, `physics`, `animation`, `draw`, puis `shadows`, `clear`, `world`, `scene`, `ssao`, `bloom`, `tonemap`, `fxaa`, `ui`, `present`. La liste exacte est arrêtée en 2.2 d'après le code fusionné.

### D2. Totaux de dessin par différence

`GraphicsDevice.Metrics` est lu au début du dessin du jeu, avant `DrawDebugMenu` (`A/CasaEngineGame.cs:1240`), et après. La première différence est le jeu, la seconde les outils. Cela marche aussi sous l'éditeur, qui dessine d'autres choses avant `Present`.

`RenderStats` garde ses comptes par vue. Son `Reset` passe avant l'effacement, pour que `ClearCpuMilliseconds` survive.

### D3. Outils

| Identifiant | Type | Rôle |
|---|---|---|
| `perf.measure` | interrupteur | allume la mesure |
| `perf.overlay` | interrupteur | courbe et totaux à l'écran ; allume la mesure |
| `perf.frame`, `perf.steps`, `perf.draws`, `perf.memory` | lecture | images par seconde et temps ; étapes ; dessins ; mémoire |
| `perf.hitch_ms` | nombre, 5 à 1000, 33 par défaut | seuil d'un à-coup |
| `perf.hitches` | lecture | les 16 derniers |
| `perf.period_seconds` | nombre, 1 à 60, 5 par défaut | durée de A et de B |
| `perf.measure_a`, `perf.measure_b` | action | en attente jusqu'à la fin de la période |
| `perf.comparison` | lecture | écart de A à B |
| `perf.export` | action | écrit la dernière mesure, et A et B si elles existent |
| `perf.last_export` | lecture | chemin écrit |
| `perf.gpu` | lecture | seulement si 5.1 réussit |

- Les textes de lecture sont refaits au plus quatre fois par seconde : le panneau les relit à chaque image (`DebugToolsPanel.Update`).
- **La courbe** étend `DebugOverlay`, sans écrire `RenderView.ShowDebugOverlay`, que le jeu règle et qui repart à zéro à chaque monde.
- Tout est enregistré par `T/Internal/MeasurementTools.cs`, appelé d'une ligne dans `BuiltInDebugTools.Register`.

### D4. Comparaison sans verdict

A et B gardent toutes leurs images. L'outil donne pour chacune la médiane, les quartiles et le 95e centile, puis l'écart observé des médianes, au total et par étape, sans le juger (ADR-0521). La synchronisation verticale est notée dans le résultat : quand elle est active, on compare le temps de travail, pas les images par seconde.

Mesures du 2026-12-25, **sur une machine partagée** avec d'autres sessions, qui ont fait abandonner le verdict (écart annoncé quand les intervalles à 95 % des médianes ne se touchaient pas) :

| Scène | Périodes de 3 s | Écarts à réglages identiques |
|---|---|---|
| `DebugToolsDemo`, charge 5 ms, médiane 6,4 ms | 40 comparaisons | 39 annoncées, jusqu'à 0,98 ms, B plus lent que A 37 fois |
| la même, périodes simples à la suite | 13 | médianes de 6,5 à 7,5 ms |
| la même, B avec 1 ms de charge en plus | 24 | 24 annoncées, de 0,62 à 1,47 ms |
| `SpriteDrawOrderSample` (scène légère) | 8 comparaisons | 6 annoncées, médianes de 0,22 à 0,53 ms |

B plus lent que A : l'écart est dans `update/world/entities`. Sur une seule période de 60 s (4 700 à 5 900 images), cette étape ne monte pas, avec ou sans la charge : ni dérive du moteur, ni coût de l'enregistreur qui croîtrait avec les images. La cause n'est pas identifiée.

### D5. Dossier de sortie

`%TEMP%/CasaEngine/debug-tools/`, à côté du dossier des captures de l'éditeur. Un nom de fichier vient de l'heure, jamais du client. Le lot 2 y range ses constats : `T/Internal/DebugOutputFolder.cs` est créé par le premier lot qui passe.

### D6. Essai du temps de la carte graphique

Essai jetable hors du dépôt, puis seul le constat est committé. **Réussi si**, sur la carte de l'auteur : les fonctions se chargent par `SDL_GL_GetProcAddress` ; les résultats arrivent deux à trois images plus tard sans attente ; aucune erreur OpenGL ; la somme des passes reste sous le temps de l'image ; une passe rendue volontairement plus lourde coûte plus. **Sinon, arrêt** : 5.2 est supprimée et ADR-0507 dit pourquoi. Pas de seconde tentative par `glFinish`.

### D7. Test de perte du périphérique audio

- **Fait** : la commande qui trouve l'anneau plein attend dans `RingWait` (`CasaEngine/Framework/Audio/Backends/SoftwareAudioBackend.cs:1264-1295`), au plus 100 ms (`:48`). Avant chaque nouvel essai, `RingWait.Next` lit `IAudioOutput.IsAvailable` (`:1279`).
- **Fait** : le test chronomètre chaque appel et exige moins de 5 ms. Il échoue quand Windows suspend son fil, alors que le moteur est juste.
- **Choix** : dans une sortie de test, c'est la lecture d'`IsAvailable` qui joue un passage du vidage (`OpenAlCallbackFeeder.Drain`), sur une horloge du test, sans second fil. Le test compte les passages : après la perte, chaque commande au-delà de la capacité passe en un seul nouvel essai, aucune n'est perdue, la sortie reste disponible.
- **Ce qui est prouvé reste entier** : le vidage libère l'anneau et une commande n'attend pas. Preuve par mutation : sans le vidage, le test rougit. Le test actuel remplace déjà le vrai fil audio par un fil de test ; aucun code du moteur ne change.

## ADR

- **0506** : étapes de mesure retirées à la compilation, enregistreur par jeu.
- **0507** : temps de la carte graphique, retenu ou abandonné selon l'essai.

Numéros relevés le 2026-12-25 (0503 est le dernier pris, sur `integration/audit-majors`) ; à revérifier au commit.

## Ordre avec les autres lots et branches

Cette table vaut pour les quatre plans écrits ensemble.

| Fichiers | Lots | Règle |
|---|---|---|
| `RenderPipeline.cs`, `DefaultViewPipeline.cs` | 3, 4 | le lot 3 pose ses étapes (2.2) avant les tâches 2.x et 3.x du lot 4 |
| `CasaEngineGame.cs`, `CasaEngineGame.DebugTools.cs` | 2, 3, 6 | ajouts courts, conflits simples |
| `BuiltInDebugTools.cs` | 2, 3, 4, 6 | une ligne par lot, le reste dans un fichier propre au lot |
| `World.cs` (`Draw`) | 4, 6 | tri figé (lot 4, 4.1) et dessins (lot 6, 2.x) : pas en même temps |
| `Line3dRendererComponent.cs` | 6 seul | le lot 4 l'utilise sans le changer |
| `CasaEngine.Remote` (nouveau) | 2, puis 6 | la tâche 3.3 du lot 6 attend le lot 2 |
| `Tools/publish-launcher.sh`, `DebugToolsDemo`, guides `debug-tools.md`, index des ADR | tous | ajouts de lignes |

- **`integration/audit-majors`** change `RenderPipeline.cs`, `DebugOverlay.cs`, `CasaEngineGame.cs`, `GameManager.cs` et `World.cs` : elle doit être fusionnée avant 2.2, 3.1 et 3.2.
- **`fix/dynamic-body-drawn-pose`** change `PhysicsSystemComponent.cs` et `World.cs` : à fusionner avant 2.2.
- 1.1, 2.1 et 5.1 n'attendent rien.

## Risks / Trade-offs

- [La mesure ralentit ce qu'elle mesure] → une vingtaine d'étapes larges, jamais une par objet ; le coût de la mesure est mesuré en 2.1 et écrit dans le guide.
- [Le moteur alloue déjà à chaque image] → la valeur est montrée telle quelle, et le guide dit ce qui vient du moteur.
- [Deux scènes différentes comparées] → un changement de monde ou de pause invalide la période.

## Migration Plan

Rien à migrer. Retour arrière : retirer les commits du lot.
