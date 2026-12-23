# Design

## Context

Voir `proposal.md` pour les mesures. État du code :

- `CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs` : un singleton possède un thread d'arrière-plan qui exécute tous les travaux MonoGame. Sa boucle (`RunLoop`, lignes 171-182) attend un travail 20 ms puis appelle `PumpMonoGameQueue`, qui n'exécute que `Microsoft.Xna.Framework.Threading.Run()` par réflexion. `Probe()` (lignes 112-131) crée `HeadlessGame` et appelle `RunOneFrame()` ; le jeu n'est jamais libéré.
- `MGUI/MGUI.Tests/Integration/GpuDeviceHost.cs` : même modèle, mais `RunLoop` (lignes 146-152) bloque sur `GetConsumingEnumerable()` sans aucune pompe.
- Dans les deux, `GpuFactAttribute` et `GpuTheoryAttribute` sondent le périphérique dans leur constructeur, donc à la découverte.
- `MonoGame.Framework` 3.8.5.1 (DesktopGL) : le type interne `Sdl` expose des champs statiques de délégués, dont `PumpEvents` (`Sdl+d_sdl_pumpevents`) et `PollEvent` (`Sdl+d_sdl_pollevent`). Vu par réflexion sur l'assembly construit ; ce ne sont pas des méthodes.
- xunit 2.9.3, `xunit.runner.visualstudio` 4.0.0 ; aucun `[Trait]` dans les deux projets de test ; pas de `xunit.runner.json`.

Contraintes de l'incident, valables pendant tout le chantier : pas de suite complète en un seul processus tant que le correctif n'est pas mesuré ; groupes par espace de noms, un à la fois, sans parallélisation, sous chien de garde à 2 000 ; aucune relance automatique.

## Goals / Non-Goals

**Goals:**

- Supprimer la croissance des objets USER dans les deux projets de test, preuve mesurée avant et après.
- Qu'un processus de test sans test graphique ne crée plus de fenêtre.
- Laisser dans le dépôt l'outillage qui a servi au diagnostic, et un test qui échoue si la fuite revient.

**Non-Goals:**

- Identifier le type exact des messages accumulés.
- Expliquer les 171 échecs d'initialisation graphique.
- Classer les 15 000 tests un par un en catégories.
- Toucher au code de production ou aux règles globales de l'auteur.

## Decisions

### D1. Le thread des tests GPU appelle la pompe d'événements de SDL

À chaque tour de boucle, après le travail et au repos (20 ms), le thread appelle le délégué du champ `Sdl.PumpEvents` de MonoGame, résolu une fois par réflexion, avec une erreur explicite si le champ est absent. Côté MGUI, `RunLoop` passe du blocage sans fin à la même attente bornée.

