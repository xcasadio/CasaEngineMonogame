# Plan agent IA — Mesurer et injecter le délai du premier update d'un monde

Plan d'exécution de l'[ADR-0367](../decisions/0367-instrument-the-first-world-update.md) (`Proposed`). Le 2026-12-17, l'auteur a confirmé la base `0a5d659dc` (O1), approuvé le plan et accepté toutes les recommandations des points ouverts telles qu'écrites, puis donné l'ordre de démarrer.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Permettre à un banc externe de dater la disponibilité du premier monde chargé et de relever le temps réellement transmis à son premier `World.Update` (U0), puis à U1 et U2. Le banc doit pouvoir distinguer deux essais : un retard réel avant la remise à zéro du temps de chargement, et un `elapsedTime` imposé à U0 après cette remise à zéro. Dans les deux cas, la mesure doit suivre le chemin du runtime qui charge effectivement le monde, sans patch du projet lancé.

Un jeu déterministe démarré directement dans un monde doit pouvoir prouver que ses journaux de logique sont identiques malgré la durée du chargement ou le regroupement des pas : le moteur fournit le stimulus et atteste sa valeur effective ; le jeu reste responsable du scénario, des traces et de la comparaison.

**Équivalent moderne.** Un harnais de simulation injecte un delta au point d'entrée de l'update et contrôle la même chronologie logique sous différents découpages de frames. Le rendu conserve son interpolation ; un retard mural et un delta de simulation sont deux stimuli distincts.

## État vérifié du dépôt (2026-12-17)