- Pourquoi : c'est la modification de l'expérience de preuve, mesurée (maximum 303 objets USER sur 17 s au lieu d'un arrêt à 2 000 en 2 s).
- Écartés : un `PeekMessage` Win32 direct (propre à Windows, alors que SDL sait déjà pomper sa fenêtre) ; un `DllImport` de `SDL_PumpEvents` (il faudrait retrouver la bibliothèque native que MonoGame a déjà chargée) ; ne plus créer de fenêtre du tout (impossible, la création du périphérique de MonoGame passe par la fenêtre de la plateforme).
- Limite connue : `PumpEvents` déplace les événements dans la file interne de SDL sans la vider. La mémoire du processus est donc relevée dans la validation finale (tâche 5.1) ; si elle croît, la file est vidée par `PollEvent` dans une tâche ajoutée au plan, après accord.

### D1 bis. Le pilote de manettes « raw input » de SDL est désactivé dans les tests (ajout du 2026-12-23, tâche 2.1)

Mesuré pendant la tâche 2.1 : la pompe de D1 ne suffit pas. Un travail qui occupe le thread GPU plus d'une seconde retarde la pompe, et le groupe `UI` a été arrêté par le chien de garde à 2 245 objets USER, pompe active. Mesuré ensuite : avec la variable d'environnement `SDL_JOYSTICK_RAWINPUT=0` et sans pompe, le maximum reste à 14. La source est donc le pilote de manettes « raw input » de SDL : Windows met en file un handle d'entrée par rapport de périphérique HID de jeu, pour le thread qui possède la fenêtre.

L'hôte GPU des tests pose `SDL_JOYSTICK_RAWINPUT=0` dans l'environnement du processus avant de créer le jeu. La pompe de D1 reste, comme seconde barrière pour les autres messages de la fenêtre.

- Pourquoi : aucun test ne lit un périphérique physique ; les pilotes XInput, DirectInput et HIDAPI de SDL ne sont pas touchés.
- Écarté : compter sur la seule pompe et découper les travaux longs (il faudrait modifier les tests eux-mêmes).
- Portée : le processus de test seulement. Le jeu et l'éditeur font tourner la boucle de MonoGame, qui pompe ; rien n'y est changé.

### D2. Le périphérique est créé au premier test graphique, plus à la découverte

Les constructeurs de `GpuFactAttribute` et `GpuTheoryAttribute` ne lisent plus l'hôte. `GpuDeviceHost.Invoke` s'assure du périphérique à son premier appel ; s'il est indisponible, le test est ignoré à l'exécution avec la raison.

- Mécanisme d'ignorance à l'exécution : xunit 2 ne fournit pas d'`Assert.Skip`. Deux voies, à départager par un essai dans la tâche 2.2, la première si elle fonctionne : (a) lever une exception dont le message commence par le jeton d'ignorance dynamique de xunit (`$XunitDynamicSkip$`), si xunit 2.9.3 le reconnaît — non vérifié à ce jour ; (b) un découvreur de cas de test (`IXunitTestCaseDiscoverer`) attaché aux deux attributs, dont le cas de test rapporte « ignoré » quand le périphérique manque. Si aucune ne fonctionne : tâche ⚠️ et question à l'auteur.
- Écarté : garder le sondage à la découverte en comptant sur la seule pompe. La fuite serait contenue, mais chaque processus de test, même sans test graphique, continuerait à créer une fenêtre et un contexte OpenGL.
- Écarté : le paquet `Xunit.SkippableFact` (nouvelle dépendance).

### D3. Le jeu de test est libéré à la fin du processus

Sur `AppDomain.ProcessExit`, la file de travail est fermée ; le thread GPU libère le jeu puis se termine ; l'attente est bornée à deux secondes pour ne jamais bloquer la sortie du `testhost`.

- Pourquoi : la consigne de l'incident demande une libération déterministe. Windows reprend de toute façon les handles à la mort du processus : cette décision ne corrige pas la fuite, elle évite de laisser la fenêtre à la seule fin du processus.
- Risque assumé : si la libération échoue ou dépasse le délai, le processus sort quand même.

### D4. Catégorie portée par les attributs graphiques

`GpuFactAttribute` et `GpuTheoryAttribute` portent eux-mêmes les traits `Category=Graphics` et `Category=NativeWindow` (interface `ITraitAttribute` et découvreur de traits de xunit 2), sans annotation dans les 91 fichiers qui les utilisent. Les deux catégories désignent aujourd'hui le même ensemble : la seule fenêtre native des tests est celle de l'hôte GPU.

Les autres catégories de la consigne (Unit, Headless, Integration, Audio, Editor) ne reçoivent pas de trait : elles se sélectionnent par espace de noms (`FullyQualifiedName~CasaEngine.Tests.Editor.`, etc.), et le document d'architecture donne la table des groupes. Voir Q1.

### D5. Outillage de diagnostic hors production

- `Tools/test-resources/watchdog.ps1` et `Tools/test-resources/run-test-groups.sh` : versions paramétrées (projet, seuil, intervalle, dossier de sortie) des scripts du diagnostic. Le lanceur exécute un groupe à la fois, sans parallélisation (`xUnit.ParallelizeTestCollections=false`, `xUnit.MaxParallelThreads=1`), s'arrête au premier arrêt du chien de garde, ne relance rien.
- Journal par test dans `CasaEngine.Tests/Diagnostics/` : activé seulement par une variable d'environnement qui donne le chemin du fichier CSV. Il s'appuie sur un framework de test xunit déclaré au niveau de l'assembly, qui observe les messages de début et de fin de test et lit `GetGuiResources` du processus courant. L'API d'extension de xunit 2.9.3 est à confirmer dans la tâche 1.2 ; repli : journal par classe de test, ou corrélation des relevés du chien de garde avec les horodatages du rapport `trx`.
- Rien de tout cela n'est référencé par `CasaEngine`, `CasaEngine.Editor` ni MGUI hors tests.

### D6. Test de non-régression

Dans chaque projet, deux tests de la collection GPU : relever les objets USER du processus, attendre une seconde, thread au repos puis occupé par un travail, relever à nouveau, exiger un écart inférieur à 200 (la fuite donne environ +1 300). Une seconde et non deux : le contrôle négatif doit rester sous le seuil du chien de garde. Ignoré hors Windows. Contrôle négatif noté sous la tâche : pompe désactivée, le test échoue.

L'absence de fenêtre à la découverte ne se teste pas dans le processus (l'hôte est un singleton que d'autres tests ont déjà pu initialiser) : elle se mesure par le lanceur avec un filtre sans test graphique, et la mesure est notée sous la tâche 2.2.

### D7. Règles des agents

Nouvelle sous-section de `AGENTS.md` §6 : tests ciblés d'abord (filtre par espace de noms ou par classe) ; suite complète seulement en validation finale d'un chantier, par groupes sous le lanceur, et jamais dans deux worktrees à la fois ; tests graphiques en série ; aucune boucle de relance ; arrêt des processus enfants que l'agent a lancés, jamais par nom d'image ; tout épuisement de ressources (arrêt par le chien de garde, `Win32Exception 1158`) est signalé à l'auteur immédiatement et arrête la tâche. Même contenu, plus court, dans `.claude/agents/build-ci.md` et son jumeau, et dans les règles de MGUI.

## Risks / Trade-offs

- [Le champ interne `Sdl.PumpEvents` change de nom dans une future version de MonoGame] → erreur explicite à la résolution, et le test de non-régression échoue.
- [La création paresseuse change le moment où un périphérique indisponible se voit] → le test est toujours rapporté ignoré avec la même raison ; scénario de la spec.
- [La libération à la sortie bloque le `testhost`] → attente bornée à deux secondes.
- [Le seuil de 200 objets du test de non-régression est trop serré sur une autre machine] → le maximum mesuré avec la pompe est de 303 en charge et de 39 au repos ; le test mesure le repos. Seuil à revoir si l'autre machine de l'auteur diffère.
- [Les autres worktrees restent exposés] → signalé dans le rapport de fin ; la règle D7 et le chien de garde s'appliquent dès leur fusion.

## Migration Plan

Branche `fix/testhost-user-object-leak` de CasaEngine, créée depuis `origin/main` (`eb07889f0`). Branche de MGUI créée depuis `origin/develop`, fusionnée dans une branche de `develop` puis pointeur du sous-module monté, comme pour le chantier précédent. Aucun push ni fusion dans `main` sans demande de l'auteur. Retour arrière : annuler les commits de la branche, aucun format ni API publique n'est touché.

## Open Questions

Plan approuvé par l'auteur le 2026-12-23. Q1 tranchée : sélection par espace de noms. Q2 et Q3 sans réponse : le plan ne touche ni les règles globales ni les autres worktrees.

- **Q1.** Les catégories Unit, Headless, Integration, Audio et Editor de la consigne : la sélection par espace de noms (D4) suffit-elle, ou faut-il un trait explicite sur chaque classe de test (modification mécanique de plusieurs centaines de fichiers, et une définition de chaque catégorie à me donner) ? Le plan suit la sélection par espace de noms.
- **Q2.** Les règles globales (`~/.claude/rules/agent-workflow.instructions.md`, `~/.codex/AGENTS.md`) doivent-elles recevoir la règle de tests de D7 ? Le plan ne les touche pas.
- **Q3.** Les autres worktrees (dépôts `CasaEngineMonogame-*` d'autres sessions) : qui leur apporte le correctif, et quand ? Le plan ne les touche pas.