- `git status --short --branch`, `git log -1 --oneline` et `git rev-parse --short main` : branche `chantier/first-update-delay` propre avant rédaction, `HEAD` et `main` local à `0a5d659dc`. La base d'exécution reste à confirmer (O1).
- `CasaEngine/Framework/Application/GameManager.cs:110-125,183-217,411-416,773-783` : `EndLoadContent` utilise `FirstWorldLoaded` si nécessaire. Sur un nouveau monde, `LoadContent`, les vues et `BeginPlay` précèdent `WorldLoaded`. Cet événement ne suffit pas pour observer la disponibilité complète : `OpenFirstScreen` le suit, puis `DiscardLoadTime` appelle `LoadTimeDiscard.WorldReady()` en runtime. Le manager construit ensuite `FrameTime` et appelle `CurrentWorld?.Update(frameTime)` dans le même Update. La reprise d'un monde a son propre chemin (`721-749`).
- `CasaEngine/Framework/Application/CasaEngineGame.cs:669-675` termine `LoadContent` par `GameManager.EndLoadContent`. Pour le premier monde, l'Update d'avant la boucle MonoGame charge le monde et exécute U0 (`CasaEngine/Framework/Application/LoadTimeDiscard.cs:43-46` ; mesures de l'[ADR-0082](../decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md)). **U0 à zéro ne prouve pas l'absorption du retard.** Le reset de `WorldReady` survient après l'attente de chargement ; celui d'`UpdateStarting`, avant U1, couvre aussi le temps écoulé depuis `WorldReady`. La contribution de chaque reset se vérifie séparément avec le paquet MonoGame.
- `CasaEngine/Framework/Application/LoadTimeDiscard.cs:25-63` et `CasaEngine/Framework/Application/CasaEngineGame.cs:189,691-735,902-908` : `WorldReady`, `UpdateStarting` tant que la première présentation n'a pas eu lieu et les deux premières présentations déclenchent `Game.ResetElapsedTime`. Le test existant appelle le vrai `Game.Tick` à pas fixe pour vérifier la fin du rattrapage (`CasaEngine.Tests/Application/LoadTimeDiscardGameLoopTests.cs:9-25,35-95`), mais ne passe ni par `Game.Run` ni par `GameManager.UpdateWorld`. L'ADR-0082 distingue le rattrapage de MonoGame à pas fixe d'un long update à pas variable ; le comportement du paquet au démarrage et le delta de l'Update en cours doivent être vérifiés au test.
- `CasaEngine/Core/Time/FrameTime.cs:5-43` et `CasaEngine/Framework/Application/GameManager.cs:212-217` : `FrameTime` distingue deltas et totaux, chacun avec ou sans échelle de temps. `GameManager` incrémente son total mis à l'échelle et son index de frame indépendamment de `World.UpdateSequence` (`CasaEngine/Framework/Scene/World/World.cs:883-895`).
- `CasaEngine/Framework/Scene/World/World.cs:888-973` et `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:152-198` : le monde avance ses horloges d'interpolation, puis son mode de jeu et ses systèmes ; ses entités et son proxy de monde (si la politique l'autorise) reçoivent le même `DeltaTime`, le proxy après les entités. Le pas fixe de `CharacterMotionSystem` est un **autre accumulateur** : il consomme ce delta, porte le reliquat sauf au plafond `MaxStepsPerFrame` (4 par défaut) et publie le retard du pas (`CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs:14,46-93,181-227`). Ne pas le confondre avec l'horloge de MonoGame ni avec une horloge du jeu.
- `CasaEngine/Framework/Application/CasaEngineGame.cs:695-754,810-905` : `PreviewUpdate` lit le temps total de `GameTime` ; les UI de vues et de fenêtre, `UpdateWorldUI`, les `GameComponent` et le dessin restent sur leur `GameTime` naturel (avec le discard normal). Un remplacement limité à l'argument de `World.Update` ne force pas ces horloges.
- `CasaEngine/Framework/Application/CasaEngineGame.cs:810-815,888-897` : la portée interpolée entoure le dessin. L'[ADR-0349](../decisions/0349-logic-steps-are-drawn-interpolated.md) réserve la pose interpolée au rendu et garde l'état exact pour la logique ; elle portait historiquement le numéro 0318 avant renumérotation (voir [l'index des ADR](../decisions/README.md)).
- `Projects/PixelUiSample/README.md:3-19` : sample du Launcher qui charge directement un monde et démarre par un fondu, sans DLL de jeu. `CasaEngine.Launcher/Program.cs:12-26` fournit déjà un journal de processus et lance le runtime avec le projet passé en argument.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Chantier moteur générique : observer la disponibilité du monde et le temps de son premier update, et permettre à un banc de contrôler ce temps. |
| D2 | L'instrumentation est réservée aux essais, désactivée par défaut ; aucun coût d'exécution lorsqu'elle n'est pas compilée dans le moteur usuel. |
| D3 | Le choix de la base, l'approbation du plan et l'ordre explicite de démarrer précèdent tout code ; tous sont confirmés le 2026-12-17. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/first-update-delay`**, créée depuis `main`. Ne jamais committer sur `main`. Ne jamais pousser ni fusionner. Vérifier la base approuvée avant tout code ; si elle a changé, faire confirmer la nouvelle base, puis revérifier les références de ce plan.
- **Une seule tâche à la fois.** Passer de `⏳` à `🚧` avant de commencer ; après validation, passer à `✅`, `🧪` ou `⚠️`, et écrire une note de validation sous la tâche. Un commit anglais `type(area): summary` par tâche qui modifie l'arbre, avec le plan à jour. La vérification indépendante ne modifie pas le code ; son commit n'enregistre que le verdict et le statut du plan. En fin de session, ne laisser aucune tâche en `🚧`.
- **Ne rien inventer.** Si un point nécessaire reste non tranché ou si la mesure contredit le chemin lu, passer en `⚠️`, noter la question et s'arrêter. Ne pas élargir le correctif à la politique de temps pour rendre un test vert.
- **Validation.** Pour toute tâche de code, build moteur et tests ciblés au minimum. Si le build, le test graphique ou la recette manuelle manque, conserver `🧪` et indiquer ce qui manque. Indexer fichier par fichier, jamais un changement préexistant. Aucun effet de bord dans le runtime ordinaire ; pas de nouvelle dépendance ni de changement de format d'asset.
- **Langue.** Plan en français ; code, documentation publique, ADR et commits en anglais.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sans instrumentation ; également build et tests du Launcher et des tests concernés avec le commutateur dédié, dans des sorties séparées. Exécuter les tests sur la vraie boucle MonoGame, dont les cas GPU de `LoadTimeDiscardGameLoopTests`, sur un hôte équipé ; un cas ignoré n'atteste pas la boucle réelle. Inspecter le code compilé de `UpdateWorld` et le démarrage du runtime normal : aucune branche, lecture de configuration, allocation, mesure ni sortie du banc.
- Smoke du `PixelUiSample` par le Launcher : passes sans instrumentation, observation seule, retard mural demandé `0`/`500 ms`, puis forçage de U0 à `0`/`250`/`500 ms` sans retard mural. Un processus neuf par passe, journaux séparés ; reproduire la matrice en pas fixe et en pas variable, avec contenu et réglages identiques entre passes d'un même mode. En retard mural, vérifier la durée monotone effectivement introduite (au moins 500 ms dans la passe retardée) et, **dans les deux passes**, les critères suivants :

  | Échantillon du premier monde | Présentations déjà achevées | Delta naturel livré au monde |
  |---|---:|---|
  | U0, Update avant la boucle | 0 | Zéro : témoin d'ordre, pas preuve du discard. |
  | U1, premier tour de boucle après le reset de `UpdateStarting` | 0 | Zéro dans les deux modes : pas d'avance au premier tour. |
  | U2, après la première présentation | 1 | En pas fixe : un `TargetElapsedTime`. En pas variable : l'écart depuis la première présentation, inférieur à 250 ms pour les deux passes sur hôte stable, pas l'attente de chargement ; consigner sa valeur sans exiger d'égalité stricte entre passes. |

  Relever également les comptes d'Updates entre présentations sur les deux premières frames : un Update de boucle chacune, en excluant U0, sans salve de rattrapage. En pas variable, le compte seul ne détecte pas un long delta. Si l'hôte est trop chargé pour valider la borne du smoke, marquer l'essai non concluant et le refaire, sans changer l'attendu. Au forçage, vérifier le delta exact à U0 avec `TimeScale = 1` et aucun forçage de U1/U2. Une transition ultérieure ne doit pas consommer une autre injection. La version sans instrumentation doit garder le fondu d'entrée normal.
- La preuve de déterminisme d'un jeu est distincte : comparer les journaux de logique et d'événements **octet pour octet**, non vides et terminés au même marqueur, sans filtre. Le contrôle 0 ms exécute les pas intermédiaires individuellement jusqu'au même horizon de 500 ms que les variantes groupées ; chaque variante rejoint ensuite la même suite de pas et d'entrées. Vérifier en séparé le delta reçu par le proxy à U0/U1/U2, les pas visés/exécutés, les images, les premières poses et la caméra ; un delta forcé qui n'a pas changé, une trace tronquée ou un marqueur absent invalident l'essai. En cas d'écart noter le premier octet/événement et les suivants ; ni un compteur de pas identique ni la recette du sample ne prouvent cette invariance.

---

## Phase 1 — Instrumentation et preuve au point d'entrée du runtime

### ✅ T1.1 — Brancher le banc sur les deux frontières et vérifier ses destinataires

- Rôle : Advanced Executor — Copilot `gpt-6.2-sol` (High).
- Objectif : produire une mesure exploitable de la disponibilité et de U0 à U2, avec deux modes de délai indépendants et sans modifier la voie normale.
- Fichiers : `CasaEngine/Framework/Application/GameManager.cs`, `CasaEngine/Framework/Application/CasaEngineGame.cs`, test ciblé dans `CasaEngine.Tests/Application/`, ce plan. Tout nouveau fichier de banc sera interne au runtime ; ne pas déplacer la logique dans `World`, le Launcher ou les composants. Sources : `LoadTimeDiscardTests.cs`, `LoadTimeDiscardGameLoopTests.cs`, `WorldExecutionPolicyOverrideTests.cs` et `RenderInterpolationWorldTests.cs` dans `CasaEngine.Tests/`.
- Étapes :
  1. Sous réserve d'O1–O4, câbler un commutateur de compilation de test explicite, absent des builds usuels. Dans le build de banc, lire les paramètres du processus une fois, avant le démarrage du premier monde runtime ; aucune configuration persistante. L'observation seule ne dort ni ne substitue de delta. Distinguer une valeur absente de `0` explicite ; refuser une valeur négative, hors borne, mal formée ou hors mode runtime, avec un diagnostic avant l'essai.
  2. Au premier chargement réussi, après l'ouverture éventuelle du premier écran et juste avant `DiscardLoadTime`, effectuer le retard mural demandé et mesurer le temps effectivement passé au moyen d'une horloge monotone. Émettre le témoin horodaté « prêt pour le reset » sans avancer ni remplacer le reset. La simple attente ne doit jamais être convertie en delta forcé.
  3. Au premier appel éligible à `World.Update`, après la remise à zéro et la construction normale de `FrameTime`, relever le delta naturel et, s'il y a forçage, remplacer seulement les deltas du `FrameTime` envoyé **à ce monde** : delta non mis à l'échelle = valeur demandée en secondes, delta mis à l'échelle = cette valeur × `TimeScale`. Ne pas appeler `FrameTime.FromElapsedTime`, qui rebâtirait les totaux et l'échelle. Conserver `GameTime`, totaux, index et `TimeScale` ; le stimulus ne touche pas `PreviewUpdate`, les UI, les `GameComponent`, le dessin ou l'accumulateur MonoGame. Ne pas changer l'ordre des composants du monde, du proxy ou des scopes de rendu.
  4. Consommer le forçage une fois, à U0 ; relever U1/U2 pour la même instance sans les modifier. Émettre des lignes de diagnostic distinctes des traces du jeu : identité du monde, repère U0/U1/U2, index de frame, **nombre de présentations déjà achevées à chaque update**, délais demandés et relevés, deltas naturel et livré avec et sans échelle. Dater le reset de `WorldReady` et celui de `UpdateStarting` dans le même ordre de diagnostic. Maintenir les compteurs d'Updates par présentation jusqu'à la deuxième présentation (ou arrêter si le monde est remplacé), sans substituer après U0. Pas de report vers un autre monde, une reprise ou un Play hébergé.
- Validation :
  - Tests ciblés de `LoadTimeDiscard`, `WorldExecutionPolicyOverride`, `RenderInterpolationWorld` et de la nouvelle voie. Avec le véritable `World.Update`, sonder un composant et un proxy actifs : même `DeltaTime` pour `0`, `250` et `500 ms`. Vérifier une échelle non unitaire, l'intégrité de `GameTime`/des totaux, l'absence de forçage à U1/U2 et après transition, le contrôle mal formé, l'observation seule et l'exclusion du chemin éditeur.
  - Avec le **paquet MonoGame du dépôt**, couvrir le démarrage par `Game.Run` (processus de test neuf si requis), pas seulement des `Tick` manuels. Tracer `GameTime.ElapsedGameTime` autour de chaque point de reset dans l'Update courant, même si le reset est omis, et compter les présentations. Mesurer séparément l'attente avant `WorldReady` et l'écart monotone entre `WorldReady` et l'entrée du premier Update de boucle. Avec les deux resets actifs, attester `prêt → WorldReady (reset) → U0 → UpdateStarting (reset) → U1 → présentation 1 → U2 → présentation 2` et les deltas/comptes de la validation globale.
  - Refaire les passes murales de `0` et `500 ms` dans les deux modes d'horloge sous `Game.Run`, sans delta forcé, avec les trois variantes ci-dessous. Omettre seulement les appels `ResetElapsedTime` concernés, dans le test : conserver l'armement de `WorldReady`, le passage par `UpdateStarting` et les resets de présentation. Dans les trois variantes, U0 reste le témoin d'ordre, pas un critère d'absorption.

    | Reset(s) omis | Attendu à U1 et avant la première présentation |
    |---|---|
    | `WorldReady` seul | Mesurer ce qui arrive à l'entrée de l'Update et ce que `UpdateStarting` efface : le delta livré à U1 reste nul et le retard ne produit pas de salve d'Updates avant la présentation. |
    | `UpdateStarting` seul | `WorldReady` couvre encore l'attente avant « prêt ». Relever l'écart après `WorldReady`, le delta et le nombre d'Updates ; les comparer à la passe à `0 ms`, **sans seuil fixe** pour cet écart et sans attribuer au retard de chargement le temps qui suit le reset. |
    | Les deux | L'attente avant « prêt » n'est plus écartée. Pour la passe avec au moins `500 ms` d'attente mesurée, par rapport à `0 ms`, exiger un rattrapage en pas fixe (plus d'un Update de boucle avant la présentation, hors U0) et un delta à U1 d'au moins `250 ms` en pas variable. Ces seuils ne valent que pour cette variante. |

    Si le paquet ne se comporte pas comme prévu, consigner les relevés et traiter l'écart comme un blocage, sans réattribuer le retard à un autre reset. Un double d'attente complète les tests unitaires, mais ne prouve ni le retard réel ni le comportement de la boucle.
- Commit : `feat(runtime): add a test-only first world update probe`

**Validation (2026-12-17).** `dotnet build CasaEngine.MonoGame.sln` et le build du Launcher avec `-p:FirstWorldUpdateProbe=true --artifacts-path artifacts/first-world-update` passent. Tests ciblés (`LoadTimeDiscard`, `WorldExecutionPolicyOverride`, `RenderInterpolationWorld`, `FirstWorldUpdateProbe`) : 31/31 sans symbole, 41/41 avec symbole, sans cas ignoré. Le type et les appels du banc sont absents du binaire ordinaire. Le build dédié lit `CASAENGINE_FIRST_WORLD_UPDATE=1`, puis les valeurs facultatives `CASAENGINE_FIRST_WORLD_WALL_MS` et `CASAENGINE_FIRST_WORLD_U0_MS` ; ses lignes commencent par `first-world-update`.

Avec MonoGame 3.8.5.1 sous `Game.Run`, 16 processus isolés ont couvert les deux horloges, les quatre combinaisons de resets et les attentes de 0 et 500 ms. Sans `WorldReady`, `UpdateStarting` efface encore le delta de U1 et il n'y a qu'un update avant la première présentation. Sans `UpdateStarting` seul, U1 variable suit l'écart depuis `WorldReady` (30,61/32,85 ms pour les passes 0/500 ms, écarts mesurés 30,63/32,87 ms) ; en pas fixe, un pas et une mise à jour dans les deux passes. Sans les deux resets, la passe à 500 ms donne 29 updates avant la première présentation contre un sans attente, et U1 atteint 500 ms en pas variable. U0 est nul pour toutes ces passes.

Dix autres processus ont exercé le vrai `CasaEngineGame` avec un monde de test : ordre prévu et un update de boucle par présentation dans les deux modes. Attentes mesurées de 500,41/500,48 ms en pas fixe/variable, U1 nul dans toutes les passes murales, U2 à 16,6667 ms en pas fixe et à 1,1490/1,3544 ms en pas variable (attentes 0/500 ms). Les valeurs forcées 0/250/500 ms ne changent que le delta de U0 livré au monde ; le `GameComponent` garde son temps naturel. Le Launcher et le sample n'ont pas été lancés : leur recette relève de T1.2.

### ✅ T1.2 — Documenter la procédure et rejouer le sample existant

- Rôle : Executor — Copilot `gpt-6.1-terra` (short).
- Objectif : donner au banc externe les commandes reproductibles et vérifier les valeurs à la frontière réelle du Launcher.
- Fichiers : `docs/engine/first-world-update-probe.md` (nouveau), `docs/engine/README.md`, `Projects/PixelUiSample/README.md`, ce plan.
- Étapes :
  1. Documenter les commandes exactes de construction, d'activation et de lancement retenues, les unités et bornes, le format des lignes (compte de présentations compris), l'isolement des sorties et le protocole de comparaison. Expliquer que U0 seul n'atteste pas le discard, que le delta forcé ne vaut que pour `World.Update` (`PreviewUpdate`, UI de vues/de fenêtre et `UpdateWorldUI`, `GameComponent` et dessin gardent leur temps naturel), et que `CharacterMotionSystem.MaxStepsPerFrame` reste appliqué : 500 ms à 1/60 s dépasse le plafond par défaut de quatre pas et le reliquat est abandonné. Le sample sans DLL atteste le câblage, pas l'invariance d'un jeu.
  2. Exécuter le smoke sur une copie de travail du sample dans les deux modes d'horloge. Conserver hors dépôt les journaux et la matrice des valeurs demandées et effectives. Noter dans le plan les valeurs observées à la frontière et le résultat de la transition, sans verser les fichiers de preuve au dépôt.
- Validation : matrice du smoke en « Validation globale », plus `bash Tools/check-docs.sh --strict` ; signaler toute divergence, tout délai non effectivement différent ou toute mesure incomplète.
- Commit : `docs(runtime): document first world update diagnostics`

**Validation (2026-12-17).** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, 250 avertissements ; `dotnet build CasaEngine.Launcher/CasaEngine.Launcher.csproj -p:FirstWorldUpdateProbe=true --artifacts-path artifacts/first-world-update` : 0 erreur, 54 avertissements. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -p:FirstWorldUpdateProbe=true --artifacts-path artifacts/first-world-update --filter FullyQualifiedName~FirstWorldUpdateProbeTests` : 10/10, aucun ignoré, dont remplacement du monde et delta naturel du remplaçant.

Launcher sur copies hors dépôt, un processus par passe, horloges fixe et variable : builds normal et instrumenté en observation seule, attentes murales 0/500 ms et forçages U0 0/250/500 ms. À échelle 1, U0 naturel est nul ; les valeurs livrées en forçage sont 0/0,25/0,5 s, puis U1 et U2 ne sont pas substitués. U0 et U1 précèdent toute présentation, U1 est nul ; U2 suit la première présentation, avec un update de boucle pour chacune des deux premières présentations. En mode fixe U2 vaut 16,6667 ms dans toutes les passes ; en mode variable, U2 vaut 1,9672/6,5347 ms pour les attentes 0/500 ms (et 1,9717/4,5269/3,4469 ms pour les forçages 0/250/500). Attentes effectives : 500,1111 ms fixe, 500,0565 ms variable, contre 0 ms pour les témoins. Le fondu du build normal est visible sur les captures successives.

Après forçage de 500 ms, `START` charge `NextWorld.world` et aucun nouveau relevé du banc n'apparaît. Le banc cesse toutefois de relever après deux présentations : ce seul journal ne mesure pas le delta du monde suivant ; le test de remplacement ci-dessus le vérifie séparément. Journaux, matrice et captures : `C:/Users/casad/AppData/Local/Temp/orca-wave1/delay-t12/`, hors dépôt. Les fenêtres ont été fermées. Le sample ne prouve pas l'invariance d'un jeu.

`bash Tools/check-docs.sh --strict` échoue sous WSL sur les fins de ligne CRLF. Relancé avec Git Bash et normalisation en mémoire (`tr -d "\r" < Tools/check-docs.sh | bash -s -- --strict --root "$(pwd)"`), avec `fd` et `rg` disponibles : 0 violation.

### ✅ T1.3 — Vérifier indépendamment l'isolation et la preuve

- Rôle : Verifier — Claude Opus 5.5.
- Objectif : vérifier la chaîne depuis le reset jusqu'aux destinataires et l'absence d'instrumentation dans le binaire normal, avant de déclarer le banc disponible.
- Sources : diff des tâches précédentes, tests runtime et de rendu cités ci-dessus, commandes et journaux du sample, ADR-0082 et ADR-0349.
- Étapes :
  1. Confirmer l'ordre des deux resets et de U0 à U2, avec les présentations intercalées. Vérifier sous `Game.Run` les trois omissions de T1.1 : l'attente avant « prêt » ne réapparaît à U1 que lorsqu'aucun reset ne l'écarte ; l'omission du seul `UpdateStarting` isole l'écart après `WorldReady`, comparé sans seuil fixe. Vérifier l'absence de substitution en essai mural, le périmètre du delta forcé en essai synthétique et l'absence de forçage lors d'une reprise ou d'une transition.
  2. Inspecter les deux builds, faire les tests et au moins un contre-essai indépendant du sample. Relever les limites restantes : simulation, traces d'événements et état déterministe à valider dans le jeu, pas dans le Launcher.
- Validation : verdict motivé avec résultats et valeurs brutes résumées ; tout écart bloquant retourne à la tâche concernée. L'ADR reste `Proposed` tant que l'auteur n'a pas décidé de son statut.
- Commit : `docs(tasks): record first world update verification`

**Validation (2026-12-17). Verdict : CONFIRMED.** Vérification refaite indépendamment, sans reprendre les harnais de T1.1 ni les journaux de T1.2. Branche propre, descendante de `0a5d659dc` ; sous-modules aux commits épinglés.

1. **Code et ordre.** Lecture du diff `0a5d659dc..5b2e5579a` : le relevé de `WorldReady` entoure le seul appel à `DiscardLoadTime` du premier monde neuf, après `OpenFirstScreen` ; celui d'`UpdateStarting` n'agit que d'U0 à la première présentation ; le forçage construit un `FrameTime` qui ne remplace que les deux deltas (totaux, échelle et index conservés) et n'est consommé qu'à U0. `SetCurrentWorld`, `ApplyWorldResume` et `RestoreWorld` arrêtent l'observation ; `_selected` interdit tout réarmement.
2. **Isolation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, 250 avertissements. Build instrumenté du Launcher dans une sortie distincte (`--artifacts-path artifacts/t13-probe`) : 0 erreur. `ilspycmd` : le binaire ordinaire ne contient ni le type `FirstWorldUpdateProbe` ni les chaînes `CASAENGINE_FIRST_WORLD`/`first-world-update` (UTF-8 et UTF-16) ; décompilés, `GameManager` ordinaire et instrumenté ne diffèrent que par les sept lignes du banc.
3. **Tests.** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sans symbole : 12976/12976, aucun ignoré. Avec `-p:FirstWorldUpdateProbe=true` et le filtre `LoadTimeDiscard|WorldExecutionPolicyOverride|RenderInterpolationWorld|FirstWorldUpdateProbe` : 41/41, dont les deux cas GPU de `LoadTimeDiscardGameLoopTests`.
4. **`Game.Run`, harnais indépendant** (MonoGame DesktopGL 3.8.5.1, un processus par passe, 16 passes : deux horloges, attente 0/500 ms, quatre combinaisons de resets). Avec les deux resets ou sans `WorldReady` seul : U1 nul, un update avant la première présentation, dans les deux modes et les deux attentes. Sans `UpdateStarting` seul : U1 = 16,6667 ms en pas fixe et l'écart depuis `WorldReady` en pas variable (26,77/31,79 ms pour 0/500 ms, sans lien avec l'attente). Sans les deux : à 500 ms, 29 updates avant la première présentation en pas fixe contre 1 à 0 ms, et U1 = 500 ms en pas variable contre 30,18 ms. U0 toujours nul. L'attente ne réapparaît à U1 que lorsqu'aucun reset ne l'écarte.
5. **Contre-essai Launcher** sur une copie hors dépôt de `PixelUiSample`, un processus par passe, fenêtres fermées. Ordre `ready → WorldReady → U0 → UpdateStarting → U1 → présentation 1 → U2 → présentation 2` dans toutes les passes instrumentées, un update de boucle par présentation. Attentes murales mesurées 500,5454 ms (fixe) et 500,5087 ms (variable), sans substitution ; U1 nul ; U2 = 16,6667 ms en pas fixe, 3,5491/1,8273 ms en pas variable pour 0/500 ms. Forçages : U0 livré 0,5 s (fixe) et 0,25 s (variable), deltas avec et sans échelle à `scale=1`, U1 et U2 naturels. Builds normaux sans aucune ligne du banc ; `CASAENGINE_FIRST_WORLD_WALL_MS=abc` refusé avant tout relevé.

Limites restantes, non bloquantes : la reprise d'un monde n'a pas de test dédié (lecture du code seulement) ; l'absence de forçage après transition repose sur le test de remplacement, le journal du sample ne relevant plus rien après deux présentations ; les valeurs murales valent pour cet hôte Windows. Le Launcher n'atteste ni la simulation, ni les traces d'événements, ni l'état déterministe d'un jeu : cette preuve reste au jeu. L'ADR-0367 reste `Proposed` jusqu'à la décision de l'auteur.

---

## Points ouverts

Recommandations soumises ensemble et acceptées telles qu'écrites avant le lancement.

| Réf | Sujet et recommandation | Tâche concernée | Statut |
|---|---|---|---|
| O1 | Quelle base approuver ? **Recommandé :** confirmer explicitement le `main` local observé `0a5d659dc` ou nommer un autre commit ; ne pas déplacer/rebaser la branche sans cet accord. | T1.1 | Décidé : recommandation acceptée, 2026-12-17 |
| O2 | Comment garantir l'isolation et piloter le banc ? **Recommandé :** symbole de compilation dédié (pas `DEBUG` tout seul), puis paramètres d'environnement propres au processus et lus une fois dans ce build ; instrumentation absente de tout build usuel, build dédié sans option sans attente ni mesures. Trois réglages : observation seule, délai mural entier `0..2000 ms`, delta U0 entier `0..500 ms` ; activation explicite et contrôle en entrée. Deux secondes couvrent le chargement d'environ 977 ms et le retard de 1200 ms mesurés dans l'ADR-0082 sans autoriser une attente illimitée. La borne synthétique de 500 ms couvre la matrice et correspond au `Game.MaxElapsedTime` observé dans l'ADR-0082 ; c'est une borne du banc, pas un clamp supplémentaire dans le monde. | T1.1–T1.2 | Décidé : recommandation acceptée, 2026-12-17 |
| O3 | Quelle portée temporelle et de sélection ? **Recommandé :** premier chargement réussi d'un nouveau monde runtime par instance de jeu, sans réarmement ; log limité à U0–U2, et injection de delta uniquement à U0. À `TimeScale = 1`, la valeur demandée est le delta livré ; garder l'échelle normale sinon et ne jamais falsifier les totaux. Pas de prise en charge d'une reprise ou d'un monde édité. | T1.1 | Décidé : recommandation acceptée, 2026-12-17 |
| O4 | Où exposer la mesure ? **Recommandé :** lignes dédiées, identifiables et numériques en culture invariante dans le journal du processus de test, exploitable par un outil externe sans nouvelle API publique ni fichier de projet. Le jeu garde ses propres mesures de pas, poses et caméra. | T1.1–T1.3 | Décidé : recommandation acceptée, 2026-12-17 |

## Hors périmètre

- Changer le rattrapage de MonoGame, `LoadTimeDiscard`, les accumulateurs ou plafonds des systèmes, la cadence logique, le temps total, l'ordre de mise à jour ou le rendu interpolé.
- Corriger la logique d'un jeu, écrire ses traces de simulation, qualifier son audio ou produire à sa place sa preuve d'invariance. Ne pas ajouter de réglage joueur, de sérialisation ou de dépendance à l'éditeur.
